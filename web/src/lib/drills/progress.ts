import { drillRatingOptions, type DrillRating } from "./interview-drills";

const drillsStoragePrefix = "interview-drills-v1";

export type DrillProgressEntry = {
  rating: DrillRating;
  updatedAt: string;
};

export type DrillProgress = Record<string, Record<string, DrillProgressEntry>>;

const validRatings = new Set<string>(drillRatingOptions.map((option) => option.value));

/** Per-account localStorage key; the account key is a non-PII hash from the server. */
export function drillsStorageKey(accountKey: string): string {
  return `${drillsStoragePrefix}:${accountKey}`;
}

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

/** Reads saved ratings defensively; a corrupt or unavailable store starts empty. */
export function readDrillProgress(accountKey: string): DrillProgress {
  if (typeof window === "undefined") return {};

  try {
    const raw = window.localStorage.getItem(drillsStorageKey(accountKey));
    if (!raw) return {};
    const parsed: unknown = JSON.parse(raw);
    if (!parsed || typeof parsed !== "object" || Array.isArray(parsed)) return {};

    const result: DrillProgress = {};
    for (const [profileKey, value] of Object.entries(parsed as Record<string, unknown>)) {
      if (!value || typeof value !== "object" || Array.isArray(value)) continue;
      const entries: Record<string, DrillProgressEntry> = {};
      for (const [drillId, entry] of Object.entries(value as Record<string, unknown>)) {
        if (!entry || typeof entry !== "object" || Array.isArray(entry)) continue;
        const record = entry as Record<string, unknown>;
        if (typeof record.rating !== "string" || !validRatings.has(record.rating)) continue;
        entries[drillId] = {
          rating: record.rating as DrillRating,
          updatedAt: typeof record.updatedAt === "string" ? record.updatedAt : "",
        };
      }
      if (Object.keys(entries).length > 0) result[profileKey] = entries;
    }

    return result;
  } catch {
    return {};
  }
}

export function writeDrillProgress(accountKey: string, progress: DrillProgress): void {
  if (typeof window === "undefined") return;

  try {
    window.localStorage.setItem(drillsStorageKey(accountKey), JSON.stringify(progress));
  } catch {
    // Private browsing or full storage: keep the ratings for this session.
  }
}

export function recordDrillRating(
  progress: DrillProgress,
  profileKey: string,
  drillId: string,
  rating: DrillRating,
  updatedAt = new Date().toISOString(),
): DrillProgress {
  return {
    ...progress,
    [profileKey]: {
      ...(progress[profileKey] ?? {}),
      [drillId]: { rating, updatedAt },
    },
  };
}

export function resetProfileDrillProgress(
  progress: DrillProgress,
  profileKey: string,
): DrillProgress {
  const next = { ...progress };
  delete next[profileKey];
  return next;
}
