import { LinkButton } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import type { LeaderboardBoard } from "@/lib/leaderboards/types";

import { BoardTable } from "./board-table";

/** R13: the top 5 of this week on the Career Profiles page. */
export function LeaderboardPreview({ board }: { board: LeaderboardBoard | null }) {
  return (
    <Card>
      <CardContent className="flex flex-col gap-3">
        <h2 className="text-lg font-semibold text-text-primary">Leaderboard</h2>
        {board ? (
          <>
            <BoardTable
              board={{
                ...board,
                rows: board.rows.slice(0, 5),
                // Only when the viewer is the one scorer, and hidden: the empty text would be false.
                viewer: board.rows.length === 0 && board.viewer?.row.points ? board.viewer : null,
                viewerState: "listed",
              }}
            />
            <LinkButton
              href={`/career-profiles/${encodeURIComponent(board.profileKey)}/leaderboard`}
              variant="outline"
              className="w-fit"
            >
              View leaderboard
            </LinkButton>
          </>
        ) : (
          <p className="text-sm text-text-secondary">The leaderboard could not load.</p>
        )}
      </CardContent>
    </Card>
  );
}
