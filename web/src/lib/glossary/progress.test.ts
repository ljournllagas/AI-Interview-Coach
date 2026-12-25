import { beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";

import { loadGlossaryProgress, saveGlossaryProgress } from "./progress";
import { glossaryProgressLabel, normalizeGlossaryProgress } from "./types";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

function row(overrides: Record<string, unknown> = {}) {
  return {
    termId: "async-await",
    rating: "needs-practice",
    ratedAt: "2026-12-20T08:00:00Z",
    saved: true,
    updatedAt: "2026-12-20T09:00:00Z",
    ...overrides,
  };
}

beforeEach(() => {
  apiFetchMock.mockReset();
});

describe("glossary progress types", () => {
  it("normalizes progress rows keyed by term id and skips malformed rows", () => {
    const progress = normalizeGlossaryProgress([
      row(),
      row({ termId: "got-it-term", rating: "got-it", ratedAt: null, saved: false }),
      row({ termId: "cleared", rating: null, ratedAt: null, saved: true }),
      null,
      "nope",
      { termId: "", rating: null, ratedAt: null, saved: false, updatedAt: "x" },
      row({ termId: "bad-rating", rating: "solid" }),
      row({ termId: "bad-saved", saved: "yes" }),
      row({ termId: "bad-updated", updatedAt: "  " }),
      row({ termId: "bad-rated-at", ratedAt: 42 }),
      row({ termId: "missing-updated", updatedAt: undefined }),
    ]);

    expect(Object.keys(progress)).toEqual(["async-await", "got-it-term", "cleared"]);
    expect(progress["async-await"]).toEqual({
      rating: "needs-practice",
      ratedAt: "2026-12-20T08:00:00Z",
      saved: true,
      updatedAt: "2026-12-20T09:00:00Z",
    });
    expect(progress["got-it-term"].ratedAt).toBeNull();
    expect(progress.cleared.rating).toBeNull();
  });

  it("keeps the first duplicate term id and returns an empty map for non-arrays", () => {
    const progress = normalizeGlossaryProgress([
      row({ saved: true }),
      row({ saved: false, rating: "got-it" }),
    ]);
    expect(progress["async-await"].saved).toBe(true);
    expect(progress["async-await"].rating).toBe("needs-practice");
    expect(normalizeGlossaryProgress({ termId: "async-await" })).toEqual({});
    expect(normalizeGlossaryProgress(null)).toEqual({});
  });

  it("labels progress ratings and clears", () => {
    expect(glossaryProgressLabel("needs-practice")).toBe("Needs practice");
    expect(glossaryProgressLabel("got-it")).toBe("Got it");
    expect(glossaryProgressLabel(null)).toBe("Not practiced");
  });
});

describe("glossary progress client", () => {
  it("loads progress with GET and normalizes the payload", async () => {
    apiFetchMock.mockResolvedValue([row()]);

    const progress = await loadGlossaryProgress();

    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/glossary-progress");
    expect(progress["async-await"].saved).toBe(true);
  });

  it("saves progress with an encoded PUT URL, JSON body and validated response", async () => {
    apiFetchMock.mockResolvedValue(row({ termId: "async await/term" }));

    const entry = await saveGlossaryProgress("async await/term", {
      rating: "got-it",
      saved: false,
    });

    expect(apiFetchMock).toHaveBeenCalledWith(
      `/api/v1/glossary-progress/${encodeURIComponent("async await/term")}`,
      {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ rating: "got-it", saved: false }),
      },
    );
    expect(entry).toEqual({
      rating: "needs-practice",
      ratedAt: "2026-12-20T08:00:00Z",
      saved: true,
      updatedAt: "2026-12-20T09:00:00Z",
    });
  });

  it("keeps a readable nextReviewAt and ignores anything else", async () => {
    const save = async (nextReviewAt: unknown) => {
      apiFetchMock.mockResolvedValue(row({ termId: "async-await", nextReviewAt }));
      return saveGlossaryProgress("async-await", { rating: "got-it", saved: false });
    };

    expect((await save("2026-12-28T16:00:00Z")).nextReviewAt).toBe("2026-12-28T16:00:00Z");
    for (const unusable of [null, undefined, "", "soon", 12]) {
      expect((await save(unusable)).nextReviewAt).toBeUndefined();
    }
  });

  it("rejects mismatched term ids and malformed save responses", async () => {
    apiFetchMock.mockResolvedValue(row({ termId: "other-term" }));
    await expect(
      saveGlossaryProgress("async-await", { rating: null, saved: false }),
    ).rejects.toThrow("Invalid glossary progress response.");

    for (const badResponse of [
      null,
      [],
      row({ termId: "async-await", updatedAt: "" }),
      row({ termId: "async-await", updatedAt: 5 }),
      row({ termId: "async-await", rating: "solid" }),
      row({ termId: "async-await", saved: "yes" }),
      row({ termId: "async-await", ratedAt: 12 }),
    ]) {
      apiFetchMock.mockResolvedValue(badResponse);
      await expect(
        saveGlossaryProgress("async-await", { rating: null, saved: false }),
      ).rejects.toThrow("Invalid glossary progress response.");
    }
  });
});
