import Link from "next/link";
import { notFound, redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { BoardTable } from "@/components/leaderboards/board-table";
import { ChallengeList } from "@/components/leaderboards/challenge-list";
import { NameResetNotice } from "@/components/leaderboards/name-reset-notice";
import { Card, CardContent } from "@/components/ui/card";
import { PageHeader } from "@/components/ui/page-header";
import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import { levelLabels } from "@/lib/leaderboards/format";
import type { LeaderboardBoard, LeaderboardMe, RivalChallengesView } from "@/lib/leaderboards/types";
import { cn } from "@/lib/utils";

const help =
  "Coding Lab passes and Interview Mode reports earn Signal Points, a practice score. Your 3 highest Interviews each week count. A completed Rival Challenge gives both members 5 points. Your first 3 of these bonuses each week count. Limited Mode accounts earn coding points only, because an Interview needs a Gemini API Key.";
// This profile has no coding track, so only Interviews earn points.
const managerHelp =
  "Interview Mode reports earn Signal Points, a practice score. Your 3 highest Interviews each week count. A completed Rival Challenge gives both members 5 points. Your first 3 of these bonuses each week count. An Interview needs a Gemini API Key. In Limited Mode, this profile earns nothing.";

const windowLabels = { week: "This week", all: "All time" } as const;
const memberLabels = { all: "All members", following: "Following" } as const;

function Tabs<T extends string>({
  label,
  labels,
  current,
  href,
}: {
  label: string;
  labels: Record<T, string>;
  current: T;
  href: (value: T) => string;
}) {
  return (
    <nav aria-label={label} className="flex flex-wrap gap-2">
      {(Object.keys(labels) as T[]).map((value) => (
        <Link
          key={value}
          href={href(value)}
          aria-current={value === current ? "page" : undefined}
          className={cn(
            "flex min-h-11 items-center rounded-full border px-4 text-sm font-medium",
            value === current
              ? "border-primary bg-primary-subtle text-primary"
              : "border-border text-text-secondary",
          )}
        >
          {labels[value]}
        </Link>
      ))}
    </nav>
  );
}

const oneOf = <T extends string>(labels: Record<T, string>, value: unknown, fallback: T): T =>
  typeof value === "string" && Object.hasOwn(labels, value) ? (value as T) : fallback;

export default async function LeaderboardPage({
  params,
  searchParams,
}: {
  params: Promise<{ profileKey: string }>;
  searchParams: Promise<{ window?: string | string[]; level?: string | string[]; filter?: string | string[] }>;
}) {
  const { profileKey } = await params;
  const search = await searchParams;
  const view = oneOf(windowLabels, search.window, "week");
  const level = oneOf(levelLabels, search.level, "all");
  const filter = oneOf<keyof typeof memberLabels>(memberLabels, search.filter, "all");
  const key = encodeURIComponent(profileKey);
  const path = `/career-profiles/${key}/leaderboard`;
  const query = (nextView: string, nextLevel: string, nextFilter: string) =>
    `?window=${nextView}&level=${nextLevel}${nextFilter === "following" ? "&filter=following" : ""}`;
  const href = (nextView: string, nextLevel: string, nextFilter: string) =>
    `${path}${query(nextView, nextLevel, nextFilter)}`;

  let board: LeaderboardBoard | null = null;
  let me: LeaderboardMe | null = null;
  let challenges: RivalChallengesView | null = null;
  try {
    [board, me, challenges] = await Promise.all([
      serverApiJson<LeaderboardBoard>(`/api/v1/leaderboards/${key}${query(view, level, filter)}`),
      serverApiJson<LeaderboardMe>("/api/v1/leaderboard/me").catch(() => null),
      serverApiJson<RivalChallengesView>("/api/v1/rival-challenges").catch(() => null),
    ]);
  } catch (error) {
    if (error instanceof UnauthorizedError) redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    if (error instanceof NotReadyError) return <ConnectingShell />;
    // An older API also answers 404, without this code; that is a load error.
    if (error instanceof ApiError && error.code === "CAREER_PROFILE_NOT_FOUND") notFound();
  }

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title={board ? `${board.profileName} leaderboard` : "Leaderboard"}
        description={profileKey === "engineering-manager" ? managerHelp : help}
      />
      {me?.nameResetPending && <NameResetNotice />}
      <ChallengeList challenges={challenges?.received ?? []} />
      <Tabs label="Time window" labels={windowLabels} current={view} href={(next) => href(next, level, filter)} />
      <Tabs label="Target level" labels={levelLabels} current={level} href={(next) => href(view, next, filter)} />
      <Tabs label="Members" labels={memberLabels} current={filter} href={(next) => href(view, level, next)} />
      <Card>
        <CardContent>
          {board ? (
            <BoardTable board={board} following={filter === "following"} />
          ) : (
            <p className="text-sm text-text-secondary">
              The leaderboard could not load.{" "}
              <a href={href(view, level, filter)} className="font-medium text-primary underline underline-offset-4">
                Retry
              </a>
            </p>
          )}
        </CardContent>
      </Card>
    </div>
  );
}
