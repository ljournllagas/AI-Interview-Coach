import { describe, expect, it } from "vitest";

import { daysBetween, isDue, latestDue, manilaToday, nextInterview, orderRows } from "./rows";
import { jobInterview } from "./test-data";

const today = "2026-12-26";
const row = (id: string, interviewDate: string, status: "planned" | "done" = "planned") =>
  jobInterview({ id, interviewDate, status });

describe("job interview rows", () => {
  it("lists_upcoming_by_date_then_passed_then_closed_newest_first", () => {
    const rows = [
      row("passed-old", "2026-12-01"),
      row("closed-old", "2026-12-02", "done"),
      row("passed-new", "2026-12-25"),
      row("closed-new", "2027-02-01", "done"),
      row("today", today),
      row("later", "2027-01-05"),
    ];

    expect(orderRows(rows, today).map((item) => item.id)).toEqual([
      "today",
      "later",
      "passed-new",
      "passed-old",
      "closed-new",
      "closed-old",
    ]);
  });

  it("takes_the_nearest_upcoming_row_whose_job_is_not_archived", () => {
    const rows = [
      row("passed", "2026-12-25"),
      jobInterview({ id: "archived", interviewDate: "2026-12-27", jobArchived: true }),
      row("done", "2026-12-28", "done"),
      row("next", "2026-12-29"),
    ];

    expect(nextInterview(rows, today)?.id).toBe("next");
    expect(nextInterview([], today)).toBeUndefined();
  });

  it("counts_days_from_the_manila_date", () => {
    expect(manilaToday(new Date("2026-12-26T16:30:00Z"))).toBe("2026-12-27");
    expect(daysBetween("2026-12-27", "2027-01-08")).toBe(12);
  });

  it.each([
    ["today", { interviewDate: today }, true],
    ["a past date", { interviewDate: "2026-12-20" }, true],
    ["done without a record", { interviewDate: "2026-12-20", status: "done" as const }, true],
    ["a future date", { interviewDate: "2026-12-27" }, false],
    ["cancelled", { interviewDate: "2026-12-20", status: "cancelled" as const }, false],
    ["recorded", { interviewDate: "2026-12-20", recordedAt: "2026-12-21T00:00:00Z" }, false],
  ])("asks_about_%s: %o", (_, overrides, due) => {
    expect(isDue(jobInterview(overrides), today)).toBe(due);
  });

  it("takes_the_newest_due_row_whose_job_is_not_archived", () => {
    const rows = [
      row("old", "2026-12-01"),
      row("newest-due", "2026-12-20", "done"),
      jobInterview({ id: "archived", interviewDate: "2026-12-25", jobArchived: true }),
      row("future", "2027-01-05"),
    ];

    expect(latestDue(rows, today)?.id).toBe("newest-due");
    expect(latestDue([], today)).toBeUndefined();
  });
});
