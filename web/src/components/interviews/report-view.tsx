"use client";

import {
  AlertTriangle,
  Check,
  CheckCircle2,
  ChevronDown,
  ChevronRight,
  Copy,
  Download,
  Loader2,
  Printer,
  RefreshCw,
} from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { ScoreBar } from "@/components/ui/score-bar";
import { ScoreRing } from "@/components/ui/score-ring";

import { AnswerDiffView } from "./answer-diff";
import { DesignBoardView } from "./design-board-view";
import { designStageName } from "./design-stage-bar";
import { HintExchange } from "./learning-hints";
import { ReportSectionExplainer, type ReportExplainerChoice } from "./report-item-explainer";
import { ReportNav, revealSection } from "./report-nav";
import { ScoreCheckSection } from "./score-check";
import { StarRow } from "./star-row";
import { Fragment, useEffect, useLayoutEffect, useRef, useState, type ReactNode, type RefObject } from "react";

import { useAiAccess } from "@/components/ai/ai-access-provider";
import { AiUnavailableNotice } from "@/components/ai/ai-unavailable-notice";
import { RubricBandExplainer } from "@/components/rubric/rubric-band-explainer";
import { Button, LinkButton } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { StatusPill } from "@/components/ui/status-pill";
import { apiFetch } from "@/lib/api/client";
import { userMessage } from "@/lib/api/errors";
import { competencyHubHref } from "@/lib/career-profiles/links";
import type { CareerProfileRubricStudy } from "@/lib/career-profiles/types";
import { formatManilaDate } from "@/lib/dates";
import { renderInlineCode } from "@/lib/glossary/inline-code";
import { behavioralName, closingKey, introductionKey } from "@/lib/interviews/behavioral";
import { explainRubricBand } from "@/lib/interviews/rubric-band";
import { scoreBand } from "@/lib/interviews/score-band";
import {
  buildStudyPrompt,
  targetScoreForLevel,
  type StudyCompetencyGuidance,
} from "@/lib/interviews/study-prompt";
import type {
  InterviewDetail,
  InterviewReportDocument,
  InterviewReportView,
  TurnView,
} from "@/lib/interviews/types";
import type { PracticeDrillView } from "@/lib/practice/types";

const pollIntervalMs = 5_000;
const pendingRetryAfterMs = 2 * 60_000;

const levelLabels: Record<string, string> = {
  junior: "Junior",
  mid: "Mid-level",
  senior: "Senior",
  architect: "Architect",
};

const designStatuses = {
  met: { label: "Met", tone: "border-success/40 text-success" },
  partial: { label: "Partly met", tone: "border-warning/40 text-warning" },
  missing: { label: "Missing", tone: "border-danger/40 text-danger" },
};

function scoreLabel(score: number | null, assessed: boolean): string {
  return assessed && score !== null ? score.toFixed(1) : "Not assessed";
}

function levelLabel(level: string): string {
  return levelLabels[level] ?? level;
}

/** An answer that is only punctuation or ellipsis is not a suggestion. */
function hasSubstance(value: string | null | undefined): boolean {
  return (value ?? "").replace(/[^\p{L}\p{N}]/gu, "").length > 0;
}

/**
 * Names a report item in the "What to explain" select by its first words, so the learner can
 * tell the items apart without opening each one. Backticks are dropped: an option shows plain text.
 */
