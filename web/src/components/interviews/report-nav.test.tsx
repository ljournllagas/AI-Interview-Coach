// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import { ReportNav } from "./report-nav";

afterEach(cleanup);

describe("ReportNav", () => {
  it("lists_every_section_and_marks_the_first_current", () => {
    render(<ReportNav />);

    const select = document.getElementById("report-section") as HTMLSelectElement;

    expect(select.value).toBe("report-score");
    expect(select.querySelectorAll("option")).toHaveLength(6);
    expect(screen.getByRole("navigation", { name: "Report sections" })).toBeTruthy();
    expect(screen.getByRole("link", { name: "Score" }).getAttribute("aria-current")).toBe(
      "location",
    );
  });
});
