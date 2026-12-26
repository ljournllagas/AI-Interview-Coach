import { describe, expect, it } from "vitest";

import { daysUntilText, planHref, planInterviewHref, prepBriefHref } from "./links";
import { jobInterview } from "./test-data";

const practice = { durationMinutes: 30, mode: "learning" };

describe("job interview links", () => {
  it("builds_the_plan_and_interview_links", () => {
    expect(planHref("row-1")).toBe("/job-interviews/row-1");
    expect(planInterviewHref(jobInterview(), practice)).toBe(
      "/interviews/new?profile=dotnet-backend-engineer&level=senior&duration=30&mode=learning&from=plan&jd=jd-1",
    );
    expect(prepBriefHref(jobInterview())).toBe(
      "/job-descriptions/jd-1?profile=dotnet-backend-engineer#prep-brief",
    );
  });

  it("opens_a_design_round_for_a_design_round_practice", () => {
    expect(planInterviewHref(jobInterview(), { ...practice, format: "design_round" })).toContain(
      "&format=design_round",
    );
    expect(planInterviewHref(jobInterview(), { ...practice, format: null })).not.toContain("format");
  });

  it.each([{ jobArchived: true }, { jobDescriptionId: null, jobTitle: null }])(
    "leaves_out_the_job_without_an_active_one %o",
    (row) => {
      expect(planInterviewHref(jobInterview(row), practice)).not.toContain("jd=");
      expect(prepBriefHref(jobInterview(row))).toBeNull();
    },
  );

  it.each([
    [0, "today"],
    [1, "tomorrow"],
    [5, "in 5 days"],
  ])("says_how_far_%i_days_is", (days, text) => {
    expect(daysUntilText(days)).toBe(text);
  });
});
