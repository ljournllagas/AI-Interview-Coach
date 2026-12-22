"use client";

import type { AnswerCoachEvaluation } from "@/lib/answer-coach/types";
import { formatManilaDate } from "@/lib/dates";

const strongerAnswerPattern = /[\p{L}\p{N}]/u;

export function AnswerCoachFeedback({ evaluation }: { evaluation: AnswerCoachEvaluation }) {
  const { feedback } = evaluation;
  const showStrongerAnswer = strongerAnswerPattern.test(feedback.improvedAnswer);

  return (
    <section
      aria-label="AI answer feedback"
      className="flex min-w-0 flex-col gap-4 rounded-tile border border-border bg-background/50 p-4"
    >
      <div className="flex flex-col gap-1">
        <h4 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
          AI feedback
        </h4>
        <p className="text-xs text-text-muted">
          Evaluated {formatManilaDate(evaluation.evaluatedAt)}
        </p>
      </div>

      <section aria-label="Evaluated answer" className="flex flex-col gap-1.5">
        <h4 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
          Evaluated answer
        </h4>
        <p className="whitespace-pre-wrap text-sm leading-relaxed text-text-secondary">
          {evaluation.answer}
        </p>
      </section>

      <section aria-label="Dimension scores" className="flex flex-col gap-2">
        <h4 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
          Dimension scores
        </h4>
        <ul className="flex flex-col gap-2">
          {feedback.dimensions.map((dimension) => (
            <li
              key={dimension.key}
              className="flex flex-col gap-1 rounded-field border border-border bg-surface p-3"
            >
              <div className="flex flex-wrap items-baseline justify-between gap-2">
                <span className="text-sm font-medium text-text-primary">
                  {dimension.displayName}
                </span>
                <span className="text-xs font-medium text-text-secondary">
                  {dimension.score === null
                    ? "Score: Not assessed"
                    : `Score: ${dimension.score.toFixed(1)}`}
                </span>
              </div>
              {dimension.evidence.trim().length > 0 && (
                <p className="text-sm leading-relaxed text-text-secondary">{dimension.evidence}</p>
              )}
            </li>
          ))}
        </ul>
      </section>

      {feedback.strengths.length > 0 && (
        <section aria-label="What worked" className="flex flex-col gap-1.5">
          <h4 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
            What worked
          </h4>
          <ul className="flex list-disc flex-col gap-1 pl-5 text-sm leading-relaxed text-text-secondary">
            {feedback.strengths.map((strength, index) => (
              <li key={index}>{strength}</li>
            ))}
          </ul>
        </section>
      )}

      {feedback.weaknesses.length > 0 && (
        <section aria-label="What to improve" className="flex flex-col gap-1.5">
          <h4 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
            What to improve
          </h4>
          <ul className="flex list-disc flex-col gap-1 pl-5 text-sm leading-relaxed text-text-secondary">
            {feedback.weaknesses.map((weakness, index) => (
              <li key={index}>{weakness}</li>
            ))}
          </ul>
        </section>
      )}

      {showStrongerAnswer && (
        <section aria-label="Stronger answer" className="flex flex-col gap-1.5">
          <h4 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
            Stronger answer
          </h4>
          <p className="whitespace-pre-wrap text-sm leading-relaxed text-text-secondary">
            {feedback.improvedAnswer}
          </p>
        </section>
      )}
    </section>
  );
}
