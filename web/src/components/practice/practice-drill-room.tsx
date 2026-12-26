"use client";

import { ArrowLeft, ChevronRight, Loader2 } from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";

import { useAiAccess } from "@/components/ai/ai-access-provider";
import { AiTierNotice, AiUnavailableNotice } from "@/components/ai/ai-unavailable-notice";
import { AnswerDiffView } from "@/components/interviews/answer-diff";
import { AnswerForm } from "@/components/interviews/answer-form";
import { DesignBoardView } from "@/components/interviews/design-board-view";
import { StarRow } from "@/components/interviews/star-row";
import { RubricBandExplainer } from "@/components/rubric/rubric-band-explainer";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { aiErrorMessage, isKeyStateError } from "@/lib/api/ai-errors";
import { apiFetch } from "@/lib/api/client";
import { ApiError, userMessage } from "@/lib/api/errors";
import type { CareerProfileRubricStudy } from "@/lib/career-profiles/types";
import { renderInlineCode } from "@/lib/glossary/inline-code";
import { explainRubricBand } from "@/lib/interviews/rubric-band";
import { recordHref } from "@/lib/job-interviews/links";
import type {
  PracticeDrillDimension,
  PracticeDrillEvaluation,
  PracticeDrillView,
} from "@/lib/practice/types";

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

function formatScore(dimension: PracticeDrillDimension | undefined): string {
  return dimension && dimension.assessed && dimension.score !== null
    ? dimension.score.toFixed(1)
    : "Not assessed";
}

function deltaLabel(
  original: PracticeDrillDimension | undefined,
  next: PracticeDrillDimension | undefined,
): string {
  if (
    !original ||
    !next ||
    !original.assessed ||
    !next.assessed ||
    original.score === null ||
    next.score === null
  ) {
    return "Not comparable";
  }

  const difference = next.score - original.score;
  return difference > 0 ? `+${difference}` : String(difference);
}

function hasSubstance(value: string | null | undefined): boolean {
  return (value ?? "").replace(/[^\p{L}\p{N}]/gu, "").length > 0;
}

function compareDimensions(
  original: PracticeDrillEvaluation | null | undefined,
  next: PracticeDrillEvaluation | null | undefined,
) {
  const originalDimensions = original?.dimensions ?? [];
  const nextDimensions = next?.dimensions ?? [];
  const nextKeys = new Set(nextDimensions.map((dimension) => dimension.key));
  const keys = [
    ...nextDimensions.map((dimension) => dimension.key),
    ...originalDimensions
      .map((dimension) => dimension.key)
      .filter((key) => !nextKeys.has(key)),
  ];
  return keys.map((key) => ({
    key,
    original: originalDimensions.find((dimension) => dimension.key === key),
    next: nextDimensions.find((dimension) => dimension.key === key),
  }));
}

/** The weakest assessed dimensions of the first answer: what the re-answer should lift. */
function rubricFocus(evaluation: PracticeDrillEvaluation | null | undefined, limit = 2) {
  return (evaluation?.dimensions ?? [])
    .filter(
      (dimension): dimension is PracticeDrillDimension & { score: number } =>
        dimension.assessed && typeof dimension.score === "number",
    )
    .map((dimension, order) => ({ dimension, order }))
    .sort((left, right) => left.dimension.score - right.dimension.score || left.order - right.order)
    .slice(0, limit)
    .map(({ dimension }) => dimension);
}

