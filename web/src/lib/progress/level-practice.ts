// One ranked practice list per Career Profile and learning level, from the learner's own ratings.
// Server only: it reads the drill catalogue and the Prep Bank. It never feeds mastery or scores.

import { interviewDrillHref, prepBankQuestionHref } from "@/lib/career-profiles/links";
import type { LearningLevel } from "@/lib/career-profiles/types";
import { levelsForDrill } from "@/lib/drills/drill-levels";
import { drillsForProfile } from "@/lib/drills/interview-drills";
import { selfRatedPractice, weakSpotHref } from "@/lib/progress/weak-spot";

export type LevelPracticeStatus = "needs-practice" | "not-practiced" | "solid";

export type LevelPracticeRow = {
  competencyKey: string;
  displayName: string;
  status: LevelPracticeStatus;
  /** Rated items, all items and "Needs practice" items at the level. */
  rated: number;
  total: number;
  /** Zero on a "needs-practice" row when the weak rating is from another level. */
  needsPractice: number;
  /** The item to practice next, or null when there is none. */
  href: string | null;
  /** The Prep Bank question to open for this competency, or null when there is none. */
  questionId: string | null;
};

function ratingsById(profileKey: string, rows: unknown[], idField: string): Map<unknown, unknown> {
  return new Map(
    (rows as (Record<string, unknown> | null)[])
      .filter((row) => row?.profileKey === profileKey && typeof row.rating === "string")
      .map((row) => [row![idField], row!.rating]),
  );
}

/** Null when the competencies, either rating list or the Prep Bank could not be read. */
export function levelPractice(
  profileKey: string,
  level: LearningLevel,
  competencies:
    | readonly { key: string; displayName: string; coverageWeight: number }[]
    | null
    | undefined,
  drillRows: unknown,
  prepRows: unknown,
  bank: unknown,
): LevelPracticeRow[] | null {
  const practice = selfRatedPractice(profileKey, drillRows, prepRows);
  const questions = (bank as { items?: unknown } | null | undefined)?.items;
  if (!competencies || !practice || !Array.isArray(questions)) return null;

  const drillRatings = ratingsById(profileKey, drillRows as unknown[], "drillId");
  const questionRatings = ratingsById(profileKey, prepRows as unknown[], "questionId");
  const drills = drillsForProfile(profileKey).filter((drill) =>
    levelsForDrill(drill.id).includes(level),
  );

  const ranked = competencies.map((competency) => {
    const weakAt = practice.findIndex((entry) => entry.competencyKey === competency.key);
    const entry = practice[weakAt];
    const weakAtAnyLevel = (entry?.needsPractice ?? 0) > 0;

    const drillItems = drills
      .filter((drill) => drill.competencyKey === competency.key)
      .map((drill) => ({
        rating: drillRatings.get(drill.id),
        href: interviewDrillHref(profileKey, drill.id),
      }));
    const questionItems = (questions as { id: string; competencyKey: string; level: string }[])
      .filter((item) => item?.competencyKey === competency.key && item.level === level)
      .map((item) => ({
        id: item.id,
        rating: questionRatings.get(item.id),
        href: prepBankQuestionHref(profileKey, competency.key, item.id),
      }));
    const items = [...drillItems, ...questionItems];
    const rated = items.filter((item) => item.rating).length;
    const needsPractice = items.filter((item) => item.rating === "needs-practice").length;
    const next = items.find((item) => !item.rating) ?? items[0];
    const question = questionItems.find((item) => !item.rating) ?? questionItems[0];

    const status: LevelPracticeStatus =
      weakAtAnyLevel ? "needs-practice" : rated > 0 ? "solid" : "not-practiced";
    const group =
      status === "needs-practice" ? 0 : items.length === 0 ? 3 : status === "not-practiced" ? 1 : 2;
    // Within a group, lowest first; ties keep the profile order because the sort is stable.
    const order = [weakAt, -competency.coverageWeight, entry?.lastRatedAt ?? 0, 0][group];

    const row: LevelPracticeRow = {
      competencyKey: competency.key,
      displayName: competency.displayName,
      status,
      rated,
      total: items.length,
      needsPractice,
      href: weakAtAnyLevel ? weakSpotHref(profileKey, entry) : (next?.href ?? null),
      questionId: entry?.weakQuestionId ?? question?.id ?? null,
    };
    return { group, order, row };
  });

  return ranked.sort((a, b) => a.group - b.group || a.order - b.order).map((item) => item.row);
}
