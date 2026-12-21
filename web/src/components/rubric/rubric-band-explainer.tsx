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
    <section
      aria-label={`Rubric guidance for ${displayName}`}
      className="flex flex-col gap-1 text-xs leading-relaxed text-text-secondary"
    >
      {current !== null && <p>{`Band ${current.band}: ${current.description}`}</p>}
      {next !== null && <p>{`To reach band ${next.band}: ${next.description}`}</p>}
    </section>
  );
}
