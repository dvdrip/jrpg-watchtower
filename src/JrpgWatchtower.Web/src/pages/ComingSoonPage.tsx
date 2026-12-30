import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { upcomingGamesQuery } from '../api/queries.ts';
import { COMBAT_STYLES, type CombatStyle, type UpcomingGame } from '../api/types.ts';
import { DataTable, type Column } from '../components/DataTable.tsx';
import { ExternalLink } from '../components/ExternalLink.tsx';
import { FilterCheckbox, FilterSelect } from '../components/Filters.tsx';
import { EmptyState, Page } from '../components/Page.tsx';
import { QueryView } from '../components/QueryView.tsx';
import { enumLabel, formatRelative, plural } from '../lib/format.ts';
import { formatRelease } from '../lib/release.ts';
import { useNow } from '../lib/useNow.ts';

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
      {present && label}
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
        <ExternalLink href={`https://store.steampowered.com/app/${game.steamAppId}`}>{game.title}</ExternalLink>
        {game.summary && <p className="sub">{game.summary}</p>}
      </>
    ),
  },
  { header: 'Release', cell: (game) => <Release game={game} /> },
  {
    header: 'Combat',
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
  { header: 'Players', cell: (game) => game.players || <span className="muted">Not stated</span> },
];

export function ComingSoonPage() {
  const query = useQuery(upcomingGamesQuery());
  const [combat, setCombat] = useState('');
  const [partyOnly, setPartyOnly] = useState(false);
  const [datedOnly, setDatedOnly] = useState(false);

  return (
    <Page title="Coming soon">
      <QueryView query={query}>
        {(games) => {
          if (games.length === 0) {
            return (
              <EmptyState title="No upcoming games yet">
                <p>
                  Set <code>Steam:WishlistId</code> in the worker to follow a public Steam wishlist. The list updates
                  every hour.
                </p>
              </EmptyState>
            );
          }
          const shown = games.filter(
            (game) =>
              (!combat || game.combat === combat) &&
              (!partyOnly || game.hasParty) &&
              (!datedOnly || game.releaseDate !== null),
          );
          return (
            <>
              <div className="filters">
                <FilterSelect
                  label="Combat"
                  value={combat}
                  options={COMBAT_STYLES}
                  optionLabel={(option) => combatLabel(option as CombatStyle)}
                  onChange={setCombat}
                />
                <FilterCheckbox label="Party only" checked={partyOnly} onChange={setPartyOnly} />
                <FilterCheckbox label="Has a date" checked={datedOnly} onChange={setDatedOnly} />
              </div>
              <p className="muted" role="status">
                {plural(shown.length, 'game')}, read from Steam store pages and player tags
              </p>
              {shown.length === 0 ? (
                <EmptyState title="No games match these filters" />
              ) : (
                <DataTable caption="Upcoming games" columns={COLUMNS} rows={shown} rowKey={(game) => game.id} />
              )}
            </>
          );
        }}
      </QueryView>
    </Page>
  );
}
