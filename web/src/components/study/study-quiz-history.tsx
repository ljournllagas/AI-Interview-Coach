"use client";

import { useCallback, useEffect, useRef, useState } from "react";

import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/api/client";
import { formatManilaDate } from "@/lib/dates";
import { renderInlineCode } from "@/lib/glossary/inline-code";
import type {
  StudyQuizAttemptView,
  StudyQuizQuestionView,
} from "@/lib/study/types";

import { QuizOptionRationales } from "./quiz-option-rationales";

function optionText(question: StudyQuizQuestionView | undefined, index: number): string {
  return question?.options[index] ?? `Option ${index + 1}`;
}

export function StudyQuizHistory({
  lessonId,
  quiz,
  attemptCount,
}: {
  lessonId: string;
  quiz: StudyQuizQuestionView[];
  attemptCount: number;
}) {
  const [open, setOpen] = useState(false);
  const [attempts, setAttempts] = useState<StudyQuizAttemptView[] | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const requestIdRef = useRef(0);

  const load = useCallback(async () => {
    const requestId = ++requestIdRef.current;
    setLoading(true);
    setError(null);
    try {
      const list = await apiFetch<StudyQuizAttemptView[]>(
        `/api/v1/study-lessons/${lessonId}/quiz-attempts`,
      );
      if (requestId !== requestIdRef.current) return;
      setAttempts(Array.isArray(list) ? list : []);
    } catch {
      if (requestId !== requestIdRef.current) return;
      setError("Couldn't load attempt history. Try again.");
    } finally {
      if (requestId === requestIdRef.current) {
        setLoading(false);
      }
    }
  }, [lessonId]);

  useEffect(
    () => () => {
      requestIdRef.current += 1;
    },
    [],
  );

  const previousCountRef = useRef(attemptCount);
  useEffect(() => {
    if (previousCountRef.current === attemptCount) return;
    previousCountRef.current = attemptCount;
    if (!open) return;
    // eslint-disable-next-line react-hooks/set-state-in-effect -- refetch when a new attempt count arrives while open.
    void load();
  }, [attemptCount, open, load]);

  const toggle = () => {
    if (open) {
      requestIdRef.current += 1;
      setOpen(false);
      setLoading(false);
      return;
    }
    setOpen(true);
    void load();
  };

  const quizById = new Map(quiz.map((question) => [question.id, question]));
  const regionId = `attempt-history-${lessonId}`;

  return (
    <div className="flex flex-col gap-2">
      <div>
        <Button
          type="button"
          variant="outline"
          size="sm"
          className="min-h-11"
          aria-expanded={open}
          aria-controls={regionId}
          onClick={toggle}
        >
          {open ? "Hide attempt history" : `Show attempt history (${attemptCount})`}
        </Button>
      </div>
      <div id={regionId} hidden={!open} className="flex flex-col gap-2">
        {loading && (
          <p role="status" className="text-sm text-text-secondary">
            Loading attempt history.
          </p>
        )}
        {error && (
          <div className="flex flex-col items-start gap-2 rounded-field border border-danger/30 bg-danger/5 px-3 py-2 text-sm text-danger">
            <p role="alert">{error}</p>
            <Button
              type="button"
              variant="outline"
              size="sm"
              aria-label="Try again loading attempt history"
              onClick={() => void load()}
            >
              Try again
            </Button>
          </div>
        )}
        {attempts && attempts.length > 0 && (
          <ol className="flex flex-col gap-3">
            {attempts.map((attempt, index) => {
              const results = Array.isArray(attempt.results) ? attempt.results : [];
              return (
                <li
                  key={attempt.id}
                  className="flex flex-col gap-2 rounded-field border border-border p-3 text-sm"
                >
                  <p className="font-medium text-text-primary">
                    {`Attempt ${attempts.length - index}: ${attempt.correctCount}/${attempt.totalCount} · ${formatManilaDate(attempt.createdAt)}`}
                  </p>
                  {results.length === 0 ? (
                    <p className="text-text-secondary">
                      No answer detail is available for this attempt.
                    </p>
                  ) : (
                    <ul className="flex flex-col gap-2">
                      {results.map((entry, resultIndex) => {
                        const question = quizById.get(entry.questionId);
                        const prompt = (entry.questionId ?? "").trim()
                          ? (question?.prompt ?? `Question ${entry.questionId}`)
                          : "Question unavailable";
                        const explanation = (entry.explanation ?? "").trim();
                        return (
                          <li
                            key={`${attempt.id}-${entry.questionId}-${resultIndex}`}
                            className="flex flex-col gap-1"
                          >
                            <p className="font-medium text-text-primary">{renderInlineCode(prompt)}</p>
                            <p className={entry.correct ? "text-primary" : "text-danger"}>
                              {entry.correct ? "Correct" : "Incorrect"}
                            </p>
                            <p className="text-text-secondary">
                              Your answer:{" "}
                              {renderInlineCode(optionText(question, entry.selectedOptionIndex))}
                            </p>
                            <p className="text-text-secondary">
                              Correct answer:{" "}
                              {renderInlineCode(optionText(question, entry.correctOptionIndex))}
                            </p>
                            {!entry.correct && (
                              <QuizOptionRationales
                                selected={entry.selectedOptionExplanation}
                                correct={entry.correctOptionExplanation}
                              />
                            )}
                            {explanation && (
                              <p className="text-text-secondary">{renderInlineCode(explanation)}</p>
                            )}
                          </li>
                        );
                      })}
                    </ul>
                  )}
                </li>
              );
            })}
          </ol>
        )}
      </div>
    </div>
  );
}
