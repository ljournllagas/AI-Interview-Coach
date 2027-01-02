import { describe, expect, it } from "vitest";

import { isLearningLevel, learningLevels } from "@/lib/career-profiles/types";

import { drillLevels, levelDistance, levelsForDrill } from "./drill-levels";
import { interviewDrills } from "./interview-drills";

const allDrillIds = Object.values(interviewDrills).flatMap((drills) =>
  drills.map((drill) => drill.id),
);
const levelOrder = learningLevels.map((level) => level.value);

describe("drillLevels", () => {
  it("lists at least one known level for every published drill", () => {
    for (const id of allDrillIds) {
      const levels = drillLevels[id];
      expect(levels, id).toBeDefined();
      expect(levels.length, id).toBeGreaterThan(0);
      for (const level of levels) {
        expect(isLearningLevel(level), `${id}: ${level}`).toBe(true);
      }
    }
  });

  it("has no ids that are not published drills", () => {
    const published = new Set(allDrillIds);
    const unknown = Object.keys(drillLevels).filter((id) => !published.has(id));
    expect(unknown).toEqual([]);
  });

  it("keeps each drill's levels unique and in junior-to-architect order", () => {
    for (const [id, levels] of Object.entries(drillLevels)) {
      expect(new Set(levels).size, id).toBe(levels.length);
      const order = levels.map((level) => levelOrder.indexOf(level));
      expect(order, id).toEqual([...order].sort((left, right) => left - right));
    }
  });

  it("gives every profile drills at the junior, mid-level and senior levels", () => {
    for (const [profileKey, drills] of Object.entries(interviewDrills)) {
      for (const level of ["junior", "mid", "senior"] as const) {
        const count = drills.filter((drill) =>
          levelsForDrill(drill.id).includes(level),
        ).length;
        expect(count, `${profileKey} ${level}`).toBeGreaterThan(0);
      }
    }
  });

  it("gives a junior .NET learner a drill for every topic", () => {
    const drills = interviewDrills["dotnet-backend-engineer"];
    const topics = new Set(drills.map((drill) => drill.competencyKey));
    const juniorTopics = new Set(
      drills
        .filter((drill) => levelsForDrill(drill.id).includes("junior"))
        .map((drill) => drill.competencyKey),
    );
    expect(topics.size).toBe(19);
    expect(juniorTopics).toEqual(topics);
  });

  it("returns no levels for an unknown drill id", () => {
    expect(levelsForDrill("not-a-drill")).toEqual([]);
  });

  it("measures how far a level is from a drill's nearest level", () => {
    // Written for mid-level and senior.
    expect(
      (["junior", "mid", "senior", "architect"] as const).map((level) =>
        levelDistance("dotnet-async-threadpool", level),
      ),
    ).toEqual([1, 0, 0, 1]);
    expect(levelDistance("not-a-drill", "mid")).toBe(Infinity);
  });
});
