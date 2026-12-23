// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { drillsForProfile } from "@/lib/drills/interview-drills";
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

const prepItemKey = "dotnet-backend-engineer:dotnet.async-concurrency:junior:1";
const prepSuffix = "Explain async all the way.";
const prepPutPath =
  "/api/v1/prep-bank-progress/dotnet-backend-engineer/dotnet-backend-engineer%3Adotnet.async-concurrency%3Ajunior%3A1";

function prepBankItem(overrides: Partial<ReviewItemView> = {}): ReviewItemView {
  return baseItem({
    source: "prep_bank",
    itemKey: prepItemKey,
    title: prepSuffix,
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

function progressRow(overrides: Record<string, unknown> = {}) {
  return {
    profileKey: "dotnet-backend-engineer",
    questionId: prepItemKey,
    rating: "needs-practice",
    answerDraft: "my draft",
    saved: true,
    updatedAt: "2026-12-20T00:00:00Z",
    ...overrides,
  };
}

const drillSuffix = "A confidently wrong RAG answer";
const drillPutPath = "/api/v1/interview-drill-progress/ai-engineer/ai-rag-retrieval-quality";
const ragDrill = drillsForProfile("ai-engineer").find((drill) => drill.id === "ai-rag-retrieval-quality")!;

function drillItem(overrides: Partial<ReviewItemView> = {}): ReviewItemView {
  return baseItem({
    source: "drill",
    itemKey: "ai-engineer:ai-rag-retrieval-quality",
    profileKey: "ai-engineer",
    profileDisplayName: "AI Engineer",
    competencyKey: "ai.retrieval-search",
    competencyDisplayName: "Retrieval and search",
    title: drillSuffix,
    description: "Rated Needs more practice.",
    dueAt: "2026-12-20T06:00:00Z",
    drillId: "ai-rag-retrieval-quality",
    ...overrides,
  });
}

function drillProgressRow(overrides: Record<string, unknown> = {}) {
  return {
    profileKey: "ai-engineer",
    drillId: "ai-rag-retrieval-quality",
    competencyKey: "ai.retrieval-search",
    rating: "needs-practice",
    updatedAt: "2026-12-20T00:00:00Z",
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

  it("shows rationale lines after a wrong quiz check", async () => {
    apiFetchMock.mockResolvedValueOnce({
      questionId: "q1",
      selectedOptionIndex: 0,
      correctOptionIndex: 1,
      correct: false,
      explanation: "Repeats must be safe.",
      selectedOptionExplanation: "Retrying twice can still apply duplicates.",
      correctOptionExplanation: "Idempotency makes repeats safe.",
    });
    render(<ReviewRecallCard item={quizItem()} ariaSuffix="Lesson A q1" />);
    openQuiz();
    fireEvent.click(screen.getByRole("radio", { name: "Retry twice" }));
    fireEvent.click(screen.getByRole("button", { name: "Check answer Lesson A q1" }));

    const selectedLine = await screen.findByText(
      "Why your answer is not right: Retrying twice can still apply duplicates.",
    );
    const correctLine = screen.getByText(
      "Why the correct answer is right: Idempotency makes repeats safe.",
    );
    const correctAnswer = screen.getByText("Correct answer: Make it idempotent");
    const explanation = screen.getByText("Repeats must be safe.");
    expect(correctAnswer.compareDocumentPosition(selectedLine) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(selectedLine.compareDocumentPosition(correctLine) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(correctLine.compareDocumentPosition(explanation) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Try again Lesson A q1" }));
    apiFetchMock.mockResolvedValueOnce({
      questionId: "q1",
      selectedOptionIndex: 0,
      correctOptionIndex: 1,
      correct: false,
      explanation: "Repeats must be safe.",
    });
    fireEvent.click(screen.getByRole("radio", { name: "Retry twice" }));
    fireEvent.click(screen.getByRole("button", { name: "Check answer Lesson A q1" }));

    expect(await screen.findByText("Incorrect")).toBeTruthy();
    expect(screen.getByText("Correct answer: Make it idempotent")).toBeTruthy();
    expect(screen.getByText("Repeats must be safe.")).toBeTruthy();
    expect(screen.queryByText(/Why your answer is not right/)).toBeNull();
    expect(screen.queryByText(/Why the correct answer is right/)).toBeNull();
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

describe("ReviewRecallCard Prep Bank recall", () => {
  it("loads saved progress lazily on expansion and shows saved state with pressed controls", async () => {
    const pending = deferred<unknown>();
    apiFetchMock.mockReturnValueOnce(pending.promise);
    render(<ReviewRecallCard item={prepBankItem()} ariaSuffix={prepSuffix} />);
    expect(apiFetchMock).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole("button", { name: `Practice question ${prepSuffix}` }));

    expect(apiFetchMock).toHaveBeenCalledTimes(1);
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/prep-bank-progress");
    expect(screen.getByText("Loading saved practice progress.").getAttribute("role")).toBe(
      "status",
    );
    expect(
      (screen.getByRole("button", { name: `Needs practice ${prepSuffix}` }) as HTMLButtonElement)
        .disabled,
    ).toBe(true);
    expect(
      (screen.getByRole("button", { name: `Got it ${prepSuffix}` }) as HTMLButtonElement).disabled,
    ).toBe(true);
    expect(
      (screen.getByRole("button", { name: `Save question ${prepSuffix}` }) as HTMLButtonElement)
        .disabled,
    ).toBe(true);
    expect(screen.queryByText("Use retries safely.")).toBeNull();

    pending.resolve([progressRow()]);

    expect(await screen.findByText("Saved state: Needs review")).toBeTruthy();
    expect(
      screen.getByRole("button", { name: `Needs practice ${prepSuffix}` }).getAttribute("aria-pressed"),
    ).toBe("true");
    expect(
      screen.getByRole("button", { name: `Got it ${prepSuffix}` }).getAttribute("aria-pressed"),
    ).toBe("false");
    const saved = screen.getByRole("button", { name: `Saved ${prepSuffix}` });
    expect(saved.textContent).toBe("Saved");
    expect(saved.getAttribute("aria-pressed")).toBe("true");
    expect(screen.queryByText("Use retries safely.")).toBeNull();
  });

  it("reveals and hides the model answer, rubric signal and source", async () => {
    apiFetchMock.mockResolvedValueOnce([progressRow()]);
    render(<ReviewRecallCard item={prepBankItem()} ariaSuffix={prepSuffix} />);
    fireEvent.click(screen.getByRole("button", { name: `Practice question ${prepSuffix}` }));
    expect(await screen.findByText("Saved state: Needs review")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: `Reveal model answer ${prepSuffix}` }));

    expect(screen.getByRole("region", { name: "Model answer" })).toBeTruthy();
    expect(screen.getByRole("heading", { level: 3, name: "Model answer" })).toBeTruthy();
    expect(screen.getByRole("heading", { level: 3, name: "Rubric signal" })).toBeTruthy();
    expect(screen.getByRole("heading", { level: 3, name: "Source" })).toBeTruthy();
    expect(screen.queryByRole("heading", { level: 4 })).toBeNull();
    expect(screen.getByText("Use retries safely.")).toBeTruthy();
    expect(screen.getByRole("region", { name: "Rubric signal" })).toBeTruthy();
    expect(screen.getByText("Mentions idempotency.")).toBeTruthy();
    expect(screen.getByRole("region", { name: "Source" })).toBeTruthy();
    const link = screen.getByRole("link", { name: /RFC 9110/ });
    expect(link.getAttribute("href")).toBe("https://www.rfc-editor.org/rfc/rfc9110");
    expect(link.getAttribute("target")).toBe("_blank");
    expect(link.getAttribute("rel")).toBe("noopener noreferrer");
    expect(link.textContent).toContain("(opens in a new tab)");
    expect(screen.getByText("IETF")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: `Hide model answer ${prepSuffix}` }));

    expect(screen.queryByText("Use retries safely.")).toBeNull();
    expect(screen.queryByRole("region", { name: "Model answer" })).toBeNull();
    expect(screen.getByRole("button", { name: `Reveal model answer ${prepSuffix}` })).toBeTruthy();
  });

  it("clears an active rating to null, preserves draft and saved, and refreshes the queue", async () => {
    const onItemChanged = vi.fn();
    const onAnnounce = vi.fn();
    apiFetchMock
      .mockResolvedValueOnce([progressRow()])
      .mockResolvedValueOnce(
        progressRow({ rating: null, updatedAt: "2026-12-21T01:00:00Z" }),
      );
    render(
      <ReviewRecallCard
        item={prepBankItem()}
        ariaSuffix={prepSuffix}
        onItemChanged={onItemChanged}
        onAnnounce={onAnnounce}
      />,
    );
    fireEvent.click(screen.getByRole("button", { name: `Practice question ${prepSuffix}` }));
    expect(await screen.findByText("Saved state: Needs review")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: `Needs practice ${prepSuffix}` }));

    expect(await screen.findByText("Saved state: Not practiced")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith(prepPutPath, {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ rating: null, answerDraft: "my draft", saved: true }),
    });
    expect(
      screen.getByRole("button", { name: `Needs practice ${prepSuffix}` }).getAttribute("aria-pressed"),
    ).toBe("false");
    expect(onItemChanged).toHaveBeenCalledTimes(1);
    expect(onAnnounce).toHaveBeenCalledWith("Rating cleared. Removed from today's review.");
  });

  it("rates got it while preserving draft and saved and refreshes the queue", async () => {
    const onItemChanged = vi.fn();
    const onAnnounce = vi.fn();
    apiFetchMock
      .mockResolvedValueOnce([progressRow()])
      .mockResolvedValueOnce(
        progressRow({ rating: "got-it", updatedAt: "2026-12-21T01:00:00Z" }),
      );
    render(
      <ReviewRecallCard
        item={prepBankItem()}
        ariaSuffix={prepSuffix}
        onItemChanged={onItemChanged}
        onAnnounce={onAnnounce}
      />,
    );
    fireEvent.click(screen.getByRole("button", { name: `Practice question ${prepSuffix}` }));
    expect(await screen.findByText("Saved state: Needs review")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: `Got it ${prepSuffix}` }));

    expect(await screen.findByText("Saved state: Strong")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith(prepPutPath, {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ rating: "got-it", answerDraft: "my draft", saved: true }),
    });
    expect(
      screen.getByRole("button", { name: `Got it ${prepSuffix}` }).getAttribute("aria-pressed"),
    ).toBe("true");
    expect(onItemChanged).toHaveBeenCalledTimes(1);
    expect(onAnnounce).toHaveBeenCalledWith(
      "Saved rating: Got it. Removed from today's review.",
    );
  });

  it("toggles the bookmark without refreshing the queue", async () => {
    const onItemChanged = vi.fn();
    apiFetchMock
      .mockResolvedValueOnce([progressRow()])
      .mockResolvedValueOnce(
        progressRow({ saved: false, updatedAt: "2026-12-21T01:00:00Z" }),
      )
      .mockResolvedValueOnce(
        progressRow({ saved: true, updatedAt: "2026-12-21T02:00:00Z" }),
      );
    render(
      <ReviewRecallCard
        item={prepBankItem()}
        ariaSuffix={prepSuffix}
        onItemChanged={onItemChanged}
      />,
    );
    fireEvent.click(screen.getByRole("button", { name: `Practice question ${prepSuffix}` }));
    expect(await screen.findByText("Saved state: Needs review")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: `Saved ${prepSuffix}` }));

    expect(
      await screen.findByRole("button", { name: `Save question ${prepSuffix}` }),
    ).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith(prepPutPath, {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ rating: "needs-practice", answerDraft: "my draft", saved: false }),
    });
    expect(
      screen
        .getByRole("button", { name: `Save question ${prepSuffix}` })
        .getAttribute("aria-pressed"),
    ).toBe("false");

    fireEvent.click(screen.getByRole("button", { name: `Save question ${prepSuffix}` }));

    expect(await screen.findByRole("button", { name: `Saved ${prepSuffix}` })).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith(prepPutPath, {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ rating: "needs-practice", answerDraft: "my draft", saved: true }),
    });
    expect(onItemChanged).not.toHaveBeenCalled();
  });

  it("saves an unsaved question without refreshing the queue", async () => {
    const onItemChanged = vi.fn();
    apiFetchMock
      .mockResolvedValueOnce([
        progressRow({ rating: null, answerDraft: null, saved: false }),
      ])
      .mockResolvedValueOnce(
        progressRow({ rating: null, answerDraft: null, saved: true, updatedAt: "2026-12-21T01:00:00Z" }),
      );
    render(
      <ReviewRecallCard
        item={prepBankItem()}
        ariaSuffix={prepSuffix}
        onItemChanged={onItemChanged}
      />,
    );
    fireEvent.click(screen.getByRole("button", { name: `Practice question ${prepSuffix}` }));
    expect(await screen.findByText("Saved state: Not practiced")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: `Save question ${prepSuffix}` }));

    expect(await screen.findByRole("button", { name: `Saved ${prepSuffix}` })).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith(prepPutPath, {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ rating: null, answerDraft: null, saved: true }),
    });
    expect(
      screen.getByRole("button", { name: `Saved ${prepSuffix}` }).getAttribute("aria-pressed"),
    ).toBe("true");
    expect(onItemChanged).not.toHaveBeenCalled();
  });

  it("keeps prior state and shows a scoped alert when rating or bookmark saves fail", async () => {
    const onItemChanged = vi.fn();
    apiFetchMock
      .mockResolvedValueOnce([progressRow()])
      .mockRejectedValueOnce(new Error("offline"))
      .mockRejectedValueOnce(new Error("offline"));
    render(
      <ReviewRecallCard
        item={prepBankItem()}
        ariaSuffix={prepSuffix}
        onItemChanged={onItemChanged}
      />,
    );
    fireEvent.click(screen.getByRole("button", { name: `Practice question ${prepSuffix}` }));
    expect(await screen.findByText("Saved state: Needs review")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: `Got it ${prepSuffix}` }));

    expect(await screen.findByText("Couldn't save your rating. Try again.")).toBeTruthy();
    expect(screen.getByText("Saved state: Needs review")).toBeTruthy();
    expect(
      screen.getByRole("button", { name: `Needs practice ${prepSuffix}` }).getAttribute("aria-pressed"),
    ).toBe("true");
    expect(
      screen.getByRole("button", { name: `Got it ${prepSuffix}` }).getAttribute("aria-pressed"),
    ).toBe("false");
    expect(onItemChanged).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole("button", { name: `Saved ${prepSuffix}` }));

    expect(await screen.findByText("Couldn't update saved questions. Try again.")).toBeTruthy();
    expect(
      screen.getByRole("button", { name: `Saved ${prepSuffix}` }).getAttribute("aria-pressed"),
    ).toBe("true");
    expect(onItemChanged).not.toHaveBeenCalled();
  });

  it("shows a load error with retry and disables controls until progress loads", async () => {
    apiFetchMock
      .mockRejectedValueOnce(new Error("offline"))
      .mockResolvedValueOnce([progressRow()]);
    render(<ReviewRecallCard item={prepBankItem()} ariaSuffix={prepSuffix} />);
    fireEvent.click(screen.getByRole("button", { name: `Practice question ${prepSuffix}` }));

    expect(await screen.findByRole("alert")).toBeTruthy();
    expect(screen.getByText("Couldn't load saved practice progress. Try again.")).toBeTruthy();
    expect(
      (screen.getByRole("button", { name: `Needs practice ${prepSuffix}` }) as HTMLButtonElement)
        .disabled,
    ).toBe(true);
    expect(
      (screen.getByRole("button", { name: `Save question ${prepSuffix}` }) as HTMLButtonElement)
        .disabled,
    ).toBe(true);

    fireEvent.click(
      screen.getByRole("button", { name: `Retry saved practice progress ${prepSuffix}` }),
    );

    expect(await screen.findByText("Saved state: Needs review")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledTimes(2);
    expect(
      (screen.getByRole("button", { name: `Needs practice ${prepSuffix}` }) as HTMLButtonElement)
        .disabled,
    ).toBe(false);
  });

  it("renders no toggle for missing or invalid Prep Bank content and ids", () => {
    const cases: ReviewItemView[] = [
      prepBankItem({ prepBankContent: null }),
      prepBankItem({
        prepBankContent: {
          modelAnswer: " ",
          rubricSignal: "Mentions idempotency.",
          source: { title: "RFC 9110", publisher: "IETF", url: "https://example.test" },
        },
      }),
      prepBankItem({
        prepBankContent: {
          modelAnswer: "Use retries safely.",
          rubricSignal: "Mentions idempotency.",
          source: { title: "RFC 9110", publisher: "IETF", url: " " },
        },
      }),
      prepBankItem({ profileKey: " " }),
      prepBankItem({ itemKey: "" }),
    ];

    for (const item of cases) {
      const { container, unmount } = render(<ReviewRecallCard item={item} ariaSuffix={prepSuffix} />);
      expect(screen.queryByRole("button")).toBeNull();
      expect(container.textContent).toBe("");
      unmount();
    }
  });
});

