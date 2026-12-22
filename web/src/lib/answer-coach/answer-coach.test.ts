// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";

import { loadAnswerCoachEvaluations, requestAnswerCoachFeedback } from "./client";
import {
  AnswerCoachAnswerMaxLength,
  answerCoachEvaluationKey,
  normalizeAnswerCoachEvaluations,
  parseAnswerCoachEvaluation,
} from "./types";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

function validEvaluation(overrides: Record<string, unknown> = {}) {
  return {
    id: "evaluation-1",
    source: "prep_bank",
    profileKey: "dotnet-backend-engineer",
    profileVersion: 3,
    sourceItemId: "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
    competencyKey: "dotnet.csharp-type-system",
    competencyDisplayName: "C# type system",
    question: "Explain boxing and unboxing.",
    targetLevel: "junior",
    judgedLevel: "junior",
    answer: "Boxing allocates on the heap.",
    answerId: "11111111-1111-1111-1111-111111111111",
    evaluatedAt: "2026-12-22T01:00:00.000Z",
    updatedAt: "2026-12-22T01:00:00.000Z",
    feedback: {
      dimensions: [
        {
          key: "technical_accuracy",
          displayName: "Technical Accuracy",
          score: 8,
          assessed: true,
          evidence: "Mentions the heap allocation.",
        },
      ],
      strengths: ["Clear explanation."],
      weaknesses: ["Misses unboxing cost."],
      improvedAnswer: "A stronger answer.",
    },
    ...overrides,
  };
}

beforeEach(() => {
  apiFetchMock.mockReset();
});

