"use client";

import { Loader2 } from "lucide-react";
import { useId, useState } from "react";

import { Button } from "@/components/ui/button";
import { cn } from "@/lib/utils";

import { maxAnswerLength } from "./answer-form";
import { CodeEditor } from "./code-editor";

const staticReviewNotice =
  "Static review only — your code is not compiled or run, and tests are not executed.";

/** The coding answer form: a C# or Python editor with the same draft/submit props as AnswerForm. */
export function CodeAnswerForm({
  value,
  onChange,
  onSubmit,
  busy,
  locked = false,
  savedAt = null,
  language = "csharp",
}: {
  value: string;
  onChange: (value: string) => void;
  onSubmit: () => void;
  busy: boolean;
  locked?: boolean;
  savedAt?: string | null;
  language?: "csharp" | "python";
}) {
  const noticeId = useId();
  const [limitRejected, setLimitRejected] = useState(false);
  const [editorRevision, setEditorRevision] = useState(0);
  const overLimit = value.length > maxAnswerLength;
  const disabled = busy || locked;

  const handleChange = (next: string) => {
    if (disabled) return;
    if (next.length > maxAnswerLength) {
      setLimitRejected(true);
      setEditorRevision((current) => current + 1);
      return;
    }

    setLimitRejected(false);
    onChange(next);
  };

  return (
    <form
      noValidate
      className="flex flex-col gap-2"
      onSubmit={(event) => {
        event.preventDefault();
        if (!locked && !overLimit) onSubmit();
      }}
    >
      <span className="text-sm font-medium text-text-primary">Your code</span>
      <p
        id={noticeId}
        className="rounded-field border border-border bg-surface px-3 py-2 text-sm text-text-secondary"
      >
        {staticReviewNotice}
      </p>
      <CodeEditor
        value={value}
        onChange={handleChange}
        label="Your code"
        describedBy={noticeId}
        readOnly={disabled}
        revision={editorRevision}
        language={language}
      />
      {(limitRejected || overLimit) && (
        <p role="alert" className="text-sm text-danger">
          Answers are limited to {maxAnswerLength.toLocaleString("en-US")} characters.
        </p>
      )}
      <div className="flex flex-wrap items-center justify-between gap-2">
        <p className="text-xs text-text-muted">
          {value.length.toLocaleString("en-US")} / {maxAnswerLength.toLocaleString("en-US")}{" "}
          characters
        </p>
        {value.trim() !== "" &&
          (savedAt ? (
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
          disabled={busy || locked || overLimit || value.trim() === ""}
        >
          {busy && <Loader2 aria-hidden className="animate-spin" />}
          {busy ? "Sending…" : "Send answer"}
        </Button>
        {!busy && value.trim() === "" && (
          <span className="text-sm text-text-secondary">Write code to send it.</span>
        )}
      </div>
    </form>
  );
}
