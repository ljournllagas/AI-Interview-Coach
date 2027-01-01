/**
 * The item a practice page opens on: the one that the URL names or the learner opened, else one
 * with an unsaved answer, else the first rated "Needs practice", else the first with no rating,
 * else the first.
 */
export function startItem<T extends { id: string }>(
  items: readonly T[],
  {
    openId,
    hasDraft,
    ratingOf,
  }: {
    openId: string | null;
    hasDraft: (id: string) => boolean;
    /** Null while the ratings load and after they failed to load. */
    ratingOf: ((id: string) => string | null | undefined) | null;
  },
): T | null {
  return (
    items.find((item) => item.id === openId) ??
    items.find((item) => hasDraft(item.id)) ??
    (ratingOf &&
      (items.find((item) => ratingOf(item.id) === "needs-practice") ??
        items.find((item) => !ratingOf(item.id)))) ??
    items[0] ??
    null
  );
}
