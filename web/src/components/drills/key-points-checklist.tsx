"use client";

import type { ReactNode } from "react";

import { cn } from "@/lib/utils";

/**
 * The rating a share of covered points suggests, as an index into an ascending scale.
 * Three levels: under half -> lowest, all -> highest, otherwise the middle.
 * Two levels: all -> highest, otherwise lowest, so a partial answer is practised again.
 * Returns null when there is nothing to judge.
 */
export function suggestedRatingIndex(
  coveredCount: number,
  total: number,
  levelCount: number,
): number | null {
  if (total <= 0 || levelCount < 2) return null;
  const covered = Math.min(Math.max(coveredCount, 0), total);
  const top = levelCount - 1;
  if (covered === total) return top;
  if (levelCount === 2) return 0;
  return covered / total < 0.5 ? 0 : 1;
}

/**
 * Turns revealed key points into an "I covered this" checklist and shows the rating the
 * ticked share suggests. It never saves a rating: the learner confirms or overrides it.
 */
export function KeyPointsChecklist({
  idPrefix,
  points,
  checked,
  onCheckedChange,
  ratingLabels,
  touched,
  legend = "Tick each point your answer covered",
  disabled = false,
  className,
  summary,
}: {
  /** Stable, unique prefix for the checkbox ids. */
  idPrefix: string;
  points: readonly ReactNode[];
  checked: readonly boolean[];
  onCheckedChange: (index: number, checked: boolean) => void;
  /** Rating labels from lowest to highest. */
  ratingLabels: readonly string[];
  /** True once the learner has ticked or cleared a point for this item. */
  touched: boolean;
  legend?: string;
  disabled?: boolean;
  className?: string;
  /** When given, it takes the place of the rating text in every state. */
  summary?: ReactNode;
}) {
  const total = points.length;
  if (total === 0) return null;

  const coveredCount = points.filter((_, index) => checked[index] === true).length;
  const suggestion = touched
    ? suggestedRatingIndex(coveredCount, total, ratingLabels.length)
    : null;
  const suggestionLabel = suggestion === null ? null : ratingLabels[suggestion];

  return (
    <fieldset className={cn("flex min-w-0 flex-col gap-1", className)} disabled={disabled}>
      <legend className="text-sm font-medium text-text-primary">{legend}</legend>
      <ul className="flex max-w-[60ch] flex-col">
        {points.map((point, index) => {
          const id = `${idPrefix}-point-${index}`;
          return (
            <li key={id}>
              <label
                htmlFor={id}
                className="flex min-h-11 cursor-pointer items-start gap-2.5 py-2 text-sm leading-relaxed text-text-secondary"
              >
                <input
                  id={id}
                  type="checkbox"
                  checked={checked[index] === true}
                  onChange={(event) => onCheckedChange(index, event.target.checked)}
                  className="mt-1 size-4 shrink-0 accent-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary"
                />
                <span className="min-w-0">{point}</span>
              </label>
            </li>
          );
        })}
      </ul>
      <p role="status" aria-live="polite" className="text-sm leading-relaxed text-text-muted">
        {summary !== undefined ? (
          summary
        ) : suggestionLabel === null ? (
          "Tick the points you covered to get a suggested rating."
        ) : (
          <>
            {`You covered ${coveredCount} of ${total}. Suggested rating: `}
            <span className="font-medium text-text-primary">{suggestionLabel}</span>
            {". Choose a rating to save it."}
          </>
        )}
      </p>
    </fieldset>
  );
}

/** Per-item checklist state: ticks plus whether the learner has touched the list yet. */
export type ChecklistState = { checked: boolean[]; touched: boolean };

export const EMPTY_CHECKLIST: ChecklistState = { checked: [], touched: false };

export function toggleChecklist(
  state: ChecklistState | undefined,
  index: number,
  value: boolean,
): ChecklistState {
  const previous = state?.checked ?? [];
  const checked = Array.from({ length: Math.max(previous.length, index + 1) }, (_, position) =>
    position === index ? value : previous[position] === true,
  );
  return { checked, touched: true };
}

export function checklistSuggestion(
  state: ChecklistState | undefined,
  total: number,
  levelCount: number,
): number | null {
  if (!state?.touched) return null;
  const covered = state.checked.filter((value, index) => value && index < total).length;
  return suggestedRatingIndex(covered, total, levelCount);
}
