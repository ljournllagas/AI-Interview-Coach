// Self-rated practice per competency, from Interview Drill and Prep Bank ratings. This is the
// learner's own judgement: it never feeds mastery, Proficiency or scores.

import { interviewDrillHref } from "@/lib/career-profiles/links";

export type SelfRatedCompetency = {
  competencyKey: string;
  practised: number;
  needsPractice: number;
  weakDrills: number;
  weakQuestions: number;
  lastRatedAt: number;
  /** The least recently rated "Needs practice" item of each kind. */
  weakDrillId: string | null;
  weakQuestionId: string | null;
};

const kinds = [
  { idField: "drillId", ratings: ["needs-practice", "solid", "strong"] },
  { idField: "questionId", ratings: ["needs-practice", "got-it"] },
] as const;

/**
 * One entry per rated competency of the profile, weakest first: most "Needs practice", then most
 * recently rated. Unrated and malformed rows are skipped. Null when either response is not a list
 * (a failed fetch), because half the counts would mislead.
 */
export function selfRatedPractice(
  profileKey: string,
  drillRows: unknown,
  prepRows: unknown,
): SelfRatedCompetency[] | null {
  if (!Array.isArray(drillRows) || !Array.isArray(prepRows)) return null;

  const byKey = new Map<string, SelfRatedCompetency>();
  const oldestWeak = new Map<string, number>();

  [drillRows, prepRows].forEach((rows: unknown[], kind) => {
    const { idField, ratings } = kinds[kind];
    for (const value of rows) {
      if (!value || typeof value !== "object" || Array.isArray(value)) continue;
      const row = value as Record<string, unknown>;
      const id = row[idField];
      const { competencyKey, rating, updatedAt } = row;
      if (
        row.profileKey !== profileKey ||
        typeof id !== "string" ||
        typeof competencyKey !== "string" ||
        !competencyKey ||
        typeof updatedAt !== "string" ||
        !(ratings as readonly unknown[]).includes(rating)
      ) {
        continue;
      }

      const entry = byKey.get(competencyKey) ?? {
        competencyKey,
        practised: 0,
        needsPractice: 0,
        weakDrills: 0,
        weakQuestions: 0,
        lastRatedAt: 0,
        weakDrillId: null,
        weakQuestionId: null,
      };
      byKey.set(competencyKey, entry);
      const ratedAt = Date.parse(updatedAt) || 0;
      entry.practised += 1;
      entry.lastRatedAt = Math.max(entry.lastRatedAt, ratedAt);
      if (rating !== "needs-practice") continue;

      entry.needsPractice += 1;
      if (kind === 0) entry.weakDrills += 1;
      else entry.weakQuestions += 1;
      const slot = `${kind}:${competencyKey}`;
      if (ratedAt < (oldestWeak.get(slot) ?? Number.POSITIVE_INFINITY)) {
        oldestWeak.set(slot, ratedAt);
        if (kind === 0) entry.weakDrillId = id;
        else entry.weakQuestionId = id;
      }
    }
  });

  return [...byKey.values()].sort(
    (a, b) =>
      b.needsPractice - a.needsPractice ||
      b.lastRatedAt - a.lastRatedAt ||
      a.competencyKey.localeCompare(b.competencyKey),
  );
}

/** The weakest competency, or null when nothing is rated "Needs practice". */
export function weakestSpot(
  practice: readonly SelfRatedCompetency[] | null,
): SelfRatedCompetency | null {
  const first = practice?.[0];
  return first && first.needsPractice > 0 ? first : null;
}

/** Straight to the weak item: the drill when there is one, else the Prep Bank question. */
export function weakSpotHref(profileKey: string, spot: SelfRatedCompetency): string {
  return spot.weakDrillId
    ? interviewDrillHref(profileKey, spot.weakDrillId)
    : `/drills?view=prep-bank&profile=${encodeURIComponent(profileKey)}&question=${encodeURIComponent(spot.weakQuestionId ?? "")}`;
}

export function selfRatedCounts(practised: number, needsPractice: number): string {
  return `${practised} practiced, ${needsPractice} ${needsPractice === 1 ? "needs" : "need"} practice`;
}
