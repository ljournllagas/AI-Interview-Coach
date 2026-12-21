"use client";

import { useEffect, useId, useRef, useState } from "react";

import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/api/client";
import { userMessage } from "@/lib/api/errors";
import type { ReviewItemView, ReviewQuizQuestion } from "@/lib/review/types";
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

export function ReviewRecallCard({
  item,
  ariaSuffix,
}: {
  item: ReviewItemView;
  ariaSuffix: string;
  onItemChanged?: () => void;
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

  return null;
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
            aria-label={`Recall practice for ${title}`}
            className="flex flex-col gap-3 border-t border-border pt-3"
          >
            <fieldset className="flex flex-col gap-2">
              <legend className="text-sm font-medium text-text-primary">{content.prompt}</legend>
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
                    <span>{option}</span>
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
                  {`Correct answer: ${content.options[result.correctOptionIndex] ?? ""}`}
                </p>
                {explanation !== "" && (
                  <p className="text-sm leading-relaxed text-text-secondary">{explanation}</p>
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