function FirstAnswerReview({
  original,
  rubric,
}: {
  original: NonNullable<PracticeDrillView["original"]>;
  rubric?: CareerProfileRubricStudy | null;
}) {
  const [open, setOpen] = useState(false);
  const focus = rubricFocus(original.evaluation);
  const weaknesses = original.evaluation?.weaknesses ?? [];

  return (
    <details
      open={open}
      onToggle={(event) => setOpen(event.currentTarget.open)}
      className="group/first-answer rounded-tile border border-border bg-background/50 px-3"
    >
      <summary className="flex min-h-11 cursor-pointer list-none items-center gap-1.5 text-sm font-medium text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background">
        <ChevronRight
          aria-hidden
          className="size-4 shrink-0 transition-transform group-open/first-answer:rotate-90"
        />
        Your first answer and what to improve
      </summary>
      {open && (
        <div className="flex flex-col gap-4 pt-1 pb-3">
          {hasSubstance(original.answer) && (
            <section className="flex flex-col gap-1.5">
              <h3 className="font-heading text-sm font-semibold text-text-primary">First answer</h3>
              <p className="whitespace-pre-wrap rounded-tile border border-border bg-surface px-3 py-2.5 text-sm leading-relaxed text-pretty text-text-secondary">
                {original.answer}
              </p>
            </section>
          )}
          {original.evaluation?.star && <StarRow star={original.evaluation.star} />}
          {weaknesses.length > 0 && (
            <section className="flex flex-col gap-1.5">
              <h3 className="font-heading text-sm font-semibold text-warning">What to improve</h3>
              <ul className="flex flex-col gap-1 text-sm text-text-secondary">
                {weaknesses.map((weakness) => (
                  <li key={weakness} className="flex gap-2">
                    <span aria-hidden className="mt-1.5 size-1.5 shrink-0 rounded-full bg-warning" />
                    <span className="text-pretty">{weakness}</span>
                  </li>
                ))}
              </ul>
            </section>
          )}
          {focus.length > 0 && (
            <section className="flex flex-col gap-1.5">
              <h3 className="font-heading text-sm font-semibold text-text-primary">Rubric focus</h3>
              <ul className="flex flex-col gap-2 text-sm text-text-secondary">
                {focus.map((dimension) => {
                  const { next } = explainRubricBand(rubric, dimension.key, dimension.score);
                  return (
                    <li key={dimension.key} className="flex flex-col gap-0.5">
                      <span>
                        <span className="font-medium text-text-primary">{dimension.displayName}</span>
                        <span className="tabular-nums">{` · first score ${dimension.score.toFixed(1)}`}</span>
                      </span>
                      {next !== null && (
                        <span className="text-pretty">{`To reach band ${next.band}: ${next.description}`}</span>
                      )}
                    </li>
                  );
                })}
              </ul>
            </section>
          )}
        </div>
      )}
    </details>
  );
}

function hasFirstAnswerReview(original: PracticeDrillView["original"]): boolean {
  if (!original) return false;
  return (
    hasSubstance(original.answer) ||
    (original.evaluation?.weaknesses ?? []).length > 0 ||
    rubricFocus(original.evaluation).length > 0
  );
}

type Busy = "answer" | "evaluate" | "again" | null;

