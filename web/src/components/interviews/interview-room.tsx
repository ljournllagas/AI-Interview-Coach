"use client";

import { Clock, Pause, Play, Square } from "lucide-react";
import { useRouter } from "next/navigation";
import { useCallback, useEffect, useRef, useState } from "react";

import { useAiAccess } from "@/components/ai/ai-access-provider";
import { AiTierNotice, AiUnavailableNotice } from "@/components/ai/ai-unavailable-notice";
import { ConsentModal } from "@/components/consent/consent-modal";
import { DeleteDialog } from "@/components/deletion/delete-dialog";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { StatusPill } from "@/components/ui/status-pill";
import { SignalOrb } from "@/components/ui/signal-orb";
import { SignalWave } from "@/components/ui/signal-wave";
import { sessionStatus } from "@/lib/interviews/status";
import { aiErrorMessage, isKeyStateError } from "@/lib/api/ai-errors";
import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { takeArrival } from "@/lib/arrival";
import type { CareerProfileRubricStudy } from "@/lib/career-profiles/types";
import { formatManilaDate } from "@/lib/dates";
import { ApiError, userMessage } from "@/lib/api/errors";
import { boardDraftPrefix, boardLimits, clearBoardDrafts, type DesignBoard } from "@/lib/interviews/design-board";
import { applyMermaidText, draftFromBoard, emptyDraft, type BoardDraft } from "@/lib/interviews/mermaid-board";
import { planShares } from "@/lib/interviews/plan-shares";
import type { StudyCompetencyGuidance } from "@/lib/interviews/study-prompt";
import type {
  CompleteInterviewResponse,
  InterviewEnvelope,
  InterviewReportView,
  InterviewStatus,
  TranscriptView,
} from "@/lib/interviews/types";

import { AnswerForm } from "./answer-form";
import { CodeAnswerForm } from "./code-answer-form";
import { DesignBoardEditor } from "./design-board";
import { DesignBoardView } from "./design-board-view";
import { DesignStageBar } from "./design-stage-bar";
import { HintExchange, LearningHintPanel } from "./learning-hints";
import { VoiceRoom } from "./voice/voice-room";
import { useConsentGate } from "./consent-gate";
import { startHeartbeat } from "./heartbeat";
import { ReportRailNav } from "./report-nav";
import { ReportView } from "./report-view";

type Action = "pause" | "resume" | "complete" | "abandon";
type Busy = "answer" | "hint" | Action | null;

const statusCopy: Record<InterviewStatus, string | null> = {
  ready: null,
  active: null,
  paused: "This interview is paused.",
  interrupted: "The interview was interrupted. Resume to continue.",
  expired: "This interview expired.",
  ended: "This interview has ended.",
  abandoned: "This interview was abandoned.",
};

