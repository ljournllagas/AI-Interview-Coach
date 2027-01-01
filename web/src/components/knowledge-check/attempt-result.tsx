"use client";

import Link from "next/link";
import { useEffect, useRef } from "react";

import { takeArrival } from "@/lib/arrival";
import { inlineCodeHeadingClassName, renderInlineCode } from "@/lib/glossary/inline-code";
import type { KnowledgeCheckAttemptView } from "@/lib/knowledge-check/types";

const heading = "font-heading text-lg font-semibold tracking-[-0.025em] text-text-primary";
const link = "font-medium text-primary underline-offset-4 hover:underline";

export function AttemptResult({ attempt }: { attempt: KnowledgeCheckAttemptView }) {
  const ref = useRef<HTMLHeadingElement>(null);
  const result = attempt.result!;

  useEffect(() => {
    if (takeArrival(`/certificates/attempts/${attempt.id}`)) ref.current?.focus();
  }, [attempt.id]);

  return (
    <div className="flex flex-col gap-8">
      <section className="flex flex-col gap-2">
        <h2
          ref={ref}
          tabIndex={-1}
          className={`${heading} rounded-sm outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]`}
        >
          Your result
        </h2>
        <p className="text-base text-text-primary">
          {`You got ${result.correctCount} of ${result.questionCount}. ${result.passed ? "You passed." : "You need 24 to pass."}`}
        </p>
      </section>
      <section className="flex flex-col gap-2">
        <h2 className={heading}>By competency</h2>
        <ul className="flex flex-col">
          {result.competencies.map((competency) => (
            <li key={competency.key} className="flex min-h-11 items-center break-words">
              <span className="min-w-0">
                {competency.inLatestProfile && competency.correct < competency.total ? (
                  <Link
                    href={`/career-profiles/${encodeURIComponent(attempt.careerProfileKey)}/competencies/${encodeURIComponent(competency.key)}`}
                    className={`tap-link ${link}`}
                  >
                    {competency.name}
                  </Link>
                ) : (
                  competency.name
                )}
                {`: ${competency.correct} of ${competency.total}`}
              </span>
            </li>
          ))}
        </ul>
      </section>
      {result.wrong.length > 0 && (
        <section className="flex flex-col gap-4">
          <h2 className={heading}>Questions you got wrong</h2>
          <ul className="flex flex-col gap-4">
            {result.wrong.map((item) => (
              <li key={item.questionId} className="flex flex-col gap-1 border-t border-border pt-4 break-words">
                <h3 className="text-base font-medium text-text-primary">
                  {renderInlineCode(item.text, inlineCodeHeadingClassName)}
                </h3>
                <p className="text-text-secondary">Your answer: {renderInlineCode(item.options[item.chosen]!)}</p>
                <p className="text-text-primary">Correct answer: {renderInlineCode(item.options[item.correct]!)}</p>
                <p className="text-text-secondary">{renderInlineCode(item.explanation)}</p>
                <p className="text-text-secondary">
                  Source:{" "}
                  <a href={item.source.url} target="_blank" rel="noreferrer" className={`tap-link ${link}`}>
                    {`${item.source.title}, ${item.source.publisher}`}
                  </a>
                </p>
              </li>
            ))}
          </ul>
        </section>
      )}
    </div>
  );
}
