// Today's review API shapes, matching camelCase JSON.

import { formatManilaDate } from "@/lib/dates";

export type ReviewQueueView = {
  today: string;
  totalCount: number;
  counts: ReviewSourceCounts;
  nextReviewAt: string | null;
  items: ReviewItemView[];
  /** True once the learner has rated a recall item or acted on Today's review. */
  hasReviewHistory?: boolean;
};

export type ReviewSourceCounts = {
  learningPlan: number;
  quizMiss: number;
  drill: number;
  prepBank: number;
  glossary?: number;
  explainBack?: number;
  codingAttempt?: number;
  practiceDrill?: number;
  total: number;
};

export type ReviewItemView = {
  source: string;
  itemKey: string;
  profileKey: string | null;
  profileDisplayName: string | null;
  competencyKey: string | null;
  competencyDisplayName: string | null;
  title: string;
  description: string;
  dueAt: string;
  drillId: string | null;
  studyWorkspaceId: string | null;
  studyLessonId: string | null;
  quizQuestionId: string | null;
  quizQuestion?: ReviewQuizQuestion | null;
  prepBankContent?: ReviewPrepBankContent | null;
  explainBackPromptId?: string | null;
  explainBackContent?: ReviewExplainBackContent | null;
  codingChallengeKey?: string | null;
  practiceDrillId?: string | null;
  practiceDrillSourceInterviewId?: string | null;
  practiceDrillSourceJobDescriptionId?: string | null;
  glossaryContent?: ReviewGlossaryContent | null;
};

export type ReviewGlossaryContent = {
  definition: string;
  example: string | null;
};

export type ReviewQuizQuestion = {
  prompt: string;
  options: string[];
};

export type ReviewExplainBackContent = {
  prompt: string;
  keyPoints: string[];
  modelAnswer: string;
};

export type ReviewPrepBankSource = {
  title: string;
  publisher: string;
  url: string;
};

export type ReviewPrepBankContent = {
  modelAnswer: string;
  rubricSignal: string;
  source: ReviewPrepBankSource;
};

export type ReviewCompletionView = {
  source: string;
  itemKey: string;
  completedAt: string;
  nextReviewAt: string;
  step?: number;
};

/**
 * A Today's review action: skip, an outcome for quiz and Explain It Back, a self-rating, or, with
 * neither, the Learning Plan "Mark reviewed" that keeps the evidence-based mastery schedule.
 */
export type ReviewCompletionRequest =
  | { outcome: "skip" }
  | { outcome: "recalled" | "missed" }
  | { rating: string }
  | { outcome?: never; rating?: never };

export type ReviewPracticeAccess =
  | { available: true }
  | { available: false; label: string; href: string };

function emptyQueue(
  today = "",
  nextReviewAt: string | null = null,
  hasReviewHistory = false,
): ReviewQueueView {
  return {
    today,
    totalCount: 0,
    counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 0, glossary: 0, explainBack: 0, codingAttempt: 0, practiceDrill: 0, total: 0 },
    nextReviewAt,
    items: [],
    hasReviewHistory,
  };
}

function toCount(value: unknown): number {
  return typeof value === "number" && Number.isFinite(value) && value > 0
    ? Math.floor(value)
    : 0;
}

function isReviewItem(value: unknown): value is ReviewItemView {
  if (!value || typeof value !== "object" || Array.isArray(value)) return false;
  const record = value as Record<string, unknown>;
  return (
    typeof record.source === "string" &&
    typeof record.itemKey === "string" &&
    typeof record.title === "string" &&
    typeof record.dueAt === "string"
  );
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return Boolean(value) && typeof value === "object" && !Array.isArray(value);
}

function trimmedString(value: unknown): string | null {
  if (typeof value !== "string") return null;
  const trimmed = value.trim();
  return trimmed.length > 0 ? trimmed : null;
}

