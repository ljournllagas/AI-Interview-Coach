import { describe, expect, it } from "vitest";

import type { GlossaryEntryView } from "./types";
import {
  filterGlossaryEntries,
  glossaryCompetencyOptions,
  glossaryLetterGroups,
  glossaryLevelLabel,
  glossaryProfileOptions,
  stripInlineCodeDelimiters,
} from "./filter";

function entry(overrides: Partial<GlossaryEntryView> & Pick<GlossaryEntryView, "id" | "term">): GlossaryEntryView {
  return {
    aliases: [],
    definition: "Definition text.",
    example: null,
    relatedTermIds: [],
    relatedCompetencies: [],
    relatedQuestions: [],
    ...overrides,
  };
}

const entries: GlossaryEntryView[] = [
  entry({
    id: "idempotency",
    term: "Idempotency",
    aliases: ["idempotent"],
    definition: "Repeating the same request has the same effect as sending it once.",
    example: "An example mentions zebra.",
    relatedTermIds: ["retry", "cache"],
    relatedCompetencies: [
      {
        profileKey: "dotnet-backend-engineer",
        profileDisplayName: ".NET Backend Engineer",
        competencyKey: "dotnet.consistency-idempotency",
        competencyDisplayName: "Consistency, idempotency and caching",
        deepLink: "/career-profiles/dotnet-backend-engineer/competencies/dotnet.consistency-idempotency",
      },
      {
        profileKey: "ai-engineer",
        profileDisplayName: "AI Engineer",
        competencyKey: "ai.llm-mechanics",
        competencyDisplayName: "How LLMs work",
        deepLink: "/career-profiles/ai-engineer/competencies/ai.llm-mechanics",
      },
    ],
    relatedQuestions: [
      {
        id: "q1",
        question: "First `question`",
        level: "junior",
        profileKey: "dotnet-backend-engineer",
        profileDisplayName: ".NET Backend Engineer",
        competencyKey: "dotnet.consistency-idempotency",
        competencyDisplayName: "Consistency, idempotency and caching",
        deepLink: "/drills?q1#prep-bank",
      },
      {
        id: "q2",
        question: "Second question",
        level: "senior",
        profileKey: "ai-engineer",
        profileDisplayName: "AI Engineer",
        competencyKey: "ai.llm-mechanics",
        competencyDisplayName: "How LLMs work",
        deepLink: "/drills?q2#prep-bank",
      },
    ],
  }),
  entry({
    id: "retry",
    term: "Retry",
    definition: "Sending a failed request again.",
    relatedCompetencies: [
      {
        profileKey: "ai-engineer",
        profileDisplayName: "AI Engineer",
        competencyKey: "ai.agent-patterns",
        competencyDisplayName: "Agent patterns",
        deepLink: "/career-profiles/ai-engineer/competencies/ai.agent-patterns",
      },
    ],
  }),
];

