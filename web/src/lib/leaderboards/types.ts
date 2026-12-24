/** These mirror the records in LeaderboardContracts.cs. */
export type NameOption = "generated" | "nickname" | "google_name" | "email";
export type NameChoice = { visible: boolean; nameOption: NameOption; nickname: string };

export type LeaderboardProfileState = {
  profileKey: string;
  displayName: string;
  visible: boolean;
  weekPoints: number;
  allPoints: number;
  tier: string;
};

export type LeaderboardMe = {
  noticeSeen: boolean;
  visible: boolean;
  nameOption: NameOption;
  displayName: string | null;
  generatedName: string | null;
  nickname: string | null;
  email: string;
  googleName: string | null;
  googleNameDisabledReason: string | null;
  emailDisabledReason: string | null;
  nameValueMissing: boolean;
  nameResetPending: boolean;
  profiles: LeaderboardProfileState[];
};

/** A field that is absent does not change. */
export type LeaderboardMeUpdate = {
  visible?: boolean;
  profileVisibility?: Record<string, boolean>;
  nameOption?: NameOption;
  nickname?: string;
  confirmNotice?: boolean;
  dismissNameReset?: boolean;
};

export type LeaderboardRow = {
  rank: number | null;
  memberId: string;
  name: string;
  tier: string;
  points: number;
  isViewer: boolean;
};

export type LeaderboardBoard = {
  profileKey: string;
  profileName: string;
  window: string;
  level: string;
  rows: LeaderboardRow[];
  viewer: {
    row: LeaderboardRow;
    hidden: boolean;
    nextAbove: { points: number; name: string } | null;
  } | null;
  viewerState: "listed" | "hidden" | "not_selected" | "no_member";
};

export type MemberCardWindow = { points: number; rank: number | null };

export type MemberCardProfile = {
  profileKey: string;
  displayName: string;
  tier: string;
  nextTier: string | null;
  pointsToNextTier: number | null;
  codingPasses: number;
  interviews: number;
  week: MemberCardWindow;
  all: MemberCardWindow;
};

export type MemberCard = {
  memberId: string;
  name: string;
  /** yyyy-MM in Manila time. */
  joinedMonth: string;
  isViewer: boolean;
  profiles: MemberCardProfile[];
};

export type ScoreEvent = {
  id: string;
  source: string;
  careerProfileKey: string;
  careerProfileName: string;
  points: number;
  counted: boolean;
  earnedAt: string;
};

export type ScoreEventPage = { items: ScoreEvent[]; nextCursor: string | null };
