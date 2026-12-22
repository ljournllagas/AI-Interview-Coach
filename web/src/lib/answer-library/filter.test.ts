import { describe, expect, it } from "vitest";

import type {
  AnswerLibraryData,
  AnswerLibraryPracticeDrillItem,
  AnswerLibraryPrepBankItem,
} from "./types";
import {
  answerLibraryCompetencyAll,
  answerLibraryCompetencyOptions,
  buildAnswerLibraryEntries,
  filterAnswerLibraryEntries,
} from "./filter";

const prepItem: AnswerLibraryPrepBankItem = {
  profileKey: "dotnet-backend-engineer",
  profileDisplayName: ".NET Backend Engineer",
  competencyKey: "dotnet.csharp-type-system",
  competencyDisplayName: "C# type system and language features",
  questionId: "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
  question: "Explain value and reference types.",
  answerDraft: "Value types live on the stack.",
  rating: "needs-practice",
  saved: true,
  updatedAt: "2026-12-22T09:00:00Z",
  deepLink: "/drills?profile=dotnet-backend-engineer#prep-bank",
};

const prepItemSecond: AnswerLibraryPrepBankItem = {
  ...prepItem,
  questionId: "dotnet-backend-engineer:dotnet.csharp-type-system:mid:1",
  question: "Explain boxing and unboxing.",
  answerDraft: "A reference type points to the heap.",
  updatedAt: "2026-12-20T09:00:00Z",
};

const drillAnswered: AnswerLibraryPracticeDrillItem = {
  drillId: "drill-1",
  sourceKind: "interview",
  sourceInterviewId: "interview-1",
  sourcePrepBriefId: null,
  profileKey: "ai-engineer",
  profileDisplayName: "AI Engineer",
  competencyKey: "ai.retrieval-search",
  competencyDisplayName: "Retrieval and search",
  question: "How does hybrid retrieval work?",
  answer: "It combines keyword and vector search.",
  originalAnswer: null,
  improvedAnswer: null,
  status: "answered",
  updatedAt: "2026-12-21T09:00:00Z",
  deepLink: "/practice/drill-1",
  sourceDeepLink: "/interviews/interview-1#report-questions",
};

const drillEvaluated: AnswerLibraryPracticeDrillItem = {
  ...drillAnswered,
  drillId: "drill-2",
  sourceKind: "prep_brief",
  sourceInterviewId: null,
  sourcePrepBriefId: "brief-1",
  competencyKey: "prep-brief",
  competencyDisplayName: "Prep brief question",
  question: "Prep brief question about caching.",
  answer: "Cache at the edge.",
  originalAnswer: "Original answer text.",
  improvedAnswer: "Stronger answer with invalidation.",
  status: "evaluated",
  updatedAt: "2026-12-19T09:00:00Z",
  deepLink: "/practice/drill-2",
  sourceDeepLink: "/job-descriptions/job-1#prep-brief",
};

const data: AnswerLibraryData = {
  counts: {
    prepBank: 2,
    practiceDrill: 2,
    interview: 1,
    codingAttempt: 1,
    answerCoach: 1,
    total: 7,
  },
  prepBank: [prepItem, prepItemSecond],
  practiceDrills: [drillAnswered, drillEvaluated],
  interviewAnswers: [
    {
      interviewId: "interview-1",
      turnId: "turn-1",
      sequence: 2,
      interviewStatus: "ended",
      profileKey: "dotnet-backend-engineer",
      profileDisplayName: ".NET Backend Engineer",
      competencyKey: "dotnet.async-concurrency",
      competencyDisplayName: "Async and concurrency",
      question: "What is a deadlock?",
      answer: "A cycle of waiting threads.",
      answeredAt: "2026-12-18T09:00:00Z",
      deepLink: "/interviews/interview-1#review-turn-1",
    },
  ],
  codingAttempts: [
    {
      attemptId: "attempt-1",
      challengeKey: "distinct-in-order",
      challengeTitle: "Distinct values in order",
      language: "csharp",
      profileKey: "dotnet-backend-engineer",
      profileDisplayName: ".NET Backend Engineer",
      status: "passed",
      passedTests: 4,
      totalTests: 4,
      createdAt: "2026-12-17T09:00:00Z",
      deepLink: "/coding?challenge=distinct-in-order#challenge-distinct-in-order",
    },
  ],
  answerCoach: [
    {
      id: "coach-1",
      source: "interview_drill",
      profileKey: "ai-engineer",
      profileDisplayName: "AI Engineer",
      sourceItemId: "drill-1",
      competencyKey: "ai.retrieval-search",
      competencyDisplayName: "Retrieval and search",
      question: "How does hybrid retrieval work?",
      answer: "It combines keyword and vector search.",
      improvedAnswer: "Improved hybrid retrieval answer.",
      evaluatedAt: "2026-12-16T09:00:00Z",
      deepLink: "/drills?profile=ai-engineer&drill=drill-1",
    },
  ],
};

