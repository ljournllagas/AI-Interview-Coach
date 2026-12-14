// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const state = vi.hoisted(() => ({ signedIn: false }));

vi.mock("next/headers", () => ({
  cookies: async () => ({ has: (name: string) => state.signedIn && name === "__Host-interviewcoach" }),
}));

import NotFound from "./not-found";

afterEach(cleanup);

describe("root not-found page", () => {
  it("opens_the_page_with_a_single_top_level_heading", async () => {
    state.signedIn = false;
    render(await NotFound());

    const heading = screen.getByRole("heading", { level: 1 });

    expect(heading.textContent).toBe("This page doesn't exist");
    expect(screen.queryAllByRole("heading", { level: 1 })).toHaveLength(1);
  });

  it("offers_a_signed_out_reader_the_dashboard_and_sign_in", async () => {
    state.signedIn = false;
    render(await NotFound());

    expect(screen.getByRole("link", { name: "Go to the dashboard" }).getAttribute("href")).toBe(
      "/",
    );
    expect(screen.getByRole("link", { name: "Sign in" }).getAttribute("href")).toBe("/signin");
  });

  it("never_asks_a_signed_in_reader_to_sign_in", async () => {
    state.signedIn = true;
    render(await NotFound());

    expect(screen.queryByRole("link", { name: "Sign in" })).toBeNull();
    expect(screen.getByRole("link", { name: "Interview history" }).getAttribute("href")).toBe(
      "/interviews",
    );
  });
});
