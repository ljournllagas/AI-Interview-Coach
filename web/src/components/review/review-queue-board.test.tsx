// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { formatManilaDate } from "@/lib/dates";
import type { DrillProgress } from "@/lib/drills/progress";
import type { PlanPrepBankData } from "@/lib/review/plan-prep-bank";
import type {
  ReviewCompletionView,
  ReviewItemView,
  ReviewPracticeAccess,
  ReviewQueueView,
} from "@/lib/review/types";

import { ReviewQueueBoard } from "./review-queue-board";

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

function quizItem(overrides: Partial<ReviewItemView> = {}): ReviewItemView {
  return item({
    source: "quiz_miss",
    itemKey: "lesson-1:q1",
    title: "Lesson A",
    description: "Missed in the latest quiz attempt.",
    dueAt: "2026-12-20T05:00:00Z",
    studyWorkspaceId: "ws-1",
    studyLessonId: "lesson-1",
    quizQuestionId: "q1",
    quizQuestion: { prompt: "Which is safe?", options: ["Retry twice", "Make it idempotent"] },
    ...overrides,
  });
}

function prepBankItem(overrides: Partial<ReviewItemView> = {}): ReviewItemView {
  return item({
    source: "prep_bank",
    itemKey: "dotnet-backend-engineer:dotnet.async-concurrency:junior:1",
    title: "Explain async all the way.",
    description: "Rated Needs practice.",
    dueAt: "2026-12-20T07:00:00Z",
    prepBankContent: {
      modelAnswer: "Use retries safely.",
      rubricSignal: "Mentions idempotency.",
      source: { title: "RFC 9110", publisher: "IETF", url: "https://www.rfc-editor.org/rfc/rfc9110" },
    },
    ...overrides,
  });
}

function drillItem(overrides: Partial<ReviewItemView> = {}): ReviewItemView {
  return item({
    source: "drill",
    itemKey: "ai-engineer:ai-rag-retrieval-quality",
    profileKey: "ai-engineer",
    profileDisplayName: "AI Engineer",
    competencyKey: "ai.retrieval-search",
    competencyDisplayName: "Retrieval and search",
    title: "A confidently wrong RAG answer",
    description: "Rated Needs practice.",
    dueAt: "2026-12-20T06:00:00Z",
    drillId: "ai-rag-retrieval-quality",
    ...overrides,
  });
}

function glossaryItem(overrides: Partial<ReviewItemView> = {}): ReviewItemView {
  return item({
    source: "glossary",
    itemKey: "async-await",
    profileKey: null,
    profileDisplayName: null,
    competencyKey: null,
    competencyDisplayName: null,
    title: "Async and await",
    description: "Rated Needs practice.",
    glossaryContent: { definition: "Non-blocking waits.", example: null },
    ...overrides,
  });
}

function codingItem(overrides: Partial<ReviewItemView> = {}): ReviewItemView {
  return item({
    source: "coding_attempt",
    itemKey: "dotnet-backend-engineer:distinct-in-order",
    competencyKey: null,
    competencyDisplayName: null,
    title: "Distinct values in order",
    description: "Latest attempt passed 2 of 5 tests.",
    codingChallengeKey: "distinct-in-order",
    ...overrides,
  });
}

function queue(overrides: Partial<ReviewQueueView> = {}): ReviewQueueView {
  return {
    today: "2026-12-21",
    totalCount: 1,
    counts: { learningPlan: 1, quizMiss: 0, drill: 0, prepBank: 0, total: 1 },
    nextReviewAt: null,
    items: [item()],
    hasReviewHistory: true,
    ...overrides,
  };
}

function renderBoard(
  initialQueue: ReviewQueueView | null,
  extras: {
    loadFailed?: boolean;
    learningLevel?: "junior" | "mid" | "senior" | "architect";
    practiceAccess?: ReviewPracticeAccess;
    drillProgress?: DrillProgress | null;
    planPrepBank?: PlanPrepBankData | null;
  } = {},
) {
  return render(
    <ReviewQueueBoard
      initialQueue={initialQueue}
      loadFailed={extras.loadFailed ?? initialQueue === null}
      learningLevel={extras.learningLevel ?? "mid"}
      practiceAccess={extras.practiceAccess ?? { available: true }}
      initialDrillProgress={extras.drillProgress ?? null}
      initialPlanPrepBank={extras.planPrepBank ?? null}
    />,
  );
}

function completion(overrides: Partial<ReviewCompletionView> = {}): ReviewCompletionView {
  return {
    source: "coding_attempt",
    itemKey: "dotnet-backend-engineer:distinct-in-order",
    completedAt: "2026-12-21T02:00:00Z",
    nextReviewAt: "2026-12-21T16:00:00Z",
    step: 0,
    ...overrides,
  };
}

