import { describe, expect, it } from "vitest";

import {
  formatReviewBreakdown,
  formatReviewDueLabel,
  normalizeReviewQueue,
  reviewSourceLabel,
  type ReviewQueueView,
} from "./types";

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
    expect(normalized.counts).toEqual({ learningPlan: 0, quizMiss: 1, drill: 0, prepBank: 0, glossary: 0, explainBack: 0, total: 1 });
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

    expect(normalized.counts).toEqual({ learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 1, glossary: 0, explainBack: 0, total: 1 });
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
      counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 0, glossary: 0, explainBack: 0, total: 0 },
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

  it("normalizes glossary counts, label, breakdown and Rated due label", () => {
    const glossaryItem = baseItem({
      source: "glossary",
      itemKey: "async-await",
      profileKey: null,
      profileDisplayName: null,
      competencyKey: null,
      competencyDisplayName: null,
      title: "Async and await",
      description: "Rated Needs practice.",
      dueAt: "2026-12-20T08:00:00Z",
      studyWorkspaceId: null,
      studyLessonId: null,
      quizQuestionId: null,
    });
    const normalized = normalizeReviewQueue(
      rawQueue(glossaryItem, { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 1, glossary: 2, total: 3 }),
    );

    expect(normalized.counts).toEqual({
      learningPlan: 0,
      quizMiss: 0,
      drill: 0,
      prepBank: 1,
      glossary: 2,
      explainBack: 0,
      total: 3,
    });
    expect(normalized.totalCount).toBe(3);
    expect(normalized.counts.glossary).toBe(2);
    expect(reviewSourceLabel("glossary")).toBe("Glossary");
    expect(formatReviewDueLabel(glossaryItem)).toBe("Rated Dec 20, 2026");
    expect(formatReviewBreakdown(normalized.counts)).toBe(
      "1 Prep Bank question · 2 glossary terms",
    );
    expect(
      formatReviewBreakdown({ learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 0, glossary: 1, total: 1 }),
    ).toBe("1 glossary term");
    expect(
      formatReviewBreakdown({ learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 0, total: 0 }),
    ).toBe("");

    const missingGlossary = normalizeReviewQueue(
      rawQueue(baseItem(), { learningPlan: 0, quizMiss: 1, drill: 0, prepBank: 0, total: 1 }),
    );
    expect(missingGlossary.counts.glossary).toBe(0);
    const negative = normalizeReviewQueue(
      rawQueue(baseItem(), { learningPlan: 0, quizMiss: 1, drill: 0, prepBank: 0, glossary: -4, total: 1 }),
    );
    expect(negative.counts.glossary).toBe(0);
    expect(negative.counts.total).toBe(1);
  });

  it("normalizes explain_back counts, summary, label and Explained due label", () => {
    const explainBackItem = baseItem({
      source: "explain_back",
      itemKey: "lesson-1:e1",
      quizQuestionId: null,
      explainBackPromptId: "e1",
      explainBackContent: {
        prompt: "Explain caching",
        keyPoints: ["Stores results", "Cuts latency"],
        modelAnswer: "Caching keeps results.",
      },
    });
    const normalized = normalizeReviewQueue(
      rawQueue(explainBackItem, {
        learningPlan: 0,
        quizMiss: 0,
        drill: 0,
        prepBank: 0,
        glossary: 0,
        explainBack: 3,
        total: 3,
      }),
    );

    expect(normalized.counts).toEqual({
      learningPlan: 0,
      quizMiss: 0,
      drill: 0,
      prepBank: 0,
      glossary: 0,
      explainBack: 3,
      total: 3,
    });
    expect(normalized.totalCount).toBe(3);
    expect(normalized.counts.explainBack).toBe(3);
    expect(reviewSourceLabel("explain_back")).toBe("Explain it back");
    expect(formatReviewDueLabel(explainBackItem)).toBe("Explained Dec 20, 2026");
    expect(formatReviewBreakdown(normalized.counts)).toBe("3 explanations");
    expect(
      formatReviewBreakdown({
        learningPlan: 0,
        quizMiss: 0,
        drill: 0,
        prepBank: 0,
        glossary: 0,
        explainBack: 1,
        total: 1,
      }),
    ).toBe("1 explanation");

    const missing = normalizeReviewQueue(
      rawQueue(baseItem(), { learningPlan: 0, quizMiss: 1, drill: 0, prepBank: 0, total: 1 }),
    );
    expect(missing.counts.explainBack).toBe(0);
    const negative = normalizeReviewQueue(
      rawQueue(baseItem(), { learningPlan: 0, quizMiss: 1, drill: 0, prepBank: 0, explainBack: -2, total: 1 }),
    );
    expect(negative.counts.explainBack).toBe(0);
    expect(negative.counts.total).toBe(1);
    const explainBackOnly = normalizeReviewQueue(
      rawQueue(explainBackItem, { explainBack: 2 }),
    );
    expect(explainBackOnly.counts.explainBack).toBe(2);
    expect(explainBackOnly.totalCount).toBe(2);
  });
});