const levelLabels: Record<string, string> = {
  junior: "Junior",
  mid: "Mid-level",
  senior: "Senior",
  architect: "Architect",
  ai_assessed: "AI-assessed",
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

function formatElapsed(seconds: number): string {
  const minutes = Math.floor(seconds / 60);
  const remainder = seconds % 60;

  return `${minutes}:${String(remainder).padStart(2, "0")}`;
}

/** The text room (R10): transcript, the answer loop, and the status-specific controls. */
export function InterviewRoom({
  transcript,
  profileName,
  competencyGuidance,
  codeLanguage = "csharp",
  studyHubCompetencyKeys,
  rubric,
}: {
  transcript: TranscriptView;
  profileName?: string;
  competencyGuidance?: StudyCompetencyGuidance[];
  codeLanguage?: "csharp" | "python";
  studyHubCompetencyKeys?: readonly string[] | null;
  rubric?: CareerProfileRubricStudy | null;
}) {
  const router = useRouter();
  const [state, setState] = useState(transcript);
  const { run, consent } = useConsentGate();
  const { aiAccess, refreshAiAccess } = useAiAccess();
  const aiBlocked = !aiAccess.aiAvailable;
  const [draft, setDraft] = useState("");
  const [draftSavedAt, setDraftSavedAt] = useState<string | null>(null);
  const [pendingAnswerId, setPendingAnswerId] = useState<string | null>(null);
  const [busy, setBusy] = useState<Busy>(null);
  const [error, setError] = useState<string | null>(null);
  const [hintError, setHintError] = useState<string | null>(null);
  const [hintStatus, setHintStatus] = useState<string | null>(null);
  const [failedHint, setFailedHint] = useState<{ hintId: string; turnId: string } | null>(null);
  const [confirmingEnd, setConfirmingEnd] = useState(false);
  // undefined until the ended room's first read settles; null means the API has no row.
  const [report, setReport] = useState<InterviewReportView | null | undefined>(undefined);
  const [reportError, setReportError] = useState<string | null>(null);
  const [reportLoadFailed, setReportLoadFailed] = useState(false);
  // Counts applied responses so a slower poll cannot overwrite a newer answer or action.
  const appliedRef = useRef(0);
  // A declined AI consent locks the answer form, so its Retry button becomes the focus target.
  const retryRef = useRef<HTMLButtonElement>(null);
  const focusRetryRef = useRef(false);
  const questionRef = useRef<HTMLParagraphElement>(null);
  // Set while the learner waits for a question: the control they left, and the question before it.
  const focusQuestionRef = useRef<{ from: Element | null; turnId: string | null } | null>(null);
  const focusReportRef = useRef(false);

  const { interview, turns } = state;
  const id = interview.id;
  const currentTurnId = turns.length > 0 ? turns[turns.length - 1].id : "new";
  const draftKey = `interview-draft:${id}:${currentTurnId}`;
  const boardKey = `${boardDraftPrefix}${id}:${currentTurnId}`;
  const [boardEdit, setBoardEdit] = useState<{ key: string; draft: BoardDraft } | null>(null);
  const [boardError, setBoardError] = useState<string | null>(null);
  const boardErrorRef = useRef<HTMLParagraphElement>(null);
  const stage = turns.at(-1)?.stage;
  const showBoard = Boolean(stage) && stage !== "requirements";
  // A Turn with no draft starts with the board of the previous one, so no read has to land first.
  const boardDraft =
    boardEdit?.key === boardKey
      ? boardEdit.draft
      : draftFromBoard(turns.at(-1)?.board ?? turns.at(-2)?.board ?? null);

  const changeBoard = (next: BoardDraft) => {
    setBoardEdit({ key: boardKey, draft: next });
    try {
      window.localStorage.setItem(boardKey, JSON.stringify(next));
    } catch {
      // A full or blocked store only costs the draft, never the answer.
    }
  };

  useEffect(() => {
    try {
      const stored = window.localStorage.getItem(boardKey);
      // eslint-disable-next-line react-hooks/set-state-in-effect
      if (stored) setBoardEdit({ key: boardKey, draft: { ...emptyDraft, ...(JSON.parse(stored) as BoardDraft) } });
    } catch {
      // A damaged draft is dropped; the Turn starts with the previous board.
    }
  }, [boardKey]);

  useEffect(() => {
    if (boardError) boardErrorRef.current?.focus();
  }, [boardError]);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect
    setDraft(window.localStorage.getItem(draftKey) ?? "");
    setDraftSavedAt(null);
  }, [draftKey]);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect
    setHintError(null);
    setHintStatus(null);
    setFailedHint(null);
  }, [currentTurnId]);

  useEffect(() => {
    if (draft.trim() === "") {
      window.localStorage.removeItem(draftKey);
      return;
    }

    const timer = setTimeout(() => {
      window.localStorage.setItem(draftKey, draft);
      setDraftSavedAt(
        new Date().toLocaleTimeString("en-PH", { hour: "2-digit", minute: "2-digit" }),
      );
    }, 400);

    return () => clearTimeout(timer);
  }, [draft, draftKey]);

  // The locked form cannot take focus; hand it to the Retry the decline reveals.
  useEffect(() => {
    if (!focusRetryRef.current || pendingAnswerId === null) return;

    focusRetryRef.current = false;
    retryRef.current?.focus();
  }, [pendingAnswerId]);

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
              : userMessage(caught, "Couldn't load the report. Try again."),
          );
        }),
    [id],
  );

  useEffect(() => {
    if (interview.status !== "ended") return;

    void loadReport();
  }, [interview.status, loadReport]);

  const retryReport = async () => {
    if (aiBlocked) return;
    setReportError(null);

    try {
      setReport(
        await apiFetch<InterviewReportView>(`/api/v1/interviews/${id}/report/retry`, {
          method: "POST",
        }),
      );
    } catch (caught) {
      if (isKeyStateError(caught)) void refreshAiAccess();
      setReportError(aiErrorMessage(caught, "Couldn't retry the report. Try again."));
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
    if (aiBlocked) return;
    setError(null);
    setBoardError(null);
    focusQuestionRef.current = { from: document.activeElement, turnId: currentTurnId };
    let sent = showBoard ? boardDraft : null;

    try {
      // A retry posts no text: the server already holds that answer and its board.
      let board: DesignBoard | undefined;
      if (sent && text !== undefined) {
        setBusy("answer"); // Locks the answer and the board while pending Mermaid text is read.
        const read = await applyMermaidText(sent);
        sent = read.draft;
        changeBoard(sent);
        // Text made from a large board can pass the server limit; the board is complete without it.
        const current =
          !sent.textIsOld &&
          !read.error &&
          sent.mermaidText !== null &&
          sent.mermaidText.length <= boardLimits.mermaidText;
        board = sent.board ? { ...sent.board, ...(current && { mermaidText: sent.mermaidText }) } : undefined;
      }

      // Busy only while the request runs, so the button the consent dialog returns to stays enabled.
      const envelope = await run(async () => {
        setBusy("answer");
        try {
          return await apiFetch<InterviewEnvelope>(`/api/v1/interviews/${id}/answers`, {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify(text === undefined ? { answerId } : { answerId, text, board }),
          });
        } finally {
          setBusy(null);
        }
      });

      if (!envelope) {
        // Consent was declined after the answer was already saved; keep it replayable.
        await refresh();
        focusRetryRef.current = true;
        setPendingAnswerId(answerId);
        return;
      }

      invalidateBootstrap();
      clearBoardDrafts(id); // The server holds the sent board now.
      setPendingAnswerId(null);
      setDraft("");
      const nextTurnId = envelope.latestTurn?.id;
      if (sent && nextTurnId && nextTurnId !== currentTurnId) {
        setBoardEdit({ key: `${boardDraftPrefix}${id}:${nextTurnId}`, draft: sent });
      }
      applyResponse(envelope);
      await refresh();
    } catch (caught) {
      // The answer was saved before the AI call, so the reload makes it visible.
      await refresh();
      focusQuestionRef.current = null;
      if (isKeyStateError(caught)) void refreshAiAccess();
      const boardMessage =
        caught instanceof ApiError && caught.status === 400 ? caught.fieldErrors?.board?.[0] : undefined;
      if (boardMessage) {
        // Nothing was saved: keep the answer and the board editable for the next send.
        setPendingAnswerId(null);
        setBoardError(boardMessage);
        return;
      }
      setPendingAnswerId(caught instanceof ApiError && caught.status === 409 ? null : answerId);
      setError(
        caught instanceof ApiError && caught.code && !/^Request failed with status/.test(caught.message)
          ? aiErrorMessage(caught, caught.message)
          : "Couldn't send the answer. Your text is still here - try again.",
      );
    } finally {
      setBusy(null);
    }
  };

  const requestHint = async (turnId: string, hintId: string) => {
    if (aiBlocked) return;

    try {
      const envelope = await run(async () => {
        setBusy("hint");
        try {
          return await apiFetch<InterviewEnvelope>(
            `/api/v1/interviews/${id}/turns/${turnId}/hints`,
            {
              method: "POST",
              headers: { "Content-Type": "application/json" },
              body: JSON.stringify({ hintId }),
            },
          );
        } finally {
          setBusy(null);
        }
      });

      if (!envelope) return;

      invalidateBootstrap();
      setFailedHint(null);
      setHintError(null);
      setHintStatus("Hint added.");
      applyResponse(envelope);
    } catch (caught) {
      if (isKeyStateError(caught)) void refreshAiAccess();
      setHintError(aiErrorMessage(caught, "Couldn't get a hint. Try again."));
      setFailedHint({ hintId, turnId });
    }
  };

  useEffect(() => {
    if (takeArrival(`/interviews/${id}`)) focusQuestionRef.current = { from: null, turnId: null };
  }, [id]);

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
      if (action === "complete") focusReportRef.current = true;
      applyResponse(response);
      router.refresh();
    } catch (caught) {
      if (
        caught instanceof ApiError &&
        caught.status === 409 &&
        (action === "complete" || action === "abandon")
      ) {
        // A retried close after a lost response is success.
        if (action === "complete") focusReportRef.current = true;
        await refresh();
        router.refresh();
        return;
      }
      if (caught instanceof ApiError && caught.status === 409) await refresh();
      const retry =
        action === "pause"
          ? "Couldn't pause the session."
          : action === "resume"
            ? "Couldn't resume the session."
            : action === "abandon"
              ? "Couldn't abandon the session."
              : "Couldn't end the session.";
      setError(
        caught instanceof ApiError &&
          caught.code &&
          !/^Request failed with status/.test(caught.message)
          ? caught.message
          : `${retry} Try again.`,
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
  const active = interview.status === "active";
  // Nothing is running or reserved once a session is over, so the clock goes with it.
  const closed =
    interview.status === "ended" ||
    interview.status === "abandoned" ||
    interview.status === "expired";
  const voiceActive =
    interview.channel === "voice" &&
    (interview.status === "active" || interview.status === "paused" || interview.status === "interrupted");
  const questionShown = answering && !voiceActive;

  // Opening the room and sending an answer both remove the control in use, so the question takes the focus.
  useEffect(() => {
    const waiting = focusQuestionRef.current;
    if (!waiting || !questionShown || waiting.turnId === currentTurnId) return;

    focusQuestionRef.current = null;
    const focused = document.activeElement;
    if (focused === null || focused === document.body || focused === waiting.from) {
      questionRef.current?.focus();
    }
  }, [questionShown, currentTurnId]);

  const priorTurns = answering && newest !== null ? turns.slice(0, -1) : turns;
  const shares = planShares(interview.coverage);
  const showHints =
    active &&
    interview.channel === "text" &&
    interview.mode === "learning" &&
    newest !== null &&
    newest.answer === null &&
    !voiceActive;
  const currentFailedHint = newest !== null && failedHint?.turnId === newest.id ? failedHint : null;
  const visibleHintError = currentFailedHint ? hintError : null;

  return (
    <div className="grid gap-5 xl:grid-cols-[minmax(0,1fr)_20rem]">
      <div
        className={`${interview.status === "ended" ? "static" : "sticky top-16 z-20"} flex flex-wrap items-center gap-x-4 gap-y-2 rounded-panel border border-border bg-background/85 px-4 py-3 text-sm backdrop-blur-xl xl:static xl:col-span-2`}
      >
        <span className="hidden lg:inline-flex">
          <StatusPill
            tone={sessionStatus({ status: interview.status, reportStatus: report?.status ?? null }).tone}
          >
            {sessionStatus({ status: interview.status, reportStatus: report?.status ?? null }).label}
          </StatusPill>
        </span>
        {closed ? (
          <span className="text-text-secondary">
            {formatManilaDate(interview.endedAt ?? interview.createdAt)} ·{" "}
            {interview.durationLimitMinutes} min · rubric {interview.rubricVersion}
          </span>
        ) : (
          <span className="flex items-center gap-1.5 text-text-secondary">
            <Clock aria-hidden className="size-4" />
            <span className="hidden sm:inline metric text-base font-semibold text-text-primary">
              {formatElapsed(interview.activeSeconds)}
            </span>
            <span className="hidden sm:inline">elapsed ·</span>
            <span className="metric text-base font-semibold text-text-primary">
              {formatElapsed(Math.max(0, interview.durationLimitMinutes * 60 - interview.activeSeconds))}
            </span>{" "}
            left
          </span>
        )}
        <span className="hidden text-text-secondary sm:inline">
          {levelLabels[interview.targetLevel] ?? interview.targetLevel}
        </span>
        {!closed && (
          <>
            <span className="hidden text-text-secondary sm:inline">
              {interview.mode === "learning" ? "Learning Mode" : "Interview Mode"}
            </span>
            <span className="hidden rounded-full bg-surface px-2 py-0.5 text-xs text-text-secondary ring-1 ring-border sm:inline">
              {interview.channel === "voice" ? "Voice" : "Text"}
            </span>
          </>
        )}
        {!closed && (
          <span className="hidden text-xs text-text-secondary sm:ml-auto sm:inline">
            {turns.length} {turns.length === 1 ? "question" : "questions"} so far
          </span>
        )}

        {(active ||
          interview.status === "paused" ||
          interview.status === "interrupted" ||
          interview.status === "expired") && (
          <div className="ml-auto flex flex-wrap gap-2">
            {(interview.status === "paused" || interview.status === "interrupted") && (
              <Button disabled={busy !== null} onClick={() => void act("resume")}>
                <Play aria-hidden />
                {busy === "resume" ? "Resuming…" : "Resume"}
              </Button>
            )}
            {active && !voiceActive && (
              <Button variant="outline" disabled={busy !== null} onClick={() => void act("pause")}>
                <Pause aria-hidden />
                {busy === "pause" ? "Pausing…" : "Pause"}
              </Button>
            )}
            {interview.status !== "ended" && !voiceActive && (
              <Button
                variant="destructiveOutline"
                disabled={busy !== null}
                onClick={() => setConfirmingEnd(true)}
              >
                <Square aria-hidden />
                End
              </Button>
            )}
            {!active && interview.status !== "ended" && (
              <Button
                variant="destructiveOutline"
                disabled={busy !== null}
                onClick={() => void act("abandon")}
              >
                {busy === "abandon" ? "Abandoning…" : "Abandon"}
              </Button>
            )}
          </div>
        )}
        {error && (
          <p
            role="alert"
            className="w-full rounded-field border border-danger/30 bg-danger/5 px-3 py-2 text-sm text-danger dark:border-danger/50 dark:bg-danger/10"
          >
            {error}
          </p>
        )}
      </div>

      <div className="flex min-w-0 max-w-[820px] flex-col gap-4">
        {message &&
          (interview.status === "ended" ? (
            <p className="sr-only">{message}</p>
          ) : (
            <p className="rounded-field border border-border bg-surface px-3 py-2 text-sm text-text-secondary">
              {message}
            </p>
          ))}

        {!closed && aiBlocked && <AiUnavailableNotice feature="interview" />}
        {!closed && !aiBlocked && <AiTierNotice />}

        {interview.pausedReason === "budget" && (
          <p className="rounded-field border border-warning/30 bg-warning/5 px-3 py-2 text-sm text-warning">
            The AI budget for this interview ran out. It is paused.
          </p>
        )}
        {interview.durationLimitMinutes > 90 && (
          <p className="text-sm text-warning">This interview is scheduled for more than 90 minutes.</p>
        )}
        {active && !voiceActive && interview.activeSeconds >= 90 * 60 && (
          <p className="text-sm text-warning">
            You are past the 90-minute mark. The session ends at 120 minutes.
          </p>
        )}

        {interview.status === "ended" && (report !== undefined || reportLoadFailed) && (
          <ReportView
            key={`${report?.id ?? "none"}:${report?.version ?? 0}:${report?.status ?? "none"}`}
            interview={interview}
            turns={turns}
            report={report}
            error={reportError}
            loadFailed={reportLoadFailed}
            hasAnsweredTurn={hasAnsweredTurn}
            onRetry={() => void retryReport()}
            onReload={() => void loadReport()}
            onUpdated={() => setReportError(null)}
            profileName={profileName}
            competencyGuidance={competencyGuidance}
            studyHubCompetencyKeys={studyHubCompetencyKeys}
            rubric={rubric}
            focusRef={focusReportRef}
          />
        )}

        {interview.status === "ended" ? (
          <details
            id="report-transcript"
            className="scroll-mt-12 rounded-panel border border-border bg-surface p-4 xl:scroll-mt-4"
          >
            <summary className="flex min-h-11 cursor-pointer items-center text-sm font-medium text-text-primary">
              Transcript · {turns.length} {turns.length === 1 ? "question" : "questions"}
            </summary>
            <ol aria-label="Transcript" className="mt-4 flex flex-col gap-3">
              {turns.map((turn) => (
                <li
                  key={turn.id}
                  id={`question-${turn.id}`}
                  className="flex scroll-mt-12 flex-col gap-2 border-t border-border pt-3 first:border-t-0 first:pt-0 xl:scroll-mt-4"
                >
                  <p className="text-xs font-medium tracking-[0.12em] text-text-muted uppercase">
                    Question {turn.sequence}
                  </p>
                  <p className="whitespace-pre-line text-text-primary">{turn.question}</p>
                  {turn.answer !== null ? (
                    <p className="border-l-2 border-border-strong pl-3 text-sm text-text-secondary">
                      {turn.answer}
                    </p>
                  ) : (
                    <p className="text-sm font-medium text-warning">
                      Unanswered — the session ended before this question was answered.
                    </p>
                  )}
                  {turn.board && <DesignBoardView board={turn.board} />}
                  {turn.hints.length > 0 && (
                    <div className="flex flex-col gap-2 border-l-2 border-border-strong pl-3">
                      {turn.answer !== null && (
                        <p className="text-xs font-medium text-text-secondary">Hinted answer</p>
                      )}
                      <HintExchange hints={turn.hints} />
                    </div>
                  )}
                </li>
              ))}
            </ol>
          </details>
        ) : priorTurns.length > 0 ? (
          <details className="rounded-panel border border-border bg-surface p-4">
            <summary className="flex min-h-11 cursor-pointer items-center text-sm font-medium text-text-primary">
              Previous questions · {priorTurns.length}
            </summary>
            <ol aria-label="Transcript" className="mt-4 flex flex-col gap-3">
              {priorTurns.map((turn) => (
                <li
                  key={turn.id}
                  id={`question-${turn.id}`}
                  className="flex scroll-mt-12 flex-col gap-2 border-t border-border pt-3 first:border-t-0 first:pt-0 xl:scroll-mt-4"
                >
                  <p className="text-xs font-medium tracking-[0.12em] text-text-muted uppercase">
                    Question {turn.sequence}
                  </p>
                  <p className="whitespace-pre-line text-text-primary">{turn.question}</p>
                  {turn.answer !== null ? (
                    <p className="border-l-2 border-border-strong pl-3 text-sm text-text-secondary">
                      {turn.answer}
                    </p>
                  ) : (
                    <p className="text-sm font-medium text-text-muted">No answer was recorded.</p>
                  )}
                  {turn.board && <DesignBoardView board={turn.board} />}
                  {turn.hints.length > 0 && (
                    <div className="flex flex-col gap-2 border-l-2 border-border-strong pl-3">
                      {turn.answer !== null && (
                        <p className="text-xs font-medium text-text-secondary">Hinted answer</p>
                      )}
                      <HintExchange hints={turn.hints} />
                    </div>
                  )}
                </li>
              ))}
            </ol>
          </details>
        ) : null}

        {voiceActive && (
          <VoiceRoom
            transcript={state}
            onEnvelope={(envelope, endedByLearner = false) => {
              if (endedByLearner) focusReportRef.current = true;
              const statusChanged = envelope.interview.status !== interview.status;
              applyResponse(envelope);
              if (envelope.ended || statusChanged) router.refresh();
            }}
          />
        )}

        {answering && !voiceActive && newest !== null && (
          <section
            aria-label="Current question"
            className="studio-panel relative overflow-hidden p-5 sm:p-6"
          >
            {/* The right padding keeps the text clear of the signal graphic. */}
            <div className="relative z-10 flex flex-col gap-3 sm:pr-44">
              <div className="flex flex-wrap items-center gap-2">
                <span className="inline-flex items-center gap-2 rounded-full border border-signal/40 bg-signal/10 px-2.5 py-1 text-xs font-semibold tracking-[0.12em] text-primary uppercase">
                  <span
                    aria-hidden
                    className="size-1.5 rounded-full bg-signal shadow-[0_0_8px_var(--palette-mint-400)]"
                  />
                  Answering now · Question {newest.sequence}
                </span>
                {newest.isFollowUp && (
                  <span className="rounded-full border border-border bg-surface px-2.5 py-1 text-xs font-medium tracking-wide text-text-secondary uppercase">
                    Follow-up
                  </span>
                )}
              </div>
              <p
                ref={questionRef}
                tabIndex={-1}
                className="scroll-mt-36 rounded-field font-heading text-2xl leading-[1.12] font-semibold text-balance whitespace-pre-line text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] sm:text-3xl"
              >
                {newest.question}
              </p>
              <div className="h-7 w-full sm:hidden">
                <SignalWave count={34} seed={13} active />
              </div>
            </div>
            <div className="pointer-events-none absolute -right-12 -bottom-20 hidden w-56 opacity-80 sm:block">
              <SignalOrb live />
            </div>
          </section>
        )}

        {interview.status === "active" && !voiceActive && newest === null && (
          <div className="studio-panel flex items-center gap-4 p-4">
            <SignalOrb live className="w-14 shrink-0" />
            <p className="text-sm text-text-secondary">Preparing your first question…</p>
          </div>
        )}

        {active && newest !== null && newest.answer !== null && (
          <p role="status" className="flex items-center gap-2 text-sm text-text-secondary">
            <span aria-hidden className="size-1.5 rounded-full bg-success" />
            Answer recorded and saved to this interview.
          </p>
        )}

        {showHints && newest !== null && (
          <LearningHintPanel
            hints={newest.hints}
            busy={busy === "hint"}
            error={visibleHintError}
            disabled={busy !== null || pendingAnswerId !== null || currentFailedHint !== null}
            aiBlocked={aiBlocked}
            statusMessage={hintStatus}
            onRequest={() => {
              const hintId = crypto.randomUUID();
              void requestHint(newest.id, hintId);
            }}
            onRetry={() => {
              if (currentFailedHint) {
                void requestHint(currentFailedHint.turnId, currentFailedHint.hintId);
              }
            }}
          />
        )}

        {answering && !voiceActive && newest !== null && (
          <div className="rounded-panel border border-border bg-surface p-4">
            {newest.questionType === "codeWriting" ? (
              <CodeAnswerForm
                value={draft}
                onChange={setDraft}
                locked={pendingAnswerId !== null || aiBlocked || busy !== null}
                onSubmit={() => {
                  const text = draft.trim();
                  if (text !== "") void send(crypto.randomUUID(), text);
                }}
                busy={busy === "answer"}
                savedAt={draftSavedAt}
                language={codeLanguage}
              />
            ) : (
              <AnswerForm
                value={draft}
                onChange={setDraft}
                locked={pendingAnswerId !== null || aiBlocked || busy !== null}
                onSubmit={() => {
                  const text = draft.trim();
                  if (text !== "") void send(crypto.randomUUID(), text);
                }}
                busy={busy === "answer"}
                savedAt={draftSavedAt}
                nameWarning={newest.questionType === "behavioral"}
              />
            )}
          </div>
        )}

        {answering && !voiceActive && showBoard && (
          <div className="flex flex-col gap-3 rounded-panel border border-border bg-surface p-4">
            {boardError && (
              <p ref={boardErrorRef} tabIndex={-1} role="alert" className="text-sm font-medium text-danger">
                {boardError}
              </p>
            )}
            <DesignBoardEditor
              key={currentTurnId}
              value={boardDraft}
              onChange={changeBoard}
              disabled={pendingAnswerId !== null || aiBlocked || busy !== null}
            />
          </div>
        )}

        {continueAnswerId !== null && !voiceActive && (
          <div>
            <Button disabled={busy !== null || aiBlocked} onClick={() => void send(continueAnswerId)}>
              {busy === "answer" ? "Sending…" : "Continue"}
            </Button>
          </div>
        )}

        {pendingAnswerId !== null && !voiceActive && busy === null && interview.status === "active" && (
          <div>
            <Button
              ref={retryRef}
              variant="outline"
              disabled={aiBlocked}
              onClick={() => void send(pendingAnswerId)}
            >
              Retry
            </Button>
          </div>
        )}
      </div>

      <aside aria-label="Session details" className="flex flex-col gap-4 xl:sticky xl:top-20 xl:self-start">
        {interview.status === "ended" && report?.status === "completed" && (
          <ReportRailNav
            questions={report.evaluations.map((evaluation) => ({
              id: `review-${evaluation.turnId}`,
              label: `Question ${evaluation.sequence}`,
            }))}
          />
        )}
        <div className="flex flex-col gap-3 rounded-panel border border-border bg-surface p-4 text-sm">
          <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">Session</p>
          <p className="font-medium text-text-primary">
            {profileName ?? interview.careerProfileKey}
          </p>
          <dl className="flex flex-col gap-2 text-text-secondary">
            <div className="flex items-center justify-between gap-2">
              <dt>Mode</dt>
              <dd className="text-text-primary">
                {interview.mode === "learning" ? "Learning" : "Interview"}
              </dd>
            </div>
            <div className="flex items-center justify-between gap-2">
              <dt>Channel</dt>
              <dd className="text-text-primary">{interview.channel === "voice" ? "Voice" : "Text"}</dd>
            </div>
          </dl>
        </div>

        {!closedStatuses.includes(interview.status) && interview.designRound && (
          <div className="flex flex-col gap-3 rounded-panel border border-border bg-surface p-4 text-sm break-words">
            <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
              Design round
            </p>
            <h2 className="font-heading text-lg leading-snug font-semibold text-text-primary">
              {interview.designRound.title}
            </h2>
            <p className="text-text-primary">{interview.designRound.goal}</p>
            <p className="text-text-secondary">{interview.designRound.context}</p>
            <DesignStageBar
              stages={interview.designRound.stages}
              current={newest?.stage ?? null}
              activeSeconds={interview.activeSeconds}
              durationMinutes={interview.durationLimitMinutes}
            />
          </div>
        )}

        {!closedStatuses.includes(interview.status) && !interview.designRound && (
        <div className="flex flex-col gap-2 rounded-panel border border-border bg-surface p-4 text-sm">
          <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
            Plan coverage
          </p>
          <ul className="flex flex-col gap-1.5">
            {interview.coverage.map((row, index) => (
              <li key={row.competencyKey} className="flex items-center justify-between gap-2">
                <span className="text-text-secondary">{row.displayName}</span>
                <span className="text-xs text-text-muted tabular-nums">
                  {row.minutes} min · {shares[index]}%
                </span>
              </li>
            ))}
          </ul>
          <p className="text-sm text-text-muted">
            Plan only — the question count adapts as you answer.
          </p>
        </div>
        )}

        {!closedStatuses.includes(interview.status) && (
          <p className="text-sm text-text-muted">
            {interview.mode === "interview"
              ? "In Interview Mode, scores stay hidden until the session ends."
              : "Learning mode: feedback arrives with the final report."}
          </p>
        )}

      </aside>

      {closedStatuses.includes(interview.status) && (
        <div className="flex max-w-[820px] flex-col gap-2 rounded-panel border border-danger/30 bg-danger/5 p-4 print:hidden dark:border-danger/50 dark:bg-danger/10">
          <p className="text-xs font-semibold tracking-[0.12em] text-danger uppercase">Danger zone</p>
          <p className="text-sm text-text-secondary">
            This removes the transcript, evaluations and report for this session. It cannot be
            undone.
          </p>
          <div>
            <DeleteDialog
              path={`/api/v1/interviews/${id}`}
              title="Delete this interview?"
              body="This deletes the transcript, evaluations and report. This can't be undone."
              triggerLabel="Delete this interview"
              confirmLabel="Delete interview"
              onDeleted={() => {
                clearBoardDrafts(id);
                router.push("/interviews");
              }}
            />
          </div>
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
          <DialogDescription className="text-text-secondary">You won&apos;t be able to answer more questions.
              {hasAnsweredTurn && " You still get your report."}</DialogDescription>
          <DialogFooter>
            <Button type="button" variant="outline" onClick={() => setConfirmingEnd(false)}>
              Cancel
            </Button>
            <Button
              type="button"
              variant="destructive"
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