function normalizeQuizQuestion(value: unknown): ReviewQuizQuestion | null {
  if (!isRecord(value)) return null;
  const prompt = trimmedString(value.prompt);
  if (!prompt) return null;
  if (!Array.isArray(value.options) || value.options.length < 2) return null;
  const options: string[] = [];
  for (const option of value.options) {
    const trimmed = trimmedString(option);
    if (!trimmed) return null;
    options.push(trimmed);
  }
  return { prompt, options };
}

function normalizePrepBankContent(value: unknown): ReviewPrepBankContent | null {
  if (!isRecord(value)) return null;
  const modelAnswer = trimmedString(value.modelAnswer);
  const rubricSignal = trimmedString(value.rubricSignal);
  if (!modelAnswer || !rubricSignal) return null;
  if (!isRecord(value.source)) return null;
  const title = trimmedString(value.source.title);
  const publisher = trimmedString(value.source.publisher);
  const url = trimmedString(value.source.url);
  if (!title || !publisher || !url) return null;
  return { modelAnswer, rubricSignal, source: { title, publisher, url } };
}

function normalizeGlossaryContent(value: unknown): ReviewGlossaryContent | null {
  if (!isRecord(value)) return null;
  const definition = trimmedString(value.definition);
  if (!definition) return null;
  return { definition, example: trimmedString(value.example) };
}

/** Treats malformed payloads as an empty queue instead of breaking the card or board. */
export function normalizeReviewQueue(value: unknown): ReviewQueueView {
  if (!value || typeof value !== "object" || Array.isArray(value)) return emptyQueue();
  const record = value as Record<string, unknown>;
  const today = typeof record.today === "string" ? record.today : "";
  const nextReviewAt =
    typeof record.nextReviewAt === "string" && record.nextReviewAt.length > 0
      ? record.nextReviewAt
      : null;
  // Older API payloads have no flag; treat a scheduled next review as history.
  const hasReviewHistory =
    typeof record.hasReviewHistory === "boolean" ? record.hasReviewHistory : nextReviewAt !== null;
  if (!Array.isArray(record.items)) return emptyQueue(today, nextReviewAt, hasReviewHistory);
  const items = interleaveReviewSession(orderReviewSession(record.items.filter(isReviewItem))).map((item) => {
    const raw = item as Record<string, unknown>;
    return {
      ...item,
      quizQuestion: normalizeQuizQuestion(raw.quizQuestion),
      prepBankContent: normalizePrepBankContent(raw.prepBankContent),
      glossaryContent: normalizeGlossaryContent(raw.glossaryContent),
    };
  });
  if (items.length === 0) return emptyQueue(today, nextReviewAt, hasReviewHistory);
  const rawCounts =
    record.counts && typeof record.counts === "object" && !Array.isArray(record.counts)
      ? (record.counts as Record<string, unknown>)
      : {};
  const learningPlan = toCount(rawCounts.learningPlan);
  const quizMiss = toCount(rawCounts.quizMiss);
  const drill = toCount(rawCounts.drill);
  const prepBank = toCount(rawCounts.prepBank);
  const glossary = toCount(rawCounts.glossary);
  const explainBack = toCount(rawCounts.explainBack);
  const codingAttempt = toCount(rawCounts.codingAttempt);
  const practiceDrill = toCount(rawCounts.practiceDrill);
  const totalCount = Math.max(
    learningPlan +
      quizMiss +
      drill +
      prepBank +
      glossary +
      explainBack +
      codingAttempt +
      practiceDrill,
    items.length,
  );
  return {
    today,
    totalCount,
    counts: {
      learningPlan,
      quizMiss,
      drill,
      prepBank,
      glossary,
      explainBack,
      codingAttempt,
      practiceDrill,
      total: totalCount,
    },
    nextReviewAt,
    items,
    hasReviewHistory: true,
  };
}

/** Sources the learner can recall in place on Today's review when their content is present. */
const inPlaceRecallSources = new Set(["quiz_miss", "drill", "prep_bank", "glossary", "explain_back"]);

