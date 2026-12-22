import { describe, expect, it } from "vitest";

import {
  answerLibraryAnswerCoachSourceLabel,
  answerLibraryDrillStatusLabel,
  answerLibraryKindLabel,
  answerLibraryRatingLabel,
  answerLibraryTabItems,
  normalizeAnswerLibrary,
} from "./types";

function validPrepItem(overrides: Record<string, unknown> = {}) {
  return {
    profileKey: "dotnet-backend-engineer",
    profileDisplayName: ".NET Backend Engineer",
    competencyKey: "dotnet.csharp-type-system",
    competencyDisplayName: "C# type system and language features",
    questionId: "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
    question: "Explain value and reference types.",
    answerDraft: "Draft answer.",
    rating: "needs-practice",
    saved: true,
    updatedAt: "2026-12-22T09:00:00Z",
    deepLink: "/drills?profile=dotnet-backend-engineer#prep-bank",
    ...overrides,
  };
}

function validDrillItem(overrides: Record<string, unknown> = {}) {
  return {
    drillId: "11111111-1111-1111-1111-111111111111",
    sourceKind: "interview",
    sourceInterviewId: "22222222-2222-2222-2222-222222222222",
    sourcePrepBriefId: null,
    profileKey: "dotnet-backend-engineer",
    profileDisplayName: ".NET Backend Engineer",
    competencyKey: "dotnet.csharp-type-system",
    competencyDisplayName: "C# type system and language features",
    question: "Explain boxing.",
    answer: "Boxing wraps a value type.",
    originalAnswer: "Original answer.",
    improvedAnswer: "Stronger answer.",
    status: "evaluated",
    updatedAt: "2026-12-22T08:00:00Z",
    deepLink: "/practice/11111111-1111-1111-1111-111111111111",
    sourceDeepLink: "/interviews/22222222-2222-2222-2222-222222222222#report-questions",
    ...overrides,
  };
}

function validInterviewItem(overrides: Record<string, unknown> = {}) {
  return {
    interviewId: "33333333-3333-3333-3333-333333333333",
    turnId: "44444444-4444-4444-4444-444444444444",
    sequence: 1,
    interviewStatus: "ended",
    profileKey: "dotnet-backend-engineer",
    profileDisplayName: ".NET Backend Engineer",
    competencyKey: "dotnet.csharp-type-system",
    competencyDisplayName: "C# type system and language features",
    question: "What is a record?",
    answer: "A concise reference type.",
    answeredAt: "2026-12-22T07:00:00Z",
    deepLink: "/interviews/33333333-3333-3333-3333-333333333333#review-44444444-4444-4444-4444-444444444444",
    ...overrides,
  };
}

function validCodingItem(overrides: Record<string, unknown> = {}) {
  return {
    attemptId: "55555555-5555-5555-5555-555555555555",
    challengeKey: "distinct-in-order",
    challengeTitle: "Distinct values in order",
    language: "csharp",
    profileKey: "dotnet-backend-engineer",
    profileDisplayName: ".NET Backend Engineer",
    status: "passed",
    passedTests: 4,
    totalTests: 4,
    createdAt: "2026-12-22T06:00:00Z",
    deepLink: "/coding?challenge=distinct-in-order#challenge-distinct-in-order",
    ...overrides,
  };
}

function validCoachItem(overrides: Record<string, unknown> = {}) {
  return {
    id: "66666666-6666-6666-6666-666666666666",
    source: "prep_bank",
    profileKey: "dotnet-backend-engineer",
    profileDisplayName: ".NET Backend Engineer",
    sourceItemId: "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
    competencyKey: "dotnet.csharp-type-system",
    competencyDisplayName: "C# type system and language features",
    question: "Explain async/await.",
    answer: "It pauses without blocking.",
    improvedAnswer: "It suspends the method.",
    evaluatedAt: "2026-12-22T05:00:00Z",
    deepLink: "/drills?profile=dotnet-backend-engineer#prep-bank",
    ...overrides,
  };
}

function payload(overrides: Record<string, unknown> = {}) {
  return {
    counts: { prepBank: 1, practiceDrill: 1, interview: 1, codingAttempt: 1, answerCoach: 1, total: 999 },
    prepBank: [validPrepItem()],
    practiceDrills: [validDrillItem()],
    interviewAnswers: [validInterviewItem()],
    codingAttempts: [validCodingItem()],
    answerCoach: [validCoachItem()],
    ...overrides,
  };
}

