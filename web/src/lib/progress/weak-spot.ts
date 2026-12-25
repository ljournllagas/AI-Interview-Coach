// Self-rated practice per competency, from Interview Drill, Prep Bank and Glossary ratings and
// Coding Lab results. It is practice signal only: it never feeds mastery, Proficiency or scores.

import {
  codingChallengeHref,
  glossaryCompetencyHref,
  interviewDrillHref,
} from "@/lib/career-profiles/links";
import { normalizeGlossaryEntries, normalizeGlossaryProgress } from "@/lib/glossary/types";

export type SelfRatedCompetency = {
  competencyKey: string;
  practised: number;
  needsPractice: number;
  weakDrills: number;
  weakQuestions: number;
  weakChallenges: number;
  weakTerms: number;
  lastRatedAt: number;
  /** The least recently rated "Needs practice" item of each kind. */
  weakDrillId: string | null;
  weakQuestionId: string | null;
  weakChallengeKey: string | null;
  weakTermId: string | null;
};

/** The five API payloads behind the signal, as received; a failed read is null. */
export type SelfRatedSources = {
  drills: unknown;
  prep: unknown;
  coding: unknown;
  glossary: unknown;
  glossaryProgress: unknown;
};

/** Reads the five sources in parallel. */
export async function loadSelfRatedSources(
  read: (path: string) => Promise<unknown>,
): Promise<SelfRatedSources> {
  const [drills, prep, coding, glossary, glossaryProgress] = await Promise.all(
    [
      "/api/v1/interview-drill-progress",
      "/api/v1/prep-bank-progress",
      "/api/v1/coding-attempts/results",
      "/api/v1/glossary",
      "/api/v1/glossary-progress",
    ].map((path) => read(path).catch(() => null)),
  );
  return { drills, prep, coding, glossary, glossaryProgress };
}

const kinds = [
  {
    idField: "drillId",
    ratings: ["needs-practice", "solid", "strong"],
    count: "weakDrills",
    target: "weakDrillId",
  },
  {
    idField: "questionId",
    ratings: ["needs-practice", "got-it"],
    count: "weakQuestions",
    target: "weakQuestionId",
  },
  {
    idField: "challengeKey",
    ratings: ["needs-practice", "got-it"],
    count: "weakChallenges",
    target: "weakChallengeKey",
  },
  {
    idField: "termId",
    ratings: ["needs-practice", "got-it"],
    count: "weakTerms",
    target: "weakTermId",
  },
] as const;

/** One row per rated glossary term and related competency, dated by when it was rated. */
function glossaryRows(catalogue: unknown, progress: unknown): unknown[] {
  const ratings = normalizeGlossaryProgress(progress);
  return normalizeGlossaryEntries(catalogue).flatMap((term) =>
    term.relatedCompetencies.map(({ profileKey, competencyKey }) => ({
      profileKey,
      competencyKey,
      termId: term.id,
      rating: ratings[term.id]?.rating,
      updatedAt: ratings[term.id]?.ratedAt,
    })),
  );
}

/**
 * One entry per rated competency of the profile, weakest first: most "Needs practice", then most
 * recently rated. Unrated and malformed rows are skipped. Null when any source is not a list
 * (a failed fetch), because half the counts would mislead.
 */
export function selfRatedPractice(
  profileKey: string,
  { drills, prep, coding, glossary, glossaryProgress }: SelfRatedSources,
): SelfRatedCompetency[] | null {
  if (
    !Array.isArray(drills) ||
    !Array.isArray(prep) ||
    !Array.isArray(coding) ||
    !Array.isArray(glossary) ||
    !Array.isArray(glossaryProgress)
  ) {
    return null;
  }

  const byKey = new Map<string, SelfRatedCompetency>();
  const oldestWeak = new Map<string, number>();

  [drills, prep, coding, glossaryRows(glossary, glossaryProgress)].forEach(
    (rows: unknown[], kind) => {
      const { idField, ratings, count, target } = kinds[kind];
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
          weakChallenges: 0,
          weakTerms: 0,
          lastRatedAt: 0,
          weakDrillId: null,
          weakQuestionId: null,
          weakChallengeKey: null,
          weakTermId: null,
        };
        byKey.set(competencyKey, entry);
        const ratedAt = Date.parse(updatedAt) || 0;
        entry.practised += 1;
        entry.lastRatedAt = Math.max(entry.lastRatedAt, ratedAt);
        if (rating !== "needs-practice") continue;

        entry.needsPractice += 1;
        entry[count] += 1;
        const slot = `${kind}:${competencyKey}`;
        if (ratedAt < (oldestWeak.get(slot) ?? Number.POSITIVE_INFINITY)) {
          oldestWeak.set(slot, ratedAt);
          entry[target] = id;
        }
      }
    },
  );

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

/** Straight to the weak item: drill, else Prep Bank question, Coding Lab challenge, glossary. */
export function weakSpotHref(profileKey: string, spot: SelfRatedCompetency): string {
  if (spot.weakDrillId) return interviewDrillHref(profileKey, spot.weakDrillId);
  if (spot.weakQuestionId) {
    return `/drills?view=prep-bank&profile=${encodeURIComponent(profileKey)}&question=${encodeURIComponent(spot.weakQuestionId)}`;
  }
  if (spot.weakChallengeKey) return codingChallengeHref(spot.weakChallengeKey);
  const terms = glossaryCompetencyHref(profileKey, spot.competencyKey);
  // Glossary Practice mode, starting on the weak term, so no definition shows before an attempt.
  return spot.weakTermId ? `${terms}&practice=${encodeURIComponent(spot.weakTermId)}` : terms;
}

export function selfRatedCounts(practised: number, needsPractice: number): string {
  return `${practised} practiced, ${needsPractice} ${needsPractice === 1 ? "needs" : "need"} practice`;
}
