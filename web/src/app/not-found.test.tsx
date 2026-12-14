// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import NotFound from "./not-found";

afterEach(cleanup);

describe("root not-found page", () => {
  it("opens_the_page_with_a_single_top_level_heading", () => {
    render(<NotFound />);

    const heading = screen.getByRole("heading", { level: 1 });

    expect(heading.textContent).toBe("This page doesn't exist");
    expect(screen.queryAllByRole("heading", { level: 1 })).toHaveLength(1);
  });

  it("offers_both_ways_back", () => {
    render(<NotFound />);

    expect(screen.getByRole("link", { name: "Go to the dashboard" }).getAttribute("href")).toBe(
      "/",
    );
    expect(screen.getByRole("link", { name: "Sign in" }).getAttribute("href")).toBe("/signin");
  });
});
