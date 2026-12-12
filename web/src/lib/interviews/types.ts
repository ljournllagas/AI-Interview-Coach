// The /api/v1/interviews shapes, matching the API's camelCase JSON.

export type InterviewStatus =
  | "ready"
  | "active"
  | "paused"
  | "interrupted"
  | "expired"
  | "ended"
  | "abandoned";

export type InterviewMode = "interview" | "learning";

export type InterviewChannel = "text" | "voice";

export type InterviewLevel = "junior" | "mid" | "senior" | "architect" | "ai_assessed";

export const openInterviewStatuses: readonly InterviewStatus[] = [
  "ready",
  "active",
  "paused",
  "interrupted",
];

export type BudgetStatus = {
  capPhp: number;
  spentPhp: number;
  reservedPhp: number;
  remainingPhp: number;
  warning: boolean;
};

export type InterviewCoverage = {
  competencyKey: string;
  displayName: string;
  weight: number;
  minutes: number;
};

export type InterviewDetail = {
  id: string;
  status: InterviewStatus;
  pausedReason: "budget" | null;
  careerProfileKey: string;
  profileVersionNumber: number;
  rubricVersion: string;
  targetLevel: InterviewLevel;
  startingLevel: Exclude<InterviewLevel, "ai_assessed">;
  targetRoleTitle: string;
  mode: InterviewMode;
  channel: InterviewChannel;
  durationLimitMinutes: number;
  activeSeconds: number;
  coverage: InterviewCoverage[];
  reservationPhp: number;
  createdAt: string;
  startedAt: string | null;
  endedAt: string | null;
  abandonedAt: string | null;
  expiredAt: string | null;
  lastSeenAt: string | null;
};

export type InterviewSummary = {
  id: string;
  status: InterviewStatus;
  careerProfileKey: string;
  targetLevel: InterviewLevel;
  mode: InterviewMode;
  channel: InterviewChannel;
  durationLimitMinutes: number;
  activeSeconds: number;
  createdAt: string;
  updatedAt: string;
};

export type TurnView = {
  id: string;
  sequence: number;
  question: string;
  answer: string | null;
  answerId: string | null;
  competencyKey: string;
  isFollowUp: boolean;
  questionType: string;
  createdAt: string;
  answeredAt: string | null;
};

export type TranscriptView = {
  interview: InterviewDetail;
  turns: TurnView[];
};

export type InterviewEnvelope = {
  interview: InterviewDetail;
  latestTurn: TurnView | null;
  ended: boolean;
};

export type CreateInterviewInput = {
  careerProfileKey: string;
  targetLevel: InterviewLevel;
  jobDescriptionVersionId?: string | null;
  resumeVersionId?: string | null;
  targetRoleTitle?: string | null;
  mode: InterviewMode;
  channel: "text";
  durationLimitMinutes: number;
};

export type AnswerInput = {
  answerId: string;
  text?: string;
};
