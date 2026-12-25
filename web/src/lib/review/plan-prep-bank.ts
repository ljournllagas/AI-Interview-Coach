// Which Prep Bank question a Learning Plan item recalls in place on Today's review when no drill of
// its competency is eligible. The drill pick stays first (plan-drills.ts).

import type { LearningLevel } from "@/lib/career-profiles/types";
import type {
  PrepBank,
  PrepBankItem,
  PrepBankProgress,
  PrepBankProgressEntry,
  PrepBankRating,
} from "@/lib/prep-bank/types";

import { planItemId, ratedOnDay } from "./plan-drills";
import type { ReviewItemView } from "./types";

/** A Prep Bank question a Learning Plan item may recall, with its Career Profile. */
export type PlanPrepBankQuestion = PrepBankItem & { profileKey: string };

/**
 * The candidate questions for this session's plan items (their competencies at the learner's level)
 * and the learner's saved Prep Bank progress for those questions only.
 */
export type PlanPrepBankData = {
  questions: PlanPrepBankQuestion[];
  progress: PrepBankProgress;
};

/** Plan items with no eligible drill this session; only these may fall back to Prep Bank. */
export function plansWithoutDrill(
  items: readonly ReviewItemView[],
  planDrills: Readonly<Record<string, string | null>>,
): ReviewItemView[] {
  return items.filter(
    (item) =>
      item.source === "learning_plan" &&
      Boolean(item.profileKey?.trim()) &&
      Boolean(item.competencyKey?.trim()) &&
      !planDrills[planItemId(item)],
  );
}

function isRating(value: unknown): value is PrepBankRating {
  return value === "needs-practice" || value === "got-it";
}

/** Reads the prep-bank-progress API body defensively, as the client loader does; bad rows are skipped. */
export function parsePrepBankProgressRows(value: unknown): PrepBankProgress {
  const progress: PrepBankProgress = {};
  if (!Array.isArray(value)) return progress;
  for (const raw of value) {
    if (!raw || typeof raw !== "object" || Array.isArray(raw)) continue;
    const row = raw as Record<string, unknown>;
    if (typeof row.profileKey !== "string" || typeof row.questionId !== "string") continue;
    if (row.rating !== null && !isRating(row.rating)) continue;
    if (row.answerDraft !== null && typeof row.answerDraft !== "string") continue;
    if (typeof row.saved !== "boolean" || typeof row.updatedAt !== "string") continue;
    const entry: PrepBankProgressEntry = {
      rating: row.rating,
      answerDraft: row.answerDraft,
      saved: row.saved,
      updatedAt: row.updatedAt,
    };
    (progress[row.profileKey] ??= {})[row.questionId] = entry;
  }
  return progress;
}

function validQuestion(value: unknown): value is PrepBankItem {
  if (!value || typeof value !== "object" || Array.isArray(value)) return false;
  const row = value as Record<string, unknown>;
  const source = row.source;
  if (!source || typeof source !== "object" || Array.isArray(source)) return false;
  const cited = source as Record<string, unknown>;
  return (
    typeof row.id === "string" &&
    typeof row.competencyKey === "string" &&
    typeof row.level === "string" &&
    typeof row.question === "string" &&
    row.question.trim() !== "" &&
    typeof row.modelAnswer === "string" &&
    row.modelAnswer.trim() !== "" &&
    typeof row.rubricSignal === "string" &&
    row.rubricSignal.trim() !== "" &&
    typeof cited.title === "string" &&
    typeof cited.publisher === "string" &&
    typeof cited.url === "string"
  );
}

/**
 * Keeps only what the plan items can use: questions of their competencies at the learner's level, and
 * saved progress for those questions. The trimmed data is small enough to hand to the client.
 */
