import { beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";

import { isSolutionLockedError, loadChallengeSolution } from "./learning";
import type { CodingSolutionView } from "./types";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

const validSolution: CodingSolutionView = {
  challengeKey: "top-k-tokens",
  language: "python",
  referenceSolution: "def top_k_tokens(text, k):\n    return []",
  explanation: "Counts tokens and sorts them.",
  timeComplexity: "O(n + u log u) time",
  spaceComplexity: "O(u) space",
};

beforeEach(() => {
  apiFetchMock.mockReset();
});

describe("loadChallengeSolution", () => {
  it("fetches the solution route and returns the normalized view", async () => {
    apiFetchMock.mockResolvedValueOnce(validSolution);

    await expect(loadChallengeSolution("top-k-tokens")).resolves.toEqual(validSolution);

    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/coding-challenges/top-k-tokens/solution");
  });

  it("url-encodes unusual challenge keys", async () => {
    apiFetchMock.mockResolvedValueOnce({ ...validSolution, challengeKey: "a b/c?d" });

    await loadChallengeSolution("a b/c?d");

    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/coding-challenges/a%20b%2Fc%3Fd/solution");
  });

  it.each([
    ["null", null],
    ["string", "not-an-object"],
    ["array", []],
    ["missing fields", { challengeKey: "top-k-tokens", language: "python" }],
    ["blank reference solution", { ...validSolution, referenceSolution: "  " }],
    ["blank explanation", { ...validSolution, explanation: "" }],
    ["blank complexity", { ...validSolution, spaceComplexity: " " }],
    ["invalid language", { ...validSolution, language: "java" }],
    ["non-string field", { ...validSolution, referenceSolution: 42 }],
    ["non-string challenge key", { ...validSolution, challengeKey: null }],
  ])("rejects a malformed response: %s", async (_name, payload) => {
    apiFetchMock.mockResolvedValueOnce(payload);

    await expect(loadChallengeSolution("top-k-tokens")).rejects.toThrow("Malformed coding solution response.");
  });
});

describe("isSolutionLockedError", () => {
  it("is true only for the locked ApiError code", () => {
    expect(isSolutionLockedError(new ApiError(403, "Locked.", "CODING_SOLUTION_LOCKED"))).toBe(true);
    expect(isSolutionLockedError(new ApiError(403, "Other.", "OTHER_CODE"))).toBe(false);
    expect(isSolutionLockedError(new ApiError(500, "Failure."))).toBe(false);
    expect(isSolutionLockedError(new Error("CODING_SOLUTION_LOCKED"))).toBe(false);
    expect(isSolutionLockedError(null)).toBe(false);
    expect(isSolutionLockedError(undefined)).toBe(false);
  });
});
