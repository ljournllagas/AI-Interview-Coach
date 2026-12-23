"use client";

import { useEffect, useId, useRef, useState } from "react";

import { MarkdownView } from "@/components/markdown/markdown-view";
import { QuizOptionRationales } from "@/components/study/quiz-option-rationales";
import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/api/client";
import { userMessage } from "@/lib/api/errors";
import {
  renderInlineCode,
  stripInlineCodeDelimiters,
} from "@/lib/glossary/inline-code";
import {
  drillRatingOption,
  drillRatingOptions,
  drillsForProfile,
  type DrillRating,
  type InterviewDrill,
} from "@/lib/drills/interview-drills";
import {
  loadDrillProgress,
  saveDrillRating,
  type DrillProgressEntry,
} from "@/lib/drills/progress";
import { loadPrepBankProgress, savePrepBankProgress } from "@/lib/prep-bank/progress";
import {
  EMPTY_PREP_BANK_PROGRESS_ENTRY,
  prepBankStatusLabel,
  type PrepBankProgressEntry,
  type PrepBankRating,
} from "@/lib/prep-bank/types";
import type {
  ReviewExplainBackContent,
  ReviewItemView,
  ReviewPrepBankContent,
  ReviewQuizQuestion,
} from "@/lib/review/types";
import type { StudyQuizAnswerResultView } from "@/lib/study/types";

function nonEmpty(value: string | null | undefined): string | null {
  if (typeof value !== "string") return null;
  const trimmed = value.trim();
  return trimmed.length > 0 ? trimmed : null;
}

function validQuizQuestion(value: ReviewQuizQuestion | null | undefined): ReviewQuizQuestion | null {
  if (!value || typeof value !== "object") return null;
  const prompt = nonEmpty(value.prompt);
  if (!prompt) return null;
  if (!Array.isArray(value.options) || value.options.length < 2) return null;
  if (value.options.some((option) => nonEmpty(option) === null)) return null;
  return value;
}

function validPrepBankContent(
  value: ReviewPrepBankContent | null | undefined,
): ReviewPrepBankContent | null {
  if (!value || typeof value !== "object") return null;
  if (!nonEmpty(value.modelAnswer) || !nonEmpty(value.rubricSignal)) return null;
  const source = value.source;
  if (!source || typeof source !== "object") return null;
  if (!nonEmpty(source.title) || !nonEmpty(source.publisher) || !nonEmpty(source.url)) return null;
  return value;
}

function validExplainBackContent(
  value: ReviewExplainBackContent | null | undefined,
): ReviewExplainBackContent | null {
  if (!value || typeof value !== "object") return null;
  const prompt = nonEmpty(value.prompt);
  const modelAnswer = nonEmpty(value.modelAnswer);
  if (!prompt || !modelAnswer) return null;
  if (!Array.isArray(value.keyPoints)) return null;
  const keyPoints: string[] = [];
  for (const rawPoint of value.keyPoints) {
    const point = nonEmpty(rawPoint);
    if (!point) continue;
    keyPoints.push(point);
    if (keyPoints.length === 5) break;
  }
  if (keyPoints.length < 2) return null;
  return { prompt, keyPoints, modelAnswer };
}

