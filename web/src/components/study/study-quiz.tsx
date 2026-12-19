"use client";

import { useState } from "react";

import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/api/client";
import { userMessage } from "@/lib/api/errors";
import type {
  StudyQuizAttemptView,
  StudyQuizQuestionView,
} from "@/lib/study/types";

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
  const [result, setResult] = useState<StudyQuizAttemptView | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  if (quiz.length === 0) return null;

  const resultByQuestion = new Map(
    (result?.results ?? []).map((item) => [item.questionId, item]),
  );

  const submit = async () => {
    if (submitting) return;
    if (quiz.some((question) => answers[question.id] === undefined)) {
      setError("Choose an answer for every question.");
      return;
    }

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
      setResult(attempt);
      onAttempt?.();
    } catch (caught) {
      setError(userMessage(caught, "Couldn't check the quiz. Try again."));
    } finally {
      setSubmitting(false);
    }
  };

  const retry = () => {
    setResult(null);
    setAnswers({});
    setError(null);
  };

  return (
    <div className="flex flex-col gap-3">
      <h4 className="text-sm font-semibold text-text-primary">Retrieval quiz</h4>
      {error && (
        <p
          role="alert"
          className="rounded-field border border-danger/30 bg-danger/5 px-3 py-2 text-sm text-danger"
        >
          {error}
        </p>
      )}
      {result && (
        <p className="text-sm font-medium text-text-primary">
          {`Score: ${result.correctCount} of ${result.totalCount}`}
        </p>
      )}
      <ol className="flex flex-col gap-4">
        {quiz.map((question, index) => {
          const feedback = resultByQuestion.get(question.id);
          const groupName = `quiz-${lessonId}-${question.id}`;

          return (
            <li key={question.id} className="flex flex-col gap-2">
              <fieldset className="flex flex-col gap-1.5">
                <legend className="text-sm font-medium text-text-primary">
                  {`${index + 1}. ${question.prompt}`}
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
                      disabled={submitting || result !== null}
                      onChange={() =>
                        setAnswers((current) => ({ ...current, [question.id]: optionIndex }))
                      }
                    />
                    <span>{option}</span>
                  </label>
                ))}
              </fieldset>
              {feedback && (
                <div
                  className={
                    feedback.correct
                      ? "rounded-field border border-primary/30 bg-primary-subtle px-3 py-2 text-sm text-text-primary"
                      : "rounded-field border border-danger/30 bg-danger/5 px-3 py-2 text-sm text-danger"
                  }
                >
                  <p className="font-medium">{feedback.correct ? "Correct" : "Incorrect"}</p>
                  {!feedback.correct && (
                    <p className="text-text-secondary">
                      {`Correct answer: ${question.options[feedback.correctOptionIndex] ?? ""}`}
                    </p>
                  )}
                  <p className="text-text-secondary">{feedback.explanation}</p>
                </div>
              )}
            </li>
          );
        })}
      </ol>
      {result ? (
        <div>
          <Button type="button" variant="outline" size="sm" onClick={retry}>
            Try quiz again
          </Button>
        </div>
      ) : (
        <div>
          <Button
            type="button"
            size="sm"
            disabled={submitting}
            aria-busy={submitting || undefined}
            onClick={() => void submit()}
          >
            {submitting ? "Checking." : "Check answers"}
          </Button>
        </div>
      )}
    </div>
  );
}
