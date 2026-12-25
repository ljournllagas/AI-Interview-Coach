// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";

import { discardDrafts } from "@/lib/unsaved-drafts";

import {
  accountStorageKey,
  clearLegacyDrillDraft,
  clearUnsavedDrillAnswer,
  loadDrillDrafts,
  readLegacyDrillDrafts,
  readUnsavedDrillAnswers,
  saveDrillDraft,
  writeUnsavedDrillAnswer,
} from "./drafts";
import { interviewDrills } from "./interview-drills";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);
const drillId = interviewDrills["ai-engineer"][0].id;

beforeEach(() => {
  apiFetchMock.mockReset();
});

afterEach(() => {
  window.sessionStorage.clear();
});

describe("drill drafts", () => {
  it("loads saved drafts by profile and drill, skipping malformed or empty rows", async () => {
    apiFetchMock.mockResolvedValue([
      {
        profileKey: "ai-engineer",
        drillId,
        answerDraft: "Saved text",
        updatedAt: "2026-12-24T10:00:00Z",
      },
      { profileKey: "ai-engineer", drillId: "other", answerDraft: "" },
      { profileKey: "ai-engineer", drillId: "bad", answerDraft: 3 },
      null,
      "row",
    ]);

    await expect(loadDrillDrafts()).resolves.toEqual({
      "ai-engineer": { [drillId]: "Saved text" },
    });
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/interview-drill-progress/drafts",
    );
  });

  it("treats a non-array response as no drafts", async () => {
    apiFetchMock.mockResolvedValue({ unexpected: true });
    await expect(loadDrillDrafts()).resolves.toEqual({});
  });

  it("saves a draft with PUT and returns the saved text, or null when cleared", async () => {
    apiFetchMock.mockResolvedValueOnce({
      profileKey: "ai-engineer",
      drillId,
      answerDraft: "Trimmed",
    });
    await expect(
      saveDrillDraft("ai-engineer", drillId, " Trimmed "),
    ).resolves.toBe("Trimmed");
    expect(apiFetchMock).toHaveBeenCalledWith(
      `/api/v1/interview-drill-progress/ai-engineer/${drillId}/draft`,
      expect.objectContaining({
        method: "PUT",
        body: JSON.stringify({ answerDraft: " Trimmed " }),
      }),
    );

    apiFetchMock.mockResolvedValueOnce({
      profileKey: "ai-engineer",
      drillId,
      answerDraft: null,
    });
    await expect(
      saveDrillDraft("ai-engineer", drillId, ""),
    ).resolves.toBeNull();

    apiFetchMock.mockResolvedValueOnce({ answerDraft: 42 });
    await expect(saveDrillDraft("ai-engineer", drillId, "x")).rejects.toThrow();
  });

  it("reads and clears tab drafts from earlier versions for one account only", () => {
    window.sessionStorage.setItem(
      `unsaved-draft:drill-answer:acct1:ai-engineer:${drillId}`,
      JSON.stringify("Tab draft"),
    );
    window.sessionStorage.setItem(
      `unsaved-draft:drill-answer:acct1:ai-engineer:not-a-drill`,
      JSON.stringify("Unknown drill"),
    );
    window.sessionStorage.setItem(
      `unsaved-draft:drill-answer:acct2:ai-engineer:${drillId}`,
      JSON.stringify("Other account"),
    );

    expect(readLegacyDrillDrafts(null)).toEqual([]);
    expect(readLegacyDrillDrafts("acct1")).toEqual([
      { profileKey: "ai-engineer", drillId, text: "Tab draft" },
    ]);

    clearLegacyDrillDraft("acct1", "ai-engineer", drillId);
    expect(readLegacyDrillDrafts("acct1")).toEqual([]);
    expect(readLegacyDrillDrafts("acct2")).toHaveLength(1);
  });

  it("derives a stable account key without the email address", () => {
    const key = accountStorageKey(" Learner@Example.com ");
    expect(key).toMatch(/^[0-9a-f]{8}$/);
    expect(key).toBe(accountStorageKey("learner@example.com"));
    expect(accountStorageKey("")).toBeNull();
    expect(accountStorageKey(null)).toBeNull();
  });
});

describe("unsaved drill answers", () => {
  it("keeps text per account and drill until cleared or discarded", () => {
    writeUnsavedDrillAnswer("acct1", "ai-engineer", drillId, "Typed text");
    writeUnsavedDrillAnswer("acct2", "ai-engineer", drillId, "Other account");
    writeUnsavedDrillAnswer("acct1", "ai-engineer", interviewDrills["ai-engineer"][1].id, "   ");
    writeUnsavedDrillAnswer(null, "ai-engineer", drillId, "No account");

    expect(readUnsavedDrillAnswers("acct1")).toEqual([
      { profileKey: "ai-engineer", drillId, text: "Typed text" },
    ]);
    expect(readUnsavedDrillAnswers(null)).toEqual([]);
    // Kept apart from the drafts that earlier versions moved to the account.
    expect(readLegacyDrillDrafts("acct1")).toEqual([]);

    clearUnsavedDrillAnswer("acct1", "ai-engineer", drillId);
    expect(readUnsavedDrillAnswers("acct1")).toEqual([]);
    expect(readUnsavedDrillAnswers("acct2")).toHaveLength(1);

    discardDrafts();
    expect(readUnsavedDrillAnswers("acct2")).toEqual([]);
  });
});
