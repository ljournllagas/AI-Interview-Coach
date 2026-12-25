// Shapes for /api/v1/interview-prep/{profileKey} and /api/v1/prep-bank-progress, matching camelCase JSON.

import type { LearningLevel } from "@/lib/career-profiles/types";

export type PrepBankLevel = LearningLevel;

export type PrepBankSource = {
  title: string;
  publisher: string;
  url: string;
};

export type PrepBankItem = {
  id: string;
  competencyKey: string;
  competencyDisplayName: string;
  level: PrepBankLevel | string;
  question: string;
  modelAnswer: string;
  rubricSignal: string;
  source: PrepBankSource;
};

export type PrepBank = {
  profileKey: string;
  profileVersion: number;
  items: PrepBankItem[];
};

export type PrepBankRating = "needs-practice" | "got-it";

export type PrepBankStatus = "not-practiced" | "needs-review" | "strong";

export type PrepBankProgressRow = {
  profileKey: string;
  profileVersion: number;
  questionId: string;
  competencyKey: string;
  rating: PrepBankRating | null;
  answerDraft: string | null;
  saved: boolean;
  updatedAt: string;
};

export type PrepBankProgressEntry = {
  rating: PrepBankRating | null;
  answerDraft: string | null;
  saved: boolean;
  updatedAt: string | null;
  /** Set on a save response: when Today's review brings the question back. */
  nextReviewAt?: string | null;
};

export const EMPTY_PREP_BANK_PROGRESS_ENTRY: PrepBankProgressEntry = {
  rating: null,
  answerDraft: null,
  saved: false,
  updatedAt: null,
};

export type PrepBankProgress = Record<string, Record<string, PrepBankProgressEntry>>;

export type PrepBankProgressInput = {
  rating: PrepBankRating | null;
  answerDraft: string | null;
  saved: boolean;
  /** Only on an explicit rating: restarts the review date even when the rating is unchanged. */
  rated?: boolean;
};

export const PrepBankDraftMaxLength = 2000;

export function prepBankStatus(rating: PrepBankRating | null): PrepBankStatus {
  if (rating === "needs-practice") return "needs-review";
  if (rating === "got-it") return "strong";
  return "not-practiced";
}

export function prepBankStatusLabel(rating: PrepBankRating | null): string {
  // The pill shows the same words as the rating button that set it (ROUND2 vocabulary).
  if (rating === "needs-practice") return "Needs practice";
  if (rating === "got-it") return "Got it";
  return "Not practiced";
}

export function prepBankStatusTone(rating: PrepBankRating | null): "neutral" | "warning" | "success" {
  if (rating === "needs-practice") return "warning";
  if (rating === "got-it") return "success";
  return "neutral";
}