export function selectPlanPrepBankData(
  plans: readonly ReviewItemView[],
  banks: readonly (PrepBank | null | undefined)[],
  progress: PrepBankProgress,
  level: LearningLevel,
): PlanPrepBankData {
  const wanted = new Set(plans.map((plan) => `${plan.profileKey}\u0000${plan.competencyKey}`));
  const questions: PlanPrepBankQuestion[] = [];
  const kept: PrepBankProgress = {};
  for (const bank of banks) {
    if (!bank || typeof bank.profileKey !== "string" || !Array.isArray(bank.items)) continue;
    for (const question of bank.items) {
      if (!validQuestion(question) || question.level !== level) continue;
      if (!wanted.has(`${bank.profileKey}\u0000${question.competencyKey}`)) continue;
      questions.push({ ...question, profileKey: bank.profileKey });
      const entry = progress[bank.profileKey]?.[question.id];
      if (entry) (kept[bank.profileKey] ??= {})[question.id] = entry;
    }
  }
  return { questions, progress: kept };
}

/**
 * Loads the Prep Bank data that the plan items without a drill may fall back to, or null when there
 * are none or it can't be loaded (they then lead with Study). `fetchJson` is the server or client
 * API fetcher.
 */
export async function loadPlanPrepBankData(
  plans: readonly ReviewItemView[],
  level: LearningLevel,
  fetchJson: (path: string) => Promise<unknown>,
): Promise<PlanPrepBankData | null> {
  if (plans.length === 0) return null;
  const profiles = [...new Set(plans.map((plan) => plan.profileKey!.trim()))];
  try {
    const [banks, progressRows] = await Promise.all([
      Promise.all(
        profiles.map(
          (profileKey) =>
            fetchJson(`/api/v1/interview-prep/${encodeURIComponent(profileKey)}`) as Promise<PrepBank>,
        ),
      ),
      fetchJson("/api/v1/prep-bank-progress"),
    ]);
    return selectPlanPrepBankData(plans, banks, parsePrepBankProgressRows(progressRows), level);
  } catch {
    return null;
  }
}

/** Unrated first, then Needs practice, then Got it. */
const ratingRank = (rating: PrepBankRating | null | undefined): number =>
  rating === "needs-practice" ? 1 : rating === "got-it" ? 2 : 0;

/**
 * Picks one Prep Bank question for each plan item that has no eligible drill, so its in-place recall
 * stays retrieval:
 * - a question of the same competency at the learner's level;
 * - never one already in the session (as its own Prep Bank item or for an earlier plan item);
 * - never one rated today, so a plan recall can't overwrite today's rating. The API exposes only
 *   `updatedAt`, which a draft or bookmark save also moves, so a rated question touched today is
 *   treated as rated today (the safe side);
 * - unrated first, then Needs practice, then Got it.
 *
 * A plan item that has a drill, or no eligible question, maps to null.
 */
export function assignPlanPrepBankQuestions(
  items: readonly ReviewItemView[],
  planDrills: Readonly<Record<string, string | null>>,
  data: PlanPrepBankData | null,
  today: string,
  level: LearningLevel,
): Record<string, PlanPrepBankQuestion | null> {
  const assignments: Record<string, PlanPrepBankQuestion | null> = {};
  const plans = plansWithoutDrill(items, planDrills);
  if (!data || plans.length === 0) return assignments;

  const questionKey = (profileKey: string, questionId: string) => `${profileKey}\u0000${questionId}`;
  const taken = new Set<string>();
  for (const item of items) {
    if (item.source === "prep_bank" && item.profileKey) {
      taken.add(questionKey(item.profileKey, item.itemKey));
    }
  }

  for (const plan of plans) {
    const profileKey = plan.profileKey!.trim();
    const competencyKey = plan.competencyKey!.trim();
    const saved = data.progress[profileKey] ?? {};
    const chosen =
      data.questions
        .map((question, order) => ({ question, order, entry: saved[question.id] }))
        .filter(
          ({ question, entry }) =>
            question.profileKey === profileKey &&
            question.competencyKey === competencyKey &&
            question.level === level &&
            !taken.has(questionKey(profileKey, question.id)) &&
            !(entry?.rating && ratedOnDay(entry.updatedAt, today)),
        )
        .sort(
          (a, b) => ratingRank(a.entry?.rating) - ratingRank(b.entry?.rating) || a.order - b.order,
        )[0]?.question ?? null;
    if (chosen) taken.add(questionKey(profileKey, chosen.id));
    assignments[planItemId(plan)] = chosen;
  }
  return assignments;
}