describe("answer coach types", () => {
  it("pins the max length and evaluation key format", () => {
    expect(AnswerCoachAnswerMaxLength).toBe(2000);
    expect(answerCoachEvaluationKey("prep_bank", "dotnet-backend-engineer", "q")).toBe(
      "prep_bank:dotnet-backend-engineer:q",
    );
  });

  it("normalizes a valid array into a map keyed by source, profile and item", () => {
    const map = normalizeAnswerCoachEvaluations([validEvaluation()]);

    expect(Object.keys(map)).toEqual([
      "prep_bank:dotnet-backend-engineer:dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
    ]);
    expect(map["prep_bank:dotnet-backend-engineer:dotnet-backend-engineer:dotnet.csharp-type-system:junior:1"]).toMatchObject({
      id: "evaluation-1",
      feedback: { strengths: ["Clear explanation."] },
    });
  });

  it("returns an empty map for non-array payloads", () => {
    expect(normalizeAnswerCoachEvaluations(null)).toEqual({});
    expect(normalizeAnswerCoachEvaluations({})).toEqual({});
    expect(normalizeAnswerCoachEvaluations("text")).toEqual({});
    expect(normalizeAnswerCoachEvaluations(12)).toEqual({});
  });

  it("skips malformed rows and rejects non-plain objects", () => {
    const rows = [
      validEvaluation(),
      null,
      [],
      "row",
      7,
      new Date(),
      validEvaluation({ source: "unknown" }),
      validEvaluation({ source: null }),
      validEvaluation({ id: "" }),
      validEvaluation({ profileKey: "   " }),
      validEvaluation({ profileVersion: -1 }),
      validEvaluation({ profileVersion: 1.5 }),
      validEvaluation({ profileVersion: "3" }),
      validEvaluation({ sourceItemId: 4 }),
      validEvaluation({ competencyKey: "" }),
      validEvaluation({ competencyDisplayName: null }),
      validEvaluation({ question: "" }),
      validEvaluation({ targetLevel: "" }),
      validEvaluation({ judgedLevel: "" }),
      validEvaluation({ answer: "" }),
      validEvaluation({ answerId: "" }),
      validEvaluation({ evaluatedAt: "not-a-date" }),
      validEvaluation({ updatedAt: "" }),
      validEvaluation({ feedback: null }),
      validEvaluation({ feedback: "text" }),
      validEvaluation({
        feedback: {
          dimensions: [],
          strengths: [],
          weaknesses: [],
          improvedAnswer: "Better.",
        },
      }),
      validEvaluation({
        feedback: {
          dimensions: [{ key: "technical_accuracy", displayName: "Technical Accuracy", score: 8, assessed: true, evidence: "Evidence." }],
          strengths: [],
          weaknesses: [],
          improvedAnswer: 5,
        },
      }),
      validEvaluation({ answer: "second" }),
    ];

    const map = normalizeAnswerCoachEvaluations(rows);

    expect(Object.values(map)).toHaveLength(1);
    expect(Object.values(map)[0].answer).toBe("Boxing allocates on the heap.");
  });

  it("filters invalid dimensions and keeps empty-allowed dimension and feedback fields", () => {
    const map = normalizeAnswerCoachEvaluations([
      validEvaluation({
        answerId: "row-1",
        feedback: {
          dimensions: [
            { key: "technical_accuracy", displayName: "Technical Accuracy", score: null, assessed: false, evidence: "" },
            { key: "another_dimension", displayName: "Another Dimension", score: 7.5, assessed: true, evidence: "   " },
            { key: "", displayName: "Missing key", score: 8, assessed: true, evidence: "Evidence." },
            { key: "empty_display", displayName: " ", score: 8, assessed: true, evidence: "Evidence." },
            { key: "string_score", displayName: "String score", score: "8", assessed: true, evidence: "Evidence." },
            { key: "nan_score", displayName: "NaN score", score: Number.NaN, assessed: true, evidence: "Evidence." },
            { key: "infinity_score", displayName: "Infinity score", score: Number.POSITIVE_INFINITY, assessed: true, evidence: "Evidence." },
            { key: "bad_assessed", displayName: "Bad assessed", score: 8, assessed: "yes", evidence: "Evidence." },
            { key: "bad_evidence", displayName: "Bad evidence", score: 8, assessed: true, evidence: null },
          ],
          strengths: ["Kept.", 5, null, "Also kept."],
          weaknesses: ["Weak.", false],
          improvedAnswer: "",
        },
      }),
    ]);

    const row = Object.values(map)[0];
    expect(row.answerId).toBe("row-1");
    expect(row.feedback.dimensions).toEqual([
      { key: "technical_accuracy", displayName: "Technical Accuracy", score: null, assessed: false, evidence: "" },
      { key: "another_dimension", displayName: "Another Dimension", score: 7.5, assessed: true, evidence: "   " },
    ]);
    expect(row.feedback.strengths).toEqual(["Kept.", "Also kept."]);
    expect(row.feedback.weaknesses).toEqual(["Weak."]);
    expect(row.feedback.improvedAnswer).toBe("");
  });

  it("keeps the first occurrence for duplicate evaluation keys", () => {
    const map = normalizeAnswerCoachEvaluations([
      validEvaluation({ id: "first", answer: "First." }),
      validEvaluation({ id: "second", answer: "Second." }),
    ]);

    const rows = Object.values(map);
    expect(rows).toHaveLength(1);
    expect(rows[0].id).toBe("first");
  });

  it("parses a single evaluation defensively", () => {
    expect(parseAnswerCoachEvaluation(validEvaluation())).toMatchObject({ id: "evaluation-1" });
    expect(parseAnswerCoachEvaluation(validEvaluation({ profileVersion: Number.NaN }))).toBeNull();
    expect(parseAnswerCoachEvaluation(null)).toBeNull();
    expect(parseAnswerCoachEvaluation([])).toBeNull();
    expect(parseAnswerCoachEvaluation("text")).toBeNull();
  });
});

