// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { loadAnswerLibrary } from "@/lib/answer-library/client";
import { normalizeAnswerLibrary } from "@/lib/answer-library/types";
import type { AnswerLibraryData } from "@/lib/answer-library/types";
import { formatManilaDate } from "@/lib/dates";

import { AnswerLibraryBrowser } from "./answer-library-browser";

vi.mock("@/lib/answer-library/client", () => ({ loadAnswerLibrary: vi.fn() }));

const loadAnswerLibraryMock = vi.mocked(loadAnswerLibrary);

function emptyLibrary(): AnswerLibraryData {
  return {
    counts: {
      prepBank: 0,
      practiceDrill: 0,
      interview: 0,
      codingAttempt: 0,
      answerCoach: 0,
      total: 0,
    },
    prepBank: [],
    practiceDrills: [],
    interviewAnswers: [],
    codingAttempts: [],
    answerCoach: [],
  };
}

function library(): AnswerLibraryData {
  return {
    counts: {
      prepBank: 2,
      practiceDrill: 3,
      interview: 2,
      codingAttempt: 2,
      answerCoach: 2,
      total: 11,
    },
    prepBank: [
      {
        profileKey: "dotnet-backend-engineer",
        profileDisplayName: ".NET Backend Engineer",
        competencyKey: "dotnet.csharp-type-system",
        competencyDisplayName: "C# type system and language features",
        questionId: "dotnet-backend-engineer:q-1",
        question: "Explain value types <script>alert(1)</script> **markdown**",
        answerDraft: "Draft mentions alpha.",
        rating: "needs-practice",
        saved: true,
        updatedAt: "2026-12-22T09:00:00Z",
        deepLink:
          "/drills?profile=dotnet-backend-engineer&competency=dotnet.csharp-type-system&question=q-1#prep-bank",
      },
      {
        profileKey: "dotnet-backend-engineer",
        profileDisplayName: ".NET Backend Engineer",
        competencyKey: "dotnet.csharp-type-system",
        competencyDisplayName: "C# type system and language features",
        questionId: "dotnet-backend-engineer:q-2",
        question: "Second prep question about records",
        answerDraft: "",
        rating: null,
        saved: false,
        updatedAt: "2026-12-10T09:00:00Z",
        deepLink:
          "/drills?profile=dotnet-backend-engineer&competency=dotnet.csharp-type-system&question=q-2#prep-bank",
      },
    ],
    practiceDrills: [
      {
        drillId: "drill-answered",
        sourceKind: "interview",
        sourceInterviewId: "interview-1",
        sourcePrepBriefId: null,
        profileKey: "ai-engineer",
        profileDisplayName: "AI Engineer",
        competencyKey: "ai.retrieval-search",
        competencyDisplayName: "Retrieval and search",
        question: "How does hybrid retrieval work?",
        answer: "It combines keyword and vector search.",
        originalAnswer: null,
        improvedAnswer: null,
        status: "answered",
        updatedAt: "2026-12-21T09:00:00Z",
        deepLink: "/practice/drill-answered",
        sourceDeepLink: "/interviews/interview-1#report-questions",
      },
      {
        drillId: "drill-evaluated",
        sourceKind: "interview",
        sourceInterviewId: "interview-1",
        sourcePrepBriefId: null,
        profileKey: "ai-engineer",
        profileDisplayName: "AI Engineer",
        competencyKey: "ai.retrieval-search",
        competencyDisplayName: "Retrieval and search",
        question: "How do you evaluate retrieval quality?",
        answer: "Measure recall and precision.",
        originalAnswer: "Original drill answer.",
        improvedAnswer: "Stronger drill answer with recall@k.",
        status: "evaluated",
        updatedAt: "2026-12-20T09:00:00Z",
        deepLink: "/practice/drill-evaluated",
        sourceDeepLink: "/interviews/interview-1#report-questions",
      },
      {
        drillId: "drill-prep-brief",
        sourceKind: "prep_brief",
        sourceInterviewId: null,
        sourcePrepBriefId: "brief-1",
        profileKey: "dotnet-backend-engineer",
        profileDisplayName: ".NET Backend Engineer",
        competencyKey: "prep-brief",
        competencyDisplayName: "Prep brief question",
        question: "Prep brief drill question",
        answer: "Prep brief drill answer.",
        originalAnswer: null,
        improvedAnswer: "Prep brief stronger answer.",
        status: "evaluated",
        updatedAt: "2026-12-19T09:00:00Z",
        deepLink: "/practice/drill-prep-brief",
        sourceDeepLink: "/job-descriptions/job-1#prep-brief",
      },
    ],
    interviewAnswers: [
      {
        interviewId: "interview-1",
        turnId: "turn-1",
        sequence: 1,
        interviewStatus: "ended",
        profileKey: "dotnet-backend-engineer",
        profileDisplayName: ".NET Backend Engineer",
        competencyKey: "dotnet.async-concurrency",
        competencyDisplayName: "Async and concurrency",
        question: "What is a deadlock?",
        answer: "A cycle of waiting threads.",
        answeredAt: "2026-12-18T09:00:00Z",
        deepLink: "/interviews/interview-1#review-turn-1",
      },
      {
        interviewId: "interview-2",
        turnId: "turn-2",
        sequence: 2,
        interviewStatus: "active",
        profileKey: "dotnet-backend-engineer",
        profileDisplayName: ".NET Backend Engineer",
        competencyKey: "dotnet.async-concurrency",
        competencyDisplayName: "Async and concurrency",
        question: "What is a semaphore?",
        answer: "A concurrency limit.",
        answeredAt: "2026-12-08T09:00:00Z",
        deepLink: "/interviews/interview-2",
      },
    ],
    codingAttempts: [
      {
        attemptId: "attempt-passed",
        challengeKey: "distinct-in-order",
        challengeTitle: "Distinct values in order",
        language: "csharp",
        profileKey: "dotnet-backend-engineer",
        profileDisplayName: ".NET Backend Engineer",
        status: "passed",
        passedTests: 4,
        totalTests: 4,
        createdAt: "2026-12-17T09:00:00Z",
        deepLink: "/coding?challenge=distinct-in-order#challenge-distinct-in-order",
      },
      {
        attemptId: "attempt-failed",
        challengeKey: "top-k-tokens",
        challengeTitle: "Top K tokens",
        language: "python",
        profileKey: "ai-engineer",
        profileDisplayName: "AI Engineer",
        status: "failed",
        passedTests: 2,
        totalTests: 4,
        createdAt: "2026-12-07T09:00:00Z",
        deepLink: "/coding?challenge=top-k-tokens#challenge-top-k-tokens",
      },
    ],
    answerCoach: [
      {
        id: "coach-prep",
        source: "prep_bank",
        profileKey: "dotnet-backend-engineer",
        profileDisplayName: ".NET Backend Engineer",
        sourceItemId: "dotnet-backend-engineer:q-1",
        competencyKey: "dotnet.csharp-type-system",
        competencyDisplayName: "C# type system and language features",
        question: "Coach question with `beta` literal",
        answer: "Coach answer for prep bank.",
        improvedAnswer: "Improved coach answer.",
        evaluatedAt: "2026-12-16T09:00:00Z",
        deepLink:
          "/drills?profile=dotnet-backend-engineer&competency=dotnet.csharp-type-system&question=q-1#prep-bank",
      },
      {
        id: "coach-drill",
        source: "interview_drill",
        profileKey: "ai-engineer",
        profileDisplayName: "AI Engineer",
        sourceItemId: "drill-answered",
        competencyKey: "ai.retrieval-search",
        competencyDisplayName: "Retrieval and search",
        question: "Coach drill question",
        answer: "Coach answer for drill.",
        improvedAnswer: "",
        evaluatedAt: "2026-12-06T09:00:00Z",
        deepLink: "/drills?profile=ai-engineer&drill=drill-answered",
      },
    ],
  };
}

