import { describe, expect, it } from "vitest";

import {
  drillRatingOption,
  drillRatingOptions,
  drillsForProfile,
  interviewDrills,
} from "./interview-drills";

const profileKeys = [
  "dotnet-backend-engineer",
  "ai-engineer",
  "cloud-solutions-architect",
  "platform-sre-engineer",
  "security-engineer",
  "data-engineer",
  "ml-platform-engineer",
  "engineering-manager",
  "forward-deployed-ai-engineer",
  "data-scientist",
  "full-stack-product-engineer",
] as const;

const competencyPrefixes: Record<(typeof profileKeys)[number], string> = {
  "dotnet-backend-engineer": "dotnet.",
  "ai-engineer": "ai.",
  "cloud-solutions-architect": "cloud.",
  "platform-sre-engineer": "platform.",
  "security-engineer": "security.",
  "data-engineer": "data.",
  "ml-platform-engineer": "ml.",
  "engineering-manager": "engineering.",
  "forward-deployed-ai-engineer": "forward.",
  "data-scientist": "data.",
  "full-stack-product-engineer": "full.",
};

const technicalRubricFocuses = [
  "Technical Accuracy",
  "Depth of Knowledge",
  "Communication & Clarity",
  "Confidence & Delivery",
  "Practical Application",
];

const managerRubricFocuses = [
  "Technical & Product Judgment",
  "Depth of Reasoning",
  "Communication & Stakeholder Influence",
  "Decisiveness & Accountability",
  "People & Delivery Outcomes",
];

function proseLines(markdown: string): string[] {
  const withoutFences = markdown.replace(/```[\s\S]*?```/g, "");
  return withoutFences
    .split(/\r?\n/)
    .map((line) => line.trim())
    .filter((line) => line.length > 0 && !line.startsWith("#") && !line.startsWith("|"))
    .map((line) => line.replace(/^([-*+]|\d+\.)\s+/, ""));
}

function sentences(text: string): string[] {
  const normalized = text.replace(/\*\*|__|`/g, "").replace(/\s+/g, " ").trim();
  if (!normalized) return [];
  return normalized
    .split(/(?<=[.!?])\s+(?=[A-Z0-9"(])/)
    .map((sentence) => sentence.trim())
    .filter(Boolean);
}

function wordCount(text: string): number {
  return text.split(/\s+/).filter((token) => /[A-Za-z0-9]/.test(token)).length;
}

function fencedLanguages(markdown: string): string[] {
  return [...markdown.matchAll(/```([A-Za-z0-9_-]*)\s*\n([\s\S]*?)```/g)].map((match) =>
    match[1].toLowerCase(),
  );
}

describe("interviewDrills", () => {
  it("covers every Career Profile with at least five complete drills", () => {
    expect(Object.keys(interviewDrills).sort()).toEqual([...profileKeys].sort());
    expect(Object.values(interviewDrills).flat()).toHaveLength(253);

    const seenIds = new Set<string>();
    for (const profileKey of profileKeys) {
      const drills = drillsForProfile(profileKey);
      expect(drills.length).toBeGreaterThanOrEqual(5);
      for (const drill of drills) {
        expect(drill.id).toMatch(/^[a-z0-9-]+$/);
        expect(seenIds.has(drill.id)).toBe(false);
        seenIds.add(drill.id);
        expect(drill.title.trim().length).toBeGreaterThan(3);
        expect(drill.competencyKey.startsWith(competencyPrefixes[profileKey])).toBe(true);
        expect(drill.competencyName.trim().length).toBeGreaterThan(2);
        expect(drill.prompt.trim().length).toBeGreaterThan(30);
        expect(drill.keyPoints.length).toBeGreaterThanOrEqual(3);
        expect(drill.keyPoints.length).toBeLessThanOrEqual(5);
        for (const point of drill.keyPoints) {
          expect(point.trim().length).toBeGreaterThan(10);
        }
        expect(drill.modelAnswer.trim().length).toBeGreaterThan(30);
        expect(drill.modelAnswer.startsWith("**Summary.**")).toBe(true);
        expect(Array.isArray(drill.sources)).toBe(true);
        expect(drill.sources.length).toBeGreaterThanOrEqual(2);
        for (const source of drill.sources) {
          expect(source.title.trim().length).toBeGreaterThan(2);
          expect(source.publisher.trim().length).toBeGreaterThan(1);
          expect(source.url).toMatch(/^https:\/\//);
          expect(source.url).not.toContain("example.com");
        }
        const languages = fencedLanguages(drill.modelAnswer);
        expect(languages.filter((language) => language === "csharp")).toHaveLength(
          languages.filter((language) => language === "python").length,
        );
        if (profileKey === "full-stack-product-engineer") {
          // Its learners read TypeScript first (D-169), right before the C# and Python versions.
          expect(languages.join(" ")).toContain("typescript csharp python");
        }
        expect(
          languages.includes("mermaid") || languages.includes("csharp"),
        ).toBe(true);
        for (const sentence of [
          ...proseLines(drill.modelAnswer).flatMap(sentences),
          ...drill.keyPoints.flatMap(sentences),
          ...sentences(drill.prompt),
          ...(drill.followUp ? sentences(drill.followUp) : []),
        ]) {
          expect(wordCount(sentence), sentence).toBeLessThanOrEqual(20);
        }
        const focuses =
          profileKey === "engineering-manager" ? managerRubricFocuses : technicalRubricFocuses;
        expect(focuses).toContain(drill.rubricFocus);
      }
    }
  });

  it("gives Engineering Manager people, delivery, hiring and strategy drills", () => {
    const managerDrills = drillsForProfile("engineering-manager");
    const competencyKeys = managerDrills.map((drill) => drill.competencyKey);

    expect(competencyKeys).toContain("engineering.people-management");
    expect(competencyKeys).toContain("engineering.delivery-risk");
    expect(competencyKeys).toContain("engineering.hiring-team-building");
    expect(competencyKeys).toContain("engineering.ai-native-engineering");
    expect(competencyKeys).toContain("engineering.stakeholder-communication");
    expect(competencyKeys).toContain("engineering.team-health-culture");
    expect(managerDrills).toHaveLength(23);
  });

  it("returns no drills for an unknown profile and maps rating options safely", () => {
    expect(drillsForProfile("unknown")).toEqual([]);
    expect(drillsForProfile(null)).toEqual([]);
    expect(drillRatingOptions.map((option) => option.value)).toEqual([
      "needs-practice",
      "solid",
      "strong",
    ]);
    expect(drillRatingOption("solid").label).toBe("Solid");
    expect(drillRatingOption("needs-practice").coaching).toMatch(/Re-read the key points/);
  });
});