describe("ReviewRecallCard Interview Drill recall", () => {
  it("keeps prompt, key points and outline hidden and loads progress lazily on expansion", async () => {
    const pending = deferred<unknown>();
    apiFetchMock.mockReturnValueOnce(pending.promise);
    render(<ReviewRecallCard item={drillItem()} ariaSuffix={drillSuffix} />);
    expect(apiFetchMock).not.toHaveBeenCalled();
    expect(screen.queryByText(ragDrill.prompt)).toBeNull();
    expect(screen.queryByText(ragDrill.keyPoints[0])).toBeNull();
    expect(screen.queryByRole("region", { name: "Model outline" })).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: `Practice question ${drillSuffix}` }));

    expect(apiFetchMock).toHaveBeenCalledTimes(1);
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/interview-drill-progress");
    expect(screen.getByText(ragDrill.prompt)).toBeTruthy();
    expect(screen.getByRole("button", { name: `Reveal key points ${drillSuffix}` })).toBeTruthy();
    expect(screen.getByText("Loading saved drill progress.").getAttribute("role")).toBe("status");
    expect(
      (
        screen.getByRole("button", {
          name: `Needs more practice ${drillSuffix}`,
        }) as HTMLButtonElement
      ).disabled,
    ).toBe(true);
    expect(
      (screen.getByRole("button", { name: `Solid ${drillSuffix}` }) as HTMLButtonElement).disabled,
    ).toBe(true);
    expect(
      (screen.getByRole("button", { name: `Strong ${drillSuffix}` }) as HTMLButtonElement).disabled,
    ).toBe(true);
    expect(screen.queryByText(ragDrill.keyPoints[0])).toBeNull();

    pending.resolve([drillProgressRow()]);

    expect(await screen.findByText("Saved rating: Needs more practice")).toBeTruthy();
    expect(
      screen
        .getByRole("button", { name: `Needs more practice ${drillSuffix}` })
        .getAttribute("aria-pressed"),
    ).toBe("true");
    expect(
      (screen.getByRole("button", { name: `Solid ${drillSuffix}` }) as HTMLButtonElement).disabled,
    ).toBe(false);
  });

  it("reveals key points then model outline and hides both when key points are hidden", async () => {
    apiFetchMock.mockResolvedValueOnce([drillProgressRow()]);
    render(<ReviewRecallCard item={drillItem()} ariaSuffix={drillSuffix} />);
    fireEvent.click(screen.getByRole("button", { name: `Practice question ${drillSuffix}` }));
    expect(await screen.findByText("Saved rating: Needs more practice")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: `Reveal key points ${drillSuffix}` }));

    expect(screen.getByRole("region", { name: "Key points" })).toBeTruthy();
    expect(screen.getByText(ragDrill.keyPoints[0])).toBeTruthy();
    expect(screen.queryByRole("region", { name: "Model outline" })).toBeNull();
    const revealOutline = screen.getByRole("button", {
      name: `Reveal model outline ${drillSuffix}`,
    });
    expect(revealOutline.getAttribute("aria-expanded")).toBe("false");

    fireEvent.click(revealOutline);

    const outline = screen.getByRole("region", { name: "Model outline" });
    expect(screen.getByRole("heading", { level: 3, name: "Key points" })).toBeTruthy();
    expect(screen.getByRole("heading", { level: 3, name: "Model outline" })).toBeTruthy();
    expect(screen.queryByRole("heading", { level: 4 })).toBeNull();
    expect(outline.textContent).toContain("RAG means retrieval-augmented generation");
    expect(outline.textContent).toContain(`Follow-up: ${ragDrill.followUp}`);
    expect(screen.getByRole("button", { name: `Hide model outline ${drillSuffix}` })).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: `Hide key points ${drillSuffix}` }));

    expect(screen.queryByRole("region", { name: "Key points" })).toBeNull();
    expect(screen.queryByRole("region", { name: "Model outline" })).toBeNull();
    expect(screen.queryByText(ragDrill.keyPoints[0])).toBeNull();
    expect(screen.queryByRole("button", { name: /model outline/ })).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: `Reveal key points ${drillSuffix}` }));

    expect(screen.getByRole("region", { name: "Key points" })).toBeTruthy();
    const reopened = screen.getByRole("button", { name: `Reveal model outline ${drillSuffix}` });
    expect(reopened.getAttribute("aria-expanded")).toBe("false");
    expect(screen.queryByRole("region", { name: "Model outline" })).toBeNull();
  });

  it("rates solid and refreshes the queue", async () => {
    const onItemChanged = vi.fn();
    const onAnnounce = vi.fn();
    apiFetchMock
      .mockResolvedValueOnce([drillProgressRow()])
      .mockResolvedValueOnce(
        drillProgressRow({ rating: "solid", updatedAt: "2026-12-21T01:00:00Z" }),
      );
    render(
      <ReviewRecallCard
        item={drillItem()}
        ariaSuffix={drillSuffix}
        onItemChanged={onItemChanged}
        onAnnounce={onAnnounce}
      />,
    );
    fireEvent.click(screen.getByRole("button", { name: `Practice question ${drillSuffix}` }));
    expect(await screen.findByText("Saved rating: Needs more practice")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: `Solid ${drillSuffix}` }));

    expect(await screen.findByText("Saved rating: Solid")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith(drillPutPath, {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ rating: "solid" }),
    });
    expect(
      screen.getByRole("button", { name: `Solid ${drillSuffix}` }).getAttribute("aria-pressed"),
    ).toBe("true");
    expect(onItemChanged).toHaveBeenCalledTimes(1);
    expect(onAnnounce).toHaveBeenCalledWith(
      "Saved rating: Solid. Removed from today's review.",
    );
  });

  it("re-rates needs more practice without refreshing the queue", async () => {
    const onItemChanged = vi.fn();
    const onAnnounce = vi.fn();
    apiFetchMock
      .mockResolvedValueOnce([drillProgressRow()])
      .mockResolvedValueOnce(
        drillProgressRow({ rating: "needs-practice", updatedAt: "2026-12-21T01:00:00Z" }),
      );
    render(
      <ReviewRecallCard
        item={drillItem()}
        ariaSuffix={drillSuffix}
        onItemChanged={onItemChanged}
        onAnnounce={onAnnounce}
      />,
    );
    fireEvent.click(screen.getByRole("button", { name: `Practice question ${drillSuffix}` }));
    expect(await screen.findByText("Saved rating: Needs more practice")).toBeTruthy();

    fireEvent.click(
      screen.getByRole("button", { name: `Needs more practice ${drillSuffix}` }),
    );

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith(drillPutPath, {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ rating: "needs-practice" }),
      }),
    );
    await Promise.resolve();
    expect(screen.getByText("Saved rating: Needs more practice")).toBeTruthy();
    expect(
      screen
        .getByRole("button", { name: `Needs more practice ${drillSuffix}` })
        .getAttribute("aria-pressed"),
    ).toBe("true");
    expect(onItemChanged).not.toHaveBeenCalled();
    expect(onAnnounce).toHaveBeenCalledWith("Saved rating: Needs practice.");
  });

  it("keeps prior state and shows an alert when rating fails", async () => {
    const onItemChanged = vi.fn();
    apiFetchMock
      .mockResolvedValueOnce([drillProgressRow()])
      .mockRejectedValueOnce(new Error("offline"));
    render(
      <ReviewRecallCard
        item={drillItem()}
        ariaSuffix={drillSuffix}
        onItemChanged={onItemChanged}
      />,
    );
    fireEvent.click(screen.getByRole("button", { name: `Practice question ${drillSuffix}` }));
    expect(await screen.findByText("Saved rating: Needs more practice")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: `Solid ${drillSuffix}` }));

    expect(await screen.findByText("Couldn't save your rating. Try again.")).toBeTruthy();
    expect(screen.getByText("Saved rating: Needs more practice")).toBeTruthy();
    expect(
      screen
        .getByRole("button", { name: `Needs more practice ${drillSuffix}` })
        .getAttribute("aria-pressed"),
    ).toBe("true");
    expect(
      screen.getByRole("button", { name: `Solid ${drillSuffix}` }).getAttribute("aria-pressed"),
    ).toBe("false");
    expect(onItemChanged).not.toHaveBeenCalled();
  });

  it("shows a progress load error with retry and disables ratings until ready", async () => {
    apiFetchMock
      .mockRejectedValueOnce(new Error("offline"))
      .mockResolvedValueOnce([drillProgressRow()]);
    render(<ReviewRecallCard item={drillItem()} ariaSuffix={drillSuffix} />);
    fireEvent.click(screen.getByRole("button", { name: `Practice question ${drillSuffix}` }));

    expect(await screen.findByRole("alert")).toBeTruthy();
    expect(screen.getByText("Couldn't load saved drill progress. Try again.")).toBeTruthy();
    expect(
      (screen.getByRole("button", { name: `Solid ${drillSuffix}` }) as HTMLButtonElement).disabled,
    ).toBe(true);

    fireEvent.click(screen.getByRole("button", { name: `Retry saved drill progress ${drillSuffix}` }));

    expect(await screen.findByText("Saved rating: Needs more practice")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledTimes(2);
    expect(
      (screen.getByRole("button", { name: `Solid ${drillSuffix}` }) as HTMLButtonElement).disabled,
    ).toBe(false);
  });

  it("renders nothing for unknown drills or missing ids", () => {
    const cases: ReviewItemView[] = [
      drillItem({ drillId: "unknown-drill" }),
      drillItem({ profileKey: "missing-profile" }),
      drillItem({ profileKey: " " }),
      drillItem({ drillId: "" }),
    ];

    for (const item of cases) {
      const { container, unmount } = render(<ReviewRecallCard item={item} ariaSuffix={drillSuffix} />);
      expect(screen.queryByRole("button")).toBeNull();
      expect(container.textContent).toBe("");
      unmount();
    }
  });
});

