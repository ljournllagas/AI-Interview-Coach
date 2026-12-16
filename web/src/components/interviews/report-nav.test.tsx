// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import { ReportNav, ReportRailNav } from "./report-nav";

afterEach(cleanup);

describe("ReportNav", () => {
  it("lists_every_section_and_marks_the_first_current", () => {
    render(<ReportNav />);

    const select = document.getElementById("report-section") as HTMLSelectElement;

    expect(select.value).toBe("report-score");
    expect(select.querySelectorAll("option")).toHaveLength(7);
    expect(screen.getByRole("navigation", { name: "Report sections" })).toBeTruthy();
    expect(screen.getByRole("link", { name: "Score" }).getAttribute("aria-current")).toBe(
      "location",
    );
    expect(screen.getByRole("link", { name: "Study prompt" }).getAttribute("href")).toBe(
      "#report-study",
    );
  });

  it("keeps_the_tablet_section_bar_on_one_row_without_hiding_links", () => {
    render(<ReportNav />);

    const nav = screen.getByRole("navigation", { name: "Report sections" });

    expect(nav.className).toContain("flex-nowrap");
    expect(nav.className).toContain("overflow-x-auto");
    expect(nav.className).not.toContain("flex-wrap");
  });

  it("opens_the_transcript_disclosure_before_jumping_to_it", () => {
    render(
      <>
        <ReportNav />
        <details id="report-transcript">
          <summary>Transcript</summary>
        </details>
      </>,
    );

    fireEvent.click(screen.getByRole("link", { name: "Transcript" }));

    expect((document.getElementById("report-transcript") as HTMLDetailsElement).open).toBe(true);
  });

  it("opens_the_question_disclosure_that_sits_inside_the_jump_target", () => {
    render(
      <>
        <ReportRailNav questions={[{ id: "review-turn-3", label: "Question 3" }]} />
        <ul>
          <li id="review-turn-3">
            <details>
              <summary>Question 3</summary>
            </details>
          </li>
        </ul>
      </>,
    );

    fireEvent.click(screen.getByRole("link", { name: "Question 3" }));

    const disclosure = document.querySelector<HTMLDetailsElement>("#review-turn-3 details");
    expect(disclosure?.open).toBe(true);
  });

  it("re-opens_a_disclosure_for_a_hash_only_jump", () => {
    window.location.hash = "#review-turn-3";
    render(
      <>
        <ReportNav />
        <ul>
          <li id="review-turn-3">
            <details>
              <summary>Question 3</summary>
            </details>
          </li>
        </ul>
      </>,
    );

    fireEvent(window, new HashChangeEvent("hashchange"));

    const disclosure = document.querySelector<HTMLDetailsElement>("#review-turn-3 details");
    expect(disclosure?.open).toBe(true);
    window.location.hash = "";
  });
});
