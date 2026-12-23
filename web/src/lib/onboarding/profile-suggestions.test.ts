import { describe, expect, it } from "vitest";

import { suggestedProfileKeys } from "./profile-suggestions";

const allKeys = [
  "dotnet-backend-engineer",
  "ai-engineer",
  "ml-platform-engineer",
  "cloud-solutions-architect",
  "data-engineer",
  "engineering-manager",
  "platform-sre-engineer",
  "security-engineer",
  "full-stack-product-engineer",
  "data-scientist",
  "forward-deployed-ai-engineer",
];

describe("suggestedProfileKeys", () => {
  it.each([
    ["Senior .NET Backend Engineer", ["dotnet-backend-engineer"]],
    ["C# / ASP.NET Developer", ["dotnet-backend-engineer"]],
    ["AI/ML Engineer", ["ai-engineer", "ml-platform-engineer"]],
    ["Cloud Architect", ["cloud-solutions-architect", "platform-sre-engineer"]],
    ["Data Engineer", ["data-engineer"]],
    ["Data scientist", ["data-scientist", "data-engineer"]],
    ["Data analyst", ["data-scientist", "data-engineer"]],
    ["Statistician", ["data-scientist"]],
    ["Engineering Manager", ["engineering-manager"]],
    ["Team Lead", ["engineering-manager"]],
    ["Site Reliability Engineer", ["platform-sre-engineer"]],
    ["DevOps / Platform Engineer", ["platform-sre-engineer"]],
    ["Infrastructure Engineer", ["platform-sre-engineer"]],
    ["Security Engineer", ["security-engineer"]],
  ])("suggests profiles for %s", (role, expected) => {
    expect(suggestedProfileKeys(role, allKeys)).toEqual(expected);
  });

  it.each([
    "Full-stack developer",
    "Fullstack engineer",
    "Front-end developer",
    "Frontend Engineer",
    "React developer",
    "TypeScript developer",
    "Web developer",
  ])("puts Full-Stack Product Engineer first for %s", (role) => {
    expect(suggestedProfileKeys(role, allKeys)[0]).toBe("full-stack-product-engineer");
  });

  it.each([
    "Forward deployed AI engineer",
    "Forward-deployed engineer",
    "Solutions engineer",
    "Customer engineer",
    "AI consultant",
    "FDE",
  ])("puts Forward-Deployed AI Engineer first for %s", (role) => {
    expect(suggestedProfileKeys(role, allKeys)[0]).toBe("forward-deployed-ai-engineer");
  });

  it("keeps .NET second for a full-stack .NET role", () => {
    expect(suggestedProfileKeys("Full-stack .NET developer", allKeys).slice(0, 2)).toEqual([
      "full-stack-product-engineer",
      "dotnet-backend-engineer",
    ]);
  });

  it("returns nothing for a blank or unmatched role and ignores unknown keys", () => {
    expect(suggestedProfileKeys("", allKeys)).toEqual([]);
    expect(suggestedProfileKeys("Generalist", allKeys)).toEqual([]);
    expect(suggestedProfileKeys("Security Engineer", ["ai-engineer"])).toEqual([]);
  });

  it("caps suggestions at three profiles", () => {
    expect(suggestedProfileKeys("Cloud Architect and AI/ML Data Lead", allKeys)).toHaveLength(3);
  });
});
