"use client";

import { AlertTriangle, Coins, Layers, Loader2, Play } from "lucide-react";
import { useRouter } from "next/navigation";
import { useEffect, useRef, useState } from "react";

import { ConsentModal } from "@/components/consent/consent-modal";
import { VoiceConsentModal } from "@/components/consent/voice-consent-modal";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { ScoreBar } from "@/components/ui/score-bar";
import { AI_COST_NOTE } from "@/lib/ai/cost-copy";
import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { setArrival } from "@/lib/arrival";
import { ApiError, userMessage } from "@/lib/api/errors";
import { planShares } from "@/lib/interviews/plan-shares";
import type { BudgetStatus, InterviewDetail, InterviewEnvelope } from "@/lib/interviews/types";

import { useConsentGate } from "./consent-gate";

type Action = "start" | "abandon";

const actionLabels: Record<Action, { idle: string; busy: string }> = {
  start: { idle: "Start interview", busy: "Starting…" },
  abandon: { idle: "Abandon", busy: "Abandoning…" },
};

const levelLabels: Record<string, string> = {
  junior: "Junior",
  mid: "Mid-level",
  senior: "Senior",
  architect: "Architect",
  ai_assessed: "AI-assessed",
};

function levelLabel(level: string): string {
  return levelLabels[level] ?? level;
}

/**
 * The API states a cause per failure code; anything else (an empty 5xx body or an
 * unreachable gateway) still has to name what happened instead of only "Try again".
 */
function startFailure(caught: unknown): string {
  if (caught instanceof ApiError && !/^Request failed with status/.test(caught.message)) {
    return caught.message;
  }

  return "The interview service didn't respond, so the session hasn't started. Try again.";
}

