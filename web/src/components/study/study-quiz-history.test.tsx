// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import { formatManilaDate } from "@/lib/dates";
import type { StudyQuizAttemptView } from "@/lib/study/types";

import { StudyQuizHistory } from "./study-quiz-history";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

const quiz = [
  { id: "q1", prompt: "What does at-least-once allow?", options: ["Duplicates", "No delivery", "Exactly once"] },
  { id: "q2", prompt: "Which key deduplicates?", options: ["Timestamp", "Idempotency key", "Session id"] },
];

function attempt(overrides: Partial<StudyQuizAttemptView> = {}): StudyQuizAttemptView {
  return {
    id: "attempt-1",
    studyLessonId: "lesson-1",
    correctCount: 1,
    totalCount: 2,
    results: [
      {
        questionId: "q1",
        selectedOptionIndex: 0,
        correctOptionIndex: 0,
        correct: true,
        explanation: "Retries can duplicate.",
      },
      {
        questionId: "q2",
        selectedOptionIndex: 0,
        correctOptionIndex: 1,
        correct: false,
        explanation: "Idempotency keys deduplicate.",
      },
    ],
    missedQuestionIds: ["q2"],
    createdAt: "2026-12-19T00:00:00Z",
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

beforeEach(() => {
  apiFetchMock.mockReset();
});

afterEach(cleanup);

describe("StudyQuizHistory", () => {
  it("keeps the region mounted and hidden until opened", () => {
    render(<StudyQuizHistory lessonId="lesson-1" quiz={quiz} attemptCount={2} />);

    const toggle = screen.getByRole("button", { name: "Show attempt history (2)" });
    expect(toggle.getAttribute("aria-expanded")).toBe("false");
    expect(toggle.getAttribute("aria-controls")).toBe("attempt-history-lesson-1");
    const region = document.getElementById("attempt-history-lesson-1");
    expect(region).not.toBeNull();
    expect(region?.hasAttribute("hidden")).toBe(true);
    expect(apiFetchMock).not.toHaveBeenCalled();
  });

  it("loads attempts when opened and renders newest first", async () => {
    const pending = deferred<StudyQuizAttemptView[]>();
    apiFetchMock.mockReturnValueOnce(pending.promise);
    render(<StudyQuizHistory lessonId="lesson-1" quiz={quiz} attemptCount={2} />);
    fireEvent.click(screen.getByRole("button", { name: "Show attempt history (2)" }));

    const toggle = screen.getByRole("button", { name: "Hide attempt history" });
    expect(toggle.getAttribute("aria-expanded")).toBe("true");
    const region = document.getElementById("attempt-history-lesson-1")!;
    expect(region.hasAttribute("hidden")).toBe(false);
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/study-lessons/lesson-1/quiz-attempts");
    expect(screen.getByRole("status").textContent).toBe("Loading attempt history.");

    const newer = attempt({
      id: "attempt-2",
      correctCount: 1,
      totalCount: 2,
      createdAt: "2026-12-20T00:00:00Z",
    });
    const older = attempt({
      id: "attempt-1",
      correctCount: 2,
      totalCount: 2,
      createdAt: "2026-12-19T00:00:00Z",
      results: [
        {
          questionId: "q1",
          selectedOptionIndex: 0,
          correctOptionIndex: 0,
          correct: true,
          explanation: "Retries can duplicate.",
        },
        {
          questionId: "q2",
          selectedOptionIndex: 1,
          correctOptionIndex: 1,
          correct: true,
          explanation: "Idempotency keys deduplicate.",
        },
      ],
      missedQuestionIds: [],
    });
    await act(async () => {
      pending.resolve([newer, older]);
    });

    expect(screen.queryByRole("status")).toBeNull();
    const summaries = within(region).getAllByText(/^Attempt \d+: /);
    expect(summaries).toHaveLength(2);
    expect(summaries[0].textContent).toBe(
      `Attempt 2: 1/2 · ${formatManilaDate(newer.createdAt)}`,
    );
    expect(summaries[1].textContent).toBe(
      `Attempt 1: 2/2 · ${formatManilaDate(older.createdAt)}`,
    );
    expect(within(region).getAllByText("What does at-least-once allow?")).toHaveLength(2);
    expect(within(region).getAllByText("Which key deduplicates?")).toHaveLength(2);
    expect(within(region).getAllByText("Your answer: Duplicates")).toHaveLength(2);
    expect(within(region).getAllByText("Your answer: Timestamp")).toHaveLength(1);
    expect(within(region).getAllByText("Your answer: Idempotency key")).toHaveLength(1);
    expect(within(region).getAllByText("Correct answer: Idempotency key")).toHaveLength(2);
    expect(within(region).getAllByText("Retries can duplicate.")).toHaveLength(2);
    expect(within(region).getAllByText("Idempotency keys deduplicate.")).toHaveLength(2);
    expect(within(region).getAllByText("Correct")).toHaveLength(3);
    expect(within(region).getAllByText("Incorrect")).toHaveLength(1);
  });

  it("refetches fresh on every open and keeps the previous list visible while loading", async () => {
    apiFetchMock.mockResolvedValueOnce([
      attempt({ id: "attempt-2", createdAt: "2026-12-20T00:00:00Z" }),
    ]);
    render(<StudyQuizHistory lessonId="lesson-1" quiz={quiz} attemptCount={2} />);
    fireEvent.click(screen.getByRole("button", { name: "Show attempt history (2)" }));
    expect(await screen.findByText(/Attempt 1: 1\/2/)).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Hide attempt history" }));
    expect(apiFetchMock).toHaveBeenCalledTimes(1);

    const pending = deferred<StudyQuizAttemptView[]>();
    apiFetchMock.mockReturnValueOnce(pending.promise);
    fireEvent.click(screen.getByRole("button", { name: "Show attempt history (2)" }));
    expect(apiFetchMock).toHaveBeenCalledTimes(2);
    expect(screen.getByRole("status").textContent).toBe("Loading attempt history.");
    expect(screen.getByText(/Attempt 1: 1\/2/)).toBeTruthy();

    await act(async () => {
      pending.resolve([
        attempt({
          id: "attempt-3",
          correctCount: 2,
          totalCount: 2,
          createdAt: "2026-12-21T00:00:00Z",
          missedQuestionIds: [],
        }),
      ]);
    });
    expect(screen.getByText(/Attempt 1: 2\/2/)).toBeTruthy();
    expect(screen.queryByText(/Attempt 1: 1\/2/)).toBeNull();
  });

  it("refetches when attemptCount changes while open and stays idle while closed", async () => {
    const { rerender } = render(
      <StudyQuizHistory lessonId="lesson-1" quiz={quiz} attemptCount={2} />,
    );
    rerender(<StudyQuizHistory lessonId="lesson-1" quiz={quiz} attemptCount={3} />);
    expect(apiFetchMock).not.toHaveBeenCalled();
    expect(screen.getByRole("button", { name: "Show attempt history (3)" })).toBeTruthy();

    apiFetchMock.mockResolvedValueOnce([
      attempt({ id: "attempt-2", createdAt: "2026-12-20T00:00:00Z" }),
    ]);
    fireEvent.click(screen.getByRole("button", { name: "Show attempt history (3)" }));
    expect(await screen.findByText(/Attempt 1: 1\/2/)).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledTimes(1);

    const pending = deferred<StudyQuizAttemptView[]>();
    apiFetchMock.mockReturnValueOnce(pending.promise);
    rerender(<StudyQuizHistory lessonId="lesson-1" quiz={quiz} attemptCount={4} />);
    expect(apiFetchMock).toHaveBeenCalledTimes(2);
    expect(screen.getByRole("status").textContent).toBe("Loading attempt history.");
    expect(screen.getByText(/Attempt 1: 1\/2/)).toBeTruthy();

    await act(async () => {
      pending.resolve([
        attempt({ id: "attempt-3", createdAt: "2026-12-21T00:00:00Z" }),
        attempt({ id: "attempt-2", createdAt: "2026-12-20T00:00:00Z" }),
      ]);
    });
    expect(screen.getByText(/Attempt 2: 1\/2/)).toBeTruthy();
    expect(screen.getByText(/Attempt 1: 1\/2/)).toBeTruthy();
    expect(screen.getByRole("button", { name: "Hide attempt history" })).toBeTruthy();
  });

  it("shows an error with retry and keeps a loaded list visible", async () => {
    apiFetchMock.mockResolvedValueOnce([attempt()]);
    render(<StudyQuizHistory lessonId="lesson-1" quiz={quiz} attemptCount={2} />);
    fireEvent.click(screen.getByRole("button", { name: "Show attempt history (2)" }));
    expect(await screen.findByText(/Attempt 1: 1\/2/)).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Hide attempt history" }));

    apiFetchMock.mockRejectedValueOnce(new ApiError(500, "Server error.", "INTERNAL_ERROR"));
    fireEvent.click(screen.getByRole("button", { name: "Show attempt history (2)" }));
    const alert = await screen.findByRole("alert");
    expect(alert.textContent).toBe("Couldn't load attempt history. Try again.");
    expect(screen.getByText(/Attempt 1: 1\/2/)).toBeTruthy();
    const retryButton = screen.getByRole("button", { name: "Try again loading attempt history" });
    expect(retryButton.textContent).toBe("Try again");

    apiFetchMock.mockResolvedValueOnce([
      attempt({ id: "attempt-2", createdAt: "2026-12-20T00:00:00Z" }),
    ]);
    fireEvent.click(retryButton);
    await waitFor(() => expect(screen.queryByRole("alert")).toBeNull());
    expect(screen.getByText(/Attempt 1: 1\/2/)).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledTimes(3);
  });

  it("ignores a pending response after closing", async () => {
    const pending = deferred<StudyQuizAttemptView[]>();
    apiFetchMock.mockReturnValueOnce(pending.promise);
    render(<StudyQuizHistory lessonId="lesson-1" quiz={quiz} attemptCount={2} />);
    fireEvent.click(screen.getByRole("button", { name: "Show attempt history (2)" }));
    fireEvent.click(screen.getByRole("button", { name: "Hide attempt history" }));

    await act(async () => {
      pending.resolve([attempt()]);
    });

    const region = document.getElementById("attempt-history-lesson-1")!;
    expect(region.hasAttribute("hidden")).toBe(true);
    expect(region.textContent).not.toContain("Attempt 1");
    expect(screen.queryByText(/Attempt 1/)).toBeNull();
    expect(screen.queryByRole("status")).toBeNull();
  });

  it("ignores a pending response after unmount", async () => {
    const pending = deferred<StudyQuizAttemptView[]>();
    apiFetchMock.mockReturnValueOnce(pending.promise);
    const { unmount } = render(
      <StudyQuizHistory lessonId="lesson-1" quiz={quiz} attemptCount={2} />,
    );
    fireEvent.click(screen.getByRole("button", { name: "Show attempt history (2)" }));
    unmount();

    await act(async () => {
      pending.resolve([attempt()]);
    });
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
  });

  it("keeps the newest response when an older request resolves later", async () => {
    const first = deferred<StudyQuizAttemptView[]>();
    const second = deferred<StudyQuizAttemptView[]>();
    apiFetchMock.mockReturnValueOnce(first.promise);
    const { rerender } = render(
      <StudyQuizHistory lessonId="lesson-1" quiz={quiz} attemptCount={2} />,
    );
    fireEvent.click(screen.getByRole("button", { name: "Show attempt history (2)" }));

    apiFetchMock.mockReturnValueOnce(second.promise);
    rerender(<StudyQuizHistory lessonId="lesson-1" quiz={quiz} attemptCount={3} />);

    await act(async () => {
      second.resolve([attempt({ id: "attempt-3", createdAt: "2026-12-21T00:00:00Z" })]);
    });
    await act(async () => {
      first.resolve([
        attempt({
          id: "attempt-1",
          correctCount: 2,
          totalCount: 2,
          createdAt: "2026-12-18T00:00:00Z",
        }),
      ]);
    });

    expect(screen.getByText(/Attempt 1: 1\/2/)).toBeTruthy();
    expect(screen.queryByText(/Attempt 1: 2\/2/)).toBeNull();
    expect(screen.queryByRole("status")).toBeNull();
  });

  it("renders fallbacks for unknown questions, blank ids and invalid option indices", async () => {
    apiFetchMock.mockResolvedValueOnce([
      attempt({
        results: [
          {
            questionId: "qX",
            selectedOptionIndex: 0,
            correctOptionIndex: 1,
            correct: false,
            explanation: "  ",
          },
          {
            questionId: "   ",
            selectedOptionIndex: -1,
            correctOptionIndex: 9,
            correct: false,
            explanation: "",
          },
          {
            questionId: "q1",
            selectedOptionIndex: 9,
            correctOptionIndex: -1,
            correct: false,
            explanation: "  Retry note.  ",
          },
        ],
      }),
    ]);
    render(<StudyQuizHistory lessonId="lesson-1" quiz={quiz} attemptCount={1} />);
    fireEvent.click(screen.getByRole("button", { name: "Show attempt history (1)" }));

    expect(await screen.findByText("Question qX")).toBeTruthy();
    expect(screen.getByText("Question unavailable")).toBeTruthy();
    expect(screen.getByText("Your answer: Option 1")).toBeTruthy();
    expect(screen.getByText("Correct answer: Option 2")).toBeTruthy();
    expect(screen.getByText("Your answer: Option 0")).toBeTruthy();
    expect(screen.getByText("Correct answer: Option 10")).toBeTruthy();
    expect(screen.getByText("Your answer: Option 10")).toBeTruthy();
    expect(screen.getByText("Correct answer: Option 0")).toBeTruthy();
    expect(screen.getByText("Retry note.")).toBeTruthy();
    expect(screen.getAllByText("Incorrect")).toHaveLength(3);
  });

  it("shows frozen rationale lines for a wrong answer in an expanded attempt", async () => {
    apiFetchMock.mockResolvedValueOnce([
      attempt({
        results: [
          {
            questionId: "q1",
            selectedOptionIndex: 0,
            correctOptionIndex: 0,
            correct: true,
            explanation: "Retries can duplicate.",
            selectedOptionExplanation: null,
            correctOptionExplanation: null,
          },
          {
            questionId: "q2",
            selectedOptionIndex: 0,
            correctOptionIndex: 1,
            correct: false,
            explanation: "Idempotency keys deduplicate.",
            selectedOptionExplanation: "  ",
            correctOptionExplanation: "  ",
          },
        ],
      }),
    ]);
    render(<StudyQuizHistory lessonId="lesson-1" quiz={quiz} attemptCount={1} />);
    fireEvent.click(screen.getByRole("button", { name: "Show attempt history (1)" }));
    expect(await screen.findByText("Idempotency keys deduplicate.")).toBeTruthy();
    expect(screen.queryByText(/Why your answer is not right/)).toBeNull();
    expect(screen.queryByText(/Why the correct answer is right/)).toBeNull();
    cleanup();

    apiFetchMock.mockResolvedValueOnce([
      attempt({
        results: [
          {
            questionId: "q1",
            selectedOptionIndex: 0,
            correctOptionIndex: 0,
            correct: true,
            explanation: "Retries can duplicate.",
            selectedOptionExplanation: null,
            correctOptionExplanation: null,
          },
          {
            questionId: "q2",
            selectedOptionIndex: 0,
            correctOptionIndex: 1,
            correct: false,
            explanation: "Idempotency keys deduplicate.",
            selectedOptionExplanation: "Session ids do not stop duplicate effects.",
            correctOptionExplanation: "Idempotency keys make repeated delivery safe.",
          },
        ],
      }),
    ]);
    render(<StudyQuizHistory lessonId="lesson-1" quiz={quiz} attemptCount={1} />);
    fireEvent.click(screen.getByRole("button", { name: "Show attempt history (1)" }));

    const selectedLine = await screen.findByText(
      "Why your answer is not right: Session ids do not stop duplicate effects.",
    );
    const correctLine = screen.getByText(
      "Why the correct answer is right: Idempotency keys make repeated delivery safe.",
    );
    const correctAnswer = screen.getByText("Correct answer: Idempotency key");
    const explanation = screen.getByText("Idempotency keys deduplicate.");
    expect(correctAnswer.compareDocumentPosition(selectedLine) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(selectedLine.compareDocumentPosition(correctLine) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(correctLine.compareDocumentPosition(explanation) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("shows a message when an attempt has no readable results", async () => {
    apiFetchMock.mockResolvedValueOnce([attempt({ results: [] })]);
    render(<StudyQuizHistory lessonId="lesson-1" quiz={quiz} attemptCount={1} />);
    fireEvent.click(screen.getByRole("button", { name: "Show attempt history (1)" }));

    expect(
      await screen.findByText("No answer detail is available for this attempt."),
    ).toBeTruthy();
    expect(screen.getByText(/Attempt 1: 1\/2/)).toBeTruthy();
  });

  it("renders_backticked_history_content_as_inline_code", async () => {
    const codedQuiz = [
      {
        id: "q1",
        prompt: "What does `List<T>` allow?",
        options: ["`IEnumerable<T>`", "No delivery"],
      },
    ];
    apiFetchMock.mockResolvedValueOnce([
      attempt({
        results: [
          {
            questionId: "q1",
            selectedOptionIndex: 1,
            correctOptionIndex: 0,
            correct: false,
            explanation: "Use `Span<T>` here.",
            selectedOptionExplanation: "`IEnumerable` is lazy.",
            correctOptionExplanation: "`IReadOnlyList<T>` fits.",
          },
        ],
        missedQuestionIds: ["q1"],
      }),
    ]);
    render(<StudyQuizHistory lessonId="lesson-1" quiz={codedQuiz} attemptCount={1} />);
    fireEvent.click(screen.getByRole("button", { name: "Show attempt history (1)" }));

    const region = document.getElementById("attempt-history-lesson-1") as HTMLElement;
    await waitFor(() => expect(within(region).getByText("Your answer: No delivery")).toBeTruthy());
    expect(region.textContent).toContain("What does List<T> allow?");
    expect(region.textContent).toContain("Correct answer: IEnumerable<T>");
    expect(region.textContent).not.toContain("`");
    const codes = [...region.querySelectorAll("code")].map((node) => node.textContent);
    for (const text of [
      "List<T>",
      "IEnumerable<T>",
      "Span<T>",
      "IEnumerable",
      "IReadOnlyList<T>",
    ]) {
      expect(codes).toContain(text);
    }
  });
});
