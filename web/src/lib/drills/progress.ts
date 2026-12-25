import { apiFetch } from "@/lib/api/client";

import { drillRatingOptions, type DrillRating } from "./interview-drills";

const drillsStoragePrefix = "interview-drills-v1";

export type DrillProgressEntry = {
  rating: DrillRating;
  updatedAt: string;
  /** Set on a save response: when Today's review brings the drill back. */
  nextReviewAt?: string | null;
};

export type DrillProgress = Record<string, Record<string, DrillProgressEntry>>;

type DrillProgressRow = {
  profileKey: string;
  drillId: string;
  competencyKey?: string;
  rating: string;
  updatedAt: string;
  nextReviewAt?: unknown;
};

const validRatings = new Set<string>(drillRatingOptions.map((option) => option.value));

/** Removes every saved drill-progress key on this device, including the legacy unscoped key. */
export function clearAllDrillProgress(): void {
  if (typeof window === "undefined") return;

  try {
    const keys: string[] = [];
    for (let index = 0; index < window.localStorage.length; index += 1) {
      const key = window.localStorage.key(index);
      if (key?.startsWith(drillsStoragePrefix)) keys.push(key);
    }
    for (const key of keys) {
      window.localStorage.removeItem(key);
    }
  } catch {
    // Storage unavailable: nothing can be cleared.
  }
}

/** Loads the current user's ratings defensively; unknown or malformed rows are skipped. */
export async function loadDrillProgress(): Promise<DrillProgress> {
  const response = await apiFetch<unknown>("/api/v1/interview-drill-progress");
  if (!Array.isArray(response)) return {};

  const progress: DrillProgress = {};
  for (const entry of response) {
    if (!entry || typeof entry !== "object" || Array.isArray(entry)) continue;
    const row = entry as Partial<DrillProgressRow>;
    if (
      typeof row.profileKey !== "string" ||
      typeof row.drillId !== "string" ||
      typeof row.updatedAt !== "string" ||
      typeof row.rating !== "string" ||
      !validRatings.has(row.rating)
    ) {
      continue;
    }

    const profileProgress = (progress[row.profileKey] ??= {});
    profileProgress[row.drillId] = {
      rating: row.rating as DrillRating,
      updatedAt: row.updatedAt,
    };
  }

  return progress;
}

export async function saveDrillRating(
  profileKey: string,
  drillId: string,
  rating: DrillRating,
): Promise<DrillProgressEntry> {
  const response = await apiFetch<DrillProgressRow>(
    `/api/v1/interview-drill-progress/${encodeURIComponent(profileKey)}/${encodeURIComponent(drillId)}`,
    {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ rating }),
    },
  );
  return {
    rating: response.rating as DrillRating,
    updatedAt: response.updatedAt,
    nextReviewAt: typeof response.nextReviewAt === "string" ? response.nextReviewAt : null,
  };
}

export async function resetDrillProfileProgress(profileKey: string): Promise<void> {
  await apiFetch<void>(`/api/v1/interview-drill-progress/${encodeURIComponent(profileKey)}`, {
    method: "DELETE",
  });
}
