import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";

import type { CodingLanguage, CodingSolutionView } from "./types";

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null;
}

function isNonBlankString(value: unknown): value is string {
  return typeof value === "string" && value.trim().length > 0;
}

function isLanguage(value: unknown): value is CodingLanguage {
  return value === "csharp" || value === "python";
}

export async function loadChallengeSolution(challengeKey: string): Promise<CodingSolutionView> {
  const path = `/api/v1/coding-challenges/${encodeURIComponent(challengeKey)}/solution`;
  const data = await apiFetch<unknown>(path);

  if (!isRecord(data)) {
    throw new Error("Malformed coding solution response.");
  }

  const { challengeKey: key, language, referenceSolution, explanation, timeComplexity, spaceComplexity } = data;
  if (
    !isNonBlankString(key) ||
    !isLanguage(language) ||
    !isNonBlankString(referenceSolution) ||
    !isNonBlankString(explanation) ||
    !isNonBlankString(timeComplexity) ||
    !isNonBlankString(spaceComplexity)
  ) {
    throw new Error("Malformed coding solution response.");
  }

  return {
    challengeKey: key,
    language,
    referenceSolution,
    explanation,
    timeComplexity,
    spaceComplexity,
  };
}

export function isSolutionLockedError(error: unknown): boolean {
  return error instanceof ApiError && error.code === "CODING_SOLUTION_LOCKED";
}
