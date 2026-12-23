import { afterEach, describe, expect, it, vi } from "vitest";

import { formatManilaDate } from "@/lib/dates";

import {
  normalizeProgressActivity,
  progressActivityLabels,
  progressActivityWeekLabel,
} from "./activity";
import type { ProgressActivityType } from "./types";

const weekStart = "2026-12-21T00:00:00+08:00";
const weekEnd = "2026-12-28T00:00:00+08:00";

function zeroCounts(overrides: Record<string, unknown> = {}) {
  return {
    reviews: 0,
    lessons: 0,
    quizAttempts: 0,
    quizMisses: 0,
    drillRatings: 0,
    prepBankRatings: 0,
    glossaryRatings: 0,
    practiceDrills: 0,
    codingAttempts: 0,
    interviews: 0,
    ...overrides,
  };
}

function activityPayload(overrides: Record<string, unknown> = {}) {
  return {
    weekStart,
    weekEnd,
    counts: zeroCounts(),
    timeline: [],
    ...overrides,
  };
}

function eventEntry(overrides: Record<string, unknown> = {}) {
  return {
    id: "review_completed:11111111-1111-1111-1111-111111111111",
    type: "review_completed",
    occurredAt: "2026-12-22T09:00:00Z",
    href: "/review",
    ...overrides,
  };
}

afterEach(() => {
  vi.restoreAllMocks();
});

describe("progressActivityLabels", () => {
  it("maps every activity type to its exact label", () => {
    expect(progressActivityLabels).toEqual({
      review_completed: "Completed a review item",
      lesson_completed: "Completed a study lesson",
      quiz_attempt: "Took a lesson quiz",
      drill_rated: "Rated an Interview Drill",
      prep_bank_rated: "Rated a Prep Bank question",
      glossary_rated: "Rated a glossary term",
      coding_attempt: "Tried a Coding Lab challenge",
      practice_drill_started: "Started a practice drill",
      interview_ended: "Finished an interview",
    });
  });
});

describe("progressActivityWeekLabel", () => {
  it("formats the Manila week label from the week start without a visible timezone name", () => {
    const label = progressActivityWeekLabel(weekStart);
    expect(label).toBe(`This week (week of ${formatManilaDate(weekStart)})`);
    expect(label).not.toContain("Asia/Manila");
  });
});

