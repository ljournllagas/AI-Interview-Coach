// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { formatManilaDate } from "@/lib/dates";
import type { ReviewItemView, ReviewQueueView } from "@/lib/review/types";

import { ReviewQueueCard } from "./review-queue-card";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

function item(overrides: Partial<ReviewItemView> = {}): ReviewItemView {
  return {
    source: "learning_plan",
    itemKey: "key-1",
    profileKey: "dotnet-backend-engineer",
    profileDisplayName: ".NET Backend Engineer",
    competencyKey: "dotnet.async-concurrency",
    competencyDisplayName: "Async and concurrency",
    title: "Async and concurrency",
    description: "Review due — practice this competency again.",
    dueAt: "2026-12-20T04:00:00Z",
    drillId: null,
    studyWorkspaceId: null,
    studyLessonId: null,
    quizQuestionId: null,
    ...overrides,
  };
}

function queue(overrides: Partial<ReviewQueueView> = {}): ReviewQueueView {
  return {
    today: "2026-12-21",
    totalCount: 4,
    counts: { learningPlan: 1, quizMiss: 1, drill: 2, prepBank: 0, total: 4 },
    nextReviewAt: null,
    items: [
      item(),
      item({ source: "quiz_miss", itemKey: "quiz-1", title: "Async quiz" }),
      item({ source: "drill", itemKey: "drill-1", title: "Drill one" }),
      item({ source: "drill", itemKey: "drill-2", title: "Drill two" }),
    ],
    ...overrides,
  };
}

beforeEach(() => {
  apiFetchMock.mockReset();
});

afterEach(cleanup);

