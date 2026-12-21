"use client";

import { Loader2 } from "lucide-react";
import { useEffect, useRef } from "react";

import { Button } from "@/components/ui/button";
import type { TurnHint } from "@/lib/interviews/types";

export function hintLevelLabel(level: number): string {
  switch (level) {
    case 1:
      return "Nudge";
    case 2:
      return "Concept reminder";
    case 3:
      return "Worked example";
    default:
      return "Hint";
  }
}

export function nextHintLabel(count: number): string | null {
  if (count <= 0) return "Give me a hint";
  if (count === 1) return "Explain the concept";
  if (count === 2) return "Show a worked example";
  return null;
}

export function hintLoadingLabel(count: number): string {
  if (count <= 0) return "Getting a hint…";
  if (count === 1) return "Explaining the concept…";
  return "Preparing an example…";
}

/** Read-only stored hint exchange shared by the room transcript and the report. */
export function HintExchange({ hints }: { hints: TurnHint[] }) {
  if (hints.length === 0) return null;

  return (
    <ol className="flex flex-col gap-2">
      {hints.map((hint) => (
        <li key={hint.id} className="rounded-field border border-border bg-background/60 p-3">
          <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
            {hintLevelLabel(hint.level)}
          </p>
          <p className="mt-1 text-sm break-words whitespace-pre-wrap text-text-primary">
            {hint.text}
          </p>
        </li>
      ))}
    </ol>
  );
}

/** Tiered on-request hints for the current unanswered text Learning Mode turn. */
export function LearningHintPanel({
  hints,
  busy,
  error,
  disabled = false,
  aiBlocked = false,
  statusMessage = null,
  onRequest,
  onRetry,
}: {
  hints: TurnHint[];
  busy: boolean;
  error: string | null;
  disabled?: boolean;
  aiBlocked?: boolean;
  statusMessage?: string | null;
  onRequest: () => void;
  onRetry: () => void;
}) {
  const triggerLabel = nextHintLabel(hints.length);
  const loadingLabel = hintLoadingLabel(hints.length);
  const capped = triggerLabel === null;
  const statusRef = useRef<HTMLParagraphElement>(null);
  const previousCount = useRef(hints.length);
  const aiReasonId = "learning-hints-ai-reason";

  useEffect(() => {
    if (previousCount.current < 3 && hints.length >= 3) {
      statusRef.current?.focus();
    }
    previousCount.current = hints.length;
  }, [hints.length]);

  const statusText = busy
    ? loadingLabel
    : capped
      ? "All 3 hints used for this question."
      : (statusMessage ?? "");

  return (
    <section
      aria-labelledby="learning-hints-label"
      className="rounded-panel border border-border bg-surface p-4 sm:p-5"
    >
      <p id="learning-hints-label" className="text-sm font-semibold text-text-primary">
        Learning hints
      </p>
      {hints.length === 0 ? (
        <p className="mt-1 text-sm text-text-secondary">
          You can ask for up to 3 hints per question. Scores stay hidden until the report.
        </p>
      ) : (
        <>
          <p className="mt-1 text-xs text-text-muted">{hints.length} of 3 hints used</p>
          <div className="mt-3">
            <HintExchange hints={hints} />
          </div>
        </>
      )}
      <div className="mt-3 flex flex-col gap-2">
        {!capped && (
          <div className="flex flex-wrap items-center gap-2">
            <Button
              type="button"
              variant="outline"
              className="min-h-11"
              disabled={busy || disabled || aiBlocked}
              aria-busy={busy}
              aria-label={busy ? loadingLabel : undefined}
              aria-describedby={aiBlocked ? aiReasonId : undefined}
              onClick={onRequest}
            >
              {busy && <Loader2 aria-hidden className="animate-spin" />}
              {triggerLabel}
            </Button>
            {error && (
              <Button
                type="button"
                variant="ghost"
                className="min-h-11"
                disabled={busy}
                onClick={onRetry}
              >
                Retry
              </Button>
            )}
          </div>
        )}
        {aiBlocked && !capped && (
          <p id={aiReasonId} className="text-sm text-text-secondary">
            Add a Gemini API key or review AI consent to get hints.
          </p>
        )}
        <p
          ref={statusRef}
          role="status"
          tabIndex={-1}
          aria-busy={busy}
          aria-live="polite"
          className="text-sm text-text-secondary outline-none"
        >
          {statusText}
        </p>
        {error && (
          <p
            role="alert"
            className="rounded-field border border-danger/30 bg-danger/5 px-3 py-2 text-sm text-danger dark:border-danger/50 dark:bg-danger/10"
          >
            {error}
          </p>
        )}
      </div>
    </section>
  );
}
