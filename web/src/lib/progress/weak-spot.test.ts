import { describe, expect, it } from "vitest";

import { selfRatedCounts, selfRatedPractice, weakestSpot, weakSpotHref } from "./weak-spot";

const row = (competencyKey: string, rating: string | null, updatedAt: string, id: object) => ({
  profileKey: "p",
  competencyKey,
  rating,
  updatedAt,
  ...id,
});

describe("selfRatedPractice", () => {
  it("orders by need, then recency, and opens the longest-waiting drill", () => {
    const practice = selfRatedPractice(
      "p",
      [
        row("one", "needs-practice", "2026-12-03T00:00:00Z", { drillId: "new" }),
        row("one", "needs-practice", "2026-12-01T00:00:00Z", { drillId: "old" }),
        row("strong", "strong", "2026-12-24T00:00:00Z", { drillId: "s" }),
      ],
      [
        row("two", "needs-practice", "2026-12-05T00:00:00Z", { questionId: "q&1" }),
        row("two", "needs-practice", "2026-12-06T00:00:00Z", { questionId: "q2" }),
        row("one", "got-it", "2026-12-02T00:00:00Z", { questionId: "q3" }),
      ],
    )!;

    expect(practice.map((c) => [c.competencyKey, c.practised, c.needsPractice])).toEqual([
      ["two", 2, 2],
      ["one", 3, 2],
      ["strong", 1, 0],
    ]);
    expect(weakestSpot(practice)?.competencyKey).toBe("two");
    expect(weakSpotHref("p", practice[0])).toBe("/drills?view=prep-bank&profile=p&question=q%261");
    expect(weakSpotHref("p", practice[1])).toBe("/drills?profile=p&drill=old");
  });

  it("ignores drafts, other profiles and malformed rows", () => {
    const practice = selfRatedPractice(
      "p",
      [null, 4, { profileKey: "p" }, row("one", "needs-practice", "2026-12-01", {})],
      [
        row("one", null, "2026-12-01T00:00:00Z", { questionId: "draft" }),
        { ...row("one", "got-it", "2026-12-01T00:00:00Z", { questionId: "q" }), profileKey: "x" },
      ],
    );

    expect(practice).toEqual([]);
    expect(weakestSpot(practice)).toBeNull();
  });

  it("is null when either source could not be read", () => {
    expect(selfRatedPractice("p", null, [])).toBeNull();
    expect(selfRatedPractice("p", [], { detail: "nope" })).toBeNull();
    expect(weakestSpot(null)).toBeNull();
  });

  it("words the counts", () => {
    expect(selfRatedCounts(1, 1)).toBe("1 practiced, 1 needs practice");
    expect(selfRatedCounts(3, 0)).toBe("3 practiced, 0 need practice");
  });
});
