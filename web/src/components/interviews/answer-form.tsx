"use client";

import { Loader2 } from "lucide-react";

import { Button } from "@/components/ui/button";
import { cn } from "@/lib/utils";

export const maxAnswerLength = 20_000;

/** The answer textarea: a character count, a trimmed-empty guard and a busy state. */
export function AnswerForm({
  value,
  onChange,
  onSubmit,
  busy,
  locked = false,
  savedAt = null,
  nameWarning = false,
}: {
  value: string;
  onChange: (value: string) => void;
  onSubmit: () => void;
  busy: boolean;
  locked?: boolean;
  savedAt?: string | null;
  nameWarning?: boolean;
}) {
  return (
    <form
      className="flex flex-col gap-2"
      onSubmit={(event) => {
        event.preventDefault();
        if (!locked) onSubmit();
      }}
    >
      <label htmlFor="interview-answer" className="text-sm font-medium text-text-primary">
        Your answer
      </label>
      {nameWarning && (
        <p id="interview-answer-warning" className="text-sm text-text-secondary">
          Do not use names of real people or companies.
        </p>
      )}
      <textarea
        id="interview-answer"
        aria-describedby={nameWarning ? "interview-answer-warning" : undefined}
        rows={6}
        maxLength={maxAnswerLength}
        value={value}
        disabled={busy || locked}
        onChange={(event) => onChange(event.target.value)}
        className="field-textarea min-h-28 focus-visible:shadow-[0_0_0_4px_color-mix(in_srgb,var(--signal)_16%,transparent)] sm:min-h-36"
      />
      <div className="flex flex-wrap items-center justify-between gap-2">
        <p className="text-xs text-text-muted">
          {value.length} / {maxAnswerLength.toLocaleString("en-US")} characters
        </p>
        {value.trim() !== "" &&
          (savedAt ? (
            // Repeats on every debounce, so it stays out of the live region.
            <p className="flex items-center gap-1.5 text-sm text-text-secondary">
              <span aria-hidden className="size-1.5 rounded-full bg-success" />
              {`Draft saved ${savedAt}`}
            </p>
          ) : (
            <p role="status" className="flex items-center gap-1.5 text-sm text-text-secondary">
              <span aria-hidden className="size-1.5 rounded-full bg-success" />
              Draft kept on this page until you send.
            </p>
          ))}
      </div>
      <div className="sticky bottom-0 z-10 -mx-4 -mb-4 flex flex-wrap items-center gap-3 rounded-b-[var(--radius-card)] border-t border-border bg-surface/95 px-4 py-3 backdrop-blur lg:static lg:mx-0 lg:mb-0 lg:border-0 lg:bg-transparent lg:p-0">
        <Button
          type="submit"
          aria-busy={busy}
          className={cn(
            "w-full lg:w-auto",
            busy && "disabled:!bg-primary disabled:!text-primary-foreground",
          )}
          disabled={busy || locked || value.trim() === ""}
        >
          {busy && <Loader2 aria-hidden className="animate-spin" />}
          {busy ? "Sending…" : "Send answer"}
        </Button>
        {!busy && value.trim() === "" && (
          <span className="text-sm text-text-secondary">Write an answer to send it.</span>
        )}
      </div>
    </form>
  );
}
