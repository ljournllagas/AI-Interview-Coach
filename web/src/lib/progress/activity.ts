import { formatManilaDate } from "@/lib/dates";

import type {
  ProgressActivityCounts,
  ProgressActivityEvent,
  ProgressActivityType,
  ProgressActivityView,
} from "./types";

export const progressActivityLabels: Record<ProgressActivityType, string> = {
  review_completed: "Completed a review item",
  lesson_completed: "Completed a study lesson",
  quiz_attempt: "Took a lesson quiz",
  drill_rated: "Rated an Interview Drill",
  prep_bank_rated: "Rated a Prep Bank question",
  glossary_rated: "Rated a glossary term",
  coding_attempt: "Tried a Coding Lab challenge",
  practice_drill_started: "Started a practice drill",
  interview_ended: "Finished an interview",
};

const progressActivityTypes = Object.keys(progressActivityLabels) as ProgressActivityType[];

const countFields = [
  "reviews",
  "lessons",
  "quizAttempts",
  "quizMisses",
  "drillRatings",
  "prepBankRatings",
  "glossaryRatings",
  "practiceDrills",
  "codingAttempts",
  "interviews",
] as const;

const totalFields = [
  "reviews",
  "lessons",
  "quizAttempts",
  "drillRatings",
  "prepBankRatings",
  "glossaryRatings",
  "practiceDrills",
  "codingAttempts",
  "interviews",
] as const;

export function progressActivityWeekLabel(weekStart: string): string {
  return `This week (week of ${formatManilaDate(weekStart)}, Asia/Manila)`;
}

function isPlainObject(value: unknown): value is Record<string, unknown> {
  if (typeof value !== "object" || value === null || Array.isArray(value)) return false;
  const prototype = Object.getPrototypeOf(value);
  return prototype === Object.prototype || prototype === null;
}

function isNonEmptyString(value: unknown): value is string {
  return typeof value === "string" && value.trim().length > 0;
}

function parseableTimestamp(value: unknown): value is string {
  return isNonEmptyString(value) && Number.isFinite(Date.parse(value));
}

function isSafeHref(value: unknown): value is string {
  return (
    typeof value === "string" &&
    value.startsWith("/") &&
    !value.startsWith("//") &&
    !/[\\\s\u0000-\u001F\u007F-\u009F]/.test(value)
  );
}

/** Defensively normalizes any unknown payload into learning activity data. Never throws. */
export function normalizeProgressActivity(value: unknown): ProgressActivityView | null {
  if (!isPlainObject(value)) return null;
  const { weekStart, weekEnd } = value;
  if (!isNonEmptyString(weekStart) || !isNonEmptyString(weekEnd)) return null;
  const startMs = Date.parse(weekStart);
  const endMs = Date.parse(weekEnd);
  if (!Number.isFinite(startMs) || !Number.isFinite(endMs) || endMs <= startMs) return null;

  const rawCounts = value.counts;
  if (!isPlainObject(rawCounts)) return null;
  const counts = {} as ProgressActivityCounts;
  for (const field of countFields) {
    const raw = rawCounts[field];
    if (typeof raw !== "number" || !Number.isInteger(raw) || raw < 0) return null;
    counts[field] = raw;
  }
  counts.total = totalFields.reduce((sum, field) => sum + counts[field], 0);

  const rawTimeline = value.timeline;
  if (!Array.isArray(rawTimeline)) return null;
  const timeline: ProgressActivityEvent[] = [];
  const seen = new Set<string>();
  for (const entry of rawTimeline) {
    if (!isPlainObject(entry)) continue;
    const { id, type, occurredAt, href } = entry;
    if (!isNonEmptyString(id)) continue;
    if (typeof type !== "string" || !progressActivityTypes.includes(type as ProgressActivityType)) {
      continue;
    }

    if (!parseableTimestamp(occurredAt)) continue;
    if (!isSafeHref(href)) continue;
    if (seen.has(id)) continue;
    seen.add(id);
    timeline.push({ id, type: type as ProgressActivityType, occurredAt, href });
  }

  return { weekStart, weekEnd, counts, timeline };
}
