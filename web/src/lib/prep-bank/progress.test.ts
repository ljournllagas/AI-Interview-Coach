// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";

import { loadPrepBankProgress, savePrepBankProgress } from "./progress";
import {
  EMPTY_PREP_BANK_PROGRESS_ENTRY,
  PrepBankDraftMaxLength,
  prepBankStatus,
  prepBankStatusLabel,
  prepBankStatusTone,
} from "./types";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

beforeEach(() => {
  apiFetchMock.mockReset();
});

describe("prep bank progress client", () => {
  it("loads rows into a nested profile/question record including empty-rating rows", async () => {
    apiFetchMock.mockResolvedValue([
      {
        profileKey: "dotnet-backend-engineer",
        profileVersion: 3,
        questionId: "dotnet-backend-engineer:dotnet.async-concurrency:junior:1",
        competencyKey: "dotnet.async-concurrency",
        rating: "needs-practice",
        answerDraft: "Draft answer",
        saved: true,
        updatedAt: "2026-12-21T10:00:00.000Z",
      },
      {
        profileKey: "ai-engineer",
        profileVersion: 2,
        questionId: "ai-engineer:ai.llm-mechanics:junior:1",
        competencyKey: "ai.llm-mechanics",
        rating: null,
        answerDraft: "Only a draft",
        saved: false,
        updatedAt: "2026-12-21T10:05:00.000Z",
      },
    ]);

    await expect(loadPrepBankProgress()).resolves.toEqual({
      "dotnet-backend-engineer": {
        "dotnet-backend-engineer:dotnet.async-concurrency:junior:1": {
          rating: "needs-practice",
          answerDraft: "Draft answer",
          saved: true,
          updatedAt: "2026-12-21T10:00:00.000Z",
        },
      },
      "ai-engineer": {
        "ai-engineer:ai.llm-mechanics:junior:1": {
          rating: null,
          answerDraft: "Only a draft",
          saved: false,
          updatedAt: "2026-12-21T10:05:00.000Z",
        },
      },
    });
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/prep-bank-progress");
  });

  it("returns empty progress for non-array responses and skips malformed rows", async () => {
    apiFetchMock.mockResolvedValueOnce({ not: "an array" });
    await expect(loadPrepBankProgress()).resolves.toEqual({});
    apiFetchMock.mockResolvedValueOnce(null);
    await expect(loadPrepBankProgress()).resolves.toEqual({});

    apiFetchMock.mockResolvedValueOnce([
      null,
      "nope",
      [],
      { profileKey: 1, questionId: "q", rating: null, answerDraft: null, saved: false, updatedAt: "now" },
      { profileKey: "p", questionId: 2, rating: null, answerDraft: null, saved: false, updatedAt: "now" },
      { profileKey: "p", questionId: "missing-updated", rating: null, answerDraft: null, saved: false },
      { profileKey: "p", questionId: "bad-rating", rating: "solid", answerDraft: null, saved: false, updatedAt: "now" },
      { profileKey: "p", questionId: "bad-draft", rating: null, answerDraft: 5, saved: false, updatedAt: "now" },
      { profileKey: "p", questionId: "bad-saved", rating: null, answerDraft: null, saved: "yes", updatedAt: "now" },
      { profileKey: "p", questionId: "bad-draft-undefined", rating: null, saved: false, updatedAt: "now" },
      {
        profileKey: "p",
        questionId: "good",
        rating: "got-it",
        answerDraft: null,
        saved: false,
        updatedAt: "2026-12-21T10:00:00.000Z",
        extra: "ignored",
      },
    ]);

    await expect(loadPrepBankProgress()).resolves.toEqual({
      p: {
        good: {
          rating: "got-it",
          answerDraft: null,
          saved: false,
          updatedAt: "2026-12-21T10:00:00.000Z",
        },
      },
    });
  });

  it("saves progress with encoded path, JSON body and normalized entry result", async () => {
    const answerDraft = "draft";
    apiFetchMock.mockResolvedValue({
      profileKey: "dotnet-backend-engineer",
      profileVersion: 3,
      questionId: "dotnet-backend-engineer:dotnet.async-concurrency:junior:1",
      competencyKey: "dotnet.async-concurrency",
      rating: "needs-practice",
      answerDraft,
      saved: true,
      updatedAt: "2026-12-21T10:00:00.000Z",
    });

    await expect(
      savePrepBankProgress(
        "dotnet-backend-engineer",
        "dotnet-backend-engineer:dotnet.async-concurrency:junior:1",
        { rating: "needs-practice", answerDraft, saved: true },
      ),
    ).resolves.toEqual({
      rating: "needs-practice",
      answerDraft,
      saved: true,
      updatedAt: "2026-12-21T10:00:00.000Z",
      nextReviewAt: null,
    });

    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/prep-bank-progress/dotnet-backend-engineer/dotnet-backend-engineer%3Adotnet.async-concurrency%3Ajunior%3A1",
      {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ rating: "needs-practice", answerDraft, saved: true }),
      },
    );
  });

  it("maps client-derived status, labels, tones, default entry and draft limit", () => {
    expect(prepBankStatus(null)).toBe("not-practiced");
    expect(prepBankStatus("needs-practice")).toBe("needs-review");
    expect(prepBankStatus("got-it")).toBe("strong");
    expect(prepBankStatusLabel(null)).toBe("Not practiced");
    expect(prepBankStatusLabel("needs-practice")).toBe("Needs practice");
    expect(prepBankStatusLabel("got-it")).toBe("Got it");
    expect(prepBankStatusTone(null)).toBe("neutral");
    expect(prepBankStatusTone("needs-practice")).toBe("warning");
    expect(prepBankStatusTone("got-it")).toBe("success");
    expect(EMPTY_PREP_BANK_PROGRESS_ENTRY).toEqual({
      rating: null,
      answerDraft: null,
      saved: false,
      updatedAt: null,
    });
    expect(PrepBankDraftMaxLength).toBe(2000);
  });
});
