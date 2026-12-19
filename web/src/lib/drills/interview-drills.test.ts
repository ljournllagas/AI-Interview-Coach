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

describe("interviewDrills", () => {
  it("covers every Career Profile with at least three complete drills", () => {
    expect(Object.keys(interviewDrills).sort()).toEqual([...profileKeys].sort());

    const seenIds = new Set<string>();
    for (const profileKey of profileKeys) {
      const drills = drillsForProfile(profileKey);
      expect(drills.length).toBeGreaterThanOrEqual(3);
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