describe("ReviewQueueCard", () => {
  it("renders due counts, breakdown, up to three previews and the review link", () => {
    render(<ReviewQueueCard initialQueue={queue()} />);

    expect(screen.getByRole("heading", { name: "Due for review" })).toBeTruthy();
    expect(screen.getByText("4 due today")).toBeTruthy();
    expect(screen.getByText("1 learning plan · 1 quiz miss · 2 drills")).toBeTruthy();
    // Previews follow Today's review order: in-place recall before learning plans.
    expect(screen.getByText("Async quiz")).toBeTruthy();
    expect(screen.getByText("Drill one")).toBeTruthy();
    expect(screen.getByText("Drill two")).toBeTruthy();
    expect(screen.queryByText("Async and concurrency")).toBeNull();
    expect(screen.getByText("Quiz question")).toBeTruthy();
    expect(screen.getAllByText("Interview drill")).toHaveLength(2);
    const heading = screen.getByRole("heading", { name: "Due for review" });
    const header = heading.closest("[data-slot='card-header']") as HTMLElement;
    expect(header).toBeTruthy();
    expect(header.className).toContain("flex-wrap");
    const reviewLink = within(header).getByRole("link", { name: /Open today's review/ });
    expect(reviewLink.getAttribute("href")).toBe("/review");
    expect(reviewLink.className).toContain("bg-surface");
    const list = screen.getByRole("list");
    const previews = within(list).getAllByRole("link");
    expect(previews).toHaveLength(3);
    for (const preview of previews) {
      expect(preview.getAttribute("href")).toBe("/review");
      expect(preview.className).toContain("min-h-11");
      expect(preview.className).toContain("focus-visible:ring-2");
    }
    expect(list.className).toContain("grid-cols-1");
    expect(list.className).toContain("lg:grid-cols-3");
    const topic = screen.getByText("Async quiz");
    expect(topic.className).toContain("min-w-0");
    expect(topic.className).toContain("break-words");
    // Long titles, such as full Prep Bank questions, clamp to two lines as on Today's review.
    expect(topic.className).toContain("line-clamp-2");
  });

  it("renders inline code in preview titles without raw backticks", () => {
    render(
      <ReviewQueueCard
        initialQueue={queue({
          totalCount: 1,
          counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 1, total: 1 },
          items: [
            item({
              source: "prep_bank",
              itemKey: "dotnet-backend-engineer:dotnet.async-concurrency:junior:1",
              title: "Explain `async` all the way.",
            }),
          ],
        })}
      />,
    );

    const list = screen.getByRole("list");
    expect(list.querySelector("code")?.textContent).toBe("async");
    expect(list.textContent).toContain("Explain async all the way.");
    expect(list.textContent).not.toContain("`");
  });

  it("renders Prep Bank previews with the Prep Bank source label", () => {
    render(
      <ReviewQueueCard
        initialQueue={queue({
          totalCount: 1,
          counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 1, total: 1 },
          items: [
            item({
              source: "prep_bank",
              itemKey: "dotnet-backend-engineer:dotnet.async-concurrency:junior:1",
              title: "Explain async all the way.",
              description: "Rated Needs practice.",
            }),
          ],
        })}
      />,
    );

    expect(screen.getByText("1 due today")).toBeTruthy();
    expect(screen.getByText("1 Prep Bank question")).toBeTruthy();
    expect(screen.getByText("Explain async all the way.")).toBeTruthy();
    expect(screen.getByText("Prep Bank")).toBeTruthy();
  });

  it("omits zero-count sources from the breakdown", () => {
    render(
      <ReviewQueueCard
        initialQueue={queue({
          totalCount: 3,
          counts: { learningPlan: 0, quizMiss: 2, drill: 1, prepBank: 0, total: 3 },
          items: [
            item({ source: "quiz_miss", itemKey: "quiz-1" }),
            item({ source: "quiz_miss", itemKey: "quiz-2" }),
            item({ source: "drill", itemKey: "drill-1" }),
          ],
        })}
      />,
    );

    const breakdown = screen.getByText("2 quiz misses · 1 drill");
    expect(breakdown.textContent).not.toContain("learning plan");
  });

  it("renders the empty copy with and without a next review date", () => {
    const nextReviewAt = "2026-12-24T04:00:00Z";
    render(
      <ReviewQueueCard
        initialQueue={queue({
          totalCount: 0,
          counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 0, total: 0 },
          nextReviewAt,
          items: [],
        })}
      />,
    );
    expect(
      screen.getByText(`Nothing due today; next review on ${formatManilaDate(nextReviewAt)}.`),
    ).toBeTruthy();
    expect(screen.queryByRole("link", { name: /Open today's review/ })).toBeNull();

    cleanup();
    render(
      <ReviewQueueCard
        initialQueue={queue({
          totalCount: 0,
          counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 0, total: 0 },
          nextReviewAt: null,
          items: [],
        })}
      />,
    );
    expect(screen.getByText("Nothing due today.")).toBeTruthy();
    expect(screen.queryByRole("link", { name: /Open today's review/ })).toBeNull();
  });

  it("shows an alert and retries from loading to success", async () => {
    render(<ReviewQueueCard initialQueue={null} />);

    expect(screen.getByText("Couldn't load today's review. Try again.")).toBeTruthy();
    expect(screen.queryByRole("link", { name: /Open today's review/ })).toBeNull();
    let resolveQueue: (value: ReviewQueueView) => void = () => undefined;
    const pending = new Promise<ReviewQueueView>((resolve) => {
      resolveQueue = resolve;
    });
    apiFetchMock.mockReturnValue(pending);

    fireEvent.click(screen.getByRole("button", { name: "Retry" }));
    expect(await screen.findByText("Loading today's review…")).toBeTruthy();
    expect(screen.queryByRole("link", { name: /Open today's review/ })).toBeNull();

    resolveQueue(queue());
    expect(await screen.findByText("4 due today")).toBeTruthy();
    expect(screen.queryByText("Loading today's review…")).toBeNull();
    const header = screen
      .getByRole("heading", { name: "Due for review" })
      .closest("[data-slot='card-header']") as HTMLElement;
    expect(within(header).getByRole("link", { name: /Open today's review/ })).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/review");
  });

  it("restores the alert when retry fails", async () => {
    render(<ReviewQueueCard initialQueue={null} />);
    apiFetchMock.mockRejectedValueOnce(new Error("offline"));

    fireEvent.click(screen.getByRole("button", { name: "Retry" }));

    expect(await screen.findByText("Couldn't load today's review. Try again.")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Retry" })).toBeTruthy();
    expect(screen.queryByRole("link", { name: /Open today's review/ })).toBeNull();
  });

  it("treats malformed non-array items and missing counts as an empty queue", () => {
    render(
      <ReviewQueueCard
        initialQueue={
          { today: "", totalCount: 5, counts: null, nextReviewAt: null, items: "nope" } as unknown as ReviewQueueView
        }
      />,
    );
    expect(screen.getByText("Nothing due today.")).toBeTruthy();

    cleanup();
    render(
      <ReviewQueueCard
        initialQueue={
          { today: "", totalCount: 3, counts: undefined, nextReviewAt: null, items: [] } as unknown as ReviewQueueView
        }
      />,
    );
    expect(screen.getByText("Nothing due today.")).toBeTruthy();
  });

  it("renders glossary previews with singular and plural glossary breakdowns", () => {
    render(
      <ReviewQueueCard
        initialQueue={queue({
          totalCount: 1,
          counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 0, glossary: 1, total: 1 },
          items: [
            item({
              source: "glossary",
              itemKey: "async-await",
              profileKey: null,
              profileDisplayName: null,
              competencyKey: null,
              competencyDisplayName: null,
              title: "Async and await",
              description: "Rated Needs practice.",
            }),
          ],
        })}
      />,
    );
    expect(screen.getByText("1 due today")).toBeTruthy();
    expect(screen.getByText("1 glossary term")).toBeTruthy();
    expect(screen.getByText("Async and await")).toBeTruthy();
    expect(screen.getByText("Glossary")).toBeTruthy();

    cleanup();
    render(
      <ReviewQueueCard
        initialQueue={queue({
          totalCount: 3,
          counts: { learningPlan: 1, quizMiss: 0, drill: 0, prepBank: 0, glossary: 2, total: 3 },
          items: [
            item({ source: "glossary", itemKey: "async-await", title: "Async and await" }),
            item({ source: "glossary", itemKey: "idempotency", title: "Idempotency" }),
            item(),
          ],
        })}
      />,
    );
    expect(screen.getByText("3 due today")).toBeTruthy();
    expect(screen.getByText("1 learning plan · 2 glossary terms")).toBeTruthy();
    expect(screen.getAllByText("Glossary")).toHaveLength(2);
  });

  it("renders weak-evidence review breakdown counts", () => {
    render(
      <ReviewQueueCard
        initialQueue={queue({
          totalCount: 3,
          counts: {
            learningPlan: 0,
            quizMiss: 0,
            drill: 0,
            prepBank: 0,
            codingAttempt: 1,
            practiceDrill: 2,
            total: 3,
          },
          items: [
            item({
              source: "coding_attempt",
              itemKey: "dotnet-backend-engineer:distinct-in-order",
              title: "Distinct values in order",
              description: "Latest attempt passed 2 of 5 tests.",
            }),
            item({
              source: "practice_drill",
              itemKey: "drill-1",
              title: "Question one",
              description: "Scored below target in your latest practice drill.",
            }),
            item({
              source: "practice_drill",
              itemKey: "drill-2",
              title: "Question two",
              description: "Scored below target in your latest practice drill.",
            }),
          ],
        })}
      />,
    );

    expect(screen.getByText("3 due today")).toBeTruthy();
    expect(screen.getByText("1 coding challenge · 2 practice drills")).toBeTruthy();
    expect(screen.getByText("Coding Lab")).toBeTruthy();
    expect(screen.getAllByText("Practice drill")).toHaveLength(2);
  });

  it("ignores a retry response that resolves after unmount", async () => {
    const { unmount } = render(<ReviewQueueCard initialQueue={null} />);
    let resolveQueue: (value: ReviewQueueView) => void = () => undefined;
    apiFetchMock.mockReturnValue(
      new Promise<ReviewQueueView>((resolve) => {
        resolveQueue = resolve;
      }),
    );

    fireEvent.click(screen.getByRole("button", { name: "Retry" }));
    await waitFor(() => expect(apiFetchMock).toHaveBeenCalled());
    unmount();
    resolveQueue(queue());
    await Promise.resolve();
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
  });
});
