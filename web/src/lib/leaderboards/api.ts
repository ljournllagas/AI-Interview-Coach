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

const member = (memberId: string, action: string) =>
  `/api/v1/leaderboard-members/${encodeURIComponent(memberId)}/${action}`;

const kudos = (memberId: string, profileKey: string) =>
  `${member(memberId, "kudos")}?profile=${encodeURIComponent(profileKey)}`;

export const sendKudos = (memberId: string, profileKey: string) =>
  apiFetch<void>(kudos(memberId, profileKey), { method: "POST" });

export const takeBackKudos = (memberId: string, profileKey: string) =>
  apiFetch<void>(kudos(memberId, profileKey), { method: "DELETE" });

export const follow = (memberId: string) => apiFetch<void>(member(memberId, "follow"), { method: "PUT" });

export const unfollow = (memberId: string) => apiFetch<void>(member(memberId, "follow"), { method: "DELETE" });

export const block = (memberId: string) => apiFetch<void>(member(memberId, "block"), { method: "PUT" });

export const unblock = (memberId: string) => apiFetch<void>(member(memberId, "block"), { method: "DELETE" });

export const sendChallenge = (memberId: string, profileKey: string, challengeKey: string) =>
  apiFetch<void>("/api/v1/rival-challenges", {
    method: "POST",
    headers: json,
    body: JSON.stringify({ memberId, profileKey, challengeKey }),
  });

export const declineChallenge = (id: string) =>
  apiFetch<void>(`/api/v1/rival-challenges/${encodeURIComponent(id)}/decline`, { method: "POST" });

export const reportMemberName = (memberId: string, name: string) =>
  apiFetch<void>(member(memberId, "report"), {
    method: "POST",
    headers: json,
    body: JSON.stringify({ name }),
  });

export const getScoreEvents = (cursor?: string) =>
  apiFetch<ScoreEventPage>(
    `/api/v1/leaderboard/me/score-events${cursor ? `?cursor=${encodeURIComponent(cursor)}` : ""}`,
  );