describe("buildAnswerLibraryEntries", () => {
  it("emits entries in fixed source order with stable keys and timestamps", () => {
    const entries = buildAnswerLibraryEntries(data);

    expect(entries.map((entry) => entry.source)).toEqual([
      "prep_bank",
      "prep_bank",
      "practice_drill",
      "practice_drill",
      "interview",
      "coding_attempt",
      "answer_coach",
    ]);
    expect(entries.map((entry) => entry.key)).toEqual([
      "prep_bank:dotnet-backend-engineer:dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
      "prep_bank:dotnet-backend-engineer:dotnet-backend-engineer:dotnet.csharp-type-system:mid:1",
      "practice_drill:drill-1",
      "practice_drill:drill-2",
      "interview:interview-1:turn-1",
      "coding_attempt:attempt-1",
      "answer_coach:coach-1",
    ]);
    expect(entries.map((entry) => entry.timestamp)).toEqual([
      "2026-12-22T09:00:00Z",
      "2026-12-20T09:00:00Z",
      "2026-12-21T09:00:00Z",
      "2026-12-19T09:00:00Z",
      "2026-12-18T09:00:00Z",
      "2026-12-17T09:00:00Z",
      "2026-12-16T09:00:00Z",
    ]);
  });

  it("uses null competency for coding entries and keeps the source item", () => {
    const entries = buildAnswerLibraryEntries(data);
    const coding = entries.find((entry) => entry.source === "coding_attempt");

    expect(coding).toMatchObject({
      competencyKey: null,
      competencyDisplayName: null,
      title: "Distinct values in order",
      deepLink: "/coding?challenge=distinct-in-order#challenge-distinct-in-order",
    });
    expect(coding?.item).toBe(data.codingAttempts[0]);
  });

  it("keeps the prep-brief competency key and display name", () => {
    const entries = buildAnswerLibraryEntries(data);
    const prepBriefEntry = entries.find(
      (entry) => entry.source === "practice_drill" && entry.key === "practice_drill:drill-2",
    );

    expect(prepBriefEntry?.competencyKey).toBe("prep-brief");
    expect(prepBriefEntry?.competencyDisplayName).toBe("Prep brief question");
    expect(prepBriefEntry?.title).toBe("Prep brief question about caching.");
  });

  it("does not mutate the normalized data", () => {
    const snapshot = JSON.stringify(data);

    buildAnswerLibraryEntries(data);

    expect(JSON.stringify(data)).toBe(snapshot);
  });
});

describe("answerLibraryCompetencyOptions", () => {
  it("returns unique competency options sorted by label then value", () => {
    const options = answerLibraryCompetencyOptions(buildAnswerLibraryEntries(data));

    expect(options).toEqual([
      {
        value: "dotnet-backend-engineer:dotnet.async-concurrency",
        label: "Async and concurrency - .NET Backend Engineer",
      },
      {
        value: "dotnet-backend-engineer:dotnet.csharp-type-system",
        label: "C# type system and language features - .NET Backend Engineer",
      },
      {
        value: "ai-engineer:prep-brief",
        label: "Prep brief question - AI Engineer",
      },
      {
        value: "ai-engineer:ai.retrieval-search",
        label: "Retrieval and search - AI Engineer",
      },
    ]);
  });

  it("deduplicates identical competency values keeping the first and skips null competencies", () => {
    const entries = buildAnswerLibraryEntries(data);
    const duplicated = [...entries, entries[0], entries[5]];
    const options = answerLibraryCompetencyOptions(duplicated);

    expect(options).toHaveLength(4);
    expect(options.filter((option) => option.value === "ai-engineer:ai.retrieval-search")).toHaveLength(1);
  });
});

