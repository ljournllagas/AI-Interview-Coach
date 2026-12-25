import { describe, expect, it } from "vitest";

import {
  countReviewSources,
  estimateReviewMinutes,
  formatReviewBreakdown,
  formatReviewDueLabel,
  interleaveReviewSession,
  normalizeReviewQueue,
  orderReviewSession,
  reviewItemHeadings,
  reviewRatingLabel,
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
    expect(normalized.counts).toEqual({ learningPlan: 0, quizMiss: 1, drill: 0, prepBank: 0, glossary: 0, explainBack: 0, codingAttempt: 0, practiceDrill: 0, total: 1 });
    expect(normalized.items).toHaveLength(1);
    expect(normalized.items[0]).toEqual({
      ...baseItem(),
      quizQuestion: { prompt: "Pick one", options: ["A", "B"] },
      prepBankContent: null,
      glossaryContent: null,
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

    expect(normalized.counts).toEqual({ learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 1, glossary: 0, explainBack: 0, codingAttempt: 0, practiceDrill: 0, total: 1 });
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
      glossaryContent: null,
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
      counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 0, glossary: 0, explainBack: 0, codingAttempt: 0, practiceDrill: 0, total: 0 },
      nextReviewAt: null,
      items: [],
      hasReviewHistory: false,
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

  it("normalizes glossary counts, label, breakdown and Due label", () => {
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
      codingAttempt: 0,
      practiceDrill: 0,
      total: 3,
    });
    expect(normalized.totalCount).toBe(3);
    expect(normalized.counts.glossary).toBe(2);
    expect(reviewSourceLabel("glossary")).toBe("Glossary");
    expect(formatReviewDueLabel(glossaryItem)).toBe("Due Dec 20, 2026");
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
      codingAttempt: 0,
      practiceDrill: 0,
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

  it("normalizes coding_attempt and practice_drill counts, labels, breakdown, due labels and fields", () => {
    const codingItem = baseItem({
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
    const practiceItem = baseItem({
      source: "practice_drill",
      itemKey: "1a2b3c4d-5e6f-4a7b-8c9d-0e1f2a3b4c5d",
      title: "How do you prevent deadlocks?",
      description: "Scored below target in your latest practice drill.",
      dueAt: "2026-12-20T07:00:00Z",
      codingChallengeKey: null,
      practiceDrillId: "1a2b3c4d-5e6f-4a7b-8c9d-0e1f2a3b4c5d",
      practiceDrillSourceInterviewId: "11111111-1111-1111-1111-111111111111",
      practiceDrillSourceJobDescriptionId: null,
    });

    const normalized = normalizeReviewQueue(
      rawQueue(codingItem, {
        learningPlan: 0,
        quizMiss: 0,
        drill: 0,
        prepBank: 0,
        codingAttempt: 2,
        practiceDrill: 3,
      }),
    );
    expect(normalized.counts).toEqual({
      learningPlan: 0,
      quizMiss: 0,
      drill: 0,
      prepBank: 0,
      glossary: 0,
      explainBack: 0,
      codingAttempt: 2,
      practiceDrill: 3,
      total: 5,
    });
    expect(normalized.totalCount).toBe(5);
    expect(normalized.items[0]).toMatchObject({
      codingChallengeKey: "distinct-in-order",
      practiceDrillId: null,
      practiceDrillSourceInterviewId: null,
      practiceDrillSourceJobDescriptionId: null,
    });

    const missing = normalizeReviewQueue(rawQueue(codingItem, { quizMiss: 1 }));
    expect(missing.counts.codingAttempt).toBe(0);
    expect(missing.counts.practiceDrill).toBe(0);
    expect(missing.counts.total).toBe(1);

    const negative = normalizeReviewQueue(
      rawQueue(codingItem, { codingAttempt: -2, practiceDrill: 0 }),
    );
    expect(negative.counts.codingAttempt).toBe(0);
    expect(negative.counts.practiceDrill).toBe(0);

    const normalizedPractice = normalizeReviewQueue(rawQueue(practiceItem));
    expect(normalizedPractice.items[0]).toMatchObject({
      practiceDrillId: "1a2b3c4d-5e6f-4a7b-8c9d-0e1f2a3b4c5d",
      practiceDrillSourceInterviewId: "11111111-1111-1111-1111-111111111111",
      practiceDrillSourceJobDescriptionId: null,
      codingChallengeKey: null,
    });
    expect(reviewSourceLabel("coding_attempt")).toBe("Coding Lab");
    expect(reviewSourceLabel("practice_drill")).toBe("Practice drill");
    expect(formatReviewDueLabel(codingItem)).toBe("Attempted Dec 20, 2026");
    expect(formatReviewDueLabel(practiceItem)).toBe("Evaluated Dec 20, 2026");

    expect(
      formatReviewBreakdown({
        learningPlan: 1,
        quizMiss: 1,
        drill: 1,
        prepBank: 1,
        glossary: 1,
        explainBack: 1,
        codingAttempt: 2,
        practiceDrill: 3,
        total: 11,
      }),
    ).toBe(
      "1 learning plan · 1 quiz miss · 1 drill · 1 Prep Bank question · 1 glossary term · 1 explanation · 2 coding challenges · 3 practice drills",
    );
    expect(
      formatReviewBreakdown({
        learningPlan: 0,
        quizMiss: 0,
        drill: 0,
        prepBank: 0,
        explainBack: 1,
        codingAttempt: 1,
        practiceDrill: 1,
        total: 3,
      }),
    ).toBe("1 explanation · 1 coding challenge · 1 practice drill");
  });
});

describe("review history, glossary content and estimates", () => {
  it("reads hasReviewHistory and falls back to a scheduled next review for older payloads", () => {
    const base = { today: "2026-12-21", totalCount: 0, counts: {}, items: [] };
    expect(normalizeReviewQueue({ ...base, nextReviewAt: null, hasReviewHistory: false }).hasReviewHistory).toBe(false);
    expect(normalizeReviewQueue({ ...base, nextReviewAt: null, hasReviewHistory: true }).hasReviewHistory).toBe(true);
    expect(normalizeReviewQueue({ ...base, nextReviewAt: "2026-12-24T16:00:00Z" }).hasReviewHistory).toBe(true);
    expect(normalizeReviewQueue({ ...base, nextReviewAt: null }).hasReviewHistory).toBe(false);
    expect(normalizeReviewQueue(rawQueue(baseItem())).hasReviewHistory).toBe(true);
  });

  it("trims glossary content and drops it when the definition is blank", () => {
    const valid = normalizeReviewQueue(
      rawQueue(baseItem({ glossaryContent: { definition: " Waits without blocking. ", example: " " } })),
    );
    expect(valid.items[0].glossaryContent).toEqual({ definition: "Waits without blocking.", example: null });
    const blank = normalizeReviewQueue(rawQueue(baseItem({ glossaryContent: { definition: " " } })));
    expect(blank.items[0].glossaryContent).toBeNull();
  });

  it("estimates minutes only for in-place recall items", () => {
    expect(estimateReviewMinutes([])).toBeNull();
    expect(
      estimateReviewMinutes([
        { source: "drill" },
        { source: "prep_bank" },
        { source: "explain_back" },
        { source: "quiz_miss" },
        { source: "glossary" },
      ]),
    ).toBe(10);
    expect(estimateReviewMinutes([{ source: "drill" }, { source: "learning_plan" }])).toBeNull();
    expect(estimateReviewMinutes([{ source: "coding_attempt" }])).toBeNull();
  });

  it("orders in-place recall first, then learning plans, then other tools, keeping server order", () => {
    const ordered = orderReviewSession([
      { source: "learning_plan", id: 1 },
      { source: "coding_attempt", id: 2 },
      { source: "drill", id: 3 },
      { source: "practice_drill", id: 4 },
      { source: "quiz_miss", id: 5 },
      { source: "learning_plan", id: 6 },
    ]);
    expect(ordered.map((entry) => entry.id)).toEqual([3, 5, 1, 6, 2, 4]);
  });

  it("applies the session order when normalizing a queue", () => {
    const queue = normalizeReviewQueue({
      today: "2026-12-21",
      totalCount: 2,
      counts: { learningPlan: 1, quizMiss: 0, drill: 1, prepBank: 0, total: 2 },
      nextReviewAt: null,
      items: [
        { source: "learning_plan", itemKey: "plan", title: "Plan", dueAt: "2026-12-20T00:00:00Z" },
        { source: "drill", itemKey: "p:d", title: "Drill", dueAt: "2026-12-20T00:00:00Z" },
      ],
    });
    expect(queue.items.map((item) => item.itemKey)).toEqual(["p:d", "plan"]);
  });

  it("uses one rating label set for review", () => {
    expect(reviewRatingLabel("needs-practice")).toBe("Needs practice");
    expect(reviewRatingLabel("solid")).toBe("Solid");
    expect(reviewRatingLabel("strong")).toBe("Strong");
    expect(reviewRatingLabel("got-it")).toBe("Got it");
  });
});

describe("countReviewSources", () => {
  it("counts the given items by source, ignoring unknown sources", () => {
    const counts = countReviewSources([
      { source: "drill" },
      { source: "drill" },
      { source: "learning_plan" },
      { source: "glossary" },
      { source: "unknown" },
    ]);
    expect(counts).toMatchObject({ drill: 2, learningPlan: 1, glossary: 1, prepBank: 0, total: 4 });
    expect(formatReviewBreakdown(counts)).toBe("1 learning plan · 2 drills · 1 glossary term");
  });
});

describe("interleaveReviewSession", () => {
  const row = (source: string, competencyKey: string | null, key: string, profileKey: string | null = "p") => ({
    source,
    competencyKey,
    profileKey,
    key,
  });

  it("moves a learning plan item to the end when another shown item has its competency", () => {
    const ordered = interleaveReviewSession([
      row("drill", "async", "drill"),
      row("glossary", null, "term", null),
      row("learning_plan", "async", "plan-async"),
      row("learning_plan", "caching", "plan-caching"),
      row("coding_attempt", null, "coding"),
    ]);
    expect(ordered.map((item) => item.key)).toEqual([
      "drill",
      "term",
      "plan-caching",
      "coding",
      "plan-async",
    ]);
  });

  it("keeps the order when no competency repeats, and never drops an item", () => {
    const items = [row("drill", "async", "drill"), row("learning_plan", "caching", "plan")];
    expect(interleaveReviewSession(items).map((item) => item.key)).toEqual(["drill", "plan"]);
    // The same competency key in another Career Profile is another competency.
    const other = [row("drill", "async", "drill", "q"), row("learning_plan", "async", "plan")];
    expect(interleaveReviewSession(other).map((item) => item.key)).toEqual(["drill", "plan"]);
  });

  it("is applied when the queue is normalized", () => {
    const queue = normalizeReviewQueue({
      today: "2026-12-21",
      totalCount: 3,
      counts: { learningPlan: 2, quizMiss: 0, drill: 1, prepBank: 0, total: 3 },
      nextReviewAt: null,
      items: [
        baseItem({ source: "learning_plan", itemKey: "plan-1", title: "Async and concurrency" }),
        baseItem({
          source: "learning_plan",
          itemKey: "plan-2",
          competencyKey: "dotnet.consistency-idempotency",
          title: "Consistency",
        }),
        baseItem({ source: "drill", itemKey: "dotnet-backend-engineer:dotnet-async-threadpool", title: "Async drill" }),
      ],
    });
    expect(queue.items.map((item) => item.itemKey)).toEqual([
      "dotnet-backend-engineer:dotnet-async-threadpool",
      "plan-2",
      "plan-1",
    ]);
  });
});

describe("reviewItemHeadings", () => {
  it("prefixes the type only on items whose titles collide", () => {
    expect(
      reviewItemHeadings([
        { source: "glossary", title: "Async and concurrency" },
        { source: "drill", title: "Async all the way under load" },
        { source: "learning_plan", title: "async and `concurrency`" },
      ]),
    ).toEqual([
      "Term: Async and concurrency",
      "Async all the way under load",
      "Learning plan: async and `concurrency`",
    ]);
  });
});
