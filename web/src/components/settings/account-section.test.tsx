// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { AccountSection } from "./account-section";

vi.mock("next/navigation", () => ({
  useRouter: () => ({ push: vi.fn(), refresh: vi.fn() }),
}));

afterEach(cleanup);

describe("AccountSection", () => {
  it("shows email, export link, sign out and delete account", () => {
    render(<AccountSection email="dev@example.com" />);

    expect(screen.getByText("dev@example.com")).toBeTruthy();
    expect(screen.getByRole("link", { name: "Export my data" }).getAttribute("href")).toBe(
      "/api/v1/account/export",
    );
    expect(screen.getByRole("button", { name: "Sign out" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Delete account" })).toBeTruthy();
  });
});