describe("normalizeProgressActivity", () => {
  it("returns null for non-plain-object payloads", () => {
    class Custom {
      weekStart = weekStart;
      weekEnd = weekEnd;
      counts = zeroCounts();
      timeline = [];
    }

    const values: unknown[] = [
      null,
      undefined,
      [],
      "text",
      42,
      true,
      () => activityPayload(),
      new Date(),
      new Custom(),
    ];
    for (const value of values) {
      expect(normalizeProgressActivity(value)).toBeNull();
    }
  });

  it("accepts a null-prototype plain object", () => {
    const payload = Object.assign(Object.create(null), activityPayload());
    expect(normalizeProgressActivity(payload)).not.toBeNull();
  });

  it("rejects missing, blank, non-string or invalid week bounds and reversed ranges", () => {
    const invalidWeeks: Array<Record<string, unknown>> = [
      { weekStart: undefined },
      { weekEnd: undefined },
      { weekStart: "" },
      { weekStart: "   " },
      { weekStart: 123 },
      { weekEnd: null },
      { weekStart: "not-a-date" },
      { weekEnd: "not-a-date" },
      { weekStart: weekEnd, weekEnd: weekStart },
      { weekStart: weekStart, weekEnd: weekStart },
    ];
    for (const overrides of invalidWeeks) {
      expect(normalizeProgressActivity(activityPayload(overrides))).toBeNull();
    }
  });

  it("rejects missing or non-plain counts", () => {
    expect(normalizeProgressActivity(activityPayload({ counts: undefined }))).toBeNull();
    expect(normalizeProgressActivity(activityPayload({ counts: null }))).toBeNull();
    expect(normalizeProgressActivity(activityPayload({ counts: [] }))).toBeNull();
    expect(normalizeProgressActivity(activityPayload({ counts: "counts" }))).toBeNull();
  });

  it("rejects any missing or invalid count field", () => {
    const fields = [
      "reviews",
      "lessons",
      "quizAttempts",
      "quizMisses",
      "drillRatings",
      "prepBankRatings",
      "glossaryRatings",
      "practiceDrills",
      "codingAttempts",
      "interviews",
    ];
    for (const field of fields) {
      const missing: Record<string, unknown> = zeroCounts();
      delete missing[field];
      expect(normalizeProgressActivity(activityPayload({ counts: missing }))).toBeNull();

      for (const invalid of [-1, 1.5, Number.NaN, Number.POSITIVE_INFINITY, "1", true, null]) {
        expect(
          normalizeProgressActivity(activityPayload({ counts: zeroCounts({ [field]: invalid }) })),
        ).toBeNull();
      }
    }
  });

  it("accepts zero counts and recomputes total excluding quiz misses", () => {
    const zero = normalizeProgressActivity(activityPayload());
    expect(zero).not.toBeNull();
    expect(zero!.counts).toEqual({ ...zeroCounts(), total: 0 });

    const payload = activityPayload({
      counts: zeroCounts({
        reviews: 1,
        lessons: 2,
        quizAttempts: 3,
        quizMisses: 2,
        drillRatings: 1,
        prepBankRatings: 1,
        glossaryRatings: 1,
        practiceDrills: 1,
        codingAttempts: 1,
        interviews: 1,
      }),
    });
    const normalized = normalizeProgressActivity(payload);
    expect(normalized).not.toBeNull();
    expect(normalized!.counts).toEqual({
      reviews: 1,
      lessons: 2,
      quizAttempts: 3,
      quizMisses: 2,
      drillRatings: 1,
      prepBankRatings: 1,
      glossaryRatings: 1,
      practiceDrills: 1,
      codingAttempts: 1,
      interviews: 1,
      total: 12,
    });
    expect(Object.keys(normalized!.counts).sort()).toEqual([
      "codingAttempts",
      "drillRatings",
      "glossaryRatings",
      "interviews",
      "lessons",
      "practiceDrills",
      "prepBankRatings",
      "quizAttempts",
      "quizMisses",
      "reviews",
      "total",
    ]);
  });

  it("ignores payload total values", () => {
    for (const total of [undefined, -5, "12", 9999, 1.5]) {
      const counts = { ...zeroCounts({ reviews: 1 }), total };
      const normalized = normalizeProgressActivity(activityPayload({ counts }));
      expect(normalized!.counts.total).toBe(1);
    }
  });

  it("requires an array timeline", () => {
    expect(normalizeProgressActivity(activityPayload({ timeline: undefined }))).toBeNull();
    expect(normalizeProgressActivity(activityPayload({ timeline: null }))).toBeNull();
    expect(normalizeProgressActivity(activityPayload({ timeline: {} }))).toBeNull();
    expect(normalizeProgressActivity(activityPayload({ timeline: "x" }))).toBeNull();
    expect(normalizeProgressActivity(activityPayload({ timeline: [] }))!.timeline).toEqual([]);
  });

  it("skips malformed or unknown timeline entries without throwing", () => {
    const invalidHrefs = [
      "",
      "relative",
      "//evil",
      "/\\evil.example",
      "/\t//",
      "/foo bar",
      "/foo\nbar",
      "/foo\u0000bar",
      "/foo\\bar",
    ];
    const entries: unknown[] = [
      null,
      "entry",
      42,
      [],
      eventEntry({ id: undefined }),
      eventEntry({ id: "" }),
      eventEntry({ id: "  " }),
      eventEntry({ id: 7 }),
      eventEntry({ type: "unknown_type" }),
      eventEntry({ type: "Review_Completed" }),
      eventEntry({ type: 3 }),
      eventEntry({ occurredAt: undefined }),
      eventEntry({ occurredAt: "" }),
      eventEntry({ occurredAt: "not-a-date" }),
      eventEntry({ occurredAt: 12 }),
      eventEntry({ href: undefined }),
      eventEntry({ href: 12 }),
      ...invalidHrefs.map((href) => eventEntry({ href })),
    ];
    const payload = activityPayload({ timeline: entries });
    expect(() => normalizeProgressActivity(payload)).not.toThrow();
    const normalized = normalizeProgressActivity(payload);
    expect(normalized).not.toBeNull();
    expect(normalized!.timeline).toEqual([]);
  });

  it("keeps valid entries with exactly the expected fields", () => {
    const payload = activityPayload({
      timeline: [
        eventEntry({
          id: "a",
          type: "glossary_rated",
          occurredAt: "2026-12-22T10:00:00Z",
          href: "/glossary?practice=term",
          extra: "dropped",
          title: "also dropped",
        }),
      ],
      extraRoot: "dropped",
    });
    const normalized = normalizeProgressActivity(payload);
    expect(normalized).not.toBeNull();
    expect(Object.keys(normalized!).sort()).toEqual(["counts", "timeline", "weekEnd", "weekStart"]);
    expect(normalized!.timeline).toEqual([
      {
        id: "a",
        type: "glossary_rated",
        occurredAt: "2026-12-22T10:00:00Z",
        href: "/glossary?practice=term",
      },
    ]);
    expect(Object.keys(normalized!.timeline[0]).sort()).toEqual([
      "href",
      "id",
      "occurredAt",
      "type",
    ]);
  });

  it("keeps the first valid entry for duplicate ids and preserves server order", () => {
    const payload = activityPayload({
      timeline: [
        eventEntry({ id: "dup", href: "/first", occurredAt: "2026-12-22T12:00:00Z" }),
        eventEntry({ id: "other", href: "/other", occurredAt: "2026-12-22T11:00:00Z" }),
        eventEntry({ id: "dup", href: "/second", occurredAt: "2026-12-22T10:00:00Z" }),
        eventEntry({ id: "dup-invalid-first", href: "//evil" }),
        eventEntry({ id: "dup-invalid-first", href: "/valid-after-invalid" }),
        eventEntry({ id: "later", href: "/later", occurredAt: "2026-12-22T09:00:00Z" }),
      ],
    });
    const normalized = normalizeProgressActivity(payload);
    expect(normalized!.timeline.map((item) => item.id)).toEqual([
      "dup",
      "other",
      "dup-invalid-first",
      "later",
    ]);
    expect(normalized!.timeline[0].href).toBe("/first");
    expect(normalized!.timeline[2].href).toBe("/valid-after-invalid");
  });

  it("accepts every known activity type and does not mutate the input or touch fetch", () => {
    const types = Object.keys(progressActivityLabels) as ProgressActivityType[];
    const fetchSpy = vi
      .spyOn(globalThis, "fetch")
      .mockRejectedValue(new Error("fetch should not be called"));
    const payload = activityPayload({
      timeline: types.map((type, index) =>
        eventEntry({ id: `id-${index}`, type, href: `/route-${index}` }),
      ),
    });
    const snapshot = JSON.parse(JSON.stringify(payload));
    const normalized = normalizeProgressActivity(payload);
    expect(normalized).not.toBeNull();
    expect(normalized!.timeline.map((item) => item.type)).toEqual(types);
    expect(payload).toEqual(snapshot);
    expect(fetchSpy).not.toHaveBeenCalled();
  });
});
