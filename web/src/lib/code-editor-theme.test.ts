import { describe, expect, it, vi } from "vitest";

import {
  contrastRatio,
  defineMonacoThemes,
  monacoThemeNames,
  monacoTokenColors,
  studioMonacoThemes,
} from "./code-editor-theme";

describe("studio Monaco themes", () => {
  it("uses the app surfaces as editor backgrounds", () => {
    expect(studioMonacoThemes.light.colors["editor.background"]).toBe("#FFFFFF");
    expect(studioMonacoThemes.dark.colors["editor.background"]).toBe("#0B1310");
    expect(studioMonacoThemes.light.base).toBe("vs");
    expect(studioMonacoThemes.dark.base).toBe("vs-dark");
  });

  it("keeps comment and syntax colours at AA contrast in both themes", () => {
    for (const mode of ["light", "dark"] as const) {
      const palette = monacoTokenColors[mode];
      for (const role of ["comment", "keyword", "string", "number", "type", "function", "foreground"] as const) {
        const ratio = contrastRatio(palette[role], palette.background);
        expect(ratio, `${mode} ${role} contrast`).toBeGreaterThanOrEqual(4.5);
      }
    }

    // Dark comments target 6:1 as well as the 4.5:1 AA floor.
    expect(
      contrastRatio(monacoTokenColors.dark.comment, monacoTokenColors.dark.background),
    ).toBeGreaterThanOrEqual(6);
    expect(
      contrastRatio(monacoTokenColors.light.comment, monacoTokenColors.light.background),
    ).toBeGreaterThanOrEqual(4.5);
  });

  it("defines the comment token rule from the accessible palette", () => {
    for (const mode of ["light", "dark"] as const) {
      const commentRules = studioMonacoThemes[mode].rules.filter(
        (rule) => rule.token === "comment" || rule.token === "comment.doc",
      );
      expect(commentRules.length).toBeGreaterThanOrEqual(1);
      for (const rule of commentRules) {
        expect(rule.foreground).toBe(monacoTokenColors[mode].comment);
      }
    }
  });

  it("registers both custom themes before mount", () => {
    const defineTheme = vi.fn();

    defineMonacoThemes({ editor: { defineTheme } });

    expect(defineTheme).toHaveBeenCalledWith(monacoThemeNames.light, studioMonacoThemes.light);
    expect(defineTheme).toHaveBeenCalledWith(monacoThemeNames.dark, studioMonacoThemes.dark);
    expect(monacoThemeNames).toEqual({ light: "studio-light", dark: "studio-dark" });
  });
});