/** The ready review: the plan summary, the held budget, Start and Abandon. */
export function InterviewReview({
  interview,
  budget,
  voiceConsentState = "current",
  voiceConsentVersion = "",
  jobDescriptionId,
  resumeId,
}: {
  interview: InterviewDetail;
  budget: BudgetStatus;
  voiceConsentState?: "never" | "current" | "outdated" | "withdrawn";
  voiceConsentVersion?: string;
  jobDescriptionId?: string;
  resumeId?: string;
}) {
  const router = useRouter();
  const { run, consent } = useConsentGate();
  const [busy, setBusy] = useState<Action | "edit" | null>(null);
  const [voiceConsentOpen, setVoiceConsentOpen] = useState(false);
  const [confirmingAbandon, setConfirmingAbandon] = useState(false);
  const [confirmingEdit, setConfirmingEdit] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [startFailed, setStartFailed] = useState(false);
  const startRef = useRef<HTMLButtonElement>(null);
  const restoreStartRef = useRef(false);
  const ready = interview.status === "ready";
  const shares = planShares(interview.coverage);
  const jobDescription =
    interview.jobDescriptionName && interview.jobDescriptionVersionNumber
      ? {
          name: interview.jobDescriptionName,
          version: interview.jobDescriptionVersionNumber,
        }
      : undefined;
  const resumeDocument =
    interview.resumeName && interview.resumeVersionNumber
      ? { name: interview.resumeName, version: interview.resumeVersionNumber }
      : undefined;

  // Start is disabled for the request that reveals the notice, so focus comes back after it.
  useEffect(() => {
    if (consent.open || !restoreStartRef.current) return;

    restoreStartRef.current = false;
    startRef.current?.focus();
  }, [consent.open]);

  const editSetup = async () => {
    setBusy("edit");
    setError(null);

    const query = new URLSearchParams({
      profile: interview.careerProfileKey,
      level: interview.targetLevel,
      duration: String(interview.durationLimitMinutes),
      mode: interview.mode,
      channel: interview.channel,
    });
    if (interview.targetRoleTitle) query.set("role", interview.targetRoleTitle);
    if (interview.format === "design_round") query.set("format", interview.format);
    if (jobDescriptionId) query.set("jd", jobDescriptionId);
    if (resumeId) query.set("resume", resumeId);

    try {
      // Nothing has been answered yet, so discarding the ready record loses no work.
      await apiFetch(`/api/v1/interviews/${interview.id}/abandon`, { method: "POST" });
      invalidateBootstrap();
      router.push(`/interviews/new?${query.toString()}`);
    } catch (caught) {
      setError(userMessage(caught, "Couldn't reopen the setup. Try again."));
      setBusy(null);
    }
  };

  const act = async (action: Action) => {
    setError(null);
    if (action === "start") setStartFailed(false);

    try {
      // Busy only while the request runs, so the button the consent dialog returns to stays enabled.
      const envelope = await run(async () => {
        setBusy(action);
        try {
          return await apiFetch<InterviewEnvelope>(
            `/api/v1/interviews/${interview.id}/${action}`,
            { method: "POST" },
          );
        } finally {
          setBusy(null);
        }
      });

      if (!envelope) return;

      invalidateBootstrap();
      if (action === "abandon") {
        router.push("/interviews/new?notice=abandoned");
        return;
      }
      // The room replaces this page at the same scroll position. On a phone that hides the first question.
      window.scrollTo({ top: 0 });
      setArrival(`/interviews/${interview.id}`);
      router.refresh();
    } catch (caught) {
      if (action === "start") setStartFailed(true);
      setError(
        action === "abandon"
          ? userMessage(caught, "Couldn't abandon the interview. Try again.")
          : startFailure(caught),
      );
    }
  };

  return (
    <div className="grid gap-5 lg:grid-cols-[minmax(0,1fr)_20rem]">
      <Card className="order-2 self-start lg:order-none lg:col-start-2 lg:row-start-1">
        <CardHeader className="flex-row items-center gap-2">
          <Coins aria-hidden className="size-4 text-text-muted" />
          <CardTitle>Before you start</CardTitle>
        </CardHeader>
        <CardContent className="flex flex-col gap-3 text-sm text-text-secondary">
          <p>
            Answer in your own words. The report blends technical depth, problem solving,
            communication and trade-offs.
          </p>
          <p>Answers are stored as text. Audio is not recorded.</p>
          <p>You can pause at any point; the session keeps its remaining time.</p>
        </CardContent>
      </Card>

      <Card className="order-1 lg:order-none lg:col-start-1 lg:row-start-1">
        <CardHeader className="flex-row items-center gap-2">
          <Layers aria-hidden className="size-4 text-text-muted" />
          <CardTitle>Interview plan</CardTitle>
        </CardHeader>
        <CardContent className="flex flex-col gap-4">
          <p className="text-text-secondary">
            {interview.targetRoleTitle || "Adaptive interview"} ·{" "}
            {levelLabel(interview.targetLevel)} ·{" "}
            {interview.channel === "voice" ? "Voice" : "Text"} ·{" "}
            {interview.durationLimitMinutes} minutes
          </p>

          {(jobDescription || resumeDocument) && (
            <div className="flex flex-col gap-0.5 text-sm text-text-secondary">
              {jobDescription && (
                <p>
                  Job description:{" "}
                  <span className="font-medium text-text-primary">{jobDescription.name}</span> ·
                  version {jobDescription.version}
                </p>
              )}
              {resumeDocument && (
                <p>
                  Resume:{" "}
                  <span className="font-medium text-text-primary">{resumeDocument.name}</span> ·
                  version {resumeDocument.version}
                </p>
              )}
            </div>
          )}

          <div className="rounded-field border border-info/30 bg-info/5 px-3 py-2 text-sm text-text-secondary">
            The question set adapts to your answers. The counts below show how time is planned, not
            a fixed question limit.
          </div>

          <ul className="flex flex-col">
            {interview.coverage.map((row, index) => (
              <li
                key={row.competencyKey}
                className="flex flex-col gap-1.5 border-t border-border py-3 first:border-t-0 first:pt-0"
              >
                <div className="flex items-center justify-between gap-3">
                  <span className="min-w-0 font-medium text-text-primary">{row.displayName}</span>
                  <span className="flex shrink-0 gap-3 text-sm whitespace-nowrap text-text-secondary tabular-nums">
                    <span>{row.minutes} min</span>
                    <span>{shares[index]}%</span>
                  </span>
                </div>
                <ScoreBar value={shares[index]} max={100} />
              </li>
            ))}
          </ul>

          <div className="flex flex-wrap items-center gap-x-6 gap-y-1 text-sm text-text-secondary">
            {startFailed ? (
              <p>The session did not start, so nothing was used.</p>
            ) : (
              <p>Estimated Google cost: up to ₱{interview.reservationPhp.toFixed(2)} for this interview.</p>
            )}
            <p>₱{budget.remainingPhp.toFixed(2)} left of your monthly limit.</p>
            <p className="basis-full">{AI_COST_NOTE}</p>
          </div>
          {budget.warning && (
            <p className="text-sm text-warning">
              You&apos;ve used at least 80% of this month&apos;s AI budget.
            </p>
          )}

          {error && (
            <p
              role="alert"
              className="rounded-field border border-danger/30 bg-danger/5 dark:border-danger/50 dark:bg-danger/10 px-3 py-2 text-sm text-danger"
            >
              {error}
            </p>
          )}

          {ready && (
            <div className="flex flex-wrap gap-2">
              <Button
                ref={startRef}
                disabled={busy !== null}
                aria-busy={busy === "start"}
                className={busy === "start" ? "disabled:!bg-primary disabled:!text-primary-foreground" : undefined}
                onClick={() => {
                  if (interview.channel === "voice" && voiceConsentState !== "current") {
                    setVoiceConsentOpen(true);
                    return;
                  }

                  void act("start");
                }}
              >
                <Play aria-hidden />
                {busy === "start" ? (
                  <>
                    <Loader2 aria-hidden className="animate-spin" />
                    {actionLabels.start.busy}
                  </>
                ) : (
                  actionLabels.start.idle
                )}
              </Button>
              <Button
                variant="outline"
                disabled={busy !== null}
                onClick={() => setConfirmingEdit(true)}
              >
                {busy === "edit" ? "Reopening…" : "Edit setup"}
              </Button>
              <Button
                variant="destructiveOutline"
                disabled={busy !== null}
                onClick={() => setConfirmingAbandon(true)}
              >
                {busy === "abandon" ? actionLabels.abandon.busy : actionLabels.abandon.idle}
              </Button>
            </div>
          )}
        </CardContent>
      </Card>

      <Dialog
        open={confirmingEdit}
        onOpenChange={(open) => {
          if (!open) setConfirmingEdit(false);
        }}
      >
        <DialogContent showCloseButton={false}>
          <DialogHeader>
            <DialogTitle className="text-lg font-semibold">Edit this setup?</DialogTitle>
          </DialogHeader>
          <DialogDescription className="text-text-secondary">
            The ready plan is discarded and rebuilt when you review it again. Nothing has been
            answered yet, so no answers are lost.
          </DialogDescription>
          <DialogFooter>
            <Button type="button" variant="outline" onClick={() => setConfirmingEdit(false)}>
              Keep plan
            </Button>
            <Button
              type="button"
              onClick={() => {
                setConfirmingEdit(false);
                void editSetup();
              }}
            >
              Discard plan and edit
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      <Dialog
        open={confirmingAbandon}
        onOpenChange={(open) => {
          if (!open) setConfirmingAbandon(false);
        }}
      >
        <DialogContent showCloseButton={false}>
          <DialogHeader>
            <AlertTriangle aria-hidden className="size-5 text-danger" />
            <DialogTitle className="text-lg font-semibold">Abandon this interview?</DialogTitle>
          </DialogHeader>
          <DialogDescription className="text-text-secondary">
            The session ends and cannot be resumed. Nothing has been answered yet, so no answers are
            lost.
          </DialogDescription>
          <DialogFooter>
            <Button type="button" variant="outline" onClick={() => setConfirmingAbandon(false)}>
              Cancel
            </Button>
            <Button
              type="button"
              variant="destructive"
              onClick={() => {
                setConfirmingAbandon(false);
                void act("abandon");
              }}
            >
              Abandon interview
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      <ConsentModal
        version={consent.version}
        open={consent.open}
        onResult={(accepted) => {
          consent.onResult(accepted);
          restoreStartRef.current = !accepted;
        }}
      />
      <VoiceConsentModal
        version={voiceConsentVersion}
        open={voiceConsentOpen}
        onResult={(accepted) => {
          setVoiceConsentOpen(false);
          if (accepted) void act("start");
        }}
      />
    </div>
  );
}