function renderBrowser(data: AnswerLibraryData, loadFailed = false) {
  return render(<AnswerLibraryBrowser initialLibrary={data} loadFailed={loadFailed} />);
}

function cardFor(title: string): HTMLElement {
  const titleNode = screen.getByText(title);
  const card = titleNode.closest('[data-slot="card"]');
  if (!(card instanceof HTMLElement)) {
    throw new Error(`Card not found for ${title}`);
  }
  return card;
}

function expectActionLink(link: HTMLElement, href: string) {
  expect(link.tagName).toBe("A");
  expect(link.getAttribute("href")).toBe(href);
  expect(link.getAttribute("data-slot")).toBe("button");
  const tokens = link.className.split(/\s+/);
  for (const token of [
    "border-border-control",
    "min-h-11",
    "w-full",
    "justify-center",
    "sm:w-auto",
  ]) {
    expect(tokens, `link ${link.textContent} missing ${token}`).toContain(token);
  }
  const row = link.parentElement;
  expect(row?.className.split(/\s+/)).toContain("flex-wrap");
}

beforeEach(() => {
  loadAnswerLibraryMock.mockReset();
});

afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
  vi.unstubAllGlobals();
});

describe("AnswerLibraryBrowser real question drill", () => {
  it("parses_the_item_and_links_its_record", () => {
    const data = library();
    data.practiceDrills = [
      {
        ...data.practiceDrills[0],
        sourceKind: "job_interview",
        sourceInterviewId: null,
        question: "Real question",
        sourceDeepLink: "/job-interviews/row-1/record",
      },
    ];
    const parsed = normalizeAnswerLibrary(data)!;
    expect(parsed.practiceDrills).toHaveLength(1);
    renderBrowser(parsed);

    const link = screen.getByRole("link", { name: "Open record: Real question" });
    expect(link.textContent).toBe("Open record");
    expect(link.getAttribute("href")).toBe("/job-interviews/row-1/record");
  });
});

