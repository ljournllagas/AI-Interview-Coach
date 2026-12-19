// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from "vitest";

vi.mock("@monaco-editor/react", () => ({
  default: () => null,
  loader: { config: vi.fn() },
}));

vi.mock("next/dynamic", () => ({ default: () => () => null }));

import { configureMonacoLoader, resolvedMonacoTheme } from "./code-editor";

afterEach(() => {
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
