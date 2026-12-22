"use client";

import { useEffect, useId, useRef, useState } from "react";

import { MarkdownView } from "@/components/markdown/markdown-view";
import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/api/client";
import { userMessage } from "@/lib/api/errors";
import type {
  StudyCitation,
  StudyExplainBackPromptView,
  StudyLearningRecordView,
} from "@/lib/study/types";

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
  lessonNumber,
  prompts,
  onSaved,
}: {
  workspaceId: string;
  lessonNumber: number;
  prompts?: StudyExplainBackPromptView[] | null;
  onSaved?: () => void;
}) {
  const validPrompts = sanitizePrompts(prompts);
  if (validPrompts.length === 0) return null;

  return (
    <section aria-label="Explain it back" className="flex flex-col gap-3">
      <p className="text-sm font-semibold text-text-primary">Explain it back</p>
      <p className="text-xs leading-relaxed text-text-secondary">
        Write 2 to 3 sentences from memory, then reveal the key points and compare your answer.
      </p>
      {validPrompts.map((prompt, index) => (
        <ExplainBackPrompt
          key={`${prompt.id}-${index}`}
          workspaceId={workspaceId}
          lessonNumber={lessonNumber}
          prompt={prompt}
          index={index + 1}
          onSaved={onSaved}
        />
      ))}
    </section>
  );
}

function ExplainBackPrompt({
  workspaceId,
  lessonNumber,
  prompt,
  index,
  onSaved,
}: {
  workspaceId: string;
  lessonNumber: number;
  prompt: StudyExplainBackPromptView;
  index: number;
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
  const saveEpochRef = useRef(0);
  const mountedRef = useRef(true);

  useEffect(() => {
    mountedRef.current = true;
    return () => {
      mountedRef.current = false;
    };
  }, []);

  const trimmed = answer.trim();
  const checkedCount = prompt.keyPoints.filter(
    (_, keyPointIndex) => checked[keyPointIndex] === true,
  ).length;

  const handleAnswerChange = (value: string) => {
    setAnswer(value);
    setError(null);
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
            title: clipTitleUtf16(`Explain it back: ${prompt.prompt}`),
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

  return (
    <div className="flex flex-col gap-2 rounded-none border-0 bg-transparent p-0 sm:rounded-tile sm:border sm:border-border sm:bg-background/50 sm:p-3">
      <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
        {`Prompt ${index}`}
      </p>
      <p className="text-sm text-text-primary">{prompt.prompt}</p>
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
                    onChange={(event) =>
                      setChecked((current) => ({
                        ...current,
                        [keyPointIndex]: event.target.checked,
                      }))
                    }
                  />
                  <span>{keyPoint}</span>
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
      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}
      {saved && (
        <p role="status" className="text-xs text-success">
          Saved as learning record.
        </p>
      )}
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
  );
}
