"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";

import { ConsentModal } from "@/components/consent/consent-modal";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type { BudgetStatus, InterviewDetail, InterviewEnvelope } from "@/lib/interviews/types";

import { useConsentGate } from "./consent-gate";

type Action = "start" | "abandon";

const actionLabels: Record<Action, { idle: string; busy: string }> = {
  start: { idle: "Start", busy: "Starting…" },
  abandon: { idle: "Abandon", busy: "Abandoning…" },
};

const levelLabels: Record<string, string> = {
  junior: "Junior",
  mid: "Mid-level",
  senior: "Senior",
  architect: "Architect",
  ai_assessed: "AI assessed",
};

function levelLabel(level: string): string {
  return levelLabels[level] ?? level;
}

/** The ready review: the plan summary, the held budget, Start and Abandon. */
export function InterviewReview({
  interview,
  budget,
}: {
  interview: InterviewDetail;
  budget: BudgetStatus;
}) {
  const router = useRouter();
  const { run, consent } = useConsentGate();
  const [busy, setBusy] = useState<Action | null>(null);
  const [error, setError] = useState<string | null>(null);
  const ready = interview.status === "ready";

  const act = async (action: Action) => {
    setBusy(action);
    setError(null);

    try {
      const envelope = await run(() =>
        apiFetch<InterviewEnvelope>(`/api/v1/interviews/${interview.id}/${action}`, {
          method: "POST",
        }),
      );

      if (!envelope) return;

      invalidateBootstrap();
      router.refresh();
    } catch (caught) {
      setError(
        caught instanceof ApiError
          ? caught.message
          : "Couldn't update the interview. Try again.",
      );
    } finally {
      setBusy(null);
    }
  };

  return (
    <Card>
      <CardHeader>
        <CardTitle>Interview plan</CardTitle>
      </CardHeader>
      <CardContent className="flex flex-col gap-4">
        <p className="text-text-secondary">
          {interview.targetRoleTitle} · {levelLabel(interview.targetLevel)} ·{" "}
          {interview.durationLimitMinutes} minutes
        </p>

        <ul className="flex flex-col gap-1">
          {interview.coverage.map((row) => (
            <li
              key={row.competencyKey}
              className="flex items-center justify-between gap-3 border-b border-border py-1 last:border-b-0"
            >
              <span className="text-text-primary">{row.displayName}</span>
              <span className="flex gap-2 text-sm text-text-secondary">
                <span>{row.minutes} min</span>
                <span>{Math.round(row.weight * 100)}%</span>
              </span>
            </li>
          ))}
        </ul>

        <div className="flex flex-col gap-1 text-text-secondary">
          <p>Reserved ₱{interview.reservationPhp.toFixed(2)} for this interview.</p>
          <p>₱{budget.remainingPhp.toFixed(2)} remaining this month.</p>
          {budget.warning && (
            <p className="text-warning">
              You&apos;ve used at least 80% of this month&apos;s AI budget.
            </p>
          )}
        </div>

        {error && (
          <p role="alert" className="text-sm text-danger">
            {error}
          </p>
        )}

        {ready && (
          <div className="flex gap-2">
            {(["start", "abandon"] as const).map((action) => (
              <Button
                key={action}
                variant={action === "abandon" ? "outline" : undefined}
                disabled={busy !== null}
                onClick={() => act(action)}
              >
                {busy === action ? actionLabels[action].busy : actionLabels[action].idle}
              </Button>
            ))}
          </div>
        )}
      </CardContent>

      <ConsentModal version={consent.version} open={consent.open} onResult={consent.onResult} />
    </Card>
  );
}
