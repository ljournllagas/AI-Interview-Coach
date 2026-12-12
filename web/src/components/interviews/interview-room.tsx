"use client";

import { useRouter } from "next/navigation";
import { useCallback, useEffect, useRef, useState } from "react";

import { ConsentModal } from "@/components/consent/consent-modal";
import { DeleteDialog } from "@/components/deletion/delete-dialog";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type {
  CompleteInterviewResponse,
  InterviewEnvelope,
  InterviewReportView,
  InterviewStatus,
  TranscriptView,
} from "@/lib/interviews/types";

import { AnswerForm } from "./answer-form";
import { useConsentGate } from "./consent-gate";
import { startHeartbeat } from "./heartbeat";
import { ReportView } from "./report-view";

type Action = "pause" | "resume" | "complete" | "abandon";
type Busy = "answer" | Action | null;

const statusCopy: Record<InterviewStatus, string | null> = {
  ready: null,
  active: null,
  paused: "This interview is paused.",
  interrupted: "The interview was interrupted. Resume to continue.",
  expired: "This interview expired.",
  ended: "This interview has ended.",
  abandoned: "This interview was abandoned.",
};

const pollIntervalMs = 5_000;

/** R8: only a closed Interview can be deleted. */
const closedStatuses: readonly InterviewStatus[] = ["ended", "abandoned", "expired"];

/** Applies an envelope's Interview and newest Turn without dropping the rest of the transcript. */
function applyEnvelope(current: TranscriptView, envelope: InterviewEnvelope): TranscriptView {
  const latest = envelope.latestTurn;
  let turns = current.turns;

  if (latest) {
    turns = current.turns.some((turn) => turn.id === latest.id)
      ? current.turns.map((turn) => (turn.id === latest.id ? latest : turn))
      : [...current.turns, latest];
  }

  return { interview: envelope.interview, turns };
}

