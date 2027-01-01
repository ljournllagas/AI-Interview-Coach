// @vitest-environment jsdom
import { cleanup, render, screen, within } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import type { LearningLevel } from "@/lib/career-profiles/types";
import type { ReadinessAction, ReadinessRequirement, ReadinessView } from "@/lib/progress/types";

import { ReadinessCard } from "./readiness-card";

afterEach(cleanup);

function requirement(overrides: Partial<ReadinessRequirement> = {}): ReadinessRequirement {
  return {
    key: "interviews",
    state: "not_met",
    current: 1,
    target: 3,
    clearParts: null,
    action: null,
    ...overrides,
  };
}

function view(overrides: Partial<ReadinessView> = {}): ReadinessView {
  return {
    careerProfileKey: "ai-engineer",
    targetLevel: "senior",
    rubricVersion: "1",
    state: "some_open",
    met: 2,
    total: 5,
    requirements: [requirement()],
    windowDays: 120,
    computedAt: "2026-12-26T00:00:00Z",
    rubricChanged: false,
    ...overrides,
  };
}

function show(overrides: Partial<ReadinessView> = {}, level: LearningLevel = "senior") {
  return render(<ReadinessCard view={view(overrides)} level={level} />);
}

const rows = () => within(screen.getByRole("list", { name: "Requirements" })).getAllByRole("listitem");

const action = (type: ReadinessAction["type"]) => ({
  type,
  competencyKey: "ai.retrieval-search",
  competencyName: "Retrieval",
  dimensionKey: "depth",
  dimensionName: "Technical depth",
  interviewId: "i9",
});

describe("ReadinessCard", () => {
  it.each([
    ["not_enough_evidence", "Not enough evidence yet"],
    ["some_open", "2 of 5 requirements met"],
    ["all_met", "All requirements met"],
  ] as const)("states_%s", (state, text) => {
    show({ state });

    expect(screen.getByRole("heading", { name: "Interview readiness" })).toBeTruthy();
    expect(screen.getByText(text)).toBeTruthy();
  });

  it("names_each_row_and_its_state_in_words", () => {
    show({
      requirements: [
        requirement({ state: "met", current: 3 }),
        requirement({ key: "score", state: "not_met", current: 7, target: 7.5 }),
        requirement({ key: "coverage", state: "no_data", current: null, target: 80 }),
        requirement({ key: "weak_skills", state: "not_met", current: 2, target: 0 }),
        requirement({ key: "behavioral", state: "not_met", current: 1, target: 2, clearParts: 3 }),
      ],
    });

    expect(rows().map((row) => row.textContent)).toEqual([
      "Assessed InterviewsMet3 of 3",
      "ScoreNot met7.0 of 7.5",
      "CoverageNo dataTarget 80%",
      "Weak skillsNot met2 weak, target 0",
      "Behavioral answersNot met1 of 2 · 3 of 4 parts clear in the newest answer",
    ]);
  });

  it("formats_a_coverage_value_and_a_row_without_a_score", () => {
    show({
      requirements: [
        requirement({ key: "coverage", state: "met", current: 85, target: 80 }),
        requirement({ key: "score", state: "no_data", current: null, target: 6 }),
      ],
    });

    expect(rows().map((row) => row.textContent)).toEqual([
      "CoverageMet85% of 80%",
      "ScoreNo dataTarget 6.0",
    ]);
  });

  const query = "/interviews/new?profile=ai-engineer&level=senior&mode=interview";

  it.each([
    ["interview", "Complete a senior Interview", query],
    ["practice_dimension", "Practice Technical depth", "/interviews/i9"],
    [
      "competency_evidence",
      "Get evidence for Retrieval",
      `${query}&competency=ai.retrieval-search`,
    ],
    ["competency_practice", "Practice Retrieval", `${query}&competency=ai.retrieval-search`],
    ["behavioral_interview", "Do an Interview of 30 minutes or more", `${query}&duration=30`],
  ] as const)("links_the_%s_action", (type, name, href) => {
    show({ requirements: [requirement({ action: action(type) })] });

    expect(screen.getByRole("link", { name }).getAttribute("href")).toBe(href);
  });

  it.each([
    ["junior", "Complete a junior Interview"],
    ["mid", "Complete a mid-level Interview"],
    ["architect", "Complete an architect Interview"],
  ] as const)("names_the_%s_level_in_an_action", (level, name) => {
    show({ targetLevel: level, requirements: [requirement({ action: action("interview") })] }, level);

    expect(screen.getByRole("link", { name })).toBeTruthy();
  });

  it("says_what_it_is_built_from_and_promises_nothing", () => {
    const { container } = show({
      // Not the server's 120, so the text has to come from the view.
      windowDays: 90,
      requirements: [
        requirement({ action: action("interview") }),
        requirement({ key: "score", current: 7, target: 7.5 }),
      ],
    });

    expect(
      screen.getByText(
        "Built from your assessed Interviews and drills at this level in the last 90 days. It is not a hiring prediction.",
      ),
    ).toBeTruthy();
    expect(container.textContent).not.toMatch(/%|Ready to apply|You will pass/);
    expect(screen.queryByText(/new rubric/)).toBeNull();
  });

  it("says_that_old_rubric_interviews_do_not_count", () => {
    show({ rubricChanged: true });

    expect(
      screen.getByText(
        "This profile has a new rubric. Interviews scored with the old rubric do not count.",
      ),
    ).toBeTruthy();
  });

  it("R27 folds the requirements and levels only while there is not enough evidence", () => {
    const { unmount } = show({ state: "not_enough_evidence", rubricChanged: true });

    const details = screen.getByText("See the requirements").closest("details") as HTMLDetailsElement;
    expect(details.open).toBe(false);
    expect(details.querySelector("nav[aria-label='Readiness level']")).toBeTruthy();
    expect(details.querySelector("ul[aria-label='Requirements']")).toBeTruthy();
    for (const text of ["Not enough evidence yet", /^Built from your assessed/, /new rubric/]) {
      expect(details.contains(screen.getByText(text))).toBe(false);
    }

    unmount();
    show({ state: "some_open" });
    expect(screen.queryByText("See the requirements")).toBeNull();
  });

  it("offers_the_four_levels_and_marks_the_shown_one", () => {
    show();

    const links = within(screen.getByRole("navigation", { name: "Readiness level" })).getAllByRole(
      "link",
    );
    expect(links.map((link) => [link.textContent, link.getAttribute("href")])).toEqual([
      ["Junior", "/progress?profile=ai-engineer&level=junior"],
      ["Mid-level", "/progress?profile=ai-engineer&level=mid"],
      ["Senior", "/progress?profile=ai-engineer&level=senior"],
      ["Architect", "/progress?profile=ai-engineer&level=architect"],
    ]);
    expect(links.map((link) => link.getAttribute("aria-current"))).toEqual([
      null,
      null,
      "true",
      null,
    ]);
  });
});