describe("answer coach client", () => {
  it("loads evaluations and normalizes the array", async () => {
    apiFetchMock.mockResolvedValue([validEvaluation()]);

    const result = await loadAnswerCoachEvaluations();

    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/answer-coach/evaluations");
    expect(result["prep_bank:dotnet-backend-engineer:dotnet-backend-engineer:dotnet.csharp-type-system:junior:1"])
      .toMatchObject({ id: "evaluation-1" });
  });

  it.each([{ not: "array" }, null, "text", 4])(
    "throws for a non-array load payload %j",
    async (payload) => {
      apiFetchMock.mockResolvedValue(payload);

      await expect(loadAnswerCoachEvaluations()).rejects.toThrow("Invalid answer coach response.");
    },
  );

  it("posts a Prep Bank request without question and validates the response", async () => {
    const row = validEvaluation({
      answer: "Saved draft.",
      answerId: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
    });
    apiFetchMock.mockResolvedValue(row);

    const result = await requestAnswerCoachFeedback(
      "prep_bank",
      "dotnet-backend-engineer",
      "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
      {
        answerId: "AAAAAAAA-AAAA-AAAA-AAAA-AAAAAAAAAAAA",
        answer: "Saved draft.",
        question: "Ignored question.",
      },
    );

    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/answer-coach/prep-bank/dotnet-backend-engineer/dotnet-backend-engineer%3Adotnet.csharp-type-system%3Ajunior%3A1/evaluations",
      {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          answerId: "AAAAAAAA-AAAA-AAAA-AAAA-AAAAAAAAAAAA",
          answer: "Saved draft.",
        }),
      },
    );
    expect(result.answerId).toBe("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
  });

  it("posts an Interview Drill request with question and accepts a case-insensitive answer id", async () => {
    apiFetchMock.mockResolvedValue(
      validEvaluation({
        source: "interview_drill",
        profileKey: "ai-engineer",
        sourceItemId: "ai-rag-retrieval-quality",
        answerId: "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
      }),
    );

    await requestAnswerCoachFeedback("interview_drill", "ai-engineer", "ai-rag-retrieval-quality", {
      answerId: "BBBBBBBB-BBBB-BBBB-BBBB-BBBBBBBBBBBB",
      answer: "Drill answer.",
      question: "Drill question?",
    });

    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/answer-coach/interview-drills/ai-engineer/ai-rag-retrieval-quality/evaluations",
      {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          answerId: "BBBBBBBB-BBBB-BBBB-BBBB-BBBBBBBBBBBB",
          answer: "Drill answer.",
          question: "Drill question?",
        }),
      },
    );
  });

  it.each([
    ["source", validEvaluation({ source: "interview_drill" })],
    ["profileKey", validEvaluation({ profileKey: "ai-engineer" })],
    ["sourceItemId", validEvaluation({ sourceItemId: "other-item" })],
    ["answerId", validEvaluation({ answerId: "cccccccc-cccc-cccc-cccc-cccccccccccc" })],
    ["malformed response", validEvaluation({ feedback: { dimensions: [] } })],
  ])("throws on %s mismatch or malformed response", async (_label, response) => {
    apiFetchMock.mockResolvedValue(response);

    await expect(
      requestAnswerCoachFeedback(
        "prep_bank",
        "dotnet-backend-engineer",
        "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
        { answerId: "11111111-1111-1111-1111-111111111111", answer: "Answer." },
      ),
    ).rejects.toThrow("Invalid answer coach response.");
  });

  it("does not touch browser storage while loading or requesting", async () => {
    const reads = vi.spyOn(Storage.prototype, "getItem");
    const writes = vi.spyOn(Storage.prototype, "setItem");
    const removals = vi.spyOn(Storage.prototype, "removeItem");
    apiFetchMock.mockResolvedValueOnce([validEvaluation()]).mockResolvedValueOnce(validEvaluation());

    await loadAnswerCoachEvaluations();
    await requestAnswerCoachFeedback(
      "prep_bank",
      "dotnet-backend-engineer",
      "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
      { answerId: "11111111-1111-1111-1111-111111111111", answer: "Answer." },
    );

    expect(reads).not.toHaveBeenCalled();
    expect(writes).not.toHaveBeenCalled();
    expect(removals).not.toHaveBeenCalled();
    expect(apiFetchMock.mock.calls.map(([path]) => path)).toEqual([
      "/api/v1/answer-coach/evaluations",
      "/api/v1/answer-coach/prep-bank/dotnet-backend-engineer/dotnet-backend-engineer%3Adotnet.csharp-type-system%3Ajunior%3A1/evaluations",
    ]);
  });
});
