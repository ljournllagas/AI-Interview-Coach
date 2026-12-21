import type { CareerProfileRubricStudy } from "@/lib/career-profiles/types";

export type RubricBandAnchor = { band: string; description: string };

export type RubricBandExplanation = {
  current: RubricBandAnchor | null;
  next: RubricBandAnchor | null;
};

const bandPattern = /^(\d+(?:\.\d+)?)-(\d+(?:\.\d+)?)$/;

export function explainRubricBand(
  rubric: Pick<CareerProfileRubricStudy, "dimensions"> | null | undefined,
  dimensionKey: string,
  score: number | null | undefined,
): RubricBandExplanation {
  const none: RubricBandExplanation = { current: null, next: null };
  if (!rubric || !Array.isArray(rubric.dimensions)) return none;
  if (typeof score !== "number" || !Number.isFinite(score) || score < 0 || score > 10) return none;

  const dimension = rubric.dimensions.find(
    (item) => item !== null && typeof item === "object" && item.key === dimensionKey,
  );
  if (!dimension || !Array.isArray(dimension.anchors)) return none;

  const parsed: Array<{ anchor: RubricBandAnchor; low: number; order: number }> = [];
  const seen = new Set<string>();
  dimension.anchors.forEach((item, order) => {
    if (item === null || typeof item !== "object") return;
    const band = typeof item.band === "string" ? item.band.trim() : "";
    const description = typeof item.description === "string" ? item.description.trim() : "";
    const match = bandPattern.exec(band);
    if (!match || description.length === 0) return;
    const low = Number(match[1]);
    const high = Number(match[2]);
    if (!Number.isFinite(low) || !Number.isFinite(high) || low > high) return;
    if (seen.has(band)) return;
    seen.add(band);
    parsed.push({ anchor: { band, description }, low, order });
  });

  if (parsed.length === 0) return none;
  parsed.sort((first, second) => first.low - second.low || first.order - second.order);

  let currentIndex = -1;
  for (let index = 0; index < parsed.length; index += 1) {
    if (parsed[index].low <= score) currentIndex = index;
  }

  if (currentIndex === -1) {
    return { current: null, next: parsed[0].anchor };
  }

  return {
    current: parsed[currentIndex].anchor,
    next: currentIndex + 1 < parsed.length ? parsed[currentIndex + 1].anchor : null,
  };
}
