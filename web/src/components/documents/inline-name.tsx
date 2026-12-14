"use client";

import { Pencil } from "lucide-react";
import { useState } from "react";

import { ApiError } from "@/lib/api/errors";

export function InlineName({
  value,
  placeholder,
  onSave,
}: {
  value: string | null;
  placeholder: string;
  onSave: (next: string) => Promise<void>;
}) {
  const [draft, setDraft] = useState(value ?? "");
  const [syncedValue, setSyncedValue] = useState(value);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  // The server can fill the name (e.g. a job description's title after analysis).
  if (value !== syncedValue) {
    setSyncedValue(value);
    setDraft(value ?? "");
  }

  const commit = async () => {
    const next = draft.trim();
    if (next === (value ?? "")) return;

    setSaving(true);
    setError(null);

    try {
      await onSave(next);
    } catch (caught) {
      setError(
        caught instanceof ApiError && caught.fieldErrors
          ? Object.values(caught.fieldErrors).flat()[0]
          : "Couldn't save. Try again.",
      );
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="flex flex-col gap-1">
      <div className="relative max-w-2xl">
        <textarea
          aria-label="Name"
          aria-describedby="inline-name-help"
          value={draft}
          placeholder={placeholder}
          maxLength={200}
          rows={1}
          disabled={saving}
          onChange={(event) => setDraft(event.target.value)}
          onBlur={commit}
          onKeyDown={(event) => {
            if (event.key === "Enter") {
              event.preventDefault();
              event.currentTarget.blur();
            }
          }}
          className="field-sizing-content min-h-11 w-full resize-none overflow-hidden rounded-[var(--radius-control)] border border-border bg-surface py-2 pr-10 pl-3 font-heading text-2xl leading-tight font-semibold text-text-primary outline-none hover:border-border-strong focus:border-primary focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] sm:text-3xl"
        />
        <Pencil
          aria-hidden
          className="pointer-events-none absolute top-1/2 right-3 size-4 -translate-y-1/2 text-text-muted"
        />
      </div>
      <p id="inline-name-help" className="text-xs text-text-muted">
        Edit the title here; it saves when you leave the field.
      </p>
      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}
    </div>
  );
}
