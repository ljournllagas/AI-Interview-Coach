import type { LeaderboardMe } from "./types";

/** What `GET /api/v1/leaderboard/me` returns for a user without a member row. */
export function leaderboardMe(overrides: Partial<LeaderboardMe> = {}): LeaderboardMe {
  return {
    noticeSeen: false,
    visible: true,
    nameOption: "generated",
    displayName: null,
    generatedName: null,
    nickname: null,
    email: "ada@example.com",
    googleName: "Ada Lovelace",
    googleNameDisabledReason: null,
    emailDisabledReason: null,
    nameValueMissing: false,
    nameResetPending: false,
    profiles: [],
    ...overrides,
  };
}
