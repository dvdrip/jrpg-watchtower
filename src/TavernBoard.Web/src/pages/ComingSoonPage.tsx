import { useQuery } from '@tanstack/react-query';
import { upcomingGamesQuery } from '../api/queries.ts';
import type { UpcomingGame } from '../api/types.ts';
import { EmptyState, Page } from '../components/Page.tsx';
import { QuestBoard } from '../components/QuestBoard.tsx';
import { QueryView } from '../components/QueryView.tsx';
import { formatRelative } from '../lib/format.ts';
import { formatRelease } from '../lib/release.ts';
import { useNow } from '../lib/useNow.ts';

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

export function ComingSoonPage() {
  const query = useQuery(upcomingGamesQuery());
  return (
    <Page title="Coming soon">
      <QueryView query={query}>
        {(games) =>
          games.length === 0 ? (
            <EmptyState title="No upcoming games yet">
              <p>
                Set <code>Steam:WishlistId</code> in the worker to follow a Steam wishlist. If it is already set, check
                that the wishlist is public and has unreleased RPGs. The list updates every hour.
              </p>
            </EmptyState>
          ) : (
            <QuestBoard
              games={games}
              note="read from Steam store pages and player tags"
              headline={(game) => <Release game={game} />}
              hasDate={(game) => game.releaseDate !== null}
            />
          )
        }
      </QueryView>
    </Page>
  );
}
