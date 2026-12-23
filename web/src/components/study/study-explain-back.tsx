"use client";

import { useCallback, useEffect, useId, useRef, useState } from "react";

import { MarkdownView } from "@/components/markdown/markdown-view";
import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/api/client";
import { userMessage } from "@/lib/api/errors";
import { formatManilaDate } from "@/lib/dates";
import { renderInlineCode, stripInlineCodeDelimiters } from "@/lib/glossary/inline-code";
import type {
  StudyCitation,
  StudyExplainBackAttemptView,
  StudyExplainBackPromptView,
  StudyLearningRecordView,
} from "@/lib/study/types";

const MaxAttemptsPerPrompt = 10;

function sanitizePrompts(
  prompts: StudyExplainBackPromptView[] | null | undefined,
): StudyExplainBackPromptView[] {
  if (!Array.isArray(prompts)) return [];
  const valid: StudyExplainBackPromptView[] = [];
  for (const raw of prompts) {
    if (typeof raw !== "object" || raw === null) continue;
    const record = raw as unknown as Record<string, unknown>;
    const id = typeof record.id === "string" ? record.id.trim() : "";
    const promptText = typeof record.prompt === "string" ? record.prompt.trim() : "";
    const modelAnswer =
      typeof record.modelAnswer === "string" ? record.modelAnswer.trim() : "";
    if (!id || !promptText || !modelAnswer) continue;

    const keyPoints: string[] = [];
    if (Array.isArray(record.keyPoints)) {
      for (const rawPoint of record.keyPoints) {
        if (typeof rawPoint !== "string") continue;
        const keyPoint = rawPoint.trim();
        if (!keyPoint) continue;
        keyPoints.push(keyPoint);
        if (keyPoints.length === 5) break;
      }
    }
    if (keyPoints.length < 2) continue;

    const citations: StudyCitation[] = [];
    if (Array.isArray(record.citations)) {
      for (const rawCitation of record.citations) {
        if (typeof rawCitation !== "object" || rawCitation === null) continue;
        const citation = rawCitation as Record<string, unknown>;
        const kind = typeof citation.kind === "string" ? citation.kind.trim() : "";
        const sourceId =
          typeof citation.sourceId === "string" ? citation.sourceId.trim() : "";
        const label = typeof citation.label === "string" ? citation.label.trim() : "";
        if (!kind || !sourceId || !label) continue;
        citations.push({ kind, sourceId, label });
        if (citations.length === 8) break;
      }
    }

    valid.push({ id, prompt: promptText, keyPoints, modelAnswer, citations });
    if (valid.length === 2) break;
  }
  return valid;
}

function sanitizeAttempts(value: unknown): StudyExplainBackAttemptView[] {
  if (!Array.isArray(value)) return [];
  const attempts: StudyExplainBackAttemptView[] = [];
  for (const raw of value) {
    if (typeof raw !== "object" || raw === null) continue;
    const record = raw as Record<string, unknown>;
    const id = typeof record.id === "string" ? record.id.trim() : "";
    const promptId = typeof record.promptId === "string" ? record.promptId.trim() : "";
    if (!id || !promptId) continue;
    const checkedKeyPointIndexes = Array.isArray(record.checkedKeyPointIndexes)
      ? record.checkedKeyPointIndexes.filter(
          (index): index is number => typeof index === "number",
        )
      : [];
    attempts.push({
      id,
      promptId,
      explanation: typeof record.explanation === "string" ? record.explanation : "",
      checkedKeyPointIndexes,
      checkedCount:
        typeof record.checkedCount === "number"
          ? record.checkedCount
          : checkedKeyPointIndexes.length,
      keyPointCount: typeof record.keyPointCount === "number" ? record.keyPointCount : 0,
      createdAt: typeof record.createdAt === "string" ? record.createdAt : "",
    });
  }
  return attempts;
}