export function ReviewRecallCard({
  item,
  ariaSuffix,
  onItemChanged,
  onAnnounce,
}: {
  item: ReviewItemView;
  ariaSuffix: string;
  onItemChanged?: () => void;
  onAnnounce?: (message: string) => void;
}) {
  if (item.source === "quiz_miss") {
    const lessonId = nonEmpty(item.studyLessonId);
    const questionId = nonEmpty(item.quizQuestionId);
    const content = validQuizQuestion(item.quizQuestion);
    if (!lessonId || !questionId || !content) return null;
    return (
      <QuizRecall
        lessonId={lessonId}
        questionId={questionId}
        content={content}
        title={item.title}
        ariaSuffix={ariaSuffix}
      />
    );
  }

  if (item.source === "prep_bank") {
    const profileKey = nonEmpty(item.profileKey);
    const itemKey = nonEmpty(item.itemKey);
    const content = validPrepBankContent(item.prepBankContent);
    if (!profileKey || !itemKey || !content) return null;
    return (
      <PrepBankRecall
        profileKey={profileKey}
        itemKey={itemKey}
        content={content}
        title={item.title}
        ariaSuffix={ariaSuffix}
        onItemChanged={onItemChanged}
        onAnnounce={onAnnounce}
      />
    );
  }

  if (item.source === "drill") {
    const profileKey = nonEmpty(item.profileKey);
    const drillId = nonEmpty(item.drillId);
    if (!profileKey || !drillId) return null;
    const drill = drillsForProfile(profileKey).find((row) => row.id === drillId);
    if (!drill) return null;
    return (
      <DrillRecall
        profileKey={profileKey}
        drillId={drillId}
        drill={drill}
        title={item.title}
        ariaSuffix={ariaSuffix}
        onItemChanged={onItemChanged}
        onAnnounce={onAnnounce}
      />
    );
  }

  if (item.source === "explain_back") {
    const lessonId = nonEmpty(item.studyLessonId);
    const promptId = nonEmpty(item.explainBackPromptId);
    const content = validExplainBackContent(item.explainBackContent);
    if (!lessonId || !promptId || !content) return null;
    return <ExplainBackRecall content={content} title={item.title} ariaSuffix={ariaSuffix} />;
  }

  return null;
}

function ExplainBackRecall({
  content,
  title,
  ariaSuffix,
}: {
  content: ReviewExplainBackContent;
  title: string;
  ariaSuffix: string;
}) {
  const [open, setOpen] = useState(false);
  const [revealed, setRevealed] = useState(false);
  const panelId = useId();
  const pointsId = useId();

  return (
    <div className="flex flex-col gap-2">
      <Button
        type="button"
        variant="outline"
        size="sm"
        className="min-h-11 w-full justify-center sm:w-auto"
        aria-label={`${open ? "Hide practice" : "Practice question"} ${ariaSuffix}`}
        aria-expanded={open}
        aria-controls={panelId}
        onClick={() => setOpen((current) => !current)}
      >
        {open ? "Hide practice" : "Practice question"}
      </Button>
      <div id={panelId} hidden={!open}>
        {open && (
          <section
            aria-label={`Recall practice for ${stripInlineCodeDelimiters(title)}`}
            className="flex flex-col gap-3 border-t border-border pt-3"
          >
            <p className="text-sm leading-relaxed text-text-primary">
              {renderInlineCode(content.prompt)}
            </p>
            <div>
              <Button
                type="button"
                variant="outline"
                size="sm"
                className="min-h-11"
                aria-expanded={revealed}
                aria-controls={pointsId}
                aria-label={`${revealed ? "Hide" : "Reveal"} key points ${ariaSuffix}`}
                onClick={() => setRevealed((current) => !current)}
              >
                {revealed ? "Hide key points" : "Reveal key points"}
              </Button>
            </div>
            <div id={pointsId} hidden={!revealed} className="flex flex-col gap-3">
              {revealed && (
                <>
                  <section aria-label="Key points" className="flex flex-col gap-2">
                    <h3 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
                      Key points
                    </h3>
                    <ul className="flex list-disc flex-col gap-1.5 pl-5 text-sm leading-relaxed text-text-secondary">
                      {content.keyPoints.map((point, index) => (
                        <li key={`${index}-${point}`}>{renderInlineCode(point)}</li>
                      ))}
                    </ul>
                  </section>
                  <section
                    aria-label="Model answer"
                    className="flex flex-col gap-1.5 rounded-tile border border-primary/20 bg-primary-subtle/50 p-3.5"
                  >
                    <h3 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
                      Model answer
                    </h3>
                    <MarkdownView markdown={content.modelAnswer} />
                  </section>
                </>
              )}
            </div>
          </section>
        )}
      </div>
    </div>
  );
}

