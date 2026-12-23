import { ChevronRight } from "lucide-react";

import type { CareerProfileRubricStudy } from "@/lib/career-profiles/types";
import { explainRubricBand } from "@/lib/interviews/rubric-band";

export function RubricBandExplainer({
  rubric,
  dimensionKey,
  displayName,
  score,
}: {
  rubric: Pick<CareerProfileRubricStudy, "dimensions"> | null | undefined;
  dimensionKey: string;
  displayName: string;
  score: number | null | undefined;
}) {
  const { current, next } = explainRubricBand(rubric, dimensionKey, score);
  if (current === null && next === null) return null;

  return (
    <details className="group/rubric text-sm">
      <summary className="inline-flex min-h-11 cursor-pointer list-none items-center gap-1.5 text-sm font-medium text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background">
        <ChevronRight
          aria-hidden
          className="size-4 shrink-0 transition-transform group-open/rubric:rotate-90"
        />
        Rubric band guidance
        <span className="sr-only">{` for ${displayName}`}</span>
      </summary>
      <section
        aria-label={`Rubric guidance for ${displayName}`}
        className="flex flex-col gap-1 pt-1 text-sm leading-relaxed text-text-secondary"
      >
        {current !== null && <p>{`Band ${current.band}: ${current.description}`}</p>}
        {next !== null && <p>{`To reach band ${next.band}: ${next.description}`}</p>}
      </section>
    </details>
  );
}
