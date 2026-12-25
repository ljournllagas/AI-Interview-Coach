// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

vi.mock("@monaco-editor/react", () => ({
  default: () => null,
  loader: { config: vi.fn() },
}));

vi.mock("next/dynamic", () => ({ default: () => () => null }));

import {
  CodeEditor,
  codeEditorKeyboardHelp,
  configureMonacoLoader,
  resolvedMonacoTheme,
} from "./code-editor";

afterEach(() => {
  cleanup();
  vi.clearAllMocks();
  vi.unstubAllGlobals();
  delete document.documentElement.dataset.theme;
});

describe("configureMonacoLoader", () => {
  it("points Monaco at the self-hosted bundle path", () => {
    const config = vi.fn();

    configureMonacoLoader({ config });

    expect(config).toHaveBeenCalledWith({ paths: { vs: "/monaco/vs" } });
  });
});

describe("resolvedMonacoTheme", () => {
  it("maps explicit and system themes to the studio token themes", () => {
    vi.stubGlobal("matchMedia", () => ({ matches: false }));
    document.documentElement.dataset.theme = "light";
    expect(resolvedMonacoTheme()).toBe("studio-light");

    document.documentElement.dataset.theme = "dark";
    expect(resolvedMonacoTheme()).toBe("studio-dark");

    document.documentElement.dataset.theme = "system";
    vi.stubGlobal("matchMedia", () => ({ matches: true }));
    expect(resolvedMonacoTheme()).toBe("studio-dark");

    vi.stubGlobal("matchMedia", () => ({ matches: false }));
    expect(resolvedMonacoTheme()).toBe("studio-light");
  });
});

describe("CodeEditor keyboard help", () => {
  it("shows how to leave the editor and links it to the editor group", () => {
    vi.stubGlobal("matchMedia", () => ({
      matches: false,
      addEventListener: vi.fn(),
      removeEventListener: vi.fn(),
    }));
    render(<CodeEditor value="" onChange={() => undefined} label="Answer code" describedBy="extra" />);

    const help = screen.getByText(codeEditorKeyboardHelp);
    expect(codeEditorKeyboardHelp).toContain("Ctrl+M");
    expect(codeEditorKeyboardHelp).toContain("Ctrl+Shift+M");
    const group = screen.getByRole("group", { name: "Answer code" });
    expect(group.getAttribute("aria-describedby")).toBe(`extra ${help.id}`);
  });

  it("describes the editor with the help alone when no description is passed", () => {
    vi.stubGlobal("matchMedia", () => ({
      matches: false,
      addEventListener: vi.fn(),
      removeEventListener: vi.fn(),
    }));
    render(<CodeEditor value="" onChange={() => undefined} label="Answer code" />);
    const help = screen.getByText(codeEditorKeyboardHelp);
    expect(screen.getByRole("group", { name: "Answer code" }).getAttribute("aria-describedby")).toBe(
      help.id,
    );
  });
});