function QuizRecall({
  lessonId,
  questionId,
  content,
  title,
  ariaSuffix,
}: {
  lessonId: string;
  questionId: string;
  content: ReviewQuizQuestion;
  title: string;
  ariaSuffix: string;
}) {
  const [open, setOpen] = useState(false);
  const [selected, setSelected] = useState<number | null>(null);
  const [result, setResult] = useState<StudyQuizAnswerResultView | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const epochRef = useRef(0);
  const mountedRef = useRef(true);
  const panelId = useId();

  useEffect(() => {
    mountedRef.current = true;
    return () => {
      mountedRef.current = false;
      epochRef.current += 1;
    };
  }, []);

  const checkAnswer = async () => {
    if (selected === null || busy || result !== null) return;
    const epoch = ++epochRef.current;
    setError(null);
    setBusy(true);
    try {
      const checked = await apiFetch<StudyQuizAnswerResultView>(
        `/api/v1/study-lessons/${encodeURIComponent(lessonId)}/quiz-checks`,
        {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ questionId, selectedOptionIndex: selected }),
        },
      );
      if (!mountedRef.current || epoch !== epochRef.current) return;
      setResult(checked);
    } catch (caught) {
      if (!mountedRef.current || epoch !== epochRef.current) return;
      setError(userMessage(caught, "Couldn't check the answer. Try again."));
    } finally {
      if (mountedRef.current && epoch === epochRef.current) setBusy(false);
    }
  };

  const tryAgain = () => {
    epochRef.current += 1;
    setSelected(null);
    setResult(null);
    setError(null);
    setBusy(false);
  };

  const explanation =
    result !== null && typeof result.explanation === "string" ? result.explanation.trim() : "";

  return (
    <div className="flex flex-col gap-2">
      <Button
        type="button"
        variant="outline"
        size="sm"
        className="min-h-11 w-full justify-center sm:w-auto"
        aria-label={`${open ? "Hide practice" : "Practice question"} ${ariaSuffix}`}
        aria-expanded={open}
        aria-controls={panelId}
        onClick={() => setOpen((current) => !current)}
      >
        {open ? "Hide practice" : "Practice question"}
      </Button>
      <div id={panelId} hidden={!open}>
        {open && (
          <section
            aria-label={`Recall practice for ${stripInlineCodeDelimiters(title)}`}
            className="flex flex-col gap-3 border-t border-border pt-3"
          >
            <fieldset className="flex flex-col gap-2">
              <legend className="text-sm font-medium text-text-primary">
                {renderInlineCode(content.prompt)}
              </legend>
              <div className="flex flex-col gap-2">
                {content.options.map((option, index) => (
                  <label
                    key={`${index}-${option}`}
                    className="flex min-h-11 cursor-pointer items-center gap-3 rounded-field border border-border bg-background/40 p-3 text-sm text-text-primary"
                  >
                    <input
                      type="radio"
                      name={`quiz-recall-${panelId}`}
                      value={index}
                      checked={selected === index}
                      disabled={busy || result !== null}
                      onChange={() => setSelected(index)}
                    />
                    <span>{renderInlineCode(option)}</span>
                  </label>
                ))}
              </div>
            </fieldset>
            <div className="flex flex-wrap items-center gap-2">
              <Button
                type="button"
                size="sm"
                className="min-h-11"
                disabled={selected === null || busy || result !== null}
                aria-label={`Check answer ${ariaSuffix}`}
                aria-busy={busy}
                onClick={() => {
                  void checkAnswer();
                }}
              >
                {busy ? "Checking…" : "Check answer"}
              </Button>
              {result !== null && (
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  className="min-h-11"
                  aria-label={`Try again ${ariaSuffix}`}
                  onClick={tryAgain}
                >
                  Try again
                </Button>
              )}
            </div>
            {result !== null && (
              <div
                role="status"
                className="flex flex-col gap-1 rounded-tile border border-border bg-background/50 p-3"
              >
                <p className="text-sm font-medium text-text-primary">
                  {result.correct ? "Correct" : "Incorrect"}
                </p>
                <p className="text-sm leading-relaxed text-text-secondary">
                  Correct answer: {renderInlineCode(content.options[result.correctOptionIndex] ?? "")}
                </p>
                {!result.correct && (
                  <QuizOptionRationales
                    selected={result.selectedOptionExplanation}
                    correct={result.correctOptionExplanation}
                  />
                )}
                {explanation !== "" && (
                  <p className="text-sm leading-relaxed text-text-secondary">
                    {renderInlineCode(explanation)}
                  </p>
                )}
              </div>
            )}
            {error !== null && (
              <p role="alert" className="text-sm text-danger">
                {error}
              </p>
            )}
          </section>
        )}
      </div>
    </div>
  );
}

