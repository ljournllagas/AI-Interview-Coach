"use client";

import { useState } from "react";

import { Button } from "@/components/ui/button";
import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";

export const interviewDurations = [15, 30, 45, 60, 90, 120] as const;

export function BudgetForm({
  monthlyBudgetPhp,
  defaultDurationMinutes,
}: {
  monthlyBudgetPhp: number;
  defaultDurationMinutes: number;
}) {
  const [budget, setBudget] = useState(String(monthlyBudgetPhp));
  const [duration, setDuration] = useState(defaultDurationMinutes);
  const [savedBudget, setSavedBudget] = useState(monthlyBudgetPhp);
  const [savedDuration, setSavedDuration] = useState(defaultDurationMinutes);
  const [saving, setSaving] = useState(false);
  const [saved, setSaved] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [fieldError, setFieldError] = useState<string | null>(null);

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

  return (
    <form onSubmit={submit} className="flex flex-col gap-4">
      <div className="flex flex-col gap-2">
        <label htmlFor="monthly-budget" className="text-sm font-medium text-text-primary">
          Monthly AI budget
        </label>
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
          className="h-10 rounded-control border border-border bg-background px-2 text-sm text-text-primary"
        />
        <p className="text-sm text-text-secondary">₱500–1,000 per month.</p>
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
          className="h-10 rounded-control border border-border bg-background px-2 text-sm text-text-primary"
        >
          {interviewDurations.map((minutes) => (
            <option key={minutes} value={minutes}>
              {minutes} minutes
            </option>
          ))}
        </select>
      </div>

      {saved && (
        <p role="status" className="text-sm text-success">
          Saved
        </p>
      )}
      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}

      <div>
        <Button type="submit" disabled={saving}>
          {saving ? "Saving…" : "Save"}
        </Button>
      </div>
    </form>
  );
}
