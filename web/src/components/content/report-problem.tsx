"use client";

import { useState } from "react";

import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/api/client";
import { ApiError, userMessage } from "@/lib/api/errors";

const reasons = [
  ["wrong", "It is wrong"],
  ["unclear", "It is unclear"],
  ["out_of_date", "It is out of date"],
  ["broken_link", "A link is broken"],
] as const;

// Stable identity, so it runs once when the node appears.
const focusOnMount = (node: HTMLElement | null) => node?.focus();

/** Tells the app owner about one item of published content. Give it `key={contentId}`. */
export function ReportProblem({
  contentType,
  contentId,
}: {
  contentType: "prep_bank" | "interview_drill" | "coding_challenge" | "glossary_term";
  contentId: string;
}) {
  const [open, setOpen] = useState(false);
  const [cancelled, setCancelled] = useState(false);
  const [reason, setReason] = useState<string>(reasons[0][0]);
  const [note, setNote] = useState("");
  const [busy, setBusy] = useState(false);
  const [sent, setSent] = useState<{ takeFocus: boolean } | null>(null);
  const [error, setError] = useState<string | null>(null);

  if (sent) {
    return (
      <p
        role="status"
        ref={sent.takeFocus ? focusOnMount : undefined}
        tabIndex={-1}
        className="text-sm text-text-secondary print:hidden"
      >
        Report sent.
      </p>
    );
  }

  if (!open) {
    return (
      <div className="print:hidden">
        <Button
          type="button"
          variant="link"
          className="border-0 px-0 text-text-secondary"
          autoFocus={cancelled}
          onClick={() => setOpen(true)}
        >
          Report a problem
        </Button>
      </div>
    );
  }

  return (
    <form
      className="flex flex-col gap-3 rounded-tile border border-border p-3 print:hidden"
      onSubmit={async (event) => {
        event.preventDefault();
        const form = event.currentTarget;
        setBusy(true);
        setError(null);
        try {
          await apiFetch("/api/v1/content-reports", {
            method: "PUT",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ contentType, contentId, reason, note }),
          });
          // The confirmation takes the focus only if the learner has not moved on.
          const active = document.activeElement;
          setSent({ takeFocus: active === document.body || form.contains(active) });
        } catch (caught) {
          const noteError = caught instanceof ApiError ? caught.fieldErrors?.note?.[0] : undefined;
          setError(noteError ?? userMessage(caught, "Couldn't send the report. Try again."));
        } finally {
          setBusy(false);
        }
      }}
    >
      <label className="flex flex-col gap-1 text-sm font-medium text-text-primary">
        Reason
        <select
          autoFocus
          value={reason}
          onChange={(event) => setReason(event.target.value)}
          className="min-h-11 rounded-field border border-border bg-background px-3 text-sm font-normal"
        >
          {reasons.map(([value, label]) => (
            <option key={value} value={value}>
              {label}
            </option>
          ))}
        </select>
      </label>
      <label className="flex flex-col gap-1 text-sm font-medium text-text-primary">
        Note (optional)
        <textarea
          value={note}
          maxLength={500}
          rows={3}
          onChange={(event) => setNote(event.target.value)}
          className="rounded-field border border-border bg-background px-3 py-2 text-sm font-normal"
        />
      </label>
      <p className="text-sm text-text-secondary">
        The app owner reads this note. Do not write private details.
      </p>
      {error && (
        <p
          role="alert"
          className="rounded-field border border-danger/30 bg-danger/5 px-3 py-2 text-sm text-danger dark:border-danger/50 dark:bg-danger/10"
        >
          {error}
        </p>
      )}
      <div className="flex flex-wrap items-center gap-2">
        <Button type="submit" variant="outline" disabled={busy}>
          {busy ? "Sending…" : "Send report"}
        </Button>
        <Button
          type="button"
          variant="ghost"
          disabled={busy}
          onClick={() => {
            setCancelled(true);
            setOpen(false);
          }}
        >
          Cancel
        </Button>
      </div>
    </form>
  );
}
