"use client";

import { Button } from "@/components/ui/button";

export const maxAnswerLength = 20_000;

/** The answer textarea: a character count, a trimmed-empty guard and a busy state. */
export function AnswerForm({
  value,
  onChange,
  onSubmit,
  busy,
  locked = false,
}: {
  value: string;
  onChange: (value: string) => void;
  onSubmit: () => void;
  busy: boolean;
  locked?: boolean;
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
      <textarea
        id="interview-answer"
        rows={6}
        maxLength={maxAnswerLength}
        value={value}
        disabled={busy || locked}
        onChange={(event) => onChange(event.target.value)}
        className="rounded-control border border-border bg-background p-2 text-sm text-text-primary"
      />
      <p className="text-sm text-text-secondary">
        {value.length} / {maxAnswerLength.toLocaleString("en-US")}
      </p>
      <div>
        <Button type="submit" disabled={busy || locked || value.trim() === ""}>
          {busy ? "Sending…" : "Send answer"}
        </Button>
      </div>
    </form>
  );
}
