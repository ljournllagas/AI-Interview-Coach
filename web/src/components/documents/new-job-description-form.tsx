"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";

import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type { JobDescriptionDetail } from "@/lib/documents/types";

export function NewJobDescriptionForm({ aiConsentCurrent = true }: { aiConsentCurrent?: boolean }) {
  const router = useRouter();
  const [text, setText] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [fieldError, setFieldError] = useState<string | null>(null);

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
      router.push(`/job-descriptions/${detail.id}`);
    } catch (caught) {
      if (caught instanceof ApiError && caught.fieldErrors?.text) {
        setFieldError(caught.fieldErrors.text[0]);
      } else {
        setError("Couldn't save. Try again.");
      }
      setBusy(false);
    }
  };

  return (
    <form onSubmit={submit} className="flex flex-col gap-4">
      <label className="flex flex-col gap-1">
        <span className="text-sm font-medium text-text-primary">Job description</span>
        <textarea
          aria-label="Job description text"
          value={text}
          maxLength={50_000}
          rows={12}
          onChange={(event) => setText(event.target.value)}
          className="field-textarea"
        />
      </label>

      <p className="text-sm text-text-muted">{text.length} / 50,000</p>
      <p className="text-sm text-text-muted">
        Analysis sends this text to Google Gemini and uses your AI budget.
        {!aiConsentCurrent &&
          " AI features are off, so the text is saved and analysis waits for your consent."}
      </p>
      {fieldError && (
        <p role="alert" className="text-sm text-danger">
          {fieldError}
        </p>
      )}
      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}

      <div>
        <Button type="submit" disabled={busy}>
          {busy
            ? "Saving…"
            : aiConsentCurrent
              ? "Save & analyse"
              : "Save & set up AI consent"}
        </Button>
      </div>
    </form>
  );
}
