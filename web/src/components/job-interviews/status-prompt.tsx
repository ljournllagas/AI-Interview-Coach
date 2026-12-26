"use client";

import { useRouter } from "next/navigation";
import { useId, useState, type FormEvent } from "react";

import { Button, LinkButton } from "@/components/ui/button";
import { ApiError } from "@/lib/api/errors";
import { recordHref } from "@/lib/job-interviews/links";
import { manilaToday } from "@/lib/job-interviews/rows";
import { saveFailure, saveJobInterview, skipRecord } from "@/lib/job-interviews/save";
import type { JobInterview } from "@/lib/job-interviews/types";

/**
 * "How did it go?" for a due row. It stays mounted when the row is no longer due, so that a
 * refusal that reloaded the row stays on screen.
 */
export function StatusPrompt({
  interview,
  due,
  onSaved,
  className = "",
}: {
  interview: JobInterview;
  due: boolean;
  /** For a caller that loads its own rows; a server page only needs the refresh. */
  onSaved?: () => void;
  className?: string;
}) {
  const router = useRouter();
  const dateId = useId();
  const [date, setDate] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const reload = () => {
    router.refresh();
    onSaved?.();
  };

  async function attempt(write: () => Promise<void>, reloadOnConflict = false) {
    setBusy(true);
    setError(null);
    try {
      await write();
      reload();
    } catch (caught) {
      setError(saveFailure(caught));
      if (reloadOnConflict && caught instanceof ApiError && caught.status === 409) reload();
    } finally {
      setBusy(false);
    }
  }

  function save(change: Partial<Pick<JobInterview, "interviewDate" | "status">>) {
    const { careerProfileKey, targetLevel, label, roundType, interviewDate, hoursPerWeek, status } =
      { ...interview, ...change };
    void attempt(() =>
      saveJobInterview(interview.id, {
        careerProfileKey,
        targetLevel,
        label,
        roundType,
        interviewDate,
        hoursPerWeek,
        status,
      }),
    );
  }

  function changeDate(event: FormEvent) {
    event.preventDefault();
    save({ interviewDate: date, status: "planned" });
  }

  const refusal = error && (
    <p role="alert" className="text-sm text-danger">
      {error}
    </p>
  );
  if (!due) return refusal;

  return (
    <div className={`flex flex-col gap-3 ${className}`}>
      <h2 className="font-heading text-lg font-semibold text-text-primary">How did it go?</h2>
      <div className="flex flex-wrap gap-2">
        <LinkButton href={recordHref(interview.id)}>Add the record</LinkButton>
        <Button
          variant="outline"
          disabled={busy}
          onClick={() => void attempt(() => skipRecord(interview.id), true)}
        >
          Skip
        </Button>
        <Button variant="outline" disabled={busy} onClick={() => save({ status: "cancelled" })}>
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
            min={manilaToday()}
            value={date}
            onChange={(event) => setDate(event.target.value)}
            className="field-input"
          />
        </div>
        <Button type="submit" variant="outline" disabled={busy}>
          Change the date
        </Button>
      </form>
      {refusal}
    </div>
  );
}
