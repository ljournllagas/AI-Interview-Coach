"use client";

import { useRef, useState } from "react";

import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/api/client";
import { userMessage } from "@/lib/api/errors";
import { renderInlineCode } from "@/lib/glossary/inline-code";
import type {
  StudyQuizAnswerResultView,
  StudyQuizAttemptView,
  StudyQuizQuestionView,
} from "@/lib/study/types";

import { QuizOptionRationales } from "./quiz-option-rationales";

function isValidOptionIndex(index: number, optionCount: number): boolean {
  return Number.isInteger(index) && index >= 0 && index < optionCount;
}

function missedQuestionIds(
  result: StudyQuizAttemptView,
  quiz: StudyQuizQuestionView[],
): string[] {
  const results = Array.isArray(result.results) ? result.results : [];
  const resultById = new Map(results.map((item) => [item.questionId, item]));
  const missedIds = Array.isArray(result.missedQuestionIds)
    ? result.missedQuestionIds
    : results.filter((item) => !item.correct).map((item) => item.questionId);
  const missed = new Set<string>(missedIds);
  for (const question of quiz) {
    const entry = resultById.get(question.id);
    if (!entry) {
      missed.add(question.id);
    } else if (
      entry.correct === true &&
      !isValidOptionIndex(entry.selectedOptionIndex, question.options.length)
    ) {
      missed.add(question.id);
    }
  }
  return quiz.filter((question) => missed.has(question.id)).map((question) => question.id);
}

