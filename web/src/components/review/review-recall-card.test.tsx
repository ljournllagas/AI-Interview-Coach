// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import type { ReviewItemView } from "@/lib/review/types";
import type { StudyQuizAnswerResultView } from "@/lib/study/types";

import { ReviewRecallCard } from "./review-recall-card";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

function baseItem(overrides: Partial<ReviewItemView> = {}): ReviewItemView {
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
  return baseItem({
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

function deferred<T>() {
  let resolve!: (value: T) => void;
  let reject!: (reason?: unknown) => void;
  const promise = new Promise<T>((res, rej) => {
    resolve = res;
    reject = rej;
  });
  return { promise, resolve, reject };
}

function openQuiz() {
  fireEvent.click(screen.getByRole("button", { name: "Practice question Lesson A q1" }));
}

beforeEach(() => {
  apiFetchMock.mockReset();
});

afterEach(cleanup);

describe("ReviewRecallCard quiz recall", () => {
  it("renders a closed toggle and keeps prompt, options and answers out of the DOM", () => {
    render(<ReviewRecallCard item={quizItem()} ariaSuffix="Lesson A q1" />);

    const toggle = screen.getByRole("button", { name: "Practice question Lesson A q1" });
    expect(toggle.textContent).toBe("Practice question");
    expect(toggle.getAttribute("aria-expanded")).toBe("false");
    const controls = toggle.getAttribute("aria-controls");
    expect(controls).toBeTruthy();
    expect(document.getElementById(controls!)).toBeTruthy();
    expect(screen.queryByText("Which is safe?")).toBeNull();
    expect(screen.queryByText("Retry twice")).toBeNull();
    expect(screen.queryByRole("radio")).toBeNull();
    expect(document.body.textContent).not.toContain("Correct answer");
  });

  it("opens the quiz recall and enables checking only after choosing an option", () => {
    render(<ReviewRecallCard item={quizItem()} ariaSuffix="Lesson A q1" />);

    openQuiz();

    const hide = screen.getByRole("button", { name: "Hide practice Lesson A q1" });
    expect(hide.textContent).toBe("Hide practice");
    expect(hide.getAttribute("aria-expanded")).toBe("true");
    expect(screen.getByText("Which is safe?")).toBeTruthy();
    const first = screen.getByRole("radio", { name: "Retry twice" }) as HTMLInputElement;
    const second = screen.getByRole("radio", { name: "Make it idempotent" }) as HTMLInputElement;
    const check = screen.getByRole("button", {
      name: "Check answer Lesson A q1",
    }) as HTMLButtonElement;
    expect(check.disabled).toBe(true);

    fireEvent.click(second);

    expect(second.checked).toBe(true);
    expect(first.checked).toBe(false);
    expect(check.disabled).toBe(false);
    expect(screen.queryByText("Correct")).toBeNull();
    expect(screen.queryByText("Correct answer: Make it idempotent")).toBeNull();
  });

  it("posts the check with busy state, shows correct feedback and resets with Try again", async () => {
    const onItemChanged = vi.fn();
    const pending = deferred<StudyQuizAnswerResultView>();
    apiFetchMock.mockReturnValueOnce(pending.promise);
    render(
      <ReviewRecallCard
        item={quizItem()}
        ariaSuffix="Lesson A q1"
        onItemChanged={onItemChanged}
      />,
    );
    openQuiz();
    fireEvent.click(screen.getByRole("radio", { name: "Make it idempotent" }));
    fireEvent.click(screen.getByRole("button", { name: "Check answer Lesson A q1" }));

    await waitFor(() => expect(screen.getByText("Checking…")).toBeTruthy());
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/study-lessons/lesson-1/quiz-checks", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ questionId: "q1", selectedOptionIndex: 1 }),
    });
    const busyCheck = screen.getByRole("button", {
      name: "Check answer Lesson A q1",
    }) as HTMLButtonElement;
    expect(busyCheck.disabled).toBe(true);
    expect(busyCheck.getAttribute("aria-busy")).toBe("true");
    expect((screen.getByRole("radio", { name: "Retry twice" }) as HTMLInputElement).disabled).toBe(
      true,
    );
    expect(
      (screen.getByRole("radio", { name: "Make it idempotent" }) as HTMLInputElement).disabled,
    ).toBe(true);

    pending.resolve({
      questionId: "q1",
      selectedOptionIndex: 1,
      correctOptionIndex: 1,
      correct: true,
      explanation: "Repeats are safe.",
    });

    expect(await screen.findByText("Correct")).toBeTruthy();
    expect(screen.getByText("Correct answer: Make it idempotent")).toBeTruthy();
    expect(screen.getByText("Repeats are safe.")).toBeTruthy();
    expect((screen.getByRole("radio", { name: "Retry twice" }) as HTMLInputElement).disabled).toBe(
      true,
    );
    expect(
      (screen.getByRole("button", { name: "Check answer Lesson A q1" }) as HTMLButtonElement)
        .disabled,
    ).toBe(true);

    fireEvent.click(screen.getByRole("button", { name: "Try again Lesson A q1" }));

    expect(screen.queryByText("Correct")).toBeNull();
    expect(screen.queryByText("Repeats are safe.")).toBeNull();
    expect(screen.queryByRole("button", { name: "Try again Lesson A q1" })).toBeNull();
    const resetRadio = screen.getByRole("radio", { name: "Retry twice" }) as HTMLInputElement;
    expect(resetRadio.disabled).toBe(false);
    expect(resetRadio.checked).toBe(false);
    expect(
      (screen.getByRole("button", { name: "Check answer Lesson A q1" }) as HTMLButtonElement)
        .disabled,
    ).toBe(true);

    const pendingIncorrect = deferred<StudyQuizAnswerResultView>();
    apiFetchMock.mockReturnValueOnce(pendingIncorrect.promise);
    fireEvent.click(resetRadio);
    fireEvent.click(screen.getByRole("button", { name: "Check answer Lesson A q1" }));
    pendingIncorrect.resolve({
      questionId: "q1",
      selectedOptionIndex: 0,
      correctOptionIndex: 0,
      correct: false,
      explanation: "  ",
    });

    expect(await screen.findByText("Incorrect")).toBeTruthy();
    expect(screen.getByText("Correct answer: Retry twice")).toBeTruthy();
    expect(screen.getByRole("status").querySelectorAll("p")).toHaveLength(2);
    expect(onItemChanged).not.toHaveBeenCalled();
    for (const [path] of apiFetchMock.mock.calls) {
      expect(path).not.toContain("/quiz-attempts");
      expect(path).not.toContain("/review/complete");
    }
  });

  it("keeps the selection on failure, allows retrying and ignores a stale response after unmount", async () => {
    const onItemChanged = vi.fn();
    apiFetchMock.mockRejectedValueOnce(new Error("offline"));
    render(
      <ReviewRecallCard
        item={quizItem()}
        ariaSuffix="Lesson A q1"
        onItemChanged={onItemChanged}
      />,
    );
    openQuiz();
    fireEvent.click(screen.getByRole("radio", { name: "Make it idempotent" }));
    fireEvent.click(screen.getByRole("button", { name: "Check answer Lesson A q1" }));

    expect(await screen.findByRole("alert")).toBeTruthy();
    expect(screen.getByText("Couldn't check the answer. Try again.")).toBeTruthy();
    expect(
      (screen.getByRole("radio", { name: "Make it idempotent" }) as HTMLInputElement).checked,
    ).toBe(true);
    expect(
      (screen.getByRole("radio", { name: "Make it idempotent" }) as HTMLInputElement).disabled,
    ).toBe(false);
    expect(
      (screen.getByRole("button", { name: "Check answer Lesson A q1" }) as HTMLButtonElement)
        .disabled,
    ).toBe(false);

    apiFetchMock.mockResolvedValueOnce({
      questionId: "q1",
      selectedOptionIndex: 1,
      correctOptionIndex: 1,
      correct: true,
      explanation: "",
    });
    fireEvent.click(screen.getByRole("button", { name: "Check answer Lesson A q1" }));
    expect(await screen.findByText("Correct")).toBeTruthy();
    expect(screen.queryByRole("alert")).toBeNull();
    expect(onItemChanged).not.toHaveBeenCalled();
    for (const [path] of apiFetchMock.mock.calls) {
      expect(path).not.toContain("/quiz-attempts");
      expect(path).not.toContain("/review/complete");
    }

    cleanup();
    apiFetchMock.mockReset();
    const pending = deferred<StudyQuizAnswerResultView>();
    apiFetchMock.mockReturnValueOnce(pending.promise);
    const { unmount } = render(<ReviewRecallCard item={quizItem()} ariaSuffix="Lesson A q1" />);
    openQuiz();
    fireEvent.click(screen.getByRole("radio", { name: "Make it idempotent" }));
    fireEvent.click(screen.getByRole("button", { name: "Check answer Lesson A q1" }));
    await waitFor(() => expect(apiFetchMock).toHaveBeenCalled());
    unmount();
    pending.resolve({
      questionId: "q1",
      selectedOptionIndex: 1,
      correctOptionIndex: 1,
      correct: true,
      explanation: "Repeats are safe.",
    });
    await Promise.resolve();
    await Promise.resolve();
  });

  it("renders no toggle for ineligible quiz and other items", () => {
    const cases: ReviewItemView[] = [
      quizItem({ quizQuestion: null }),
      quizItem({ quizQuestion: { prompt: " ", options: ["A", "B"] } }),
      quizItem({ quizQuestion: { prompt: "Pick one", options: ["A"] } }),
      quizItem({ quizQuestion: { prompt: "Pick one", options: ["A", " "] } }),
      quizItem({ studyLessonId: " " }),
      quizItem({ quizQuestionId: "" }),
      baseItem({ source: "learning_plan" }),
    ];

    for (const item of cases) {
      const { container, unmount } = render(<ReviewRecallCard item={item} ariaSuffix="Suffix" />);
      expect(screen.queryByRole("button")).toBeNull();
      expect(container.textContent).toBe("");
      unmount();
    }
  });
});
