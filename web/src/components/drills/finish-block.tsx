import { ArrowRight } from "lucide-react";
import Link from "next/link";
import type { ReactNode, Ref } from "react";

import { Button } from "@/components/ui/button";
import { returnSentence } from "@/lib/drills/next-weak";

/** The end of one practice loop: saved, when it returns, and what to practise next. */
export function FinishBlock({
  returns,
  nextLabel,
  onNext,
  focusRef,
  unsavedAnswer,
  note,
}: {
  /** From reviewReturn: "now", a date, or null when unknown. */
  returns: string | null;
  /** Null when everything in the list was rated in this visit. */
  nextLabel: string | null;
  onNext: () => void;
  /** Goes to the next button, or to the block when there is none. */
  focusRef: Ref<HTMLElement>;
  /** The answer box holds changes that rating did not store. */
  unsavedAnswer: boolean;
  /** Guidance after a miss, between the saved line and the next button. */
  note?: ReactNode;
}) {
  return (
    <div
      ref={nextLabel ? undefined : (focusRef as Ref<HTMLDivElement>)}
      tabIndex={nextLabel ? undefined : -1}
      className="flex flex-col items-start gap-2 rounded-tile border border-border bg-surface p-3.5 outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]"
    >
      <p className="text-sm leading-relaxed text-text-primary">
        {unsavedAnswer ? "Rating saved." : "Saved."}{" "}
        {returns === "now" ? (
          <>
            It&apos;s in{" "}
            <Link
              href="/review"
              className="font-medium text-primary underline underline-offset-4 outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]"
            >
              Today&apos;s review
            </Link>{" "}
            now.
          </>
        ) : (
          returnSentence(returns)
        )}
        {unsavedAnswer &&
          " Changes to your answer aren't saved yet: use Save draft to keep them."}
      </p>
      {note}
      {nextLabel ? (
        <Button
          ref={focusRef as Ref<HTMLButtonElement>}
          type="button"
          className="min-h-11"
          onClick={onNext}
        >
          {nextLabel}
          <ArrowRight aria-hidden />
        </Button>
      ) : (
        <p className="text-sm leading-relaxed text-text-secondary">
          You&apos;ve rated everything in this list this visit.
        </p>
      )}
    </div>
  );
}
