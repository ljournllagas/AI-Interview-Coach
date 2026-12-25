// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";

import {
  clearAllDrillProgress,
  loadDrillProgress,
  resetDrillProfileProgress,
  saveDrillRating,
} from "./progress";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

beforeEach(() => {
  window.localStorage.clear();
  apiFetchMock.mockReset();
});

afterEach(() => {
  vi.restoreAllMocks();
  window.localStorage.clear();
});

describe("interview drill progress client", () => {
  it("loads progress rows into a nested record keyed by profile and drill", async () => {
    apiFetchMock.mockResolvedValue([
      {
        profileKey: "ai-engineer",
        drillId: "ai-rag-retrieval-quality",
        competencyKey: "ai.retrieval-search",
        rating: "solid",
        updatedAt: "2026-12-19T10:00:00.000Z",
      },
      {
        profileKey: "engineering-manager",
        drillId: "em-delivery-risk",
        competencyKey: "engineering.delivery-risk",
        rating: "needs-practice",
        updatedAt: "2026-12-19T10:05:00.000Z",
      },
    ]);

    await expect(loadDrillProgress()).resolves.toEqual({
      "ai-engineer": {
        "ai-rag-retrieval-quality": {
          rating: "solid",
          updatedAt: "2026-12-19T10:00:00.000Z",
        },
      },
      "engineering-manager": {
        "em-delivery-risk": {
          rating: "needs-practice",
          updatedAt: "2026-12-19T10:05:00.000Z",
        },
      },
    });
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/interview-drill-progress");
  });

  it("returns empty progress for non-array or malformed responses and skips invalid rows", async () => {
    apiFetchMock.mockResolvedValueOnce({ not: "an array" });
    await expect(loadDrillProgress()).resolves.toEqual({});

    apiFetchMock.mockResolvedValueOnce(null);
    await expect(loadDrillProgress()).resolves.toEqual({});

    apiFetchMock.mockResolvedValueOnce([
      null,
      "nope",
      [],
      { profileKey: 1, drillId: "drill", rating: "solid", updatedAt: "now" },
      { profileKey: "ai-engineer", drillId: 2, rating: "solid", updatedAt: "now" },
      { profileKey: "ai-engineer", drillId: "missing-updated", rating: "solid" },
      { profileKey: "ai-engineer", drillId: "bad-rating", rating: "amazing", updatedAt: "now" },
      {
        profileKey: "ai-engineer",
        drillId: "good",
        rating: "strong",
        updatedAt: "2026-12-19T10:00:00.000Z",
        extra: "ignored",
      },
      { profileKey: "empty-profile", drillId: "bad", rating: "nope", updatedAt: "now" },
    ]);

    await expect(loadDrillProgress()).resolves.toEqual({
      "ai-engineer": {
        good: { rating: "strong", updatedAt: "2026-12-19T10:00:00.000Z" },
      },
    });
  });

  it("saves a rating with an encoded PUT path, JSON body and returns the saved entry", async () => {
    apiFetchMock.mockResolvedValue({
      profileKey: "ai-engineer",
      drillId: "ai-rag-retrieval-quality",
      competencyKey: "ai.retrieval-search",
      rating: "solid",
      updatedAt: "2026-12-19T10:00:00.000Z",
    });

    await expect(saveDrillRating("ai-engineer", "ai-rag-retrieval-quality", "solid")).resolves.toEqual({
      rating: "solid",
      updatedAt: "2026-12-19T10:00:00.000Z",
      nextReviewAt: null,
    });
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/interview-drill-progress/ai-engineer/ai-rag-retrieval-quality",
      {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ rating: "solid" }),
      },
    );

    apiFetchMock.mockClear();
    apiFetchMock.mockResolvedValue({
      profileKey: "a/b",
      drillId: "c d",
      competencyKey: "x",
      rating: "strong",
      updatedAt: "2026-12-19T11:00:00.000Z",
    });
    await saveDrillRating("a/b", "c d", "strong");
    expect(apiFetchMock.mock.calls[0][0]).toBe("/api/v1/interview-drill-progress/a%2Fb/c%20d");
  });

  it("resets one profile with an encoded DELETE path", async () => {
    apiFetchMock.mockResolvedValue(undefined);

    await expect(resetDrillProfileProgress("ai-engineer")).resolves.toBeUndefined();
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/interview-drill-progress/ai-engineer", {
      method: "DELETE",
    });

    apiFetchMock.mockClear();
    await resetDrillProfileProgress("a/b");
    expect(apiFetchMock.mock.calls[0][0]).toBe("/api/v1/interview-drill-progress/a%2Fb");
  });

  it("clears every legacy drill progress key without touching other storage", () => {
    window.localStorage.setItem("interview-drills-v1", "{}");
    window.localStorage.setItem("interview-drills-v1:account-a", "{}");
    window.localStorage.setItem("interview-drills-v1:account-b", "{}");
    window.localStorage.setItem("theme", "dark");

    clearAllDrillProgress();

    expect(window.localStorage.getItem("interview-drills-v1")).toBeNull();
    expect(window.localStorage.getItem("interview-drills-v1:account-a")).toBeNull();
    expect(window.localStorage.getItem("interview-drills-v1:account-b")).toBeNull();
    expect(window.localStorage.getItem("theme")).toBe("dark");
  });
});
