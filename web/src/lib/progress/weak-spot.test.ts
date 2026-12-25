import { describe, expect, it } from "vitest";

import {
  loadSelfRatedSources,
  selfRatedCounts,
  selfRatedPractice,
  weakestSpot,
  weakSpotHref,
  type SelfRatedSources,
} from "./weak-spot";

const row = (competencyKey: string, rating: string | null, updatedAt: string, id: object) => ({
  profileKey: "p",
  competencyKey,
  rating,
  updatedAt,
  ...id,
});

const sources = (overrides: Partial<SelfRatedSources> = {}): SelfRatedSources => ({
  drills: [],
  prep: [],
  coding: [],
  glossary: [],
  glossaryProgress: [],
  ...overrides,
});

const term = (id: string, competencies: [string, string][]) => ({
  id,
  term: id,
  definition: "d",
  relatedCompetencies: competencies.map(([profileKey, competencyKey]) => ({
    profileKey,
    profileDisplayName: profileKey,
    competencyKey,
    competencyDisplayName: competencyKey,
    deepLink: "/x",
  })),
});

const termRating = (termId: string, rating: string | null, ratedAt: string | null) => ({
  termId,
  rating,
  ratedAt,
  saved: false,
  updatedAt: "2026-12-24T00:00:00Z",
});

describe("selfRatedPractice", () => {
  it("orders by need, then recency, and opens the longest-waiting drill", () => {
    const practice = selfRatedPractice(
      "p",
      sources({
        drills: [
          row("one", "needs-practice", "2026-12-03T00:00:00Z", { drillId: "new" }),
          row("one", "needs-practice", "2026-12-01T00:00:00Z", { drillId: "old" }),
          row("strong", "strong", "2026-12-24T00:00:00Z", { drillId: "s" }),
        ],
        prep: [
          row("two", "needs-practice", "2026-12-05T00:00:00Z", { questionId: "q&1" }),
          row("two", "needs-practice", "2026-12-06T00:00:00Z", { questionId: "q2" }),
          row("one", "got-it", "2026-12-02T00:00:00Z", { questionId: "q3" }),
        ],
      }),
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
      sources({
        drills: [null, 4, { profileKey: "p" }, row("one", "needs-practice", "2026-12-01", {})],
        prep: [
          row("one", null, "2026-12-01T00:00:00Z", { questionId: "draft" }),
          { ...row("one", "got-it", "2026-12-01T00:00:00Z", { questionId: "q" }), profileKey: "x" },
        ],
        glossary: [term("unrated", [["p", "one"]]), term("undated", [["p", "one"]])],
        glossaryProgress: [
          termRating("unrated", null, null),
          termRating("undated", "needs-practice", null),
          termRating("unknown", "needs-practice", "2026-12-01T00:00:00Z"),
        ],
      }),
    );

    expect(practice).toEqual([]);
    expect(weakestSpot(practice)).toBeNull();
  });

  it("counts code results and rated glossary terms for each of the profile's competencies", () => {
    const practice = selfRatedPractice(
      "p",
      sources({
        coding: [
          row("one", "needs-practice", "2026-12-03T00:00:00Z", { challengeKey: "new" }),
          row("one", "needs-practice", "2026-12-01T00:00:00Z", { challengeKey: "old" }),
          row("two", "got-it", "2026-12-02T00:00:00Z", { challengeKey: "fine" }),
        ],
        glossary: [
          term("shared", [
            ["p", "two"],
            ["p", "three"],
            ["other", "three"],
          ]),
        ],
        glossaryProgress: [termRating("shared", "needs-practice", "2026-12-05T00:00:00Z")],
      }),
    )!;

    expect(
      practice.map((c) => [c.competencyKey, c.practised, c.weakChallenges, c.weakTerms]),
    ).toEqual([
      ["one", 2, 2, 0],
      ["three", 1, 0, 1],
      ["two", 2, 0, 1],
    ]);
    // Dated by ratedAt, not by the progress row's updatedAt.
    expect(practice[1].lastRatedAt).toBe(Date.parse("2026-12-05T00:00:00Z"));
    expect(weakSpotHref("p", practice[0])).toBe("/coding?challenge=old#challenge-old");
    expect(weakSpotHref("p", practice[1])).toBe("/glossary?profile=p&competency=three&practice=shared");
  });

  it("opens the drill, then the question, then the challenge, then the glossary", () => {
    const at = "2026-12-01T00:00:00Z";
    const all = sources({
      drills: [row("one", "needs-practice", at, { drillId: "d" })],
      prep: [row("one", "needs-practice", at, { questionId: "q" })],
      coding: [row("one", "needs-practice", at, { challengeKey: "c" })],
      glossary: [term("t", [["p", "one"]])],
      glossaryProgress: [termRating("t", "needs-practice", at)],
    });
    const href = (input: SelfRatedSources) =>
      weakSpotHref("p", weakestSpot(selfRatedPractice("p", input))!);

    expect(href(all)).toBe("/drills?profile=p&drill=d");
    expect(href({ ...all, drills: [] })).toBe("/drills?view=prep-bank&profile=p&question=q");
    expect(href({ ...all, drills: [], prep: [] })).toBe("/coding?challenge=c#challenge-c");
    expect(href({ ...all, drills: [], prep: [], coding: [] })).toBe(
      "/glossary?profile=p&competency=one&practice=t",
    );
  });

  it("is null when any source could not be read", () => {
    for (const key of Object.keys(sources()) as (keyof SelfRatedSources)[]) {
      expect(selfRatedPractice("p", sources({ [key]: null }))).toBeNull();
      expect(selfRatedPractice("p", sources({ [key]: { detail: "nope" } }))).toBeNull();
    }
    expect(weakestSpot(null)).toBeNull();
  });

  it("reads the five sources and reads a failure as null", async () => {
    const read = async (path: string) => {
      if (path === "/api/v1/glossary") throw new Error("offline");
      return [path];
    };

    expect(await loadSelfRatedSources(read)).toEqual({
      drills: ["/api/v1/interview-drill-progress"],
      prep: ["/api/v1/prep-bank-progress"],
      coding: ["/api/v1/coding-attempts/results"],
      glossary: null,
      glossaryProgress: ["/api/v1/glossary-progress"],
    });
  });

  it("words the counts", () => {
    expect(selfRatedCounts(1, 1)).toBe("1 practiced, 1 needs practice");
    expect(selfRatedCounts(3, 0)).toBe("3 practiced, 0 need practice");
  });
});
