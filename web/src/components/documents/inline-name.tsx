"use client";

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
      <input
        aria-label="Name"
        value={draft}
        placeholder={placeholder}
        maxLength={200}
        disabled={saving}
        onChange={(event) => setDraft(event.target.value)}
        onBlur={commit}
        onKeyDown={(event) => {
          if (event.key === "Enter") {
            event.preventDefault();
            event.currentTarget.blur();
          }
        }}
        className="min-h-10 w-full max-w-2xl rounded-[var(--radius-control)] border border-transparent bg-transparent px-1 font-heading text-2xl leading-tight font-semibold sm:text-3xl text-text-primary hover:border-border focus:border-border focus:outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]"
      />
      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}
    </div>
  );
}