export function PracticeDrillRoom({
  initialDrill,
  rubric,
}: {
  initialDrill: PracticeDrillView;
  rubric?: CareerProfileRubricStudy | null;
}) {
  const router = useRouter();
  const [drill, setDrill] = useState(initialDrill);
  const [draft, setDraft] = useState("");
  const [answerId] = useState(() => crypto.randomUUID());
  const [busy, setBusy] = useState<Busy>(null);
  const [error, setError] = useState<string | null>(null);
  const [gone, setGone] = useState(false);
  const { aiAccess, refreshAiAccess } = useAiAccess();
  const aiBlocked = !aiAccess.aiAvailable;

  const isNotFound = (caught: unknown) => caught instanceof ApiError && caught.status === 404;

  const submit = async () => {
    if (busy !== null) return;
    setError(null);
    setBusy("answer");
    try {
      const updated = await apiFetch<PracticeDrillView>(
        `/api/v1/practice-drills/${drill.id}/answers`,
        {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ answerId, text: draft }),
        },
      );
      setDrill(updated);
      if (updated.status !== "ready") setDraft("");
    } catch (caught) {
      setError(userMessage(caught, "Couldn't submit your answer. Try again."));
      if (isNotFound(caught)) {
        setGone(true);
        return;
      }

      try {
        const current = await apiFetch<PracticeDrillView>(`/api/v1/practice-drills/${drill.id}`);
        setDrill(current);
        if (current.status !== "ready") setDraft("");
      } catch (refreshError) {
        if (isNotFound(refreshError)) {
          setError(userMessage(refreshError, "Couldn't refresh this practice drill. Your draft is kept. Try again."));
          setGone(true);
          return;
        }
        setError(userMessage(refreshError, "Couldn't refresh this practice drill. Your draft is kept. Try again."));
      }
    } finally {
      setBusy(null);
    }
  };

  const retry = async () => {
    if (busy !== null || aiBlocked) return;
    setError(null);
    setBusy("evaluate");
    try {
      const updated = await apiFetch<PracticeDrillView>(
        `/api/v1/practice-drills/${drill.id}/evaluate`,
        { method: "POST" },
      );
      setDrill(updated);
    } catch (caught) {
      if (isKeyStateError(caught)) void refreshAiAccess();
      setError(aiErrorMessage(caught, "Couldn't evaluate your answer. Retry evaluation. Try again."));
      if (isNotFound(caught)) setGone(true);
    } finally {
      setBusy(null);
    }
  };

  const tryAgain = async () => {
    if (busy !== null) return;
    setError(null);
    setBusy("again");
    try {
      const next =
        drill.sourceKind === "prep_brief"
          ? await apiFetch<PracticeDrillView>(
              `/api/v1/prep-briefs/${drill.sourcePrepBriefId}/practice-drills`,
              {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({ questionIndex: drill.sourceQuestionIndex }),
              },
            )
          : await apiFetch<PracticeDrillView>(
              drill.sourceKind === "job_interview"
                ? `/api/v1/job-interviews/${drill.sourceJobInterviewId}/questions/${drill.sourceJobInterviewQuestionId}/practice-drills`
                : `/api/v1/interviews/${drill.sourceInterviewId}/turns/${drill.sourceTurnId}/practice-drills`,
              { method: "POST" },
            );
      router.replace(`/practice/${next.id}`);
    } catch (caught) {
      if (isKeyStateError(caught)) void refreshAiAccess();
      setError(aiErrorMessage(caught, "Couldn't start another practice drill. Try again."));
      if (isNotFound(caught)) setGone(true);
    } finally {
      setBusy(null);
    }
  };

  const evaluation = drill.evaluation;
  const comparison = compareDimensions(drill.original?.evaluation, evaluation);
  const recordPath =
    drill.sourceKind === "job_interview" ? recordHref(drill.sourceJobInterviewId ?? "") : null;
  const backHref =
    recordPath ??
    (drill.sourceKind === "prep_brief"
      ? `/job-descriptions/${drill.sourceJobDescriptionId}#prep-brief`
      : `/interviews/${drill.sourceInterviewId}#report-questions`);
  const backLabel = recordPath
    ? "Back to interview record"
    : drill.sourceKind === "prep_brief"
      ? "Back to prep brief"
      : "Back to report";

  return (
    <div className="flex flex-col gap-6">
      <Link
        href={backHref}
        className="tap-link inline-flex min-h-11 w-fit items-center gap-1 text-sm font-medium text-primary hover:underline"
      >
        <ArrowLeft aria-hidden className="size-4" />
        {backLabel}
      </Link>

      <div className="flex flex-col gap-2 border-b border-border pb-4">
        <h1 className="font-heading text-2xl leading-tight font-semibold text-text-primary sm:text-3xl">
          Practice drill
        </h1>
        <p className="flex flex-wrap items-center gap-x-2 text-sm text-text-secondary">
          <span>{drill.sourceInterviewTitle}</span>
          <span aria-hidden>·</span>
          <span>{drill.careerProfileDisplayName}</span>
          <span aria-hidden>·</span>
          <span>{drill.competencyDisplayName}</span>
        </p>
        <p className="flex flex-wrap items-center gap-x-2 text-xs text-text-secondary">
          <span>{`Target: ${levelLabel(drill.targetLevel)}`}</span>
          <span aria-hidden>·</span>
          <span>{`Judged at: ${levelLabel(drill.judgedLevel)}`}</span>
        </p>
      </div>

      {aiBlocked && <AiUnavailableNotice feature="practice" compact />}

      {error && (
        <div
          role="alert"
          className="flex flex-col gap-2 rounded-field border border-danger/30 bg-danger/5 px-3 py-2 text-sm text-danger dark:border-danger/50 dark:bg-danger/10"
        >
          <p>{error}</p>
          {gone && (
            <Link
              href={recordPath ?? "/interviews"}
              className="tap-link inline-flex min-h-11 w-fit items-center font-medium text-primary hover:underline"
            >
              {recordPath ? "Interview record" : "Interview History"}
            </Link>
          )}
        </div>
      )}

      {!gone && (
        <>
          <Card>
            <CardContent className="pt-5">
              {drill.design && (
                <div className="mb-4 flex flex-col gap-1 border-b border-border pb-4 break-words">
                  <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
                    Design problem
                  </p>
                  <p className="font-medium text-text-primary">{drill.design.title}</p>
                  <p className="text-sm text-text-secondary">{drill.design.goal}</p>
                  {drill.originalBoard && <DesignBoardView board={drill.originalBoard} />}
                </div>
              )}
              <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
                Interview question
              </p>
              <p className="mt-1.5 text-base leading-relaxed text-pretty whitespace-pre-line text-text-primary">
                {renderInlineCode(drill.question)}
              </p>
            </CardContent>
          </Card>

          {drill.status === "ready" && (
            <Card>
              <CardContent className="flex flex-col gap-4 pt-5">
                {drill.original && hasFirstAnswerReview(drill.original) && (
                  <FirstAnswerReview original={drill.original} rubric={rubric} />
                )}
                <AnswerForm
                  value={draft}
                  onChange={setDraft}
                  onSubmit={() => void submit()}
                  busy={busy === "answer"}
                  nameWarning={drill.questionType === "behavioral"}
                />
                {!aiBlocked && <AiTierNotice />}
              </CardContent>
            </Card>
          )}

          {drill.status === "answered" && (
            <Card>
              <CardHeader>
                <CardTitle>Your submitted answer</CardTitle>
              </CardHeader>
              <CardContent className="flex flex-col gap-4">
                <p className="whitespace-pre-wrap text-sm leading-relaxed text-pretty text-text-primary">
                  {drill.answer}
                </p>
                <div>
                  <Button
                    type="button"
                    disabled={busy !== null || aiBlocked}
                    aria-busy={busy === "evaluate"}
                    onClick={() => void retry()}
                  >
                    {busy === "evaluate" ? (
                      <>
                        <Loader2 aria-hidden className="animate-spin" />
                        Evaluating…
                      </>
                    ) : (
                      "Retry evaluation"
                    )}
                  </Button>
                </div>
                {!aiBlocked && <AiTierNotice />}
              </CardContent>
            </Card>
          )}

          {drill.status === "evaluated" && evaluation && (
            <>
              {drill.original !== null ? (
                <Card>
                <CardHeader>
                  <CardTitle>Before and after</CardTitle>
                </CardHeader>
                <CardContent className="flex flex-col gap-5">
                  <ul
                    aria-label="Dimension comparison"
                    className="flex flex-col divide-y divide-border rounded-tile border border-border"
                  >
                    {comparison.map(({ key, original, next }) => (
                      <li
                        key={key}
                        className="flex flex-col gap-1 px-3 py-2.5"
                      >
                        <div className="flex flex-wrap items-center justify-between gap-x-4 gap-y-1">
                          <span className="min-w-0 flex-1 text-sm font-medium text-text-primary">
                            {next?.displayName ?? original?.displayName ?? key}
                          </span>
                          <span className="flex flex-wrap items-center gap-x-3 gap-y-1 text-xs text-text-secondary tabular-nums">
                            <span className="flex gap-1">
                              <span>Original</span>
                              <span className="font-semibold text-text-primary">
                                {formatScore(original)}
                              </span>
                            </span>
                            <span className="flex gap-1">
                              <span>New</span>
                              <span className="font-semibold text-text-primary">
                                {formatScore(next)}
                              </span>
                            </span>
                            <span className="flex gap-1">
                              <span>Delta</span>
                              <span className="font-semibold text-text-primary">
                                {deltaLabel(original, next)}
                              </span>
                            </span>
                          </span>
                        </div>
                        {next?.assessed && next.score !== null && (
                          <RubricBandExplainer
                            rubric={rubric}
                            dimensionKey={next.key}
                            displayName={next.displayName}
                            score={next.score}
                          />
                        )}
                      </li>
                    ))}
                  </ul>

                  <div className="grid gap-4 md:grid-cols-2">
                    <section className="flex flex-col gap-1.5">
                      <h3 className="font-heading text-sm font-semibold text-text-primary">
                        First answer
                      </h3>
                      <p className="whitespace-pre-wrap rounded-tile border border-border bg-background/60 px-3 py-2.5 text-sm leading-relaxed text-pretty text-text-secondary">
                        {drill.original?.answer}
                      </p>
                      {drill.original?.evaluation?.star && (
                        <StarRow star={drill.original.evaluation.star} />
                      )}
                    </section>
                    <section className="flex flex-col gap-1.5">
                      <h3 className="font-heading text-sm font-semibold text-text-primary">
                        New answer
                      </h3>
                      <p className="whitespace-pre-wrap rounded-tile border border-border bg-background/60 px-3 py-2.5 text-sm leading-relaxed text-pretty text-text-secondary">
                        {drill.answer}
                      </p>
                      {evaluation.star && <StarRow star={evaluation.star} />}
                    </section>
                  </div>
                  {hasSubstance(drill.original?.answer) && hasSubstance(drill.answer) && (
                    <AnswerDiffView
                      original={drill.original?.answer}
                      stronger={drill.answer}
                      heading="What the new answer adds"
                      originalLabel="First answer"
                      strongerLabel="New answer"
                      onlyOriginalLabel="Only in your first answer"
                    />
                  )}
                </CardContent>
                </Card>
              ) : (
                <>
                  <Card>
                    <CardHeader>
                      <CardTitle>Your answer</CardTitle>
                    </CardHeader>
                    <CardContent>
                      <p className="whitespace-pre-wrap text-sm leading-relaxed text-pretty text-text-primary">
                        {drill.answer}
                      </p>
                      {evaluation.star && (
                        <div className="mt-4">
                          <StarRow star={evaluation.star} />
                        </div>
                      )}
                    </CardContent>
                  </Card>
                  <Card>
                    <CardHeader>
                      <CardTitle>Dimension scores</CardTitle>
                    </CardHeader>
                    <CardContent>
                      <ul
                        aria-label="Dimension scores"
                        className="flex flex-col divide-y divide-border rounded-tile border border-border"
                      >
                        {evaluation.dimensions.map((dimension) => (
                          <li key={dimension.key} className="flex flex-col gap-1 px-3 py-2.5">
                            <div className="flex flex-wrap items-center justify-between gap-2">
                              <span className="text-sm font-medium text-text-primary">
                                {dimension.displayName}
                              </span>
                              <span className="text-xs font-semibold text-text-primary tabular-nums">
                                {dimension.assessed && dimension.score !== null
                                  ? `Score: ${dimension.score.toFixed(1)}`
                                  : "Score: Not assessed"}
                              </span>
                            </div>
                            {dimension.evidence.trim() !== "" && (
                              <p className="text-sm text-text-secondary">{dimension.evidence}</p>
                            )}
                            {dimension.assessed && dimension.score !== null && (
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
                    </CardContent>
                  </Card>
                </>
              )}

              <Card>
                <CardContent className="flex flex-col gap-4 pt-5">
                  {evaluation.strengths.length > 0 && (
                    <section className="flex flex-col gap-1.5">
                      <h3 className="font-heading text-sm font-semibold text-success">What worked</h3>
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
                        {evaluation.weaknesses.map((weakness) => (
                          <li key={weakness} className="flex gap-2">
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
                      {drill.original === null && hasSubstance(drill.answer) && (
                        <AnswerDiffView
                          original={drill.answer}
                          stronger={evaluation.improvedAnswer}
                        />
                      )}
                    </>
                  )}
                </CardContent>
              </Card>

              <div className="flex flex-wrap gap-2 print:hidden">
                <Button
                  type="button"
                  disabled={busy !== null}
                  aria-busy={busy === "again"}
                  onClick={() => void tryAgain()}
                >
                  {busy === "again" ? (
                    <>
                      <Loader2 aria-hidden className="animate-spin" />
                      Starting…
                    </>
                  ) : (
                    "Try again"
                  )}
                </Button>
              </div>
              {!aiBlocked && (
                <div className="print:hidden">
                  <AiTierNotice />
                </div>
              )}
            </>
          )}
        </>
      )}
    </div>
  );
}
