// @vitest-environment jsdom
import { render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

const state = vi.hoisted(() => ({ pending: false }));

vi.mock("next/link", () => ({
  useLinkStatus: () => ({ pending: state.pending }),
}));

import { NavPending } from "./nav-pending";

describe("NavPending", () => {
  it("stays invisible while the route is idle", () => {
    state.pending = false;
    const { container } = render(<NavPending />);

    expect(container.firstElementChild?.className).toContain("opacity-0");
  });

  it("shows a pulsing bar while the route loads", () => {
    state.pending = true;
    const { container } = render(<NavPending />);

    expect(container.firstElementChild?.className).toContain("opacity-100");
    expect(container.firstElementChild?.className).toContain("animate-pulse");
    expect(screen.queryByText(/loading/i)).toBeNull();
  });
});
