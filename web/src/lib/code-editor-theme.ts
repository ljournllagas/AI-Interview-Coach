import type { editor } from "monaco-editor";

export const monacoThemeNames = {
  light: "studio-light",
  dark: "studio-dark",
} as const;

export type MonacoThemeName = (typeof monacoThemeNames)[keyof typeof monacoThemeNames];

/** Syntax colours stay on the Signal Studio tokens and clear WCAG AA on the editor surface. */
export const monacoTokenColors = {
  light: {
    background: "#FFFFFF",
    foreground: "#0A1512",
    comment: "#5C6E68",
    keyword: "#057C6E",
    string: "#276B2B",
    number: "#8F5300",
    type: "#076079",
    function: "#4338CA",
  },
  dark: {
    background: "#0B1310",
    foreground: "#EFFCF6",
    comment: "#8FA59E",
    keyword: "#3DEBB0",
    string: "#5BE58C",
    number: "#FFC24B",
    type: "#5AC8FA",
    function: "#A5B4FC",
  },
} as const;

const rulesFor = (colors: (typeof monacoTokenColors)["light"] | (typeof monacoTokenColors)["dark"]) => [
  { token: "comment", foreground: colors.comment, fontStyle: "italic" },
  { token: "comment.doc", foreground: colors.comment, fontStyle: "italic" },
  { token: "keyword", foreground: colors.keyword },
  { token: "keyword.control", foreground: colors.keyword },
  { token: "string", foreground: colors.string },
  { token: "string.escape", foreground: colors.string },
  { token: "number", foreground: colors.number },
  { token: "type", foreground: colors.type },
  { token: "type.identifier", foreground: colors.type },
  { token: "predefined", foreground: colors.type },
  { token: "annotation", foreground: colors.type },
  { token: "function", foreground: colors.function },
  { token: "identifier", foreground: colors.foreground },
  { token: "variable", foreground: colors.foreground },
  { token: "delimiter", foreground: colors.foreground },
  { token: "operator", foreground: colors.foreground },
];

export const studioMonacoThemes: Record<"light" | "dark", editor.IStandaloneThemeData> = {
  light: {
    base: "vs",
    inherit: true,
    rules: rulesFor(monacoTokenColors.light),
    colors: {
      "editor.background": monacoTokenColors.light.background,
      "editor.foreground": monacoTokenColors.light.foreground,
      "editorLineNumber.foreground": "#5C6E68",
      "editorLineNumber.activeForeground": monacoTokenColors.light.foreground,
      "editor.lineHighlightBackground": "#F3F4EE",
      "editor.selectionBackground": "#057C6E33",
      "editor.inactiveSelectionBackground": "#057C6E1F",
      "editorCursor.foreground": "#057C6E",
      "editorGutter.background": monacoTokenColors.light.background,
      "editorWidget.background": monacoTokenColors.light.background,
      "editorWidget.border": "#D6DDD5",
      "editorIndentGuide.background1": "#E2E9E5",
      "editorIndentGuide.activeBackground1": "#C4D0C8",
      "editorBracketMatch.background": "#057C6E1F",
      "editorBracketMatch.border": "#057C6E",
      "editorBracketHighlight.foreground1": "#057C6E",
      "editorBracketHighlight.foreground2": "#076079",
      "editorBracketHighlight.foreground3": "#4338CA",
    },
  },
  dark: {
    base: "vs-dark",
    inherit: true,
    rules: rulesFor(monacoTokenColors.dark),
    colors: {
      "editor.background": monacoTokenColors.dark.background,
      "editor.foreground": monacoTokenColors.dark.foreground,
      "editorLineNumber.foreground": "#8FA59E",
      "editorLineNumber.activeForeground": monacoTokenColors.dark.foreground,
      "editor.lineHighlightBackground": "#101B17",
      "editor.selectionBackground": "#3DEBB033",
      "editor.inactiveSelectionBackground": "#3DEBB01F",
      "editorCursor.foreground": "#3DEBB0",
      "editorGutter.background": monacoTokenColors.dark.background,
      "editorWidget.background": "#101B17",
      "editorWidget.border": "#1E2D28",
      "editorIndentGuide.background1": "#1E2D28",
      "editorIndentGuide.activeBackground1": "#2C4039",
      "editorBracketMatch.background": "#3DEBB01F",
      "editorBracketMatch.border": "#3DEBB0",
      "editorBracketHighlight.foreground1": "#3DEBB0",
      "editorBracketHighlight.foreground2": "#5AC8FA",
      "editorBracketHighlight.foreground3": "#A5B4FC",
    },
  },
};

type MonacoThemeRegistry = {
  editor: {
    defineTheme: (name: string, theme: editor.IStandaloneThemeData) => void;
  };
};

/** Registers both token-derived themes before Monaco mounts the editor. */
export function defineMonacoThemes(monaco: MonacoThemeRegistry) {
  monaco.editor.defineTheme(monacoThemeNames.light, studioMonacoThemes.light);
  monaco.editor.defineTheme(monacoThemeNames.dark, studioMonacoThemes.dark);
}

function channel(value: number): number {
  const normalized = value / 255;
  return normalized <= 0.04045 ? normalized / 12.92 : ((normalized + 0.055) / 1.055) ** 2.4;
}

export function relativeLuminance(hex: string): number {
  const value = hex.replace("#", "");
  const full =
    value.length === 3
      ? value
          .split("")
          .map((part) => `${part}${part}`)
          .join("")
      : value;
  const red = parseInt(full.slice(0, 2), 16);
  const green = parseInt(full.slice(2, 4), 16);
  const blue = parseInt(full.slice(4, 6), 16);

  return 0.2126 * channel(red) + 0.7152 * channel(green) + 0.0722 * channel(blue);
}

export function contrastRatio(foreground: string, background: string): number {
  const first = relativeLuminance(foreground);
  const second = relativeLuminance(background);
  return (Math.max(first, second) + 0.05) / (Math.min(first, second) + 0.05);
}
