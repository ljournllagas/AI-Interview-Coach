// @vitest-environment jsdom
import { render, screen, waitFor } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import { useNavPending } from "@/lib/nav-pending";

const state = vi.hoisted(() => ({ pending: false }));

vi.mock("next/link", () => ({
  useLinkStatus: () => ({ pending: state.pending }),
}));

import { NavPending } from "./nav-pending";

function ShellProbe() {
  return <span data-testid="shell-pending">{String(useNavPending())}</span>;
}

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

  it("tells the shell the route is loading until the link settles", async () => {
    state.pending = true;
    const { unmount } = render(
      <>
        <NavPending />
        <ShellProbe />
      </>,
    );

    await waitFor(() => expect(screen.getByTestId("shell-pending").textContent).toBe("true"));

    unmount();

    expect(screen.queryByTestId("shell-pending")).toBeNull();
  });
});
