import { apiFetch } from "@/lib/api/client";

import {
  normalizeAnswerCoachEvaluations,
  parseAnswerCoachEvaluation,
  type AnswerCoachEvaluation,
  type AnswerCoachEvaluations,
  type AnswerCoachSource,
} from "./types";

const invalidResponse = "Invalid answer coach response.";

export type AnswerCoachFeedbackInput = {
  answerId: string;
  answer: string;
  question?: string;
};

export async function loadAnswerCoachEvaluations(): Promise<AnswerCoachEvaluations> {
  const payload = await apiFetch<unknown>("/api/v1/answer-coach/evaluations");
  if (!Array.isArray(payload)) throw new Error(invalidResponse);
  return normalizeAnswerCoachEvaluations(payload);
}

export async function requestAnswerCoachFeedback(
  source: AnswerCoachSource,
  profileKey: string,
  sourceItemId: string,
  input: AnswerCoachFeedbackInput,
): Promise<AnswerCoachEvaluation> {
  const segment = source === "prep_bank" ? "prep-bank" : "interview-drills";
  const body =
    source === "prep_bank"
      ? { answerId: input.answerId, answer: input.answer }
      : { answerId: input.answerId, answer: input.answer, question: input.question };
  const payload = await apiFetch<unknown>(
    `/api/v1/answer-coach/${segment}/${encodeURIComponent(profileKey)}/${encodeURIComponent(sourceItemId)}/evaluations`,
    {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(body),
    },
  );
  const evaluation = parseAnswerCoachEvaluation(payload);
  if (
    !evaluation ||
    evaluation.source !== source ||
    evaluation.profileKey !== profileKey ||
    evaluation.sourceItemId !== sourceItemId ||
    canonicalAnswerId(evaluation.answerId) !== canonicalAnswerId(input.answerId)
  ) {
    throw new Error(invalidResponse);
  }

  return evaluation;
}

function canonicalAnswerId(value: string): string {
  return value.trim().toLowerCase();
}
