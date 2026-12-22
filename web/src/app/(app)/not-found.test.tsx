// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import AppNotFound from "./not-found";

afterEach(cleanup);

describe("in-shell not-found page", () => {
  it("renders a single neutral heading and neutral workspace recovery links", () => {
    render(<AppNotFound />);

    const headings = screen.getAllByRole("heading", { level: 1 });
    expect(headings).toHaveLength(1);
    expect(headings[0].textContent).toBe("This page doesn't exist");
    expect(
      screen.getByText(
        "The page you asked for was moved, deleted or never existed. Your dashboard, study workspaces and practice history are still here.",
      ),
    ).toBeTruthy();
    expect(screen.queryByText(/The interview or document/)).toBeNull();
    expect(screen.queryByRole("link", { name: "Start a new interview" })).toBeNull();

    const dashboard = screen.getByRole("link", { name: "Go to the dashboard" });
    const interviews = screen.getByRole("link", { name: "Interview history" });
    const study = screen.getByRole("link", { name: "Study" });

    expect(dashboard.getAttribute("href")).toBe("/");
    expect(interviews.getAttribute("href")).toBe("/interviews");
    expect(study.getAttribute("href")).toBe("/study");

    for (const link of [dashboard, interviews, study]) {
      expect(link.className).toContain("h-11");
      expect(link.className).toContain("focus-visible:ring-2");
    }
    const classes = (link: HTMLElement) => link.className.split(/\s+/);
    expect(classes(dashboard)).toContain("bg-primary");
    expect(classes(interviews)).toContain("border-border-control");
    expect(classes(interviews)).not.toContain("bg-primary");
    expect(classes(study)).toContain("border-border-control");
    expect(classes(study)).not.toContain("bg-primary");
  });
});
