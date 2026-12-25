import { apiFetch } from "@/lib/api/client";

import {
  normalizeGlossaryProgress,
  type GlossaryProgress,
  type GlossaryProgressEntry,
  type GlossaryProgressRating,
} from "./types";

export type GlossaryProgressInput = {
  rating: GlossaryProgressRating | null;
  saved: boolean;
  /** True only when the learner rated just now, so the same rating reschedules. */
  rated?: boolean;
};

const progressRatings = new Set<string>(["needs-practice", "got-it"]);

/** A saved entry, plus when Today's review brings the term back (when the API says so). */
export type SavedGlossaryProgress = GlossaryProgressEntry & { nextReviewAt?: string };

function invalidProgressResponse(): Error {
  return new Error("Invalid glossary progress response.");
}

function parseSavedEntry(value: unknown, termId: string): SavedGlossaryProgress {
  if (!value || typeof value !== "object" || Array.isArray(value)) {
    throw invalidProgressResponse();
  }
  const record = value as Record<string, unknown>;
  if (typeof record.termId !== "string" || record.termId !== termId) {
    throw invalidProgressResponse();
  }
  const ratingValid =
    record.rating === null ||
    (typeof record.rating === "string" && progressRatings.has(record.rating));
  if (!ratingValid) throw invalidProgressResponse();
  if (record.ratedAt !== null && typeof record.ratedAt !== "string") {
    throw invalidProgressResponse();
  }
  if (typeof record.saved !== "boolean") throw invalidProgressResponse();
  if (typeof record.updatedAt !== "string" || record.updatedAt.trim().length === 0) {
    throw invalidProgressResponse();
  }
  const { nextReviewAt } = record;
  return {
    rating: record.rating as GlossaryProgressRating | null,
    ratedAt: record.ratedAt,
    saved: record.saved,
    updatedAt: record.updatedAt,
    // Optional: the rating is saved even when the date is missing or unreadable.
    ...(typeof nextReviewAt === "string" && !Number.isNaN(Date.parse(nextReviewAt))
      ? { nextReviewAt }
      : {}),
  };
}

export async function loadGlossaryProgress(): Promise<GlossaryProgress> {
  const payload = await apiFetch<unknown>("/api/v1/glossary-progress");
  return normalizeGlossaryProgress(payload);
}

export async function saveGlossaryProgress(
  termId: string,
  input: GlossaryProgressInput,
): Promise<SavedGlossaryProgress> {
  const payload = await apiFetch<unknown>(
    `/api/v1/glossary-progress/${encodeURIComponent(termId)}`,
    {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ rating: input.rating, saved: input.saved, rated: input.rated }),
    },
  );
  return parseSavedEntry(payload, termId);
}
