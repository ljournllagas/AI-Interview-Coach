// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import {
  clearAllDrillProgress,
  drillsStorageKey,
  readDrillProgress,
  recordDrillRating,
  resetProfileDrillProgress,
  writeDrillProgress,
} from "./progress";

beforeEach(() => {
  window.localStorage.clear();
});

afterEach(() => {
  vi.restoreAllMocks();
  window.localStorage.clear();
});

describe("interview drill progress storage", () => {
  it("starts empty, records ratings and round-trips through the account-scoped key", () => {
    const accountKey = "account-a";
    expect(readDrillProgress(accountKey)).toEqual({});

    let progress = recordDrillRating({}, "ai-engineer", "ai-rag-retrieval-quality", "solid", "2026-12-19T10:00:00.000Z");
    progress = recordDrillRating(progress, "ai-engineer", "ai-eval-release-decision", "strong", "2026-12-19T10:05:00.000Z");
    progress = recordDrillRating(progress, "engineering-manager", "em-delivery-risk", "needs-practice", "2026-12-19T10:06:00.000Z");
    writeDrillProgress(accountKey, progress);

    expect(drillsStorageKey(accountKey)).toBe("interview-drills-v1:account-a");
    const raw = window.localStorage.getItem(drillsStorageKey(accountKey));
    expect(raw).toBeTruthy();
    expect(JSON.parse(raw ?? "{}")).toEqual(progress);
    expect(window.localStorage.getItem("interview-drills-v1")).toBeNull();
    expect(readDrillProgress(accountKey)).toEqual({
      "ai-engineer": {
        "ai-rag-retrieval-quality": { rating: "solid", updatedAt: "2026-12-19T10:00:00.000Z" },
        "ai-eval-release-decision": { rating: "strong", updatedAt: "2026-12-19T10:05:00.000Z" },
      },
      "engineering-manager": {
        "em-delivery-risk": { rating: "needs-practice", updatedAt: "2026-12-19T10:06:00.000Z" },
      },
    });
  });

  it("isolates accounts on a shared browser so ratings never bleed between them", () => {
    writeDrillProgress(
      "account-a",
      recordDrillRating({}, "ai-engineer", "ai-rag-retrieval-quality", "solid", "2026-12-19T10:00:00.000Z"),
    );

    expect(readDrillProgress("account-b")).toEqual({});

    writeDrillProgress(
      "account-b",
      recordDrillRating({}, "ai-engineer", "ai-rag-retrieval-quality", "strong", "2026-12-19T11:00:00.000Z"),
    );

    expect(readDrillProgress("account-a")["ai-engineer"]["ai-rag-retrieval-quality"].rating).toBe("solid");
    expect(readDrillProgress("account-b")["ai-engineer"]["ai-rag-retrieval-quality"].rating).toBe("strong");
  });

  it("ignores the legacy unscoped key and clears every drill key without touching other storage", () => {
    window.localStorage.setItem("interview-drills-v1", JSON.stringify({ "ai-engineer": {} }));
    window.localStorage.setItem(
      "interview-drills-v1:account-a",
      JSON.stringify({ "ai-engineer": { drill: { rating: "solid", updatedAt: "now" } } }),
    );
    window.localStorage.setItem(
      "interview-drills-v1:account-b",
      JSON.stringify({ "engineering-manager": { drill: { rating: "strong", updatedAt: "now" } } }),
    );
    window.localStorage.setItem("theme", "dark");

    expect(readDrillProgress("account-a")["ai-engineer"].drill.rating).toBe("solid");

    clearAllDrillProgress();

    expect(window.localStorage.getItem("interview-drills-v1")).toBeNull();
    expect(window.localStorage.getItem("interview-drills-v1:account-a")).toBeNull();
    expect(window.localStorage.getItem("interview-drills-v1:account-b")).toBeNull();
    expect(window.localStorage.getItem("theme")).toBe("dark");
  });

  it("overwrites an earlier rating for the same drill", () => {
    const first = recordDrillRating({}, "ai-engineer", "ai-rag-retrieval-quality", "solid", "2026-12-19T10:00:00.000Z");
    const second = recordDrillRating(first, "ai-engineer", "ai-rag-retrieval-quality", "strong", "2026-12-19T11:00:00.000Z");

    expect(second["ai-engineer"]["ai-rag-retrieval-quality"]).toEqual({
      rating: "strong",
      updatedAt: "2026-12-19T11:00:00.000Z",
    });
    expect(first["ai-engineer"]["ai-rag-retrieval-quality"].rating).toBe("solid");
  });

  it("resets one profile without touching the others", () => {
    const progress = {
      "ai-engineer": {
        "ai-rag-retrieval-quality": { rating: "solid" as const, updatedAt: "2026-12-19T10:00:00.000Z" },
      },
      "engineering-manager": {
        "em-delivery-risk": { rating: "strong" as const, updatedAt: "2026-12-19T10:05:00.000Z" },
      },
    };

    expect(resetProfileDrillProgress(progress, "ai-engineer")).toEqual({
      "engineering-manager": progress["engineering-manager"],
    });
  });

  it("ignores corrupt, malformed or unknown-rating stored data", () => {
    const key = drillsStorageKey("account-a");
    window.localStorage.setItem(key, "{not json");
    expect(readDrillProgress("account-a")).toEqual({});

    window.localStorage.setItem(key, "[]");
    expect(readDrillProgress("account-a")).toEqual({});

    window.localStorage.setItem(
      key,
      JSON.stringify({
        "ai-engineer": {
          good: { rating: "solid", updatedAt: "2026-12-19T10:00:00.000Z" },
          badRating: { rating: "amazing", updatedAt: "2026-12-19T10:00:00.000Z" },
          badEntry: "nope",
        },
        "engineering-manager": "nope",
        "empty-profile": {},
      }),
    );
    expect(readDrillProgress("account-a")).toEqual({
      "ai-engineer": {
        good: { rating: "solid", updatedAt: "2026-12-19T10:00:00.000Z" },
      },
    });
  });

  it("keeps working in memory when localStorage writes fail", () => {
    vi.spyOn(Storage.prototype, "setItem").mockImplementation(() => {
      throw new Error("quota exceeded");
    });

    expect(() => writeDrillProgress("account-a", {})).not.toThrow();
  });
});
