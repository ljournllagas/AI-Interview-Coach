// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from "vitest";

vi.mock("@monaco-editor/react", () => ({
  default: () => null,
  loader: { config: vi.fn() },
}));

vi.mock("next/dynamic", () => ({ default: () => () => null }));

import { configureMonacoLoader } from "./code-editor";

afterEach(() => {
  vi.clearAllMocks();
});

describe("configureMonacoLoader", () => {
  it("points Monaco at the self-hosted bundle path", () => {
    const config = vi.fn();

    configureMonacoLoader({ config });

    expect(config).toHaveBeenCalledWith({ paths: { vs: "/monaco/vs" } });
  });
});
