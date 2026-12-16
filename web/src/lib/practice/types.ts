// The /api/v1/practice-drills shapes, matching camelCase JSON.
import type { ReportDimension } from "@/lib/interviews/types";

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
};

export type PracticeDrillOriginal = {
  answer: string;
  evaluation: PracticeDrillEvaluation;
};

export type PracticeDrillView = {
  id: string;
  status: PracticeDrillStatus;
  sourceInterviewId: string;
  sourceTurnId: string;
  sourceInterviewTitle: string;
  careerProfileKey: string;
  careerProfileDisplayName: string;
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
};
