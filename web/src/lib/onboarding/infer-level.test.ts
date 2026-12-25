import { describe, expect, it } from "vitest";

import { inferTargetLevel } from "./infer-level";

describe("inferTargetLevel", () => {
  it.each([
    ["Junior developer", "junior"],
    ["Graduate software engineer", "junior"],
    ["Software Engineering Intern", "junior"],
    ["Entry-level data analyst", "junior"],
    ["Mid-level backend engineer", "mid"],
    ["Intermediate .NET developer", "mid"],
    ["Senior Software Developer", "senior"],
    ["Sr. Data Engineer", "senior"],
    ["Staff engineer", "architect"],
    ["Principal ML engineer", "architect"],
    ["Lead Architect", "architect"],
    ["Senior Solutions Architect", "architect"],
  ])("reads %s as %s", (role, level) => {
    expect(inferTargetLevel(role)).toBe(level);
  });

  it.each(["Software engineer", "Engineering manager", "Staffing coordinator", "Midfielder", "", null, undefined])(
    "suggests nothing for %s",
    (role) => {
      expect(inferTargetLevel(role)).toBeNull();
    },
  );
});
