// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";

import { StudyQuiz } from "./study-quiz";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

const quiz = [
  { id: "q1", prompt: "What does at-least-once allow?", options: ["Duplicates", "No delivery", "Exactly once"] },
  { id: "q2", prompt: "Which key deduplicates?", options: ["Timestamp", "Idempotency key", "Session id"] },
];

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
      createdAt: "2026-12-19T00:00:00Z",
    });

    render(<StudyQuiz lessonId="lesson-1" quiz={quiz} onAttempt={onAttempt} />);
    expect(screen.getByText("Retrieval quiz").tagName).toBe("P");
    fireEvent.click(screen.getByRole("button", { name: "Check answers" }));
    expect(screen.getByRole("alert").textContent).toContain(
      "Choose an answer for every question.",
    );
    expect(apiFetchMock).not.toHaveBeenCalled();

    fireEvent.click(screen.getByLabelText("Duplicates"));
    fireEvent.click(screen.getByLabelText("Timestamp"));
    fireEvent.click(screen.getByRole("button", { name: "Check answers" }));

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

  it("shows an error alert when the attempt fails", async () => {
    apiFetchMock.mockRejectedValue(new ApiError(409, "Quiz unavailable.", "STUDY_CONFLICT"));
    render(<StudyQuiz lessonId="lesson-1" quiz={quiz} />);
    fireEvent.click(screen.getByLabelText("Duplicates"));
    fireEvent.click(screen.getByLabelText("Timestamp"));
    fireEvent.click(screen.getByRole("button", { name: "Check answers" }));

    expect((await screen.findByRole("alert")).textContent).toContain("Quiz unavailable.");
  });
});