/**
 * Session order: in-place recall first, then Learning Plan items (which recall one drill of the
 * competency), then items that send the learner to another tool (Coding Lab, practice drill).
 */
export function reviewSessionRank(source: string): number {
  if (inPlaceRecallSources.has(source)) return 0;
  if (source === "learning_plan") return 1;
  return 2;
}

/** Stable reorder by `reviewSessionRank`, keeping the server's order within each rank. */
export function orderReviewSession<T extends Pick<ReviewItemView, "source">>(items: readonly T[]): T[] {
  return items
    .map((item, index) => ({ item, index, rank: reviewSessionRank(item.source) }))
    .sort((a, b) => a.rank - b.rank || a.index - b.index)
    .map((entry) => entry.item);
}

/**
 * Interleaving: a Learning Plan item whose competency another shown item already practises moves to
 * the end of the session (it is never dropped), so the same competency isn't practised back to back.
 * Moved items keep their relative order.
 */
export function interleaveReviewSession<
  T extends Pick<ReviewItemView, "source" | "profileKey" | "competencyKey">,
>(items: readonly T[]): T[] {
  const competency = (item: T): string | null => {
    const profileKey = item.profileKey?.trim();
    const competencyKey = item.competencyKey?.trim();
    return profileKey && competencyKey ? `${profileKey}\u0000${competencyKey}` : null;
  };
  const repeats = (item: T, index: number): boolean => {
    if (item.source !== "learning_plan") return false;
    const key = competency(item);
    return (
      key !== null &&
      items.some((other, otherIndex) => otherIndex !== index && competency(other) === key)
    );
  };
  const moved = items.filter(repeats);
  if (moved.length === 0) return [...items];
  return [...items.filter((item, index) => !repeats(item, index)), ...moved];
}

const reviewRatingLabels: Record<string, string> = {
  "needs-practice": "Needs practice",
  solid: "Solid",
  strong: "Strong",
  "got-it": "Got it",
};

/**
 * The one label set Today's review shows for a stored rating: "Needs practice" / "Solid" / "Strong"
 * for Interview Drills and "Needs practice" / "Got it" for Prep Bank and glossary terms.
 */
export function reviewRatingLabel(rating: string): string {
  return reviewRatingLabels[rating] ?? rating;
}

const sourceLabels: Record<string, string> = {
  learning_plan: "Learning plan",
  quiz_miss: "Quiz question",
  drill: "Interview drill",
  prep_bank: "Prep Bank",
  glossary: "Glossary",
  explain_back: "Explain it back",
  coding_attempt: "Coding Lab",
  practice_drill: "Practice drill",
};

export function reviewSourceLabel(source: string): string {
  return sourceLabels[source] ?? source;
}

const headingPrefixes: Record<string, string> = {
  learning_plan: "Learning plan",
  quiz_miss: "Quiz question",
  drill: "Drill",
  prep_bank: "Prep Bank question",
  glossary: "Term",
  explain_back: "Explain it back",
  coding_attempt: "Coding Lab",
  practice_drill: "Practice drill",
};

/**
 * Card headings for the shown items. When two items share a title (a glossary term and a Learning
 * Plan competency are often both "Async and concurrency"), each of them is prefixed with its type,
 * such as "Term: Async and concurrency"; other titles are unchanged.
 */