describe("filterAnswerLibraryEntries", () => {
  it("defaults to all sources, all competencies and recent-first order without mutating inputs", () => {
    const entries = buildAnswerLibraryEntries(data);
    const originalOrder = entries.map((entry) => entry.key);

    const result = filterAnswerLibraryEntries(entries);

    expect(result).not.toBe(entries);
    expect(result.map((entry) => entry.key)).toEqual([
      "prep_bank:dotnet-backend-engineer:dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
      "practice_drill:drill-1",
      "prep_bank:dotnet-backend-engineer:dotnet-backend-engineer:dotnet.csharp-type-system:mid:1",
      "practice_drill:drill-2",
      "interview:interview-1:turn-1",
      "coding_attempt:attempt-1",
      "answer_coach:coach-1",
    ]);
    expect(entries.map((entry) => entry.key)).toEqual(originalOrder);
  });

  it("filters by source", () => {
    const entries = buildAnswerLibraryEntries(data);

    expect(filterAnswerLibraryEntries(entries, { source: "practice_drill" }).map((entry) => entry.key)).toEqual([
      "practice_drill:drill-1",
      "practice_drill:drill-2",
    ]);
    expect(filterAnswerLibraryEntries(entries, { source: "answer_coach" }).map((entry) => entry.key)).toEqual([
      "answer_coach:coach-1",
    ]);
  });

  it("filters by composite competency and excludes null-competency coding entries", () => {
    const entries = buildAnswerLibraryEntries(data);

    expect(
      filterAnswerLibraryEntries(entries, { competency: "ai-engineer:ai.retrieval-search" }).map(
        (entry) => entry.key,
      ),
    ).toEqual(["practice_drill:drill-1", "answer_coach:coach-1"]);
    expect(
      filterAnswerLibraryEntries(entries, { competency: "ai-engineer:prep-brief" }).map(
        (entry) => entry.key,
      ),
    ).toEqual(["practice_drill:drill-2"]);
    expect(
      filterAnswerLibraryEntries(entries, {
        competency: `${answerLibraryCompetencyAll}-not-real`,
      }),
    ).toEqual([]);
    expect(
      filterAnswerLibraryEntries(buildAnswerLibraryEntries({
        ...data,
        practiceDrills: [],
        answerCoach: [],
      }), { competency: "dotnet-backend-engineer:dotnet.csharp-type-system" }).map(
        (entry) => entry.key,
      ),
    ).toEqual([
      "prep_bank:dotnet-backend-engineer:dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
      "prep_bank:dotnet-backend-engineer:dotnet-backend-engineer:dotnet.csharp-type-system:mid:1",
    ]);
  });

  it("matches query case-insensitively as a literal substring across allowed fields only", () => {
    const entries = buildAnswerLibraryEntries(data);

    expect(filterAnswerLibraryEntries(entries, { query: "  BOXING " }).map((entry) => entry.key)).toEqual([
      "prep_bank:dotnet-backend-engineer:dotnet-backend-engineer:dotnet.csharp-type-system:mid:1",
    ]);
    expect(filterAnswerLibraryEntries(entries, { query: "on the stack" }).map((entry) => entry.key)).toEqual([
      "prep_bank:dotnet-backend-engineer:dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
    ]);
    expect(filterAnswerLibraryEntries(entries, { query: "original answer" }).map((entry) => entry.key)).toEqual([
      "practice_drill:drill-2",
    ]);
    expect(filterAnswerLibraryEntries(entries, { query: "invalidation" }).map((entry) => entry.key)).toEqual([
      "practice_drill:drill-2",
    ]);
    expect(filterAnswerLibraryEntries(entries, { query: "cycle of waiting" }).map((entry) => entry.key)).toEqual([
      "interview:interview-1:turn-1",
    ]);
    expect(filterAnswerLibraryEntries(entries, { query: "improved hybrid" }).map((entry) => entry.key)).toEqual([
      "answer_coach:coach-1",
    ]);
    expect(filterAnswerLibraryEntries(entries, { query: "retrieval and search" }).map((entry) => entry.key)).toEqual([
      "practice_drill:drill-1",
      "answer_coach:coach-1",
    ]);
    expect(filterAnswerLibraryEntries(entries, { query: "prep brief question" }).map((entry) => entry.key)).toEqual([
      "practice_drill:drill-2",
    ]);
    expect(filterAnswerLibraryEntries(entries, { query: "2026-12-22" })).toEqual([]);
    expect(filterAnswerLibraryEntries(entries, { query: "coding_attempt" })).toEqual([]);
    expect(filterAnswerLibraryEntries(entries, { query: ".*" })).toEqual([]);
    expect(filterAnswerLibraryEntries(entries, { query: "   " })).toHaveLength(entries.length);
  });

  it("sorts oldest first and breaks timestamp ties by key ordinal", () => {
    const entries = buildAnswerLibraryEntries(data);

    expect(filterAnswerLibraryEntries(entries, { sort: "oldest" }).map((entry) => entry.key)).toEqual([
      "answer_coach:coach-1",
      "coding_attempt:attempt-1",
      "interview:interview-1:turn-1",
      "practice_drill:drill-2",
      "prep_bank:dotnet-backend-engineer:dotnet-backend-engineer:dotnet.csharp-type-system:mid:1",
      "practice_drill:drill-1",
      "prep_bank:dotnet-backend-engineer:dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
    ]);

    const tied = [
      {
        ...entries[0],
        key: "b-key",
        timestamp: "2026-12-22T09:00:00Z",
      },
      {
        ...entries[0],
        key: "a-key",
        timestamp: "2026-12-22T09:00:00Z",
      },
      {
        ...entries[0],
        key: "invalid-date",
        timestamp: "not-a-date",
      },
    ];
    expect(filterAnswerLibraryEntries(tied, { sort: "recent" }).map((entry) => entry.key)).toEqual([
      "a-key",
      "b-key",
      "invalid-date",
    ]);
    expect(filterAnswerLibraryEntries(tied, { sort: "oldest" }).map((entry) => entry.key)).toEqual([
      "invalid-date",
      "a-key",
      "b-key",
    ]);
  });

  it("does not mutate the filter object or input entries", () => {
    const entries = buildAnswerLibraryEntries(data);
    const filters = { source: "prep_bank" as const, query: "type" };
    const snapshot = JSON.stringify(entries);
    const filtersSnapshot = JSON.stringify(filters);

    const result = filterAnswerLibraryEntries(entries, filters);

    expect(result).toHaveLength(2);
    expect(JSON.stringify(entries)).toBe(snapshot);
    expect(JSON.stringify(filters)).toBe(filtersSnapshot);
  });
});
