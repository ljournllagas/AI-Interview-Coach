import { ChevronRight } from "lucide-react";

import { additionsRepeatStrongerAnswer, diffAnswer } from "@/lib/interviews/answer-diff";

export function AnswerDiffView({
  original,
  stronger,
  heading = "What the stronger answer adds",
  originalLabel = "Your answer",
  strongerLabel = "Stronger answer",
  onlyOriginalLabel = "Only in your answer",
}: {
  original: string | null | undefined;
  stronger: string | null | undefined;
  heading?: string;
  originalLabel?: string;
  strongerLabel?: string;
  onlyOriginalLabel?: string;
}) {
  const diff = diffAnswer(original, stronger);
  if (diff === null) return null;
  if (additionsRepeatStrongerAnswer(stronger, diff.additions)) return null;

  return (
    <section
      aria-label={heading}
      className="flex min-w-0 flex-col gap-2 rounded-tile border border-border bg-background/60 px-3 py-2.5"
    >
      <h4 className="font-heading text-sm font-semibold text-text-primary">{heading}</h4>
      {diff.additions.length > 0 && (
        <ul
          aria-label="Added points"
          className="flex flex-col gap-1 text-sm text-text-secondary"
        >
          {diff.additions.map((addition, index) => (
            <li key={`${index}-${addition}`} className="flex gap-2">
              <span
                aria-hidden
                className="mt-1.5 size-1.5 shrink-0 rounded-full bg-primary"
              />
              <span className="break-words text-pretty">{addition}</span>
            </li>
          ))}
        </ul>
      )}
      <details className="group/comparison text-sm">
        <summary className="inline-flex min-h-11 cursor-pointer list-none items-center gap-1.5 font-medium text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background">
          <ChevronRight
            aria-hidden
            className="size-4 shrink-0 transition-transform group-open/comparison:rotate-90"
          />
          Full comparison
        </summary>
        <ul aria-label="Answer changes" className="mt-2 flex flex-col gap-1 text-sm">
          {diff.parts.map((part, index) => {
            const key = `part-${index}`;
            if (part.kind === "same") {
              return (
                <li key={key} className="break-words whitespace-pre-wrap text-text-secondary">
                  {part.text}
                </li>
              );
            }
            if (part.kind === "added") {
              return (
                <li
                  key={key}
                  className="flex flex-wrap items-baseline gap-2 rounded-field border-l-2 border-success/30 bg-success/5 px-2 py-1"
                >
                  <span className="shrink-0 text-xs font-semibold tracking-[0.12em] text-success uppercase">
                    Added
                  </span>
                  <span className="min-w-0 break-words whitespace-pre-wrap text-text-primary">
                    {part.text}
                  </span>
                </li>
              );
            }
            if (part.kind === "removed") {
              return (
                <li
                  key={key}
                  className="flex flex-wrap items-baseline gap-2 rounded-field border-l-2 border-border bg-surface px-2 py-1"
                >
                  <span className="shrink-0 text-xs font-semibold tracking-[0.12em] text-text-secondary uppercase">
                    {onlyOriginalLabel}
                  </span>
                  <span className="min-w-0 break-words whitespace-pre-wrap text-text-secondary">
                    {part.text}
                  </span>
                </li>
              );
            }
            return (
              <li
                key={key}
                className="flex flex-col gap-1 rounded-field border-l-2 border-warning/30 bg-warning/5 px-2 py-1"
              >
                <span className="text-xs font-semibold tracking-[0.12em] text-warning uppercase">
                  Changed
                </span>
                <div className="flex flex-col gap-0.5">
                  <p>
                    <span className="font-semibold text-text-primary">{`${originalLabel}: `}</span>
                    <span className="break-words whitespace-pre-wrap text-text-secondary">
                      {part.before}
                    </span>
                  </p>
                  <p>
                    <span className="font-semibold text-text-primary">{`${strongerLabel}: `}</span>
                    <span className="break-words whitespace-pre-wrap text-text-primary">
                      {part.after}
                    </span>
                  </p>
                </div>
              </li>
            );
          })}
        </ul>
      </details>
    </section>
  );
}
