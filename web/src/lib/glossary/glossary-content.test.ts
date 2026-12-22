import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

import { describe, expect, it } from "vitest";

type GlossaryEntry = {
  id: string;
  term: string;
  aliases: string[];
  definition: string;
  example?: string | null;
  relatedTermIds: string[];
  relatedCompetencies: { profileKey: string; competencyKey: string }[];
};

type PrepBankItem = {
  id: string;
  question: string;
  modelAnswer?: string;
};

const contentRoot = (relativePath: string) =>
  fileURLToPath(new URL(`../../../../content/${relativePath}`, import.meta.url));

const entries = (
  JSON.parse(readFileSync(contentRoot("glossary/glossary.json"), "utf8")) as {
    entries: GlossaryEntry[];
  }
).entries;
const prepBank = JSON.parse(
  readFileSync(contentRoot("interview-prep/dotnet-backend-engineer.json"), "utf8"),
) as { items: PrepBankItem[] };

function escapeRegex(value: string): string {
  return value.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");
}

function surfaces(entry: GlossaryEntry): string[] {
  return [entry.term, ...entry.aliases];
}

function matchesEntry(text: string, entry: GlossaryEntry): boolean {
  return surfaces(entry).some((surface) => {
    const pattern = new RegExp(
      `(?<![\\p{L}\\p{N}_])${escapeRegex(surface)}(?![\\p{L}\\p{N}_])`,
      "iu",
    );
    return pattern.test(text);
  });
}

function matchedEntries(text: string): Set<string> {
  const matched = new Set<string>();
  for (const entry of entries) {
    if (matchesEntry(text, entry)) matched.add(entry.id);
  }
  return matched;
}

function stripMarkdownCode(text: string): string {
  return text.replace(/```[\s\S]*?```/g, " ").replace(/`[^`\n]*`/g, " ");
}

const seededStudyProse = [
  "An N+1 shows up as one query for the page plus one per row.",
  "The page of orders is materialised as tracked entities.",
  "Each row reads the Customer navigation property lazily during serialisation.",
  "Every lazy load pays a round trip.",
  "Project straight into the DTO with a single Select.",
  "Watch for cartesian explosion with collections.",
  "Compare SQL and latency of single versus split queries.",
  "An integration test pins the SQL command count for the orders page at one statement.",
].join("\n");

describe("glossary content coverage", () => {
  it("includes the core EF Core and data-access jargon terms and aliases", () => {
    const required: Array<[string, string[]]> = [
      ["N+1 query", ["N+1", "N+1 queries"]],
      ["Query projection", ["Projection", "Projections"]],
      ["No-tracking query", ["AsNoTracking"]],
      ["Split query", ["Split queries", "AsSplitQuery"]],
      ["Cartesian explosion", []],
      ["Lazy loading", ["Lazy load"]],
      ["Data transfer object", ["DTO", "DTOs"]],
      ["Navigation property", ["Navigation properties"]],
      ["Change tracking", ["Tracked entities", "Entity tracking"]],
      ["Keyset pagination", ["Keyset page filter", "keyset-page-filter"]],
      ["DbContext", []],
      ["ExecuteUpdate", []],
      ["ExecuteDelete", []],
      ["Index seek", []],
      ["Index scan", []],
      ["SQL command count", []],
    ];

    for (const [term, aliases] of required) {
      const entry = entries.find(
        (candidate) => candidate.term.toLowerCase() === term.toLowerCase(),
      );
      expect(entry, `missing glossary term ${term}`).toBeTruthy();
      const entryAliases = new Set(entry!.aliases.map((alias) => alias.toLowerCase()));
      for (const alias of aliases) {
        expect(entryAliases.has(alias.toLowerCase()), `${term} missing alias ${alias}`).toBe(true);
      }
    }

    for (const term of [
      "Idempotency key",
      "Problem details",
      "Retrieval-augmented generation",
      "Service level objective",
      "OpenTelemetry",
      "Dead-letter queue",
      "Least privilege",
    ]) {
      expect(
        entries.some((candidate) => candidate.term.toLowerCase() === term.toLowerCase()),
        `missing glossary term ${term}`,
      ).toBe(true);
    }
  });

  it("matches the seeded EF Core study prose in plain text", () => {
    const matched = matchedEntries(seededStudyProse);

    expect(matched.size).toBeGreaterThanOrEqual(5);
    for (const expected of ["n-plus-one-query", "change-tracking", "navigation-property", "lazy-loading"]) {
      expect(matched.has(expected), `expected ${expected} to match the seeded study prose`).toBe(true);
    }
  });

  it("matches at least twelve distinct glossary terms in .NET Prep Bank questions and model answers", () => {
    const plainText = prepBank.items
      .map((item) => `${stripMarkdownCode(item.question)}\n${stripMarkdownCode(item.modelAnswer ?? "")}`)
      .join("\n");
    const matched = matchedEntries(plainText);

    expect(matched.size).toBeGreaterThanOrEqual(12);
  });

  it("returns at least six jargon entries for the EF Core competency hub filter", () => {
    const efCoreEntries = entries.filter((entry) =>
      entry.relatedCompetencies.some(
        (related) =>
          related.profileKey === "dotnet-backend-engineer" &&
          related.competencyKey === "dotnet.efcore-data-access",
      ),
    );

    expect(efCoreEntries.length).toBeGreaterThanOrEqual(6);
    for (const term of ["N+1 query", "Query projection", "No-tracking query", "Split query"]) {
      expect(
        efCoreEntries.some((entry) => entry.term === term),
        `EF Core hub filter is missing ${term}`,
      ).toBe(true);
    }
  });

  it("keeps every relatedTermId pointing at an existing glossary entry", () => {
    const ids = new Set(entries.map((entry) => entry.id));

    for (const entry of entries) {
      for (const relatedId of entry.relatedTermIds) {
        expect(ids.has(relatedId), `${entry.id} links to unknown term ${relatedId}`).toBe(true);
      }
    }
  });
});
