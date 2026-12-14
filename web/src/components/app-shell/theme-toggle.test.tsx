// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, expect, it, vi } from "vitest";

import { ThemeToggle } from "./header";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

beforeEach(() => {
  vi.stubGlobal("matchMedia", (query: string) => ({
    matches: false,
    media: query,
    addEventListener: vi.fn(),
    removeEventListener: vi.fn(),
  }));
  document.documentElement.dataset.theme = "light";
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

it("exposes_the_theme_the_toggle_would_switch_away_from", () => {
  render(<ThemeToggle localOnly />);
  const toggle = screen.getByRole("switch", { name: "Dark theme" });

  expect(toggle.getAttribute("aria-checked")).toBe("false");

  fireEvent.click(toggle);

  expect(toggle.getAttribute("aria-checked")).toBe("true");
});