function PrepBankRecall({
  profileKey,
  itemKey,
  content,
  title,
  ariaSuffix,
  onItemChanged,
  onAnnounce,
}: {
  profileKey: string;
  itemKey: string;
  content: ReviewPrepBankContent;
  title: string;
  ariaSuffix: string;
  onItemChanged?: () => void;
  onAnnounce?: (message: string) => void;
}) {
  const [open, setOpen] = useState(false);
  const [revealed, setRevealed] = useState(false);
  const [progressStatus, setProgressStatus] = useState<"idle" | "loading" | "ready" | "error">(
    "idle",
  );
  const [entry, setEntry] = useState<PrepBankProgressEntry | null>(null);
  const [saving, setSaving] = useState<"rating" | "saved" | null>(null);
  const [actionError, setActionError] = useState<{
    kind: "rating" | "saved";
    message: string;
  } | null>(null);
  const mountedRef = useRef(true);
  const progressEpochRef = useRef(0);
  const actionEpochRef = useRef(0);
  const panelId = useId();
  const answerId = useId();

  useEffect(() => {
    mountedRef.current = true;
    return () => {
      mountedRef.current = false;
      progressEpochRef.current += 1;
      actionEpochRef.current += 1;
    };
  }, []);

  const loadProgress = async () => {
    const epoch = ++progressEpochRef.current;
    setProgressStatus("loading");
    try {
      const progress = await loadPrepBankProgress();
      if (!mountedRef.current || epoch !== progressEpochRef.current) return;
      setEntry(progress[profileKey]?.[itemKey] ?? EMPTY_PREP_BANK_PROGRESS_ENTRY);
      setProgressStatus("ready");
    } catch {
      if (!mountedRef.current || epoch !== progressEpochRef.current) return;
      setProgressStatus("error");
    }
  };

  const toggleOpen = () => {
    const next = !open;
    setOpen(next);
    if (next && progressStatus === "idle") {
      void loadProgress();
    }
  };

  const saveRating = async (value: PrepBankRating) => {
    if (progressStatus !== "ready" || entry === null || saving !== null) return;
    const nextRating = entry.rating === value ? null : value;
    const epoch = ++actionEpochRef.current;
    setSaving("rating");
    setActionError(null);
    try {
      const updated = await savePrepBankProgress(profileKey, itemKey, {
        rating: nextRating,
        answerDraft: entry.answerDraft,
        saved: entry.saved,
      });
      if (!mountedRef.current || epoch !== actionEpochRef.current) return;
      setEntry(updated);
      if (nextRating === null) {
        onAnnounce?.("Rating cleared. Removed from today's review.");
        onItemChanged?.();
      } else if (nextRating !== "needs-practice") {
        onAnnounce?.("Saved rating: Got it. Removed from today's review.");
        onItemChanged?.();
      } else {
        onAnnounce?.("Saved rating: Needs practice.");
      }
    } catch (caught) {
      if (!mountedRef.current || epoch !== actionEpochRef.current) return;
      setActionError({
        kind: "rating",
        message: userMessage(caught, "Couldn't save your rating. Try again."),
      });
    } finally {
      if (mountedRef.current && epoch === actionEpochRef.current) {
        setSaving(null);
      }
    }
  };

  const toggleSaved = async () => {
    if (progressStatus !== "ready" || entry === null || saving !== null) return;
    const epoch = ++actionEpochRef.current;
    setSaving("saved");
    setActionError(null);
    try {
      const updated = await savePrepBankProgress(profileKey, itemKey, {
        rating: entry.rating,
        answerDraft: entry.answerDraft,
        saved: !entry.saved,
      });
      if (!mountedRef.current || epoch !== actionEpochRef.current) return;
      setEntry(updated);
    } catch (caught) {
      if (!mountedRef.current || epoch !== actionEpochRef.current) return;
      setActionError({
        kind: "saved",
        message: userMessage(caught, "Couldn't update saved questions. Try again."),
      });
    } finally {
      if (mountedRef.current && epoch === actionEpochRef.current) {
        setSaving(null);
      }
    }
  };

  const controlsDisabled = progressStatus !== "ready" || saving !== null;
  const savedLabel = entry?.saved ? "Saved" : "Save question";

  return (
    <div className="flex flex-col gap-2">
      <Button
        type="button"
        variant="outline"
        size="sm"
        className="min-h-11 w-full justify-center sm:w-auto"
        aria-label={`${open ? "Hide practice" : "Practice question"} ${ariaSuffix}`}
        aria-expanded={open}
        aria-controls={panelId}
        onClick={toggleOpen}
      >
        {open ? "Hide practice" : "Practice question"}
      </Button>
      <div id={panelId} hidden={!open}>
        {open && (
          <section
            aria-label={`Recall practice for ${stripInlineCodeDelimiters(title)}`}
            className="flex flex-col gap-3 border-t border-border pt-3"
          >
            {progressStatus === "loading" && (
              <p role="status" className="text-sm text-text-secondary">
                Loading saved practice progress.
              </p>
            )}
            {progressStatus === "error" && (
              <div role="alert" className="flex flex-col items-start gap-2">
                <p className="text-sm text-text-secondary">
                  Couldn&apos;t load saved practice progress. Try again.
                </p>
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  className="min-h-11"
                  aria-label={`Retry saved practice progress ${ariaSuffix}`}
                  onClick={() => {
                    void loadProgress();
                  }}
                >
                  Retry
                </Button>
              </div>
            )}
            {progressStatus === "ready" && entry !== null && (
              <p className="text-xs text-text-muted">
                {`Saved state: ${prepBankStatusLabel(entry.rating)}`}
              </p>
            )}
            <div className="flex flex-wrap items-center gap-2">
              <Button
                type="button"
                variant="outline"
                size="sm"
                className="min-h-11"
                aria-pressed={entry?.rating === "needs-practice"}
                aria-label={`Needs practice ${ariaSuffix}`}
                disabled={controlsDisabled}
                onClick={() => {
                  void saveRating("needs-practice");
                }}
              >
                Needs practice
              </Button>
              <Button
                type="button"
                variant="outline"
                size="sm"
                className="min-h-11"
                aria-pressed={entry?.rating === "got-it"}
                aria-label={`Got it ${ariaSuffix}`}
                disabled={controlsDisabled}
                onClick={() => {
                  void saveRating("got-it");
                }}
              >
                Got it
              </Button>
              <Button
                type="button"
                variant="outline"
                size="sm"
                className="min-h-11"
                aria-pressed={entry?.saved === true}
                aria-label={`${savedLabel} ${ariaSuffix}`}
                disabled={controlsDisabled}
                onClick={() => {
                  void toggleSaved();
                }}
              >
                {savedLabel}
              </Button>
            </div>
            {actionError !== null && (
              <p role="alert" className="text-sm text-danger">
                {actionError.message}
              </p>
            )}
            <div>
              <Button
                type="button"
                variant="outline"
                size="sm"
                className="min-h-11"
                aria-expanded={revealed}
                aria-controls={answerId}
                aria-label={`${revealed ? "Hide" : "Reveal"} model answer ${ariaSuffix}`}
                onClick={() => setRevealed((current) => !current)}
              >
                {revealed ? "Hide model answer" : "Reveal model answer"}
              </Button>
            </div>
            <div id={answerId} hidden={!revealed} className="flex flex-col gap-4">
              {revealed && (
                <>
                  <section
                    aria-label="Model answer"
                    className="flex flex-col gap-1.5 rounded-tile border border-primary/20 bg-primary-subtle/50 p-3.5"
                  >
                    <h3 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
                      Model answer
                    </h3>
                    <MarkdownView markdown={content.modelAnswer} />
                  </section>
                  <section
                    aria-label="Rubric signal"
                    className="flex flex-col gap-1.5 rounded-tile border border-border bg-surface p-3.5"
                  >
                    <h3 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
                      Rubric signal
                    </h3>
                    <p className="text-sm leading-relaxed text-text-secondary">
                      {renderInlineCode(content.rubricSignal)}
                    </p>
                  </section>
                  <section
                    aria-label="Source"
                    className="flex flex-col gap-1.5 border-t border-border pt-4"
                  >
                    <h3 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
                      Source
                    </h3>
                    <a
                      href={content.source.url}
                      target="_blank"
                      rel="noopener noreferrer"
                      className="inline-flex min-h-11 items-center gap-1.5 text-sm font-medium text-primary underline-offset-4 hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
                    >
                      {content.source.title}
                      <span className="sr-only"> (opens in a new tab)</span>
                    </a>
                    <p className="text-xs text-text-muted">{content.source.publisher}</p>
                  </section>
                </>
              )}
            </div>
          </section>
        )}
      </div>
    </div>
  );
}

