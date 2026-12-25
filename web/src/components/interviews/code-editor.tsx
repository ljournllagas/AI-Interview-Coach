"use client";

import dynamic from "next/dynamic";
import { useCallback, useId, useMemo, useSyncExternalStore } from "react";

import {
  defineMonacoThemes,
  monacoThemeNames,
  type MonacoThemeName,
} from "@/lib/code-editor-theme";
import { themeChangeEvent } from "@/lib/theme-preference";

const monacoLoaderConfig = { paths: { vs: "/monaco/vs" } } as const;

/** Monaco ships its AMD bundle under public/monaco so the CSP can stay self-only. */
export function configureMonacoLoader(loader: {
  config: (config: { paths: { vs: string } }) => void;
}) {
  loader.config({ paths: monacoLoaderConfig.paths });
}

const MonacoEditor = dynamic(
  () =>
    import("@monaco-editor/react").then((mod) => {
      if (mod.loader) configureMonacoLoader(mod.loader);
      return mod.default;
    }),
  {
    ssr: false,
    loading: () => <EditorLoading />,
  },
);

function EditorLoading() {
  return (
    <div
      role="status"
      className="grid h-72 place-items-center rounded-field border border-border-control bg-surface text-sm text-text-secondary"
    >
      Loading code editor…
    </div>
  );
}

function subscribeToTheme(onChange: () => void) {
  window.addEventListener(themeChangeEvent, onChange);
  const query = window.matchMedia("(prefers-color-scheme: dark)");
  query.addEventListener("change", onChange);

  return () => {
    window.removeEventListener(themeChangeEvent, onChange);
    query.removeEventListener("change", onChange);
  };
}

export function resolvedMonacoTheme(): MonacoThemeName {
  if (typeof document === "undefined") return monacoThemeNames.light;
  const preference = document.documentElement.dataset.theme;
  if (preference === "dark") return monacoThemeNames.dark;
  if (preference === "light") return monacoThemeNames.light;

  return window.matchMedia("(prefers-color-scheme: dark)").matches
    ? monacoThemeNames.dark
    : monacoThemeNames.light;
}

/**
 * Monaco keeps Tab for indentation, so keyboard users need the tab-focus toggle to leave.
 * Monaco binds it to Ctrl+M, and to Ctrl+Shift+M on macOS (toggleTabFocusMode).
 */
export const codeEditorKeyboardHelp = "To leave the editor, press Ctrl+M (Mac: Ctrl+Shift+M), then Tab.";

/** Browser-only Monaco editor for C# answers; Monaco is dynamically imported on the client. */
export function CodeEditor({
  value,
  onChange,
  label,
  describedBy,
  readOnly = false,
  height = "20rem",
  revision = 0,
  language = "csharp",
  path,
}: {
  value: string;
  onChange: (value: string) => void;
  label: string;
  describedBy?: string;
  readOnly?: boolean;
  height?: string;
  revision?: number;
  language?: "csharp" | "python";
  path?: string;
}) {
  const editorPath = path ?? (language === "python" ? "answer.py" : "answer.cs");
  const helpId = `${useId()}-keyboard-help`;
  const describedByIds = describedBy ? `${describedBy} ${helpId}` : helpId;
  const theme = useSyncExternalStore(
    subscribeToTheme,
    resolvedMonacoTheme,
    () => monacoThemeNames.light,
  );
  const options = useMemo(
    () => ({
      readOnly,
      ariaLabel: label,
      minimap: { enabled: false },
      fontSize: 14,
      tabSize: 4,
      wordWrap: "on" as const,
      scrollBeyondLastLine: false,
      automaticLayout: true,
      renderLineHighlight: "line" as const,
      bracketPairColorization: { enabled: false },
      padding: { top: 12, bottom: 12 },
    }),
    [label, readOnly],
  );
  const handleMount = useCallback(
    (editor: { getDomNode: () => HTMLElement | null }) => {
      editor
        .getDomNode()
        ?.querySelector("textarea")
        ?.setAttribute("aria-describedby", describedByIds);
    },
    [describedByIds],
  );

  return (
    <div className="flex flex-col gap-1.5">
      <div
        role="group"
        aria-label={label}
        aria-describedby={describedByIds}
        className="overflow-hidden rounded-field border border-border-control bg-surface focus-within:ring-2 focus-within:ring-[var(--color-focus-ring)]"
      >
        <MonacoEditor
          key={revision}
          height={height}
          language={language}
          defaultLanguage={language}
          path={editorPath}
          value={value}
          theme={theme}
          beforeMount={defineMonacoThemes}
          onChange={(next) => onChange(next ?? "")}
          onMount={handleMount}
          loading={<EditorLoading />}
          options={options}
        />
      </div>
      <p id={helpId} className="text-sm leading-relaxed text-text-muted">
        {codeEditorKeyboardHelp}
      </p>
    </div>
  );
}
