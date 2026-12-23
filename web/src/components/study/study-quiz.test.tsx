// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type {
  StudyQuizAnswerResultView,
  StudyQuizAttemptView,
} from "@/lib/study/types";

import { StudyQuiz } from "./study-quiz";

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

describe("StudyQuiz", () => {
  it("requires every answer and shows immediate per-question feedback", async () => {
    const onAttempt = vi.fn();
    apiFetchMock.mockResolvedValue({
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
    });

    render(<StudyQuiz lessonId="lesson-1" quiz={quiz} onAttempt={onAttempt} />);
    expect(screen.getByText("Retrieval quiz").tagName).toBe("P");
    fireEvent.click(screen.getByRole("button", { name: "Finish quiz" }));
    expect(screen.getByRole("alert").textContent).toContain(
      "Choose an answer for every question.",
    );
    expect(apiFetchMock).not.toHaveBeenCalled();

    fireEvent.click(screen.getByLabelText("Duplicates"));
    fireEvent.click(screen.getByLabelText("Timestamp"));
    fireEvent.click(screen.getByRole("button", { name: "Finish quiz" }));

    expect(await screen.findByText("Score: 1 of 2")).toBeTruthy();
    expect(screen.getByText("Correct")).toBeTruthy();
    expect(screen.getByText("Incorrect")).toBeTruthy();
    expect(screen.getAllByText("Retries can duplicate.").length).toBeGreaterThanOrEqual(1);
    expect(screen.getByText("Correct answer: Idempotency key")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/study-lessons/lesson-1/quiz-attempts", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        answers: [
          { questionId: "q1", selectedOptionIndex: 0 },
          { questionId: "q2", selectedOptionIndex: 0 },
        ],
      }),
    });
    expect(onAttempt).toHaveBeenCalled();
    expect(screen.getByRole("button", { name: "Try quiz again" })).toBeTruthy();
  });

  it("shows one finish action without a per-question check for a single-question quiz", async () => {
    apiFetchMock.mockResolvedValueOnce({
      id: "attempt-1",
      studyLessonId: "lesson-1",
      correctCount: 1,
      totalCount: 1,
      results: [
        {
          questionId: "q1",
          selectedOptionIndex: 0,
          correctOptionIndex: 0,
          correct: true,
          explanation: "Retries can duplicate.",
        },
      ],
      missedQuestionIds: [],
      createdAt: "2026-12-19T00:00:00Z",
    });
    render(<StudyQuiz lessonId="lesson-1" quiz={[quiz[0]]} />);

    expect(screen.queryByRole("button", { name: "Check answer for question 1" })).toBeNull();
    fireEvent.click(screen.getByLabelText("Duplicates"));
    fireEvent.click(screen.getByRole("button", { name: "Finish quiz" }));

    expect(await screen.findByText("Score: 1 of 1")).toBeTruthy();
  });

  it("shows an error alert when the attempt fails", async () => {
    apiFetchMock.mockRejectedValue(new ApiError(409, "Quiz unavailable.", "STUDY_CONFLICT"));
    render(<StudyQuiz lessonId="lesson-1" quiz={quiz} />);
    fireEvent.click(screen.getByLabelText("Duplicates"));
    fireEvent.click(screen.getByLabelText("Timestamp"));
    fireEvent.click(screen.getByRole("button", { name: "Finish quiz" }));

    expect((await screen.findByRole("alert")).textContent).toContain("Quiz unavailable.");
  });

  it("checks a single answer without submitting the attempt", async () => {
    const onAttempt = vi.fn();
    apiFetchMock.mockResolvedValueOnce({
      questionId: "q1",
      selectedOptionIndex: 0,
      correctOptionIndex: 0,
      correct: true,
      explanation: "Retries can duplicate.",
    });
    render(<StudyQuiz lessonId="lesson-1" quiz={quiz} onAttempt={onAttempt} />);
    fireEvent.click(screen.getByLabelText("Duplicates"));
    fireEvent.click(screen.getByRole("button", { name: "Check answer for question 1" }));

    const status = await screen.findByRole("status");
    expect(status.textContent).toContain("Correct");
    expect(status.textContent).toContain("Retries can duplicate.");
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/study-lessons/lesson-1/quiz-checks", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ questionId: "q1", selectedOptionIndex: 0 }),
    });
    expect((screen.getByLabelText("Duplicates") as HTMLInputElement).disabled).toBe(true);
    expect((screen.getByLabelText("Timestamp") as HTMLInputElement).disabled).toBe(false);
    expect(onAttempt).not.toHaveBeenCalled();
    expect(screen.getByRole("button", { name: "Finish quiz" })).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Check answer for question 1" })).toBeNull();
  });

  it("shows why the selected answer is wrong and why the correct one is right after a check", async () => {
    apiFetchMock.mockResolvedValueOnce({
      questionId: "q1",
      selectedOptionIndex: 1,
      correctOptionIndex: 0,
      correct: false,
      explanation: "Retries can duplicate.",
      selectedOptionExplanation: "This ignores retries.",
      correctOptionExplanation: "Retries can repeat delivery.",
    });
    render(<StudyQuiz lessonId="lesson-1" quiz={quiz} />);
    fireEvent.click(screen.getByLabelText("No delivery"));
    fireEvent.click(screen.getByRole("button", { name: "Check answer for question 1" }));

    const selectedLine = await screen.findByText(
      "Why your answer is not right: This ignores retries.",
    );
    const correctLine = screen.getByText(
      "Why the correct answer is right: Retries can repeat delivery.",
    );
    const correctAnswer = screen.getByText("Correct answer: Duplicates");
    const explanation = screen.getByText("Retries can duplicate.");
    expect(correctAnswer.compareDocumentPosition(selectedLine) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(selectedLine.compareDocumentPosition(correctLine) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(correctLine.compareDocumentPosition(explanation) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("shows targeted feedback after a full submit", async () => {
    apiFetchMock.mockResolvedValueOnce(
      attempt({
        correctCount: 0,
        totalCount: 2,
        results: [
          {
            questionId: "q1",
            selectedOptionIndex: 1,
            correctOptionIndex: 0,
            correct: false,
            explanation: "Retries can duplicate.",
            selectedOptionExplanation: "This ignores retries.",
            correctOptionExplanation: "Retries can repeat delivery.",
          },
          {
            questionId: "q2",
            selectedOptionIndex: 0,
            correctOptionIndex: 1,
            correct: false,
            explanation: "Idempotency keys deduplicate.",
          },
        ],
        missedQuestionIds: ["q1", "q2"],
      }),
    );
    render(<StudyQuiz lessonId="lesson-1" quiz={quiz} />);
    fireEvent.click(screen.getByLabelText("No delivery"));
    fireEvent.click(screen.getByLabelText("Timestamp"));
    fireEvent.click(screen.getByRole("button", { name: "Finish quiz" }));

    expect(await screen.findByText("Score: 0 of 2")).toBeTruthy();
    const selectedLine = screen.getByText(
      "Why your answer is not right: This ignores retries.",
    );
    const correctLine = screen.getByText(
      "Why the correct answer is right: Retries can repeat delivery.",
    );
    const correctAnswer = screen.getByText("Correct answer: Duplicates");
    const explanation = screen.getByText("Retries can duplicate.");
    expect(correctAnswer.compareDocumentPosition(selectedLine) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(selectedLine.compareDocumentPosition(correctLine) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(correctLine.compareDocumentPosition(explanation) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("omits rationale lines when they are missing, null or blank", async () => {
    const threeQuestionQuiz = [
      ...quiz,
      { id: "q3", prompt: "Third question?", options: ["Alpha", "Beta", "Gamma"] },
    ];
    apiFetchMock.mockResolvedValueOnce(
      attempt({
        correctCount: 0,
        totalCount: 3,
        results: [
          {
            questionId: "q1",
            selectedOptionIndex: 1,
            correctOptionIndex: 0,
            correct: false,
            explanation: "Explanation absent.",
          },
          {
            questionId: "q2",
            selectedOptionIndex: 0,
            correctOptionIndex: 1,
            correct: false,
            explanation: "Explanation null.",
            selectedOptionExplanation: null,
            correctOptionExplanation: null,
          },
          {
            questionId: "q3",
            selectedOptionIndex: 0,
            correctOptionIndex: 1,
            correct: false,
            explanation: "Explanation blank.",
            selectedOptionExplanation: "  ",
            correctOptionExplanation: "  ",
          },
        ],
        missedQuestionIds: ["q1", "q2", "q3"],
      }),
    );
    render(<StudyQuiz lessonId="lesson-1" quiz={threeQuestionQuiz} />);
    fireEvent.click(screen.getByLabelText("No delivery"));
    fireEvent.click(screen.getByLabelText("Timestamp"));
    fireEvent.click(screen.getByLabelText("Alpha"));
    fireEvent.click(screen.getByRole("button", { name: "Finish quiz" }));

    expect(await screen.findByText("Score: 0 of 3")).toBeTruthy();
    expect(screen.queryByText(/Why your answer is not right/)).toBeNull();
    expect(screen.queryByText(/Why the correct answer is right/)).toBeNull();
    expect(screen.getByText("Correct answer: Duplicates")).toBeTruthy();
    expect(screen.getByText("Correct answer: Idempotency key")).toBeTruthy();
    expect(screen.getByText("Correct answer: Beta")).toBeTruthy();
    expect(screen.getByText("Explanation absent.")).toBeTruthy();
    expect(screen.getByText("Explanation null.")).toBeTruthy();
    expect(screen.getByText("Explanation blank.")).toBeTruthy();

    cleanup();
    apiFetchMock.mockResolvedValueOnce({
      questionId: "q1",
      selectedOptionIndex: 1,
      correctOptionIndex: 0,
      correct: false,
      explanation: "Retries can duplicate.",
      correctOptionExplanation: "Retries can repeat delivery.",
    });
    render(<StudyQuiz lessonId="lesson-1" quiz={quiz} />);
    fireEvent.click(screen.getByLabelText("No delivery"));
    fireEvent.click(screen.getByRole("button", { name: "Check answer for question 1" }));

    expect(
      await screen.findByText("Why the correct answer is right: Retries can repeat delivery."),
    ).toBeTruthy();
    expect(screen.queryByText(/Why your answer is not right/)).toBeNull();
    expect(screen.getByText("Correct answer: Duplicates")).toBeTruthy();
    expect(screen.getByText("Retries can duplicate.")).toBeTruthy();
  });

  it("shows busy state while checking and disables other checks and full submission", async () => {
    const pending = deferred<StudyQuizAnswerResultView>();
    apiFetchMock.mockReturnValueOnce(pending.promise);
    render(<StudyQuiz lessonId="lesson-1" quiz={quiz} />);
    fireEvent.click(screen.getByLabelText("Duplicates"));
    fireEvent.click(screen.getByLabelText("Timestamp"));
    fireEvent.click(screen.getByRole("button", { name: "Check answer for question 1" }));

    const busy = screen.getByRole("button", {
      name: "Check answer for question 1",
    }) as HTMLButtonElement;
    expect(busy.textContent).toContain("Checking.");
    expect(busy.getAttribute("aria-busy")).toBe("true");
    expect(busy.disabled).toBe(true);
    expect(
      (screen.getByRole("button", { name: "Finish quiz" }) as HTMLButtonElement).disabled,
    ).toBe(true);
    expect(
      (screen.getByRole("button", { name: "Check answer for question 2" }) as HTMLButtonElement)
        .disabled,
    ).toBe(true);
    expect((screen.getByLabelText("Duplicates") as HTMLInputElement).disabled).toBe(true);
    expect((screen.getByLabelText("Timestamp") as HTMLInputElement).disabled).toBe(false);

    await act(async () => {
      pending.resolve({
        questionId: "q1",
        selectedOptionIndex: 0,
        correctOptionIndex: 0,
        correct: true,
        explanation: "Retries can duplicate.",
      });
    });

    expect(screen.getByRole("status").textContent).toContain("Retries can duplicate.");
    expect(
      (screen.getByRole("button", { name: "Check answer for question 2" }) as HTMLButtonElement)
        .disabled,
    ).toBe(false);
    expect(
      (screen.getByRole("button", { name: "Finish quiz" }) as HTMLButtonElement).disabled,
    ).toBe(false);
  });

  it("shows an alert and keeps the question editable when a check fails", async () => {
    apiFetchMock.mockRejectedValueOnce(new ApiError(409, "Quiz unavailable.", "STUDY_CONFLICT"));
    render(<StudyQuiz lessonId="lesson-1" quiz={quiz} />);
    fireEvent.click(screen.getByLabelText("Duplicates"));
    fireEvent.click(screen.getByRole("button", { name: "Check answer for question 1" }));

    expect((await screen.findByRole("alert")).textContent).toContain("Quiz unavailable.");
    expect((screen.getByLabelText("Duplicates") as HTMLInputElement).disabled).toBe(false);
    const checkAgain = screen.getByRole("button", {
      name: "Check answer for question 1",
    }) as HTMLButtonElement;
    expect(checkAgain.textContent).toBe("Check answer");
    expect(checkAgain.disabled).toBe(false);
    expect(screen.queryByRole("status")).toBeNull();
  });

  it("replaces check feedback with persisted results after full submission", async () => {
    apiFetchMock.mockResolvedValueOnce({
      questionId: "q1",
      selectedOptionIndex: 0,
      correctOptionIndex: 0,
      correct: true,
      explanation: "Retries can duplicate.",
    });
    render(<StudyQuiz lessonId="lesson-1" quiz={quiz} />);
    fireEvent.click(screen.getByLabelText("Duplicates"));
    fireEvent.click(screen.getByRole("button", { name: "Check answer for question 1" }));
    await screen.findByRole("status");

    fireEvent.click(screen.getByLabelText("Timestamp"));
    apiFetchMock.mockResolvedValueOnce(attempt());
    fireEvent.click(screen.getByRole("button", { name: "Finish quiz" }));

    expect(await screen.findByText("Score: 1 of 2")).toBeTruthy();
    const statuses = screen.getAllByRole("status");
    expect(statuses).toHaveLength(1);
    expect(statuses[0].textContent).toBe("Score: 1 of 2");
    expect(screen.getAllByText("Retries can duplicate.")).toHaveLength(1);
    expect(screen.getAllByText("Correct answer: Idempotency key")).toHaveLength(1);
    expect(screen.getByText("Correct")).toBeTruthy();
    expect(screen.getByText("Incorrect")).toBeTruthy();
  });

  it("keeps check feedback and locked radios when the attempt submission fails", async () => {
    apiFetchMock.mockResolvedValueOnce({
      questionId: "q1",
      selectedOptionIndex: 0,
      correctOptionIndex: 0,
      correct: true,
      explanation: "Retries can duplicate.",
    });
    render(<StudyQuiz lessonId="lesson-1" quiz={quiz} />);
    fireEvent.click(screen.getByLabelText("Duplicates"));
    fireEvent.click(screen.getByRole("button", { name: "Check answer for question 1" }));
    await screen.findByRole("status");
    fireEvent.click(screen.getByLabelText("Timestamp"));
    apiFetchMock.mockRejectedValueOnce(new ApiError(409, "Quiz unavailable.", "STUDY_CONFLICT"));
    fireEvent.click(screen.getByRole("button", { name: "Finish quiz" }));

    expect((await screen.findByRole("alert")).textContent).toContain("Quiz unavailable.");
    const status = screen.getByRole("status");
    expect(status.textContent).toContain("Correct");
    expect(status.textContent).toContain("Retries can duplicate.");
    expect((screen.getByLabelText("Duplicates") as HTMLInputElement).disabled).toBe(true);
    expect(screen.queryByRole("button", { name: "Check answer for question 1" })).toBeNull();
  });

  it("ignores a late check response after a full submission", async () => {
    const pendingCheck = deferred<StudyQuizAnswerResultView>();
    const pendingSubmit = deferred<StudyQuizAttemptView>();
    apiFetchMock.mockReturnValueOnce(pendingCheck.promise).mockReturnValueOnce(pendingSubmit.promise);
    render(<StudyQuiz lessonId="lesson-1" quiz={quiz} />);
    fireEvent.click(screen.getByLabelText("Duplicates"));
    fireEvent.click(screen.getByLabelText("Timestamp"));

    const checkButton = screen.getByRole("button", {
      name: "Check answer for question 1",
    }) as HTMLButtonElement;
    const submitButton = screen.getByRole("button", {
      name: "Finish quiz",
    }) as HTMLButtonElement;
    act(() => {
      checkButton.click();
      submitButton.click();
    });

    await act(async () => {
      pendingSubmit.resolve(attempt());
    });
    expect(await screen.findByText("Score: 1 of 2")).toBeTruthy();

    await act(async () => {
      pendingCheck.resolve({
        questionId: "q1",
        selectedOptionIndex: 0,
        correctOptionIndex: 0,
        correct: false,
        explanation: "Late check explanation.",
      });
    });

    expect(screen.queryByText("Late check explanation.")).toBeNull();
    expect(screen.getAllByText("Retries can duplicate.")).toHaveLength(1);
    expect(screen.getAllByRole("status")).toHaveLength(1);
    expect(screen.getByText("Correct")).toBeTruthy();
  });

  it("ignores a late check response after resetting the quiz", async () => {
    const pendingCheck = deferred<StudyQuizAnswerResultView>();
    const pendingSubmit = deferred<StudyQuizAttemptView>();
    apiFetchMock.mockReturnValueOnce(pendingCheck.promise).mockReturnValueOnce(pendingSubmit.promise);
    render(<StudyQuiz lessonId="lesson-1" quiz={quiz} />);
    fireEvent.click(screen.getByLabelText("Duplicates"));
    fireEvent.click(screen.getByLabelText("Timestamp"));

    const checkButton = screen.getByRole("button", {
      name: "Check answer for question 1",
    }) as HTMLButtonElement;
    const submitButton = screen.getByRole("button", {
      name: "Finish quiz",
    }) as HTMLButtonElement;
    act(() => {
      checkButton.click();
      submitButton.click();
    });

    await act(async () => {
      pendingSubmit.resolve(attempt());
    });
    expect(await screen.findByText("Score: 1 of 2")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Try quiz again" }));

    await act(async () => {
      pendingCheck.resolve({
        questionId: "q1",
        selectedOptionIndex: 0,
        correctOptionIndex: 0,
        correct: true,
        explanation: "Late check explanation.",
      });
    });

    expect(screen.queryByText("Late check explanation.")).toBeNull();
    expect(screen.queryByRole("status")).toBeNull();
    expect(screen.queryByText("Score: 1 of 2")).toBeNull();
    const duplicates = screen.getByLabelText("Duplicates") as HTMLInputElement;
    expect(duplicates.disabled).toBe(false);
    expect(duplicates.checked).toBe(false);
    expect((screen.getByLabelText("Timestamp") as HTMLInputElement).checked).toBe(false);
    expect(
      (screen.getByRole("button", { name: "Check answer for question 1" }) as HTMLButtonElement)
        .disabled,
    ).toBe(true);
  });

  it("retries only missed questions while preserving correct answers", async () => {
    render(<StudyQuiz lessonId="lesson-1" quiz={quiz} />);
    fireEvent.click(screen.getByLabelText("Duplicates"));
    fireEvent.click(screen.getByLabelText("Timestamp"));
    apiFetchMock.mockResolvedValueOnce(attempt());
    fireEvent.click(screen.getByRole("button", { name: "Finish quiz" }));
    expect(await screen.findByText("Score: 1 of 2")).toBeTruthy();

    expect(screen.getByRole("button", { name: "Retry missed only" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Try quiz again" })).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Retry missed only" }));

    expect(screen.queryByText(/What does at-least-once allow\?/)).toBeNull();
    expect(screen.getByText("1. Which key deduplicates?")).toBeTruthy();
    expect((screen.getByLabelText("Timestamp") as HTMLInputElement).checked).toBe(false);
    expect((screen.getByLabelText("Idempotency key") as HTMLInputElement).checked).toBe(false);
    expect((screen.getByLabelText("Session id") as HTMLInputElement).checked).toBe(false);
    const retryCheck = screen.getByRole("button", {
      name: "Check answer for question 1",
    }) as HTMLButtonElement;
    expect(retryCheck.disabled).toBe(true);
    expect(screen.getByRole("status").textContent).toBe(
      "Retrying 1 missed question. Correct answers are kept.",
    );

    fireEvent.click(screen.getByRole("button", { name: "Finish quiz" }));
    expect(screen.getByRole("alert").textContent).toContain("Choose an answer for every question.");
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
    expect(screen.queryByText(/What does at-least-once allow\?/)).toBeNull();
    expect(screen.getByRole("status").textContent).toBe(
      "Retrying 1 missed question. Correct answers are kept.",
    );

    fireEvent.click(screen.getByLabelText("Idempotency key"));
    apiFetchMock.mockResolvedValueOnce(
      attempt({
        id: "attempt-2",
        correctCount: 2,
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
            selectedOptionIndex: 1,
            correctOptionIndex: 1,
            correct: true,
            explanation: "Idempotency keys deduplicate.",
          },
        ],
        missedQuestionIds: [],
      }),
    );
    fireEvent.click(screen.getByRole("button", { name: "Finish quiz" }));
    expect(await screen.findByText("Score: 2 of 2")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenLastCalledWith("/api/v1/study-lessons/lesson-1/quiz-attempts", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        answers: [
          { questionId: "q1", selectedOptionIndex: 0 },
          { questionId: "q2", selectedOptionIndex: 1 },
        ],
      }),
    });
    expect(screen.queryByRole("button", { name: "Retry missed only" })).toBeNull();
    expect(screen.getByRole("button", { name: "Try quiz again" })).toBeTruthy();
    expect(screen.getByText(/What does at-least-once allow\?/)).toBeTruthy();
    expect(screen.queryByText(/Retrying/)).toBeNull();
  });

  it("shows the plural retry notice when several questions are missed", async () => {
    render(<StudyQuiz lessonId="lesson-1" quiz={quiz} />);
    fireEvent.click(screen.getByLabelText("Duplicates"));
    fireEvent.click(screen.getByLabelText("Timestamp"));
    apiFetchMock.mockResolvedValueOnce(
      attempt({
        correctCount: 0,
        totalCount: 2,
        results: [
          {
            questionId: "q1",
            selectedOptionIndex: 0,
            correctOptionIndex: 1,
            correct: false,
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
        missedQuestionIds: ["q1", "q2"],
      }),
    );
    fireEvent.click(screen.getByRole("button", { name: "Finish quiz" }));
    expect(await screen.findByText("Score: 0 of 2")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Retry missed only" }));

    expect(screen.getByRole("status").textContent).toBe(
      "Retrying 2 missed questions. Correct answers are kept.",
    );
    expect(screen.getByText("1. What does at-least-once allow?")).toBeTruthy();
    expect(screen.getByText("2. Which key deduplicates?")).toBeTruthy();
  });

  it("omits retry when every answer is correct", async () => {
    render(<StudyQuiz lessonId="lesson-1" quiz={quiz} />);
    fireEvent.click(screen.getByLabelText("Duplicates"));
    fireEvent.click(screen.getByLabelText("Idempotency key"));
    apiFetchMock.mockResolvedValueOnce(
      attempt({
        correctCount: 2,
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
            selectedOptionIndex: 1,
            correctOptionIndex: 1,
            correct: true,
            explanation: "Idempotency keys deduplicate.",
          },
        ],
        missedQuestionIds: [],
      }),
    );
    fireEvent.click(screen.getByRole("button", { name: "Finish quiz" }));
    expect(await screen.findByText("Score: 2 of 2")).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Retry missed only" })).toBeNull();
    expect(screen.getByRole("button", { name: "Try quiz again" })).toBeTruthy();
  });

  it("ignores missed ids that are not in the quiz", async () => {
    render(<StudyQuiz lessonId="lesson-1" quiz={quiz} />);
    fireEvent.click(screen.getByLabelText("Duplicates"));
    fireEvent.click(screen.getByLabelText("Idempotency key"));
    apiFetchMock.mockResolvedValueOnce(
      attempt({
        correctCount: 2,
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
            selectedOptionIndex: 1,
            correctOptionIndex: 1,
            correct: true,
            explanation: "Idempotency keys deduplicate.",
          },
        ],
        missedQuestionIds: ["ghost"],
      }),
    );
    fireEvent.click(screen.getByRole("button", { name: "Finish quiz" }));
    expect(await screen.findByText("Score: 2 of 2")).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Retry missed only" })).toBeNull();
  });

  it("falls back to incorrect results when missedQuestionIds is missing", async () => {
    render(<StudyQuiz lessonId="lesson-1" quiz={quiz} />);
    fireEvent.click(screen.getByLabelText("Duplicates"));
    fireEvent.click(screen.getByLabelText("Timestamp"));
    const legacyAttempt: Partial<StudyQuizAttemptView> = attempt();
    delete legacyAttempt.missedQuestionIds;
    apiFetchMock.mockResolvedValueOnce(legacyAttempt as StudyQuizAttemptView);
    fireEvent.click(screen.getByRole("button", { name: "Finish quiz" }));
    expect(await screen.findByText("Score: 1 of 2")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Retry missed only" }));
    expect(screen.queryByText(/What does at-least-once allow\?/)).toBeNull();
    expect(screen.getByText("1. Which key deduplicates?")).toBeTruthy();
  });

  it("treats quiz questions missing from results as missed", async () => {
    render(<StudyQuiz lessonId="lesson-1" quiz={quiz} />);
    fireEvent.click(screen.getByLabelText("Duplicates"));
    fireEvent.click(screen.getByLabelText("Idempotency key"));
    apiFetchMock.mockResolvedValueOnce(
      attempt({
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
        ],
        missedQuestionIds: [],
      }),
    );
    fireEvent.click(screen.getByRole("button", { name: "Finish quiz" }));
    expect(await screen.findByText("Score: 1 of 2")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Retry missed only" }));
    expect(screen.queryByText(/What does at-least-once allow\?/)).toBeNull();
    expect(screen.getByText("1. Which key deduplicates?")).toBeTruthy();
    expect((screen.getByLabelText("Timestamp") as HTMLInputElement).checked).toBe(false);
    expect((screen.getByLabelText("Idempotency key") as HTMLInputElement).checked).toBe(false);
  });

  it.each([-1, 9])(
    "treats a correct result with selected index %i as missed",
    async (invalidIndex) => {
      render(<StudyQuiz lessonId="lesson-1" quiz={quiz} />);
      fireEvent.click(screen.getByLabelText("Duplicates"));
      fireEvent.click(screen.getByLabelText("Idempotency key"));
      apiFetchMock.mockResolvedValueOnce(
        attempt({
          correctCount: 2,
          totalCount: 2,
          results: [
            {
              questionId: "q1",
              selectedOptionIndex: invalidIndex,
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
        }),
      );
      fireEvent.click(screen.getByRole("button", { name: "Finish quiz" }));
      expect(await screen.findByText("Score: 2 of 2")).toBeTruthy();

      fireEvent.click(screen.getByRole("button", { name: "Retry missed only" }));
      expect(screen.getByText("1. What does at-least-once allow?")).toBeTruthy();
      expect(screen.queryByText(/Which key deduplicates\?/)).toBeNull();
      expect((screen.getByLabelText("Duplicates") as HTMLInputElement).checked).toBe(false);
      expect((screen.getByLabelText("No delivery") as HTMLInputElement).checked).toBe(false);
    },
  );

  it("restores all questions when canceling retry mode", async () => {
    render(<StudyQuiz lessonId="lesson-1" quiz={quiz} />);
    fireEvent.click(screen.getByLabelText("Duplicates"));
    fireEvent.click(screen.getByLabelText("Timestamp"));
    apiFetchMock.mockResolvedValueOnce(attempt());
    fireEvent.click(screen.getByRole("button", { name: "Finish quiz" }));
    expect(await screen.findByText("Score: 1 of 2")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Retry missed only" }));
    expect(screen.queryByText(/What does at-least-once allow\?/)).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Try quiz again" }));
    expect(screen.getByText("1. What does at-least-once allow?")).toBeTruthy();
    expect(screen.getByText("2. Which key deduplicates?")).toBeTruthy();
    expect(screen.queryByRole("status")).toBeNull();
    expect((screen.getByLabelText("Duplicates") as HTMLInputElement).checked).toBe(false);
    expect((screen.getByLabelText("Timestamp") as HTMLInputElement).checked).toBe(false);
    expect((screen.getByLabelText("Duplicates") as HTMLInputElement).disabled).toBe(false);
    expect(screen.getByRole("button", { name: "Finish quiz" })).toBeTruthy();
  });

  it("clears per-question check state when trying the quiz again", async () => {
    apiFetchMock.mockResolvedValueOnce({
      questionId: "q1",
      selectedOptionIndex: 0,
      correctOptionIndex: 0,
      correct: true,
      explanation: "Retries can duplicate.",
    });
    render(<StudyQuiz lessonId="lesson-1" quiz={quiz} />);
    fireEvent.click(screen.getByLabelText("Duplicates"));
    fireEvent.click(screen.getByRole("button", { name: "Check answer for question 1" }));
    await screen.findByRole("status");
    fireEvent.click(screen.getByLabelText("Timestamp"));
    apiFetchMock.mockResolvedValueOnce(attempt());
    fireEvent.click(screen.getByRole("button", { name: "Finish quiz" }));
    expect(await screen.findByText("Score: 1 of 2")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Try quiz again" }));
    expect(screen.queryByText("Retries can duplicate.")).toBeNull();
    expect(screen.queryByRole("status")).toBeNull();
    expect((screen.getByLabelText("Duplicates") as HTMLInputElement).checked).toBe(false);
    expect((screen.getByLabelText("Duplicates") as HTMLInputElement).disabled).toBe(false);
    expect(screen.getByRole("button", { name: "Check answer for question 1" })).toBeTruthy();
  });

  it("renders_backticked_quiz_content_as_inline_code", async () => {
    apiFetchMock.mockResolvedValueOnce(
      attempt({
        results: [
          {
            questionId: "q1",
            selectedOptionIndex: 1,
            correctOptionIndex: 0,
            correct: false,
            explanation: "Use `List<T>` carefully.",
            selectedOptionExplanation: "`IEnumerable` is lazy.",
            correctOptionExplanation: "`IReadOnlyList<T>` fits.",
          },
        ],
        missedQuestionIds: ["q1"],
      }),
    );
    const { container } = render(
      <StudyQuiz
        lessonId="lesson-1"
        quiz={[
          {
            id: "q1",
            prompt: "What does `List<T>` implement?",
            options: ["`IEnumerable<T>`", "No delivery"],
          },
        ]}
      />,
    );

    const legend = container.querySelector("legend") as HTMLElement;
    expect(legend.textContent).toBe("1. What does List<T> implement?");
    expect(within(legend).getByText("List<T>").tagName).toBe("CODE");
    const optionCodes = [...container.querySelectorAll("fieldset label span code")].map(
      (node) => node.textContent,
    );
    expect(optionCodes).toEqual(["IEnumerable<T>"]);
    expect(container.textContent).not.toContain("`");

    fireEvent.click(screen.getByLabelText("No delivery"));
    fireEvent.click(screen.getByRole("button", { name: "Finish quiz" }));

    const feedback = (await screen.findByText("Incorrect")).parentElement as HTMLElement;
    expect(feedback.textContent).toContain("Correct answer: IEnumerable<T>");
    expect(feedback.textContent).not.toContain("`");
    const feedbackCodes = [...feedback.querySelectorAll("code")].map((node) => node.textContent);
    expect(feedbackCodes).toContain("IEnumerable<T>");
    expect(feedbackCodes).toContain("List<T>");
    expect(feedbackCodes).toContain("IReadOnlyList<T>");
    expect(feedbackCodes).toContain("IEnumerable");
  });
});
