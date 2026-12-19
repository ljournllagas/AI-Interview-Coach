"use client";

import { useEffect, useId, useState } from "react";

import { Button } from "@/components/ui/button";
import { userMessage } from "@/lib/api/errors";
import { useUnsavedChanges } from "@/lib/use-unsaved-changes";
import { cn } from "@/lib/utils";

import { MarkdownView } from "./markdown-view";

export type MarkdownEditorProps = {
  label: string;
  value: string;
  onSave: (value: string) => Promise<void> | void;
  onCancel?: () => void;
  disabled?: boolean;
  placeholder?: string;
  helperText?: string;
  saveLabel?: string;
  cancelLabel?: string;
  fallbackError?: string;
  rows?: number;
  className?: string;
  /** Keep the label for assistive tech when the surrounding section already shows a heading. */
  hideLabel?: boolean;
};

/** Raw Markdown editor with a live rendered preview. No WYSIWYG. */
export function MarkdownEditor({
  label,
  value,
  onSave,
  onCancel,
  disabled = false,
  placeholder,
  helperText,
  saveLabel = "Save",
  cancelLabel = "Cancel",
  fallbackError = "Couldn't save. Try again.",
  rows = 6,
  className,
  hideLabel = false,
}: MarkdownEditorProps) {
  const fieldId = useId();
  const [baseline, setBaseline] = useState(value);
  const [draft, setDraft] = useState(value);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const dirty = draft !== baseline;

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect
    setBaseline(value);
    setDraft(value);
  }, [value]);

  useUnsavedChanges(dirty && !saving && !disabled);

  const save = async () => {
    if (saving || disabled || !dirty) return;
    setError(null);
    setSaving(true);
    try {
      await onSave(draft);
      setBaseline(draft);
    } catch (caught) {
      setError(userMessage(caught, fallbackError));
    } finally {
      setSaving(false);
    }
  };

  const cancel = () => {
    setDraft(baseline);
    setError(null);
    onCancel?.();
  };

  return (
    <div className={cn("flex flex-col gap-2", className)}>
      <label
        htmlFor={fieldId}
        className={hideLabel ? "sr-only" : "text-sm font-medium text-text-primary"}
      >
        {label}
      </label>
      {helperText && <p className="text-xs text-text-muted">{helperText}</p>}
      {error && (
        <p
          role="alert"
          className="rounded-field border border-danger/30 bg-danger/5 px-3 py-2 text-sm text-danger"
        >
          {error}
        </p>
      )}
      <div className="grid gap-3 lg:grid-cols-2">
        <textarea
          id={fieldId}
          value={draft}
          rows={rows}
          placeholder={placeholder}
          disabled={disabled || saving}
          aria-label={label}
          onChange={(event) => setDraft(event.target.value)}
          className="min-h-32 w-full resize-y rounded-field border border-border-control bg-surface px-3 py-2 font-mono text-sm text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] disabled:opacity-60"
        />
        <div
          role="region"
          aria-label={`${label} preview`}
          className="max-h-72 min-h-32 overflow-y-auto rounded-field border border-border bg-background/50 px-3 py-2"
        >
          {draft.trim() ? (
            <MarkdownView markdown={draft} />
          ) : (
            <p className="text-xs text-text-muted">Nothing to preview yet.</p>
          )}
        </div>
      </div>
      <div className="flex flex-wrap items-center gap-2">
        <Button
          type="button"
          size="sm"
          disabled={disabled || saving || !dirty}
          aria-busy={saving || undefined}
          onClick={() => void save()}
        >
          {saving ? "Saving." : saveLabel}
        </Button>
        <Button
          type="button"
          variant="outline"
          size="sm"
          disabled={saving}
          onClick={cancel}
        >
          {cancelLabel}
        </Button>
      </div>
    </div>
  );
}
