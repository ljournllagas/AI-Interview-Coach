// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";

import { loadAnswerLibrary } from "./client";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

function validPayload() {
  return {
    counts: {
      prepBank: 1,
      practiceDrill: 0,
      interview: 0,
      codingAttempt: 0,
      answerCoach: 0,
      total: 1,
    },
    prepBank: [
      {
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
      },
    ],
    practiceDrills: [],
    interviewAnswers: [],
    codingAttempts: [],
    answerCoach: [],
  };
}

beforeEach(() => {
  apiFetchMock.mockReset();
});

afterEach(() => {
  vi.restoreAllMocks();
});

describe("loadAnswerLibrary", () => {
  it("calls apiFetch once with the endpoint and returns normalized data", async () => {
    apiFetchMock.mockResolvedValue(validPayload());

    const result = await loadAnswerLibrary();

    expect(apiFetchMock).toHaveBeenCalledTimes(1);
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/answer-library");
    expect(result.counts.total).toBe(1);
    expect(result.prepBank).toHaveLength(1);
    expect(result.prepBank[0].question).toBe("Explain value and reference types.");
  });

  it.each([
    ["null", null],
    ["array", []],
    ["string", "not an object"],
    ["number", 42],
    ["boolean", false],
    ["missing payload", undefined],
  ])("throws for an invalid payload (%s)", async (_label, payload) => {
    apiFetchMock.mockResolvedValue(payload);

    await expect(loadAnswerLibrary()).rejects.toThrow("Invalid answer library response.");
  });

  it("throws for a non-plain object payload", async () => {
    apiFetchMock.mockResolvedValue(new Date());

    await expect(loadAnswerLibrary()).rejects.toThrow("Invalid answer library response.");
  });

  it("propagates fetch rejections", async () => {
    apiFetchMock.mockRejectedValue(new Error("offline"));

    await expect(loadAnswerLibrary()).rejects.toThrow("offline");
  });

  it("does not read or write browser storage and makes no other API calls", async () => {
    const getItem = vi.spyOn(Storage.prototype, "getItem");
    const setItem = vi.spyOn(Storage.prototype, "setItem");
    apiFetchMock.mockResolvedValue(validPayload());

    await loadAnswerLibrary();

    expect(apiFetchMock).toHaveBeenCalledTimes(1);
    expect(getItem).not.toHaveBeenCalled();
    expect(setItem).not.toHaveBeenCalled();
  });
});
