// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { drillsForProfile } from "@/lib/drills/interview-drills";
import type { PlanPrepBankQuestion } from "@/lib/review/plan-prep-bank";
import type { ReviewItemView } from "@/lib/review/types";

import { ReviewRecallCard, reviewRecallAvailable } from "./review-recall-card";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

const completePath = "/api/v1/review/complete";
const nextReviewAt = "2026-12-23T16:00:00Z";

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
    studyWorkspaceId: "ws-1",
    studyLessonId: "lesson-1",
    quizQuestionId: "q1",
    quizQuestion: { prompt: "Which is safe?", options: ["Retry twice", "Make it idempotent"] },
    ...overrides,
  });
}

const prepItemKey = "dotnet-backend-engineer:dotnet.async-concurrency:junior:1";
const prepTitle = "Explain async all the way.";
const prepPutPath =
  "/api/v1/prep-bank-progress/dotnet-backend-engineer/dotnet-backend-engineer%3Adotnet.async-concurrency%3Ajunior%3A1";

function prepBankItem(overrides: Partial<ReviewItemView> = {}): ReviewItemView {
  return baseItem({
    source: "prep_bank",
    itemKey: prepItemKey,
    title: prepTitle,
    description: "Rated Needs practice.",
    prepBankContent: {
      modelAnswer: "Use retries safely.",
      rubricSignal: "Mentions idempotency.",
      source: { title: "RFC 9110", publisher: "IETF", url: "https://www.rfc-editor.org/rfc/rfc9110" },
    },
    ...overrides,
  });
}

function prepProgressRow(overrides: Record<string, unknown> = {}) {
  return {
    profileKey: "dotnet-backend-engineer",
    questionId: prepItemKey,
    rating: "needs-practice",
    answerDraft: "my draft",
    saved: false,
    updatedAt: "2026-12-20T00:00:00Z",
    ...overrides,
  };
}

const drillTitle = "A confidently wrong RAG answer";
const ragDrill = drillsForProfile("ai-engineer").find(
  (drill) => drill.id === "ai-rag-retrieval-quality",
)!;

function drillItem(overrides: Partial<ReviewItemView> = {}): ReviewItemView {
  return baseItem({
    source: "drill",
    itemKey: "ai-engineer:ai-rag-retrieval-quality",
    profileKey: "ai-engineer",
    competencyKey: "ai.retrieval-search",
    title: drillTitle,
    description: "Rated Needs practice.",
    drillId: "ai-rag-retrieval-quality",
    ...overrides,
  });
}

function glossaryItem(overrides: Partial<ReviewItemView> = {}): ReviewItemView {
  return baseItem({
    source: "glossary",
    itemKey: "idempotency",
    profileKey: null,
    competencyKey: null,
    title: "Idempotency",
    description: "Rated Needs practice.",
    glossaryContent: { definition: "Repeating it has the same effect.", example: "PUT /orders/1" },
    ...overrides,
  });
}

