import type {
  GlossaryEntryView,
  GlossaryProgress,
  GlossaryProgressRating,
} from "./types";

export const GLOSSARY_PRACTICE_SIZE = 8;

function ratingRank(rating: GlossaryProgressRating | null | undefined): number {
  if (rating === "needs-practice") return 0;
  if (rating === null || rating === undefined) return 1;
  return 2;
}

function timestamp(value: string | null | undefined): number | null {
  if (typeof value !== "string" || value.length === 0) return null;
  const parsed = Date.parse(value);
  return Number.isFinite(parsed) ? parsed : null;
}

/** Topic areas are named after one of their own competencies, ignoring case. */
function isTopicArea(entry: GlossaryEntryView): boolean {
  const normalizedTerm = entry.term.trim().toLowerCase();
  if (!normalizedTerm) return false;
  return entry.relatedCompetencies.some(
    (competency) => competency.competencyDisplayName.trim().toLowerCase() === normalizedTerm,
  );
}

function kindRank(entry: GlossaryEntryView): number {
  return isTopicArea(entry) ? 1 : 0;
}

function compareEntries(
  left: GlossaryEntryView,
  right: GlossaryEntryView,
  progress: GlossaryProgress,
): number {
  const leftEntry = progress[left.id];
  const rightEntry = progress[right.id];
  const rankDiff = ratingRank(leftEntry?.rating) - ratingRank(rightEntry?.rating);
  if (rankDiff !== 0) return rankDiff;
  const kindDiff = kindRank(left) - kindRank(right);
  if (kindDiff !== 0) return kindDiff;
  if (ratingRank(leftEntry?.rating) === 0) {
    const leftTime = timestamp(leftEntry?.ratedAt);
    const rightTime = timestamp(rightEntry?.ratedAt);
    if (leftTime !== null && rightTime !== null && leftTime !== rightTime) {
      return leftTime - rightTime;
    }
    if (leftTime !== null && rightTime === null) return -1;
    if (leftTime === null && rightTime !== null) return 1;
  }
  return 0;
}

export function buildGlossaryPracticeSession(
  entries: readonly GlossaryEntryView[],
  progress: GlossaryProgress,
  focusTermId?: string | null,
): GlossaryEntryView[] {
  const ordered = entries
    .map((entry, index) => ({ entry, index }))
    .sort(
      (left, right) =>
        compareEntries(left.entry, right.entry, progress) || left.index - right.index,
    )
    .map(({ entry }) => entry);
  const focus = focusTermId
    ? ordered.find((entry) => entry.id === focusTermId)
    : undefined;
  if (focus) {
    const others = ordered.filter((entry) => entry.id !== focus.id);
    return [focus, ...others.slice(0, GLOSSARY_PRACTICE_SIZE - 1)];
  }
  return ordered.slice(0, GLOSSARY_PRACTICE_SIZE);
}
