import { useQuery } from '@tanstack/react-query';
import { useId } from 'react';
import { upcomingGamesQuery, useHideUpcomingGame } from '../api/queries.ts';
import type { CombatStyle, UpcomingGame } from '../api/types.ts';
import { FilterCheckbox, FilterSelect } from '../components/Filters.tsx';
import { EmptyState, Page } from '../components/Page.tsx';
import { QueryView } from '../components/QueryView.tsx';
import { focusPageTitle } from '../lib/focus.ts';
import { enumLabel, formatRelative, plural } from '../lib/format.ts';
import { formatRelease } from '../lib/release.ts';
import { useListParams } from '../lib/useListParams.ts';
import { useNow } from '../lib/useNow.ts';

const FILTERS = { combat: ['TurnBased', 'Tactical', 'Action'], party: ['true'], dated: ['true'], hidden: ['true'] } as const;

// A game that mixes both kinds of combat belongs under each of them.
const COMBAT_FILTERS: Record<(typeof FILTERS.combat)[number], readonly CombatStyle[]> = {
  TurnBased: ['TurnBased', 'TacticalTurnBased', 'TurnBasedAndAction'],
  Tactical: ['TacticalTurnBased'],
  Action: ['Action', 'TurnBasedAndAction'],
};

const COMBAT_LABELS: Partial<Record<CombatStyle, string>> = {
  TurnBased: 'Turn-based',
  TacticalTurnBased: 'Tactical, turn-based',
  TurnBasedAndAction: 'Turn-based and action',
};

const combatLabel = (combat: CombatStyle) => COMBAT_LABELS[combat] ?? enumLabel(combat);

function Release({ game }: { game: UpcomingGame }) {
  const now = useNow();
  return (
    <>
      {formatRelease(game.releaseDate, game.releasePrecision)}
      {game.isEarlyAccess && <p className="sub">Early access</p>}
      {game.releaseChangedAt && (
        <p className="sub">
          Was {game.previousReleaseDate ? formatRelease(game.previousReleaseDate, game.previousReleasePrecision) : 'undated'},
          changed {formatRelative(new Date(game.releaseChangedAt), now)}
        </p>
      )}
    </>
  );
}

function Feature({ present, label, quote }: { present: boolean; label: string; quote: string | null }) {
  if (!present && !quote) return <span className="muted">Not stated</span>;
  return (
    <>
      {present ? label : 'Characters'}
      {quote && <p className="sub">“{quote}”</p>}
    </>
  );
}

interface QuestProps {
  game: UpcomingGame;
  busy: boolean;
  failed: boolean;
  onHide: () => void;
}

const hideButtonId = (game: UpcomingGame) => `hide-${game.id}`;

function Quest({ game, busy, failed, onHide }: QuestProps) {
  const titleId = useId();
  return (
    <article className="quest" aria-labelledby={titleId}>
      {game.imageUrl && (
        <img className="game-art" src={game.imageUrl} alt="" width={460} height={215} loading="lazy" referrerPolicy="no-referrer" />
      )}
      <h2>
        <a href={`https://store.steampowered.com/app/${game.steamAppId}`} target="_blank" rel="noopener noreferrer">
          <span id={titleId}>{game.title}</span>
          <span className="visually-hidden"> (opens Steam in a new tab)</span>
        </a>
      </h2>
      <div className="quest-release">
        <Release game={game} />
      </div>
      {game.summary && <p className="sub clamp">{game.summary}</p>}
      <dl>
        <div>
          <dt>Combat</dt>
          <dd>
            {game.combat === 'NotStated' ? <span className="muted">Not stated</span> : combatLabel(game.combat)}
          </dd>
        </div>
        <div>
          <dt>Party and characters</dt>
          <dd>
            <Feature present={game.hasParty} label="Yes" quote={game.partyQuote} />
          </dd>
        </div>
        <div>
          <dt>Town building</dt>
          <dd>
            <Feature present={game.hasTownBuilding} label="Yes" quote={game.townBuildingQuote} />
          </dd>
        </div>
        <div>
          <dt>Players</dt>
          <dd>{game.players || <span className="muted">Not stated</span>}</dd>
        </div>
      </dl>
      <button
        type="button"
        id={hideButtonId(game)}
        className="button button-small"
        aria-label={`${game.isHidden ? 'Show' : 'Hide'} ${game.title}`}
        aria-disabled={busy}
        onClick={onHide}
      >
        {game.isHidden ? 'Show' : 'Hide'}
      </button>
      {failed && (
        <p className="field-error" role="alert">
          Couldn't {game.isHidden ? 'show' : 'hide'} {game.title}. Try again.
        </p>
      )}
    </article>
  );
}

