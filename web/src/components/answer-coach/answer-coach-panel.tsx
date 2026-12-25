"use client";

import { AiUnavailableNotice } from "@/components/ai/ai-unavailable-notice";
import { useAiAccess } from "@/components/ai/ai-access-provider";
import { Button } from "@/components/ui/button";
import type { AnswerCoachEvaluation } from "@/lib/answer-coach/types";
import type { AnswerCoachLoadState } from "@/lib/answer-coach/use-evaluations";

import { AnswerCoachFeedback } from "./answer-coach-feedback";

export function AnswerCoachPanel({
  evaluation,
  loadState,
  onRetryLoad,
  pending,
  requestError,
  requestDisabled,
  helperId,
  helperText,
  onRequest,
  hideKeyNotice = false,
}: {
  evaluation: AnswerCoachEvaluation | null;
  loadState: AnswerCoachLoadState;
  onRetryLoad: () => void;
  pending: boolean;
  requestError: string | null;
  requestDisabled: boolean;
  helperId: string;
  helperText: string;
  onRequest: () => void;
  /** True when the screen already shows the "add a key" notice elsewhere. */
  hideKeyNotice?: boolean;
}) {
  const { aiAccess } = useAiAccess();
  const requestBlocked = pending || requestDisabled || loadState !== "ready" || !aiAccess.aiAvailable;
  const label = pending
    ? "Getting feedback…"
    : evaluation
      ? "Get new feedback"
      : "Get AI feedback";

  if (!aiAccess.aiAvailable) {
    // With no notice, no saved feedback and no load error there is nothing to show.
    if (hideKeyNotice && loadState !== "error" && !evaluation) return null;
    return (
      <section
        aria-label="AI answer coach"
        className="flex min-w-0 flex-col gap-3 rounded-tile border border-border bg-surface p-4"
      >
        <h4 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
          AI answer coach
        </h4>
        {!hideKeyNotice && <AiUnavailableNotice feature="answer-coach" compact />}
        {loadState === "error" && (
          <div className="flex flex-wrap items-center gap-3">
            <p role="alert" className="text-sm text-danger">
              Couldn&apos;t load saved AI feedback. Try again.
            </p>
            <Button
              type="button"
              variant="outline"
              className="min-h-11"
              onClick={onRetryLoad}
            >
              Retry saved AI feedback
            </Button>
          </div>
        )}
        {loadState === "ready" && evaluation && <AnswerCoachFeedback evaluation={evaluation} />}
      </section>
    );
  }

  return (
    <section
      aria-label="AI answer coach"
      className="flex min-w-0 flex-col gap-3 rounded-tile border border-border bg-surface p-4"
    >
      <div className="flex flex-col gap-1">
        <h4 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
          AI answer coach
        </h4>
        <p className="max-w-[60ch] text-sm leading-relaxed text-text-secondary">
          Uses your Gemini API key and monthly AI budget. Your question, answer and rubric
          guidance are sent to Gemini only when you request feedback.
        </p>
      </div>

      {loadState === "loading" && (
        <p role="status" className="text-sm text-text-secondary">
          Loading saved AI feedback.
        </p>
      )}

      {loadState === "error" && (
        <div className="flex flex-wrap items-center gap-3">
          <p role="alert" className="text-sm text-danger">
            Couldn&apos;t load saved AI feedback. Try again.
          </p>
          <Button
            type="button"
            variant="outline"
            className="min-h-11"
            onClick={onRetryLoad}
          >
            Retry saved AI feedback
          </Button>
        </div>
      )}

      <p id={helperId} className="text-sm leading-relaxed text-text-muted">
        {helperText}
      </p>

      <div>
        <Button
          type="button"
          variant="outline"
          className="min-h-11"
          aria-busy={pending}
          aria-describedby={helperId}
          disabled={requestBlocked}
          onClick={onRequest}
        >
          {label}
        </Button>
      </div>

      {requestError && (
        <p role="alert" className="text-sm text-danger">
          {requestError}
        </p>
      )}

      {loadState === "ready" && evaluation && <AnswerCoachFeedback evaluation={evaluation} />}
    </section>
  );
}
