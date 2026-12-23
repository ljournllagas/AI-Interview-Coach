// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { formatManilaDate } from "@/lib/dates";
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
    profileKey: "dotnet-backend-engineer",
    profileDisplayName: ".NET Backend Engineer",
    competencyKey: "dotnet.async-concurrency",
    competencyDisplayName: "Async and concurrency",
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
      source: {
        title: "RFC 9110",
        publisher: "IETF",
        url: "https://www.rfc-editor.org/rfc/rfc9110",
      },
    },
    ...overrides,
  });
}

function explainBackItem(overrides: Partial<ReviewItemView> = {}): ReviewItemView {
  return item({
    source: "explain_back",
    itemKey: "lesson-1:e1",
    title: "Lesson A",
    description: "Key points missed in your latest explanation.",
    dueAt: "2026-12-20T09:00:00Z",
    studyWorkspaceId: "ws-1",
    studyLessonId: "lesson-1",
    quizQuestionId: null,
    explainBackPromptId: "e1",
    explainBackContent: {
      prompt: "Explain caching",
      keyPoints: ["Stores results", "Cuts latency"],
      modelAnswer: "Caching keeps results.",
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
    description: "Rated Needs more practice.",
    dueAt: "2026-12-20T06:00:00Z",
    drillId: "ai-rag-retrieval-quality",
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
    ...overrides,
  };
}

function renderBoard(
  initialQueue: ReviewQueueView | null,
  extras: {
    loadFailed?: boolean;
    learningLevel?: "junior" | "mid" | "senior" | "architect";
    practiceAccess?: ReviewPracticeAccess;
  } = {},
) {
  return render(
    <ReviewQueueBoard
      initialQueue={initialQueue}
      loadFailed={extras.loadFailed ?? initialQueue === null}
      learningLevel={extras.learningLevel ?? "mid"}
      practiceAccess={extras.practiceAccess ?? { available: true }}
    />,
  );
}

beforeEach(() => {
  apiFetchMock.mockReset();
});

afterEach(cleanup);

describe("ReviewQueueBoard", () => {
  it("renders source labels, titles, descriptions, meta and capped summary", () => {
    const learning = item();
    const quiz = quizItem();
    const drill = drillItem();
    renderBoard(
      queue({
        totalCount: 7,
        counts: { learningPlan: 2, quizMiss: 3, drill: 2, prepBank: 0, total: 7 },
        items: [learning, quiz, drill],
      }),
    );

    expect(screen.getByText("3 of 7 due items shown")).toBeTruthy();
    expect(screen.getByText("2 learning plans · 3 quiz misses · 2 drills")).toBeTruthy();
    const list = screen.getByRole("list", { name: "Due review items" });
    expect(within(list).getAllByRole("listitem")).toHaveLength(3);
    for (const label of ["Learning plan", "Quiz question", "Interview drill"]) {
      const chip = within(list).getByText(label);
      expect(chip.tagName).toBe("SPAN");
      expect(chip.className).toContain("rounded-full");
      expect(chip.className).not.toContain("eyebrow");
    }
    const learningHeading = within(list).getByRole("heading", { level: 2, name: learning.title });
    expect(learningHeading).toBeTruthy();
    expect(
      learningHeading.compareDocumentPosition(within(list).getByText("Learning plan")) &
        Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(within(list).getByText(learning.description)).toBeTruthy();
    expect(
      within(list).getByText(`.NET Backend Engineer · Due ${formatManilaDate(learning.dueAt)}`),
    ).toBeTruthy();
    expect(
      within(list).getByText(
        `.NET Backend Engineer · Async and concurrency · Missed ${formatManilaDate(quiz.dueAt)}`,
      ),
    ).toBeTruthy();
    expect(
      within(list).getByText(
        `AI Engineer · Retrieval and search · Rated ${formatManilaDate(drill.dueAt)}`,
      ),
    ).toBeTruthy();
    expect(
      within(list).getByRole("button", { name: "Mark reviewed Lesson A q1" }),
    ).toBeTruthy();
  });

  it("renders inline code in Prep Bank titles and strips backticks from aria labels", () => {
    const backtickItem = item({
      source: "prep_bank",
      itemKey: "dotnet-backend-engineer:dotnet.async-concurrency:junior:1",
      title: "Explain `async` all the way.",
      description: "Rated Needs practice.",
    });
    renderBoard(
      queue({
        totalCount: 1,
        counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 1, total: 1 },
        items: [backtickItem],
      }),
    );

    const heading = screen.getByRole("heading", {
      level: 2,
      name: "Explain async all the way.",
    });
    expect(heading.querySelector("code")?.textContent).toBe("async");
    expect(heading.textContent).not.toContain("`");
    expect(
      screen.getByRole("button", { name: "Mark reviewed Explain async all the way." }),
    ).toBeTruthy();
    expect(screen.queryByRole("button", { name: /`/ })).toBeNull();
    expect(screen.getByRole("list", { name: "Due review items" }).textContent).not.toContain(
      "`",
    );
  });

  it("renders prep bank items with source label, breakdown, Rated meta, deep link and Mark reviewed without practice gating", async () => {
    const prepBankItem = item({
      source: "prep_bank",
      itemKey: "dotnet-backend-engineer:dotnet.async-concurrency:junior:1",
      profileKey: "dotnet-backend-engineer",
      profileDisplayName: ".NET Backend Engineer",
      competencyKey: "dotnet.async-concurrency",
      competencyDisplayName: "Async and concurrency",
      title: "Explain async all the way.",
      description: "Rated Needs practice.",
      dueAt: "2026-12-20T07:00:00Z",
    });
    const completion: ReviewCompletionView = {
      source: "prep_bank",
      itemKey: prepBankItem.itemKey,
      completedAt: "2026-12-21T09:00:00Z",
      nextReviewAt: "2026-12-23T09:00:00Z",
    };
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/review/complete") return completion;
      return queue({
        totalCount: 0,
        counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 0, total: 0 },
        items: [],
      });
    });
    renderBoard(
      queue({
        totalCount: 1,
        counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 1, total: 1 },
        items: [prepBankItem],
      }),
      { practiceAccess: { available: false, label: "Add Gemini API key", href: "/settings#gemini-key" } },
    );

    expect(screen.getByText("1 due today")).toBeTruthy();
    expect(screen.getByText("1 Prep Bank question")).toBeTruthy();
    expect(screen.getByText("Prep Bank")).toBeTruthy();
    expect(screen.getByText("Rated Needs practice.")).toBeTruthy();
    expect(
      screen.getByText(
        `.NET Backend Engineer · Async and concurrency · Rated ${formatManilaDate(prepBankItem.dueAt)}`,
      ),
    ).toBeTruthy();
    const link = screen.getByRole("link", { name: "Open question Explain async all the way." });
    expect(link.getAttribute("href")).toBe(
      "/drills?profile=dotnet-backend-engineer&competency=dotnet.async-concurrency&question=dotnet-backend-engineer%3Adotnet.async-concurrency%3Ajunior%3A1#prep-bank",
    );
    expect(link.classList.contains("bg-primary")).toBe(true);
    const settingsLink = screen.getByRole("link", { name: "Add Gemini API key" });
    expect(settingsLink.getAttribute("href")).toBe("/settings#gemini-key");
    expect(
      settingsLink.compareDocumentPosition(
        screen.getByRole("list", { name: "Due review items" }),
      ) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(screen.queryByRole("link", { name: /Add Gemini API key for/ })).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Mark reviewed Explain async all the way." }));
    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/review/complete", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ source: "prep_bank", itemKey: prepBankItem.itemKey }),
      }),
    );
    expect(await screen.findByText("Nothing due today.")).toBeTruthy();
  });

  it("orders mixed four-source breakdowns and pluralizes Prep Bank questions", () => {
    renderBoard(
      queue({
        totalCount: 5,
        counts: { learningPlan: 1, quizMiss: 1, drill: 1, prepBank: 2, total: 5 },
        items: [item()],
      }),
    );

    expect(
      screen.getByText("1 learning plan · 1 quiz miss · 1 drill · 2 Prep Bank questions"),
    ).toBeTruthy();
  });

  it("normalizes missing or negative prepBank counts to zero and includes prepBank in the total", () => {
    const missing = {
      today: "2026-12-21",
      totalCount: 99,
      counts: { learningPlan: 1, quizMiss: 0, drill: 0, prepBank: -3 },
      nextReviewAt: null,
      items: [item()],
    } as unknown as ReviewQueueView;
    renderBoard(missing);
    expect(screen.getByText("1 due today")).toBeTruthy();
    expect(screen.getByText("1 learning plan")).toBeTruthy();

    cleanup();
    const withPrepBank = {
      today: "2026-12-21",
      totalCount: 1,
      counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 2 },
      nextReviewAt: null,
      items: [
        item({
          source: "prep_bank",
          itemKey: "dotnet-backend-engineer:dotnet.async-concurrency:junior:1",
        }),
      ],
    } as unknown as ReviewQueueView;
    renderBoard(withPrepBank);
    expect(screen.getByText("1 of 2 due items shown")).toBeTruthy();
    expect(screen.getByText("2 Prep Bank questions")).toBeTruthy();
  });

  it("shows the uncapped count when all due items are shown", () => {
    renderBoard(
      queue({
        totalCount: 2,
        counts: { learningPlan: 2, quizMiss: 0, drill: 0, prepBank: 0, total: 2 },
        items: [item(), item({ itemKey: "key-2", title: "Second item" })],
      }),
    );

    expect(screen.getByText("2 due today")).toBeTruthy();
    expect(screen.getByText("2 learning plans")).toBeTruthy();
  });

  it("links learning plan practice and study with the requested level", () => {
    renderBoard(queue(), { learningLevel: "senior" });

    expect(
      screen
        .getByRole("link", { name: "Practice Async and concurrency" })
        .getAttribute("href"),
    ).toBe(
      "/interviews/new?profile=dotnet-backend-engineer&level=senior&mode=learning&competency=dotnet.async-concurrency",
    );
    expect(screen.getByRole("link", { name: "Study Async and concurrency" }).getAttribute("href")).toBe(
      "/study?profile=dotnet-backend-engineer&competency=dotnet.async-concurrency",
    );
  });

  it("links quiz lessons and drills without exposing answer content", () => {
    renderBoard(
      queue({
        totalCount: 2,
        counts: { learningPlan: 0, quizMiss: 1, drill: 1, prepBank: 0, total: 2 },
        items: [quizItem(), drillItem()],
      }),
    );

    expect(screen.getByRole("link", { name: "Open lesson Lesson A q1" }).getAttribute("href")).toBe(
      "/study/ws-1#study-lesson-lesson-1",
    );
    expect(screen.getByText("Missed in the latest quiz attempt.")).toBeTruthy();
    expect(
      screen
        .getByRole("link", { name: "Open drill A confidently wrong RAG answer" })
        .getAttribute("href"),
    ).toBe("/drills?profile=ai-engineer&drill=ai-rag-retrieval-quality");
    expect(document.body.textContent).not.toContain("Explanation");
    expect(document.body.textContent).not.toContain("options");
  });

  it("uses Practice questions and one settings link above the list when AI practice is unavailable", () => {
    const { rerender } = renderBoard(queue(), {
      practiceAccess: { available: false, label: "Add Gemini API key", href: "/settings#gemini-key" },
    });

    const practice = screen.getByRole("link", { name: "Practice questions Async and concurrency" });
    expect(practice.getAttribute("href")).toBe(
      "/drills?view=prep-bank&profile=dotnet-backend-engineer&competency=dotnet.async-concurrency",
    );
    expect(practice.classList.contains("bg-primary")).toBe(true);
    const study = screen.getByRole("link", { name: "Study Async and concurrency" });
    expect(study.classList.contains("bg-primary")).toBe(false);
    const mark = screen.getByRole("button", { name: "Mark reviewed Async and concurrency" });
    expect(mark.classList.contains("bg-primary")).toBe(false);
    const list = screen.getByRole("list", { name: "Due review items" });
    const settingsLinks = screen.getAllByRole("link", { name: "Add Gemini API key" });
    expect(settingsLinks).toHaveLength(1);
    expect(settingsLinks[0].getAttribute("href")).toBe("/settings#gemini-key");
    expect(
      settingsLinks[0].compareDocumentPosition(list) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(screen.queryByRole("link", { name: /Add Gemini API key for/ })).toBeNull();

    rerender(
      <ReviewQueueBoard
        initialQueue={queue()}
        loadFailed={false}
        learningLevel="mid"
        practiceAccess={{
          available: false,
          label: "Review AI consent",
          href: "/settings#privacy",
        }}
      />,
    );
    const consentLinks = screen.getAllByRole("link", { name: "Review AI consent" });
    expect(consentLinks).toHaveLength(1);
    expect(consentLinks[0].getAttribute("href")).toBe("/settings#privacy");
    expect(screen.queryByRole("link", { name: /Review AI consent for/ })).toBeNull();
    expect(
      screen.getByRole("link", { name: "Practice questions Async and concurrency" }),
    ).toBeTruthy();
  });

  it("renders the empty copy with and without a next review date", () => {
    const nextReviewAt = "2026-12-24T04:00:00Z";
    renderBoard(
      queue({
        totalCount: 0,
        counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 0, total: 0 },
        nextReviewAt,
        items: [],
      }),
    );
    expect(
      screen.getByRole("heading", {
        level: 2,
        name: `Nothing due today; next review on ${formatManilaDate(nextReviewAt)}.`,
      }),
    ).toBeTruthy();
    expect(screen.getByRole("link", { name: "Open Interview Drills" }).getAttribute("href")).toBe(
      "/drills",
    );
    expect(screen.getByRole("link", { name: "Study next topic" }).getAttribute("href")).toBe(
      "/study",
    );
    expect(
      screen.getByText(
        "You're caught up for now. Keep the loop going with a drill or a study session.",
      ),
    ).toBeTruthy();

    cleanup();
    renderBoard(
      queue({
        totalCount: 0,
        counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 0, total: 0 },
        nextReviewAt: null,
        items: [],
      }),
    );
    expect(screen.getByRole("heading", { level: 2, name: "Nothing due today." })).toBeTruthy();
    expect(screen.getByRole("link", { name: "Open Interview Drills" })).toBeTruthy();
    expect(screen.getByRole("link", { name: "Study next topic" })).toBeTruthy();
  });

  it("shows a load error, retries through loading to success, and restores the alert on failure", async () => {
    renderBoard(null, { loadFailed: true });
    expect(screen.getByText("Couldn't load today's review. Try again.")).toBeTruthy();
    let resolveQueue: (value: ReviewQueueView) => void = () => undefined;
    apiFetchMock.mockReturnValue(
      new Promise<ReviewQueueView>((resolve) => {
        resolveQueue = resolve;
      }),
    );

    fireEvent.click(screen.getByRole("button", { name: "Retry" }));
    expect(await screen.findByText("Loading today's review…")).toBeTruthy();
    resolveQueue(queue());
    expect(await screen.findByText("1 due today")).toBeTruthy();
    const heading = screen.getByRole("heading", { level: 2, name: "Async and concurrency" });
    await waitFor(() => expect(document.activeElement).toBe(heading));
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/review");

    cleanup();
    renderBoard(null, { loadFailed: true });
    apiFetchMock.mockRejectedValueOnce(new Error("offline"));
    fireEvent.click(screen.getByRole("button", { name: "Retry" }));
    expect(await screen.findByText("Couldn't load today's review. Try again.")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Retry" })).toBeTruthy();
    const alert = screen.getByRole("alert");
    await waitFor(() => expect(document.activeElement).toBe(alert));
  });

  it("focuses the empty-state heading after Retry succeeds with an empty queue", async () => {
    renderBoard(null, { loadFailed: true });
    apiFetchMock.mockResolvedValueOnce(
      queue({
        totalCount: 0,
        counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 0, total: 0 },
        items: [],
      }),
    );

    fireEvent.click(screen.getByRole("button", { name: "Retry" }));

    const heading = await screen.findByRole("heading", { level: 2, name: "Nothing due today." });
    expect(heading.getAttribute("tabindex")).toBe("-1");
    await waitFor(() => expect(document.activeElement).toBe(heading));
  });

  it("focuses the alert again when Retry fails from the already-empty load-error state", async () => {
    renderBoard(null, { loadFailed: true });
    apiFetchMock.mockRejectedValueOnce(new Error("offline"));

    fireEvent.click(screen.getByRole("button", { name: "Retry" }));

    expect(await screen.findByText("Couldn't load today's review. Try again.")).toBeTruthy();
    const alert = screen.getByRole("alert");
    expect(alert.getAttribute("tabindex")).toBe("-1");
    await waitFor(() => expect(document.activeElement).toBe(alert));
  });

  it("marks reviewed with JSON, disables all buttons, announces from the completion before refetch", async () => {
    const completion: ReviewCompletionView = {
      source: "learning_plan",
      itemKey: "key-1",
      completedAt: "2026-12-21T09:00:00Z",
      nextReviewAt: "2026-12-22T09:00:00Z",
    };
    const first = item();
    const second = item({
      itemKey: "key-2",
      competencyKey: "dotnet.csharp-type-system",
      competencyDisplayName: "C# type system and language features",
      title: "C# type system and language features",
    });
    let resolveRefetch: (value: ReviewQueueView) => void = () => undefined;
    const pendingRefetch = new Promise<ReviewQueueView>((resolve) => {
      resolveRefetch = resolve;
    });
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/review/complete") return completion;
      return pendingRefetch;
    });
    renderBoard(
      queue({
        totalCount: 2,
        counts: { learningPlan: 2, quizMiss: 0, drill: 0, prepBank: 0, total: 2 },
        items: [first, second],
      }),
    );

    const markButton = screen.getByRole("button", { name: `Mark reviewed ${first.title}` });
    fireEvent.click(markButton);

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/review/complete", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ source: "learning_plan", itemKey: first.itemKey }),
      }),
    );
    const buttons = screen.getAllByRole("button", { name: /Mark reviewed|Saving/ });
    expect(buttons).toHaveLength(2);
    expect(buttons.every((button) => (button as HTMLButtonElement).disabled)).toBe(true);
    expect(screen.getByText("Saving…")).toBeTruthy();
    expect(
      await screen.findByText(
        `Marked reviewed. Next review on ${formatManilaDate(completion.nextReviewAt)}.`,
      ),
    ).toBeTruthy();

    resolveRefetch(
      queue({
        totalCount: 0,
        counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 0, total: 0 },
        nextReviewAt: null,
        items: [],
      }),
    );
    expect(await screen.findByText("Nothing due today.")).toBeTruthy();
    expect(
      screen.getByText(
        `Marked reviewed. Next review on ${formatManilaDate(completion.nextReviewAt)}.`,
      ),
    ).toBeTruthy();
    const emptyHeading = screen.getByRole("heading", { level: 2, name: "Nothing due today." });
    expect(emptyHeading.getAttribute("tabindex")).toBe("-1");
    await waitFor(() => expect(document.activeElement).toBe(emptyHeading));
  });

  it("focuses the next remaining item heading after Mark reviewed removes the current item", async () => {
    const completion: ReviewCompletionView = {
      source: "learning_plan",
      itemKey: "key-1",
      completedAt: "2026-12-21T09:00:00Z",
      nextReviewAt: "2026-12-22T09:00:00Z",
    };
    const first = item();
    const second = item({
      itemKey: "key-2",
      competencyKey: "dotnet.csharp-type-system",
      competencyDisplayName: "C# type system and language features",
      title: "C# type system and language features",
    });
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/review/complete") return completion;
      if (path === "/api/v1/review") {
        return queue({
          totalCount: 1,
          counts: { learningPlan: 1, quizMiss: 0, drill: 0, prepBank: 0, total: 1 },
          items: [second],
        });
      }
      throw new Error(`unexpected request: ${path}`);
    });
    renderBoard(
      queue({
        totalCount: 2,
        counts: { learningPlan: 2, quizMiss: 0, drill: 0, prepBank: 0, total: 2 },
        items: [first, second],
      }),
    );

    fireEvent.click(screen.getByRole("button", { name: `Mark reviewed ${first.title}` }));

    const heading = await screen.findByRole("heading", { level: 2, name: second.title });
    expect(
      await screen.findByText(
        `Marked reviewed. Next review on ${formatManilaDate(completion.nextReviewAt)}.`,
      ),
    ).toBeTruthy();
    expect(screen.queryByText(first.title)).toBeNull();
    expect(heading.getAttribute("tabindex")).toBe("-1");
    await waitFor(() => expect(document.activeElement).toBe(heading));
  });

  it("refills the queue after a successful refetch", async () => {
    const completion: ReviewCompletionView = {
      source: "learning_plan",
      itemKey: "key-1",
      completedAt: "2026-12-21T09:00:00Z",
      nextReviewAt: "2026-12-22T09:00:00Z",
    };
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/review/complete") return completion;
      return queue({
        items: [item({ itemKey: "key-2", title: "Refilled item" })],
      });
    });
    renderBoard(queue());

    fireEvent.click(screen.getByRole("button", { name: "Mark reviewed Async and concurrency" }));

    expect(await screen.findByText("Refilled item")).toBeTruthy();
    expect(screen.queryByText("Async and concurrency")).toBeNull();
  });

  it("keeps the item, re-enables buttons and clears the action error on the next attempt", async () => {
    const completion: ReviewCompletionView = {
      source: "learning_plan",
      itemKey: "key-1",
      completedAt: "2026-12-21T09:00:00Z",
      nextReviewAt: "2026-12-22T09:00:00Z",
    };
    apiFetchMock.mockRejectedValueOnce(new Error("offline"));
    renderBoard(queue());

    fireEvent.click(screen.getByRole("button", { name: "Mark reviewed Async and concurrency" }));
    expect(await screen.findByText("Couldn't update this review item. Try again.")).toBeTruthy();
    const actionAlert = screen.getByRole("alert");
    expect(actionAlert.getAttribute("tabindex")).toBe("-1");
    expect(actionAlert.className).toContain("focus-visible:ring-2");
    await waitFor(() => expect(document.activeElement).toBe(actionAlert));
    expect(screen.getByRole("heading", { level: 2, name: "Async and concurrency" })).toBeTruthy();
    const retryButton = screen.getByRole("button", { name: "Mark reviewed Async and concurrency" });
    expect((retryButton as HTMLButtonElement).disabled).toBe(false);

    let resolveRetry: (value: ReviewCompletionView) => void = () => undefined;
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/review/complete") {
        return new Promise<ReviewCompletionView>((resolve) => {
          resolveRetry = resolve;
        });
      }
      return queue({
        totalCount: 0,
        counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 0, total: 0 },
        items: [],
      });
    });
    fireEvent.click(retryButton);
    await waitFor(() =>
      expect(screen.queryByText("Couldn't update this review item. Try again.")).toBeNull(),
    );
    resolveRetry(completion);
    expect(await screen.findByText("Nothing due today.")).toBeTruthy();
  });

  it("shows the load error with Retry when the refetch after completion fails", async () => {
    const completion: ReviewCompletionView = {
      source: "learning_plan",
      itemKey: "key-1",
      completedAt: "2026-12-21T09:00:00Z",
      nextReviewAt: "2026-12-22T09:00:00Z",
    };
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/review/complete") return completion;
      throw new Error("offline");
    });
    renderBoard(queue());

    fireEvent.click(screen.getByRole("button", { name: "Mark reviewed Async and concurrency" }));

    expect(await screen.findByText("Couldn't load today's review. Try again.")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Retry" })).toBeTruthy();
    expect(
      screen.getByText(
        `Marked reviewed. Next review on ${formatManilaDate(completion.nextReviewAt)}.`,
      ),
    ).toBeTruthy();
    const alert = screen.getByRole("alert");
    expect(alert.getAttribute("tabindex")).toBe("-1");
    await waitFor(() => expect(document.activeElement).toBe(alert));
  });

  it("ignores a retry response that resolves after unmount", async () => {
    let resolveQueue: (value: ReviewQueueView) => void = () => undefined;
    apiFetchMock.mockReturnValue(
      new Promise<ReviewQueueView>((resolve) => {
        resolveQueue = resolve;
      }),
    );
    const { unmount } = renderBoard(null, { loadFailed: true });

    fireEvent.click(screen.getByRole("button", { name: "Retry" }));
    await waitFor(() => expect(apiFetchMock).toHaveBeenCalled());
    unmount();
    resolveQueue(queue());
    await Promise.resolve();
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
  });

  it("renders recall toggles only for eligible items and expands quiz content in place", () => {
    const learning = item();
    const quiz = quizItem();
    const drill = drillItem();
    const prepBank = prepBankItem();
    renderBoard(
      queue({
        totalCount: 4,
        counts: { learningPlan: 1, quizMiss: 1, drill: 1, prepBank: 1, total: 4 },
        items: [learning, quiz, drill, prepBank],
      }),
    );

    expect(screen.getByRole("button", { name: "Practice question Lesson A q1" })).toBeTruthy();
    expect(
      screen.getByRole("button", { name: "Practice question A confidently wrong RAG answer" }),
    ).toBeTruthy();
    expect(
      screen.getByRole("button", { name: `Practice question ${prepBank.title}` }),
    ).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Practice question Async and concurrency" })).toBeNull();
    expect(screen.getByText("4 due today")).toBeTruthy();
    expect(apiFetchMock).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole("button", { name: "Practice question Lesson A q1" }));

    expect(screen.getByText("Which is safe?")).toBeTruthy();
    expect(screen.getByText("Retry twice")).toBeTruthy();
    expect(screen.getByText("4 due today")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Mark reviewed Lesson A q1" })).toBeTruthy();
    expect(apiFetchMock).not.toHaveBeenCalled();
  });

  it("refreshes the queue when a Prep Bank rating changes due state", async () => {
    const prepBank = prepBankItem();
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/prep-bank-progress") return [];
      if (path.startsWith("/api/v1/prep-bank-progress/")) {
        return {
          profileKey: "dotnet-backend-engineer",
          questionId: prepBank.itemKey,
          rating: "got-it",
          answerDraft: null,
          saved: false,
          updatedAt: "2026-12-21T01:00:00Z",
        };
      }
      if (path === "/api/v1/review") {
        return queue({
          totalCount: 0,
          counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 0, total: 0 },
          items: [],
        });
      }
      throw new Error(`unexpected request: ${path}`);
    });
    renderBoard(
      queue({
        totalCount: 1,
        counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 1, total: 1 },
        items: [prepBank],
      }),
    );
    fireEvent.click(screen.getByRole("button", { name: `Practice question ${prepBank.title}` }));
    expect(await screen.findByText("Saved state: Not practiced")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: `Got it ${prepBank.title}` }));

    expect(await screen.findByText("Nothing due today.")).toBeTruthy();
    expect(
      screen.getByText("Saved rating: Got it. Removed from today's review."),
    ).toBeTruthy();
    const emptyState = screen.getByText("Nothing due today.");
    expect(emptyState.getAttribute("tabindex")).toBe("-1");
    await waitFor(() => expect(document.activeElement).toBe(emptyState));
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/prep-bank-progress/dotnet-backend-engineer/dotnet-backend-engineer%3Adotnet.async-concurrency%3Ajunior%3A1",
      {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ rating: "got-it", answerDraft: null, saved: false }),
      },
    );
    expect(apiFetchMock.mock.calls.some(([path]) => path === "/api/v1/review/complete")).toBe(
      false,
    );
  });

  it("announces and focuses the next due item after a Prep Bank rating removes one", async () => {
    const prepBank = prepBankItem();
    const remaining = item({
      source: "glossary",
      itemKey: "async-await",
      profileKey: null,
      profileDisplayName: null,
      competencyKey: null,
      competencyDisplayName: null,
      title: "Async and await",
      description: "Rated Needs practice.",
      dueAt: "2026-12-20T08:00:00Z",
    });
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/prep-bank-progress") return [];
      if (path.startsWith("/api/v1/prep-bank-progress/")) {
        return {
          profileKey: "dotnet-backend-engineer",
          questionId: prepBank.itemKey,
          rating: "got-it",
          answerDraft: null,
          saved: false,
          updatedAt: "2026-12-21T01:00:00Z",
        };
      }
      if (path === "/api/v1/review") {
        return queue({
          totalCount: 1,
          counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 0, glossary: 1, total: 1 },
          items: [remaining],
        });
      }
      throw new Error(`unexpected request: ${path}`);
    });
    renderBoard(
      queue({
        totalCount: 2,
        counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 1, glossary: 1, total: 2 },
        items: [prepBank, remaining],
      }),
    );
    fireEvent.click(screen.getByRole("button", { name: `Practice question ${prepBank.title}` }));
    expect(await screen.findByText("Saved state: Not practiced")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: `Got it ${prepBank.title}` }));

    expect(
      await screen.findByText("Saved rating: Got it. Removed from today's review."),
    ).toBeTruthy();
    const heading = await screen.findByRole("heading", { level: 2, name: remaining.title });
    expect(heading.getAttribute("tabindex")).toBe("-1");
    expect(heading.className).toContain("focus-visible:ring-2");
    await waitFor(() => expect(document.activeElement).toBe(heading));
  });

  it("announces and focuses the next due item after a Drill rating removes one", async () => {
    const drill = drillItem();
    const remaining = item({
      source: "glossary",
      itemKey: "async-await",
      profileKey: null,
      profileDisplayName: null,
      competencyKey: null,
      competencyDisplayName: null,
      title: "Async and await",
      description: "Rated Needs practice.",
      dueAt: "2026-12-20T08:00:00Z",
    });
    const drillRow = {
      profileKey: "ai-engineer",
      drillId: "ai-rag-retrieval-quality",
      competencyKey: "ai.retrieval-search",
      rating: "needs-practice",
      updatedAt: "2026-12-20T00:00:00Z",
    };
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/interview-drill-progress") return [drillRow];
      if (path.startsWith("/api/v1/interview-drill-progress/")) {
        return { ...drillRow, rating: "solid", updatedAt: "2026-12-21T01:00:00Z" };
      }
      if (path === "/api/v1/review") {
        return queue({
          totalCount: 1,
          counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 0, glossary: 1, total: 1 },
          items: [remaining],
        });
      }
      throw new Error(`unexpected request: ${path}`);
    });
    renderBoard(
      queue({
        totalCount: 2,
        counts: { learningPlan: 0, quizMiss: 0, drill: 1, prepBank: 0, glossary: 1, total: 2 },
        items: [drill, remaining],
      }),
    );
    fireEvent.click(screen.getByRole("button", { name: `Practice question ${drill.title}` }));
    expect(await screen.findByText("Saved rating: Needs more practice")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: `Solid ${drill.title}` }));

    expect(
      await screen.findByText("Saved rating: Solid. Removed from today's review."),
    ).toBeTruthy();
    const heading = await screen.findByRole("heading", { level: 2, name: remaining.title });
    await waitFor(() => expect(document.activeElement).toBe(heading));
  });

  it("shows the load error with Retry when the queue refresh after a rating fails", async () => {
    const prepBank = prepBankItem();
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/prep-bank-progress") return [];
      if (path.startsWith("/api/v1/prep-bank-progress/")) {
        return {
          profileKey: "dotnet-backend-engineer",
          questionId: prepBank.itemKey,
          rating: "got-it",
          answerDraft: null,
          saved: false,
          updatedAt: "2026-12-21T01:00:00Z",
        };
      }
      if (path === "/api/v1/review") throw new Error("offline");
      throw new Error(`unexpected request: ${path}`);
    });
    renderBoard(
      queue({
        totalCount: 1,
        counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 1, total: 1 },
        items: [prepBank],
      }),
    );
    fireEvent.click(screen.getByRole("button", { name: `Practice question ${prepBank.title}` }));
    expect(await screen.findByText("Saved state: Not practiced")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: `Got it ${prepBank.title}` }));

    expect(await screen.findByText("Couldn't load today's review. Try again.")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Retry" })).toBeTruthy();
    expect(
      screen.getByText("Saved rating: Got it. Removed from today's review."),
    ).toBeTruthy();
    const alert = screen.getByRole("alert");
    await waitFor(() => expect(document.activeElement).toBe(alert));
    expect(apiFetchMock.mock.calls.some(([path]) => path === "/api/v1/review/complete")).toBe(
      false,
    );
  });

  it("marks a quiz item reviewed without checking or creating quiz attempts", async () => {
    const quiz = quizItem();
    const completion: ReviewCompletionView = {
      source: "quiz_miss",
      itemKey: quiz.itemKey,
      completedAt: "2026-12-21T09:00:00Z",
      nextReviewAt: "2026-12-23T09:00:00Z",
    };
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/review/complete") return completion;
      if (path === "/api/v1/review") {
        return queue({
          totalCount: 0,
          counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 0, total: 0 },
          items: [],
        });
      }
      throw new Error(`unexpected request: ${path}`);
    });
    renderBoard(
      queue({
        totalCount: 1,
        counts: { learningPlan: 0, quizMiss: 1, drill: 0, prepBank: 0, total: 1 },
        items: [quiz],
      }),
    );

    fireEvent.click(screen.getByRole("button", { name: "Mark reviewed Lesson A q1" }));

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/review/complete", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ source: "quiz_miss", itemKey: quiz.itemKey }),
      }),
    );
    expect(await screen.findByText("Nothing due today.")).toBeTruthy();
    expect(
      apiFetchMock.mock.calls.some(
        ([path]) => path.includes("/quiz-attempts") || path.includes("/quiz-checks"),
      ),
    ).toBe(false);
  });

  it("renders only the first learning plan Practice link as a solid primary", () => {
    renderBoard(
      queue({
        totalCount: 2,
        counts: { learningPlan: 2, quizMiss: 0, drill: 0, prepBank: 0, total: 2 },
        items: [
          item(),
          item({
            itemKey: "key-2",
            competencyKey: "dotnet.csharp-type-system",
            competencyDisplayName: "C# type system and language features",
            title: "C# type system and language features",
          }),
        ],
      }),
    );

    const links = screen.getAllByRole("link", { name: /^Practice / });
    expect(links).toHaveLength(2);
    expect(links[0].textContent).toBe("Practice");
    expect(links[1].textContent).toBe("Practice");
    expect(links[0].classList.contains("bg-primary")).toBe(true);
    expect(links[1].classList.contains("bg-primary")).toBe(false);
    expect(links[1].classList.contains("border-border-control")).toBe(true);
    expect(links[0].getAttribute("aria-label")).toBe("Practice Async and concurrency");
    expect(links[1].getAttribute("aria-label")).toBe(
      "Practice C# type system and language features",
    );
  });

  it("renders glossary items with source label, Rated meta, Practice term link and Mark reviewed", () => {
    const glossary = item({
      source: "glossary",
      itemKey: "async-await",
      profileKey: null,
      profileDisplayName: null,
      competencyKey: null,
      competencyDisplayName: null,
      title: "Async and await",
      description: "Rated Needs practice.",
      dueAt: "2026-12-20T08:00:00Z",
    });
    renderBoard(
      queue({
        totalCount: 1,
        counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 0, glossary: 1, total: 1 },
        items: [glossary],
      }),
    );

    expect(screen.getByText("Glossary")).toBeTruthy();
    expect(screen.getByText("Rated Needs practice.")).toBeTruthy();
    expect(screen.getByText(`Rated ${formatManilaDate("2026-12-20T08:00:00Z")}`)).toBeTruthy();
    const practiceLink = screen.getByRole("link", { name: "Practice term Async and await" });
    expect(practiceLink.textContent).toBe("Practice term");
    expect(practiceLink.getAttribute("href")).toBe(
      `/glossary?practice=${encodeURIComponent("async-await")}`,
    );
    expect(screen.getByRole("button", { name: "Mark reviewed Async and await" })).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Practice question Async and await" })).toBeNull();
  });

  it("renders explain_back items with distinct prompt names and Open lesson links", () => {
    const first = explainBackItem({ itemKey: "lesson-1:e1", explainBackPromptId: "e1" });
    const second = explainBackItem({
      itemKey: "lesson-1:e2",
      explainBackPromptId: "e2",
      explainBackContent: {
        prompt: "Explain queues",
        keyPoints: ["Buffers work", "Decouples services"],
        modelAnswer: "Queues buffer work.",
      },
    });
    renderBoard(
      queue({
        totalCount: 2,
        counts: {
          learningPlan: 0,
          quizMiss: 0,
          drill: 0,
          prepBank: 0,
          glossary: 0,
          explainBack: 2,
          total: 2,
        },
        items: [first, second],
      }),
    );

    expect(screen.getAllByText("Explain it back")).toHaveLength(2);
    const firstOpen = screen.getByRole("link", { name: "Open lesson Lesson A e1" });
    expect(firstOpen.getAttribute("href")).toBe("/study/ws-1#study-lesson-lesson-1");
    const secondOpen = screen.getByRole("link", { name: "Open lesson Lesson A e2" });
    expect(secondOpen.getAttribute("href")).toBe("/study/ws-1#study-lesson-lesson-1");
    expect(screen.getByRole("button", { name: "Mark reviewed Lesson A e1" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Mark reviewed Lesson A e2" })).toBeTruthy();
  });

  it("renders coding_attempt and interview practice_drill items with labels and deep links", () => {
    const coding = item({
      source: "coding_attempt",
      itemKey: "dotnet-backend-engineer:distinct-in-order",
      profileKey: "dotnet-backend-engineer",
      profileDisplayName: ".NET Backend Engineer",
      competencyKey: null,
      competencyDisplayName: null,
      title: "Distinct values in order",
      description: "Latest attempt passed 2 of 5 tests.",
      dueAt: "2026-12-20T06:00:00Z",
      codingChallengeKey: "distinct-in-order",
      practiceDrillId: null,
      practiceDrillSourceInterviewId: null,
      practiceDrillSourceJobDescriptionId: null,
    });
    const interviewId = "11111111-1111-1111-1111-111111111111";
    const practice = item({
      source: "practice_drill",
      itemKey: "22222222-2222-2222-2222-222222222222",
      profileKey: "dotnet-backend-engineer",
      profileDisplayName: ".NET Backend Engineer",
      competencyKey: "dotnet.async-concurrency",
      competencyDisplayName: "Async and concurrency",
      title: "How do you prevent deadlocks?",
      description: "Scored below target in your latest practice drill.",
      dueAt: "2026-12-21T01:00:00Z",
      codingChallengeKey: null,
      practiceDrillId: "22222222-2222-2222-2222-222222222222",
      practiceDrillSourceInterviewId: interviewId,
      practiceDrillSourceJobDescriptionId: null,
    });
    renderBoard(
      queue({
        totalCount: 2,
        counts: {
          learningPlan: 0,
          quizMiss: 0,
          drill: 0,
          prepBank: 0,
          codingAttempt: 1,
          practiceDrill: 1,
          total: 2,
        },
        items: [coding, practice],
      }),
    );

    expect(screen.getByText("Coding Lab")).toBeTruthy();
    expect(screen.getByText("Practice drill")).toBeTruthy();
    const challengeLink = screen.getByRole("link", {
      name: "Open challenge Distinct values in order",
    });
    expect(challengeLink.getAttribute("href")).toBe("/coding?challenge=distinct-in-order");
    expect(challengeLink.className).toContain("min-h-11");
    expect(screen.getByRole("button", { name: "Mark reviewed Distinct values in order" })).toBeTruthy();

    const dueLabel = `Evaluated ${formatManilaDate(practice.dueAt)}`;
    const practiceSuffix = `${practice.title} ${dueLabel}`;
    const drillLink = screen.getByRole("link", { name: `Open practice drill ${practiceSuffix}` });
    expect(drillLink.getAttribute("href")).toBe(`/practice/${practice.practiceDrillId}`);
    expect(drillLink.className).toContain("min-h-11");
    const reportLink = screen.getByRole("link", { name: `Open report ${practiceSuffix}` });
    expect(reportLink.getAttribute("href")).toBe(
      `/interviews/${interviewId}#report-questions`,
    );
    expect(reportLink.className).toContain("min-h-11");
    expect(screen.getByRole("button", { name: `Mark reviewed ${practiceSuffix}` })).toBeTruthy();
  });

  it("renders Prep Brief practice_drill items with Open prep brief and no Open report", () => {
    const jobId = "33333333-3333-3333-3333-333333333333";
    const practice = item({
      source: "practice_drill",
      itemKey: "44444444-4444-4444-4444-444444444444",
      title: "Explain caching.",
      description: "Scored below target in your latest practice drill.",
      dueAt: "2026-12-21T01:00:00Z",
      codingChallengeKey: null,
      practiceDrillId: "44444444-4444-4444-4444-444444444444",
      practiceDrillSourceInterviewId: null,
      practiceDrillSourceJobDescriptionId: jobId,
    });
    renderBoard(
      queue({
        totalCount: 1,
        counts: {
          learningPlan: 0,
          quizMiss: 0,
          drill: 0,
          prepBank: 0,
          codingAttempt: 0,
          practiceDrill: 1,
          total: 1,
        },
        items: [practice],
      }),
    );

    const suffix = `Explain caching. Evaluated ${formatManilaDate(practice.dueAt)}`;
    expect(
      screen.getByRole("link", { name: `Open practice drill ${suffix}` }).getAttribute("href"),
    ).toBe("/practice/44444444-4444-4444-4444-444444444444");
    expect(
      screen.getByRole("link", { name: `Open prep brief ${suffix}` }).getAttribute("href"),
    ).toBe(`/job-descriptions/${jobId}#prep-brief`);
    expect(screen.queryByRole("link", { name: /^Open report/ })).toBeNull();
  });

  it("shows no weak-evidence deep links when link fields are null and still offers Mark reviewed", () => {
    const coding = item({
      source: "coding_attempt",
      itemKey: "dotnet-backend-engineer:distinct-in-order",
      title: "Distinct values in order",
      description: "Latest attempt passed 2 of 5 tests.",
      dueAt: "2026-12-20T06:00:00Z",
      codingChallengeKey: null,
      practiceDrillId: null,
      practiceDrillSourceInterviewId: null,
      practiceDrillSourceJobDescriptionId: null,
    });
    const practice = item({
      source: "practice_drill",
      itemKey: "55555555-5555-5555-5555-555555555555",
      title: "Question?",
      description: "Scored below target in your latest practice drill.",
      dueAt: "2026-12-21T01:00:00Z",
      codingChallengeKey: null,
      practiceDrillId: null,
      practiceDrillSourceInterviewId: null,
      practiceDrillSourceJobDescriptionId: null,
    });
    renderBoard(
      queue({
        totalCount: 2,
        counts: {
          learningPlan: 0,
          quizMiss: 0,
          drill: 0,
          prepBank: 0,
          codingAttempt: 1,
          practiceDrill: 1,
          total: 2,
        },
        items: [coding, practice],
      }),
    );

    expect(screen.queryByRole("link", { name: /^Open challenge/ })).toBeNull();
    expect(screen.queryByRole("link", { name: /^Open practice drill/ })).toBeNull();
    expect(screen.queryByRole("link", { name: /^Open report/ })).toBeNull();
    expect(screen.queryByRole("link", { name: /^Open prep brief/ })).toBeNull();
    const firstMark = screen.getByRole("button", {
      name: "Mark reviewed Distinct values in order",
    });
    expect(firstMark.classList.contains("bg-primary")).toBe(true);
    const secondMark = screen.getByRole("button", {
      name: `Mark reviewed Question? Evaluated ${formatManilaDate(practice.dueAt)}`,
    });
    expect(secondMark.classList.contains("bg-primary")).toBe(false);
  });

  it("gives same-question practice drills distinct Mark reviewed names by evaluated date", () => {
    const first = item({
      source: "practice_drill",
      itemKey: "66666666-6666-6666-6666-666666666666",
      title: "Same question?",
      description: "Scored below target in your latest practice drill.",
      dueAt: "2026-12-20T01:00:00Z",
      codingChallengeKey: null,
      practiceDrillId: "66666666-6666-6666-6666-666666666666",
      practiceDrillSourceInterviewId: null,
      practiceDrillSourceJobDescriptionId: null,
    });
    const second = item({
      source: "practice_drill",
      itemKey: "77777777-7777-7777-7777-777777777777",
      title: "Same question?",
      description: "Scored below target in your latest practice drill.",
      dueAt: "2026-12-21T01:00:00Z",
      codingChallengeKey: null,
      practiceDrillId: "77777777-7777-7777-7777-777777777777",
      practiceDrillSourceInterviewId: null,
      practiceDrillSourceJobDescriptionId: null,
    });
    renderBoard(
      queue({
        totalCount: 2,
        counts: {
          learningPlan: 0,
          quizMiss: 0,
          drill: 0,
          prepBank: 0,
          codingAttempt: 0,
          practiceDrill: 2,
          total: 2,
        },
        items: [first, second],
      }),
    );

    const firstSuffix = `Same question? Evaluated ${formatManilaDate(first.dueAt)}`;
    const secondSuffix = `Same question? Evaluated ${formatManilaDate(second.dueAt)}`;
    expect(firstSuffix).not.toBe(secondSuffix);
    expect(screen.getByRole("button", { name: `Mark reviewed ${firstSuffix}` })).toBeTruthy();
    expect(screen.getByRole("button", { name: `Mark reviewed ${secondSuffix}` })).toBeTruthy();
  });

  it("marks a coding_attempt item reviewed with its source and itemKey", async () => {
    const coding = item({
      source: "coding_attempt",
      itemKey: "dotnet-backend-engineer:distinct-in-order",
      title: "Distinct values in order",
      description: "Latest attempt passed 2 of 5 tests.",
      dueAt: "2026-12-20T06:00:00Z",
      codingChallengeKey: "distinct-in-order",
      practiceDrillId: null,
      practiceDrillSourceInterviewId: null,
      practiceDrillSourceJobDescriptionId: null,
    });
    const completion: ReviewCompletionView = {
      source: "coding_attempt",
      itemKey: coding.itemKey,
      completedAt: "2026-12-21T09:00:00Z",
      nextReviewAt: "2026-12-23T09:00:00Z",
    };
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/review/complete") return completion;
      if (path === "/api/v1/review") {
        return queue({
          totalCount: 0,
          counts: {
            learningPlan: 0,
            quizMiss: 0,
            drill: 0,
            prepBank: 0,
            codingAttempt: 0,
            practiceDrill: 0,
            total: 0,
          },
          items: [],
        });
      }
      throw new Error(`unexpected request: ${path}`);
    });
    renderBoard(
      queue({
        totalCount: 1,
        counts: {
          learningPlan: 0,
          quizMiss: 0,
          drill: 0,
          prepBank: 0,
          codingAttempt: 1,
          practiceDrill: 0,
          total: 1,
        },
        items: [coding],
      }),
    );

    fireEvent.click(screen.getByRole("button", { name: "Mark reviewed Distinct values in order" }));

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/review/complete", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ source: "coding_attempt", itemKey: coding.itemKey }),
      }),
    );
    expect(await screen.findByText("Nothing due today.")).toBeTruthy();
  });

  it("makes only the first action of the first item solid for every source type", () => {
    const glossaryItem = item({
      source: "glossary",
      itemKey: "async-await",
      profileKey: null,
      profileDisplayName: null,
      competencyKey: null,
      competencyDisplayName: null,
      title: "Async and await",
    });
    const codingItem = item({
      source: "coding_attempt",
      itemKey: "coding-1",
      title: "Distinct values in order",
      quizQuestionId: null,
      codingChallengeKey: "distinct-in-order",
    });
    const practiceDrillItem = item({
      source: "practice_drill",
      itemKey: "practice-1",
      title: "Practice answer",
      quizQuestionId: null,
      practiceDrillId: "pd-1",
    });
    const cases: Array<{ entry: ReviewItemView; action: RegExp }> = [
      { entry: item(), action: /^Practice Async and concurrency$/ },
      { entry: quizItem(), action: /^Open lesson Lesson A q1$/ },
      { entry: drillItem(), action: /^Open drill A confidently wrong RAG answer$/ },
      { entry: prepBankItem(), action: /^Open question Explain async all the way\.$/ },
      { entry: glossaryItem, action: /^Practice term Async and await$/ },
      { entry: codingItem, action: /^Open challenge Distinct values in order$/ },
      { entry: practiceDrillItem, action: /^Open practice drill Practice answer/ },
    ];

    for (const { entry, action } of cases) {
      renderBoard(queue({ totalCount: 1, items: [entry] }));
      const link = screen.getByRole("link", { name: action });
      expect(link.classList.contains("bg-primary")).toBe(true);
      const mark = screen.getByRole("button", { name: /^Mark reviewed/ });
      expect(mark.classList.contains("bg-primary")).toBe(false);
      cleanup();
    }

    renderBoard(queue({ totalCount: 2, items: [quizItem(), drillItem()] }));
    expect(
      screen.getByRole("link", { name: "Open lesson Lesson A q1" }).classList.contains("bg-primary"),
    ).toBe(true);
    expect(
      screen
        .getByRole("link", { name: /^Open drill A confidently wrong RAG answer$/ })
        .classList.contains("bg-primary"),
    ).toBe(false);
  });
});
