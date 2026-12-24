import { LinkButton } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { cheerText, pointsText } from "@/lib/leaderboards/format";
import type { LeaderboardBoard } from "@/lib/leaderboards/types";

/** R45: the viewer's row on the board of the Primary Career Profile. */
export function RankCard({ board }: { board: LeaderboardBoard | null }) {
  const viewer = board?.viewer;
  if (!board || !viewer) return null;

  const { points, rank, tier } = viewer.row;
  return (
    <Card>
      <CardHeader>
        <CardTitle>Leaderboard</CardTitle>
        <p className="text-sm text-text-secondary">{board.profileName}</p>
      </CardHeader>
      <CardContent className="flex flex-col gap-2 text-sm text-text-secondary">
        <div className="flex flex-wrap items-center gap-x-4 gap-y-1">
          <p className="metric text-lg font-semibold text-text-primary tabular-nums">
            {points > 0 ? `${pointsText(points)} this week` : "No points this week"}
          </p>
          {points > 0 && rank !== null && <p className="tabular-nums">Rank {rank}</p>}
          <span className="rounded-full border border-border px-2 py-0.5 text-xs font-medium">{tier}</span>
          {viewer.hidden && <span className="text-xs text-text-muted">Hidden</span>}
        </div>
        {points > 0 && viewer.nextAbove && (
          <p>
            {pointsText(viewer.nextAbove.points)} behind {viewer.nextAbove.name}
          </p>
        )}
        {!!viewer.row.kudos && <p>{cheerText(viewer.row.kudos)}</p>}
        {!!viewer.openChallenges && (
          <p>
            {viewer.openChallenges} open {viewer.openChallenges === 1 ? "challenge" : "challenges"}
          </p>
        )}
        <LinkButton
          href={`/career-profiles/${encodeURIComponent(board.profileKey)}/leaderboard`}
          variant="outline"
          size="sm"
          className="w-fit"
        >
          View leaderboard
        </LinkButton>
      </CardContent>
    </Card>
  );
}