function explainBackItem(overrides: Partial<ReviewItemView> = {}): ReviewItemView {
  return baseItem({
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
      keyPoints: ["Stores results", "Cuts latency", "Needs invalidation"],
      modelAnswer: "Caching keeps results.",
    },
    ...overrides,
  });
}

describe("ReviewRecallCard explain-back recall", () => {
  it("opens from Practice question and reveals key points and model answer without writes", () => {
    render(<ReviewRecallCard item={explainBackItem()} ariaSuffix="Lesson A e1" />);

    const practice = screen.getByRole("button", { name: "Practice question Lesson A e1" });
    expect(practice.textContent).toBe("Practice question");
    expect(practice.getAttribute("aria-expanded")).toBe("false");
    expect(screen.queryByText("Explain caching")).toBeNull();

    fireEvent.click(practice);

    expect(screen.getByRole("button", { name: "Hide practice Lesson A e1" }).textContent).toBe(
      "Hide practice",
    );
    expect(screen.getByText("Explain caching")).toBeTruthy();
    const reveal = screen.getByRole("button", { name: "Reveal key points Lesson A e1" });
    expect(reveal.textContent).toBe("Reveal key points");
    expect(reveal.getAttribute("aria-expanded")).toBe("false");
    expect(screen.queryByText("Stores results")).toBeNull();
    expect(screen.queryByText("Caching keeps results.")).toBeNull();

    fireEvent.click(reveal);

    const hide = screen.getByRole("button", { name: "Hide key points Lesson A e1" });
    expect(hide.textContent).toBe("Hide key points");
    expect(hide.getAttribute("aria-expanded")).toBe("true");
    const keyPoints = screen.getByRole("region", { name: "Key points" });
    expect(keyPoints.textContent).toContain("Stores results");
    expect(keyPoints.textContent).toContain("Cuts latency");
    expect(keyPoints.textContent).toContain("Needs invalidation");
    const modelAnswer = screen.getByRole("region", { name: "Model answer" });
    expect(modelAnswer.textContent).toContain("Caching keeps results.");

    fireEvent.click(hide);

    expect(screen.queryByRole("region", { name: "Key points" })).toBeNull();
    expect(screen.queryByRole("region", { name: "Model answer" })).toBeNull();
    expect(screen.queryByText("Caching keeps results.")).toBeNull();
    expect(screen.getByRole("button", { name: "Reveal key points Lesson A e1" })).toBeTruthy();
    expect(apiFetchMock).not.toHaveBeenCalled();
  });

  it("drops blank key points and shows only the first five", () => {
    render(
      <ReviewRecallCard
        item={explainBackItem({
          explainBackContent: {
            prompt: "Explain caching",
            keyPoints: [
              "",
              " ",
              "Point 1",
              "Point 2",
              "Point 3",
              "Point 4",
              "Point 5",
              "Point 6",
            ],
            modelAnswer: "Caching keeps results.",
          },
        })}
        ariaSuffix="Lesson A e1"
      />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Practice question Lesson A e1" }));
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points Lesson A e1" }));

    const keyPoints = screen.getByRole("region", { name: "Key points" });
    expect(keyPoints.textContent).toContain("Point 1");
    expect(keyPoints.textContent).toContain("Point 5");
    expect(keyPoints.textContent).not.toContain("Point 6");
    expect(screen.queryByText("Point 6")).toBeNull();
  });

  it("renders nothing for invalid or missing content and ids", () => {
    const cases: ReviewItemView[] = [
      explainBackItem({
        explainBackContent: {
          prompt: "Explain caching",
          keyPoints: ["Only one", " "],
          modelAnswer: "Caching keeps results.",
        },
      }),
      explainBackItem({
        explainBackContent: {
          prompt: " ",
          keyPoints: ["A", "B"],
          modelAnswer: "Caching keeps results.",
        },
      }),
      explainBackItem({
        explainBackContent: {
          prompt: "Explain caching",
          keyPoints: ["A", "B"],
          modelAnswer: "   ",
        },
      }),
      explainBackItem({
        explainBackContent: {
          prompt: "Explain caching",
          keyPoints: "nope" as unknown as string[],
          modelAnswer: "Caching keeps results.",
        },
      }),
      explainBackItem({ explainBackContent: null }),
      explainBackItem({ studyLessonId: null }),
      explainBackItem({ studyLessonId: "  " }),
      explainBackItem({ explainBackPromptId: "   " }),
      explainBackItem({ explainBackPromptId: undefined }),
    ];

    for (const item of cases) {
      const { container, unmount } = render(
        <ReviewRecallCard item={item} ariaSuffix="Lesson A e1" />,
      );
      expect(container.textContent).toBe("");
      expect(screen.queryByRole("button")).toBeNull();
      unmount();
    }
    expect(apiFetchMock).not.toHaveBeenCalled();
  });

  it("renders inline code for backtick question text and strips backticks from recall aria labels", async () => {
    apiFetchMock.mockResolvedValue([]);
    const title = "Explain `async` all the way.";

    const explain = explainBackItem({
      title,
      explainBackContent: {
        prompt: "What does `async` mean?",
        keyPoints: ["Uses `await`", "Returns `Task`"],
        modelAnswer: "It uses `async`.",
      },
    });
    const explainView = render(<ReviewRecallCard item={explain} ariaSuffix="Lesson A e1" />);
    fireEvent.click(screen.getByRole("button", { name: "Practice question Lesson A e1" }));
    const explainRegion = screen.getByRole("region", {
      name: "Recall practice for Explain async all the way.",
    });
    expect(explainRegion.querySelector("code")?.textContent).toBe("async");
    expect(explainRegion.textContent).not.toContain("`");
    explainView.unmount();

    const quiz = quizItem({
      title,
      quizQuestion: {
        prompt: "Use `async`?",
        options: ["Use `await`", "Ignore it"],
      },
    });
    const quizView = render(<ReviewRecallCard item={quiz} ariaSuffix="Lesson A q1" />);
    fireEvent.click(screen.getByRole("button", { name: "Practice question Lesson A q1" }));
    const quizRegion = screen.getByRole("region", {
      name: "Recall practice for Explain async all the way.",
    });
    expect([...quizRegion.querySelectorAll("code")].map((node) => node.textContent)).toEqual([
      "async",
      "await",
    ]);
    expect(quizRegion.textContent).not.toContain("`");
    quizView.unmount();

    const prep = prepBankItem({
      title,
      prepBankContent: {
        modelAnswer: "Use retries safely.",
        rubricSignal: "Mention `idempotency`.",
        source: {
          title: "RFC 9110",
          publisher: "IETF",
          url: "https://www.rfc-editor.org/rfc/rfc9110",
        },
      },
    });
    const prepView = render(<ReviewRecallCard item={prep} ariaSuffix={prepSuffix} />);
    fireEvent.click(screen.getByRole("button", { name: `Practice question ${prepSuffix}` }));
    const prepRegion = screen.getByRole("region", {
      name: "Recall practice for Explain async all the way.",
    });
    fireEvent.click(screen.getByRole("button", { name: `Reveal model answer ${prepSuffix}` }));
    expect(prepRegion.querySelector("code")?.textContent).toBe("idempotency");
    expect(prepRegion.textContent).not.toContain("`");
    prepView.unmount();

    const drill = drillItem({ title });
    const drillView = render(<ReviewRecallCard item={drill} ariaSuffix={drillSuffix} />);
    fireEvent.click(screen.getByRole("button", { name: `Practice question ${drillSuffix}` }));
    expect(
      screen.getByRole("region", { name: "Recall practice for Explain async all the way." }),
    ).toBeTruthy();
    expect(screen.queryByRole("region", { name: /`/ })).toBeNull();
    drillView.unmount();
  });
});
