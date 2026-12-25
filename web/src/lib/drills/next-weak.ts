import { formatManilaDate } from "@/lib/dates";

/**
 * What to practise after a rating: a weak item of the same competency, else any weak item, else
 * the next in list order. Items rated in this visit are never offered again.
 */
export function nextPractice<T extends { id: string; competencyKey: string }>(
  items: readonly T[],
  current: T,
  isWeak: (item: T) => boolean,
  rated: (item: T) => boolean,
): { item: T; weak: boolean } | null {
  const at = items.findIndex((item) => item.id === current.id);
  const open = [...items.slice(at + 1), ...items.slice(0, Math.max(at, 0))].filter(
    (item) => item.id !== current.id && !rated(item),
  );
  const weak =
    open.find((item) => item.competencyKey === current.competencyKey && isWeak(item)) ??
    open.find(isWeak);
  if (weak) return { item: weak, weak: true };
  return open.length > 0 ? { item: open[0], weak: false } : null;
}

/** "now", a date to show, or null when the server sent no usable next review time. */
export function reviewReturn(nextReviewAt: unknown, now: number = Date.now()): string | null {
  if (typeof nextReviewAt !== "string") return null;
  const at = Date.parse(nextReviewAt);
  if (Number.isNaN(at)) return null;
  return at <= now ? "now" : formatManilaDate(nextReviewAt);
}

export function returnSentence(returns: string | null): string {
  if (returns === null) return "";
  return returns === "now"
    ? "It's in Today's review now."
    : `Back in Today's review on ${returns}.`;
}