describe("AnswerLibraryBrowser states", () => {
  it("renders the error state and retries to a loaded library", async () => {
    let resolveLoad!: (value: AnswerLibraryData) => void;
    const pending = new Promise<AnswerLibraryData>((resolve) => {
      resolveLoad = resolve;
    });
    loadAnswerLibraryMock.mockReturnValue(pending);

    renderBrowser(library(), true);

    expect(screen.getByRole("alert").textContent).toContain(
      "Couldn't load your answers. Try again.",
    );
    const retry = screen.getByRole("button", { name: "Retry" });
    expect(retry.className.split(/\s+/)).toContain("min-h-11");
    expect(screen.queryByRole("group", { name: "Answer sources" })).toBeNull();
    expect(screen.queryByRole("list", { name: "My answers" })).toBeNull();

    fireEvent.click(retry);

    expect(loadAnswerLibraryMock).toHaveBeenCalledTimes(1);
    expect(screen.getByRole("status").textContent).toBe("Loading your answers.");
    expect(screen.queryByRole("alert")).toBeNull();
    expect(screen.queryByRole("group", { name: "Answer sources" })).toBeNull();

    const updated = library();
    updated.prepBank.push({
      ...updated.prepBank[1],
      questionId: "dotnet-backend-engineer:q-3",
      question: "Retried prep question",
    });
    updated.counts = { ...updated.counts, prepBank: 3, total: 12 };
    await act(async () => {
      resolveLoad(updated);
    });

    await waitFor(() => {
      expect(screen.getByText("Retried prep question")).toBeTruthy();
    });
    expect(screen.getByText("Showing 12 of 12 answers.")).toBeTruthy();
  });

  it("returns to the error state when Retry fails", async () => {
    loadAnswerLibraryMock.mockRejectedValue(new Error("offline"));

    renderBrowser(library(), true);
    fireEvent.click(screen.getByRole("button", { name: "Retry" }));

    expect((await screen.findByRole("alert")).textContent).toContain(
      "Couldn't load your answers. Try again.",
    );
    expect(screen.getByRole("button", { name: "Retry" })).toBeTruthy();
    expect(screen.queryByRole("group", { name: "Answer sources" })).toBeNull();
  });

  it("ignores a pending Retry response after unmount", async () => {
    const consoleError = vi.spyOn(console, "error").mockImplementation(() => {});
    let resolveLoad!: (value: AnswerLibraryData) => void;
    const pending = new Promise<AnswerLibraryData>((resolve) => {
      resolveLoad = resolve;
    });
    loadAnswerLibraryMock.mockReturnValue(pending);

    const { unmount } = renderBrowser(library(), true);
    fireEvent.click(screen.getByRole("button", { name: "Retry" }));
    expect(screen.getByRole("status").textContent).toBe("Loading your answers.");

    unmount();
    await act(async () => {
      resolveLoad(library());
    });

    expect(consoleError).not.toHaveBeenCalled();
  });

  it("renders the empty library state without filters", () => {
    const { container } = renderBrowser(emptyLibrary());

    expect(screen.getByRole("heading", { level: 2, name: "No answers yet" })).toBeTruthy();
    expect(
      screen.getByText(
        "Save a Prep Bank draft, answer an interview question, run a practice drill or try a Coding Lab challenge; your answers and attempts will show up here.",
      ),
    ).toBeTruthy();
    const svg = container.querySelector("svg");
    expect(svg).not.toBeNull();
    expect(svg?.getAttribute("aria-hidden")).toBe("true");
    expect(screen.queryByRole("group", { name: "Answer sources" })).toBeNull();
    expect(screen.queryByLabelText("Search answers")).toBeNull();
    expect(screen.queryByLabelText("Competency")).toBeNull();
    expect(screen.queryByLabelText("Sort")).toBeNull();
    expect(screen.queryByRole("status")).toBeNull();
    expect(screen.queryByRole("list", { name: "My answers" })).toBeNull();
  });
});

