import { describe, expect, it } from "vitest";

import { buildGlossaryPracticeSession, GLOSSARY_PRACTICE_SIZE } from "./practice";
import type { GlossaryEntryView, GlossaryProgress } from "./types";

function entry(id: string): GlossaryEntryView {
  return {
    id,
    term: id,
    aliases: [],
    definition: `Definition for ${id}.`,
    example: null,
    relatedTermIds: [],
    relatedCompetencies: [],
    relatedQuestions: [],
  };
}

function progressEntry(
  rating: "needs-practice" | "got-it" | null,
  ratedAt: string | null,
): GlossaryProgress[string] {
  return { rating, ratedAt, saved: false, updatedAt: "2026-12-20T09:00:00Z" };
}

describe("buildGlossaryPracticeSession", () => {
  it("orders needs-practice by ratedAt, then unrated, then got-it and preserves ties", () => {
    const entries = ["got", "newer", "unrated-a", "older", "unrated-b", "null-rate"].map(entry);
    const progress: GlossaryProgress = {
      got: progressEntry("got-it", "2026-12-19T08:00:00Z"),
      newer: progressEntry("needs-practice", "2026-12-20T08:00:00Z"),
      older: progressEntry("needs-practice", "2026-12-18T08:00:00Z"),
      "null-rate": progressEntry("needs-practice", null),
    };

    const session = buildGlossaryPracticeSession(entries, progress);

    expect(session.map((item) => item.id)).toEqual([
      "older",
      "newer",
      "null-rate",
      "unrated-a",
      "unrated-b",
      "got",
    ]);
  });

  it("caps the session at eight entries", () => {
    const entries = Array.from({ length: 12 }, (_, index) => entry(`term-${index}`));
    expect(GLOSSARY_PRACTICE_SIZE).toBe(8);
    expect(buildGlossaryPracticeSession(entries, {})).toHaveLength(8);
    expect(buildGlossaryPracticeSession([], {})).toEqual([]);
  });

  it("puts the focus term first followed by up to seven ordered others", () => {
    const entries = Array.from({ length: 10 }, (_, index) => entry(`term-${index}`));
    const progress: GlossaryProgress = {
      "term-8": progressEntry("needs-practice", "2026-12-18T08:00:00Z"),
      "term-9": progressEntry("got-it", "2026-12-18T08:00:00Z"),
    };

    const session = buildGlossaryPracticeSession(entries, progress, "term-9");

    expect(session).toHaveLength(8);
    expect(session[0].id).toBe("term-9");
    expect(session.slice(1).map((item) => item.id)).toEqual([
      "term-8",
      "term-0",
      "term-1",
      "term-2",
      "term-3",
      "term-4",
      "term-5",
    ]);
  });

  it("ignores an unknown focus term and orders normally", () => {
    const entries = [entry("alpha"), entry("beta")];
    expect(buildGlossaryPracticeSession(entries, {}, "unknown").map((item) => item.id)).toEqual([
      "alpha",
      "beta",
    ]);
  });
});
