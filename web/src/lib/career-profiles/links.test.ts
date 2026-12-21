import { describe, expect, it } from "vitest";

import { competencyHubHref } from "./links";

describe("competencyHubHref", () => {
  it("builds the learning hub path for a profile and competency", () => {
    expect(competencyHubHref("dotnet-backend-engineer", "dotnet.efcore-data-access")).toBe(
      "/career-profiles/dotnet-backend-engineer/competencies/dotnet.efcore-data-access",
    );
  });

  it("encodes both path segments", () => {
    expect(competencyHubHref("a b/c", "x?y#z")).toBe(
      "/career-profiles/a%20b%2Fc/competencies/x%3Fy%23z",
    );
  });
});