function sortNewestFirst(
  attempts: StudyExplainBackAttemptView[],
): StudyExplainBackAttemptView[] {
  return [...attempts].sort((left, right) => {
    const leftTime = Date.parse(left.createdAt);
    const rightTime = Date.parse(right.createdAt);
    const leftValue = Number.isNaN(leftTime) ? 0 : leftTime;
    const rightValue = Number.isNaN(rightTime) ? 0 : rightTime;
    if (leftValue !== rightValue) return rightValue - leftValue;
    return right.id.localeCompare(left.id);
  });
}

function clipTitleUtf16(text: string): string {
  if (text.length <= 200) return text;
  let limit = 199;
  const lastCode = text.charCodeAt(limit - 1);
  if (lastCode >= 0xd800 && lastCode <= 0xdbff) {
    limit -= 1;
  }
  return `${text.slice(0, limit)}…`;
}

export function StudyExplainBack({
  workspaceId,
  lessonId,
  lessonNumber,
  prompts,
  onSaved,
}: {
  workspaceId: string;
  lessonId: string;
  lessonNumber: number;
  prompts?: StudyExplainBackPromptView[] | null;
  onSaved?: () => void;
}) {
  const validPrompts = sanitizePrompts(prompts);
  const hasValidPrompts = validPrompts.length > 0;
  const [attemptsByPrompt, setAttemptsByPrompt] = useState<
    Record<string, StudyExplainBackAttemptView[]>
  >({});
  const [historyLoading, setHistoryLoading] = useState(false);
  const [historyError, setHistoryError] = useState<string | null>(null);
  const historyRequestRef = useRef(0);
  const promptIdsRef = useRef<string[]>([]);

  useEffect(() => {
    promptIdsRef.current = sanitizePrompts(prompts).map((item) => item.id);
  }, [prompts]);

  const mergeAttempts = useCallback(
    (list: StudyExplainBackAttemptView[], promptIds: string[]) => {
      setAttemptsByPrompt((current) => {
        const next: Record<string, StudyExplainBackAttemptView[]> = {};
        for (const promptId of promptIds) {
          const byId = new Map<string, StudyExplainBackAttemptView>();
          for (const attempt of current[promptId] ?? []) {
            byId.set(attempt.id, attempt);
          }
          for (const attempt of list) {
            if (attempt.promptId === promptId && !byId.has(attempt.id)) {
              byId.set(attempt.id, attempt);
            }
          }
          next[promptId] = sortNewestFirst([...byId.values()]).slice(
            0,
            MaxAttemptsPerPrompt,
          );
        }
        return next;
      });
    },
    [],
  );

  const loadHistory = useCallback(
    async (targetLessonId: string) => {
      const requestId = ++historyRequestRef.current;
      setHistoryLoading(true);
      setHistoryError(null);
      try {
        const response = await apiFetch<unknown>(
          `/api/v1/study-lessons/${encodeURIComponent(targetLessonId)}/explain-back-attempts`,
        );
        if (requestId !== historyRequestRef.current) return;
        mergeAttempts(sanitizeAttempts(response), promptIdsRef.current);
      } catch {
        if (requestId !== historyRequestRef.current) return;
        setHistoryError("Couldn't load past attempts.");
      } finally {
        if (requestId === historyRequestRef.current) {
          setHistoryLoading(false);
        }
      }
    },
    [mergeAttempts],
  );

  useEffect(() => {
    if (!hasValidPrompts) return;
    // eslint-disable-next-line react-hooks/set-state-in-effect -- reset history when the lesson changes.
    setAttemptsByPrompt({});
    setHistoryError(null);
    void loadHistory(lessonId);
    return () => {
      historyRequestRef.current += 1;
    };
  }, [lessonId, hasValidPrompts, loadHistory]);

  const handleAttemptSaved = useCallback((attempt: StudyExplainBackAttemptView) => {
    setAttemptsByPrompt((current) => {
      const existing = current[attempt.promptId] ?? [];
      const next = [attempt, ...existing.filter((row) => row.id !== attempt.id)].slice(
        0,
        MaxAttemptsPerPrompt,
      );
      return { ...current, [attempt.promptId]: next };
    });
  }, []);

  if (validPrompts.length === 0) return null;

  return (
    <section aria-label="Explain it back" className="flex flex-col gap-3">
      <p className="text-sm font-semibold text-text-primary">Explain it back</p>
      <p className="max-w-prose text-sm leading-relaxed text-text-secondary">
        Write 2 to 3 sentences from memory, then reveal the key points and compare your answer.
      </p>
      {validPrompts.map((prompt, index) => (
        <ExplainBackPrompt
          key={`${lessonId}-${prompt.id}-${index}`}
          workspaceId={workspaceId}
          lessonId={lessonId}
          lessonNumber={lessonNumber}
          prompt={prompt}
          index={index + 1}
          attempts={attemptsByPrompt[prompt.id] ?? []}
          onAttemptSaved={handleAttemptSaved}
          onSaved={onSaved}
        />
      ))}
      {historyLoading && (
        <p role="status" className="max-w-prose text-sm text-text-secondary">
          Loading past attempts…
        </p>
      )}
      {historyError && (
        <div className="flex flex-col items-start gap-2 rounded-field border border-danger/30 bg-danger/5 px-3 py-2 text-sm text-danger">
          <p role="alert">Couldn&apos;t load past attempts.</p>
          <Button
            type="button"
            variant="outline"
            size="sm"
            className="min-h-11"
            aria-label={`Retry loading past attempts for Lesson ${lessonNumber}`}
            onClick={() => void loadHistory(lessonId)}
          >
            Retry
          </Button>
        </div>
      )}
    </section>
  );
}