describe("normalizeAnswerLibrary", () => {
  it("returns null for non-plain objects", () => {
    class Custom {}

    expect(normalizeAnswerLibrary(null)).toBeNull();
    expect(normalizeAnswerLibrary(undefined)).toBeNull();
    expect(normalizeAnswerLibrary([])).toBeNull();
    expect(normalizeAnswerLibrary("payload")).toBeNull();
    expect(normalizeAnswerLibrary(42)).toBeNull();
    expect(normalizeAnswerLibrary(true)).toBeNull();
    expect(normalizeAnswerLibrary(() => payload())).toBeNull();
    expect(normalizeAnswerLibrary(new Date())).toBeNull();
    expect(normalizeAnswerLibrary(new Custom())).toBeNull();
    expect(normalizeAnswerLibrary(Object.assign(Object.create(null), payload()))).not.toBeNull();
  });

  it("normalizes a valid payload and drops unknown fields", () => {
    const result = normalizeAnswerLibrary(payload({ extra: "dropped" }));

    expect(result).not.toBeNull();
    expect(result).toEqual({
      counts: {
        prepBank: 1,
        practiceDrill: 1,
        interview: 1,
        codingAttempt: 1,
        answerCoach: 1,
        total: 5,
      },
      prepBank: [validPrepItem()],
      practiceDrills: [validDrillItem()],
      interviewAnswers: [validInterviewItem()],
      codingAttempts: [validCodingItem()],
      answerCoach: [validCoachItem()],
    });
    expect("extra" in (result as unknown as Record<string, unknown>)).toBe(false);
  });

  it("treats missing or non-array source arrays as empty", () => {
    const result = normalizeAnswerLibrary({
      counts: { prepBank: 3, practiceDrill: 4, interview: 5, codingAttempt: 6, answerCoach: 7, total: 25 },
      prepBank: null,
      practiceDrills: {},
      interviewAnswers: "nope",
      codingAttempts: 5,
      answerCoach: undefined,
    });

    expect(result).toEqual({
      counts: {
        prepBank: 3,
        practiceDrill: 4,
        interview: 5,
        codingAttempt: 6,
        answerCoach: 7,
        total: 25,
      },
      prepBank: [],
      practiceDrills: [],
      interviewAnswers: [],
      codingAttempts: [],
      answerCoach: [],
    });
  });

  it("uses valid payload counts, falls back for invalid counts and recomputes total", () => {
    const withFallback = normalizeAnswerLibrary(
      payload({
        counts: {
          prepBank: -1,
          practiceDrill: 1.5,
          interview: "3",
          codingAttempt: Number.NaN,
          answerCoach: Number.POSITIVE_INFINITY,
          total: 999,
        },
      }),
    );
    expect(withFallback?.counts).toEqual({
      prepBank: 1,
      practiceDrill: 1,
      interview: 1,
      codingAttempt: 1,
      answerCoach: 1,
      total: 5,
    });

    const missingCounts = normalizeAnswerLibrary(payload({ counts: null }));
    expect(missingCounts?.counts.total).toBe(5);
    expect(missingCounts?.counts.prepBank).toBe(1);

    const largeCounts = normalizeAnswerLibrary(
      payload({
        counts: { prepBank: 21, practiceDrill: 22, interview: 23, codingAttempt: 24, answerCoach: 25, total: 1 },
      }),
    );
    expect(largeCounts?.counts).toEqual({
      prepBank: 21,
      practiceDrill: 22,
      interview: 23,
      codingAttempt: 24,
      answerCoach: 25,
      total: 115,
    });
  });

  it("skips malformed entries without throwing", () => {
    const result = normalizeAnswerLibrary(
      payload({
        prepBank: [
          null,
          "x",
          validPrepItem({ profileKey: "   " }),
          validPrepItem({ question: "" }),
          validPrepItem({ deepLink: "" }),
          validPrepItem({ rating: "solid" }),
          validPrepItem({ rating: undefined }),
          validPrepItem({ answerDraft: 5 }),
          validPrepItem({ saved: "yes" }),
          validPrepItem({ updatedAt: "not-a-date" }),
          validPrepItem({ updatedAt: "" }),
          validPrepItem({ questionId: 7 }),
        ],
        practiceDrills: [
          validDrillItem({ sourceKind: "other" }),
          validDrillItem({ status: "ready" }),
          validDrillItem({ sourceInterviewId: 5 }),
          validDrillItem({ sourcePrepBriefId: 5 }),
          validDrillItem({ originalAnswer: 5 }),
          validDrillItem({ improvedAnswer: {} }),
          validDrillItem({ sourceDeepLink: 5 }),
          validDrillItem({ answer: "   " }),
          validDrillItem({ question: "" }),
          validDrillItem({ updatedAt: "bad" }),
        ],
        interviewAnswers: [
          validInterviewItem({ sequence: 0 }),
          validInterviewItem({ sequence: -1 }),
          validInterviewItem({ sequence: 1.5 }),
          validInterviewItem({ interviewStatus: "done" }),
          validInterviewItem({ answer: "" }),
          validInterviewItem({ answeredAt: "bad" }),
          validInterviewItem({ deepLink: " " }),
        ],
        codingAttempts: [
          validCodingItem({ language: "java" }),
          validCodingItem({ status: "compiled" }),
          validCodingItem({ passedTests: -1 }),
          validCodingItem({ passedTests: 1.5 }),
          validCodingItem({ totalTests: "4" }),
          validCodingItem({ challengeTitle: "" }),
          validCodingItem({ createdAt: "not-a-date" }),
          validCodingItem({ deepLink: "" }),
        ],
        answerCoach: [
          validCoachItem({ source: "other" }),
          validCoachItem({ improvedAnswer: null }),
          validCoachItem({ improvedAnswer: 5 }),
          validCoachItem({ answer: "" }),
          validCoachItem({ competencyDisplayName: "   " }),
          validCoachItem({ evaluatedAt: "" }),
          validCoachItem({ id: null }),
        ],
      }),
    );

    expect(result?.prepBank).toEqual([]);
    expect(result?.practiceDrills).toEqual([]);
    expect(result?.interviewAnswers).toEqual([]);
    expect(result?.codingAttempts).toEqual([]);
    expect(result?.answerCoach).toEqual([]);
  });

  it("allows empty drafts and improved answers only where permitted", () => {
    const result = normalizeAnswerLibrary(
      payload({
        prepBank: [validPrepItem({ answerDraft: "", rating: null })],
        answerCoach: [validCoachItem({ improvedAnswer: "" })],
      }),
    );

    expect(result?.prepBank[0].answerDraft).toBe("");
    expect(result?.prepBank[0].rating).toBeNull();
    expect(result?.answerCoach[0].improvedAnswer).toBe("");
  });

  it("accepts only valid ratings and source enums", () => {
    const ratings = normalizeAnswerLibrary(
      payload({
        prepBank: [
          validPrepItem({ questionId: "a", rating: "needs-practice" }),
          validPrepItem({ questionId: "b", rating: "got-it" }),
          validPrepItem({ questionId: "c", rating: null }),
        ],
      }),
    );
    expect(ratings?.prepBank.map((item) => item.rating)).toEqual([
      "needs-practice",
      "got-it",
      null,
    ]);

    const interviewStatuses = [
      "ready",
      "active",
      "paused",
      "interrupted",
      "expired",
      "ended",
      "abandoned",
    ];
    const interviews = normalizeAnswerLibrary(
      payload({
        interviewAnswers: interviewStatuses.map((status, index) =>
          validInterviewItem({ turnId: `turn-${index}`, interviewStatus: status }),
        ),
      }),
    );
    expect(interviews?.interviewAnswers.map((item) => item.interviewStatus)).toEqual(
      interviewStatuses,
    );

    const codingStatuses = ["passed", "failed", "compile_error", "runtime_error", "timeout"];
    const coding = normalizeAnswerLibrary(
      payload({
        codingAttempts: codingStatuses.map((status, index) =>
          validCodingItem({
            attemptId: `attempt-${index}`,
            language: index % 2 === 0 ? "csharp" : "python",
            status,
            passedTests: index,
          }),
        ),
      }),
    );
    expect(coding?.codingAttempts.map((item) => item.status)).toEqual(codingStatuses);
    expect(coding?.codingAttempts.map((item) => item.language)).toEqual([
      "csharp",
      "python",
      "csharp",
      "python",
      "csharp",
    ]);

    const drillEnums = normalizeAnswerLibrary(
      payload({
        practiceDrills: [
          validDrillItem({ drillId: "d1", sourceKind: "interview", status: "answered" }),
          validDrillItem({ drillId: "d2", sourceKind: "prep_brief", status: "evaluated" }),
        ],
      }),
    );
    expect(drillEnums?.practiceDrills.map((item) => [item.sourceKind, item.status])).toEqual([
      ["interview", "answered"],
      ["prep_brief", "evaluated"],
    ]);

    const coachSources = normalizeAnswerLibrary(
      payload({
        answerCoach: [
          validCoachItem({ id: "c1", source: "prep_bank" }),
          validCoachItem({ id: "c2", source: "interview_drill" }),
        ],
      }),
    );
    expect(coachSources?.answerCoach.map((item) => item.source)).toEqual([
      "prep_bank",
      "interview_drill",
    ]);
  });

  it("normalizes empty optional strings to null for nullable previews and links", () => {
    const result = normalizeAnswerLibrary(
      payload({
        practiceDrills: [
          validDrillItem({
            drillId: "d1",
            sourceInterviewId: "",
            sourcePrepBriefId: "   ",
            originalAnswer: null,
            improvedAnswer: "",
            sourceDeepLink: "  ",
          }),
          validDrillItem({
            drillId: "d2",
            sourceKind: "prep_brief",
            sourceInterviewId: null,
            sourcePrepBriefId: "brief-1",
            originalAnswer: "  kept  ",
            improvedAnswer: "improved",
            sourceDeepLink: "/job-descriptions/j1#prep-brief",
          }),
        ],
      }),
    );

    expect(result?.practiceDrills[0]).toMatchObject({
      sourceInterviewId: null,
      sourcePrepBriefId: null,
      originalAnswer: null,
      improvedAnswer: null,
      sourceDeepLink: null,
    });
    expect(result?.practiceDrills[1]).toMatchObject({
      sourceInterviewId: null,
      sourcePrepBriefId: "brief-1",
      originalAnswer: "  kept  ",
      improvedAnswer: "improved",
      sourceDeepLink: "/job-descriptions/j1#prep-brief",
    });
  });

  it("keeps the first valid duplicate per source identity", () => {
    const result = normalizeAnswerLibrary(
      payload({
        prepBank: [
          validPrepItem({ question: "First" }),
          validPrepItem({ question: "Second" }),
          validPrepItem({ profileKey: "ai-engineer", question: "Other profile" }),
        ],
        practiceDrills: [
          validDrillItem({ question: "First drill" }),
          validDrillItem({ question: "Second drill" }),
        ],
        interviewAnswers: [
          validInterviewItem({ question: "First turn" }),
          validInterviewItem({ question: "Second turn" }),
          validInterviewItem({ turnId: "other-turn", question: "Other turn" }),
        ],
        codingAttempts: [
          validCodingItem({ challengeTitle: "First attempt" }),
          validCodingItem({ challengeTitle: "Second attempt" }),
        ],
        answerCoach: [
          validCoachItem({ question: "First coach" }),
          validCoachItem({ question: "Second coach" }),
        ],
      }),
    );

    expect(result?.prepBank.map((item) => item.question)).toEqual([
      "First",
      "Other profile",
    ]);
    expect(result?.practiceDrills.map((item) => item.question)).toEqual(["First drill"]);
    expect(result?.interviewAnswers.map((item) => item.question)).toEqual([
      "First turn",
      "Other turn",
    ]);
    expect(result?.codingAttempts.map((item) => item.challengeTitle)).toEqual(["First attempt"]);
    expect(result?.answerCoach.map((item) => item.question)).toEqual(["First coach"]);
  });

  it("never throws on malformed structures", () => {
    expect(() =>
      normalizeAnswerLibrary({
        counts: [],
        prepBank: [{ nested: { get profileKey() { throw new Error("boom"); } } }],
        practiceDrills: [{ drillId: ["x"] }],
        interviewAnswers: [[validInterviewItem()]],
        codingAttempts: "bad",
        answerCoach: { id: "x" },
      }),
    ).not.toThrow();
  });
});