export function StudyQuiz({
  lessonId,
  quiz,
  onAttempt,
}: {
  lessonId: string;
  quiz: StudyQuizQuestionView[];
  onAttempt?: () => void;
}) {
  const [answers, setAnswers] = useState<Record<string, number>>({});
  const [checkedByQuestion, setCheckedByQuestion] = useState<
    Record<string, StudyQuizAnswerResultView>
  >({});
  const [result, setResult] = useState<StudyQuizAttemptView | null>(null);
  const [retryIds, setRetryIds] = useState<string[] | null>(null);
  const [checkingQuestionId, setCheckingQuestionId] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const checkEpochRef = useRef(0);

  if (quiz.length === 0) return null;

  const activeQuestions = retryIds
    ? quiz.filter((question) => retryIds.includes(question.id))
    : quiz;
  const resultByQuestion = new Map(
    (result?.results ?? []).map((item) => [item.questionId, item]),
  );
  const missedIds = result ? missedQuestionIds(result, quiz) : [];
  const retrying = retryIds !== null;

  const checkAnswer = async (question: StudyQuizQuestionView) => {
    const selectedOptionIndex = answers[question.id];
    if (
      selectedOptionIndex === undefined ||
      checkingQuestionId !== null ||
      submitting ||
      result !== null
    ) {
      return;
    }

    const epoch = ++checkEpochRef.current;
    setError(null);
    setCheckingQuestionId(question.id);
    try {
      const checked = await apiFetch<StudyQuizAnswerResultView>(
        `/api/v1/study-lessons/${lessonId}/quiz-checks`,
        {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ questionId: question.id, selectedOptionIndex }),
        },
      );
      if (epoch !== checkEpochRef.current) return;
      setCheckedByQuestion((current) => ({ ...current, [question.id]: checked }));
    } catch (caught) {
      if (epoch !== checkEpochRef.current) return;
      setError(userMessage(caught, "Couldn't check the answer. Try again."));
    } finally {
      if (epoch === checkEpochRef.current) {
        setCheckingQuestionId(null);
      }
    }
  };

  const submit = async () => {
    if (submitting || checkingQuestionId !== null) return;
    if (activeQuestions.some((question) => answers[question.id] === undefined)) {
      setError("Choose an answer for every question.");
      return;
    }

    checkEpochRef.current += 1;
    setCheckingQuestionId(null);
    setError(null);
    setSubmitting(true);
    try {
      const attempt = await apiFetch<StudyQuizAttemptView>(
        `/api/v1/study-lessons/${lessonId}/quiz-attempts`,
        {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({
            answers: quiz.map((question) => ({
              questionId: question.id,
              selectedOptionIndex: answers[question.id],
            })),
          }),
        },
      );
      checkEpochRef.current += 1;
      setResult(attempt);
      setRetryIds(null);
      setCheckedByQuestion({});
      onAttempt?.();
    } catch (caught) {
      setError(userMessage(caught, "Couldn't check the quiz. Try again."));
    } finally {
      setSubmitting(false);
    }
  };

  const retryMissed = () => {
    if (!result) return;
    const ids = missedQuestionIds(result, quiz);
    if (ids.length === 0) return;

    const preserved: Record<string, number> = {};
    for (const question of quiz) {
      if (ids.includes(question.id)) continue;
      const entry = resultByQuestion.get(question.id);
      if (
        entry &&
        entry.correct === true &&
        isValidOptionIndex(entry.selectedOptionIndex, question.options.length)
      ) {
        preserved[question.id] = entry.selectedOptionIndex;
      }
    }

    checkEpochRef.current += 1;
    setCheckingQuestionId(null);
    setAnswers(preserved);
    setCheckedByQuestion({});
    setResult(null);
    setRetryIds(ids);
    setError(null);
  };

  const reset = () => {
    checkEpochRef.current += 1;
    setCheckingQuestionId(null);
    setResult(null);
    setRetryIds(null);
    setAnswers({});
    setCheckedByQuestion({});
    setError(null);
  };

  return (
    <div className="flex flex-col gap-3">
      <p className="text-sm font-semibold text-text-primary">Retrieval quiz</p>
      {error && (
        <p
          role="alert"
          className="rounded-field border border-danger/30 bg-danger/5 px-3 py-2 text-sm text-danger"
        >
          {error}
        </p>
      )}
      {result && (
        <p role="status" className="text-sm font-medium text-text-primary">
          {`Score: ${result.correctCount} of ${result.totalCount}`}
        </p>
      )}
      {retrying && (
        <p role="status" className="text-sm text-text-secondary">
          {`Retrying ${retryIds.length} missed question${retryIds.length === 1 ? "" : "s"}. Correct answers are kept.`}
        </p>
      )}
      <ol className="flex flex-col gap-4">
        {activeQuestions.map((question, index) => {
          const feedback = result
            ? resultByQuestion.get(question.id)
            : checkedByQuestion[question.id];
          const groupName = `quiz-${lessonId}-${question.id}`;
          const checking = checkingQuestionId === question.id;
          const locked =
            submitting ||
            result !== null ||
            checking ||
            checkedByQuestion[question.id] !== undefined;

          return (
            <li key={question.id} className="flex flex-col gap-2">
              <fieldset className="flex flex-col gap-1.5">
                <legend className="text-sm font-medium text-text-primary">
                  {index + 1}. {renderInlineCode(question.prompt)}
                </legend>
                {question.options.map((option, optionIndex) => (
                  <label
                    key={`${question.id}-${optionIndex}`}
                    className="flex min-h-11 cursor-pointer items-center gap-2 rounded-field border border-border px-3 py-1.5 text-sm text-text-secondary has-[:checked]:border-primary has-[:checked]:bg-primary-subtle"
                  >
                    <input
                      type="radio"
                      name={groupName}
                      value={optionIndex}
                      checked={answers[question.id] === optionIndex}
                      disabled={locked}
                      onChange={() =>
                        setAnswers((current) => ({ ...current, [question.id]: optionIndex }))
                      }
                    />
                    <span>{renderInlineCode(option)}</span>
                  </label>
                ))}
              </fieldset>
              {!result && feedback === undefined && quiz.length > 1 && (
                <div>
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    aria-label={`Check answer for question ${index + 1}`}
                    disabled={
                      answers[question.id] === undefined ||
                      checkingQuestionId !== null ||
                      submitting
                    }
                    aria-busy={checking || undefined}
                    onClick={() => void checkAnswer(question)}
                  >
                    {checking ? "Checking." : "Check answer"}
                  </Button>
                </div>
              )}
              {feedback && (
                <div
                  role={result ? undefined : "status"}
                  className={
                    feedback.correct
                      ? "rounded-field border border-primary/30 bg-primary-subtle px-3 py-2 text-sm text-text-primary"
                      : "rounded-field border border-danger/30 bg-danger/5 px-3 py-2 text-sm text-danger"
                  }
                >
                  <p className="font-medium">{feedback.correct ? "Correct" : "Incorrect"}</p>
                  {!feedback.correct && (
                    <p className="text-text-secondary">
                      Correct answer:{" "}
                      {renderInlineCode(question.options[feedback.correctOptionIndex] ?? "")}
                    </p>
                  )}
                  {!feedback.correct && (
                    <QuizOptionRationales
                      selected={feedback.selectedOptionExplanation}
                      correct={feedback.correctOptionExplanation}
                    />
                  )}
                  <p className="text-text-secondary">{renderInlineCode(feedback.explanation)}</p>
                </div>
              )}
            </li>
          );
        })}
      </ol>
      <div className="flex flex-wrap items-center gap-2">
        {result ? (
          <>
            {missedIds.length > 0 && (
              <Button type="button" variant="outline" size="sm" onClick={retryMissed}>
                Retry missed only
              </Button>
            )}
            <Button type="button" variant="outline" size="sm" onClick={reset}>
              Try quiz again
            </Button>
          </>
        ) : (
          <>
            <Button
              type="button"
              size="sm"
              disabled={submitting || checkingQuestionId !== null}
              aria-busy={submitting || undefined}
              onClick={() => void submit()}
            >
              {submitting ? "Checking." : "Finish quiz"}
            </Button>
            {retrying && (
              <Button type="button" variant="outline" size="sm" onClick={reset}>
                Try quiz again
              </Button>
            )}
          </>
        )}
      </div>
    </div>
  );
}