export function explainerItemLabel(text: string, maxLength = 60): string {
  const plain = text.replace(/`/g, "").replace(/\s+/g, " ").trim();
  if (plain.length <= maxLength) return plain;

  const cut = plain.slice(0, maxLength - 1);
  const lastSpace = cut.lastIndexOf(" ");
  const words = lastSpace > maxLength / 2 ? cut.slice(0, lastSpace) : cut;

  return `${words.replace(/[\s.,;:!?-]+$/u, "")}…`;
}

/** Whether the versioned rubric has band guidance for this dimension and score. */
function hasRubricGuidance(
  rubric: Pick<CareerProfileRubricStudy, "dimensions"> | null | undefined,
  dimensionKey: string,
  score: number,
): boolean {
  const { current, next } = explainRubricBand(rubric, dimensionKey, score);
  return current !== null || next !== null;
}

/** The state shown in place of a report. It hands its focus on when something replaces it. */
function ReportStatus({
  focusRef,
  children,
}: {
  focusRef?: RefObject<boolean>;
  children: ReactNode;
}) {
  const ref = useRef<HTMLDivElement>(null);

  useLayoutEffect(() => {
    const element = ref.current;
    if (!focusRef || !element) return;
    if (focusRef.current) {
      focusRef.current = false;
      element.focus();
    }
    return () => {
      if (element.contains(document.activeElement)) focusRef.current = true;
    };
  }, [focusRef]);

  return (
    <div
      ref={ref}
      role="group"
      aria-label="Report status"
      tabIndex={-1}
      className="flex scroll-mt-20 flex-col gap-5 rounded-panel outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]"
    >
      {children}
    </div>
  );
}

/** The ended-room report (R10): scores, coverage, per-question evaluations, and the retry states. */
/** Items in one question that can be explained: each substantive improvement, then the stronger answer. */
function questionExplainerChoices(
  evaluation: InterviewReportView["evaluations"][number],
): ReportExplainerChoice[] {
  const choices: ReportExplainerChoice[] = evaluation.weaknesses.flatMap((weakness, index) =>
    hasSubstance(weakness)
      ? [
          {
            key: `improvement-${index}`,
            label: explainerItemLabel(weakness),
            item: { itemKind: "turn_improvement" as const, turnId: evaluation.turnId, itemIndex: index },
            sourceLabel: `question ${evaluation.sequence}, improvement ${index + 1}`,
          },
        ]
      : [],
  );
  if (hasSubstance(evaluation.improvedAnswer)) {
    choices.push({
      key: "stronger-answer",
      label: "Stronger answer",
      item: { itemKind: "stronger_answer", turnId: evaluation.turnId },
      sourceLabel: `question ${evaluation.sequence}, stronger answer`,
    });
  }

  return choices;
}

/** Each assessed dimension with evidence can be explained. */
function dimensionExplainerChoices(
  dimensions: readonly InterviewReportDocument["dimensions"][number][],
): ReportExplainerChoice[] {
  return dimensions
    .filter((dimension) => dimension.assessed && hasSubstance(dimension.evidence))
    .map((dimension) => ({
      key: dimension.key,
      label: dimension.displayName,
      item: { itemKind: "report_dimension" as const, dimensionKey: dimension.key },
      sourceLabel: `${dimension.displayName} evidence`,
    }));
}

/** The rubric band and the next band, shown open for the weakest dimension (all on request). */
function RubricBandGuidance({
  rubric,
  dimensionKey,
  displayName,
  score,
}: {
  rubric: Pick<CareerProfileRubricStudy, "dimensions"> | null | undefined;
  dimensionKey: string;
  displayName: string;
  score: number;
}) {
  const { current, next } = explainRubricBand(rubric, dimensionKey, score);
  if (current === null && next === null) return null;

  return (
    <section
      aria-label={`Rubric guidance for ${displayName}`}
      data-rubric-open
      className="flex flex-col gap-1 rounded-field border border-border bg-background/60 px-3 py-2.5 text-sm leading-relaxed text-text-secondary"
    >
      <p className="text-xs font-medium text-text-muted">Rubric band guidance</p>
      {current !== null && <p>{`Band ${current.band}: ${current.description}`}</p>}
      {next !== null && <p>{`To reach band ${next.band}: ${next.description}`}</p>}
    </section>
  );
}

/**
 * A readable label for a competency the interview plan does not name, so a raw key such as
 * `dotnet.secure-coding` never shows: the last segment, with words in sentence case.
 */
export function readableCompetencyKey(key: string): string {
  const segment = key.split(".").filter(Boolean).pop() ?? key;
  const words = segment.replace(/[-_]+/g, " ").trim();
  if (words === "") return key;

  return words.charAt(0).toUpperCase() + words.slice(1);
}

export function ReportView({
  interview,
  turns = [],
  report: initialReport,
  error,
  loadFailed,
  hasAnsweredTurn,
  onRetry,
  onReload,
  onUpdated,
  profileName,
  competencyGuidance,
  studyHubCompetencyKeys,
  rubric,
  sample = false,
  focusRef,
}: {
  interview: InterviewDetail;
  turns?: TurnView[];
  report: InterviewReportView | null | undefined;
  error: string | null;
  loadFailed: boolean;
  hasAnsweredTurn: boolean;
  onRetry: () => void;
  onReload: () => void;
  onUpdated: () => void;
  profileName?: string;
  competencyGuidance?: StudyCompetencyGuidance[];
  studyHubCompetencyKeys?: readonly string[] | null;
  rubric?: CareerProfileRubricStudy | null;
  /** The public sample report: no learner actions and no API call. */
  sample?: boolean;
  /** True when the next state or report shown here must take the focus. */
  focusRef?: RefObject<boolean>;
}) {
  const router = useRouter();
  const { aiAccess } = useAiAccess();
  const aiBlocked = !aiAccess.aiAvailable;
  // A pending row polls itself; the room remounts this view when it hands over a newer row.
  const [live, setLive] = useState<InterviewReportView | undefined>(undefined);
  const [stalePending, setStalePending] = useState(false);
  const [copyState, setCopyState] = useState<"idle" | "copied" | "failed">("idle");
  const [studyPromptOpen, setStudyPromptOpen] = useState(false);
  const [drillBusyTurnId, setDrillBusyTurnId] = useState<string | null>(null);
  const [drillError, setDrillError] = useState<string | null>(null);
  // Questions where the learner asked for rubric guidance on every dimension, not just the weakest.
  const [allGuidanceTurnIds, setAllGuidanceTurnIds] = useState<ReadonlySet<string>>(
    () => new Set(),
  );
  // Whether the learner asked for rubric guidance on every report dimension, not just the weakest.
  const [allDimensionGuidance, setAllDimensionGuidance] = useState(false);
  const report = live ?? initialReport;
  const pending = report?.status === "pending";

  const headingRef = useRef<HTMLHeadingElement>(null);
  const hasDocument = Boolean(report?.report);
  useLayoutEffect(() => {
    if (!focusRef?.current || !headingRef.current) return;
    focusRef.current = false;
    headingRef.current.focus();
  }, [focusRef, hasDocument]);

  useEffect(() => {
    if (sample || interview.status !== "ended" || !pending) return;

    const timer = setInterval(() => {
      if (document.visibilityState !== "visible") return;

      apiFetch<InterviewReportView>(`/api/v1/interviews/${interview.id}/report`)
        .then((loaded) => {
          setLive(loaded);
          onUpdated();
        })
        // Keep the pending row; the next poll tries again.
        .catch(() => undefined);
    }, pollIntervalMs);

    return () => clearInterval(timer);
  }, [interview.id, interview.status, pending, onUpdated, sample]);

  // A pending row older than two minutes is retryable before the server notices (R10).
  useEffect(() => {
    if (report?.status !== "pending") return;

    const age = Date.now() - Date.parse(report.createdAt);
    const timer = setTimeout(() => setStalePending(true), Math.max(0, pendingRetryAfterMs - age));

    return () => clearTimeout(timer);
  }, [report?.createdAt, report?.status]);

  if (interview.status !== "ended") return null;

  const reportDocument = report?.report ?? null;
  const canRetry = !sample && hasAnsweredTurn && (report?.status === "failed" || (pending && stalePending));
  // R9: Learning Mode, AI-assessed and unfinished reports never show comparables.
  const comparables =
    report?.status === "completed" &&
    interview.mode !== "learning" &&
    interview.targetLevel !== "ai_assessed"
      ? report.comparable
      : [];

  const currentEndedAt = interview.endedAt
    ? Date.parse(interview.endedAt)
    : report?.createdAt
      ? Date.parse(report.createdAt)
      : Number.NaN;
  // Only an earlier comparable is a "previous" score; a later one is just a comparable.
  const previous =
    [...(report?.comparable ?? [])]
      .sort((a, b) => Date.parse(b.endedAt) - Date.parse(a.endedAt))
      .find(
        (candidate) =>
          Number.isFinite(currentEndedAt) && Date.parse(candidate.endedAt) < currentEndedAt,
      ) ?? null;
  const hintedCount = report?.evaluations.filter((evaluation) => evaluation.isHinted).length ?? 0;
  const hintsByTurn = new Map(turns.map((turn) => [turn.id, turn.hints]));
  const targetScore = targetScoreForLevel(interview.targetLevel);
  const languageDimensions = (reportDocument?.dimensions ?? []).filter((dimension) =>
    ["grammar", "communication", "delivery", "confidence"].some(
      (key) => dimension.key.includes(key) || dimension.displayName.toLowerCase().includes(key),
    ),
  );
  const technicalDimensions = (reportDocument?.dimensions ?? []).filter(
    (dimension) => !languageDimensions.includes(dimension),
  );
  const ranked = technicalDimensions
    .filter((dimension) => dimension.assessed && dimension.score !== null)
    .sort((a, b) => (b.score ?? 0) - (a.score ?? 0));
  const evidenceTurn = (dimensionKey: string) =>
    report?.evaluations.find((evaluation) =>
      evaluation.dimensions.some((dimension) => dimension.key === dimensionKey),
    )?.turnId;

  // Rubric band guidance stays open only for the weakest assessed technical dimension that has
  // guidance (the first of a tie), as in the per-question view; the rest wait behind one control.
  const hasDimensionGuidance = (
    dimension: InterviewReportDocument["dimensions"][number],
  ): dimension is InterviewReportDocument["dimensions"][number] & { score: number } =>
    dimension.assessed &&
    dimension.score !== null &&
    hasRubricGuidance(rubric, dimension.key, dimension.score);
  const weakestGuidedDimension = technicalDimensions
    .filter(hasDimensionGuidance)
    .reduce<(InterviewReportDocument["dimensions"][number] & { score: number }) | null>(
      (weakest, dimension) =>
        weakest === null || dimension.score < weakest.score ? dimension : weakest,
      null,
    );
  const otherGuidedDimensionCount = [...technicalDimensions, ...languageDimensions].filter(
    (dimension) =>
      hasDimensionGuidance(dimension) && dimension.key !== weakestGuidedDimension?.key,
  ).length;
  const showDimensionGuidance = (dimension: InterviewReportDocument["dimensions"][number]) =>
    allDimensionGuidance || dimension.key === weakestGuidedDimension?.key;

  const competencyName = (key: string) =>
    behavioralName(key) ??
    interview.coverage.find((item) => item.competencyKey === key)?.displayName ??
    readableCompetencyKey(key);
  const studyHubKeys = studyHubCompetencyKeys ? new Set(studyHubCompetencyKeys) : null;
  const canStudyHub = (key: string) => !sample && (studyHubKeys?.has(key) ?? false);
  let weakestEvaluation: { turnId: string; mean: number; sequence: number; index: number } | null =
    null;
  const evaluations = report?.evaluations ?? [];
  for (let index = 0; index < evaluations.length; index += 1) {
    const evaluation = evaluations[index];
    // Small talk at the start and end is not an answer worth working on.
    if ([introductionKey, closingKey].includes(evaluation.competencyKey)) continue;
    const scores = evaluation.dimensions
      .filter((dimension) => dimension.assessed && dimension.score !== null)
      .map((dimension) => dimension.score as number);
    if (scores.length === 0) continue;
    const mean = scores.reduce((sum, score) => sum + score, 0) / scores.length;
    if (
      weakestEvaluation === null ||
      mean < weakestEvaluation.mean ||
      (mean === weakestEvaluation.mean &&
        (evaluation.sequence < weakestEvaluation.sequence ||
          (evaluation.sequence === weakestEvaluation.sequence &&
            index < weakestEvaluation.index)))
    ) {
      weakestEvaluation = {
        turnId: evaluation.turnId,
        mean,
        sequence: evaluation.sequence,
        index,
      };
    }
  }

  const initialOpenQuestionIndex = weakestEvaluation?.index ?? 0;

  const focusQuestion = (turnId: string) => {
    const target = revealSection(`review-${turnId}`);
    if (!target) return;
    target.scrollIntoView?.({ block: "start" });
    target.focus({ preventScroll: true });
  };

  const studyPrompt =
    report?.status === "completed" && reportDocument !== null
      ? buildStudyPrompt({
          interview,
          report: reportDocument,
          evaluations: report.evaluations,
          turns,
          profileName,
          competencyGuidance,
        })
      : null;

  const startPracticeDrill = async (turnId: string) => {
    setDrillError(null);
    setDrillBusyTurnId(turnId);
    try {
      const drill = await apiFetch<PracticeDrillView>(
        `/api/v1/interviews/${interview.id}/turns/${turnId}/practice-drills`,
        { method: "POST" },
      );
      router.push(`/practice/${drill.id}`);
    } catch (caught) {
      setDrillError(userMessage(caught, "Couldn't start a practice drill. Try again."));
    } finally {
      setDrillBusyTurnId(null);
    }
  };

  const copyStudyPrompt = async () => {
    if (!studyPrompt) return;
    try {
      if (!navigator.clipboard?.writeText) throw new Error("Clipboard unavailable.");
      await navigator.clipboard.writeText(studyPrompt);
      setCopyState("copied");
    } catch {
      setCopyState("failed");
      setStudyPromptOpen(true);
    }
  };

  const downloadStudyPrompt = () => {
    if (!studyPrompt) return;
    const url = URL.createObjectURL(
      new Blob([studyPrompt], { type: "text/markdown;charset=utf-8" }),
    );
    const link = document.createElement("a");
    link.href = url;
    link.download = "interview-study-prompt.md";
    document.body.appendChild(link);
    link.click();
    link.remove();
    URL.revokeObjectURL(url);
  };

  // Print with the light theme and every disclosure open so the sheet is the whole report.
  const printReport = () => {
    const root = document.documentElement;
    const previous = root.dataset.theme;
    const opened = [...document.querySelectorAll<HTMLDetailsElement>("details")].filter(
      (detail) => !detail.open,
    );
    for (const detail of opened) detail.open = true;

    const restore = () => {
      root.dataset.theme = previous;
      for (const detail of opened) detail.open = false;
      window.removeEventListener("afterprint", restore);
    };

    window.addEventListener("afterprint", restore);
    root.dataset.theme = "light";
    window.print();
  };

  return (
    <section aria-label="Interview report" className="flex flex-col gap-5">
      {report?.status === "completed" && <ReportNav sample={sample} />}
      {canRetry && aiBlocked && <AiUnavailableNotice feature="report" compact />}
      {!hasDocument && (
        <ReportStatus focusRef={focusRef}>
          {error !== null && (
            <p role="alert" className="rounded-field border border-danger/30 bg-danger/5 dark:border-danger/50 dark:bg-danger/10 px-3 py-2 text-sm text-danger">
              {error}
            </p>
          )}

          {report?.status === "failed" && (
            <div className="flex flex-col gap-3 rounded-panel border border-danger/30 bg-danger/5 dark:border-danger/50 dark:bg-danger/10 p-4">
              <div className="flex flex-wrap items-center gap-3">
                <AlertTriangle aria-hidden className="size-5 text-danger" />
                <p className="text-text-secondary">The report couldn&apos;t be generated.</p>
                <div className="ml-auto flex items-center gap-3">
                  <Link
                    href="#report-transcript"
                    className="tap-link text-sm font-medium text-primary hover:underline"
                  >
                    View transcript
                  </Link>
                  {canRetry && <Button disabled={aiBlocked} onClick={onRetry}>Retry</Button>}
                </div>
              </div>
              <p className="text-sm text-text-secondary">
                {hasAnsweredTurn
                  ? "Your answers and transcript are saved. Retrying only rebuilds the report."
                  : "This session ended before any answers were saved, so there is no report to rebuild."}
              </p>
            </div>
          )}
          {pending && (
            <div
              role="status"
              aria-live="polite"
              className="flex flex-col gap-3 rounded-panel border border-info/30 bg-info/5 p-4"
            >
              <div className="flex flex-wrap items-center gap-3">
                <RefreshCw aria-hidden className="size-4 animate-spin text-info" />
                <div className="flex flex-col">
                  <p className="text-text-primary">Generating the report.</p>
                  <p className="text-sm text-text-secondary">
                    Your answers and transcript are saved. This usually takes under two minutes.
                  </p>
                </div>
                <div className="ml-auto flex gap-2">
                  <Button variant="outline" onClick={onReload}>
                    Refresh now
                  </Button>
                  {canRetry && <Button disabled={aiBlocked} onClick={onRetry}>Retry</Button>}
                </div>
              </div>
              <div aria-hidden className="flex flex-col gap-3">
                <div className="grid gap-3 sm:grid-cols-2">
                  <div className="h-24 animate-pulse rounded-panel bg-border dark:bg-[var(--color-border-strong)]" />
                  <div className="h-24 animate-pulse rounded-panel bg-border dark:bg-[var(--color-border-strong)]" />
                </div>
                {[0, 1, 2, 3, 4].map((index) => (
                  <div key={index} className="flex flex-col gap-1.5">
                    <div className="h-3 w-1/3 animate-pulse rounded-full bg-border dark:bg-[var(--color-border-strong)]" />
                    <div className="h-1.5 w-full animate-pulse rounded-full bg-border dark:bg-[var(--color-border-strong)]" />
                  </div>
                ))}
              </div>
            </div>
          )}
          {loadFailed && report === undefined && (
            <div>
              <Button variant="outline" onClick={onReload}>
                <RefreshCw aria-hidden />
                Try again
              </Button>
            </div>
          )}
          {report === null && <p className="text-text-secondary">No report is available.</p>}
        </ReportStatus>
      )}

      {reportDocument !== null && (
        <>
          <div
            id="report-score"
            tabIndex={-1}
            className="grid scroll-mt-12 gap-4 lg:grid-cols-[1.15fr_1fr] xl:scroll-mt-4 outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
          >
            <Card className="studio-panel border-signal/25">
              <CardContent className="flex flex-col gap-4 pt-5">
                <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:gap-5">
                  <ScoreRing
                    value={reportDocument.overall}
                    label="Overall score"
                    caption="out of 10"
                    size={120}
                  />
                  <div className="flex min-w-0 flex-col gap-2">
                    {interview.format === "design_round" && (
                      <p className="text-sm font-medium text-text-primary">
                        {`${profileName ?? interview.careerProfileKey} · Design round`}
                      </p>
                    )}
                    <h2
                      ref={headingRef}
                      tabIndex={-1}
                      className="scroll-mt-20 self-start rounded-sm text-xs font-semibold tracking-[0.12em] text-text-muted uppercase outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]"
                    >
                      Overall score
                    </h2>
                    <p className="sr-only">{`Overall score: ${reportDocument.overall.toFixed(1)}`}</p>
                    <StatusPill
                      tone={scoreBand(reportDocument.overall).tone}
                      className="max-w-full self-start whitespace-normal"
                    >
                      {scoreBand(reportDocument.overall).label}
                    </StatusPill>
                    <p className="max-w-prose text-sm text-text-muted">
                      Scores are practice evidence, not a hiring prediction. Small comparable
                      samples are directional only.
                    </p>
                    {report?.signalPoints && (
                      <p className="text-sm text-text-secondary">
                        {report.signalPoints.counted
                          ? `This Interview counts for ${report.signalPoints.earned} Signal Points.`
                          : "This Interview did not add to your weekly points because three higher Interviews already count this week."}
                      </p>
                    )}
                    {report?.signalPoints?.newTier && (
                      <p className="text-sm text-text-primary">
                        {`You reached ${report.signalPoints.newTier} on ${profileName ?? interview.careerProfileKey}.`}
                      </p>
                    )}
                    {previous && (
                      <p className="text-sm text-text-secondary">
                        {(() => {
                          // Read the change off the scores the ring prints, not the raw ones.
                          const shown = Number(reportDocument.overall.toFixed(1));
                          const before = Number(previous.overall.toFixed(1));
                          const change = shown - before;
                          return `${change >= 0 ? "+" : ""}${change.toFixed(1)} vs previous ${previous.overall.toFixed(1)}`;
                        })()}
                      </p>
                    )}
                  </div>
                </div>
                <div className="flex flex-wrap items-center gap-2 print:hidden">
                  {weakestEvaluation && (
                    <Button
                      type="button"
                      onClick={() => focusQuestion(weakestEvaluation.turnId)}
                    >
                      Work on your weakest answer
                    </Button>
                  )}
                  {!sample && (
                    <LinkButton
                      href="/interviews/new"
                      variant={weakestEvaluation ? "outline" : "default"}
                    >
                      Start another interview
                    </LinkButton>
                  )}
                  {!weakestEvaluation &&
                    report?.evaluations.length !== undefined &&
                    report.evaluations.length > 0 && (
                      <LinkButton href="#report-questions" variant="outline">
                        See evidence
                      </LinkButton>
                    )}
                  <Button variant="outline" className="w-fit" onClick={printReport}>
                    <Printer aria-hidden />
                    Print report
                  </Button>
                </div>
              </CardContent>
            </Card>

            <Card>
              <CardContent className="flex flex-col justify-center gap-2 pt-5 text-sm">
                {interview.targetLevel === "ai_assessed" && (
                  <p className="text-text-secondary">
                    {`Assessed level: ${levelLabel(reportDocument.assessedLevel)}`}
                  </p>
                )}
                <p className="text-xs font-medium tracking-[0.12em] text-text-muted uppercase">
                  Rubric dimensions
                </p>
                <p className="text-text-secondary">
                  {`${
                    reportDocument.dimensions.filter((dimension) => dimension.assessed).length
                  } of ${reportDocument.dimensions.length} assessed`}
                </p>
                <p className="mt-1 text-xs font-medium tracking-[0.12em] text-text-muted uppercase">
                  Skills exercised
                </p>
                {reportDocument.coverage.coveredCompetencies.length > 0 && (
                  <div className="flex flex-wrap items-center gap-1.5">
                    <span className="text-xs text-text-muted">Covered</span>
                    {reportDocument.coverage.coveredCompetencies.map((competency) => (
                      <span
                        key={competency}
                        className="rounded-full bg-success/10 px-2 py-0.5 text-xs text-success"
                      >
                        {competencyName(competency)}
                      </span>
                    ))}
                  </div>
                )}
                {reportDocument.coverage.missedCompetencies.length > 0 && (
                  <div className="flex flex-wrap items-center gap-1.5">
                    <span className="text-xs text-text-muted">Not covered</span>
                    {reportDocument.coverage.missedCompetencies.map((competency) =>
                      canStudyHub(competency) ? (
                        <Link
                          key={competency}
                          href={competencyHubHref(interview.careerProfileKey, competency)}
                          aria-label={`Study this gap: ${competencyName(competency)}`}
                          className="rounded-full bg-warning/10 px-2 py-0.5 text-xs text-warning hover:underline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary"
                        >
                          {competencyName(competency)}
                        </Link>
                      ) : (
                        <span
                          key={competency}
                          className="rounded-full bg-warning/10 px-2 py-0.5 text-xs text-warning"
                        >
                          {competencyName(competency)}
                        </span>
                      ),
                    )}
                  </div>
                )}
                {ranked.length > 0 && reportDocument !== null && (
                  <div className="mt-2 flex flex-col gap-1 border-t border-border pt-2 text-sm">
                    <p className="text-text-secondary">
                      Strongest:{" "}
                      <span className="font-medium text-text-primary">
                        {ranked[0].displayName} {ranked[0].score?.toFixed(1)}
                      </span>
                    </p>
                    {ranked.length > 1 && (
                      <p className="text-text-secondary">
                        {ranked.at(-1)!.score! >= 7.5 ? "Lowest:" : "Needs work:"}{" "}
                        <span className="font-medium text-text-primary">
                          {ranked.at(-1)!.displayName} {ranked.at(-1)!.score?.toFixed(1)}
                        </span>
                      </p>
                    )}
                  </div>
                )}
                {report?.coveragePartial && (
                  <p className="text-warning">
                    Coverage was partial: some competencies weren&apos;t covered or some dimensions
                    weren&apos;t assessed.
                  </p>
                )}
                {hintedCount > 0 && (
                  <p className="text-text-secondary">{`Hinted answers: ${hintedCount}`}</p>
                )}
              </CardContent>
            </Card>
          </div>

          <div id="report-plan" className="grid scroll-mt-12 gap-4 md:grid-cols-2 xl:scroll-mt-4">
            <Card>
              <CardHeader>
                <CardTitle className="flex items-center gap-2">
                  <CheckCircle2 aria-hidden className="size-4 text-success" />
                  Strengths
                </CardTitle>
              </CardHeader>
              <CardContent>
                <ul className="flex flex-col gap-2 text-sm text-text-secondary">
                  {reportDocument.strengths.map((strength) => (
                    <li key={strength} className="flex gap-2">
                      <span aria-hidden className="mt-1.5 size-1.5 shrink-0 rounded-full bg-success" />
                      {strength}
                    </li>
                  ))}
                </ul>
              </CardContent>
            </Card>

            <Card>
              <CardHeader>
                <CardTitle className="flex items-center gap-2">
                  <AlertTriangle aria-hidden className="size-4 text-warning" />
                  Priority improvements
                </CardTitle>
              </CardHeader>
              <CardContent>
                <ul className="flex flex-col gap-2 text-sm text-text-secondary">
                  {reportDocument.weaknesses.map((weakness, index) => (
                    <li key={`${index}-${weakness}`} className="flex gap-2">
                      <span aria-hidden className="mt-1.5 size-1.5 shrink-0 rounded-full bg-warning" />
                      {hasSubstance(weakness) ? (
                        <span className="text-pretty">{weakness}</span>
                      ) : (
                        weakness
                      )}
                    </li>
                  ))}
                </ul>
                {!sample && report?.status === "completed" && (
                  <div className="pt-2">
                    <ReportSectionExplainer
                      key={`${report.id}-priority`}
                      interviewId={interview.id}
                      sectionLabel="priority improvements"
                      choices={reportDocument.weaknesses.flatMap((weakness, index) =>
                        hasSubstance(weakness)
                          ? [
                              {
                                key: `priority-${index}`,
                                label: explainerItemLabel(weakness),
                                item: { itemKind: "priority_improvement" as const, itemIndex: index },
                                sourceLabel: `priority improvement ${index + 1}`,
                              },
                            ]
                          : [],
                      )}
                    />
                  </div>
                )}
              </CardContent>
            </Card>
          </div>

          {report != null && report.evaluations.length > 0 && (
            <Card id="report-questions" className="scroll-mt-12 xl:scroll-mt-4">
              <CardHeader>
                <CardTitle>Per-question review</CardTitle>
                {report.evaluations.some((evaluation) => evaluation.dimensions.length > 0) && (
                  <p className="text-sm text-text-muted">An AI gives these scores. It can be wrong.</p>
                )}
                <div className="flex flex-wrap items-center gap-1.5 pt-1 print:hidden">
                  <span className="text-xs text-text-muted">Jump to</span>
                  {report.evaluations.map((evaluation) => (
                    <a
                      key={evaluation.turnId}
                      href={`#review-${evaluation.turnId}`}
                      onClick={() => revealSection(`review-${evaluation.turnId}`)}
                      className="inline-flex min-h-11 min-w-11 items-center justify-center rounded-full border border-border px-2.5 text-xs text-text-secondary transition-colors hover:border-border-strong hover:text-text-primary"
                    >
                      Question {evaluation.sequence}
                    </a>
                  ))}
                </div>
              </CardHeader>
              <CardContent>
                {drillError && (
                  <p
                    role="alert"
                    className="mb-3 rounded-field border border-danger/30 bg-danger/5 px-3 py-2 text-sm text-danger dark:border-danger/50 dark:bg-danger/10"
                  >
                    {drillError}
                  </p>
                )}
                <ul className="flex flex-col">
                  {report.evaluations.map((evaluation, index) => {
                    const answer = turns.find((turn) => turn.id === evaluation.turnId)?.answer;
                    const hints = hintsByTurn.get(evaluation.turnId);
                    const hasScores = evaluation.dimensions.length > 0;
                    // Rubric guidance shows for this answer's weakest dimension; the rest wait
                    // behind one control, so the one fix is not lost among five disclosures.
                    const guidedDimensions = evaluation.dimensions.filter(
                      (dimension) =>
                        dimension.assessed &&
                        dimension.score !== null &&
                        hasRubricGuidance(rubric, dimension.key, dimension.score),
                    );
                    const weakestGuidedKey = guidedDimensions.reduce<
                      (typeof guidedDimensions)[number] | null
                    >(
                      (weakest, dimension) =>
                        weakest === null || (dimension.score ?? 0) < (weakest.score ?? 0)
                          ? dimension
                          : weakest,
                      null,
                    )?.key;
                    const showAllGuidance = allGuidanceTurnIds.has(evaluation.turnId);
                    const dimensionListId = `dimension-scores-${evaluation.turnId}`;
                    return (
                      <li
                        key={evaluation.turnId}
                        id={`review-${evaluation.turnId}`}
                        tabIndex={-1}
                        className="scroll-mt-12 border-t border-border py-4 outline-none first:border-t-0 first:pt-0 last:pb-0 focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background xl:scroll-mt-4"
                      >
                        {evaluation.stage &&
                          evaluation.stage !== report.evaluations[index - 1]?.stage && (
                            <h3 className="mb-2 font-heading text-sm font-semibold text-text-primary">
                              {designStageName(evaluation.stage)}
                            </h3>
                          )}
                        <details open={index === initialOpenQuestionIndex} className="group">
                          <summary className="flex min-h-11 cursor-pointer list-none items-start justify-between gap-3 rounded-field outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]">
                            <span className="flex min-w-0 flex-col gap-1">
                              <span className="flex flex-wrap items-center gap-x-2 gap-y-0.5 text-xs text-text-muted">
                                <span>Question {evaluation.sequence}</span>
                                <span aria-hidden>·</span>
                                <span>Judged at {levelLabel(evaluation.judgedLevel)}</span>
                                {evaluation.isHinted && (
                                  <>
                                    <span aria-hidden>·</span>
                                    <span className="rounded-full bg-surface px-2 py-0.5 font-medium text-text-secondary ring-1 ring-border">
                                      Hinted
                                    </span>
                                  </>
                                )}
                              </span>
                              <span className="font-medium text-pretty whitespace-pre-line text-text-primary">
                                {renderInlineCode(evaluation.question)}
                              </span>
                              {hasScores && (
                                <span className="flex flex-wrap items-center gap-x-1.5 gap-y-0.5 text-xs text-text-secondary">
                                  {evaluation.dimensions.map((dimension, dimensionIndex) => (
                                    <Fragment key={dimension.key}>
                                      {dimensionIndex > 0 && <span aria-hidden>·</span>}
                                      <span>
                                        {`${dimension.displayName} ${scoreLabel(dimension.score, dimension.assessed)}`}
                                      </span>
                                    </Fragment>
                                  ))}
                                </span>
                              )}
                            </span>
                            <ChevronDown
                              aria-hidden
                              className="mt-1 size-4 shrink-0 text-text-muted transition-transform group-open:rotate-180"
                            />
                          </summary>
                          <div className="mt-4 grid gap-4 lg:grid-cols-[minmax(0,1.1fr)_minmax(0,1fr)]">
                            <div className="flex flex-col gap-4">
                              {evaluation.isHinted && hints && hints.length > 0 && (
                                <section className="flex flex-col gap-2 rounded-tile border border-border bg-background/60 px-3 py-2.5">
                                  <h3 className="font-heading text-sm font-semibold text-text-primary">
                                    Hints used
                                  </h3>
                                  <HintExchange hints={hints} />
                                </section>
                              )}
                              {answer && (
                                <blockquote className="flex flex-col gap-1 rounded-tile border border-border bg-background/60 px-3 py-2.5">
                                  <span className="text-xs font-medium tracking-[0.12em] text-text-muted uppercase">
                                    Your answer
                                  </span>
                                  <p className="text-sm leading-relaxed text-pretty text-text-primary">
                                    {answer}
                                  </p>
                                </blockquote>
                              )}
                              {evaluation.board && <DesignBoardView board={evaluation.board} />}
                              {evaluation.star && <StarRow star={evaluation.star} />}
                            </div>
                            <div className="flex flex-col gap-4">
                              {evaluation.strengths.length > 0 && (
                                <section className="flex flex-col gap-1.5">
                                  <h3 className="font-heading text-sm font-semibold text-success">
                                    What worked
                                  </h3>
                                  <ul className="flex flex-col gap-1 text-sm text-text-secondary">
                                    {evaluation.strengths.map((strength) => (
                                      <li key={strength} className="flex gap-2">
                                        <span
                                          aria-hidden
                                          className="mt-1.5 size-1.5 shrink-0 rounded-full bg-success"
                                        />
                                        <span className="text-pretty">{strength}</span>
                                      </li>
                                    ))}
                                  </ul>
                                </section>
                              )}
                              {evaluation.weaknesses.length > 0 && (
                                <section className="flex flex-col gap-1.5">
                                  <h3 className="font-heading text-sm font-semibold text-warning">
                                    What to improve
                                  </h3>
                                  <ul className="flex flex-col gap-1 text-sm text-text-secondary">
                                    {evaluation.weaknesses.map((weakness, index) => (
                                      <li key={`${index}-${weakness}`} className="flex gap-2">
                                        <span
                                          aria-hidden
                                          className="mt-1.5 size-1.5 shrink-0 rounded-full bg-warning"
                                        />
                                        <span className="text-pretty">{weakness}</span>
                                      </li>
                                    ))}
                                  </ul>
                                </section>
                              )}
                              {hasSubstance(evaluation.improvedAnswer) && (
                                <>
                                  <section className="flex flex-col gap-1.5 rounded-tile border border-primary/25 bg-primary-subtle px-3 py-2.5">
                                    <h3 className="font-heading text-sm font-semibold text-primary">
                                      Stronger answer
                                    </h3>
                                    <p className="text-sm leading-relaxed text-pretty text-text-primary">
                                      {evaluation.improvedAnswer}
                                    </p>
                                  </section>
                                  {hasSubstance(answer) && (
                                    <AnswerDiffView
                                      original={answer}
                                      stronger={evaluation.improvedAnswer}
                                    />
                                  )}
                                </>
                              )}
                              {!sample && report?.status === "completed" && (
                                <ReportSectionExplainer
                                  key={`${report.id}-turn-${evaluation.turnId}`}
                                  interviewId={interview.id}
                                  sectionLabel={`question ${evaluation.sequence}`}
                                  choices={questionExplainerChoices(evaluation)}
                                />
                              )}
                            </div>
                          </div>
                          {hasScores && (
                            <ul
                              id={dimensionListId}
                              aria-label="Dimension scores"
                              className="mt-4 grid gap-2 lg:grid-cols-2 lg:gap-3"
                            >
                              {evaluation.dimensions.map((dimension) => (
                                <li
                                  key={dimension.key}
                                  className="flex flex-col gap-1.5 rounded-tile border border-border px-3 py-2.5"
                                >
                                  <div className="flex flex-wrap items-baseline justify-between gap-x-3 gap-y-0.5">
                                    <span className="text-sm font-medium text-text-primary">
                                      {dimension.displayName}
                                    </span>
                                    <span className="text-sm font-semibold text-text-primary tabular-nums">
                                      {scoreLabel(dimension.score, dimension.assessed)}
                                    </span>
                                  </div>
                                  {dimension.assessed && dimension.score !== null && (
                                    <ScoreBar value={dimension.score} />
                                  )}
                                  {dimension.evidence !== "" && (
                                    <p className="text-sm text-pretty text-text-secondary">
                                      {dimension.evidence}
                                    </p>
                                  )}
                                  {dimension.assessed &&
                                    dimension.score !== null &&
                                    (showAllGuidance || dimension.key === weakestGuidedKey) && (
                                      <RubricBandExplainer
                                        rubric={rubric}
                                        dimensionKey={dimension.key}
                                        displayName={dimension.displayName}
                                        score={dimension.score}
                                      />
                                    )}
                                </li>
                              ))}
                            </ul>
                          )}
                          {guidedDimensions.length > 1 && (
                            <button
                              type="button"
                              aria-expanded={showAllGuidance}
                              aria-controls={dimensionListId}
                              onClick={() =>
                                setAllGuidanceTurnIds((current) => {
                                  const next = new Set(current);
                                  if (next.has(evaluation.turnId)) next.delete(evaluation.turnId);
                                  else next.add(evaluation.turnId);
                                  return next;
                                })
                              }
                              className="mt-2 inline-flex min-h-11 w-fit cursor-pointer items-center gap-1.5 text-sm font-medium text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background print:hidden"
                            >
                              <ChevronRight
                                aria-hidden
                                className={`size-4 shrink-0 transition-transform ${showAllGuidance ? "rotate-90" : ""}`}
                              />
                              {showAllGuidance
                                ? "Hide guidance for other dimensions"
                                : "Show guidance for all dimensions"}
                            </button>
                          )}
                          {!sample && report?.status === "completed" && hasScores && (
                            <ScoreCheckSection
                              interviewId={interview.id}
                              turnId={evaluation.turnId}
                              answer={answer ?? null}
                              scoreCheck={evaluation.scoreCheck ?? null}
                              firstCheckOutdated={evaluation.firstCheckOutdated ?? false}
                              aiBlocked={aiBlocked}
                            />
                          )}
                          {!sample && report?.status === "completed" && (
                            <div className="mt-4 flex flex-wrap items-center justify-end gap-2">
                              {canStudyHub(evaluation.competencyKey) && (
                                <Link
                                  href={competencyHubHref(
                                    interview.careerProfileKey,
                                    evaluation.competencyKey,
                                  )}
                                  aria-label={`Study this gap: ${competencyName(evaluation.competencyKey)}`}
                                  className="tap-link inline-flex min-h-11 w-fit items-center text-sm font-medium text-primary hover:underline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary print:hidden"
                                >
                                  Study this gap
                                </Link>
                              )}
                              <Button
                                type="button"
                                variant="outline"
                                className="w-fit print:hidden"
                                disabled={drillBusyTurnId !== null}
                                aria-busy={drillBusyTurnId === evaluation.turnId}
                                onClick={() => void startPracticeDrill(evaluation.turnId)}
                              >
                                {drillBusyTurnId === evaluation.turnId ? (
                                  <>
                                    <Loader2 aria-hidden className="animate-spin" />
                                    Starting…
                                  </>
                                ) : (
                                  "Re-answer this question"
                                )}
                              </Button>
                            </div>
                          )}
                        </details>
                      </li>
                    );
                  })}
                </ul>
              </CardContent>
            </Card>
          )}

          {reportDocument.designCheck && (
            <Card id="report-design-checklist" className="scroll-mt-12 xl:scroll-mt-4">
              <CardHeader>
                <CardTitle>Design checklist</CardTitle>
                {reportDocument.designCheck.ran && (
                  <p className="text-sm text-text-muted">
                    An AI marks these items. It can be wrong. They do not change your scores.
                  </p>
                )}
              </CardHeader>
              <CardContent>
                {reportDocument.designCheck.ran ? (
                  <ul className="flex flex-col divide-y divide-border">
                    {reportDocument.designCheck.items.map((item) => (
                      <li key={item.id} className="flex flex-col gap-1 py-3 break-words first:pt-0 last:pb-0">
                        <span className="flex flex-wrap items-center gap-2">
                          <span
                            className={`rounded-full border px-2 py-0.5 text-xs font-medium ${designStatuses[item.status].tone}`}
                          >
                            {designStatuses[item.status].label}
                          </span>
                          <span className="text-sm font-medium text-text-primary">{item.text}</span>
                        </span>
                        <span className="text-sm text-text-secondary">{item.evidence}</span>
                        {item.status === "missing" && canStudyHub(item.competencyKey) && (
                          <Link
                            href={competencyHubHref(interview.careerProfileKey, item.competencyKey)}
                            aria-label={`Study this gap: ${competencyName(item.competencyKey)}`}
                            className="tap-link inline-flex min-h-11 w-fit items-center text-sm font-medium text-primary hover:underline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary print:hidden"
                          >
                            Study this gap
                          </Link>
                        )}
                      </li>
                    ))}
                  </ul>
                ) : (
                  <p className="text-sm text-text-secondary">The design check did not run.</p>
                )}
              </CardContent>
            </Card>
          )}

          <Card id="report-dimensions" className="scroll-mt-12 xl:scroll-mt-4">
            <CardHeader>
              <CardTitle>Dimensions</CardTitle>
              <p className="max-w-prose text-sm text-text-muted">
                Bars run 0–10. The dark tick marks the {targetScore.toFixed(1)} target for this level.
              </p>
            </CardHeader>
            <CardContent className="flex flex-col gap-1">
              <div id="report-technical-dimensions" className="flex flex-col divide-y divide-border">
                {technicalDimensions.map((dimension) => (
                  <div key={dimension.key} className="flex flex-col gap-1.5 py-3 first:pt-0 last:pb-0">
                    <div className="flex flex-wrap items-baseline justify-between gap-2">
                      <span className="font-medium text-text-primary">{dimension.displayName}</span>
                      <span className="flex items-baseline gap-3 text-sm">
                        <span className="font-semibold text-text-primary">
                          {scoreLabel(dimension.score, dimension.assessed)}
                        </span>
                        {dimension.assessed && dimension.score !== null && (
                          <span className="text-xs text-text-muted">
                            {dimension.score === targetScore
                              ? "on target"
                              : `${Math.abs(dimension.score - targetScore).toFixed(1)} ${
                                  dimension.score > targetScore ? "above" : "below"
                                } target`}
                          </span>
                        )}
                        <span className="text-text-muted">
                          Weight {Math.round(dimension.weight * 100)}%
                        </span>
                      </span>
                    </div>
                    <ScoreBar
                      value={dimension.assessed && dimension.score !== null ? dimension.score : 0}
                      target={targetScore}
                    />
                    <p className="text-sm text-text-secondary">
                      {dimension.evidence}{" "}
                      {evidenceTurn(dimension.key) ? (
                        <a
                          href={`#review-${evidenceTurn(dimension.key)}`}
                          className="tap-link whitespace-nowrap font-medium text-primary hover:underline"
                        >
                          View evidence
                        </a>
                      ) : (
                        <a
                          href="#report-questions"
                          className="tap-link whitespace-nowrap font-medium text-primary hover:underline"
                        >
                          View questions
                        </a>
                      )}
                    </p>
                    {dimension.assessed &&
                      dimension.score !== null &&
                      showDimensionGuidance(dimension) && (
                        <div className="empty:hidden flex flex-col gap-1.5 pt-2.5">
                          <RubricBandGuidance
                            rubric={rubric}
                            dimensionKey={dimension.key}
                            displayName={dimension.displayName}
                            score={dimension.score}
                          />
                        </div>
                      )}
                  </div>
                ))}
              </div>
              <p className="pt-2 text-xs text-text-muted">
                Technical dimensions:{" "}
                {Math.round(
                  technicalDimensions.reduce((sum, dimension) => sum + dimension.weight, 0) * 100,
                )}
                % of the overall weight
              </p>
              {languageDimensions.length > 0 && (
                <section
                  id="report-language"
                  aria-labelledby="report-language-title"
                  className="mt-4 flex scroll-mt-12 flex-col gap-1 border-t border-border pt-4 xl:scroll-mt-4"
                >
                  <h3
                    id="report-language-title"
                    className="font-heading text-base font-semibold text-text-primary"
                  >
                    Language &amp; delivery
                  </h3>
                  <p className="max-w-prose text-sm text-text-muted">
                    Scored separately from technical depth, so language never reads as an
                    engineering verdict.
                  </p>
                  <div
                    id="report-language-dimensions"
                    className="flex flex-col divide-y divide-border pt-2"
                  >
                    {languageDimensions.map((dimension) => (
                      <div
                        key={dimension.key}
                        className="flex flex-col gap-1.5 py-3 first:pt-0 last:pb-0"
                      >
                        <div className="flex flex-wrap items-baseline justify-between gap-2">
                          <span className="font-medium text-text-primary">
                            {dimension.displayName}
                          </span>
                          <span className="flex items-baseline gap-3 text-sm">
                            <span className="font-semibold text-text-primary">
                              {scoreLabel(dimension.score, dimension.assessed)}
                            </span>
                            <span className="text-text-muted">
                              Weight {Math.round(dimension.weight * 100)}%
                            </span>
                          </span>
                        </div>
                        {dimension.assessed && dimension.score !== null && (
                          <ScoreBar value={dimension.score} />
                        )}
                        <p className="text-sm text-text-secondary">
                          {dimension.evidence}{" "}
                          <a
                            href="#report-questions"
                            className="tap-link whitespace-nowrap font-medium text-primary hover:underline"
                          >
                            View questions
                          </a>
                        </p>
                        {dimension.assessed &&
                          dimension.score !== null &&
                          showDimensionGuidance(dimension) && (
                            <div className="empty:hidden flex flex-col gap-1.5 pt-2.5">
                              <RubricBandGuidance
                                rubric={rubric}
                                dimensionKey={dimension.key}
                                displayName={dimension.displayName}
                                score={dimension.score}
                              />
                            </div>
                          )}
                      </div>
                    ))}
                  </div>
                  <p className="pt-2 text-xs text-text-muted">
                    Language dimensions:{" "}
                    {Math.round(
                      languageDimensions.reduce((sum, dimension) => sum + dimension.weight, 0) *
                        100,
                    )}
                    % of the overall weight
                  </p>
                </section>
              )}
              {otherGuidedDimensionCount > 0 && (
                <button
                  type="button"
                  aria-expanded={allDimensionGuidance}
                  aria-controls={
                    languageDimensions.length > 0
                      ? "report-technical-dimensions report-language-dimensions"
                      : "report-technical-dimensions"
                  }
                  onClick={() => setAllDimensionGuidance((current) => !current)}
                  className="mt-2 inline-flex min-h-11 w-fit cursor-pointer items-center gap-1.5 text-sm font-medium text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background print:hidden"
                >
                  <ChevronRight
                    aria-hidden
                    className={`size-4 shrink-0 transition-transform ${allDimensionGuidance ? "rotate-90" : ""}`}
                  />
                  {allDimensionGuidance
                    ? weakestGuidedDimension
                      ? "Hide guidance for other dimensions"
                      : "Hide rubric guidance"
                    : weakestGuidedDimension
                      ? "Show guidance for all dimensions"
                      : "Show rubric guidance"}
                </button>
              )}
              {!sample && report?.status === "completed" && (
                <div className="pt-2">
                  <ReportSectionExplainer
                    key={`${report.id}-dimensions`}
                    interviewId={interview.id}
                    sectionLabel="dimensions"
                    choices={dimensionExplainerChoices([
                      ...technicalDimensions,
                      ...languageDimensions,
                    ])}
                  />
                </div>
              )}
            </CardContent>
          </Card>

          <div
            className={
              studyPrompt ? "grid items-start gap-4 xl:grid-cols-2 print:block" : undefined
            }
          >
            <Card>
              <CardHeader>
                <CardTitle>Recommended practice</CardTitle>
              </CardHeader>
              <CardContent>
                <p className="max-w-prose text-base leading-relaxed text-pretty text-text-secondary">
                  {reportDocument.recommendedPractice}
                </p>
              </CardContent>
            </Card>

            {studyPrompt && (
              <Card id="report-study" className="scroll-mt-12 xl:scroll-mt-4 print:hidden">
                <CardHeader>
                  <CardTitle>Study prompt</CardTitle>
                  <p className="max-w-prose text-sm text-text-muted">
                    Paste this prompt into another AI to study the weak topics in this report.
                  </p>
                </CardHeader>
                <CardContent className="flex flex-col gap-3">
                  <div className="flex flex-wrap items-center gap-2">
                    <Button variant="outline" onClick={() => void copyStudyPrompt()}>
                      {copyState === "copied" ? <Check aria-hidden /> : <Copy aria-hidden />}
                      {copyState === "copied" ? "Copied" : "Copy prompt"}
                    </Button>
                    <Button variant="outline" onClick={downloadStudyPrompt}>
                      <Download aria-hidden />
                      Download .md
                    </Button>
                    {copyState === "copied" && (
                      <span role="status" className="text-sm text-success">
                        Copied to clipboard.
                      </span>
                    )}
                    {copyState === "failed" && (
                      <span role="alert" className="text-sm text-danger">
                        Could not copy. Select the prompt below and copy it manually.
                      </span>
                    )}
                  </div>
                  <p className="max-w-prose text-sm text-text-muted">
                    Copying this prompt shares the included interview topics and report evidence
                    with another AI.
                  </p>
                  <details
                    open={studyPromptOpen}
                    onToggle={(event) => setStudyPromptOpen(event.currentTarget.open)}
                    className="group/study-prompt text-sm"
                  >
                    <summary className="inline-flex min-h-11 cursor-pointer list-none items-center gap-1.5 text-sm font-medium text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background">
                      <ChevronRight
                        aria-hidden
                        className="size-4 shrink-0 transition-transform group-open/study-prompt:rotate-90"
                      />
                      Show study prompt
                    </summary>
                    <pre
                      aria-label="Study prompt preview"
                      tabIndex={0}
                      className="mt-2 max-h-96 overflow-auto rounded-field border border-border bg-background/60 p-3 text-xs whitespace-pre-wrap text-text-secondary"
                    >
                      {studyPrompt}
                    </pre>
                  </details>
                </CardContent>
              </Card>
            )}
          </div>

        </>
      )}

      {comparables.length > 0 && (
        <Card>
          <CardHeader>
            <h2 className="font-heading text-base leading-snug font-semibold">Comparable interviews</h2>
          </CardHeader>
          <CardContent>
            <p className="text-sm text-text-secondary">
              Compared with {comparables.length}{" "}
              {comparables.length === 1 ? "interview" : "interviews"} using the same Career Profile,
              Target Level and rubric version.
            </p>
            <p className="mt-2 max-w-prose text-sm text-text-muted">
              Small comparable samples are directional only.
            </p>
            <ul className="mt-3 flex flex-col gap-2 text-sm text-text-secondary">
              {comparables.map((comparable) => (
                <li
                  key={comparable.interviewId}
                  className="flex items-center justify-between border-t border-border pt-2 first:border-t-0 first:pt-0"
                >
                  <time dateTime={comparable.endedAt}>{formatManilaDate(comparable.endedAt)}</time>
                  <span className="font-medium text-text-primary">
                    {comparable.overall.toFixed(1)}
                  </span>
                </li>
              ))}
            </ul>
          </CardContent>
        </Card>
      )}

      {report?.status === "completed" && (
        <div className="flex flex-wrap items-center justify-between gap-2 border-t border-border pt-3 text-sm print:hidden">
          <a
            href="#report-score"
            className="tap-link inline-flex min-h-11 items-center text-text-secondary hover:text-primary"
          >
            Back to the top of the report
          </a>
          {!sample && (
            <Link
              href="/interviews"
              className="tap-link inline-flex min-h-11 items-center font-medium text-primary hover:underline"
            >
              All interviews
            </Link>
          )}
        </div>
      )}
    </section>
  );
}

