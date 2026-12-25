import { describe, expect, it } from "vitest";

import { nextPractice, returnSentence, reviewReturn } from "./next-weak";

const items = [
  { id: "a", competencyKey: "x" },
  { id: "b", competencyKey: "y" },
  { id: "c", competencyKey: "x" },
  { id: "d", competencyKey: "y" },
];

function pick(weakIds: string[], ratedIds: string[], currentId = "a") {
  const next = nextPractice(
    items,
    items.find((item) => item.id === currentId)!,
    (item) => weakIds.includes(item.id),
    (item) => ratedIds.includes(item.id),
  );
  return next && `${next.item.id}${next.weak ? " weak" : ""}`;
}

describe("nextPractice", () => {
  it("prefers a weak item of the same competency, then any weak item, then list order", () => {
    expect(pick(["b", "c"], [])).toBe("c weak");
    expect(pick(["d"], [])).toBe("d weak");
    expect(pick([], [])).toBe("b");
    expect(pick([], [], "d")).toBe("a");
  });

  it("never offers an item already rated in this visit", () => {
    expect(pick(["b", "c"], ["c"])).toBe("b weak");
    expect(pick([], ["b"])).toBe("c");
    expect(pick(["b", "c", "d"], ["b", "c", "d"])).toBeNull();
  });
});

describe("reviewReturn", () => {
  const now = Date.parse("2026-12-25T00:00:00Z");

  it("tells a due item from a future one and ignores unusable values", () => {
    expect(reviewReturn("2026-12-24T00:00:00Z", now)).toBe("now");
    expect(reviewReturn("2026-12-28T00:00:00Z", now)).toBe("Dec 28, 2026");
    expect(reviewReturn(null, now)).toBeNull();
    expect(reviewReturn("soon", now)).toBeNull();
    expect(returnSentence(null)).toBe("");
  });
});
