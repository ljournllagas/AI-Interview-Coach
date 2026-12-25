// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import { Button } from "./button";

afterEach(cleanup);

describe("Button pressed state", () => {
  it("gives a pressed outline button a selected look from existing tokens", () => {
    render(
      <Button variant="outline" aria-pressed>
        Strong
      </Button>,
    );
    const button = screen.getByRole("button", { name: "Strong" });
    expect(button.getAttribute("aria-pressed")).toBe("true");
    for (const token of [
      "aria-pressed:border-primary",
      "aria-pressed:bg-primary-subtle",
      "aria-pressed:inset-ring-1",
      "aria-pressed:inset-ring-primary",
    ]) {
      expect(button.classList.contains(token)).toBe(true);
    }
  });

  it("leaves other variants' pressed look to the caller", () => {
    render(<Button aria-pressed>All</Button>);
    expect(screen.getByRole("button", { name: "All" }).className).not.toContain("aria-pressed:");
  });
});