export function reviewItemHeadings(items: readonly Pick<ReviewItemView, "source" | "title">[]): string[] {
  const key = (title: string) => title.replace(/`/g, "").trim().toLowerCase();
  const counts = new Map<string, number>();
  for (const item of items) counts.set(key(item.title), (counts.get(key(item.title)) ?? 0) + 1);
  return items.map((item) =>
    (counts.get(key(item.title)) ?? 0) > 1
      ? `${headingPrefixes[item.source] ?? reviewSourceLabel(item.source)}: ${item.title}`
      : item.title,
  );
}

const countKeyBySource: Record<string, Exclude<keyof ReviewSourceCounts, "total">> = {
  learning_plan: "learningPlan",
  quiz_miss: "quizMiss",
  drill: "drill",
  prep_bank: "prepBank",
  glossary: "glossary",
  explain_back: "explainBack",
  coding_attempt: "codingAttempt",
  practice_drill: "practiceDrill",
};

/** Per-source counts of the given items, so a breakdown can describe exactly the items shown. */
export function countReviewSources(items: readonly Pick<ReviewItemView, "source">[]): ReviewSourceCounts {
  const counts: ReviewSourceCounts = { ...emptyQueue().counts };
  for (const item of items) {
    const key = countKeyBySource[item.source];
    if (!key) continue;
    counts[key] = (counts[key] ?? 0) + 1;
    counts.total += 1;
  }
  return counts;
}

export function formatReviewBreakdown(counts: ReviewSourceCounts): string {
  const parts: string[] = [];
  if (counts.learningPlan > 0) {
    parts.push(
      counts.learningPlan === 1 ? "1 learning plan" : `${counts.learningPlan} learning plans`,
    );
  }
  if (counts.quizMiss > 0) {
    parts.push(counts.quizMiss === 1 ? "1 quiz miss" : `${counts.quizMiss} quiz misses`);
  }
  if (counts.drill > 0) {
    parts.push(counts.drill === 1 ? "1 drill" : `${counts.drill} drills`);
  }
  if (counts.prepBank > 0) {
    parts.push(
      counts.prepBank === 1 ? "1 Prep Bank question" : `${counts.prepBank} Prep Bank questions`,
    );
  }
  const glossary = counts.glossary ?? 0;
  if (glossary > 0) {
    parts.push(glossary === 1 ? "1 glossary term" : `${glossary} glossary terms`);
  }
  const explainBack = counts.explainBack ?? 0;
  if (explainBack > 0) {
    parts.push(explainBack === 1 ? "1 explanation" : `${explainBack} explanations`);
  }
  const codingAttempt = counts.codingAttempt ?? 0;
  if (codingAttempt > 0) {
    parts.push(
      codingAttempt === 1 ? "1 coding challenge" : `${codingAttempt} coding challenges`,
    );
  }
  const practiceDrill = counts.practiceDrill ?? 0;
  if (practiceDrill > 0) {
    parts.push(practiceDrill === 1 ? "1 practice drill" : `${practiceDrill} practice drills`);
  }
  return parts.join(" · ");
}

export function formatReviewEmptyCopy(nextReviewAt: string | null): string {
  return nextReviewAt
    ? `Nothing due today; next review on ${formatManilaDate(nextReviewAt)}.`
    : "Nothing due today.";
}

export function formatReviewDueLabel(item: Pick<ReviewItemView, "source" | "dueAt">): string {
  const date = formatManilaDate(item.dueAt);
  if (item.source === "quiz_miss") return `Missed ${date}`;
  if (item.source === "explain_back") return `Explained ${date}`;
  if (item.source === "coding_attempt") return `Attempted ${date}`;
  if (item.source === "practice_drill") return `Evaluated ${date}`;
  return `Due ${date}`;
}

const estimatedMinutesBySource: Record<string, number> = {
  drill: 3,
  prep_bank: 3,
  explain_back: 2,
  quiz_miss: 1,
  glossary: 1,
};

/**
 * Rough minutes for a set of in-place recall items, or null when any item sends the learner to
 * another page (learning plan, Coding Lab, practice drill), where no honest estimate exists.
 */
export function estimateReviewMinutes(items: Pick<ReviewItemView, "source">[]): number | null {
  if (items.length === 0) return null;
  let minutes = 0;
  for (const item of items) {
    const perItem = estimatedMinutesBySource[item.source];
    if (perItem === undefined) return null;
    minutes += perItem;
  }
  return minutes;
}