function ExplainBackPrompt({
  workspaceId,
  lessonId,
  lessonNumber,
  prompt,
  index,
  attempts,
  onAttemptSaved,
  onSaved,
}: {
  workspaceId: string;
  lessonId: string;
  lessonNumber: number;
  prompt: StudyExplainBackPromptView;
  index: number;
  attempts: StudyExplainBackAttemptView[];
  onAttemptSaved: (attempt: StudyExplainBackAttemptView) => void;
  onSaved?: () => void;
}) {
  const answerId = useId();
  const revealId = useId();
  const checkboxBase = useId();
  const [answer, setAnswer] = useState("");
  const [revealed, setRevealed] = useState(false);
  const [checked, setChecked] = useState<Record<number, boolean>>({});
  const [saved, setSaved] = useState(false);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [savedAnswer, setSavedAnswer] = useState<string | null>(null);
  const [attemptSaving, setAttemptSaving] = useState(false);
  const [attemptSaved, setAttemptSaved] = useState(false);
  const [attemptError, setAttemptError] = useState<string | null>(null);
  const [lastSavedPair, setLastSavedPair] = useState<string | null>(null);
  const [historyOpen, setHistoryOpen] = useState(false);
  const saveEpochRef = useRef(0);
  const mountedRef = useRef(true);

  useEffect(() => {
    mountedRef.current = true;
    return () => {
      mountedRef.current = false;
    };
  }, []);

  const trimmed = answer.trim();
  const checkedKeyPointIndexes = prompt.keyPoints
    .map((_, keyPointIndex) => keyPointIndex)
    .filter((keyPointIndex) => checked[keyPointIndex] === true);
  const checkedCount = checkedKeyPointIndexes.length;
  const attemptPair = `${trimmed}\u0000${checkedKeyPointIndexes.join(",")}`;
  const attemptDisabled =
    trimmed.length === 0 || attemptSaving || lastSavedPair === attemptPair;

  const handleAnswerChange = (value: string) => {
    setAnswer(value);
    setError(null);
    setAttemptError(null);
    setAttemptSaved(false);
    const nextTrimmed = value.trim();
    if (savedAnswer !== null && nextTrimmed !== savedAnswer) {
      setSaved(false);
      setSavedAnswer(null);
    }
  };

  const save = async () => {
    const trimmedAnswer = answer.trim();
    if (trimmedAnswer.length === 0 || saving || savedAnswer === trimmedAnswer) return;
    const epoch = ++saveEpochRef.current;
    setSaving(true);
    setError(null);
    try {
      await apiFetch<StudyLearningRecordView>(
        `/api/v1/study-workspaces/${encodeURIComponent(workspaceId)}/learning-records`,
        {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({
            title: clipTitleUtf16(
              `Explain it back: ${stripInlineCodeDelimiters(prompt.prompt)}`,
            ),
            bodyMarkdown: trimmedAnswer,
          }),
        },
      );
      if (!mountedRef.current || epoch !== saveEpochRef.current) return;
      setSaved(true);
      setSavedAnswer(trimmedAnswer);
      onSaved?.();
    } catch (caught) {
      if (!mountedRef.current || epoch !== saveEpochRef.current) return;
      setError(userMessage(caught, "Couldn't save the learning record. Try again."));
    } finally {
      if (mountedRef.current && epoch === saveEpochRef.current) {
        setSaving(false);
      }
    }
  };

  const saveAttempt = async () => {
    const trimmedExplanation = answer.trim();
    const pair = attemptPair;
    if (trimmedExplanation.length === 0 || attemptSaving || lastSavedPair === pair) return;
    setAttemptSaving(true);
    setAttemptError(null);
    try {
      const attempt = await apiFetch<StudyExplainBackAttemptView>(
        `/api/v1/study-lessons/${encodeURIComponent(lessonId)}/explain-back-attempts`,
        {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({
            promptId: prompt.id,
            explanation: trimmedExplanation,
            checkedKeyPointIndexes,
          }),
        },
      );
      if (!mountedRef.current) return;
      setLastSavedPair(pair);
      setAttemptSaved(true);
      onAttemptSaved(attempt);
    } catch (caught) {
      if (!mountedRef.current) return;
      setAttemptError(userMessage(caught, "Couldn't save your attempt. Try again."));
    } finally {
      if (mountedRef.current) {
        setAttemptSaving(false);
      }
    }
  };

  return (
    <div className="flex flex-col gap-2 rounded-none border-0 bg-transparent p-0 sm:rounded-tile sm:border sm:border-border sm:bg-background/50 sm:p-3">
      <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
        {`Prompt ${index}`}
      </p>
      <p className="text-sm text-text-primary">{renderInlineCode(prompt.prompt)}</p>
      <label htmlFor={answerId} className="text-xs font-medium text-text-secondary">
        Your explanation
      </label>
      <textarea
        id={answerId}
        value={answer}
        onChange={(event) => handleAnswerChange(event.target.value)}
        maxLength={2000}
        rows={3}
        aria-label={`Your explanation for Lesson ${lessonNumber}, prompt ${index}`}
        className="field-textarea"
      />
      <div className="flex flex-col gap-2 sm:flex-row sm:flex-wrap sm:items-center">
        <Button
          type="button"
          variant="outline"
          size="sm"
          className="min-h-11"
          aria-expanded={revealed}
          aria-controls={revealId}
          aria-label={
            revealed
              ? `Hide key points for Lesson ${lessonNumber}, prompt ${index}`
              : `Reveal key points for Lesson ${lessonNumber}, prompt ${index}`
          }
          onClick={() => setRevealed((current) => !current)}
        >
          {revealed ? "Hide key points" : "Reveal key points"}
        </Button>
        <Button
          type="button"
          className="min-h-11"
          disabled={trimmed.length === 0 || saving || savedAnswer === trimmed}
          aria-label={`Save as learning record for Lesson ${lessonNumber}, prompt ${index}`}
          onClick={() => void save()}
        >
          {saving
            ? "Saving…"
            : saved
              ? "Saved as learning record"
              : "Save as learning record"}
        </Button>
      </div>
      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}
      {saved && (
        <p role="status" className="text-sm text-success">
          Saved as learning record.
        </p>
      )}
      {revealed && (
        <div id={revealId} className="flex flex-col gap-3">
          <section
            aria-label={`Key points for Lesson ${lessonNumber}, prompt ${index}`}
            className="flex flex-col gap-1.5"
          >
            <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
              Key points
            </p>
            {prompt.keyPoints.map((keyPoint, keyPointIndex) => {
              const checkboxId = `${checkboxBase}-${keyPointIndex}`;
              return (
                <label
                  key={checkboxId}
                  htmlFor={checkboxId}
                  className="inline-flex min-h-11 min-w-11 cursor-pointer items-center gap-2 self-start text-sm text-text-primary"
                >
                  <input
                    id={checkboxId}
                    type="checkbox"
                    className="size-4 shrink-0 accent-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary"
                    checked={checked[keyPointIndex] === true}
                    onChange={(event) => {
                      setChecked((current) => ({
                        ...current,
                        [keyPointIndex]: event.target.checked,
                      }));
                      setAttemptError(null);
                      setAttemptSaved(false);
                    }}
                  />
                  <span>{renderInlineCode(keyPoint)}</span>
                </label>
              );
            })}
            <p className="text-xs text-text-muted">
              {`${checkedCount} of ${prompt.keyPoints.length} key points checked`}
            </p>
          </section>
          <section
            aria-label={`Reference answer for Lesson ${lessonNumber}, prompt ${index}`}
            className="flex flex-col gap-1.5"
          >
            <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
              Reference answer
            </p>
            <MarkdownView markdown={prompt.modelAnswer} />
          </section>
          {prompt.citations.length > 0 && (
            <div className="flex flex-col gap-1.5">
              <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
                Citations
              </p>
              <ul
                aria-label={`Citations for Lesson ${lessonNumber}, prompt ${index}`}
                className="list-inside list-disc text-sm text-text-secondary"
              >
                {prompt.citations.map((citation, citationIndex) => (
                  <li key={`${citation.sourceId}-${citationIndex}`}>{citation.label}</li>
                ))}
              </ul>
            </div>
          )}
        </div>
      )}
      {revealed && (
        <Button
          type="button"
          variant="outline"
          className="min-h-11"
          disabled={attemptDisabled}
          aria-label={`Save attempt for Lesson ${lessonNumber}, prompt ${index}`}
          onClick={() => void saveAttempt()}
        >
          {attemptSaving ? "Saving…" : "Save attempt"}
        </Button>
      )}
      {attemptError && (
        <p role="alert" className="text-sm text-danger">
          {attemptError}
        </p>
      )}
      {attemptSaved && (
        <p role="status" className="text-sm text-success">
          Attempt saved.
        </p>
      )}
      {attempts.length > 0 && (
        <div className="flex flex-col gap-2">
          <Button
            type="button"
            variant="outline"
            size="sm"
            className="min-h-11"
            aria-expanded={historyOpen}
            aria-label={`Past attempts (${attempts.length}) for Lesson ${lessonNumber}, prompt ${index}`}
            onClick={() => setHistoryOpen((current) => !current)}
          >
            {`Past attempts (${attempts.length})`}
          </Button>
          {historyOpen && (
            <div className="flex flex-col gap-2 rounded-field border border-border p-3">
              <ol
                aria-label={`Past attempts list for Lesson ${lessonNumber}, prompt ${index}`}
                className="flex flex-col gap-3"
              >
                {attempts.map((attempt) => (
                  <li key={attempt.id} className="flex flex-col gap-1 text-sm">
                    <p className="text-xs text-text-muted">
                      {formatManilaDate(attempt.createdAt)}
                    </p>
                    <p className="text-xs text-text-secondary">
                      {`${attempt.checkedCount} of ${attempt.keyPointCount} key points checked`}
                    </p>
                    <p className="whitespace-pre-wrap text-text-primary">
                      {attempt.explanation}
                    </p>
                  </li>
                ))}
              </ol>
              <p className="max-w-prose text-sm text-text-muted">
                Self-checked practice. This is not a mastery score.
              </p>
            </div>
          )}
        </div>
      )}
    </div>
  );
}
