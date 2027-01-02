// Which drill a Learning Plan item recalls in place on Today's review.

import type { LearningLevel } from "@/lib/career-profiles/types";
import { levelDistance } from "@/lib/drills/drill-levels";
import { drillRatingOptions, drillsForProfile, type DrillRating } from "@/lib/drills/interview-drills";
import type { DrillProgress } from "@/lib/drills/progress";

import type { ReviewItemView } from "./types";

const manilaDay = new Intl.DateTimeFormat("en-CA", {
  timeZone: "Asia/Manila",
  year: "numeric",
  month: "2-digit",
  day: "2-digit",
});

/** The Manila calendar day of an ISO timestamp as `YYYY-MM-DD`, or null when it can't be read. */
export function manilaDayKey(value: string | Date): string | null {
  const date = typeof value === "string" ? new Date(value) : value;
  if (Number.isNaN(date.getTime())) return null;
  return manilaDay.format(date);
}

/** True when a drill rating was saved on the given Manila day (`YYYY-MM-DD`). */
export function ratedOnDay(updatedAt: string | null | undefined, today: string): boolean {
  if (!updatedAt || !today) return false;
  return manilaDayKey(updatedAt) === today;
}

const validRatings = new Set<string>(drillRatingOptions.map((option) => option.value));

/**
 * Reads the drill-progress API body defensively for a Server Component; unknown or malformed rows
 * are skipped, as the client loader does.
 */
export function parseDrillProgressRows(value: unknown): DrillProgress {
  const progress: DrillProgress = {};
  if (!Array.isArray(value)) return progress;
  for (const entry of value) {
    if (!entry || typeof entry !== "object" || Array.isArray(entry)) continue;
    const row = entry as Record<string, unknown>;
    if (
      typeof row.profileKey !== "string" ||
      typeof row.drillId !== "string" ||
      typeof row.updatedAt !== "string" ||
      typeof row.rating !== "string" ||
      !validRatings.has(row.rating)
    ) {
      continue;
    }
    (progress[row.profileKey] ??= {})[row.drillId] = {
      rating: row.rating as DrillRating,
      updatedAt: row.updatedAt,
    };
  }
  return progress;
}

/** Weakest first: Needs practice, then never rated, then Solid, then Strong. */
const ratingRank: Record<DrillRating, number> = { "needs-practice": 0, solid: 2, strong: 3 };
const unratedRank = 1;

function drillKey(profileKey: string, drillId: string): string {
  return `${profileKey}\u0000${drillId}`;
}

/** When a drill was last rated, for "least recently practised first"; never or unreadable sorts first. */
function practisedAt(updatedAt: string | undefined): number {
  const time = updatedAt ? Date.parse(updatedAt) : Number.NaN;
  return Number.isNaN(time) ? Number.NEGATIVE_INFINITY : time;
}

export function planItemId(item: Pick<ReviewItemView, "source" | "itemKey">): string {
  return `${item.source}:${item.itemKey}`;
}

/**
 * Picks one drill for each Learning Plan item in the session, so the in-place recall stays retrieval:
 * - never a drill that is already in the session, as its own item or for an earlier plan item;
 * - never a drill rated today, so a plan recall can't overwrite today's rating;
 * - otherwise the drill of the competency closest to the learner's level (D-179), then the
 *   weakest-rated, least recently practised first.
 *
 * Without drill progress (null), only the session rule applies; the recall card still refuses to
 * overwrite a rating saved today. A plan item with no eligible drill maps to null: no in-place recall.
 */
export function assignPlanDrills(
  items: readonly ReviewItemView[],
  progress: DrillProgress | null,
  today: string,
  level: LearningLevel,
): Record<string, string | null> {
  const taken = new Set<string>();
  for (const item of items) {
    if (item.source === "drill" && item.profileKey && item.drillId) {
      taken.add(drillKey(item.profileKey, item.drillId));
    }
  }

  const assignments: Record<string, string | null> = {};
  for (const item of items) {
    if (item.source !== "learning_plan") continue;
    const profileKey = item.profileKey?.trim() ?? "";
    const competencyKey = item.competencyKey?.trim() ?? "";
    if (!profileKey || !competencyKey) {
      assignments[planItemId(item)] = null;
      continue;
    }
    const saved = progress?.[profileKey] ?? {};
    const candidates = drillsForProfile(profileKey)
      .map((drill, order) => ({
        drill,
        order,
        entry: saved[drill.id],
        distance: levelDistance(drill.id, level),
      }))
      .filter(
        ({ drill, entry }) =>
          drill.competencyKey === competencyKey &&
          !taken.has(drillKey(profileKey, drill.id)) &&
          !ratedOnDay(entry?.updatedAt, today),
      )
      .sort((a, b) => {
        if (a.distance !== b.distance) return a.distance < b.distance ? -1 : 1;
        const rankA = a.entry ? ratingRank[a.entry.rating] : unratedRank;
        const rankB = b.entry ? ratingRank[b.entry.rating] : unratedRank;
        if (rankA !== rankB) return rankA - rankB;
        const timeA = practisedAt(a.entry?.updatedAt);
        const timeB = practisedAt(b.entry?.updatedAt);
        if (timeA !== timeB) return timeA < timeB ? -1 : 1;
        return a.order - b.order;
      });
    const chosen = candidates[0]?.drill ?? null;
    if (chosen) taken.add(drillKey(profileKey, chosen.id));
    assignments[planItemId(item)] = chosen?.id ?? null;
  }
  return assignments;
}
