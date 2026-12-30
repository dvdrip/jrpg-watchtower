import { useId, useState, type ReactNode } from 'react';
import { useHideGame } from '../api/queries.ts';
import type { CombatStyle, ReleasedGame, UpcomingGame } from '../api/types.ts';
import { focusPageTitle } from '../lib/focus.ts';
import { enumLabel, plural } from '../lib/format.ts';
import { useListParams } from '../lib/useListParams.ts';
import { FilterCheckbox, FilterSelect } from './Filters.tsx';
import { EmptyState } from './Page.tsx';

export type BoardGame = UpcomingGame | ReleasedGame;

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

function Feature({ present, quote }: { present: boolean | null; quote: string | null }) {
  if (present !== null) return present ? 'Yes' : 'No';
  return quote ? 'See description' : <span className="muted">Not stated</span>;
}

function partySize(game: BoardGame) {
  if (game.partySize) return game.partySize;
  if (game.hasParty) return 'Size not stated';
  return <Feature present={null} quote={game.partyQuote} />;
}

function Recruiting({ game }: { game: BoardGame }) {
  const [open, setOpen] = useState(false);
  if (!game.recruitCount) return <Feature present={game.hasRecruiting} quote={null} />;
  const total = `${game.recruitCount} characters`;
  if (!game.isRecruitCountSpoiler) return total;
  return (
    <>
      <span role="status">{open ? total : 'Yes'}</span>{' '}
      <button type="button" className="text-button" aria-label={`${open ? 'Hide' : 'Show'} total for ${game.title}`} onClick={() => setOpen(!open)}>
        {open ? 'Hide' : 'Show total'}
      </button>
    </>
  );
}

interface QuestProps<T extends BoardGame> {
  game: T;
  headline: ReactNode;
  busy: boolean;
  failed: boolean;
  onHide: () => void;
}

const hideButtonId = (game: BoardGame) => `hide-${game.id}`;

function Quest<T extends BoardGame>({ game, headline, busy, failed, onHide }: QuestProps<T>) {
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
        {headline}
      </div>
      <dl>
        <div>
          <dt>Combat</dt>
          <dd>
            {game.combat === 'NotStated' ? <span className="muted">Not stated</span> : combatLabel(game.combat)}
          </dd>
        </div>
        <div>
          <dt>Party</dt>
          <dd>{partySize(game)}</dd>
        </div>
        <div>
          <dt>Recruiting</dt>
          <dd>
            <Recruiting game={game} />
          </dd>
        </div>
        <div>
          <dt>Town building</dt>
          <dd>
            <Feature present={game.hasTownBuilding} quote={game.townBuildingQuote} />
          </dd>
        </div>
        <div>
          <dt>Players</dt>
          <dd>{game.players || <span className="muted">Not stated</span>}</dd>
        </div>
      </dl>
      {(game.summary || game.partyQuote || game.townBuildingQuote) && (
        // Closed at first: store text can give away story.
        <details className="sub quest-text">
          <summary>
            Description<span className="visually-hidden"> of {game.title}</span>
          </summary>
          {game.summary && <p>{game.summary}</p>}
          {game.partyQuote && <p>Party: “{game.partyQuote}”</p>}
          {game.townBuildingQuote && <p>Town: “{game.townBuildingQuote}”</p>}
        </details>
      )}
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

interface QuestBoardProps<T extends BoardGame> {
  games: T[];
  note: string;
  headline: (game: T) => ReactNode;
  // Only games that aren't out yet can lack a date.
  hasDate?: (game: T) => boolean;
}

export function QuestBoard<T extends BoardGame>({ games, note, headline, hasDate }: QuestBoardProps<T>) {
  const hide = useHideGame();
  const toggleHidden = (game: T, shown: T[]) => {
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
  const shown = games.filter(
    (game) =>
      game.isHidden === (filters.hidden === 'true') &&
      (!filters.combat || COMBAT_FILTERS[filters.combat].includes(game.combat)) &&
      (!filters.party || game.hasParty) &&
      (!hasDate || !filters.dated || hasDate(game)),
  );
  const emptyTitle =
    filters.hidden && !games.some((game) => game.isHidden)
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
        <FilterCheckbox
          label="Party only"
          checked={filters.party === 'true'}
          onChange={(checked) => setFilters({ party: checked ? 'true' : '' })}
        />
        {hasDate && (
          <FilterCheckbox
            label="Has a date"
            checked={filters.dated === 'true'}
            onChange={(checked) => setFilters({ dated: checked ? 'true' : '' })}
          />
        )}
        <FilterCheckbox
          label="Hidden games only"
          checked={filters.hidden === 'true'}
          onChange={(checked) => setFilters({ hidden: checked ? 'true' : '' })}
        />
      </div>
      <p className="muted list-note" role="status">
        {plural(shown.length, 'game')}, {note}
      </p>
      {shown.length === 0 ? (
        <EmptyState title={emptyTitle} />
      ) : (
        <ul className="quests">
          {shown.map((game) => (
            <li key={game.id}>
              <Quest
                game={game}
                headline={headline(game)}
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
}