export function ComingSoonPage() {
  const query = useQuery(upcomingGamesQuery());
  const hide = useHideUpcomingGame();
  const toggleHidden = (game: UpcomingGame, shown: UpcomingGame[]) => {
    if (hide.isPending) return;
    const index = shown.indexOf(game);
    const neighbour = shown[index + 1] ?? shown[index - 1];
    hide.mutate(
      { id: game.id, isHidden: !game.isHidden },
      {
        // The pressed button leaves the list, so focus moves to the next game's.
        onSuccess: () => {
          const next = neighbour && document.getElementById(hideButtonId(neighbour));
          if (next) next.focus({ preventScroll: true });
          else focusPageTitle({ preventScroll: true });
        },
      },
    );
  };
  const { filters, setFilters } = useListParams(FILTERS);

  return (
    <Page title="Coming soon">
      <QueryView query={query}>
        {(games) => {
          if (games.length === 0) {
            return (
              <EmptyState title="No upcoming games yet">
                <p>
                  Set <code>Steam:WishlistId</code> in the worker to follow a Steam wishlist. If it is already set, check
                  that the wishlist is public and has unreleased RPGs. The list updates every hour.
                </p>
              </EmptyState>
            );
          }
          const shown = games.filter(
            (game) =>
              game.isHidden === (filters.hidden === 'true') &&
              (!filters.combat || COMBAT_FILTERS[filters.combat].includes(game.combat)) &&
              (!filters.party || game.hasParty) &&
              (!filters.dated || game.releaseDate !== null),
          );
          const noneHidden = !games.some((game) => game.isHidden);
          const emptyTitle =
            filters.hidden && noneHidden
              ? 'No hidden games'
              : !filters.hidden && games.every((game) => game.isHidden)
                ? 'All games are hidden'
                : 'No games match these filters';
          return (
            <>
              <div className="filters">
                <FilterSelect
                  label="Combat"
                  value={filters.combat}
                  options={FILTERS.combat}
                  optionLabel={(option) => (option === 'TurnBased' ? 'Turn-based' : option)}
                  onChange={(value) => setFilters({ combat: value })}
                />
                <FilterCheckbox label="Party only" checked={filters.party === 'true'}
                  onChange={(checked) => setFilters({ party: checked ? 'true' : '' })}
                />
                <FilterCheckbox label="Has a date" checked={filters.dated === 'true'}
                  onChange={(checked) => setFilters({ dated: checked ? 'true' : '' })}
                />
                <FilterCheckbox
                  label="Hidden games only"
                  checked={filters.hidden === 'true'}
                  onChange={(checked) => setFilters({ hidden: checked ? 'true' : '' })}
                />
              </div>
              <p className="muted list-note" role="status">
                {plural(shown.length, 'game')}, read from Steam store pages and player tags
              </p>
              {shown.length === 0 ? (
                <EmptyState title={emptyTitle} />
              ) : (
                <ul className="quests">
                  {shown.map((game) => (
                    <li key={game.id}>
                      <Quest
                        game={game}
                        busy={hide.isPending}
                        failed={hide.isError && hide.variables.id === game.id}
                        onHide={() => toggleHidden(game, shown)}
                      />
                    </li>
                  ))}
                </ul>
              )}
            </>
          );
        }}
      </QueryView>
    </Page>
  );
}
