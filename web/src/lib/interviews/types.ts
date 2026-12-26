import type { DesignBoard } from "./design-board";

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

export type InterviewFormat = "standard" | "design_round";

export type DesignStageView = {
  key: string;
  /** Null for the summary stage, which ends with the Interview. */
  endsAtSecond: number | null;
};

export type DesignRoundView = {
  title: string;
  goal: string;
  context: string;
  stages: DesignStageView[];
};

export type DesignAvailability = { careerProfileKey: string; levels: string[] };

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
  jobDescriptionVersionId: string | null;
  jobDescriptionId: string | null;
  jobDescriptionName: string | null;
  jobDescriptionVersionNumber: number | null;
  resumeVersionId: string | null;
  resumeId: string | null;
  resumeName: string | null;
  resumeVersionNumber: number | null;
  resumeExpiresAt: string | null;
  format?: InterviewFormat;
  designRound?: DesignRoundView | null;
};

export type InterviewHistoryItem = {
  id: string;
  status: InterviewStatus;
  careerProfileKey: string;
  careerProfileDisplayName: string;
  targetLevel: InterviewLevel;
  mode: InterviewMode;
  channel: InterviewChannel;
  durationLimitMinutes: number;
  activeSeconds: number;
  closedAt: string | null;
  createdAt: string;
  updatedAt: string;
  reportStatus: "pending" | "completed" | "failed" | null;
  jobDescriptionVersionId: string | null;
  jobDescriptionName: string | null;
  jobDescriptionVersionNumber: number | null;
  resumeVersionId: string | null;
  resumeName: string | null;
  resumeVersionNumber: number | null;
  resumeExpiresAt: string | null;
  format?: InterviewFormat;
};

export type ComparableInterview = {
  interviewId: string;
  endedAt: string;
  overall: number;
};

export type TurnHint = {
  id: string;
  hintId: string;
  level: 1 | 2 | 3;
  text: string;
  createdAt: string;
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
  hints: TurnHint[];
  isHinted: boolean;
  /** The stage of a design round; null or missing in a standard Interview. */
  stage?: string | null;
  /** The design board sent with this answer. */
  board?: DesignBoard | null;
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

export type TranscriptSegmentResponse = {
  envelope: InterviewEnvelope;
  voiceContext: string | null;
};

export type LiveTokenView = {
  token: string;
  model: string;
  websocketUrl: string;
  expiresAt: string;
  newSessionExpiresAt: string;
};

export type CreateInterviewInput = {
  careerProfileKey: string;
  targetLevel: InterviewLevel;
  jobDescriptionVersionId?: string | null;
  resumeVersionId?: string | null;
  targetRoleTitle?: string | null;
  mode: InterviewMode;
  channel: InterviewChannel;
  durationLimitMinutes: number;
  format?: InterviewFormat;
};

export type AnswerInput = {
  answerId: string;
  text?: string;
};

export type ReportDimension = {
  key: string;
  displayName: string;
  score: number | null;
  assessed: boolean;
  weight: number;
  evidence: string;
};

export type StarPart = { rating: "missing" | "weak" | "clear"; evidence: string };

export type Star = {
  situation: StarPart;
  task: StarPart;
  action: StarPart;
  result: StarPart;
  ownership: "own" | "mixed" | "team" | null;
  measurableResult: boolean | null;
  completeness: number;
};

export type ReportEvaluation = {
  turnId: string;
  sequence: number;
  question: string;
  judgedLevel: string;
  competencyKey: string;
  dimensions: Omit<ReportDimension, "weight">[];
  strengths: string[];
  weaknesses: string[];
  improvedAnswer: string;
  directive: { type: string; competencyKey: string | null; note: string | null };
  isHinted: boolean;
  star?: Star | null;
  scoreCheck?: ScoreCheck | null;
  firstCheckOutdated?: boolean;
  /** The stage of a design round question. */
  stage?: string | null;
  board?: DesignBoard | null;
};

export type DesignCheckItem = {
  id: string;
  text: string;
  stage: string;
  competencyKey: string;
  status: "met" | "partial" | "missing";
  evidence: string;
};

export type ScoreCheckSide = {
  dimensions: ReportEvaluation["dimensions"];
  strengths: string[];
  weaknesses: string[];
  overall: number | null;
};

export type ScoreCheck = {
  turnId: string;
  reason: string;
  first: ScoreCheckSide;
  second: ScoreCheckSide;
  agreement: "agree" | "differ" | "not_comparable";
  createdAt: string;
  firstCheckOutdated: boolean;
};

/** The stored report document; the server computes overall, coverage and improved answers. */
export type InterviewReportDocument = {
  overall: number;
  assessedLevel: string;
  dimensions: ReportDimension[];
  strengths: string[];
  weaknesses: string[];
  improvedAnswers: { turnId: string; example: string }[];
  recommendedPractice: string;
  coverage: { coveredCompetencies: string[]; missedCompetencies: string[] };
  /** Only a design round has one. */
  designCheck?: { ran: boolean; items: DesignCheckItem[] } | null;
};

export type InterviewReportView = {
  id: string;
  interviewId: string;
  version: number;
  status: "pending" | "completed" | "failed";
  assessedLevel: string | null;
  coveragePartial: boolean;
  report: InterviewReportDocument | null;
  evaluations: ReportEvaluation[];
  comparable: ComparableInterview[];
  createdAt: string;
  updatedAt: string;
  signalPoints?: { earned: number; counted: boolean; newTier?: string | null } | null;
  format?: InterviewFormat;
};

/** Only complete returns this shape; the other lifecycle routes keep InterviewEnvelope. */
export type CompleteInterviewResponse = {
  interview: InterviewDetail;
  latestTurn: TurnView | null;
  ended: boolean;
  reportStatus: "pending" | "completed" | "failed" | null;
};
