import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

import { describe, expect, it } from "vitest";

const css = readFileSync(fileURLToPath(new URL("./tokens.css", import.meta.url)), "utf8");

function block(start: string): Record<string, string> {
  const from = css.indexOf(start);
  if (from < 0) throw new Error(`missing block ${start}`);

  const body = css.slice(from, css.indexOf("\n}", from));
  const tokens: Record<string, string> = {};
  for (const [, name, value] of body.matchAll(/--color-([a-z-]+):\s*(#[0-9A-Fa-f]{6})/g)) {
    tokens[name] = value;
  }

  return tokens;
}

const luminance = (hex: string): number => {
  const channels = [1, 3, 5].map((at) => parseInt(hex.slice(at, at + 2), 16) / 255);
  const [red, green, blue] = channels.map((value) =>
    value <= 0.04045 ? value / 12.92 : Math.pow((value + 0.055) / 1.055, 2.4),
  );

  return 0.2126 * red + 0.7152 * green + 0.0722 * blue;
};

const contrast = (one: string, other: string): number => {
  const [dark, light] = [luminance(one), luminance(other)].sort((a, b) => a - b);

  return (light + 0.05) / (dark + 0.05);
};

const tint = (color: string, surface: string, alpha: number): string => {
  const channels = (hex: string) => [1, 3, 5].map((at) => parseInt(hex.slice(at, at + 2), 16));
  const over = channels(surface);

  return `#${channels(color)
    .map((value, index) => Math.round(value * alpha + over[index] * (1 - alpha)))
    .map((value) => value.toString(16).padStart(2, "0"))
    .join("")}`;
};

const themes = {
  light: block(":root {"),
  dark: block("[data-theme=dark] {"),
};

describe("design tokens", () => {
  it("keeps the control edge visible on every surface in both themes", () => {
    for (const [theme, tokens] of Object.entries(themes)) {
      for (const surface of ["surface", "background"]) {
        const ratio = contrast(tokens["border-control"], tokens[surface]);
        expect(ratio, `${theme} border-control on ${surface}`).toBeGreaterThanOrEqual(3);
      }
    }
  });

  it("keeps success text readable on its own ten percent tint", () => {
    for (const [theme, tokens] of Object.entries(themes)) {
      for (const surface of ["surface", "background"]) {
        const ratio = contrast(tokens["success"], tint(tokens["success"], tokens[surface], 0.1));
        expect(ratio, `${theme} success on ${surface}`).toBeGreaterThanOrEqual(4.5);
      }
    }
  });

  it("keeps body text readable on every canvas in both themes", () => {
    for (const [theme, tokens] of Object.entries(themes)) {
      for (const foreground of ["text-primary", "text-secondary", "text-muted"]) {
        for (const canvas of ["background", "surface", "surface-raised"]) {
          const ratio = contrast(tokens[foreground], tokens[canvas]);
          expect(ratio, `${theme} ${foreground} on ${canvas}`).toBeGreaterThanOrEqual(4.5);
        }
      }
    }
  });

  it("uses the v4 stagecraft radii and display scale", () => {
    expect(css).toContain("--radius-control: 12px;");
    expect(css).toContain("--radius-card: 20px;");
    expect(css).toContain("--radius-dialog: 24px;");
  });
});
