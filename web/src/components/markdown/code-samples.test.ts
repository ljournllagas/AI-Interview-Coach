import { readdirSync, readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

import { describe, expect, it } from "vitest";

import { profileSampleLanguage, sampleLanguage } from "./code-samples";

const profilesRoot = fileURLToPath(new URL("../../../../content/career-profiles/", import.meta.url));

function latestCodingLanguages(profileKey: string): string[] {
  const versions = readdirSync(`${profilesRoot}${profileKey}`)
    .map((file) => /^v(\d+)\.json$/.exec(file))
    .filter((match): match is RegExpExecArray => match !== null)
    .sort((left, right) => Number(right[1]) - Number(left[1]));
  const latest = JSON.parse(readFileSync(`${profilesRoot}${profileKey}/${versions[0][0]}`, "utf8")) as {
    codingCapabilities?: { language?: string }[];
  };
  return (latest.codingCapabilities ?? []).map((capability) => capability.language ?? "");
}

describe("profileSampleLanguage", () => {
  it("matches the coding-track language of every latest published Career Profile", () => {
    const profileKeys = readdirSync(profilesRoot, { withFileTypes: true })
      .filter((entry) => entry.isDirectory())
      .map((entry) => entry.name);
    expect(profileKeys.length).toBeGreaterThan(0);
    for (const key of profileKeys) {
      const languages = latestCodingLanguages(key).map(sampleLanguage);
      // Full-Stack reads TypeScript although its Coding Lab runs C# (D-169).
      const expected =
        key === "full-stack-product-engineer"
          ? "typescript"
          : languages.length === 1
            ? languages[0]
            : null;
      expect([key, profileSampleLanguage(key)]).toEqual([key, expected]);
    }
  });
});
