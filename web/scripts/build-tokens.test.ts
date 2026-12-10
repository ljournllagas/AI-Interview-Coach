import { readFileSync } from "node:fs";
import { describe, expect, it } from "vitest";

import { renderTokens } from "./build-tokens.mjs";

const tokensUrl = new URL("../../docs/design-tokens.json", import.meta.url);
const committedUrl = new URL("../src/app/tokens.css", import.meta.url);

const tokens = JSON.parse(readFileSync(tokensUrl, "utf8"));
const css = renderTokens(tokens);
const committed = readFileSync(committedUrl, "utf8");

function leaves(value: unknown, prefix: string[] = []): Array<[string, string]> {
  if (value === null || typeof value !== "object") return [[prefix.join("."), String(value)]];

  return Object.entries(value as Record<string, unknown>).flatMap(([key, child]) => leaves(child, [...prefix, key]));
}

describe("build-tokens", () => {
  it("generated_css_matches_committed", () => {
    expect(css).toBe(committed);
  });

  it("emits_every_leaf_value", () => {
    const groups: Array<[string, Record<string, unknown>, (key: string) => boolean]> = [
      ["color.palette", tokens.color.palette, () => true],
      ["color.semantic.light", tokens.color.semantic.light, () => true],
      ["color.semantic.dark", tokens.color.semantic.dark, () => true],
      ["spacing.scale", tokens.spacing.scale, () => true],
      ["radius", tokens.radius, () => true],
      ["shadows", tokens.shadows, (key) => key !== "guidance"],
    ];

    for (const [name, group, include] of groups) {
      for (const [path, value] of leaves(group, [name])) {
        if (!include(path.split(".").pop() ?? "")) continue;
        expect(css).toContain(value);
      }
    }

    expect(css).not.toContain(tokens.shadows.guidance);
  });

  it("emits_dark_tokens_in_both_dark_selectors", () => {
    const dark = css.slice(css.indexOf("[data-theme=dark]"));
    const media = dark.slice(dark.indexOf("@media"));

    for (const value of Object.values(tokens.color.semantic.dark as Record<string, string>)) {
      expect(dark).toContain(value);
      expect(media).toContain(value);
    }
  });
});
