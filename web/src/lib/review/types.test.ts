import { describe, expect, it } from "vitest";

import { normalizeReviewQueue, type ReviewQueueView } from "./types";

function rawQueue(item: Record<string, unknown>, counts?: Record<string, unknown>) {
  return {
    today: "2026-12-21",
    totalCount: 1,
    counts: counts ?? { learningPlan: 0, quizMiss: 1, drill: 0, prepBank: 0, total: 1 },
    nextReviewAt: null,
    items: [item],
  };
}

function baseItem(overrides: Record<string, unknown> = {}) {
  return {
    source: "quiz_miss",
    itemKey: "lesson-1:q1",
    profileKey: "dotnet-backend-engineer",
    profileDisplayName: ".NET Backend Engineer",
    competencyKey: "dotnet.async-concurrency",
    competencyDisplayName: "Async and concurrency",
    title: "Lesson A",
    description: "Missed in the latest quiz attempt.",
    dueAt: "2026-12-20T05:00:00Z",
    drillId: null,
    studyWorkspaceId: "ws-1",
    studyLessonId: "lesson-1",
    quizQuestionId: "q1",
    ...overrides,
  };
}

describe("normalizeReviewQueue recall content", () => {
  it("trims valid quiz question prompt and options while preserving item fields and counts", () => {
    const normalized = normalizeReviewQueue(
      rawQueue(
        baseItem({
          quizQuestion: { prompt: " Pick one ", options: [" A ", " B "] },
          prepBankContent: null,
        }),
      ),
    );

    expect(normalized.totalCount).toBe(1);
    expect(normalized.counts).toEqual({ learningPlan: 0, quizMiss: 1, drill: 0, prepBank: 0, total: 1 });
    expect(normalized.items).toHaveLength(1);
    expect(normalized.items[0]).toEqual({
      ...baseItem(),
      quizQuestion: { prompt: "Pick one", options: ["A", "B"] },
      prepBankContent: null,
    });
  });

  it("trims valid Prep Bank content and preserves other items and counts", () => {
    const prepItem = baseItem({
      source: "prep_bank",
      itemKey: "dotnet-backend-engineer:dotnet.async-concurrency:junior:1",
      studyWorkspaceId: null,
      studyLessonId: null,
      quizQuestionId: null,
      prepBankContent: {
        modelAnswer: " Use retries safely. ",
        rubricSignal: " Mentions idempotency. ",
        source: {
          title: " RFC 9110 ",
          publisher: " IETF ",
          url: " https://www.rfc-editor.org/rfc/rfc9110 ",
        },
      },
      quizQuestion: null,
    });
    const normalized = normalizeReviewQueue(
      rawQueue(prepItem, { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 1, total: 1 }),
    );

    expect(normalized.counts).toEqual({ learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 1, total: 1 });
    expect(normalized.items[0]).toEqual({
      ...prepItem,
      quizQuestion: null,
      prepBankContent: {
        modelAnswer: "Use retries safely.",
        rubricSignal: "Mentions idempotency.",
        source: {
          title: "RFC 9110",
          publisher: "IETF",
          url: "https://www.rfc-editor.org/rfc/rfc9110",
        },
      },
    });
  });

  it("normalizes missing and invalid quiz content to null without throwing", () => {
    const invalidQuizQuestions: unknown[] = [
      null,
      undefined,
      "not-an-object",
      [],
      { prompt: "  ", options: ["A", "B"] },
      { prompt: "Pick one", options: "A" },
      { prompt: "Pick one", options: ["A"] },
      { prompt: "Pick one", options: ["A", " "] },
      { prompt: "Pick one", options: ["A", 2] },
      { options: ["A", "B"] },
    ];

    for (const quizQuestion of invalidQuizQuestions) {
      const normalized = normalizeReviewQueue(rawQueue(baseItem({ quizQuestion })));
      expect(normalized.items[0].quizQuestion).toBeNull();
      expect(normalized.items[0].prepBankContent).toBeNull();
    }

    const missing = normalizeReviewQueue(rawQueue(baseItem()));
    expect(missing.items[0].quizQuestion).toBeNull();
    expect(missing.items[0].prepBankContent).toBeNull();
  });

  it("normalizes invalid Prep Bank content to null without throwing", () => {
    const validSource = { title: "RFC 9110", publisher: "IETF", url: "https://example.test/rfc" };
    const invalidContents: unknown[] = [
      null,
      undefined,
      "not-an-object",
      [],
      { modelAnswer: " ", rubricSignal: "Signal", source: validSource },
      { modelAnswer: "Answer", rubricSignal: " ", source: validSource },
      { modelAnswer: "Answer", rubricSignal: "Signal", source: null },
      { modelAnswer: "Answer", rubricSignal: "Signal", source: { title: "", publisher: "IETF", url: "https://example.test/rfc" } },
      { modelAnswer: "Answer", rubricSignal: "Signal", source: { title: "RFC", publisher: " ", url: "https://example.test/rfc" } },
      { modelAnswer: "Answer", rubricSignal: "Signal", source: { title: "RFC", publisher: "IETF", url: 42 } },
    ];

    for (const prepBankContent of invalidContents) {
      const normalized = normalizeReviewQueue(rawQueue(baseItem({ prepBankContent })));
      expect(normalized.items[0].prepBankContent).toBeNull();
      expect(normalized.items[0].quizQuestion).toBeNull();
    }
  });

  it("keeps empty and malformed queue normalization unchanged", () => {
    expect(normalizeReviewQueue(null)).toEqual({
      today: "",
      totalCount: 0,
      counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 0, total: 0 },
      nextReviewAt: null,
      items: [],
    });
    const empty = normalizeReviewQueue({
      today: "2026-12-21",
      totalCount: 0,
      counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 0, total: 0 },
      nextReviewAt: null,
      items: [],
    });
    expect(empty.totalCount).toBe(0);
    expect(empty.items).toEqual([]);
    const parsed: ReviewQueueView = normalizeReviewQueue(
      rawQueue(baseItem({ quizQuestion: { prompt: "Pick", options: ["A", "B"] } })),
    );
    expect(parsed.items[0].quizQuestion).toEqual({ prompt: "Pick", options: ["A", "B"] });
  });
});
