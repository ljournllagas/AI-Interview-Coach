"use client";

import { Pencil } from "lucide-react";
import { useEffect, useRef, useState } from "react";

import { Button } from "@/components/ui/button";
import { ApiError } from "@/lib/api/errors";

export function InlineName({
  value,
  placeholder,
  onSave,
  headingPrefix = "",
}: {
  value: string | null;
  placeholder: string;
  onSave: (next: string) => Promise<void>;
  headingPrefix?: string;
}) {
  const [editing, setEditing] = useState(false);
  const [draft, setDraft] = useState(value ?? "");
  const [syncedValue, setSyncedValue] = useState(value);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const textareaRef = useRef<HTMLTextAreaElement | null>(null);
  const editButtonRef = useRef<HTMLButtonElement | null>(null);
  const alertRef = useRef<HTMLParagraphElement | null>(null);
  const failedDraftRef = useRef<string | null>(null);
  const returnFocusRef = useRef(false);
  const savingRef = useRef(false);

  // The server can fill the name (e.g. a job description's title after analysis).
  if (value !== syncedValue) {
    setSyncedValue(value);
    if (!editing) {
      setDraft(value ?? "");
    }
  }

  useEffect(() => {
    if (editing) {
      textareaRef.current?.focus();
    } else if (returnFocusRef.current) {
      returnFocusRef.current = false;
      editButtonRef.current?.focus();
    }
  }, [editing]);

  useEffect(() => {
    if (error) alertRef.current?.focus();
  }, [error]);

  const displayText = value?.trim() ? value : placeholder;

  const openEditor = () => {
    setDraft(value ?? "");
    setError(null);
    failedDraftRef.current = null;
    setEditing(true);
  };

  const cancelEdit = () => {
    if (savingRef.current) return;
    setDraft(value ?? "");
    setError(null);
    failedDraftRef.current = null;
    returnFocusRef.current = true;
    setEditing(false);
  };

  const commit = async () => {
    if (savingRef.current) return;
    const next = draft.trim();
    if (next === (value ?? "")) {
      setDraft(next);
      setError(null);
      setEditing(false);
      return;
    }

    savingRef.current = true;
    setSaving(true);
    setError(null);

    try {
      await onSave(next);
      failedDraftRef.current = null;
      setDraft(next);
      setEditing(false);
    } catch (caught) {
      returnFocusRef.current = false;
      failedDraftRef.current = next;
      setError(
        caught instanceof ApiError && caught.fieldErrors
          ? Object.values(caught.fieldErrors).flat()[0]
          : "Couldn't save. Try again.",
      );
    } finally {
      savingRef.current = false;
      setSaving(false);
    }
  };

  if (!editing) {
    return (
      <div className="flex flex-col gap-1">
        <div className="flex flex-wrap items-start gap-2">
          <h1 className="min-w-0 flex-1 font-heading text-2xl leading-tight font-semibold tracking-[-0.02em] break-words text-text-primary sm:text-3xl">
            {headingPrefix && (
              <>
                <span className="sr-only">{headingPrefix.trim()}</span>{" "}
              </>
            )}
            {displayText}
          </h1>
          <Button
            ref={editButtonRef}
            type="button"
            variant="outline"
            size="sm"
            className="min-h-11 w-fit shrink-0"
            onClick={openEditor}
          >
            <Pencil aria-hidden className="size-4" />
            Edit title
          </Button>
        </div>
      </div>
    );
  }

  return (
    <div
      className="flex flex-col gap-1"
      onKeyDown={(event) => {
        if (event.key === "Escape") {
          event.preventDefault();
          cancelEdit();
        }
      }}
    >
      <div className="relative max-w-2xl">
        <textarea
          ref={textareaRef}
          aria-label="Name"
          aria-describedby="inline-name-help"
          value={draft}
          placeholder={placeholder}
          maxLength={200}
          rows={1}
          disabled={saving}
          onChange={(event) => {
            setDraft(event.target.value);
            failedDraftRef.current = null;
            if (error) setError(null);
          }}
          onBlur={() => {
            if (savingRef.current || draft.trim() === failedDraftRef.current) return;
            void commit();
          }}
          onKeyDown={(event) => {
            if (event.key === "Enter") {
              event.preventDefault();
              returnFocusRef.current = true;
              void commit();
            }
          }}
          className="field-sizing-content min-h-11 w-full resize-none overflow-hidden rounded-field border border-border bg-surface py-2 pr-10 pl-3 font-heading text-2xl leading-tight font-semibold text-text-primary outline-none hover:border-border-strong focus:border-primary focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] sm:text-3xl"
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
        <p
          ref={alertRef}
          role="alert"
          tabIndex={-1}
          className="rounded-field text-sm text-danger outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]"
        >
          {error}
        </p>
      )}
    </div>
  );
}