function explainBackItem(overrides: Partial<ReviewItemView> = {}): ReviewItemView {
  return baseItem({
    source: "explain_back",
    itemKey: "lesson-1:e1",
    title: "Lesson B",
    description: "Key points missed in your latest explanation.",
    studyWorkspaceId: "ws-1",
    studyLessonId: "lesson-1",
    explainBackPromptId: "e1",
    explainBackContent: {
      prompt: "Explain backpressure.",
      keyPoints: ["Bounded queue", "Slow the producer"],
      modelAnswer: "Backpressure slows producers.",
    },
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

type Handler = (init?: RequestInit) => unknown;

/** Routes apiFetch by path; unknown paths reject so a stray call fails the test. */
function routeApi(routes: Record<string, Handler>) {
  apiFetchMock.mockImplementation(async (path: string, init?: RequestInit) => {
    const handler = routes[path];
    if (!handler) throw new Error(`Unexpected request ${path}`);
    return handler(init) as never;
  });
}

function completionCalls() {
  return apiFetchMock.mock.calls
    .filter(([path]) => path === completePath)
    .map(([, init]) => JSON.parse(String((init as RequestInit).body)));
}

beforeEach(() => {
  apiFetchMock.mockReset();
});

afterEach(cleanup);

describe("reviewRecallAvailable", () => {
  it("accepts each recall source with valid content and rejects the rest", () => {
    expect(reviewRecallAvailable(quizItem())).toBe(true);
    expect(reviewRecallAvailable(prepBankItem())).toBe(true);
    expect(reviewRecallAvailable(drillItem())).toBe(true);
    expect(reviewRecallAvailable(glossaryItem())).toBe(true);
    expect(reviewRecallAvailable(explainBackItem())).toBe(true);
    // A Learning Plan item recalls a drill of its competency.
    expect(reviewRecallAvailable(baseItem())).toBe(true);

    expect(reviewRecallAvailable(baseItem({ competencyKey: "dotnet.unknown-competency" }))).toBe(false);
    expect(reviewRecallAvailable(baseItem({ profileKey: null }))).toBe(false);
    expect(reviewRecallAvailable(quizItem({ quizQuestion: null }))).toBe(false);
    expect(reviewRecallAvailable(prepBankItem({ prepBankContent: null }))).toBe(false);
    expect(reviewRecallAvailable(drillItem({ drillId: "missing" }))).toBe(false);
    expect(
      reviewRecallAvailable(glossaryItem({ glossaryContent: { definition: " ", example: null } })),
    ).toBe(false);
    expect(
      reviewRecallAvailable(
        explainBackItem({
          explainBackContent: { prompt: "p", keyPoints: ["only one"], modelAnswer: "m" },
        }),
      ),
    ).toBe(false);
    expect(reviewRecallAvailable(baseItem({ source: "coding_attempt" }))).toBe(false);
  });

  it("renders nothing for an item without in-place recall", () => {
    const { container } = render(
      <ReviewRecallCard item={baseItem({ source: "coding_attempt" })} ariaSuffix="x" />,
    );
    expect(container.innerHTML).toBe("");
  });
});

describe("ReviewRecallCard drill recall", () => {
  function setup(onReviewed = vi.fn(), onAnnounce = vi.fn()) {
    routeApi({
      "/api/v1/interview-drill-progress": () => [
        {
          profileKey: "ai-engineer",
          drillId: "ai-rag-retrieval-quality",
          rating: "needs-practice",
          updatedAt: "2026-12-20T00:00:00Z",
        },
      ],
      [completePath]: () => ({
        source: "drill",
        itemKey: "ai-engineer:ai-rag-retrieval-quality",
        completedAt: "2026-12-20T10:00:00Z",
        nextReviewAt,
        step: 1,
      }),
    });
    render(
      <ReviewRecallCard
        item={drillItem()}
        ariaSuffix={drillTitle}
        onReviewed={onReviewed}
        onAnnounce={onAnnounce}
      />,
    );
    return { onReviewed, onAnnounce };
  }

  it("shows the prompt and an optional answer before reveal, with no rating or saved rating", async () => {
    setup();

    expect(screen.getByText(ragDrill.prompt)).toBeTruthy();
    expect(
      screen.getByText(
        "Answer from memory first, then compare with the key points. This answer isn't saved.",
      ),
    ).toBeTruthy();
    const reveal = screen.getByRole("button", { name: `Reveal key points ${drillTitle}` });
    expect(reveal.getAttribute("aria-expanded")).toBe("false");
    expect(screen.queryByRole("group", { name: `Rate your recall ${drillTitle}` })).toBeNull();
    expect(screen.queryByText(/Saved rating/)).toBeNull();
    expect(screen.queryByRole("button", { name: `Solid ${drillTitle}` })).toBeNull();
    expect(screen.queryByText(ragDrill.keyPoints[0])).toBeNull();

    const field = screen.getByLabelText("Your answer (optional)") as HTMLTextAreaElement;
    fireEvent.change(field, { target: { value: "My answer" } });
    expect(field.value).toBe("My answer");
    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/interview-drill-progress"),
    );
  });

  it("reveals key points, moves focus to the heading and then shows the saved rating and ratings", async () => {
    setup();
    await waitFor(() => expect(apiFetchMock).toHaveBeenCalled());

    fireEvent.click(screen.getByRole("button", { name: `Reveal key points ${drillTitle}` }));

    const heading = screen.getByRole("heading", { name: "Key points" });
    await waitFor(() => expect(document.activeElement).toBe(heading));
    expect(screen.getByText(ragDrill.keyPoints[0])).toBeTruthy();
    expect(await screen.findByText("Saved rating: Needs practice")).toBeTruthy();
    const group = screen.getByRole("group", { name: `Rate your recall ${drillTitle}` });
    expect(group.textContent).toContain("Needs practice");
    expect(group.textContent).not.toContain("Needs more practice");
    expect(group.textContent).toContain("Solid");
    expect(group.textContent).toContain("Strong");

    expect(screen.queryByRole("heading", { name: "Model outline" })).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: `Reveal model outline ${drillTitle}` }));
    expect(screen.getByRole("heading", { name: "Model outline" })).toBeTruthy();
  });

  it("turns key points into a checklist directly above the ratings that only suggests a rating", async () => {
    setup();
    fireEvent.click(screen.getByRole("button", { name: `Reveal key points ${drillTitle}` }));

    const checklist = screen.getByRole("group", { name: "Tick each point your answer covered" });
    const boxes = screen.getAllByRole("checkbox");
    expect(boxes).toHaveLength(ragDrill.keyPoints.length);
    const ratingGroup = screen.getByRole("group", { name: `Rate your recall ${drillTitle}` });
    expect(checklist.closest("section")?.nextElementSibling).toBe(ratingGroup);

    for (const box of boxes) fireEvent.click(box);
    expect(checklist.textContent).toContain(
      `You covered ${ragDrill.keyPoints.length} of ${ragDrill.keyPoints.length}. Suggested rating: Strong.`,
    );
    fireEvent.click(boxes[0]);
    expect(checklist.textContent).not.toContain("Suggested rating: Strong.");
    await act(async () => {});
    expect(completionCalls()).toHaveLength(0);
  });

  it("records the rating once, keeps focus on the chosen rating and reports the next review", async () => {
    const { onReviewed, onAnnounce } = setup();
    fireEvent.click(screen.getByRole("button", { name: `Reveal key points ${drillTitle}` }));
    const solid = screen.getByRole("button", { name: `Solid ${drillTitle}` });
    solid.focus();

    fireEvent.click(solid);

    await waitFor(() =>
      expect(screen.getByText("Saved rating: Solid. Next review on Dec 24, 2026.")).toBeTruthy(),
    );
    expect(completionCalls()).toEqual([
      { source: "drill", itemKey: "ai-engineer:ai-rag-retrieval-quality", rating: "solid" },
    ]);
    expect(document.activeElement).toBe(solid);
    expect(solid.getAttribute("aria-pressed")).toBe("true");
    expect(solid.getAttribute("aria-disabled")).toBe("true");
    expect((solid as HTMLButtonElement).disabled).toBe(false);
    expect(onReviewed).toHaveBeenCalledWith({
      message: "Saved rating: Solid. Next review on Dec 24, 2026.",
      nextReviewAt,
    });
    expect(onAnnounce).toHaveBeenCalledWith("Saved rating: Solid. Next review on Dec 24, 2026.");
    expect(screen.queryByText("Saved rating: Needs practice")).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: `Strong ${drillTitle}` }));
    await act(async () => {});
    expect(completionCalls()).toHaveLength(1);
  });

  it("shows an alert and lets the learner rate again when saving fails", async () => {
    const pending = deferred<unknown>();
    routeApi({
      "/api/v1/interview-drill-progress": () => [],
      [completePath]: () => pending.promise,
    });
    const onReviewed = vi.fn();
    render(<ReviewRecallCard item={drillItem()} ariaSuffix={drillTitle} onReviewed={onReviewed} />);
    fireEvent.click(screen.getByRole("button", { name: `Reveal key points ${drillTitle}` }));
    expect(await screen.findByText("Not rated yet.")).toBeTruthy();
    const strong = screen.getByRole("button", { name: `Strong ${drillTitle}` });
    strong.focus();

    fireEvent.click(strong);
    await waitFor(() => expect(strong.getAttribute("aria-disabled")).toBe("true"));
    expect(document.activeElement).toBe(strong);
    pending.reject(new Error("boom"));

    expect((await screen.findByRole("alert")).textContent).toBe(
      "Couldn't save your review. Try again.",
    );
    expect(strong.getAttribute("aria-disabled")).toBeNull();
    expect(strong.getAttribute("aria-pressed")).toBe("false");
    expect(onReviewed).not.toHaveBeenCalled();
  });
});

