"use client";

import { useRouter } from "next/navigation";
import { useEffect, useRef, useState } from "react";

import { Button, LinkButton } from "@/components/ui/button";
import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type { JobDescriptionDetail } from "@/lib/documents/types";
import { clearDraft, readDraft, writeDraft } from "@/lib/unsaved-drafts";
import { useUnsavedChanges } from "@/lib/use-unsaved-changes";

type JobDescriptionDraft = { text: string; name: string };

export function NewJobDescriptionForm({
  account,
  aiConsentCurrent = true,
}: {
  account: string;
  aiConsentCurrent?: boolean;
}) {
  // The draft names its account, so another account in the same tab never sees it.
  const draftKey = `new-job-description:${account}`;
  const router = useRouter();
  const [name, setName] = useState("");
  const [text, setText] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [fieldError, setFieldError] = useState<string | null>(null);
  const textareaRef = useRef<HTMLTextAreaElement>(null);

  // History navigation skips the leave guard, so pasted text survives in a draft.
  /* eslint-disable react-hooks/set-state-in-effect -- one-time restore of a saved draft */
  useEffect(() => {
    const draft = readDraft<JobDescriptionDraft>(draftKey);
    if (draft?.text) setText(draft.text);
    if (draft?.name) setName(draft.name);
  }, [draftKey]);
  /* eslint-enable react-hooks/set-state-in-effect */

  const dirty = text.length > 0 || name.length > 0;
  useUnsavedChanges(dirty);

  useEffect(() => {
    if (!dirty) {
      clearDraft(draftKey);
      return;
    }

    writeDraft(draftKey, { text, name });
  }, [draftKey, dirty, text, name]);

  const submit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setBusy(true);
    setError(null);
    setFieldError(null);

    try {
      const detail = await apiFetch<JobDescriptionDetail>("/api/v1/job-descriptions", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ text }),
      });
      const title = name.trim();
      if (title) {
        // Create takes only the text, so the name lands through the same update the detail page uses.
        await apiFetch<JobDescriptionDetail>(`/api/v1/job-descriptions/${detail.id}`, {
          method: "PUT",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ title }),
        }).catch(() => undefined);
      }
      clearDraft(draftKey);
      router.push(`/job-descriptions/${detail.id}`);
    } catch (caught) {
      if (caught instanceof ApiError && caught.fieldErrors?.text) {
        setFieldError(caught.fieldErrors.text[0]);
        // The message describes this field, so put the caret back where the fix happens.
        textareaRef.current?.focus();
      } else {
        setError("Couldn't save. Try again.");
      }
      setBusy(false);
    }
  };

  return (
    <form onSubmit={submit} className="flex flex-col gap-4">
      <label className="flex flex-col gap-1">
        <span className="text-sm font-medium text-text-primary">Name</span>
        <input
          value={name}
          maxLength={200}
          onChange={(event) => setName(event.target.value)}
          className="field-input"
          placeholder="Senior .NET Engineer — Contoso"
          aria-describedby="job-description-name-help"
        />
      </label>
      <p id="job-description-name-help" className="max-w-lg text-sm text-text-muted">
        Optional. Names the record in your job descriptions and the New Interview picker; analysis
        can fill it in later.
      </p>

      <label className="flex flex-col gap-1">
        <span className="text-sm font-medium text-text-primary">
          Job description <span className="font-normal text-text-muted">Required</span>
        </span>
        <textarea
          ref={textareaRef}
          aria-label="Job description text"
          aria-required
          aria-invalid={fieldError ? true : undefined}
          aria-describedby={fieldError ? "job-description-text-error" : undefined}
          value={text}
          maxLength={50_000}
          rows={12}
          onChange={(event) => setText(event.target.value)}
          className="field-textarea"
        />
      </label>
      {fieldError && (
        <p id="job-description-text-error" role="alert" className="text-sm text-danger">
          {fieldError}
        </p>
      )}

      <p className="text-sm text-text-muted">{text.length} / 50,000</p>
      <p className="text-sm text-text-muted">
        Analysis sends this text to Google Gemini and uses your AI budget.
        {!aiConsentCurrent &&
          " AI features are off, so the text is saved and analysis waits for your consent."}
      </p>
      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}

      <div className="flex flex-wrap items-center gap-2">
        <Button type="submit" disabled={busy}>
          {busy
            ? "Saving…"
            : aiConsentCurrent
              ? "Save & analyse"
              : "Save & set up AI consent"}
        </Button>
        <LinkButton href="/job-descriptions" variant="outline">
          Cancel
        </LinkButton>
      </div>
    </form>
  );
}
