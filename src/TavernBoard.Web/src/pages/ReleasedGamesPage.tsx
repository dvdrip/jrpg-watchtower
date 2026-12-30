import { useQuery } from '@tanstack/react-query';
import { releasedGamesQuery } from '../api/queries.ts';
import type { ReleasedGame } from '../api/types.ts';
import { EmptyState, Page } from '../components/Page.tsx';
import { QuestBoard } from '../components/QuestBoard.tsx';
import { QueryView } from '../components/QueryView.tsx';
import { plural } from '../lib/format.ts';
import { formatRelease } from '../lib/release.ts';

function Verdict({ game }: { game: ReleasedGame }) {
  return (
    <>
      {formatRelease(game.releaseDate, 'Day')}
      {game.isWishlisted && <p className="sub">On your wishlist</p>}
      {game.isEarlyAccess && <p className="sub">Early access</p>}
      <p className="sub">
        {game.reviewPercent !== null && game.reviewCount
          ? `${game.reviewPercent}% positive from ${plural(game.reviewCount, 'review')}`
          : 'No reviews yet'}
      </p>
    </>
  );
}

function ReleasedGames({ title, recent, note }: { title: string; recent: boolean; note: string }) {
  const query = useQuery(releasedGamesQuery());
  return (
    <Page title={title}>
      <QueryView query={query}>
        {(all) => {
          const games = all.filter((game) => game.isRecent === recent);
          if (games.length === 0 && all.length > 0) {
            return <EmptyState title={recent ? 'Nothing new in the last 90 days' : 'No older games yet'} />;
          }

          return games.length === 0 ? (
            <EmptyState title="No games here yet">
              <p>
                These come from the RPGs you wishlisted or recommended on Steam. Set <code>Steam:WishlistId</code> in the
                worker and make the wishlist public. The list updates every six hours.
              </p>
            </EmptyState>
          ) : (
            <QuestBoard games={games} note={note} headline={(game) => <Verdict game={game} />} />
          );
        }}
      </QueryView>
    </Page>
  );
}

export function JustReleasedPage() {
  return <ReleasedGames title="Just released" recent note="out in the last 90 days, wishlisted ones first, then similar RPGs" />;
}

export function AlreadyOutPage() {
  return <ReleasedGames title="Already out" recent={false} note="closest to your wishlist and reviews first" />;
}