describe("filterGlossaryEntries", () => {
  it("matches term, alias and definition case-insensitively and excludes example text", () => {
    expect(filterGlossaryEntries(entries, { query: "  IDEMPOTENCY " }).map((item) => item.id)).toEqual([
      "idempotency",
    ]);
    expect(filterGlossaryEntries(entries, { query: "retry" }).map((item) => item.id)).toEqual([
      "retry",
    ]);
    expect(filterGlossaryEntries(entries, { query: "repeating" }).map((item) => item.id)).toEqual([
      "idempotency",
    ]);
    expect(filterGlossaryEntries(entries, { query: "zebra" })).toEqual([]);
    expect(filterGlossaryEntries(entries, { query: "   " }).map((item) => item.id)).toEqual([
      "idempotency",
      "retry",
    ]);
  });

  it("applies profile and competency filters with logical AND", () => {
    expect(filterGlossaryEntries(entries, { profileKey: "ai-engineer" }).map((item) => item.id)).toEqual([
      "idempotency",
      "retry",
    ]);
    expect(
      filterGlossaryEntries(entries, {
        profileKey: "dotnet-backend-engineer",
        competencyKey: "dotnet-backend-engineer:dotnet.consistency-idempotency",
      }).map((item) => item.id),
    ).toEqual(["idempotency"]);
    expect(
      filterGlossaryEntries(entries, {
        profileKey: "ai-engineer",
        competencyKey: "dotnet-backend-engineer:dotnet.consistency-idempotency",
      }).map((item) => item.id),
    ).toEqual(["idempotency"]);
    expect(
      filterGlossaryEntries(entries, {
        profileKey: "ai-engineer",
        query: "failed",
      }).map((item) => item.id),
    ).toEqual(["retry"]);
    expect(
      filterGlossaryEntries(entries, {
        query: "request",
        profileKey: "dotnet-backend-engineer",
        competencyKey: "all",
      }).map((item) => item.id),
    ).toEqual(["idempotency"]);
  });

  it("preserves stored related link order and returns the same entry objects", () => {
    const result = filterGlossaryEntries(entries, {});
    expect(result[0].relatedTermIds).toEqual(["retry", "cache"]);
    expect(result[0].relatedQuestions.map((question) => question.id)).toEqual(["q1", "q2"]);
    expect(result[0]).toBe(entries[0]);
  });
});

describe("glossary options", () => {
  it("builds sorted distinct profile options", () => {
    expect(glossaryProfileOptions(entries)).toEqual([
      { profileKey: "dotnet-backend-engineer", profileDisplayName: ".NET Backend Engineer" },
      { profileKey: "ai-engineer", profileDisplayName: "AI Engineer" },
    ]);
  });

  it("builds competency options narrowed by profile and sorted by display names then keys", () => {
    const all = glossaryCompetencyOptions(entries);
    expect(all.map((option) => option.value)).toEqual([
      "dotnet-backend-engineer:dotnet.consistency-idempotency",
      "ai-engineer:ai.agent-patterns",
      "ai-engineer:ai.llm-mechanics",
    ]);
    expect(all[2].label).toBe("How LLMs work — AI Engineer");
    expect(glossaryCompetencyOptions(entries, "ai-engineer").map((option) => option.value)).toEqual([
      "ai-engineer:ai.agent-patterns",
      "ai-engineer:ai.llm-mechanics",
    ]);
  });
});

describe("glossary helpers", () => {
  it("strips only backtick delimiters and preserves other characters", () => {
    expect(stripInlineCodeDelimiters("Use `List<T>` and `int`.")).toBe("Use List<T> and int.");
    expect(stripInlineCodeDelimiters("Unpaired ` tick and <b>raw</b>")).toBe(
      "Unpaired  tick and <b>raw</b>",
    );
    expect(stripInlineCodeDelimiters("No ticks here.")).toBe("No ticks here.");
  });

  it("groups entries by uppercase first letter in ordinal order preserving entry order", () => {
    const groups = glossaryLetterGroups(entries);
    expect(groups.map((group) => group.letter)).toEqual(["I", "R"]);
    expect(groups[0].entries.map((item) => item.id)).toEqual(["idempotency"]);
    const grouped = glossaryLetterGroups([
      entry({ id: "zeta", term: "zeta" }),
      entry({ id: "alpha", term: "Alpha" }),
      entry({ id: "alpha-two", term: "Another" }),
    ]);
    expect(grouped.map((group) => group.letter)).toEqual(["A", "Z"]);
    expect(grouped[0].entries.map((item) => item.id)).toEqual(["alpha", "alpha-two"]);
  });

  it("maps level labels", () => {
    expect(glossaryLevelLabel("junior")).toBe("Junior");
    expect(glossaryLevelLabel("mid")).toBe("Mid-level");
    expect(glossaryLevelLabel("senior")).toBe("Senior");
    expect(glossaryLevelLabel("architect")).toBe("Architect");
  });
});