describe("answer library labels", () => {
  it("pins the source tab order and labels", () => {
    expect(
      answerLibraryTabItems({
        prepBank: 2,
        practiceDrill: 3,
        interview: 4,
        codingAttempt: 5,
        answerCoach: 6,
        total: 20,
      }),
    ).toEqual([
      { value: "all", label: "All (20)" },
      { value: "prep_bank", label: "Prep Bank (2)" },
      { value: "practice_drill", label: "Practice Drills (3)" },
      { value: "interview", label: "Interviews (4)" },
      { value: "coding_attempt", label: "Coding Lab (5)" },
      { value: "answer_coach", label: "AI feedback (6)" },
    ]);
  });

  it("maps kind labels including both AI feedback sources", () => {
    expect(answerLibraryKindLabel("prep_bank")).toBe("Prep Bank");
    expect(answerLibraryKindLabel("practice_drill")).toBe("Practice drill");
    expect(answerLibraryKindLabel("interview")).toBe("Interview answer");
    expect(answerLibraryKindLabel("coding_attempt")).toBe("Coding Lab attempt");
    expect(answerLibraryKindLabel("answer_coach")).toBe("AI feedback (Prep Bank)");
    expect(answerLibraryKindLabel("answer_coach", "prep_bank")).toBe("AI feedback (Prep Bank)");
    expect(answerLibraryKindLabel("answer_coach", "interview_drill")).toBe(
      "AI feedback (Interview Drill)",
    );
  });

  it("maps rating, drill status and answer-coach source labels", () => {
    expect(answerLibraryRatingLabel("needs-practice")).toBe("Needs practice");
    expect(answerLibraryRatingLabel("got-it")).toBe("Got it");
    expect(answerLibraryRatingLabel(null)).toBe("Not rated");
    expect(answerLibraryDrillStatusLabel("answered")).toBe("Answered");
    expect(answerLibraryDrillStatusLabel("evaluated")).toBe("Evaluated");
    expect(answerLibraryAnswerCoachSourceLabel("prep_bank")).toBe("Prep Bank");
    expect(answerLibraryAnswerCoachSourceLabel("interview_drill")).toBe("Interview Drill");
  });
});
