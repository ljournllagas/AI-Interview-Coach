import { apiFetch } from "@/lib/api/client";

import type {
  PrepBankProgress,
  PrepBankProgressEntry,
  PrepBankProgressInput,
  PrepBankRating,
} from "./types";

type RawProgressRow = {
  profileKey?: unknown;
  questionId?: unknown;
  rating?: unknown;
  answerDraft?: unknown;
  saved?: unknown;
  updatedAt?: unknown;
  nextReviewAt?: unknown;
};

function isRating(value: unknown): value is PrepBankRating {
  return value === "needs-practice" || value === "got-it";
}

function parseEntry(row: RawProgressRow): PrepBankProgressEntry | null {
  const rating = row.rating;
  if (rating !== null && !isRating(rating)) return null;
  if (row.answerDraft !== null && typeof row.answerDraft !== "string") return null;
  if (typeof row.saved !== "boolean") return null;
  if (typeof row.updatedAt !== "string") return null;
  return {
    rating,
    answerDraft: row.answerDraft,
    saved: row.saved,
    updatedAt: row.updatedAt,
  };
}

/** Loads the current user's Prep Bank progress defensively; malformed rows are skipped. */
export async function loadPrepBankProgress(): Promise<PrepBankProgress> {
  const response = await apiFetch<unknown>("/api/v1/prep-bank-progress");
  if (!Array.isArray(response)) return {};

  const progress: PrepBankProgress = {};
  for (const value of response) {
    if (!value || typeof value !== "object" || Array.isArray(value)) continue;
    const row = value as RawProgressRow;
    if (typeof row.profileKey !== "string" || typeof row.questionId !== "string") continue;
    const entry = parseEntry(row);
    if (!entry) continue;
    const profileProgress = (progress[row.profileKey] ??= {});
    profileProgress[row.questionId] = entry;
  }

  return progress;
}

export async function savePrepBankProgress(
  profileKey: string,
  questionId: string,
  input: PrepBankProgressInput,
): Promise<PrepBankProgressEntry> {
  const response = await apiFetch<RawProgressRow>(
    `/api/v1/prep-bank-progress/${encodeURIComponent(profileKey)}/${encodeURIComponent(questionId)}`,
    {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(input),
    },
  );
  const entry = parseEntry(response ?? {});
  if (!entry) {
    throw new Error("Invalid prep bank progress response.");
  }
  const { nextReviewAt } = response;
  return { ...entry, nextReviewAt: typeof nextReviewAt === "string" ? nextReviewAt : null };
}