/** The text room (R10): transcript, the answer loop, and the status-specific controls. */
export function InterviewRoom({ transcript }: { transcript: TranscriptView }) {
  const router = useRouter();
  const [state, setState] = useState(transcript);
  const { run, consent } = useConsentGate();
  const [draft, setDraft] = useState("");
  const [pendingAnswerId, setPendingAnswerId] = useState<string | null>(null);
  const [busy, setBusy] = useState<Busy>(null);
  const [error, setError] = useState<string | null>(null);
  const [confirmingEnd, setConfirmingEnd] = useState(false);
  // undefined until the ended room's first read settles; null means the API has no row.
  const [report, setReport] = useState<InterviewReportView | null | undefined>(undefined);
  const [reportError, setReportError] = useState<string | null>(null);
  const [reportLoadFailed, setReportLoadFailed] = useState(false);
  // Counts applied responses so a slower poll cannot overwrite a newer answer or action.
  const appliedRef = useRef(0);

  const { interview, turns } = state;
  const id = interview.id;

  const applyResponse = useCallback((envelope: InterviewEnvelope) => {
    appliedRef.current += 1;
    setState((current) => applyEnvelope(current, envelope));
  }, []);

  const refresh = useCallback(async () => {
    const applied = appliedRef.current;
    try {
      const next = await apiFetch<TranscriptView>(`/api/v1/interviews/${id}/transcript`);
      // A poll that started before a newer response landed would show the answered Turn without it.
      if (appliedRef.current === applied) setState(next);
    } catch {
      // The next poll tries again; a failed read must not hide the current transcript.
    }
  }, [id]);

  const loadReport = useCallback(
    () =>
      apiFetch<InterviewReportView>(`/api/v1/interviews/${id}/report`)
        .then((loaded) => {
          setReport(loaded);
          setReportError(null);
          setReportLoadFailed(false);
        })
        .catch((caught: unknown) => {
          const notFound = caught instanceof ApiError && caught.code === "REPORT_NOT_FOUND";
          setReport(notFound ? null : undefined);
          setReportLoadFailed(!notFound);
          setReportError(
            notFound
              ? null
              : caught instanceof ApiError
                ? caught.message
                : "Couldn't load the report. Try again.",
          );
        }),
    [id],
  );

  useEffect(() => {
    if (interview.status !== "ended") return;

    void loadReport();
  }, [interview.status, loadReport]);

  const retryReport = async () => {
    setReportError(null);

    try {
      setReport(
        await apiFetch<InterviewReportView>(`/api/v1/interviews/${id}/report/retry`, {
          method: "POST",
        }),
      );
    } catch (caught) {
      setReportError(
        caught instanceof ApiError ? caught.message : "Couldn't retry the report. Try again.",
      );
    }
  };

  useEffect(() => {
    if (interview.status !== "active") return;

    return startHeartbeat(id, (envelope) => {
      invalidateBootstrap();
      applyResponse(envelope);
    });
  }, [id, interview.status, applyResponse]);

  // The room does not poll while the tab is hidden; heartbeats still continue.
  useEffect(() => {
    if (interview.status !== "active") return;

    let timer: ReturnType<typeof setInterval> | undefined;
    const sync = () => {
      if (document.visibilityState === "visible") {
        timer ??= setInterval(() => void refresh(), pollIntervalMs);
      } else {
        clearInterval(timer);
        timer = undefined;
      }
    };

    sync();
    document.addEventListener("visibilitychange", sync);

    return () => {
      clearInterval(timer);
      document.removeEventListener("visibilitychange", sync);
    };
  }, [interview.status, refresh]);

  const send = async (answerId: string, text?: string) => {
    setBusy("answer");
    setError(null);

    try {
      const envelope = await run(() =>
        apiFetch<InterviewEnvelope>(`/api/v1/interviews/${id}/answers`, {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify(text === undefined ? { answerId } : { answerId, text }),
        }),
      );

      if (!envelope) {
        // Consent was declined after the answer was already saved; keep it replayable.
        await refresh();
        setPendingAnswerId(answerId);
        return;
      }

      invalidateBootstrap();
      setPendingAnswerId(null);
      setDraft("");
      applyResponse(envelope);
      await refresh();
    } catch (caught) {
      // The answer was saved before the AI call, so the reload makes it visible.
      await refresh();
      setPendingAnswerId(caught instanceof ApiError && caught.status === 409 ? null : answerId);
      setError(caught instanceof ApiError ? caught.message : "Couldn't send the answer. Try again.");
    } finally {
      setBusy(null);
    }
  };

  const act = async (action: Action) => {
    setBusy(action);
    setError(null);

    try {
      const path = `/api/v1/interviews/${id}/${action}`;
      const response =
        action === "complete"
          ? await apiFetch<CompleteInterviewResponse>(path, { method: "POST" })
          : await apiFetch<InterviewEnvelope>(path, { method: "POST" });

      invalidateBootstrap();
      applyResponse(response);
    } catch (caught) {
      if (
        caught instanceof ApiError &&
        caught.status === 409 &&
        (action === "complete" || action === "abandon")
      ) {
        // A retried close after a lost response is success.
        await refresh();
        return;
      }
      if (caught instanceof ApiError && caught.status === 409) await refresh();
      setError(
        caught instanceof ApiError
          ? caught.message
          : "Couldn't update the interview. Try again.",
      );
    } finally {
      setBusy(null);
    }
  };

  const newest = turns.length > 0 ? turns[turns.length - 1] : null;
  const answering =
    interview.status === "active" &&
    (pendingAnswerId !== null || (newest !== null && newest.answer === null));
  const continueAnswerId =
    interview.status === "active" &&
    interview.reservationPhp > 0 &&
    newest !== null &&
    newest.answer !== null &&
    pendingAnswerId === null
      ? newest.answerId
      : null;
  const message = statusCopy[interview.status];
  const hasAnsweredTurn = turns.some((turn) => turn.answer !== null);

  return (
    <div className="flex max-w-3xl flex-col gap-4">
      <ol aria-label="Transcript" className="flex flex-col gap-3">
        {turns.map((turn) => (
          <li key={turn.id} className="flex flex-col gap-1">
            <p className="text-text-primary">{turn.question}</p>
            {turn.answer !== null && (
              <p className="text-sm text-text-secondary">You: {turn.answer}</p>
            )}
          </li>
        ))}
      </ol>

      {message && <p className="text-text-secondary">{message}</p>}
      {interview.pausedReason === "budget" && (
        <p className="text-warning">The AI budget for this interview ran out. It is paused.</p>
      )}
      {interview.durationLimitMinutes > 90 && (
        <p className="text-warning">This interview is scheduled for more than 90 minutes.</p>
      )}

      {interview.status === "ended" && (report !== undefined || reportLoadFailed) && (
        <ReportView
          key={`${report?.id ?? "none"}:${report?.version ?? 0}:${report?.status ?? "none"}`}
          interview={interview}
          report={report}
          error={reportError}
          loadFailed={reportLoadFailed}
          hasAnsweredTurn={hasAnsweredTurn}
          onRetry={() => void retryReport()}
          onReload={() => void loadReport()}
          onUpdated={() => setReportError(null)}
        />
      )}

      {answering && (
        <AnswerForm
          value={draft}
          onChange={setDraft}
          locked={pendingAnswerId !== null}
          onSubmit={() => {
            const text = draft.trim();
            if (text !== "") void send(crypto.randomUUID(), text);
          }}
          busy={busy === "answer"}
        />
      )}

      {continueAnswerId !== null && (
        <div>
          <Button disabled={busy !== null} onClick={() => void send(continueAnswerId)}>
            {busy === "answer" ? "Sending…" : "Continue"}
          </Button>
        </div>
      )}

      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}

      {pendingAnswerId !== null && busy === null && interview.status === "active" && (
        <div>
          <Button variant="outline" onClick={() => void send(pendingAnswerId)}>
            Retry
          </Button>
        </div>
      )}

      {(interview.status === "active" ||
        interview.status === "paused" ||
        interview.status === "interrupted" ||
        interview.status === "expired") && (
        <div className="flex flex-wrap gap-2">
          {(interview.status === "paused" || interview.status === "interrupted") && (
            <Button disabled={busy !== null} onClick={() => void act("resume")}>
              {busy === "resume" ? "Resuming…" : "Resume"}
            </Button>
          )}

          {interview.status === "active" && (
            <Button variant="outline" disabled={busy !== null} onClick={() => void act("pause")}>
              {busy === "pause" ? "Pausing…" : "Pause"}
            </Button>
          )}

          <Button variant="outline" disabled={busy !== null} onClick={() => setConfirmingEnd(true)}>
            End
          </Button>

          {interview.status !== "active" && (
            <Button variant="outline" disabled={busy !== null} onClick={() => void act("abandon")}>
              {busy === "abandon" ? "Abandoning…" : "Abandon"}
            </Button>
          )}
        </div>
      )}

      {closedStatuses.includes(interview.status) && (
        <div>
          <DeleteDialog
            path={`/api/v1/interviews/${id}`}
            title="Delete this interview?"
            body="This deletes the transcript, evaluations and report. This can't be undone."
            onDeleted={() => router.push("/interviews")}
          />
        </div>
      )}

      <Dialog
        open={confirmingEnd}
        onOpenChange={(open) => {
          if (!open) setConfirmingEnd(false);
        }}
      >
        <DialogContent showCloseButton={false}>
          <DialogHeader>
            <DialogTitle>End this interview?</DialogTitle>
          </DialogHeader>
          <p className="text-text-secondary">You won&apos;t be able to answer more questions.</p>
          <DialogFooter>
            <Button type="button" variant="outline" onClick={() => setConfirmingEnd(false)}>
              Cancel
            </Button>
            <Button
              type="button"
              onClick={() => {
                setConfirmingEnd(false);
                void act("complete");
              }}
            >
              End interview
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      <ConsentModal version={consent.version} open={consent.open} onResult={consent.onResult} />
    </div>
  );
}
