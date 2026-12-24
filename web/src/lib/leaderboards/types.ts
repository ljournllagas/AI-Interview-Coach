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
  blocked?: MemberRef[];
  following?: MemberRef[];
};

export type MemberRef = { memberId: string; name: string };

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
  /** Kudos of this week on the board's profile. */
  kudos?: number;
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
    openChallenges?: number;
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
  kudos?: number;
  kudosSent?: boolean;
  /** The passed challenges that the viewer can still send to this member. */
  challenges?: ChallengeOption[];
};

export type ChallengeOption = { key: string; title: string };

export type MemberCard = {
  memberId: string;
  name: string;
  /** yyyy-MM in Manila time. */
  joinedMonth: string;
  isViewer: boolean;
  profiles: MemberCardProfile[];
  following?: boolean;
};

export type ReceivedChallenge = {
  id: string;
  from: string;
  profileName: string;
  challengeKey: string;
  challengeTitle: string;
  expiresAt: string;
  cannotCount: "already_passed" | "solution_opened" | null;
};

export type SentChallenge = {
  id: string;
  to: string;
  profileName: string;
  challengeTitle: string;
  status: string;
  expiresAt: string;
};

export type RivalChallengesView = { received: ReceivedChallenge[]; sent: SentChallenge[] };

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
