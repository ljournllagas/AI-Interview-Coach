// @vitest-environment jsdom
import { cleanup, render, screen, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { formatManilaDate } from "@/lib/dates";
import { progressActivityLabels, progressActivityWeekLabel } from "@/lib/progress/activity";
import type {
  ProgressActivityCounts,
  ProgressActivityEvent,
  ProgressActivityType,
  ProgressActivityView,
} from "@/lib/progress/types";

import { groupActivityRows, LearningActivity } from "./learning-activity";

const weekStart = "2026-12-21T00:00:00+08:00";
const weekEnd = "2026-12-28T00:00:00+08:00";
const noteCopy =
  "Your learning actions across all Career Profiles, grouped by week. Activity is not mastery or Proficiency evidence and does not change review scheduling.";

function counts(overrides: Partial<ProgressActivityCounts> = {}): ProgressActivityCounts {
  return {
    reviews: 0,
    lessons: 0,
    quizAttempts: 0,
    quizMisses: 0,
    drillRatings: 0,
    prepBankRatings: 0,
    glossaryRatings: 0,
    practiceDrills: 0,
    codingAttempts: 0,
    interviews: 0,
    total: 0,
    ...overrides,
  };
}

function event(
  type: ProgressActivityType,
  overrides: Partial<ProgressActivityEvent> = {},
): ProgressActivityEvent {
  return {
    id: `${type}:11111111-1111-1111-1111-111111111111`,
    type,
    occurredAt: "2026-12-22T09:00:00Z",
    href: "/review",
    ...overrides,
  };
}

function activity(overrides: Partial<ProgressActivityView> = {}): ProgressActivityView {
  return {
    weekStart,
    weekEnd,
    counts: counts(),
    timeline: [],
    ...overrides,
  };
}

afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("LearningActivity", () => {
  it("renders the heading, note and only an inline error alert when activity is null", () => {
    render(<LearningActivity activity={null} />);

    const section = screen.getByRole("region", { name: "Learning activity" });
    expect(section.getAttribute("aria-label")).toBe("Learning activity");
    expect(screen.getByRole("heading", { name: "Learning activity" })).toBeTruthy();
    expect(screen.getByText(noteCopy)).toBeTruthy();
    const alert = screen.getByRole("alert");
    expect(alert.textContent).toBe(
      "Couldn't load learning activity. Refresh the page to try again.",
    );
    expect(alert.className).toContain("border-danger/30");
    expect(screen.queryByText(/This week \(week of/)).toBeNull();
    expect(screen.queryByRole("list", { name: "This week's activity counts" })).toBeNull();
    expect(screen.queryByRole("heading", { name: "Recent activity" })).toBeNull();
    expect(screen.queryByRole("list", { name: "Recent learning activity" })).toBeNull();
    expect(screen.queryByRole("button")).toBeNull();
    expect(screen.queryByRole("link")).toBeNull();
  });

  it("renders the week label, zero-total copy and keeps the timeline", () => {
    render(
      <LearningActivity
        activity={activity({
          timeline: [event("review_completed", { href: "/review" })],
        })}
      />,
    );

    expect(screen.getByText(progressActivityWeekLabel(weekStart))).toBeTruthy();
    expect(screen.getByText(`This week (week of ${formatManilaDate(weekStart)})`)).toBeTruthy();
    expect(screen.getByRole("region", { name: "Learning activity" }).textContent).not.toContain(
      "Asia/Manila",
    );
    expect(
      screen.getByText(
        "No learning activity logged this week yet. A quick review, study lesson, drill rating or Coding Lab challenge will show up here.",
      ),
    ).toBeTruthy();
    expect(screen.queryByRole("list", { name: "This week's activity counts" })).toBeNull();
    expect(screen.getByRole("heading", { name: "Recent activity" })).toBeTruthy();
    const timeline = screen.getByRole("list", { name: "Recent learning activity" });
    const link = within(timeline).getByRole("link", { name: /Completed a review item/ });
    expect(link.getAttribute("href")).toBe("/review");
  });

  it("uses singular and plural activity copy from the total", () => {
    const { unmount } = render(
      <LearningActivity activity={activity({ counts: counts({ reviews: 1, total: 1 }) })} />,
    );
    expect(screen.getByText("1 activity this week.")).toBeTruthy();
    unmount();

    render(
      <LearningActivity
        activity={activity({ counts: counts({ reviews: 1, lessons: 1, total: 2 }) })}
      />,
    );
    expect(screen.getByText("2 activities this week.")).toBeTruthy();
  });

  it("renders the nine count lines in order with the quiz-miss suffix only when present", () => {
    render(
      <LearningActivity
        activity={activity({
          counts: counts({
            reviews: 1,
            lessons: 2,
            quizAttempts: 3,
            quizMisses: 2,
            drillRatings: 4,
            prepBankRatings: 5,
            glossaryRatings: 6,
            practiceDrills: 7,
            codingAttempts: 8,
            interviews: 9,
            total: 45,
          }),
        })}
      />,
    );

    expect(screen.getByText("45 activities this week.")).toBeTruthy();
    const list = screen.getByRole("list", { name: "This week's activity counts" });
    const items = within(list)
      .getAllByRole("listitem")
      .map((item) => item.textContent);
    expect(items).toEqual([
      "Reviews completed: 1",
      "Lessons completed: 2",
      "Quizzes taken: 3 (2 with missed questions)",
      "Interview Drills rated: 4",
      "Prep Bank questions rated: 5",
      "Glossary terms rated: 6",
      "Practice drills started: 7",
      "Coding Lab attempts: 8",
      "Interviews finished: 9",
    ]);
    expect(list.className).toContain("sm:grid-cols-2");
  });

  it("lists only counts above zero", () => {
    render(
      <LearningActivity
        activity={activity({
          counts: counts({ reviews: 2, codingAttempts: 1, total: 3 }),
        })}
      />,
    );

    const list = screen.getByRole("list", { name: "This week's activity counts" });
    expect(
      within(list)
        .getAllByRole("listitem")
        .map((item) => item.textContent),
    ).toEqual(["Reviews completed: 2", "Coding Lab attempts: 1"]);
    expect(screen.queryByText(/Lessons completed/)).toBeNull();
    expect(screen.queryByText(/Glossary terms rated/)).toBeNull();
  });

  it("keeps the honesty sentence and omits the count list when every count is zero", () => {
    render(<LearningActivity activity={activity()} />);

    expect(
      screen.getByText(
        "Your learning actions across all Career Profiles, grouped by week. Activity is not mastery or Proficiency evidence and does not change review scheduling.",
      ),
    ).toBeTruthy();
    expect(
      screen.getByText(
        "No learning activity logged this week yet. A quick review, study lesson, drill rating or Coding Lab challenge will show up here.",
      ),
    ).toBeTruthy();
    expect(screen.queryByRole("list", { name: "This week's activity counts" })).toBeNull();
  });

  it("omits the quiz-miss suffix when there are no misses", () => {
    render(
      <LearningActivity
        activity={activity({
          counts: counts({ quizAttempts: 3, quizMisses: 0, total: 3 }),
        })}
      />,
    );

    const list = screen.getByRole("list", { name: "This week's activity counts" });
    expect(within(list).getByText("Quizzes taken: 3")).toBeTruthy();
    expect(within(list).queryByText(/with missed questions/)).toBeNull();
  });

  it("renders the empty timeline copy", () => {
    render(<LearningActivity activity={activity()} />);

    expect(screen.getByRole("heading", { name: "Recent activity" })).toBeTruthy();
    expect(
      screen.getByText(
        "No recent activity yet. Complete a review item, study lesson, drill, quiz or practice session to start your timeline.",
      ),
    ).toBeTruthy();
    expect(screen.queryByRole("list", { name: "Recent learning activity" })).toBeNull();
  });

  it("renders every timeline type with its label, date, href and accessible link classes", () => {
    const fetchSpy = vi
      .spyOn(globalThis, "fetch")
      .mockRejectedValue(new Error("fetch should not be called"));
    const types = Object.keys(progressActivityLabels) as ProgressActivityType[];
    const timeline = types.map((type, index) =>
      event(type, {
        id: `${type}:${index}`,
        occurredAt: `2026-12-2${index + 1}T09:00:00Z`,
        href: `/route-${index}`,
      }),
    );

    const { container } = render(
      <LearningActivity
        activity={activity({ counts: counts({ total: 1, reviews: 1 }), timeline })}
      />,
    );

    const list = screen.getByRole("list", { name: "Recent learning activity" });
    const items = within(list).getAllByRole("listitem");
    expect(items).toHaveLength(types.length);
    types.forEach((type, index) => {
      const link = within(items[index]).getByRole("link");
      expect(link.getAttribute("href")).toBe(`/route-${index}`);
      expect(link.textContent).toContain(progressActivityLabels[type]);
      expect(link.textContent).toContain(formatManilaDate(timeline[index].occurredAt));
      const classes = link.className.split(/\s+/);
      expect(classes).toContain("tap-link");
      expect(classes).toContain("min-h-11");
      expect(classes).toContain("flex-wrap");
      const label = link.querySelector("span");
      expect(label?.className).toContain("min-w-0");
      expect(label?.className).toContain("break-words");
      const spans = link.querySelectorAll("span");
      expect(spans[1].className).toContain("whitespace-nowrap");
      expect(link.querySelector("a, button, input, select, textarea")).toBeNull();
    });

    expect(container.querySelector("button, form, input, select, textarea")).toBeNull();
    expect(fetchSpy).not.toHaveBeenCalled();
  });
});

describe("groupActivityRows", () => {
  it("collapses_repeated_rows_of_the_same_kind_and_day", () => {
    const rows = groupActivityRows([
      event("glossary_rated", { id: "g1", href: "/glossary#a", occurredAt: "2026-12-22T09:00:00Z" }),
      event("glossary_rated", { id: "g2", href: "/glossary#b", occurredAt: "2026-12-22T08:00:00Z" }),
      event("drill_rated", { id: "d1", occurredAt: "2026-12-22T07:00:00Z" }),
      event("glossary_rated", { id: "g3", occurredAt: "2026-12-22T06:00:00Z" }),
      event("glossary_rated", { id: "g4", occurredAt: "2026-12-22T05:00:00Z" }),
      event("glossary_rated", { id: "g5", occurredAt: "2026-12-20T05:00:00Z" }),
    ]);

    expect(rows.map((row) => row.label)).toEqual([
      "Rated 4 glossary terms",
      progressActivityLabels.drill_rated,
      progressActivityLabels.glossary_rated,
    ]);
    // A group links to its newest event.
    expect(rows[0]).toMatchObject({ id: "g1", href: "/glossary#a", count: 4 });
  });

  it("renders_one_row_per_group_in_the_timeline", () => {
    render(
      <LearningActivity
        activity={activity({
          counts: counts({ glossaryRatings: 2, total: 2 }),
          timeline: [
            event("glossary_rated", { id: "g1" }),
            event("glossary_rated", { id: "g2" }),
          ],
        })}
      />,
    );

    const list = screen.getByRole("list", { name: "Recent learning activity" });
    const items = within(list).getAllByRole("listitem");
    expect(items).toHaveLength(1);
    expect(items[0].textContent).toContain("Rated 2 glossary terms");
  });
});
