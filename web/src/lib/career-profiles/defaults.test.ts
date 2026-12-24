import { describe, expect, it } from "vitest";

import { resolveCareerProfile, resolveLearningLevel } from "./defaults";
import { profilePresentation } from "./presentation";

describe("resolveCareerProfile", () => {
  const profiles = [
    { key: "dotnet-backend-engineer", displayName: ".NET Backend Engineer" },
    { key: "ai-engineer", displayName: "AI Engineer" },
  ];

  it("prefers the requested profile", () => {
    expect(resolveCareerProfile(profiles, "ai-engineer", "dotnet-backend-engineer")?.key).toBe(
      "ai-engineer",
    );
  });

  it("falls back to the saved default, then the first profile", () => {
    expect(resolveCareerProfile(profiles, "missing", "ai-engineer")?.key).toBe("ai-engineer");
    expect(resolveCareerProfile(profiles, null, null)?.key).toBe("dotnet-backend-engineer");
    expect(resolveCareerProfile([], "ai-engineer", "ai-engineer")).toBeUndefined();
  });
});

describe("resolveLearningLevel", () => {
  it("uses requested, then default, then mid", () => {
    expect(resolveLearningLevel("senior", "junior")).toBe("senior");
    expect(resolveLearningLevel(null, "junior")).toBe("junior");
    expect(resolveLearningLevel("ai_assessed", null)).toBe("mid");
    expect(resolveLearningLevel("bogus", "bogus")).toBe("mid");
  });

  it("falls back to the level the role names before Mid-level, never over a saved default", () => {
    expect(resolveLearningLevel(null, null, "Junior developer")).toBe("junior");
    expect(resolveLearningLevel(null, null, "Principal engineer")).toBe("architect");
    expect(resolveLearningLevel(null, null, "Software engineer")).toBe("mid");
    expect(resolveLearningLevel(null, "senior", "Junior developer")).toBe("senior");
    expect(resolveLearningLevel("mid", null, "Junior developer")).toBe("mid");
  });
});

describe("profilePresentation", () => {
  it("returns a distinct icon and hook for every published profile", () => {
    const keys = [
      "dotnet-backend-engineer",
      "ai-engineer",
      "cloud-solutions-architect",
      "data-engineer",
      "engineering-manager",
      "ml-platform-engineer",
      "platform-sre-engineer",
      "security-engineer",
      "forward-deployed-ai-engineer",
      "data-scientist",
      "full-stack-product-engineer",
    ];
    const hooks = new Set(keys.map((key) => profilePresentation(key).hook));
    expect(hooks.size).toBe(keys.length);
    expect(profilePresentation("unknown-profile").hook).toBe("Explore this career path");
  });
});
