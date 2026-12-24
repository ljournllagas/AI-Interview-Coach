import { describe, expect, it } from "vitest";

import {
  glossaryProgressLabel,
  normalizeGlossaryEntries,
  normalizeGlossaryProgress,
} from "./types";

function validEntry(overrides: Record<string, unknown> = {}) {
  return {
    id: "idempotency",
    term: "Idempotency",
    aliases: ["idempotent"],
    definition: "Repeating the same request has the same effect as sending it once.",
    example: "A payment API returns the same result when a retry sends the same key.",
    relatedTermIds: ["retry"],
    relatedCompetencies: [
      {
        profileKey: "dotnet-backend-engineer",
        profileDisplayName: ".NET Backend Engineer",
        competencyKey: "dotnet.consistency-idempotency",
        competencyDisplayName: "Consistency, idempotency and caching",
        deepLink: "/career-profiles/dotnet-backend-engineer/competencies/dotnet.consistency-idempotency",
      },
    ],
    relatedQuestions: [
      {
        id: "dotnet-backend-engineer:dotnet.consistency-idempotency:junior:1",
        question: "Explain idempotency in an HTTP API.",
        level: "junior",
        profileKey: "dotnet-backend-engineer",
        profileDisplayName: ".NET Backend Engineer",
        competencyKey: "dotnet.consistency-idempotency",
        competencyDisplayName: "Consistency, idempotency and caching",
        deepLink: "/drills?profile=dotnet-backend-engineer#prep-bank",
      },
    ],
    extra: "dropped",
    ...overrides,
  };
}

describe("normalizeGlossaryEntries", () => {
  it("returns an empty list for non-array input", () => {
    expect(normalizeGlossaryEntries(null)).toEqual([]);
    expect(normalizeGlossaryEntries(undefined)).toEqual([]);
    expect(normalizeGlossaryEntries({ entries: [] })).toEqual([]);
    expect(normalizeGlossaryEntries("nope")).toEqual([]);
  });

  it("drops invalid entries, keeps the first duplicate id and ignores unknown fields", () => {
    const result = normalizeGlossaryEntries([
      null,
      { id: "missing-term", term: "", definition: "Definition text is here." },
      { id: "Bad Slug", term: "Bad", definition: "Definition text is here." },
      validEntry(),
      validEntry({ term: "Second copy" }),
      validEntry({ id: "second-entry", term: "Second", aliases: [], extra: true }),
    ]);

    expect(result.map((entry) => entry.id)).toEqual(["idempotency", "second-entry"]);
    expect(result[0].term).toBe("Idempotency");
    expect("extra" in result[0]).toBe(false);
    expect(result[1].aliases).toEqual([]);
  });

  it("normalizes aliases, relatedTermIds, example, related relations and levels", () => {
    const [entry] = normalizeGlossaryEntries([
      validEntry({
        aliases: ["valid", "", 7, null, "another"],
        relatedTermIds: ["retry", "", 5],
        example: "",
        relatedCompetencies: [
          validEntry().relatedCompetencies[0],
          { profileKey: "missing-fields" },
          { ...validEntry().relatedCompetencies[0], deepLink: "" },
          null,
        ],
        relatedQuestions: [
          validEntry().relatedQuestions[0],
          { ...validEntry().relatedQuestions[0], level: "expert" },
          { ...validEntry().relatedQuestions[0], question: "" },
          { ...validEntry().relatedQuestions[0], id: "b", extra: "dropped" },
          { ...validEntry().relatedQuestions[0], id: "c", level: "architect" },
        ],
      }),
      validEntry({
        id: "example-null",
        term: "Example null",
        example: null,
        relatedCompetencies: "not-an-array",
        relatedQuestions: "not-an-array",
      }),
    ]);

    expect(entry.aliases).toEqual(["valid", "another"]);
    expect(entry.relatedTermIds).toEqual(["retry"]);
    expect(entry.example).toBeNull();
    expect(entry.relatedCompetencies).toHaveLength(1);
    expect(entry.relatedQuestions).toHaveLength(3);
    expect(entry.relatedQuestions.map((question) => question.id)).toEqual([
      "dotnet-backend-engineer:dotnet.consistency-idempotency:junior:1",
      "b",
      "c",
    ]);
    expect("extra" in entry.relatedQuestions[1]).toBe(false);
    expect(entry.relatedCompetencies[0]).toEqual(validEntry().relatedCompetencies[0]);
  });

  it("never throws on malformed JSON-like values", () => {
    expect(() =>
      normalizeGlossaryEntries([
        {
          id: "valid-entry",
          term: "Valid",
          definition: "A definition.",
          aliases: [{ nested: true }],
          relatedTermIds: {},
          relatedCompetencies: [1, "x", []],
          relatedQuestions: [{ id: 5, level: "mid" }],
        },
      ]),
    ).not.toThrow();
  });
});

describe("glossary progress normalization", () => {
  it("normalizes progress entries keyed by term id and keeps the first duplicate", () => {
    const progress = normalizeGlossaryProgress([
      {
        termId: "idempotency",
        rating: "needs-practice",
        ratedAt: "2026-12-20T08:00:00Z",
        saved: true,
        updatedAt: "2026-12-20T09:00:00Z",
      },
      {
        termId: "idempotency",
        rating: "got-it",
        ratedAt: null,
        saved: false,
        updatedAt: "2026-12-20T10:00:00Z",
      },
      { termId: "bad", rating: "solid", ratedAt: null, saved: false, updatedAt: "x" },
    ]);

    expect(Object.keys(progress)).toEqual(["idempotency"]);
    expect(progress.idempotency.rating).toBe("needs-practice");
    expect(progress.idempotency.saved).toBe(true);
    expect(normalizeGlossaryProgress("nope")).toEqual({});
  });

  it("maps ratings to pinned display labels", () => {
    expect(glossaryProgressLabel("needs-practice")).toBe("Needs practice");
    expect(glossaryProgressLabel("got-it")).toBe("Got it");
    expect(glossaryProgressLabel(null)).toBe("Not practiced");
  });
});
