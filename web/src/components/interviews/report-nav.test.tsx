// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { SEARCH_NAVIGATE_EVENT } from "@/lib/search/navigation";

import { ReportNav, ReportRailNav } from "./report-nav";

afterEach(() => {
  cleanup();
  window.history.replaceState({}, "", "/");
  Reflect.deleteProperty(HTMLElement.prototype, "scrollIntoView");
  vi.restoreAllMocks();
});

function stubScrollIntoView() {
  const scroll = vi.fn();
  Object.defineProperty(HTMLElement.prototype, "scrollIntoView", {
    value: scroll,
    configurable: true,
    writable: true,
  });
  return scroll;
}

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
    expect(screen.getByRole("link", { name: "Study prompt" }).getAttribute("href")).toBe(
      "#report-study",
    );
  });

  it("lists_sections_in_report_order_for_both_the_picker_and_the_rail", () => {
    const expected = [
      "#report-score",
      "#report-plan",
      "#report-questions",
      // Language & delivery sits inside Dimensions, so it has no entry of its own.
      "#report-dimensions",
      "#report-study",
      "#report-transcript",
    ];
    render(<ReportNav />);

    const select = document.getElementById("report-section") as HTMLSelectElement;
    expect([...select.options].map((option) => `#${option.value}`)).toEqual(expected);
    const nav = screen.getByRole("navigation", { name: "Report sections" });
    expect(
      within(nav)
        .getAllByRole("link")
        .map((link) => link.getAttribute("href")),
    ).toEqual(expected);

    cleanup();
    render(<ReportRailNav questions={[]} />);
    const rail = screen.getByRole("navigation", { name: "Report sections" });
    expect(
      within(rail)
        .getAllByRole("link")
        .map((link) => link.getAttribute("href")),
    ).toEqual(expected);
  });

  it("tracks_the_active_section_from_the_reordered_positions", () => {
    const positions: Record<string, number> = {
      "report-score": 0,
      "report-plan": 50,
      "report-questions": 100,
      "report-dimensions": 130,
      "report-study": 400,
      "report-transcript": 500,
    };
    render(
      <>
        <ReportNav />
        {Object.keys(positions).map((id) => (
          <div key={id} id={id} />
        ))}
      </>,
    );
    for (const [id, top] of Object.entries(positions)) {
      const node = document.getElementById(id) as HTMLElement;
      node.getBoundingClientRect = () =>
        ({ top, bottom: top + 100, left: 0, right: 0, width: 0, height: 100, x: 0, y: top, toJSON: () => ({}) }) as DOMRect;
    }
    fireEvent.scroll(window);

    expect(screen.getByRole("link", { name: "Dimensions" }).getAttribute("aria-current")).toBe(
      "location",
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

  it("focuses_the_score_on_a_fresh_load_with_the_report_score_hash", () => {
    window.history.replaceState({}, "", "/interviews/interview-1#report-score");
    const focus = vi.spyOn(HTMLElement.prototype, "focus");
    const scroll = stubScrollIntoView();
    render(
      <>
        <ReportNav />
        <ReportRailNav questions={[]} />
        <div id="report-score" tabIndex={-1} />
      </>,
    );

    expect(focus).toHaveBeenCalledTimes(1);
    expect(focus).toHaveBeenCalledWith({ preventScroll: true });
    expect(focus.mock.contexts[0]).toBe(document.getElementById("report-score"));
    expect(scroll).toHaveBeenCalled();
    expect(document.activeElement).toBe(document.getElementById("report-score"));
  });

  it("focuses_the_score_on_hashchange_popstate_and_search_navigation", () => {
    window.history.replaceState({}, "", "/interviews/interview-1");
    const focus = vi.spyOn(HTMLElement.prototype, "focus");
    stubScrollIntoView();
    render(
      <>
        <ReportNav />
        <div id="report-score" tabIndex={-1} />
      </>,
    );
    expect(focus).not.toHaveBeenCalled();

    window.history.replaceState({}, "", "/interviews/interview-1#report-score");
    fireEvent(window, new HashChangeEvent("hashchange"));
    expect(focus).toHaveBeenCalledTimes(1);

    focus.mockClear();
    fireEvent(window, new PopStateEvent("popstate"));
    expect(focus).toHaveBeenCalledTimes(1);
    expect(focus).toHaveBeenCalledWith({ preventScroll: true });

    focus.mockClear();
    fireEvent(
      window,
      new CustomEvent(SEARCH_NAVIGATE_EVENT, {
        detail: "/interviews/interview-1#report-score",
      }),
    );
    expect(focus).toHaveBeenCalledTimes(1);
  });

  it("ignores_mismatched_paths_and_hashes_and_missing_targets", () => {
    window.history.replaceState({}, "", "/interviews/interview-1");
    const focus = vi.spyOn(HTMLElement.prototype, "focus");
    render(<ReportNav />);
    expect(focus).not.toHaveBeenCalled();

    fireEvent(
      window,
      new CustomEvent(SEARCH_NAVIGATE_EVENT, {
        detail: "/interviews/other#report-score",
      }),
    );
    window.history.replaceState({}, "", "/interviews/interview-1#report-dimensions");
    fireEvent(window, new HashChangeEvent("hashchange"));
    expect(focus).not.toHaveBeenCalled();

    cleanup();
    focus.mockClear();
    window.history.replaceState({}, "", "/interviews/interview-1#report-score");
    render(
      <>
        <ReportNav />
        <div id="report-score" tabIndex={-1} />
      </>,
    );
    expect(focus).toHaveBeenCalledTimes(1);

    focus.mockClear();
    fireEvent(
      window,
      new CustomEvent(SEARCH_NAVIGATE_EVENT, {
        detail: "/interviews/interview-1#report-dimensions",
      }),
    );
    expect(focus).not.toHaveBeenCalled();
    cleanup();
    focus.mockClear();
    render(<ReportNav />);
    expect(() => {
      fireEvent(
        window,
        new CustomEvent(SEARCH_NAVIGATE_EVENT, {
          detail: "/interviews/interview-1#report-score",
        }),
      );
    }).not.toThrow();
    expect(focus).not.toHaveBeenCalled();
  });

  it("removes_report_score_focus_listeners_on_unmount", () => {
    window.history.replaceState({}, "", "/interviews/interview-1");
    const focus = vi.spyOn(HTMLElement.prototype, "focus");
    stubScrollIntoView();
    const { unmount } = render(
      <>
        <ReportNav />
        <div id="report-score" tabIndex={-1} />
      </>,
    );
    unmount();

    window.history.replaceState({}, "", "/interviews/interview-1#report-score");
    fireEvent(window, new HashChangeEvent("hashchange"));
    fireEvent(window, new PopStateEvent("popstate"));
    fireEvent(
      window,
      new CustomEvent(SEARCH_NAVIGATE_EVENT, {
        detail: "/interviews/interview-1#report-score",
      }),
    );

    expect(focus).not.toHaveBeenCalled();
  });

  it("never_focuses_the_score_from_report_rail_nav_alone", () => {
    window.history.replaceState({}, "", "/interviews/interview-1#report-score");
    const focus = vi.spyOn(HTMLElement.prototype, "focus");
    stubScrollIntoView();
    render(
      <>
        <ReportRailNav questions={[]} />
        <div id="report-score" tabIndex={-1} />
      </>,
    );

    fireEvent(window, new HashChangeEvent("hashchange"));
    fireEvent(window, new PopStateEvent("popstate"));
    fireEvent(
      window,
      new CustomEvent(SEARCH_NAVIGATE_EVENT, {
        detail: "/interviews/interview-1#report-score",
      }),
    );

    expect(focus).not.toHaveBeenCalled();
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
