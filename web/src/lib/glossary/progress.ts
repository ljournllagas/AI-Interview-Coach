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
};

const progressRatings = new Set<string>(["needs-practice", "got-it"]);

function invalidProgressResponse(): Error {
  return new Error("Invalid glossary progress response.");
}

function parseSavedEntry(value: unknown, termId: string): GlossaryProgressEntry {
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
  return {
    rating: record.rating as GlossaryProgressRating | null,
    ratedAt: record.ratedAt,
    saved: record.saved,
    updatedAt: record.updatedAt,
  };
}

export async function loadGlossaryProgress(): Promise<GlossaryProgress> {
  const payload = await apiFetch<unknown>("/api/v1/glossary-progress");
  return normalizeGlossaryProgress(payload);
}

export async function saveGlossaryProgress(
  termId: string,
  input: GlossaryProgressInput,
): Promise<GlossaryProgressEntry> {
  const payload = await apiFetch<unknown>(
    `/api/v1/glossary-progress/${encodeURIComponent(termId)}`,
    {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ rating: input.rating, saved: input.saved }),
    },
  );
  return parseSavedEntry(payload, termId);
}
