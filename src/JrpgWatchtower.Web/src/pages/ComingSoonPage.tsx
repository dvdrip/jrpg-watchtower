import { useQuery } from '@tanstack/react-query';
import { upcomingGamesQuery, useHideUpcomingGame } from '../api/queries.ts';
import type { CombatStyle, UpcomingGame } from '../api/types.ts';
import { DataTable, type Column } from '../components/DataTable.tsx';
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

const COLUMNS: Column<UpcomingGame>[] = [
  {
    header: 'Game',
    className: 'col-wide',
    cell: (game) => (
      <>
        {game.imageUrl && (
          <img className="game-art" src={game.imageUrl} alt="" width={460} height={215} loading="lazy" referrerPolicy="no-referrer" />
        )}
        <a href={`https://store.steampowered.com/app/${game.steamAppId}`} target="_blank" rel="noopener noreferrer">
          {game.title}
          <span className="visually-hidden"> (opens Steam in a new tab)</span>
        </a>
        {game.summary && <p className="sub clamp">{game.summary}</p>}
      </>
    ),
  },
  { header: 'Release', className: 'col-fact', cell: (game) => <Release game={game} /> },
  {
    header: 'Combat',
    className: 'col-fact',
    cell: (game) =>
      game.combat === 'NotStated' ? <span className="muted">Not stated</span> : combatLabel(game.combat),
  },
  {
    header: 'Party and characters',
    className: 'col-wide',
    cell: (game) => <Feature present={game.hasParty} label="Party" quote={game.partyQuote} />,
  },
  {
    header: 'Town building',
    className: 'col-wide',
    cell: (game) => <Feature present={game.hasTownBuilding} label="Yes" quote={game.townBuildingQuote} />,
  },
  { header: 'Players', className: 'col-fact', cell: (game) => game.players || <span className="muted">Not stated</span> },
];

export function ComingSoonPage() {
  const query = useQuery(upcomingGamesQuery());
  const hide = useHideUpcomingGame();
  const columns: Column<UpcomingGame>[] = [
    ...COLUMNS,
    {
      header: 'Actions',
      cell: (game) => (
        <button
          type="button"
          className="button button-small"
          aria-label={`${game.isHidden ? 'Show' : 'Hide'} ${game.title}`}
          disabled={hide.isPending}
          onClick={() =>
            hide.mutate(
              { id: game.id, isHidden: !game.isHidden },
              // The row and its button are gone.
              { onSuccess: () => focusPageTitle({ preventScroll: true }) },
            )
          }
        >
          {game.isHidden ? 'Show' : 'Hide'}
        </button>
      ),
    },
  ];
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
                  label="Hidden games"
                  checked={filters.hidden === 'true'}
                  onChange={(checked) => setFilters({ hidden: checked ? 'true' : '' })}
                />
              </div>
              {hide.isError && <p role="alert">Couldn't save that. Try again.</p>}
              <p className="muted list-note" role="status">
                {plural(shown.length, 'game')}, read from Steam store pages and player tags
              </p>
              {shown.length === 0 ? (
                <EmptyState title="No games match these filters" />
              ) : (
                <DataTable caption="Upcoming games" columns={columns} rows={shown} rowKey={(game) => game.id} />
              )}
            </>
          );
        }}
      </QueryView>
    </Page>
  );
}
