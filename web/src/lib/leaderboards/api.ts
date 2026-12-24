import { apiFetch } from "@/lib/api/client";

import type { LeaderboardMe, LeaderboardMeUpdate, MemberCard, ScoreEventPage } from "./types";

const json = { "Content-Type": "application/json" };

export const getLeaderboardMe = () => apiFetch<LeaderboardMe>("/api/v1/leaderboard/me");

export const saveLeaderboardMe = (update: LeaderboardMeUpdate) =>
  apiFetch<LeaderboardMe>("/api/v1/leaderboard/me", {
    method: "PUT",
    headers: json,
    body: JSON.stringify(update),
  });

export const getMemberCard = (memberId: string) =>
  apiFetch<MemberCard>(`/api/v1/leaderboard-members/${encodeURIComponent(memberId)}`);

export const reportMemberName = (memberId: string, name: string) =>
  apiFetch<void>(`/api/v1/leaderboard-members/${encodeURIComponent(memberId)}/report`, {
    method: "POST",
    headers: json,
    body: JSON.stringify({ name }),
  });

export const getScoreEvents = (cursor?: string) =>
  apiFetch<ScoreEventPage>(
    `/api/v1/leaderboard/me/score-events${cursor ? `?cursor=${encodeURIComponent(cursor)}` : ""}`,
  );
