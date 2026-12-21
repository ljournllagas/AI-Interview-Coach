// Today's review API shapes, matching camelCase JSON.

import { formatManilaDate } from "@/lib/dates";

export type ReviewQueueView = {
  today: string;
  totalCount: number;
  counts: ReviewSourceCounts;
  nextReviewAt: string | null;
  items: ReviewItemView[];
};

export type ReviewSourceCounts = {
  learningPlan: number;
  quizMiss: number;
  drill: number;
  prepBank: number;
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
};

export type ReviewCompletionView = {
  source: string;
  itemKey: string;
  completedAt: string;
  nextReviewAt: string;
};

export type ReviewPracticeAccess =
  | { available: true }
  | { available: false; label: string; href: string };

function emptyQueue(today = "", nextReviewAt: string | null = null): ReviewQueueView {
  return {
    today,
    totalCount: 0,
    counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 0, total: 0 },
    nextReviewAt,
    items: [],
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

/** Treats malformed payloads as an empty queue instead of breaking the card or board. */
export function normalizeReviewQueue(value: unknown): ReviewQueueView {
  if (!value || typeof value !== "object" || Array.isArray(value)) return emptyQueue();
  const record = value as Record<string, unknown>;
  const today = typeof record.today === "string" ? record.today : "";
  const nextReviewAt =
    typeof record.nextReviewAt === "string" && record.nextReviewAt.length > 0
      ? record.nextReviewAt
      : null;
  if (!Array.isArray(record.items)) return emptyQueue(today, nextReviewAt);
  const items = record.items.filter(isReviewItem);
  if (items.length === 0) return emptyQueue(today, nextReviewAt);
  const rawCounts =
    record.counts && typeof record.counts === "object" && !Array.isArray(record.counts)
      ? (record.counts as Record<string, unknown>)
      : {};
  const learningPlan = toCount(rawCounts.learningPlan);
  const quizMiss = toCount(rawCounts.quizMiss);
  const drill = toCount(rawCounts.drill);
  const prepBank = toCount(rawCounts.prepBank);
  const totalCount = Math.max(learningPlan + quizMiss + drill + prepBank, items.length);
  return {
    today,
    totalCount,
    counts: { learningPlan, quizMiss, drill, prepBank, total: totalCount },
    nextReviewAt,
    items,
  };
}

const sourceLabels: Record<string, string> = {
  learning_plan: "Learning plan",
  quiz_miss: "Quiz question",
  drill: "Interview drill",
  prep_bank: "Prep Bank",
};

export function reviewSourceLabel(source: string): string {
  return sourceLabels[source] ?? source;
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
  if (item.source === "drill" || item.source === "prep_bank") return `Rated ${date}`;
  return `Due ${date}`;
}
