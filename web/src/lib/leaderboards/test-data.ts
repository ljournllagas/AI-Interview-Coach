import type { LeaderboardBoard, LeaderboardMe, LeaderboardRow } from "./types";

/** What `GET /api/v1/leaderboard/me` returns for a user without a member row. */
export function leaderboardMe(overrides: Partial<LeaderboardMe> = {}): LeaderboardMe {
  return {
    noticeSeen: false,
    visible: false,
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

export function leaderboardRow(overrides: Partial<LeaderboardRow> = {}): LeaderboardRow {
  return { rank: 1, memberId: "m-1", name: "Grace", tier: "Silver", points: 90, isViewer: false, ...overrides };
}

export function leaderboardBoard(overrides: Partial<LeaderboardBoard> = {}): LeaderboardBoard {
  return {
    profileKey: "dotnet-backend-engineer",
    profileName: ".NET Backend Engineer",
    window: "week",
    level: "all",
    rows: [leaderboardRow()],
    viewer: null,
    viewerState: "listed",
    ...overrides,
  };
}
