"use client";

import { useRouter } from "next/navigation";
import { useId, useState, type FormEvent } from "react";

import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/api/client";
import { ApiError, userMessage } from "@/lib/api/errors";
import type { JobInterview } from "@/lib/job-interviews/types";

/** "How did it go?" for a planned row whose date has passed. */
export function StatusPrompt({ interview }: { interview: JobInterview }) {
  const router = useRouter();
  const dateId = useId();
  const [date, setDate] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function save(change: Partial<Pick<JobInterview, "interviewDate" | "status">>) {
    const { careerProfileKey, targetLevel, label, roundType, interviewDate, hoursPerWeek, status } =
      { ...interview, ...change };
    setBusy(true);
    setError(null);
    try {
      await apiFetch(`/api/v1/job-interviews/${interview.id}`, {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          careerProfileKey,
          targetLevel,
          label,
          roundType,
          interviewDate,
          hoursPerWeek,
          status,
        }),
      });
      router.refresh();
    } catch (caught) {
      const fieldError =
        caught instanceof ApiError ? Object.values(caught.fieldErrors ?? {})[0]?.[0] : undefined;
      setError(fieldError ?? userMessage(caught, "The change was not saved. Try again."));
    } finally {
      setBusy(false);
    }
  }

  function changeDate(event: FormEvent) {
    event.preventDefault();
    void save({ interviewDate: date });
  }

  return (
    <div className="flex flex-col gap-3">
      <h2 className="font-heading text-lg font-semibold text-text-primary">How did it go?</h2>
      <div className="flex flex-wrap gap-2">
        <Button disabled={busy} onClick={() => void save({ status: "done" })}>
          Mark as done
        </Button>
        <Button variant="outline" disabled={busy} onClick={() => void save({ status: "cancelled" })}>
          Mark as cancelled
        </Button>
      </div>
      <form onSubmit={changeDate} className="flex flex-wrap items-end gap-2">
        <div className="flex flex-col gap-1">
          <label htmlFor={dateId} className="text-sm font-medium text-text-primary">
            New date
          </label>
          <input
            id={dateId}
            type="date"
            required
            value={date}
            onChange={(event) => setDate(event.target.value)}
            className="field-input"
          />
        </div>
        <Button type="submit" variant="outline" disabled={busy}>
          Change the date
        </Button>
      </form>
      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}
    </div>
  );
}