function deferred<T>() {
  let resolve!: (value: T) => void;
  let reject!: (reason?: unknown) => void;
  const promise = new Promise<T>((res, rej) => {
    resolve = res;
    reject = rej;
  });
  return { promise, resolve, reject };
}

function headings() {
  return within(screen.getByRole("list", { name: "Due review items" })).getAllByRole("heading", {
    level: 2,
  });
}

beforeEach(() => {
  apiFetchMock.mockReset();
});

afterEach(cleanup);

describe("ReviewQueueBoard session", () => {
  it("shows the session header with done count, due counts, breakdown and an estimate", () => {
    renderBoard(
      queue({
        totalCount: 7,
        counts: { learningPlan: 0, quizMiss: 3, drill: 2, prepBank: 2, total: 7 },
        items: [quizItem(), drillItem(), prepBankItem()],
      }),
    );

    expect(screen.getByText("0 of 3 handled")).toBeTruthy();
    expect(screen.getByText("· about 7 min left")).toBeTruthy();
    expect(screen.getByText("7 due today · showing 3")).toBeTruthy();
    // The breakdown counts the items shown, not every item due.
    expect(screen.getByText("This session: 1 quiz miss · 1 drill · 1 Prep Bank question")).toBeTruthy();
    expect(screen.queryByText(/3 quiz misses/)).toBeNull();
  });

  it("drops the session prefix from the breakdown when every due item is shown", () => {
    renderBoard(queue({ totalCount: 2, items: [quizItem(), drillItem()] }));

    expect(screen.getByText("1 quiz miss · 1 drill")).toBeTruthy();
  });

  it("omits the estimate when an item sends the learner to another page", () => {
    renderBoard(queue({ totalCount: 2, items: [quizItem(), codingItem()] }));

    expect(screen.getByText("0 of 2 handled")).toBeTruthy();
    expect(screen.queryByText(/min left/)).toBeNull();
    expect(screen.getByText("2 due today")).toBeTruthy();
  });

  it("renders source labels, titles, descriptions and meta for each item", () => {
    renderBoard(queue({ totalCount: 2, items: [item(), quizItem()] }));

    const list = screen.getByRole("list", { name: "Due review items" });
    expect(within(list).getByRole("heading", { name: "Async and concurrency" })).toBeTruthy();
    expect(within(list).getByText("Learning plan")).toBeTruthy();
    expect(within(list).getByText("Quiz question")).toBeTruthy();
    expect(within(list).getByText("Missed in the latest quiz attempt.")).toBeTruthy();
    expect(
      within(list).getByText(
        `.NET Backend Engineer · Async and concurrency · Missed ${formatManilaDate("2026-12-20T05:00:00Z")}`,
      ),
    ).toBeTruthy();
  });

  it("clamps long Prep Bank question titles to two lines and keeps the full text", () => {
    const title = "Explain how `ConfigureAwait(false)` changes continuation scheduling in a library.";
    renderBoard(queue({ items: [prepBankItem({ title }), drillItem()], totalCount: 2 }));

    const [prepHeading, drillHeading] = headings();
    expect(prepHeading.className).toContain("line-clamp-2");
    expect(prepHeading.textContent).toBe(title.replaceAll("`", ""));
    expect(prepHeading.querySelector("code")?.textContent).toBe("ConfigureAwait(false)");
    expect(drillHeading.className).not.toContain("line-clamp-2");
    expect(
      screen.getByRole("button", {
        name: "Practice question Explain how ConfigureAwait(false) changes continuation scheduling in a library.",
      }),
    ).toBeTruthy();
  });
});

