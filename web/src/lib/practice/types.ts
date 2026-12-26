// The /api/v1/practice-drills shapes, matching camelCase JSON.
import type { DesignBoard } from "@/lib/interviews/design-board";
import type { ReportDimension, Star } from "@/lib/interviews/types";

export type PracticeDrillStatus = "ready" | "answered" | "evaluated";

export type PracticeDrillDimension = Pick<
  ReportDimension,
  "key" | "displayName" | "score" | "assessed" | "evidence"
>;

export type PracticeDrillEvaluation = {
  dimensions: PracticeDrillDimension[];
  strengths: string[];
  weaknesses: string[];
  improvedAnswer: string;
  star?: Star | null;
};

export type PracticeDrillOriginal = {
  answer: string;
  evaluation: PracticeDrillEvaluation;
};

export type PracticeDrillSourceKind = "interview" | "prep_brief" | "job_interview";

export type PracticeDrillView = {
  id: string;
  status: PracticeDrillStatus;
  sourceKind: PracticeDrillSourceKind;
  sourceInterviewId: string | null;
  sourceTurnId: string | null;
  sourcePrepBriefId: string | null;
  sourceQuestionIndex: number | null;
  sourceJobDescriptionId: string | null;
  sourceJobInterviewId: string | null;
  sourceJobInterviewQuestionId: string | null;
  sourceInterviewTitle: string;
  careerProfileKey: string;
  careerProfileDisplayName: string;
  profileVersionNumber: number;
  competencyKey: string;
  competencyDisplayName: string;
  question: string;
  questionType: string;
  targetLevel: string;
  judgedLevel: string;
  answer: string | null;
  answerId: string | null;
  answeredAt: string | null;
  evaluatedAt: string | null;
  evaluation: PracticeDrillEvaluation | null;
  original: PracticeDrillOriginal | null;
  createdAt: string;
  updatedAt: string;
  /** Only a drill from a design round Turn. */
  design?: { title: string; goal: string } | null;
  /** The design board of the original answer, read-only. */
  originalBoard?: DesignBoard | null;
};
