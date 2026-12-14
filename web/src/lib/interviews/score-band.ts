export type ScoreBand = { label: string; tone: "success" | "warning" | "danger" };

/** The one score-to-words vocabulary shared by reports and summary surfaces. */
export function scoreBand(score: number): ScoreBand {
  if (score >= 7.5) return { label: "Strong performance", tone: "success" };
  if (score >= 5.5) return { label: "Solid, with room to grow", tone: "warning" };

  return { label: "Needs focused practice", tone: "danger" };
}