describe("ReviewQueueBoard actions", () => {
  it("puts Practice question first at natural width, then links, then Skip for today", () => {
    renderBoard(queue({ totalCount: 2, items: [drillItem(), prepBankItem()] }));

    const [first] = screen.getAllByRole("listitem");
    const buttons = within(first)
      .getAllByRole("button")
      .concat(within(first).getAllByRole("link"))
      .sort((a, b) => (a.compareDocumentPosition(b) & Node.DOCUMENT_POSITION_FOLLOWING ? -1 : 1));
    expect(buttons.map((button) => button.textContent)).toEqual([
      "Practice question",
      "Open drill",
      "Skip for today",
    ]);
    const practice = buttons[0];
    expect(practice.className).toContain("sm:w-auto");
    expect(practice.classList.contains("bg-primary")).toBe(true);
    expect(practice.getAttribute("aria-expanded")).toBe("false");
    expect(buttons[1].classList.contains("bg-primary")).toBe(false);
    expect(buttons[2].classList.contains("bg-primary")).toBe(false);

    // Only the current item's first action is solid.
    expect(
      screen
        .getByRole("button", { name: "Practice question Explain async all the way." })
        .classList.contains("bg-primary"),
    ).toBe(false);
  });

  it("orders recall items first, then learning plans, then items in other tools", () => {
    renderBoard(
      queue({
        totalCount: 4,
        items: [item(), codingItem(), quizItem({ competencyKey: null }), glossaryItem()],
      }),
    );

    expect(headings().map((heading) => heading.textContent)).toEqual([
      "Lesson A",
      "Async and await",
      "Async and concurrency",
      "Distinct values in order",
    ]);
  });

  it("leads a learning plan item with an in-place drill recall, then Study, Mock interview and a quiet Mark reviewed", () => {
    renderBoard(queue({ items: [item()] }));

    const [first] = screen.getAllByRole("listitem");
    const practice = within(first).getByRole("button", { name: "Practice question Async and concurrency" });
    expect(practice.classList.contains("bg-primary")).toBe(true);
    expect(
      within(first)
        .getByRole("link", { name: "Mock interview Async and concurrency" })
        .classList.contains("bg-primary"),
    ).toBe(false);
    expect(within(first).queryByRole("link", { name: "Practice Async and concurrency" })).toBeNull();
    const mark = within(first).getByRole("button", { name: "Mark reviewed Async and concurrency" });
    expect(mark.classList.contains("bg-primary")).toBe(false);
    // Text-style (ghost), not an outlined button.
    expect(mark.classList.contains("border-border-control")).toBe(false);
    expect(mark.classList.contains("text-text-secondary")).toBe(true);
  });

  it("makes Study the first action of a learning plan item with no drill for its competency", () => {
    renderBoard(queue({ items: [item({ competencyKey: "dotnet.unknown-competency" })] }));

    expect(screen.queryByRole("button", { name: /Practice question/ })).toBeNull();
    expect(
      screen.getByRole("link", { name: "Study Async and concurrency" }).classList.contains("bg-primary"),
    ).toBe(true);
    expect(
      screen.getByRole("link", { name: "Mock interview Async and concurrency" }).classList.contains("bg-primary"),
    ).toBe(false);
  });

  it("does not recall a plan drill that is already in the session; Study leads instead", () => {
    // The .NET profile has one Async and concurrency drill, and it is already a drill item here.
    const asyncDrill = drillItem({
      itemKey: "dotnet-backend-engineer:dotnet-async-threadpool",
      profileKey: "dotnet-backend-engineer",
      competencyKey: "dotnet.async-concurrency",
      title: "Async all the way under load",
      drillId: "dotnet-async-threadpool",
    });
    renderBoard(queue({ totalCount: 2, items: [asyncDrill, item()] }));

    const [, plan] = screen.getAllByRole("listitem");
    expect(within(plan).queryByRole("button", { name: /Practice question/ })).toBeNull();
    expect(within(plan).getByRole("link", { name: "Study Async and concurrency" })).toBeTruthy();
    // With no in-place recall for the plan item there is no honest time estimate.
    expect(screen.queryByText(/min left/)).toBeNull();
  });

  it("does not recall a plan drill rated earlier today", () => {
    renderBoard(queue({ items: [item()] }), {
      drillProgress: {
        "dotnet-backend-engineer": {
          // 16:30 UTC on Dec 20 is Dec 21 in Manila, the queue's today.
          "dotnet-async-threadpool": { rating: "solid", updatedAt: "2026-12-20T16:30:00Z" },
        },
      },
    });

    expect(screen.queryByRole("button", { name: /Practice question/ })).toBeNull();
    expect(
      screen.getByRole("link", { name: "Study Async and concurrency" }).classList.contains("bg-primary"),
    ).toBe(true);

    cleanup();
    renderBoard(queue({ items: [item()] }), {
      drillProgress: {
        "dotnet-backend-engineer": {
          "dotnet-async-threadpool": { rating: "solid", updatedAt: "2026-12-19T10:00:00Z" },
        },
      },
    });
    expect(screen.getByRole("button", { name: "Practice question Async and concurrency" })).toBeTruthy();
  });

  describe("Prep Bank fallback for a learning plan item with no eligible drill", () => {
    const asyncDrill = () =>
      drillItem({
        itemKey: "dotnet-backend-engineer:dotnet-async-threadpool",
        profileKey: "dotnet-backend-engineer",
        competencyKey: "dotnet.async-concurrency",
        title: "Async all the way under load",
        drillId: "dotnet-async-threadpool",
      });
    const questionId = "dotnet-backend-engineer:dotnet.async-concurrency:mid:1";
    const planPrepBank = (progress: PlanPrepBankData["progress"] = {}): PlanPrepBankData => ({
      questions: [
        {
          id: questionId,
          profileKey: "dotnet-backend-engineer",
          competencyKey: "dotnet.async-concurrency",
          competencyDisplayName: "Async and concurrency",
          level: "mid",
          question: "Why does sync-over-async starve the thread pool?",
          modelAnswer: "Blocking waits hold threads.",
          rubricSignal: "Accuracy: names thread-pool starvation.",
          source: { title: "Async guidance", publisher: "Microsoft Learn", url: "https://learn.microsoft.com/a" },
        },
      ],
      progress,
    });

    it("recalls a Prep Bank question at the learner's level when the competency's drill is taken", async () => {
      apiFetchMock.mockImplementation(async (path: string) => {
        if (path === "/api/v1/prep-bank-progress") return [] as never;
        throw new Error(`Unexpected ${path}`);
      });
      renderBoard(queue({ totalCount: 2, items: [asyncDrill(), item()] }), {
        planPrepBank: planPrepBank(),
      });

      const [, plan] = screen.getAllByRole("listitem");
      const practice = within(plan).getByRole("button", { name: "Practice question Async and concurrency" });
      // Study is no longer first; the recall leads and the estimate counts a Prep Bank recall.
      expect(within(plan).getByRole("link", { name: "Study Async and concurrency" }).classList.contains("bg-primary")).toBe(false);
      expect(screen.getByText(/about 6 min left/)).toBeTruthy();
      fireEvent.click(practice);
      expect(within(plan).getByText("Prep Bank question · Mid-level")).toBeTruthy();
      expect(within(plan).getByText("Why does sync-over-async starve the thread pool?")).toBeTruthy();
    });

    it("leads with Study when the level's question was rated today or isn't at the learner's level", () => {
      const ratedToday = { rating: "got-it" as const, answerDraft: null, saved: false, updatedAt: "2026-12-20T16:30:00Z" };
      renderBoard(queue({ totalCount: 2, items: [asyncDrill(), item()] }), {
        planPrepBank: planPrepBank({ "dotnet-backend-engineer": { [questionId]: ratedToday } }),
      });
      expect(screen.queryByRole("button", { name: /Practice question Async and concurrency/ })).toBeNull();
      expect(
        screen.getByRole("link", { name: "Study Async and concurrency" }).classList.contains("bg-primary"),
      ).toBe(false);

      cleanup();
      renderBoard(queue({ totalCount: 2, items: [asyncDrill(), item()] }), {
        planPrepBank: planPrepBank(),
        learningLevel: "senior",
      });
      expect(screen.queryByRole("button", { name: /Practice question Async and concurrency/ })).toBeNull();
    });

    it("keeps the drill recall when a drill is eligible, without using the Prep Bank question", () => {
      renderBoard(queue({ items: [item()] }), { planPrepBank: planPrepBank() });
      fireEvent.click(screen.getByRole("button", { name: "Practice question Async and concurrency" }));
      expect(screen.getByText(/^Drill: /)).toBeTruthy();
      expect(screen.queryByText(/Prep Bank question ·/)).toBeNull();
    });

    it("loads the Prep Bank fallback with the next items", async () => {
      apiFetchMock.mockImplementation(async (path: string) => {
        if (path === "/api/v1/review/complete") return completion() as never;
        if (path === "/api/v1/review") return queue({ totalCount: 2, items: [asyncDrill(), item()] }) as never;
        if (path === "/api/v1/interview-drill-progress") return [] as never;
        if (path === "/api/v1/interview-prep/dotnet-backend-engineer") {
          return { profileKey: "dotnet-backend-engineer", profileVersion: 1, items: planPrepBank().questions } as never;
        }
        if (path === "/api/v1/prep-bank-progress") return [] as never;
        throw new Error(`Unexpected ${path}`);
      });
      renderBoard(
        queue({
          totalCount: 3,
          counts: { learningPlan: 1, quizMiss: 0, drill: 1, prepBank: 0, codingAttempt: 1, total: 3 },
          items: [codingItem()],
        }),
      );
      fireEvent.click(screen.getByRole("button", { name: "Skip for today Distinct values in order" }));
      fireEvent.click(await screen.findByRole("button", { name: "Load next items" }));

      expect(
        await screen.findByRole("button", { name: "Practice question Async and concurrency" }),
      ).toBeTruthy();
      expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/interview-prep/dotnet-backend-engineer");
    });
  });

  it("moves a learning plan item after the items that share its competency", () => {
    const asyncDrill = drillItem({
      itemKey: "dotnet-backend-engineer:dotnet-async-threadpool",
      profileKey: "dotnet-backend-engineer",
      competencyKey: "dotnet.async-concurrency",
      title: "Async all the way under load",
      drillId: "dotnet-async-threadpool",
    });
    const caching = item({
      itemKey: "key-2",
      competencyKey: "dotnet.consistency-idempotency",
      competencyDisplayName: "Consistency, idempotency and caching",
      title: "Consistency, idempotency and caching",
    });
    renderBoard(queue({ totalCount: 4, items: [item(), caching, asyncDrill, codingItem()] }));

    expect(headings().map((heading) => heading.textContent)).toEqual([
      "Async all the way under load",
      "Consistency, idempotency and caching",
      "Distinct values in order",
      "Async and concurrency",
    ]);
  });

  it("prefixes the type in headings and control names when two shown items share a title", () => {
    renderBoard(
      queue({
        totalCount: 2,
        items: [item(), glossaryItem({ itemKey: "dotnet-async-concurrency", title: "Async and concurrency" })],
      }),
    );

    expect(headings().map((heading) => heading.textContent)).toEqual([
      "Term: Async and concurrency",
      "Learning plan: Async and concurrency",
    ]);
    expect(screen.getByRole("button", { name: "Practice question Term: Async and concurrency" })).toBeTruthy();
    expect(
      screen.getByRole("button", { name: "Practice question Learning plan: Async and concurrency" }),
    ).toBeTruthy();
  });

  it("puts the primary action full width and secondary actions two to a row on phones", () => {
    renderBoard(queue({ items: [item()] }));

    const [first] = screen.getAllByRole("listitem");
    const practice = within(first).getByRole("button", { name: "Practice question Async and concurrency" });
    expect(practice.className).toContain("w-full");
    const secondary = within(first).getByRole("button", { name: "Mark reviewed Async and concurrency" })
      .parentElement!;
    expect(secondary.className).toContain("grid-cols-2");
    expect(secondary.className).toContain("sm:flex");
    expect(secondary.contains(practice)).toBe(false);
    expect(
      Array.from(secondary.children).map((child) => child.textContent),
    ).toEqual(["Study", "Mock interview", "Mark reviewed"]);
  });

  it("opens the recall panel in place and keeps answers hidden until reveal", () => {
    apiFetchMock.mockResolvedValue([]);
    renderBoard(queue({ items: [drillItem()] }));

    const toggle = screen.getByRole("button", {
      name: "Practice question A confidently wrong RAG answer",
    });
    const panel = document.getElementById(toggle.getAttribute("aria-controls")!)!;
    expect(panel.hidden).toBe(true);

    fireEvent.click(toggle);

    expect(toggle.textContent).toBe("Hide practice");
    expect(toggle.getAttribute("aria-expanded")).toBe("true");
    expect(panel.hidden).toBe(false);
    expect(within(panel).getByLabelText("Your answer (optional)")).toBeTruthy();
    expect(within(panel).queryByRole("heading", { name: "Key points" })).toBeNull();
  });

  it("links each source to its full tool with the requested level", () => {
    renderBoard(
      queue({
        totalCount: 5,
        items: [item(), quizItem(), drillItem(), glossaryItem(), codingItem()],
      }),
      { learningLevel: "senior" },
    );

    expect(
      screen.getByRole("link", { name: "Mock interview Async and concurrency" }).getAttribute("href"),
    ).toBe(
      "/interviews/new?profile=dotnet-backend-engineer&level=senior&mode=learning&competency=dotnet.async-concurrency",
    );
    expect(screen.getByRole("link", { name: "Study Async and concurrency" }).getAttribute("href")).toBe(
      "/study?profile=dotnet-backend-engineer&competency=dotnet.async-concurrency",
    );
    expect(screen.getByRole("link", { name: "Open lesson Lesson A q1" }).getAttribute("href")).toBe(
      "/study/ws-1#study-lesson-lesson-1",
    );
    expect(
      screen.getByRole("link", { name: "Open drill A confidently wrong RAG answer" }).getAttribute("href"),
    ).toBe("/drills?profile=ai-engineer&drill=ai-rag-retrieval-quality");
    expect(screen.getByRole("link", { name: "Practice term Async and await" }).getAttribute("href")).toBe(
      "/glossary?practice=async-await",
    );
    expect(
      screen.getByRole("link", { name: "Open challenge Distinct values in order" }).getAttribute("href"),
    ).toBe("/coding?challenge=distinct-in-order");
    expect(screen.getByRole("button", { name: "Mark reviewed Async and concurrency" })).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Skip for today Async and concurrency" })).toBeNull();
    expect(screen.getByRole("button", { name: "Skip for today Distinct values in order" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Practice question Async and await" })).toBeTruthy();
  });

  it("uses Practice questions and one settings link when AI practice is unavailable", () => {
    renderBoard(queue(), {
      practiceAccess: { available: false, label: "Add Gemini API key", href: "/settings#gemini-key" },
    });

    expect(screen.getByRole("link", { name: "Add Gemini API key" }).getAttribute("href")).toBe(
      "/settings#gemini-key",
    );
    expect(
      screen.getByRole("link", { name: "Practice questions Async and concurrency" }).getAttribute("href"),
    ).toBe(
      "/drills?view=prep-bank&profile=dotnet-backend-engineer&competency=dotnet.async-concurrency",
    );
    expect(screen.queryByRole("link", { name: "Mock interview Async and concurrency" })).toBeNull();
  });

  it("skips an item for today, marks it skipped and moves focus to the next item", async () => {
    apiFetchMock.mockResolvedValueOnce(completion({ source: "quiz_miss", itemKey: "lesson-1:q1" }));
    renderBoard(queue({ totalCount: 2, items: [quizItem(), codingItem()] }));

    fireEvent.click(screen.getByRole("button", { name: "Skip for today Lesson A q1" }));

    await waitFor(() => expect(document.activeElement).toBe(headings()[1]));
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/review/complete", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ source: "quiz_miss", itemKey: "lesson-1:q1", outcome: "skip" }),
    });
    const [first] = screen.getAllByRole("listitem");
    expect(within(first).getByText("Skipped")).toBeTruthy();
    const back = `Skipped for today. Back on ${formatManilaDate("2026-12-21T16:00:00Z")}.`;
    expect(within(first).getByText(back)).toBeTruthy();
    expect(within(first).queryByText("Missed in the latest quiz attempt.")).toBeNull();
    expect(within(first).queryByRole("link")).toBeNull();
    expect(within(first).queryByRole("button")).toBeNull();
    expect(screen.getByRole("status").textContent).toBe(back);
    expect(screen.getByText("1 of 2 handled")).toBeTruthy();
    // Skipped items are counted apart from rated ones.
    expect(screen.getByText("(1 skipped)")).toBeTruthy();
    expect(
      screen
        .getByRole("link", { name: "Open challenge Distinct values in order" })
        .classList.contains("bg-primary"),
    ).toBe(true);
  });

  it("counts done items, not the position of the next one, after out-of-order completion", async () => {
    apiFetchMock.mockResolvedValueOnce(completion());
    renderBoard(queue({ totalCount: 3, items: [quizItem(), glossaryItem(), codingItem()] }));

    expect(screen.getByText("0 of 3 handled")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Skip for today Distinct values in order" }));

    await waitFor(() => expect(screen.getByText("1 of 3 handled")).toBeTruthy());
    expect(screen.getByText("· about 2 min left")).toBeTruthy();
  });

  it("marks a learning plan item reviewed with the legacy body", async () => {
    apiFetchMock.mockResolvedValueOnce(
      completion({ source: "learning_plan", itemKey: "key-1", nextReviewAt: "2026-12-23T04:00:00Z" }),
    );
    renderBoard(queue({ totalCount: 2, items: [item(), codingItem()] }));

    fireEvent.click(screen.getByRole("button", { name: "Mark reviewed Async and concurrency" }));

    await waitFor(() => expect(document.activeElement).toBe(headings()[1]));
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/review/complete", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ source: "learning_plan", itemKey: "key-1" }),
    });
    const [first] = screen.getAllByRole("listitem");
    expect(within(first).getByText("Done")).toBeTruthy();
    expect(
      within(first).getByText(`Marked reviewed. Next review on ${formatManilaDate("2026-12-23T04:00:00Z")}.`),
    ).toBeTruthy();
    // Practice links stay available after marking.
    expect(within(first).getByRole("link", { name: "Study Async and concurrency" })).toBeTruthy();
  });

  it("keeps secondary actions focusable while saving and focuses an alert on failure", async () => {
    const pending = deferred<ReviewCompletionView>();
    apiFetchMock.mockReturnValueOnce(pending.promise);
    renderBoard(queue({ totalCount: 2, items: [codingItem(), quizItem()] }));
    const skip = screen.getByRole("button", { name: "Skip for today Distinct values in order" });
    skip.focus();

    fireEvent.click(skip);

    await waitFor(() => expect(skip.textContent).toBe("Saving…"));
    expect(skip.getAttribute("aria-disabled")).toBe("true");
    expect(document.activeElement).toBe(skip);
    const otherSkip = screen.getByRole("button", { name: "Skip for today Lesson A q1" });
    expect(otherSkip.getAttribute("aria-disabled")).toBe("true");
    fireEvent.click(otherSkip);
    expect(apiFetchMock).toHaveBeenCalledTimes(1);

    pending.reject(new Error("fail"));

    const alert = await screen.findByRole("alert");
    expect(alert.textContent).toBe("Couldn't update this review item. Try again.");
    await waitFor(() => expect(document.activeElement).toBe(alert));
    expect(skip.textContent).toBe("Skip for today");
    expect(skip.getAttribute("aria-disabled")).toBeNull();
    expect(screen.queryByText("Skipped")).toBeNull();
  });

  it("marks an item done after an in-place rating and moves focus to Next item, then to the next item", async () => {
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/interview-drill-progress") return [] as never;
      if (path === "/api/v1/review/complete") {
        return completion({
          source: "drill",
          itemKey: "ai-engineer:ai-rag-retrieval-quality",
          nextReviewAt: "2026-12-23T16:00:00Z",
          step: 1,
        }) as never;
      }
      throw new Error(`Unexpected ${path}`);
    });
    renderBoard(queue({ totalCount: 2, items: [drillItem(), quizItem()] }));

    fireEvent.click(
      screen.getByRole("button", { name: "Practice question A confidently wrong RAG answer" }),
    );
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points A confidently wrong RAG answer" }));
    const solid = screen.getByRole("button", { name: "Solid A confidently wrong RAG answer" });
    solid.focus();
    fireEvent.click(solid);

    const message = `Saved rating: Solid. Next review on ${formatManilaDate("2026-12-23T16:00:00Z")}.`;
    // The board's live region; the open key-point checklist has a status of its own.
    await waitFor(() =>
      expect(screen.getAllByRole("status").map((status) => status.textContent)).toContain(message),
    );
    // Focus moves from the rating to the item's Next item control, so the next Tab leaves the ratings.
    const next = screen.getByRole("button", { name: "Next item after A confidently wrong RAG answer" });
    await waitFor(() => expect(document.activeElement).toBe(next));
    expect(solid.getAttribute("aria-pressed")).toBe("true");
    const [first] = screen.getAllByRole("listitem");
    expect(within(first).getByText("Done")).toBeTruthy();
    expect(within(first).getByText(message)).toBeTruthy();
    expect(within(first).queryByRole("button", { name: /Skip for today/ })).toBeNull();
    // The stale rating description gives way to the new result.
    expect(within(first).queryByText("Rated Needs practice.")).toBeNull();
    expect(screen.getByText("1 of 2 handled")).toBeTruthy();
    expect(screen.getByText("(1 rated)")).toBeTruthy();
    fireEvent.click(next);
    expect(document.activeElement).toBe(screen.getByRole("button", { name: "Practice question Lesson A q1" }));
    fireEvent.click(
      within(first).getByRole("button", { name: "Hide practice A confidently wrong RAG answer" }),
    );
    expect(within(first).getByText(message)).toBeTruthy();
    // No queue refetch: the session stays stable.
    expect(apiFetchMock.mock.calls.some(([path]) => path === "/api/v1/review")).toBe(false);
  });

  it("shows the session complete panel, focuses it and loads the next items", async () => {
    apiFetchMock
      .mockResolvedValueOnce(completion())
      .mockResolvedValueOnce(
        queue({
          totalCount: 1,
          counts: { learningPlan: 0, quizMiss: 1, drill: 0, prepBank: 0, total: 1 },
          items: [quizItem()],
        }),
      );
    renderBoard(
      queue({
        totalCount: 2,
        counts: { learningPlan: 0, quizMiss: 1, drill: 0, prepBank: 0, codingAttempt: 1, total: 2 },
        items: [codingItem()],
      }),
    );

    fireEvent.click(screen.getByRole("button", { name: "Skip for today Distinct values in order" }));

    const done = await screen.findByRole("heading", { name: "Review session done" });
    await waitFor(() => expect(document.activeElement).toBe(done));
    expect(screen.getByText("All 1 item handled")).toBeTruthy();
    expect(screen.getByText("1 more item is due today.")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Load next items" }));

    await waitFor(() => expect(screen.getByText("0 of 1 handled")).toBeTruthy());
    expect(apiFetchMock).toHaveBeenLastCalledWith("/api/v1/review");
    expect(screen.queryByRole("heading", { name: "Review session done" })).toBeNull();
    await waitFor(() => expect(document.activeElement).toBe(headings()[0]));
  });

  it("labels the control Finish review on the last open item and moves focus to the summary", async () => {
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/review/complete") {
        return completion({ source: "glossary", itemKey: "async-await" }) as never;
      }
      throw new Error(`Unexpected ${path}`);
    });
    renderBoard(queue({ totalCount: 1, items: [glossaryItem()] }));

    fireEvent.click(screen.getByRole("button", { name: "Practice question Async and await" }));
    fireEvent.click(screen.getByRole("button", { name: "Reveal definition Async and await" }));
    fireEvent.click(screen.getByRole("button", { name: "Got it Async and await" }));

    const finish = await screen.findByRole("button", { name: "Finish review after Async and await" });
    await waitFor(() => expect(document.activeElement).toBe(finish));
    fireEvent.click(finish);
    expect(document.activeElement).toBe(screen.getByRole("heading", { name: "Review session done" }));
  });

  it("refreshes drill progress with the next items when they include a learning plan item", async () => {
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/review/complete") return completion() as never;
      if (path === "/api/v1/review") {
        return queue({ totalCount: 1, items: [item()] }) as never;
      }
      if (path === "/api/v1/interview-drill-progress") {
        return [
          {
            profileKey: "dotnet-backend-engineer",
            drillId: "dotnet-async-threadpool",
            rating: "solid",
            updatedAt: "2026-12-20T16:30:00Z",
          },
        ] as never;
      }
      throw new Error(`Unexpected ${path}`);
    });
    renderBoard(
      queue({
        totalCount: 2,
        counts: { learningPlan: 1, quizMiss: 0, drill: 0, prepBank: 0, codingAttempt: 1, total: 2 },
        items: [codingItem()],
      }),
    );

    fireEvent.click(screen.getByRole("button", { name: "Skip for today Distinct values in order" }));
    fireEvent.click(await screen.findByRole("button", { name: "Load next items" }));

    await waitFor(() => expect(screen.getByText("0 of 1 handled")).toBeTruthy());
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/interview-drill-progress");
    // Rated earlier today, so the plan item gets no in-place recall of that drill.
    expect(screen.queryByRole("button", { name: /Practice question/ })).toBeNull();
  });

  it("says nothing else is due when the last shown item was the last due item", async () => {
    apiFetchMock.mockResolvedValueOnce(completion());
    renderBoard(queue({ totalCount: 1, items: [codingItem()] }));

    fireEvent.click(screen.getByRole("button", { name: "Skip for today Distinct values in order" }));

    expect(await screen.findByRole("heading", { name: "Review session done" })).toBeTruthy();
    expect(
      screen.getByText("Nothing else is due today. Rated items come back on their next review date."),
    ).toBeTruthy();
    expect(screen.getByRole("link", { name: "Open Interview Drills" }).getAttribute("href")).toBe("/drills");
  });
});

