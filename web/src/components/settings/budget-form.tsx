"use client";

import { CheckCircle2 } from "lucide-react";
import { useEffect, useState } from "react";

import { Button } from "@/components/ui/button";
import { AI_COST_NOTE } from "@/lib/ai/cost-copy";
import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import { pesos } from "@/lib/money";
import { clearDraft, readDraft, writeDraft } from "@/lib/unsaved-drafts";
import { useUnsavedChanges } from "@/lib/use-unsaved-changes";

export const interviewDurations = [15, 30, 45, 60, 90, 120] as const;

export function BudgetForm({
  monthlyBudgetPhp,
  defaultDurationMinutes,
  usage,
  account,
  aiInactive = false,
  aiInactiveAction = "add a Gemini API key",
}: {
  monthlyBudgetPhp: number;
  defaultDurationMinutes: number;
  usage?: { spentPhp: number; capPhp: number; remainingPhp: number } | null;
  account: string;
  /** True when AI features are off (limited mode or consent needed). */
  aiInactive?: boolean;
  aiInactiveAction?: string;
}) {
  // Scoped per account so a draft is never restored into another session on this browser.
  const draftKey = `settings-budget:${account}`;
  const [budget, setBudget] = useState(String(monthlyBudgetPhp));
  const [duration, setDuration] = useState(defaultDurationMinutes);
  const [savedBudget, setSavedBudget] = useState(monthlyBudgetPhp);
  const [savedDuration, setSavedDuration] = useState(defaultDurationMinutes);
  const [saving, setSaving] = useState(false);
  const [saved, setSaved] = useState(false);
  const [restored, setRestored] = useState(false);
  // The fields stay hidden until the draft read settles, so the server value never flashes.
  const [ready, setReady] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [fieldError, setFieldError] = useState<string | null>(null);

  const dirty = Number(budget) !== savedBudget || duration !== savedDuration;

  // History navigation skips the leave guard, so the edits survive in a draft.
  // The draft is only readable on the client, after hydration.
  /* eslint-disable react-hooks/set-state-in-effect -- one-time restore of a saved draft */
  useEffect(() => {
    const draft = readDraft<{ budget: string; duration: number }>(draftKey);
    if (draft) {
      setBudget(draft.budget);
      setDuration(draft.duration);
      setRestored(true);
    }

    setReady(true);
  }, [draftKey]);
  /* eslint-enable react-hooks/set-state-in-effect */

  useEffect(() => {
    if (!dirty) {
      clearDraft(draftKey);
      return;
    }

    writeDraft(draftKey, { budget, duration });
  }, [draftKey, dirty, budget, duration]);

  useUnsavedChanges(dirty);

  const submit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setSaving(true);
    setSaved(false);
    setError(null);
    setFieldError(null);

    const amount = Number(budget);
    if (budget.trim() === "" || !Number.isInteger(amount) || amount < 500 || amount > 1000) {
      setFieldError("Choose a budget between 500 and 1,000.");
      setSaving(false);
      return;
    }

    // Only changed fields go out, so an untouched field stays unchanged.
    const body: { monthlyBudgetPhp?: number; defaultDurationMinutes?: number } = {};
    if (amount !== savedBudget) body.monthlyBudgetPhp = amount;
    if (duration !== savedDuration) body.defaultDurationMinutes = duration;

    try {
      const view = await apiFetch<{
        monthlyBudgetPhp: number;
        defaultDurationMinutes: number;
      }>("/api/v1/settings", {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(body),
      });
      setSavedBudget(view.monthlyBudgetPhp);
      setSavedDuration(view.defaultDurationMinutes);
      setBudget(String(view.monthlyBudgetPhp));
      setDuration(view.defaultDurationMinutes);
      setSaved(true);
      setRestored(false);
      clearDraft(draftKey);
      invalidateBootstrap();
    } catch (caught) {
      if (caught instanceof ApiError && caught.fieldErrors?.monthlyBudgetPhp) {
        setFieldError(caught.fieldErrors.monthlyBudgetPhp[0]);
      } else {
        setError("Couldn't save. Your changes are still here; try again.");
      }
    } finally {
      setSaving(false);
    }
  };

  if (!ready) {
    return (
      <div className="flex flex-col gap-4" aria-hidden>
        {[0, 1].map((row) => (
          <div key={row} className="flex flex-col gap-2">
            <div className="h-3 w-24 animate-pulse rounded-full bg-text-muted/25" />
            <div className="h-11 animate-pulse rounded-field bg-text-muted/25" />
          </div>
        ))}
      </div>
    );
  }

  const displayCap = savedBudget;
  const displayRemaining = usage
    ? Math.max(0, usage.remainingPhp + (displayCap - usage.capPhp))
    : 0;

  return (
    <form onSubmit={submit} noValidate className="flex flex-col gap-4">
      {aiInactive && (
        <p className="rounded-field border border-border bg-background/50 px-3 py-2.5 text-sm leading-relaxed text-text-secondary">
          {/* The span caps the line length; the box keeps the width of its neighbours. */}
          <span className="block max-w-lg">
            AI features are off, so this budget is not being used. Your cap and default duration
            are saved for when you {aiInactiveAction}.
          </span>
        </p>
      )}
      {!aiInactive && usage && (
        <div className="flex flex-col gap-2 rounded-field border border-border bg-surface p-3">
          <div className="flex flex-wrap items-baseline justify-between gap-2 text-sm">
            <span className="text-text-secondary">
              <span className="font-medium text-text-primary">{pesos.format(usage.spentPhp)}</span>{" "}
              of {pesos.format(displayCap)} used this month
            </span>
            <span className="text-xs text-text-muted">
              {pesos.format(displayRemaining)} remaining
            </span>
          </div>
          <div className="h-1.5 overflow-hidden rounded-full bg-border">
            <div
              className="h-full rounded-full bg-primary"
              style={{
                width: `${Math.min(100, (usage.spentPhp / Math.max(1, displayCap)) * 100)}%`,
              }}
            />
          </div>
        </div>
      )}

      <div className="flex flex-col gap-2">
        <label htmlFor="monthly-budget" className="text-sm font-medium text-text-primary">
          Monthly AI budget
        </label>
        <div className="flex items-center">
          <span
            aria-hidden
            className="grid h-11 place-items-center rounded-l-field border border-r-0 border-[var(--color-border-input)] bg-background px-3 text-sm text-text-secondary"
          >
            ₱
          </span>
          <input
            id="monthly-budget"
            type="number"
            min={500}
            max={1000}
            step={1}
            value={budget}
            aria-invalid={fieldError ? true : undefined}
            aria-describedby={fieldError ? "monthly-budget-error" : undefined}
            onChange={(event) => {
              setBudget(event.target.value);
              setSaved(false);
              setFieldError(null);
            }}
            className="field-input rounded-l-none"
          />
        </div>
        <p className="text-sm text-text-secondary">₱500–1,000 per month.</p>
        <p className="max-w-lg text-sm leading-relaxed text-text-secondary">{AI_COST_NOTE}</p>
        {fieldError && (
          <p id="monthly-budget-error" role="alert" className="text-sm text-danger">
            {fieldError}
          </p>
        )}
      </div>

      <div className="flex flex-col gap-2">
        <label htmlFor="default-duration" className="text-sm font-medium text-text-primary">
          Default interview duration
        </label>
        <select
          id="default-duration"
          value={duration}
          onChange={(event) => {
            setDuration(Number(event.target.value));
            setSaved(false);
          }}
          className="field-input"
        >
          {interviewDurations.map((minutes) => (
            <option key={minutes} value={minutes}>
              {minutes} minutes
            </option>
          ))}
        </select>
      </div>

      {saved && (
        <p role="status" className="flex items-center gap-1.5 text-sm text-success">
          <CheckCircle2 aria-hidden className="size-4" />
          Saved
        </p>
      )}
      {restored && (
        <p role="status" className="text-sm text-text-secondary">
          Restored your unsaved changes
        </p>
      )}
      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}

      <div className="flex flex-wrap items-center gap-3">
        <Button type="submit" variant="outline" disabled={saving || !dirty}>
          {saving ? "Saving…" : "Save budget"}
        </Button>
        {dirty && !saving && (
          <span className="text-xs font-medium text-warning">Unsaved changes</span>
        )}
        {!dirty && !saving && !saved && (
          <span className="text-xs text-text-muted">Nothing to save yet</span>
        )}
      </div>
    </form>
  );
}