describe("ReviewRecallCard Prep Bank recall", () => {
  it("prefills the saved draft, saves a changed draft on reveal and records the rating", async () => {
    const puts: unknown[] = [];
    routeApi({
      "/api/v1/prep-bank-progress": () => [prepProgressRow()],
      [prepPutPath]: (init) => {
        const body = JSON.parse(String(init?.body));
        puts.push(body);
        return prepProgressRow({ ...body });
      },
      [completePath]: () => ({
        source: "prep_bank",
        itemKey: prepItemKey,
        completedAt: "2026-12-20T10:00:00Z",
        nextReviewAt,
        step: 1,
      }),
    });
    const onReviewed = vi.fn();
    render(
      <ReviewRecallCard item={prepBankItem()} ariaSuffix={prepTitle} onReviewed={onReviewed} />,
    );

    expect(screen.getByText(prepTitle)).toBeTruthy();
    const field = (await screen.findByDisplayValue("my draft")) as HTMLTextAreaElement;
    expect(
      screen.getByText("Answer from memory first. Revealing saves this as your Prep Bank draft."),
    ).toBeTruthy();
    expect(screen.queryByText(/Saved rating/)).toBeNull();
    expect(screen.queryByRole("button", { name: `Got it ${prepTitle}` })).toBeNull();

    fireEvent.change(field, { target: { value: "Better draft" } });
    fireEvent.click(screen.getByRole("button", { name: `Reveal model answer ${prepTitle}` }));

    const heading = screen.getByRole("heading", { name: "Model answer" });
    await waitFor(() => expect(document.activeElement).toBe(heading));
    await waitFor(() =>
      expect(puts).toEqual([{ rating: "needs-practice", answerDraft: "Better draft", saved: false }]),
    );
    expect(screen.getByText("Saved rating: Needs practice")).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Rubric signal" })).toBeTruthy();
    expect(screen.getAllByRole("checkbox")).toHaveLength(1);

    const gotIt = screen.getByRole("button", { name: `Got it ${prepTitle}` });
    gotIt.focus();
    fireEvent.click(gotIt);
    await waitFor(() =>
      expect(screen.getByText("Saved rating: Got it. Next review on Dec 24, 2026.")).toBeTruthy(),
    );
    expect(completionCalls()).toEqual([
      { source: "prep_bank", itemKey: prepItemKey, rating: "got-it" },
    ]);
    expect(document.activeElement).toBe(gotIt);
    expect(onReviewed).toHaveBeenCalledTimes(1);

    fireEvent.click(screen.getByRole("button", { name: `Bookmark ${prepTitle}` }));
    await waitFor(() => expect(puts).toHaveLength(2));
    expect(puts[1]).toEqual({ rating: "got-it", answerDraft: "Better draft", saved: true });
  });

  it("splits the rubric signal into a checklist directly above the ratings", async () => {
    routeApi({
      "/api/v1/prep-bank-progress": () => [prepProgressRow({ rating: null })],
    });
    render(
      <ReviewRecallCard
        item={prepBankItem({
          prepBankContent: {
            modelAnswer: "Use retries safely.",
            rubricSignal: "Technical Accuracy: Names idempotency keys. Explains safe retries.",
            source: { title: "RFC 9110", publisher: "IETF", url: "https://www.rfc-editor.org/rfc/rfc9110" },
          },
        })}
        ariaSuffix={prepTitle}
      />,
    );
    await screen.findByDisplayValue("my draft");
    fireEvent.click(screen.getByRole("button", { name: `Reveal model answer ${prepTitle}` }));

    expect(screen.getByText("Technical Accuracy")).toBeTruthy();
    const boxes = screen.getAllByRole("checkbox");
    expect(boxes.map((box) => box.closest("label")?.textContent)).toEqual([
      "Names idempotency keys.",
      "Explains safe retries.",
    ]);
    const rubric = screen.getByRole("region", { name: "Rubric signal" });
    expect(rubric.nextElementSibling).toBe(
      screen.getByRole("group", { name: `Rate your recall ${prepTitle}` }),
    );
    expect(await screen.findByText("Not rated yet.")).toBeTruthy();
    fireEvent.click(boxes[0]);
    expect(rubric.textContent).toContain("You covered 1 of 2. Suggested rating: Needs practice.");
    fireEvent.click(boxes[1]);
    expect(rubric.textContent).toContain("You covered 2 of 2. Suggested rating: Got it.");
    expect(apiFetchMock.mock.calls.map(([path]) => path)).toEqual(["/api/v1/prep-bank-progress"]);
  });

  it("does not save an unchanged draft on reveal", async () => {
    routeApi({
      "/api/v1/prep-bank-progress": () => [prepProgressRow()],
    });
    render(<ReviewRecallCard item={prepBankItem()} ariaSuffix={prepTitle} />);
    await screen.findByDisplayValue("my draft");

    fireEvent.click(screen.getByRole("button", { name: `Reveal model answer ${prepTitle}` }));

    expect(screen.getByRole("heading", { name: "Model answer" })).toBeTruthy();
    await act(async () => {});
    expect(apiFetchMock.mock.calls.map(([path]) => path)).toEqual(["/api/v1/prep-bank-progress"]);
  });

  it("offers a retry when progress fails to load and keeps the answer unsaved", async () => {
    let attempts = 0;
    routeApi({
      "/api/v1/prep-bank-progress": () => {
        attempts += 1;
        if (attempts === 1) throw new Error("down");
        return [];
      },
    });
    render(<ReviewRecallCard item={prepBankItem()} ariaSuffix={prepTitle} />);

    expect(
      await screen.findByText("Couldn't load saved practice progress. Try again."),
    ).toBeTruthy();
    expect(
      screen.getByText(
        "Answer from memory first. This answer isn't saved until your progress loads.",
      ),
    ).toBeTruthy();
    fireEvent.click(
      screen.getByRole("button", { name: `Retry saved practice progress ${prepTitle}` }),
    );
    await waitFor(() => expect(screen.queryByText(/Couldn't load/)).toBeNull());
  });
});

describe("ReviewRecallCard glossary recall", () => {
  it("asks for the meaning, reveals the definition and saves the rating", async () => {
    routeApi({
      [completePath]: () => ({
        source: "glossary",
        itemKey: "idempotency",
        completedAt: "2026-12-20T10:00:00Z",
        nextReviewAt,
      }),
    });
    render(<ReviewRecallCard item={glossaryItem()} ariaSuffix="Idempotency" />);

    expect(screen.getByText("What does Idempotency mean?")).toBeTruthy();
    expect(screen.getByLabelText("Your answer (optional)")).toBeTruthy();
    expect(screen.queryByText("Repeating it has the same effect.")).toBeNull();
    expect(screen.queryByRole("button", { name: "Got it Idempotency" })).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Reveal definition Idempotency" }));
    const heading = screen.getByRole("heading", { name: "Definition" });
    await waitFor(() => expect(document.activeElement).toBe(heading));
    expect(screen.getByText("Repeating it has the same effect.")).toBeTruthy();
    expect(screen.getByText(/Example:/)).toBeTruthy();
    // The same "Tick what you recalled" checklist as the glossary practice, above the ratings.
    const checklist = screen.getByRole("group", { name: "Tick what you recalled" });
    expect(
      screen.getAllByRole("checkbox").map((box) => box.closest("label")?.textContent),
    ).toEqual(["I explained what it means in my own words", "I gave an example of it in use"]);
    expect(checklist.nextElementSibling).toBe(
      screen.getByRole("group", { name: "Rate your recall Idempotency" }),
    );
    fireEvent.click(screen.getAllByRole("checkbox")[0]);
    expect(checklist.textContent).toContain("You covered 1 of 2. Suggested rating: Needs practice.");
    const needsPractice = screen.getByRole("button", { name: "Needs practice Idempotency" });
    expect(document.getElementById(needsPractice.getAttribute("aria-describedby") ?? "")?.textContent).toBe(
      "Suggested",
    );

    fireEvent.click(screen.getByRole("button", { name: "Needs practice Idempotency" }));
    await waitFor(() =>
      expect(
        screen.getByText("Saved rating: Needs practice. Next review on Dec 24, 2026."),
      ).toBeTruthy(),
    );
    expect(completionCalls()).toEqual([
      { source: "glossary", itemKey: "idempotency", rating: "needs-practice" },
    ]);
  });
});

describe("ReviewRecallCard Explain It Back recall", () => {
  it("records Got it as recalled and Needs practice as missed", async () => {
    routeApi({
      [completePath]: () => ({
        source: "explain_back",
        itemKey: "lesson-1:e1",
        completedAt: "2026-12-20T10:00:00Z",
        nextReviewAt,
      }),
    });
    render(<ReviewRecallCard item={explainBackItem()} ariaSuffix="Lesson B e1" />);

    expect(screen.getByText("Explain backpressure.")).toBeTruthy();
    expect(screen.queryByText("Bounded queue")).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points Lesson B e1" }));
    const heading = screen.getByRole("heading", { name: "Key points" });
    await waitFor(() => expect(document.activeElement).toBe(heading));
    expect(screen.getByRole("heading", { name: "Model answer" })).toBeTruthy();
    const boxes = screen.getAllByRole("checkbox");
    expect(boxes.map((box) => box.closest("label")?.textContent)).toEqual([
      "Bounded queue",
      "Slow the producer",
    ]);
    expect(heading.closest("section")?.nextElementSibling).toBe(
      screen.getByRole("group", { name: "Rate your recall Lesson B e1" }),
    );
    fireEvent.click(boxes[0]);
    fireEvent.click(boxes[1]);
    expect(screen.getByText("Got it", { selector: "span" })).toBeTruthy();
    expect(completionCalls()).toHaveLength(0);

    fireEvent.click(screen.getByRole("button", { name: "Got it Lesson B e1" }));
    await waitFor(() => expect(completionCalls()).toHaveLength(1));
    expect(completionCalls()[0]).toEqual({
      source: "explain_back",
      itemKey: "lesson-1:e1",
      outcome: "recalled",
    });

    cleanup();
    apiFetchMock.mockClear();
    render(<ReviewRecallCard item={explainBackItem()} ariaSuffix="Lesson B e1" />);
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points Lesson B e1" }));
    fireEvent.click(screen.getByRole("button", { name: "Needs practice Lesson B e1" }));
    await waitFor(() => expect(completionCalls()).toHaveLength(1));
    expect(completionCalls()[0].outcome).toBe("missed");
  });
});

describe("ReviewRecallCard Learning Plan recall", () => {
  const planDrill = drillsForProfile("dotnet-backend-engineer").find(
    (drill) => drill.competencyKey === "dotnet.async-concurrency",
  )!;
  const drillPutPath = `/api/v1/interview-drill-progress/dotnet-backend-engineer/${planDrill.id}`;

  it("recalls a drill of the competency, saves its rating and then marks the plan item reviewed", async () => {
    const order: string[] = [];
    routeApi({
      "/api/v1/interview-drill-progress": () => [],
      [drillPutPath]: (init) => {
        order.push("drill");
        return {
          profileKey: "dotnet-backend-engineer",
          drillId: planDrill.id,
          rating: JSON.parse(String(init?.body)).rating,
          updatedAt: "2026-12-21T00:00:00Z",
        };
      },
      [completePath]: () => {
        order.push("plan");
        return { source: "learning_plan", itemKey: "key-1", completedAt: "2026-12-21T00:00:00Z", nextReviewAt };
      },
    });
    const onReviewed = vi.fn();
    render(
      <ReviewRecallCard item={baseItem()} ariaSuffix="Async and concurrency" onReviewed={onReviewed} />,
    );

    expect(screen.getByText(`Drill: ${planDrill.title}`)).toBeTruthy();
    expect(screen.getByText(planDrill.prompt)).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points Async and concurrency" }));
    expect(screen.getAllByRole("checkbox")).toHaveLength(planDrill.keyPoints.length);
    // The panel says what the rating changes before the learner rates.
    expect(
      await screen.findByText(
        "Not rated yet. Your rating updates this drill. The learning plan item comes back on its own schedule.",
      ),
    ).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Solid Async and concurrency" }));

    await waitFor(() =>
      expect(
        screen.getByText(
          "Saved drill rating: Solid. This learning plan item comes back on Dec 24, 2026.",
        ),
      ).toBeTruthy(),
    );
    expect(order).toEqual(["drill", "plan"]);
    const put = apiFetchMock.mock.calls.find(([path]) => path === drillPutPath)!;
    expect(JSON.parse(String((put[1] as RequestInit).body))).toEqual({ rating: "solid" });
    // The plan item keeps the legacy Mark reviewed body, so its mastery schedule is unchanged.
    expect(completionCalls()).toEqual([{ source: "learning_plan", itemKey: "key-1" }]);
    expect(onReviewed).toHaveBeenCalledTimes(1);
  });

  it("does not save the drill rating twice when only the plan update failed", async () => {
    let planAttempts = 0;
    routeApi({
      "/api/v1/interview-drill-progress": () => [],
      [drillPutPath]: () => ({
        profileKey: "dotnet-backend-engineer",
        drillId: planDrill.id,
        rating: "needs-practice",
        updatedAt: "2026-12-21T00:00:00Z",
      }),
      [completePath]: () => {
        planAttempts += 1;
        if (planAttempts === 1) throw new Error("down");
        return { source: "learning_plan", itemKey: "key-1", completedAt: "2026-12-21T00:00:00Z", nextReviewAt };
      },
    });
    render(<ReviewRecallCard item={baseItem()} ariaSuffix="Async and concurrency" />);
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points Async and concurrency" }));
    await screen.findByText(/^Not rated yet\./);
    const needs = screen.getByRole("button", { name: "Needs practice Async and concurrency" });

    fireEvent.click(needs);
    expect((await screen.findByRole("alert")).textContent).toBe("Couldn't save your review. Try again.");
    fireEvent.click(needs);

    await waitFor(() =>
      expect(
        screen.getByText(
          "Saved drill rating: Needs practice. This learning plan item comes back on Dec 24, 2026.",
        ),
      ).toBeTruthy(),
    );
    expect(apiFetchMock.mock.calls.filter(([path]) => path === drillPutPath)).toHaveLength(1);
    expect(planAttempts).toBe(2);
  });
});

describe("ReviewRecallCard Learning Plan drill pick", () => {
  const asyncDrills = drillsForProfile("dotnet-backend-engineer").filter(
    (drill) => drill.competencyKey === "dotnet.async-concurrency",
  );

  it("recalls the drill the board picked, and offers no recall when none is eligible", () => {
    const picked = asyncDrills[asyncDrills.length - 1];
    expect(reviewRecallAvailable(baseItem(), picked.id)).toBe(true);
    expect(reviewRecallAvailable(baseItem(), null)).toBe(false);
    // A pick from another competency is never used.
    const otherDrill = drillsForProfile("dotnet-backend-engineer").find(
      (drill) => drill.competencyKey !== "dotnet.async-concurrency",
    )!;
    expect(reviewRecallAvailable(baseItem(), otherDrill.id)).toBe(false);

    routeApi({ "/api/v1/interview-drill-progress": () => [] });
    render(
      <ReviewRecallCard item={baseItem()} ariaSuffix="Async and concurrency" planDrillId={picked.id} />,
    );
    expect(screen.getByText(`Drill: ${picked.title}`)).toBeTruthy();

    cleanup();
    const { container } = render(
      <ReviewRecallCard item={baseItem()} ariaSuffix="Async and concurrency" planDrillId={null} />,
    );
    expect(container.innerHTML).toBe("");
  });

  it("never overwrites a drill rating saved today and says the rating stays", async () => {
    const drill = asyncDrills[0];
    routeApi({
      "/api/v1/interview-drill-progress": () => [
        {
          profileKey: "dotnet-backend-engineer",
          drillId: drill.id,
          rating: "solid",
          updatedAt: new Date().toISOString(),
        },
      ],
      [completePath]: () => ({
        source: "learning_plan",
        itemKey: "key-1",
        completedAt: "2026-12-21T00:00:00Z",
        nextReviewAt,
      }),
    });
    render(
      <ReviewRecallCard item={baseItem()} ariaSuffix="Async and concurrency" planDrillId={drill.id} />,
    );
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points Async and concurrency" }));
    expect(
      await screen.findByText(
        "You rated this drill Solid today, so that rating stays. Rating here only marks the learning plan item reviewed.",
      ),
    ).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Strong Async and concurrency" }));

    await waitFor(() =>
      expect(
        screen.getByText(
          "Today's drill rating stays Solid. This learning plan item comes back on Dec 24, 2026.",
        ),
      ).toBeTruthy(),
    );
    expect(
      apiFetchMock.mock.calls.filter(([, init]) => (init as RequestInit | undefined)?.method === "PUT"),
    ).toHaveLength(0);
    expect(completionCalls()).toEqual([{ source: "learning_plan", itemKey: "key-1" }]);
  });

  it("waits for saved drill progress before a plan recall can rate", async () => {
    const progress = deferred<unknown>();
    routeApi({ "/api/v1/interview-drill-progress": () => progress.promise });
    render(<ReviewRecallCard item={baseItem()} ariaSuffix="Async and concurrency" />);
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points Async and concurrency" }));
    const solid = screen.getByRole("button", { name: "Solid Async and concurrency" });
    expect(solid.getAttribute("aria-disabled")).toBe("true");

    fireEvent.click(solid);
    await act(async () => {});
    expect(completionCalls()).toHaveLength(0);

    await act(async () => progress.resolve([]));
    expect(solid.getAttribute("aria-disabled")).toBeNull();
  });
});

describe("ReviewRecallCard Learning Plan Prep Bank fallback", () => {
  const questionId = "dotnet-backend-engineer:dotnet.async-concurrency:mid:1";
  const putPath = `/api/v1/prep-bank-progress/dotnet-backend-engineer/${encodeURIComponent(questionId)}`;
  const planQuestion: PlanPrepBankQuestion = {
    id: questionId,
    profileKey: "dotnet-backend-engineer",
    competencyKey: "dotnet.async-concurrency",
    competencyDisplayName: "Async and concurrency",
    level: "mid",
    question: "Why does sync-over-async starve the thread pool?",
    modelAnswer: "Blocking waits hold threads.",
    rubricSignal: "Accuracy: names thread-pool starvation. Depth: suggests async all the way.",
    source: { title: "Async guidance", publisher: "Microsoft Learn", url: "https://learn.microsoft.com/a" },
  };
  const progressRow = (overrides: Record<string, unknown> = {}) => ({
    profileKey: "dotnet-backend-engineer",
    questionId,
    rating: null,
    answerDraft: null,
    saved: false,
    updatedAt: "2026-12-18T00:00:00Z",
    ...overrides,
  });
  const planCompletion = () => ({
    source: "learning_plan",
    itemKey: "key-1",
    completedAt: "2026-12-21T00:00:00Z",
    nextReviewAt,
  });

  it("is available only with a valid question of the plan's Career Profile when no drill is eligible", () => {
    expect(reviewRecallAvailable(baseItem(), null, planQuestion)).toBe(true);
    expect(reviewRecallAvailable(baseItem(), null, null)).toBe(false);
    expect(reviewRecallAvailable(baseItem(), null, { ...planQuestion, profileKey: "ai-engineer" })).toBe(false);
    expect(reviewRecallAvailable(baseItem(), null, { ...planQuestion, modelAnswer: " " })).toBe(false);
  });

  it("recalls the question, saves its Prep Bank rating and then marks the plan item reviewed", async () => {
    const order: string[] = [];
    routeApi({
      "/api/v1/prep-bank-progress": () => [progressRow({ answerDraft: "old draft", saved: true })],
      [putPath]: (init) => {
        order.push("prep");
        const body = JSON.parse(String(init?.body));
        return progressRow({ ...body, updatedAt: "2026-12-21T00:00:00Z" });
      },
      [completePath]: () => {
        order.push("plan");
        return planCompletion();
      },
    });
    const onReviewed = vi.fn();
    render(
      <ReviewRecallCard
        item={baseItem()}
        ariaSuffix="Async and concurrency"
        planDrillId={null}
        planQuestion={planQuestion}
        onReviewed={onReviewed}
      />,
    );

    expect(screen.getByText("Prep Bank question · Mid-level")).toBeTruthy();
    expect(screen.getByText(planQuestion.question)).toBeTruthy();
    await waitFor(() =>
      expect((screen.getByRole("textbox") as HTMLTextAreaElement).value).toBe("old draft"),
    );
    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer Async and concurrency" }));
    expect(
      await screen.findByText(
        "Not rated yet. Your rating updates this Prep Bank question. The learning plan item comes back on its own schedule.",
      ),
    ).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Got it Async and concurrency" }));

    await waitFor(() =>
      expect(
        screen.getByText(
          "Saved Prep Bank rating: Got it. This learning plan item comes back on Dec 24, 2026.",
        ),
      ).toBeTruthy(),
    );
    expect(order).toEqual(["prep", "plan"]);
    const put = apiFetchMock.mock.calls.find(([path]) => path === putPath)!;
    // The rating changes; the draft and bookmark are kept.
    expect(JSON.parse(String((put[1] as RequestInit).body))).toEqual({
      rating: "got-it",
      answerDraft: "old draft",
      saved: true,
    });
    expect(completionCalls()).toEqual([{ source: "learning_plan", itemKey: "key-1" }]);
    expect(onReviewed).toHaveBeenCalledTimes(1);
  });

  it("never overwrites a Prep Bank rating saved today and says the rating stays", async () => {
    routeApi({
      "/api/v1/prep-bank-progress": () => [
        progressRow({ rating: "needs-practice", updatedAt: new Date().toISOString() }),
      ],
      [completePath]: planCompletion,
    });
    render(
      <ReviewRecallCard
        item={baseItem()}
        ariaSuffix="Async and concurrency"
        planDrillId={null}
        planQuestion={planQuestion}
      />,
    );
    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer Async and concurrency" }));
    expect(
      await screen.findByText(
        "You rated this question Needs practice today, so that rating stays. Rating here only marks the learning plan item reviewed.",
      ),
    ).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Got it Async and concurrency" }));

    await waitFor(() =>
      expect(
        screen.getByText(
          "Today's Prep Bank rating stays Needs practice. This learning plan item comes back on Dec 24, 2026.",
        ),
      ).toBeTruthy(),
    );
    expect(apiFetchMock.mock.calls.filter(([path]) => path === putPath)).toHaveLength(0);
    expect(completionCalls()).toEqual([{ source: "learning_plan", itemKey: "key-1" }]);
  });

  it("waits for saved Prep Bank progress before it can rate", async () => {
    const progress = deferred<unknown>();
    routeApi({ "/api/v1/prep-bank-progress": () => progress.promise });
    render(
      <ReviewRecallCard
        item={baseItem()}
        ariaSuffix="Async and concurrency"
        planDrillId={null}
        planQuestion={planQuestion}
      />,
    );
    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer Async and concurrency" }));
    const gotIt = screen.getByRole("button", { name: "Got it Async and concurrency" });
    expect(gotIt.getAttribute("aria-disabled")).toBe("true");
    fireEvent.click(gotIt);
    await act(async () => {});
    expect(completionCalls()).toHaveLength(0);

    await act(async () => progress.resolve([]));
    expect(gotIt.getAttribute("aria-disabled")).toBeNull();
  });

  it("prefers the drill when one is eligible", () => {
    routeApi({ "/api/v1/interview-drill-progress": () => [] });
    const drill = drillsForProfile("dotnet-backend-engineer").find(
      (row) => row.competencyKey === "dotnet.async-concurrency",
    )!;
    render(
      <ReviewRecallCard
        item={baseItem()}
        ariaSuffix="Async and concurrency"
        planDrillId={drill.id}
        planQuestion={planQuestion}
      />,
    );
    expect(screen.getByText(`Drill: ${drill.title}`)).toBeTruthy();
    expect(screen.queryByText(/Prep Bank question/)).toBeNull();
  });
});

describe("ReviewRecallCard suggested rating and Next item", () => {
  it("marks the suggested rating button with a Suggested pill, as Prep Bank does", async () => {
    routeApi({ "/api/v1/interview-drill-progress": () => [] });
    render(<ReviewRecallCard item={drillItem()} ariaSuffix={drillTitle} />);
    fireEvent.click(screen.getByRole("button", { name: `Reveal key points ${drillTitle}` }));
    const strong = screen.getByRole("button", { name: `Strong ${drillTitle}` });
    expect(screen.queryByText("Suggested")).toBeNull();

    for (const box of screen.getAllByRole("checkbox")) fireEvent.click(box);

    // The pill sits beside the button, not inside it, so the visible label stays in the name (WCAG 2.5.3).
    expect(strong.textContent).toBe("Strong");
    const describedBy = strong.getAttribute("aria-describedby");
    expect(describedBy).toBeTruthy();
    const pill = document.getElementById(describedBy!);
    expect(pill?.textContent).toBe("Suggested");
    expect(strong.contains(pill)).toBe(false);
    expect(strong.parentElement?.contains(pill)).toBe(true);
    expect(
      screen.getByRole("button", { name: `Solid ${drillTitle}` }).getAttribute("aria-describedby"),
    ).toBeNull();
  });

  it("moves focus to Next item after the save, describes it with the saved message and runs it", async () => {
    routeApi({
      [completePath]: () => ({
        source: "glossary",
        itemKey: "idempotency",
        completedAt: "2026-12-20T10:00:00Z",
        nextReviewAt,
      }),
    });
    const onNext = vi.fn();
    render(
      <ReviewRecallCard
        item={glossaryItem()}
        ariaSuffix="Idempotency"
        next={{ label: "Next item", onNext }}
      />,
    );
    fireEvent.click(screen.getByRole("button", { name: "Reveal definition Idempotency" }));
    expect(screen.queryByRole("button", { name: "Next item after Idempotency" })).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Got it Idempotency" }));

    const next = await screen.findByRole("button", { name: "Next item after Idempotency" });
    await waitFor(() => expect(document.activeElement).toBe(next));
    expect(
      document.getElementById(next.getAttribute("aria-describedby")!)?.textContent,
    ).toBe("Saved rating: Got it. Next review on Dec 24, 2026.");
    fireEvent.click(next);
    expect(onNext).toHaveBeenCalledTimes(1);
  });
});

describe("ReviewRecallCard Next item placement and selected rating", () => {
  /** Buttons in document order, by visible text. */
  const buttonTexts = () => screen.getAllByRole("button").map((button) => button.textContent);

  it("puts Next item after Reveal model outline and the outline in a drill recall", async () => {
    routeApi({
      "/api/v1/interview-drill-progress": () => [],
      [completePath]: () => ({
        source: "drill",
        itemKey: "ai-engineer:ai-rag-retrieval-quality",
        completedAt: "2026-12-20T10:00:00Z",
        nextReviewAt,
      }),
    });
    render(
      <ReviewRecallCard
        item={drillItem()}
        ariaSuffix={drillTitle}
        next={{ label: "Next item", onNext: vi.fn() }}
      />,
    );
    fireEvent.click(screen.getByRole("button", { name: `Reveal key points ${drillTitle}` }));
    await screen.findByText("Not rated yet.");
    fireEvent.click(screen.getByRole("button", { name: `Solid ${drillTitle}` }));
    const next = await screen.findByRole("button", { name: `Next item after ${drillTitle}` });
    await waitFor(() => expect(document.activeElement).toBe(next));

    expect(buttonTexts().at(-1)).toBe("Next item");
    expect(buttonTexts().indexOf("Reveal model outline")).toBeLessThan(buttonTexts().indexOf("Next item"));
    fireEvent.click(screen.getByRole("button", { name: `Reveal model outline ${drillTitle}` }));
    const outline = screen.getByRole("region", { name: "Model outline" });
    expect(outline.compareDocumentPosition(next) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("puts Next item after the model answer in an Explain It Back recall", async () => {
    routeApi({
      [completePath]: () => ({
        source: "explain_back",
        itemKey: "lesson-1:e1",
        completedAt: "2026-12-20T10:00:00Z",
        nextReviewAt,
      }),
    });
    render(
      <ReviewRecallCard
        item={explainBackItem()}
        ariaSuffix="Lesson B e1"
        next={{ label: "Next item", onNext: vi.fn() }}
      />,
    );
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points Lesson B e1" }));
    fireEvent.click(screen.getByRole("button", { name: "Got it Lesson B e1" }));
    const next = await screen.findByRole("button", { name: "Next item after Lesson B e1" });
    const modelAnswer = screen.getByRole("region", { name: "Model answer" });
    expect(modelAnswer.compareDocumentPosition(next) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(buttonTexts().at(-1)).toBe("Next item");
  });

  it("marks the saved rating with the pressed state that the selected style keys on", async () => {
    routeApi({
      [completePath]: () => ({
        source: "glossary",
        itemKey: "idempotency",
        completedAt: "2026-12-20T10:00:00Z",
        nextReviewAt,
      }),
    });
    render(<ReviewRecallCard item={glossaryItem()} ariaSuffix="Idempotency" />);
    fireEvent.click(screen.getByRole("button", { name: "Reveal definition Idempotency" }));
    const gotIt = screen.getByRole("button", { name: "Got it Idempotency" });
    fireEvent.click(gotIt);
    await screen.findByText("Saved rating: Got it. Next review on Dec 24, 2026.");
    expect(gotIt.getAttribute("aria-pressed")).toBe("true");
    expect(gotIt.className).toContain("aria-pressed:bg-primary-subtle");
    expect(
      screen.getByRole("button", { name: "Needs practice Idempotency" }).getAttribute("aria-pressed"),
    ).toBe("false");
  });
});

describe("ReviewRecallCard quiz recall", () => {
  it("checks the answer, records the first result only and keeps Try again as practice", async () => {
    let checks = 0;
    routeApi({
      "/api/v1/study-lessons/lesson-1/quiz-checks": () => {
        checks += 1;
        return {
          questionId: "q1",
          selectedOptionIndex: 1,
          correct: checks > 1,
          correctOptionIndex: 1,
          explanation: "Idempotency makes retries safe.",
          selectedOptionExplanation: null,
          correctOptionExplanation: null,
        };
      },
      [completePath]: () => ({
        source: "quiz_miss",
        itemKey: "lesson-1:q1",
        completedAt: "2026-12-20T10:00:00Z",
        nextReviewAt,
      }),
    });
    const onReviewed = vi.fn();
    render(<ReviewRecallCard item={quizItem()} ariaSuffix="Lesson A q1" onReviewed={onReviewed} />);

    const check = screen.getByRole("button", {
      name: "Check answer Lesson A q1",
    }) as HTMLButtonElement;
    expect(check.disabled).toBe(true);
    fireEvent.click(screen.getByRole("radio", { name: "Make it idempotent" }));
    fireEvent.click(check);

    expect(await screen.findByText("Incorrect")).toBeTruthy();
    await waitFor(() => expect(screen.getByText("Next review on Dec 24, 2026.")).toBeTruthy());
    expect(completionCalls()).toEqual([
      { source: "quiz_miss", itemKey: "lesson-1:q1", outcome: "missed" },
    ]);
    expect(onReviewed).toHaveBeenCalledWith({
      message: "Incorrect. Next review on Dec 24, 2026.",
      nextReviewAt,
    });

    fireEvent.click(screen.getByRole("button", { name: "Try again Lesson A q1" }));
    fireEvent.click(screen.getByRole("radio", { name: "Make it idempotent" }));
    fireEvent.click(screen.getByRole("button", { name: "Check answer Lesson A q1" }));
    expect(await screen.findByText("Correct")).toBeTruthy();
    await act(async () => {});
    expect(completionCalls()).toHaveLength(1);
  });
});