describe("AnswerLibraryBrowser tabs and filters", () => {
  it("renders six source tabs with counts and aria-pressed toggles", () => {
    renderBrowser(library());

    const group = screen.getByRole("group", { name: "Answer sources" });
    const buttons = within(group).getAllByRole("button");
    expect(buttons.map((button) => button.textContent)).toEqual([
      "All (11)",
      "Prep Bank (2)",
      "Practice Drills (3)",
      "Interviews (2)",
      "Coding Lab (2)",
      "AI feedback (2)",
    ]);
    for (const button of buttons) {
      expect(button.getAttribute("type")).toBe("button");
      expect(button.className.split(/\s+/)).toContain("min-h-11");
    }

    const all = within(group).getByRole("button", { name: "All (11)" });
    const interviews = within(group).getByRole("button", { name: "Interviews (2)" });
    expect(all.getAttribute("aria-pressed")).toBe("true");
    expect(interviews.getAttribute("aria-pressed")).toBe("false");

    fireEvent.click(interviews);

    expect(interviews.getAttribute("aria-pressed")).toBe("true");
    expect(all.getAttribute("aria-pressed")).toBe("false");
    expect(screen.getByText("Showing 2 of 11 answers.")).toBeTruthy();
    expect(within(screen.getByRole("list", { name: "My answers" })).getAllByRole("listitem")).toHaveLength(2);
    expect(screen.getByText("What is a deadlock?")).toBeTruthy();
    expect(screen.getByText("What is a semaphore?")).toBeTruthy();
    expect(screen.queryByText("Second prep question about records")).toBeNull();
  });

  it("marks the selected source with the tinted chip style (R38)", () => {
    renderBrowser(library());

    const [selected, other] = within(
      screen.getByRole("group", { name: "Answer sources" }),
    ).getAllByRole("button");
    expect([...selected.classList]).toEqual(
      expect.arrayContaining(["border-primary", "bg-primary-subtle", "text-primary"]),
    );
    expect(selected.classList.contains("bg-primary")).toBe(false);
    expect(other.classList.contains("bg-primary-subtle")).toBe(false);
  });

  it("offers labeled search, competency and sort controls with defaults", () => {
    renderBrowser(library());

    const search = screen.getByLabelText("Search answers") as HTMLInputElement;
    expect(search.id).toBe("answer-library-search");
    expect(search.type).toBe("search");
    expect(search.maxLength).toBe(100);
    expect(search.placeholder).toBe("Search answers");
    expect(search.parentElement?.className).toContain("sm:col-span-2");
    expect(search.value).toBe("");

    const competency = screen.getByLabelText("Competency") as HTMLSelectElement;
    expect(competency.id).toBe("answer-library-competency");
    expect(competency.value).toBe("all");
    expect([...competency.options].map((option) => [option.value, option.textContent])).toEqual([
      ["all", "All competencies"],
      [
        "dotnet-backend-engineer:dotnet.async-concurrency",
        "Async and concurrency - .NET Backend Engineer",
      ],
      [
        "dotnet-backend-engineer:dotnet.csharp-type-system",
        "C# type system and language features - .NET Backend Engineer",
      ],
      [
        "dotnet-backend-engineer:prep-brief",
        "Prep brief question - .NET Backend Engineer",
      ],
      ["ai-engineer:ai.retrieval-search", "Retrieval and search - AI Engineer"],
    ]);

    const sort = screen.getByLabelText("Sort") as HTMLSelectElement;
    expect(sort.id).toBe("answer-library-sort");
    expect(sort.value).toBe("recent");
    expect([...sort.options].map((option) => [option.value, option.textContent])).toEqual([
      ["recent", "Recently updated first"],
      ["oldest", "Oldest first"],
    ]);
    expect(screen.queryByRole("button", { name: "Clear filters" })).toBeNull();
  });

  it("filters by search, competency and sort and clears all filters", () => {
    renderBrowser(library());
    const search = screen.getByLabelText("Search answers") as HTMLInputElement;
    const competency = screen.getByLabelText("Competency") as HTMLSelectElement;
    const sort = screen.getByLabelText("Sort") as HTMLSelectElement;

    fireEvent.change(search, { target: { value: "   " } });
    expect(screen.queryByRole("button", { name: "Clear filters" })).toBeNull();
    expect(screen.getByText("Showing 11 of 11 answers.")).toBeTruthy();

    fireEvent.change(search, { target: { value: "alpha" } });
    expect(screen.getByText("Showing 1 of 11 answers.")).toBeTruthy();
    expect(screen.getByText("Explain value types <script>alert(1)</script> **markdown**")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Clear filters" })).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Clear filters" }));
    expect(search.value).toBe("");
    expect(competency.value).toBe("all");
    expect(sort.value).toBe("recent");
    expect(screen.getByText("Showing 11 of 11 answers.")).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Clear filters" })).toBeNull();

    fireEvent.change(search, { target: { value: "SCRIPT" } });
    expect(screen.getByText("Showing 1 of 11 answers.")).toBeTruthy();
    fireEvent.change(search, { target: { value: ".*" } });
    expect(screen.getByText("Showing 0 of 11 answers.")).toBeTruthy();
    fireEvent.change(search, { target: { value: "alpha." } });
    expect(screen.getByText("Showing 1 of 11 answers.")).toBeTruthy();
    fireEvent.change(search, { target: { value: "AI Engineer" } });
    expect(screen.getByText("Showing 4 of 11 answers.")).toBeTruthy();
    fireEvent.change(search, { target: { value: "concurrency limit" } });
    expect(screen.getByText("Showing 1 of 11 answers.")).toBeTruthy();
    fireEvent.change(search, { target: { value: "Original drill answer" } });
    expect(screen.getByText("Showing 1 of 11 answers.")).toBeTruthy();
    fireEvent.change(search, { target: { value: "Stronger drill answer" } });
    expect(screen.getByText("Showing 1 of 11 answers.")).toBeTruthy();
    fireEvent.change(search, { target: { value: "Retrieval and search" } });
    expect(screen.getByText("Showing 3 of 11 answers.")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Clear filters" }));

    fireEvent.change(competency, {
      target: { value: "ai-engineer:ai.retrieval-search" },
    });
    expect(competency.value).toBe("ai-engineer:ai.retrieval-search");
    expect(screen.getByText("Showing 3 of 11 answers.")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Clear filters" })).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Clear filters" }));
    expect(competency.value).toBe("all");

    fireEvent.change(sort, { target: { value: "oldest" } });
    expect(sort.value).toBe("oldest");
    expect(screen.getByText("Showing 11 of 11 answers.")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Clear filters" })).toBeTruthy();
    let items = within(screen.getByRole("list", { name: "My answers" })).getAllByRole("listitem");
    expect(items[0].textContent).toContain("Coach drill question");
    expect(items[10].textContent).toContain("Explain value types");
    fireEvent.change(sort, { target: { value: "recent" } });
    expect(screen.queryByRole("button", { name: "Clear filters" })).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Interviews (2)" }));
    expect(screen.getByRole("button", { name: "Clear filters" })).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Clear filters" }));
    expect(screen.getByRole("button", { name: "All (11)" }).getAttribute("aria-pressed")).toBe("true");
    items = within(screen.getByRole("list", { name: "My answers" })).getAllByRole("listitem");
    expect(items[0].textContent).toContain("Explain value types");
  });

  it.each(["prepBank", "practiceDrill", "interview", "codingAttempt", "answerCoach"] as const)(
    "shows the cap note when %s count exceeds twenty",
    (field) => {
      renderBrowser({
        ...library(),
        counts: { ...library().counts, [field]: 21 },
      });

      const notes = screen.getAllByText("Only the latest 20 items per source are shown here.");
      expect(notes).toHaveLength(1);
      expect(notes[0].className).toContain("text-sm");
    },
  );

  it("hides the cap note when every source count is twenty or fewer", () => {
    renderBrowser(library());

    expect(
      screen.queryByText("Only the latest 20 items per source are shown here."),
    ).toBeNull();
  });

  it("keeps the cap note above a filtered empty result", () => {
    renderBrowser({
      ...library(),
      counts: { ...library().counts, prepBank: 21 },
    });
    fireEvent.change(screen.getByLabelText("Search answers"), {
      target: { value: "no-such-answer" },
    });

    expect(
      screen.getByText("Only the latest 20 items per source are shown here."),
    ).toBeTruthy();
    expect(
      screen.getByRole("heading", { level: 2, name: "No answers match these filters." }),
    ).toBeTruthy();
    expect(screen.getByText("Showing 0 of 11 answers.")).toBeTruthy();
  });

  it("renders the filtered empty state and restores cards with Clear filters", () => {
    const { container } = renderBrowser(library());

    fireEvent.change(screen.getByLabelText("Search answers"), {
      target: { value: "no-such-answer" },
    });

    expect(
      screen.getByRole("heading", { level: 2, name: "No answers match these filters." }),
    ).toBeTruthy();
    expect(screen.getByText("Try a different search, source or competency.")).toBeTruthy();
    expect(screen.getByText("Showing 0 of 11 answers.")).toBeTruthy();
    const svg = container.querySelector("svg");
    expect(svg).not.toBeNull();
    expect(svg?.getAttribute("aria-hidden")).toBe("true");
    expect(screen.queryByRole("list", { name: "My answers" })).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Clear filters" }));

    expect(screen.queryByText("No answers match these filters.")).toBeNull();
    expect(screen.getByRole("list", { name: "My answers" })).toBeTruthy();
    expect(screen.getByText("Showing 11 of 11 answers.")).toBeTruthy();
  });
});

