import { expect, it } from "vitest";

import { startItem } from "./start-item";

const items = ["a", "b", "c", "d"].map((id) => ({ id }));
const ratings: Record<string, string> = { a: "solid", b: "strong", d: "needs-practice" };
const pick = (options: Partial<Parameters<typeof startItem>[1]> = {}) =>
  startItem(items, {
    openId: null,
    hasDraft: () => false,
    ratingOf: (id) => ratings[id],
    ...options,
  })?.id;

it("R34 R35 picks the open item, a draft, a weak item, an unrated item, then the first", () => {
  expect(pick({ openId: "b", hasDraft: (id) => id === "c" })).toBe("b");
  expect(pick({ openId: "hidden", hasDraft: (id) => id === "b" })).toBe("b");
  expect(pick()).toBe("d");
  expect(pick({ ratingOf: (id) => (id === "d" ? "solid" : ratings[id]) })).toBe("c");
  expect(pick({ ratingOf: () => "solid" })).toBe("a");
  // Without ratings (still loading, or failed) the two rating steps drop out.
  expect(pick({ ratingOf: null })).toBe("a");
  expect(startItem([], { openId: "a", hasDraft: () => true, ratingOf: null })).toBeNull();
});
