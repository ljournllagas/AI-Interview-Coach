import { describe, expect, it, vi } from "vitest";

import type { LearningLevel } from "@/lib/career-profiles/types";
import type { InterviewDrill } from "@/lib/drills/interview-drills";

import type { ReviewItemView } from "./types";
import {
  assignPlanDrills,
  manilaDayKey,
  parseDrillProgressRows,
  planItemId,
  ratedOnDay,
} from "./plan-drills";

function drill(id: string, competencyKey: string): InterviewDrill {
  return {
    id,
    title: id,
    competencyKey,
    competencyName: competencyKey,
    rubricFocus: "Technical depth",
    sources: [],
    prompt: `Prompt ${id}`,
    keyPoints: ["a", "b"],
    modelAnswer: "m",
  };
}

vi.mock("@/lib/drills/interview-drills", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/lib/drills/interview-drills")>();
  const drills: Record<string, InterviewDrill[]> = {
    p: [drill("d1", "c1"), drill("d2", "c1"), drill("d3", "c1"), drill("d4", "c1"), drill("e1", "c2")],
    // Real ids, so the real levels apply: mid and senior, then junior and mid.
    q: [drill("dotnet-async-threadpool", "c1"), drill("dotnet-three-calls-in-a-row", "c1")],
  };
  return { ...actual, drillsForProfile: (key: string | null | undefined) => (key && drills[key]) || [] };
});

function planItem(itemKey: string, competencyKey = "c1"): ReviewItemView {
  return {
    source: "learning_plan",
    itemKey,
    profileKey: "p",
    profileDisplayName: "P",
    competencyKey,
    competencyDisplayName: competencyKey,
    title: competencyKey,
    description: "",
    dueAt: "2026-12-20T04:00:00Z",
    drillId: null,
    studyWorkspaceId: null,
    studyLessonId: null,
    quizQuestionId: null,
  };
}

function drillItem(drillId: string): ReviewItemView {
  return { ...planItem(`p:${drillId}`), source: "drill", drillId };
}

const today = "2026-12-21";

describe("manilaDayKey and ratedOnDay", () => {
  it("reads the Manila calendar day, which can differ from the UTC day", () => {
    expect(manilaDayKey("2026-12-20T16:30:00Z")).toBe("2026-12-21");
    expect(manilaDayKey("2026-12-20T15:59:00Z")).toBe("2026-12-20");
    expect(manilaDayKey("not a date")).toBeNull();
    expect(ratedOnDay("2026-12-20T16:30:00Z", today)).toBe(true);
    expect(ratedOnDay("2026-12-20T10:00:00Z", today)).toBe(false);
    expect(ratedOnDay(null, today)).toBe(false);
    expect(ratedOnDay("2026-12-20T16:30:00Z", "")).toBe(false);
  });
});

describe("parseDrillProgressRows", () => {
  it("keeps valid rows and skips malformed ones", () => {
    expect(
      parseDrillProgressRows([
        { profileKey: "p", drillId: "d1", rating: "solid", updatedAt: "2026-12-20T00:00:00Z" },
        { profileKey: "p", drillId: "d2", rating: "unknown", updatedAt: "2026-12-20T00:00:00Z" },
        { profileKey: "p", drillId: 3, rating: "solid", updatedAt: "x" },
        null,
        [],
      ]),
    ).toEqual({ p: { d1: { rating: "solid", updatedAt: "2026-12-20T00:00:00Z" } } });
    expect(parseDrillProgressRows({ not: "an array" })).toEqual({});
  });
});

describe("assignPlanDrills", () => {
  it("prefers Needs practice, then never rated, then Solid, then Strong, least recently practised first", () => {
    const progress = {
      p: {
        d1: { rating: "strong" as const, updatedAt: "2026-12-01T00:00:00Z" },
        d2: { rating: "solid" as const, updatedAt: "2026-12-10T00:00:00Z" },
        d3: { rating: "needs-practice" as const, updatedAt: "2026-12-15T00:00:00Z" },
      },
    };
    const items = [planItem("a"), planItem("b"), planItem("c"), planItem("d"), planItem("e")];

    const picks = assignPlanDrills(items, progress, today, "mid");

    expect(items.map((item) => picks[planItemId(item)])).toEqual(["d3", "d4", "d2", "d1", null]);
  });

  it("breaks rating ties by the oldest rating", () => {
    const progress = {
      p: {
        d1: { rating: "solid" as const, updatedAt: "2026-12-12T00:00:00Z" },
        d2: { rating: "solid" as const, updatedAt: "2026-12-02T00:00:00Z" },
        d3: { rating: "solid" as const, updatedAt: "2026-12-05T00:00:00Z" },
        d4: { rating: "strong" as const, updatedAt: "2026-11-01T00:00:00Z" },
      },
    };
    const picks = assignPlanDrills([planItem("a")], progress, today, "mid");
    expect(picks[planItemId(planItem("a"))]).toBe("d2");
  });

  it("never picks a drill already in the session or rated today", () => {
    const progress = {
      p: {
        // Rated today in Manila (16:30 UTC on the 20th is the 21st in Manila).
        d1: { rating: "needs-practice" as const, updatedAt: "2026-12-20T16:30:00Z" },
        d2: { rating: "needs-practice" as const, updatedAt: "2026-12-01T00:00:00Z" },
      },
    };
    const items = [drillItem("d2"), planItem("a")];

    const picks = assignPlanDrills(items, progress, today, "mid");

    expect(picks[planItemId(planItem("a"))]).toBe("d3");
  });

  it("maps a plan item to null when no drill of its competency is eligible", () => {
    const items = [drillItem("e1"), planItem("a", "c2"), planItem("b", "unknown")];
    const picks = assignPlanDrills(items, null, today, "mid");
    expect(picks[planItemId(planItem("a", "c2"))]).toBeNull();
    expect(picks[planItemId(planItem("b", "unknown"))]).toBeNull();
  });

  it("without saved progress applies only the session rule", () => {
    const picks = assignPlanDrills([drillItem("d1"), planItem("a")], null, today, "mid");
    expect(picks[planItemId(planItem("a"))]).toBe("d2");
  });

  it("prefers the drill closest to the learner's level, whatever the ratings", () => {
    const item = { ...planItem("a"), profileKey: "q" };
    const pick = (level: LearningLevel, rated: string | null = null) =>
      assignPlanDrills(
        [item],
        rated ? { q: { [rated]: { rating: "strong", updatedAt: "2026-12-01T00:00:00Z" } } } : null,
        today,
        level,
      )[planItemId(item)];

    for (const [level, expected] of [
      ["junior", "dotnet-three-calls-in-a-row"],
      ["senior", "dotnet-async-threadpool"],
      // Neither suits an architect: the senior drill is closer.
      ["architect", "dotnet-async-threadpool"],
    ] as const) {
      expect(pick(level), level).toBe(expected);
      expect(pick(level, expected), `${level}, already strong`).toBe(expected);
    }
    // Both suit mid-level, so the ratings decide.
    expect(pick("mid")).toBe("dotnet-async-threadpool");
    expect(pick("mid", "dotnet-async-threadpool")).toBe("dotnet-three-calls-in-a-row");
  });

  it("uses another level's drill when the closest one isn't eligible", () => {
    const session = { ...drillItem("dotnet-three-calls-in-a-row"), profileKey: "q" };
    const item = { ...planItem("a"), profileKey: "q" };
    expect(assignPlanDrills([session, item], null, today, "junior")[planItemId(item)]).toBe(
      "dotnet-async-threadpool",
    );
  });
});