function DrillRecall({
  profileKey,
  drillId,
  drill,
  title,
  ariaSuffix,
  onItemChanged,
  onAnnounce,
}: {
  profileKey: string;
  drillId: string;
  drill: InterviewDrill;
  title: string;
  ariaSuffix: string;
  onItemChanged?: () => void;
  onAnnounce?: (message: string) => void;
}) {
  const [open, setOpen] = useState(false);
  const [showPoints, setShowPoints] = useState(false);
  const [showOutline, setShowOutline] = useState(false);
  const [progressStatus, setProgressStatus] = useState<"idle" | "loading" | "ready" | "error">(
    "idle",
  );
  const [entry, setEntry] = useState<DrillProgressEntry | null>(null);
  const [saving, setSaving] = useState(false);
  const [actionError, setActionError] = useState<string | null>(null);
  const mountedRef = useRef(true);
  const progressEpochRef = useRef(0);
  const actionEpochRef = useRef(0);
  const panelId = useId();
  const pointsId = useId();
  const outlineId = useId();

  useEffect(() => {
    mountedRef.current = true;
    return () => {
      mountedRef.current = false;
      progressEpochRef.current += 1;
      actionEpochRef.current += 1;
    };
  }, []);

  const loadProgress = async () => {
    const epoch = ++progressEpochRef.current;
    setProgressStatus("loading");
    try {
      const progress = await loadDrillProgress();
      if (!mountedRef.current || epoch !== progressEpochRef.current) return;
      setEntry(progress[profileKey]?.[drillId] ?? null);
      setProgressStatus("ready");
    } catch {
      if (!mountedRef.current || epoch !== progressEpochRef.current) return;
      setProgressStatus("error");
    }
  };

  const toggleOpen = () => {
    const next = !open;
    setOpen(next);
    if (next && progressStatus === "idle") {
      void loadProgress();
    }
  };

  const rate = async (value: DrillRating) => {
    if (progressStatus !== "ready" || saving) return;
    const epoch = ++actionEpochRef.current;
    setSaving(true);
    setActionError(null);
    try {
      const updated = await saveDrillRating(profileKey, drillId, value);
      if (!mountedRef.current || epoch !== actionEpochRef.current) return;
      setEntry(updated);
      if (value !== "needs-practice") {
        onAnnounce?.(
          `Saved rating: ${drillRatingOption(value).label}. Removed from today's review.`,
        );
        onItemChanged?.();
      } else {
        onAnnounce?.("Saved rating: Needs practice.");
      }
    } catch (caught) {
      if (!mountedRef.current || epoch !== actionEpochRef.current) return;
      setActionError(userMessage(caught, "Couldn't save your rating. Try again."));
    } finally {
      if (mountedRef.current && epoch === actionEpochRef.current) {
        setSaving(false);
      }
    }
  };

  const controlsDisabled = progressStatus !== "ready" || saving;
  const followUp = drill.followUp?.trim() ?? "";

  return (
    <div className="flex flex-col gap-2">
      <Button
        type="button"
        variant="outline"
        size="sm"
        className="min-h-11 w-full justify-center sm:w-auto"
        aria-label={`${open ? "Hide practice" : "Practice question"} ${ariaSuffix}`}
        aria-expanded={open}
        aria-controls={panelId}
        onClick={toggleOpen}
      >
        {open ? "Hide practice" : "Practice question"}
      </Button>
      <div id={panelId} hidden={!open}>
        {open && (
          <section
            aria-label={`Recall practice for ${stripInlineCodeDelimiters(title)}`}
            className="flex flex-col gap-3 border-t border-border pt-3"
          >
            <p className="text-sm leading-relaxed text-text-primary">
              {renderInlineCode(drill.prompt)}
            </p>
            {progressStatus === "loading" && (
              <p role="status" className="text-sm text-text-secondary">
                Loading saved drill progress.
              </p>
            )}
            {progressStatus === "error" && (
              <div role="alert" className="flex flex-col items-start gap-2">
                <p className="text-sm text-text-secondary">
                  Couldn&apos;t load saved drill progress. Try again.
                </p>
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  className="min-h-11"
                  aria-label={`Retry saved drill progress ${ariaSuffix}`}
                  onClick={() => {
                    void loadProgress();
                  }}
                >
                  Retry
                </Button>
              </div>
            )}
            {progressStatus === "ready" && (
              <p className="text-xs text-text-muted">
                {entry
                  ? `Saved rating: ${drillRatingOption(entry.rating).label}`
                  : "Not rated yet."}
              </p>
            )}
            <div className="flex flex-wrap items-center gap-2">
              {drillRatingOptions.map((option) => (
                <Button
                  key={option.value}
                  type="button"
                  variant="outline"
                  size="sm"
                  className="min-h-11"
                  aria-pressed={entry?.rating === option.value}
                  aria-label={`${option.label} ${ariaSuffix}`}
                  disabled={controlsDisabled}
                  onClick={() => {
                    void rate(option.value);
                  }}
                >
                  {option.label}
                </Button>
              ))}
            </div>
            {actionError !== null && (
              <p role="alert" className="text-sm text-danger">
                {actionError}
              </p>
            )}
            <div>
              <Button
                type="button"
                variant="outline"
                size="sm"
                className="min-h-11"
                aria-expanded={showPoints}
                aria-controls={pointsId}
                aria-label={`${showPoints ? "Hide" : "Reveal"} key points ${ariaSuffix}`}
                onClick={() => {
                  if (showPoints) {
                    setShowPoints(false);
                    setShowOutline(false);
                  } else {
                    setShowPoints(true);
                  }
                }}
              >
                {showPoints ? "Hide key points" : "Reveal key points"}
              </Button>
            </div>
            <div id={pointsId} hidden={!showPoints} className="flex flex-col gap-3">
              {showPoints && (
                <section aria-label="Key points" className="flex flex-col gap-2">
                  <h3 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
                    Key points
                  </h3>
                  <ul className="flex list-disc flex-col gap-1.5 pl-5 text-sm leading-relaxed text-text-secondary">
                    {drill.keyPoints.map((point) => (
                      <li key={point}>{renderInlineCode(point)}</li>
                    ))}
                  </ul>
                </section>
              )}
            </div>
            {showPoints && (
              <div>
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  className="min-h-11"
                  aria-expanded={showOutline}
                  aria-controls={outlineId}
                  aria-label={`${showOutline ? "Hide" : "Reveal"} model outline ${ariaSuffix}`}
                  onClick={() => setShowOutline((current) => !current)}
                >
                  {showOutline ? "Hide model outline" : "Reveal model outline"}
                </Button>
              </div>
            )}
            <div id={outlineId} hidden={!showOutline} className="flex flex-col gap-3">
              {showPoints && showOutline && (
                <section
                  aria-label="Model outline"
                  className="flex flex-col gap-1.5 rounded-tile border border-primary/20 bg-primary-subtle/50 p-3.5"
                >
                  <h3 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
                    Model outline
                  </h3>
                  <MarkdownView markdown={drill.modelAnswer} />
                  {followUp !== "" && (
                    <p className="text-sm leading-relaxed text-text-secondary">
                      Follow-up: {renderInlineCode(followUp)}
                    </p>
                  )}
                </section>
              )}
            </div>
          </section>
        )}
      </div>
    </div>
  );
}