describe("ReviewQueueBoard empty and error states", () => {
  it("uses first-run copy for a learner with no review history", () => {
    renderBoard(queue({ items: [], totalCount: 0, hasReviewHistory: false }));

    expect(screen.getByRole("heading", { name: "Start your review queue" })).toBeTruthy();
    expect(
      screen.getByText(
        "Rate a drill, Prep Bank question or term to start your review queue. Items come back here on a spaced schedule.",
      ),
    ).toBeTruthy();
    expect(screen.getByRole("link", { name: "Open Interview Drills" }).getAttribute("href")).toBe("/drills");
    expect(screen.queryByText(/caught up/)).toBeNull();
  });

  it("keeps the caught-up copy with the next review date for returning learners", () => {
    renderBoard(
      queue({ items: [], totalCount: 0, nextReviewAt: "2026-12-24T16:00:00Z", hasReviewHistory: true }),
    );

    expect(
      screen.getByRole("heading", {
        name: `Nothing due today; next review on ${formatManilaDate("2026-12-24T16:00:00Z")}.`,
      }),
    ).toBeTruthy();
    expect(
      screen.getByText("You're caught up for now. Keep the loop going with a drill or a study session."),
    ).toBeTruthy();
    expect(screen.getByRole("link", { name: "Study next topic" })).toBeTruthy();
  });

  it("shows a load error, retries through loading to success and focuses the first item", async () => {
    const pending = deferred<ReviewQueueView>();
    apiFetchMock.mockReturnValueOnce(pending.promise);
    renderBoard(null);

    expect(screen.getByRole("alert").textContent).toContain("Couldn't load today's review. Try again.");
    fireEvent.click(screen.getByRole("button", { name: "Retry" }));
    expect(screen.getByText("Loading today's review…")).toBeTruthy();

    pending.resolve(queue({ items: [quizItem()] }));

    await waitFor(() => expect(document.activeElement).toBe(headings()[0]));
  });

  it("focuses the empty heading after Retry returns nothing and the alert after a failed Retry", async () => {
    apiFetchMock.mockResolvedValueOnce(queue({ items: [], totalCount: 0 }));
    renderBoard(null);
    fireEvent.click(screen.getByRole("button", { name: "Retry" }));
    const heading = await screen.findByRole("heading", { name: "Nothing due today." });
    await waitFor(() => expect(document.activeElement).toBe(heading));

    cleanup();
    apiFetchMock.mockRejectedValueOnce(new Error("down"));
    renderBoard(null);
    fireEvent.click(screen.getByRole("button", { name: "Retry" }));
    await waitFor(() => expect(document.activeElement).toBe(screen.getByRole("alert")));
  });
});