describe("AnswerLibraryBrowser cards", () => {
  it("renders all source cards with exact fields, labels, dates and links", () => {
    renderBrowser(library());

    const list = screen.getByRole("list", { name: "My answers" });
    expect(within(list).getAllByRole("listitem")).toHaveLength(11);

    const prepTitle = "Explain value types <script>alert(1)</script> **markdown**";
    const prepCard = cardFor(prepTitle);
    expect(prepCard.className.split(/\s+/)).toContain("min-w-0");
    expect(within(prepCard).queryAllByRole("heading")).toHaveLength(0);
    expect(prepCard.querySelector("script")).toBeNull();
    expect(prepCard.querySelector("strong")).toBeNull();
    const prepTitleNode = screen.getByText(prepTitle);
    expect(prepTitleNode.tagName).toBe("P");
    expect(prepTitleNode.className.split(/\s+/)).toContain("break-words");
    expect(
      within(prepCard).getByText(
        `Prep Bank · .NET Backend Engineer · C# type system and language features · Updated ${formatManilaDate("2026-12-22T09:00:00Z")}`,
      ),
    ).toBeTruthy();
    const draftLine = within(prepCard).getByText("Your draft: Draft mentions alpha.");
    expect(draftLine.className.split(/\s+/)).toContain("break-words");
    expect(within(prepCard).getByText("Rating: Needs practice")).toBeTruthy();
    expect(within(prepCard).getByText("Bookmarked")).toBeTruthy();
    const prepLink = within(prepCard).getByRole("link", {
      name: `Open question: ${prepTitle}`,
    });
    expect(prepLink.textContent).toBe("Open question");
    expectActionLink(
      prepLink,
      "/drills?profile=dotnet-backend-engineer&competency=dotnet.csharp-type-system&question=q-1#prep-bank",
    );

    const prepSecondCard = cardFor("Second prep question about records");
    expect(
      within(prepSecondCard).getByText(
        `Prep Bank · .NET Backend Engineer · C# type system and language features · Updated ${formatManilaDate("2026-12-10T09:00:00Z")}`,
      ),
    ).toBeTruthy();
    expect(within(prepSecondCard).queryByText(/Your draft:/)).toBeNull();
    expect(within(prepSecondCard).queryByText(/Rating:/)).toBeNull();
    expect(within(prepSecondCard).queryByText("Bookmarked")).toBeNull();

    const drillAnsweredCard = cardFor("How does hybrid retrieval work?");
    expect(
      within(drillAnsweredCard).getByText(
        `Practice drill · AI Engineer · Retrieval and search · Updated ${formatManilaDate("2026-12-21T09:00:00Z")}`,
      ),
    ).toBeTruthy();
    expect(within(drillAnsweredCard).getByText("Status: Answered")).toBeTruthy();
    expect(
      within(drillAnsweredCard).getByText("Your answer: It combines keyword and vector search."),
    ).toBeTruthy();
    expect(within(drillAnsweredCard).queryByText(/Before:/)).toBeNull();
    expect(within(drillAnsweredCard).queryByText(/Stronger answer:/)).toBeNull();
    const drillAnsweredLink = within(drillAnsweredCard).getByRole("link", {
      name: "Open drill: How does hybrid retrieval work?",
    });
    expect(drillAnsweredLink.textContent).toBe("Open drill");
    expectActionLink(drillAnsweredLink, "/practice/drill-answered");
    const drillAnsweredReport = within(drillAnsweredCard).getByRole("link", {
      name: "Open report: How does hybrid retrieval work?",
    });
    expect(drillAnsweredReport.textContent).toBe("Open report");
    expectActionLink(drillAnsweredReport, "/interviews/interview-1#report-questions");

    const drillEvaluatedCard = cardFor("How do you evaluate retrieval quality?");
    expect(within(drillEvaluatedCard).getByText("Status: Evaluated")).toBeTruthy();
    expect(
      within(drillEvaluatedCard).getByText("Your answer: Measure recall and precision."),
    ).toBeTruthy();
    expect(within(drillEvaluatedCard).getByText("Before: Original drill answer.")).toBeTruthy();
    expect(
      within(drillEvaluatedCard).getByText(
        "Stronger answer: Stronger drill answer with recall@k.",
      ),
    ).toBeTruthy();
    expectActionLink(
      within(drillEvaluatedCard).getByRole("link", {
        name: "Open drill: How do you evaluate retrieval quality?",
      }),
      "/practice/drill-evaluated",
    );
    expectActionLink(
      within(drillEvaluatedCard).getByRole("link", {
        name: "Open report: How do you evaluate retrieval quality?",
      }),
      "/interviews/interview-1#report-questions",
    );

    const prepBriefCard = cardFor("Prep brief drill question");
    expect(
      within(prepBriefCard).getByText(
        `Practice drill · .NET Backend Engineer · Prep brief question · Updated ${formatManilaDate("2026-12-19T09:00:00Z")}`,
      ),
    ).toBeTruthy();
    expect(within(prepBriefCard).getByText("Status: Evaluated")).toBeTruthy();
    expect(within(prepBriefCard).queryByText(/Before:/)).toBeNull();
    expect(
      within(prepBriefCard).getByText("Stronger answer: Prep brief stronger answer."),
    ).toBeTruthy();
    expectActionLink(
      within(prepBriefCard).getByRole("link", {
        name: "Open drill: Prep brief drill question",
      }),
      "/practice/drill-prep-brief",
    );
    const prepBriefSource = within(prepBriefCard).getByRole("link", {
      name: "Open Prep Brief: Prep brief drill question",
    });
    expect(prepBriefSource.textContent).toBe("Open Prep Brief");
    expectActionLink(prepBriefSource, "/job-descriptions/job-1#prep-brief");

    const endedCard = cardFor("What is a deadlock?");
    expect(
      within(endedCard).getByText(
        `Interview answer · .NET Backend Engineer · Async and concurrency · Answered ${formatManilaDate("2026-12-18T09:00:00Z")}`,
      ),
    ).toBeTruthy();
    expect(within(endedCard).getByText("Your answer: A cycle of waiting threads.")).toBeTruthy();
    const endedLink = within(endedCard).getByRole("link", {
      name: "Open report: What is a deadlock?",
    });
    expect(endedLink.textContent).toBe("Open report");
    expectActionLink(endedLink, "/interviews/interview-1#review-turn-1");

    const activeCard = cardFor("What is a semaphore?");
    expect(
      within(activeCard).getByText(
        `Interview answer · .NET Backend Engineer · Async and concurrency · Answered ${formatManilaDate("2026-12-08T09:00:00Z")}`,
      ),
    ).toBeTruthy();
    const activeLink = within(activeCard).getByRole("link", {
      name: "Open interview: What is a semaphore?",
    });
    expect(activeLink.textContent).toBe("Open interview");
    expectActionLink(activeLink, "/interviews/interview-2");

    const passedCard = cardFor("Distinct values in order");
    expect(
      within(passedCard).getByText(
        `Coding Lab attempt · .NET Backend Engineer · Attempted ${formatManilaDate("2026-12-17T09:00:00Z")}`,
      ),
    ).toBeTruthy();
    expect(within(passedCard).getByText("All tests passed.")).toBeTruthy();
    const passedLink = within(passedCard).getByRole("link", {
      name: "Open in Coding Lab: Distinct values in order",
    });
    expect(passedLink.textContent).toBe("Open in Coding Lab");
    expectActionLink(
      passedLink,
      "/coding?challenge=distinct-in-order#challenge-distinct-in-order",
    );

    const failedCard = cardFor("Top K tokens");
    expect(
      within(failedCard).getByText(
        `Coding Lab attempt · AI Engineer · Attempted ${formatManilaDate("2026-12-07T09:00:00Z")}`,
      ),
    ).toBeTruthy();
    expect(within(failedCard).getByText("2 of 4 tests passed.")).toBeTruthy();
    expectActionLink(
      within(failedCard).getByRole("link", {
        name: "Open in Coding Lab: Top K tokens",
      }),
      "/coding?challenge=top-k-tokens#challenge-top-k-tokens",
    );

    const coachPrepCode = screen.getByText("beta", { selector: "code" });
    expect(coachPrepCode.className).toContain("font-mono");
    const coachPrepTitle = coachPrepCode.closest("p");
    expect(coachPrepTitle?.textContent).toBe("Coach question with beta literal");
    expect(coachPrepTitle?.textContent).not.toContain("`");
    const coachPrepCard = coachPrepTitle?.closest('[data-slot="card"]') as HTMLElement;
    expect(
      within(coachPrepCard).getByText(
        `AI feedback (Prep Bank) · .NET Backend Engineer · C# type system and language features · Evaluated ${formatManilaDate("2026-12-16T09:00:00Z")}`,
      ),
    ).toBeTruthy();
    expect(within(coachPrepCard).getByText("Your answer: Coach answer for prep bank.")).toBeTruthy();
    expect(
      within(coachPrepCard).getByText("Stronger answer: Improved coach answer."),
    ).toBeTruthy();
    const coachPrepLink = within(coachPrepCard).getByRole("link", {
      name: "Open AI feedback: Coach question with beta literal",
    });
    expect(list.textContent).not.toContain("`");
    expect(coachPrepLink.textContent).toBe("Open AI feedback");
    expectActionLink(
      coachPrepLink,
      "/drills?profile=dotnet-backend-engineer&competency=dotnet.csharp-type-system&question=q-1#prep-bank",
    );

    const coachDrillCard = cardFor("Coach drill question");
    expect(
      within(coachDrillCard).getByText(
        `AI feedback (Interview Drill) · AI Engineer · Retrieval and search · Evaluated ${formatManilaDate("2026-12-06T09:00:00Z")}`,
      ),
    ).toBeTruthy();
    expect(within(coachDrillCard).getByText("Your answer: Coach answer for drill.")).toBeTruthy();
    expect(within(coachDrillCard).queryByText(/Stronger answer:/)).toBeNull();
    expectActionLink(
      within(coachDrillCard).getByRole("link", {
        name: "Open AI feedback: Coach drill question",
      }),
      "/drills?profile=ai-engineer&drill=drill-answered",
    );

    const allLinks = within(list).getAllByRole("link");
    expect(allLinks.length).toBeGreaterThan(0);
    for (const link of allLinks) {
      expect(link.getAttribute("data-slot")).toBe("button");
      expect(link.className.split(/\s+/)).toContain("min-h-11");
    }
  });

  it("does not fetch, call an API or touch storage while rendering and interacting", () => {
    const fetchSpy = vi.fn();
    vi.stubGlobal("fetch", fetchSpy);
    const getItem = vi.spyOn(Storage.prototype, "getItem");
    const setItem = vi.spyOn(Storage.prototype, "setItem");

    renderBrowser(library());

    fireEvent.click(screen.getByRole("button", { name: "Interviews (2)" }));
    fireEvent.change(screen.getByLabelText("Search answers"), { target: { value: "deadlock" } });
    fireEvent.change(screen.getByLabelText("Sort"), { target: { value: "oldest" } });
    fireEvent.click(screen.getByRole("button", { name: "Clear filters" }));

    expect(loadAnswerLibraryMock).not.toHaveBeenCalled();
    expect(fetchSpy).not.toHaveBeenCalled();
    expect(getItem).not.toHaveBeenCalled();
    expect(setItem).not.toHaveBeenCalled();
  });
});
