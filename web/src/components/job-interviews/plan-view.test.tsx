// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import { jobInterview, jobInterviewPlan } from "@/lib/job-interviews/test-data";

import { PlanView } from "./plan-view";

const refresh = vi.fn();

vi.mock("next/navigation", () => ({ useRouter: () => ({ refresh }) }));
vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

const caching = { key: "caching", displayName: "Caching", masteryScore: 20 };
const testing = { key: "testing", displayName: "Testing", masteryScore: null };
const practiceHrefs = { caching: "/drills?drill=cache-1" };

const longPlan = {
  state: "long" as const,
  weeks: [
    {
      weekStart: "2026-12-21",
      review: false,
      competencies: [caching],
      practice: [{ durationMinutes: 30, mode: "learning" }],
    },
    {
      weekStart: "2027-01-11",
      review: true,
      competencies: [testing],
      practice: [{ durationMinutes: 45, mode: "interview" }],
    },
  ],
};

const pastWeeks = [{ weekStart: "2026-12-14", activityTotal: 5, interviewsEnded: 2 }];

beforeEach(() => {
  apiFetchMock.mockReset();
  refresh.mockReset();
});

afterEach(cleanup);

describe("PlanView", () => {
  it("renders_the_weeks_of_a_long_plan_with_their_links", () => {
    render(<PlanView data={jobInterviewPlan({ plan: longPlan })} practiceHrefs={practiceHrefs} />);

    expect(screen.getByRole("heading", { name: /Week of Dec 21, 2026/ })).toBeTruthy();
    expect(screen.getByRole("heading", { name: /Week of Jan 11, 2027.*Review/ })).toBeTruthy();
    expect(screen.getByRole("link", { name: "Study this gap: Caching" }).getAttribute("href")).toBe(
      "/career-profiles/dotnet-backend-engineer/competencies/caching",
    );
    expect(screen.getByRole("link", { name: "Practice: Caching" }).getAttribute("href")).toBe(
      "/drills?drill=cache-1",
    );
    expect(screen.queryByRole("link", { name: "Practice: Testing" })).toBeNull();
    expect(
      screen
        .getByRole("link", { name: "Start a 45-minute interview in Interview Mode" })
        .getAttribute("href"),
    ).toContain("duration=45&mode=interview&from=plan&jd=jd-1");
    expect(screen.getByText("This plan is a suggestion. It is not a hiring prediction.")).toBeTruthy();
    expect(document.body.textContent).not.toMatch(/missed|streak/i);
  });

  it("renders_the_days_of_a_short_plan", () => {
    const data = jobInterviewPlan({
      plan: {
        state: "short",
        daysUntil: 1,
        days: [
          {
            date: "2026-12-26",
            kind: "study",
            prepBrief: true,
            competencies: [caching],
            practice: [],
          },
          {
            date: "2026-12-27",
            kind: "interview",
            prepBrief: true,
            competencies: [caching],
            practice: [],
          },
        ],
      },
    });
    render(<PlanView data={data} practiceHrefs={practiceHrefs} />);

    const today = screen.getByRole("region", { name: /Today/ });
    expect(within(today).getAllByRole("link")[0].getAttribute("href")).toBe(
      "/job-descriptions/jd-1?profile=dotnet-backend-engineer#prep-brief",
    );
    const interviewDay = screen.getByRole("region", { name: /Interview day/ });
    expect(within(interviewDay).getByRole("link", { name: "Study this gap: Caching" })).toBeTruthy();
    expect(within(interviewDay).queryByRole("link", { name: "Practice: Caching" })).toBeNull();
    expect(screen.queryByText("Nothing new today. Good luck.")).toBeNull();
  });

  it("leaves_out_the_prep_brief_link_of_an_archived_job", () => {
    const data = jobInterviewPlan({
      interview: jobInterview({ jobArchived: true }),
      plan: {
        state: "short",
        days: [
          { date: "2026-12-26", kind: "study", prepBrief: true, competencies: [caching], practice: [] },
        ],
      },
    });
    render(<PlanView data={data} practiceHrefs={{}} />);

    expect(screen.queryByRole("link", { name: /Prep Brief/ })).toBeNull();
  });

  it("says_that_an_empty_interview_day_holds_nothing_new", () => {
    const data = jobInterviewPlan({
      plan: {
        state: "short",
        days: [
          { date: "2027-01-12", kind: "interview", prepBrief: false, competencies: [], practice: [] },
        ],
      },
    });
    render(<PlanView data={data} practiceHrefs={{}} />);

    expect(screen.getByText("Nothing new today. Good luck.")).toBeTruthy();
  });

  it("names_a_design_round_practice_and_opens_it", () => {
    const week = {
      ...longPlan.weeks[1],
      practice: [{ durationMinutes: 45, mode: "interview", format: "design_round" }],
    };
    const data = jobInterviewPlan({ plan: { ...longPlan, weeks: [week] } });
    render(<PlanView data={data} practiceHrefs={{}} />);

    expect(
      screen
        .getByRole("link", { name: "Start a 45-minute design round in Interview Mode" })
        .getAttribute("href"),
    ).toContain("format=design_round");
  });

  it("offers_no_practice_for_an_unselected_profile", () => {
    const data = jobInterviewPlan({
      profileSelected: false,
      plan: { ...longPlan, weeks: longPlan.weeks.map((week) => ({ ...week, practice: [] })) },
    });
    render(<PlanView data={data} practiceHrefs={practiceHrefs} />);

    expect(screen.getByText("Select this Career Profile to practise it.")).toBeTruthy();
    expect(screen.queryByRole("link", { name: /interview in/ })).toBeNull();
    expect(screen.queryByRole("link", { name: /^Practice:/ })).toBeNull();
  });

  it("says_that_the_profile_is_no_longer_available", () => {
    const data = jobInterviewPlan({
      profileActive: false,
      plan: { state: "profileUnavailable" },
      pastWeeks,
    });
    render(<PlanView data={data} practiceHrefs={{}} />);

    expect(screen.getByText("This Career Profile is no longer available.")).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Past weeks" })).toBeTruthy();
  });

  it.each([
    ["done", "closed", "This interview is marked as done."],
    ["planned", "passed", "The interview date has passed."],
  ] as const)("says_it_also_for_a_%s_row_with_a_%s_plan", (status, state, sentence) => {
    const data = jobInterviewPlan({
      interview: jobInterview({ status }),
      profileActive: false,
      profileSelected: false,
      plan: { state },
    });
    render(<PlanView data={data} practiceHrefs={{}} />);

    expect(screen.getByText("This Career Profile is no longer available.")).toBeTruthy();
    expect(screen.getByText(sentence)).toBeTruthy();
    expect(screen.queryByText("Select this Career Profile to practise it.")).toBeNull();
  });

  it.each([
    [1, "1 week is not shown."],
    [4, "4 weeks are not shown."],
  ])("states_%i_hidden_weeks_before_the_last_one", (hiddenWeeks, sentence) => {
    render(
      <PlanView data={jobInterviewPlan({ plan: { ...longPlan, hiddenWeeks } })} practiceHrefs={{}} />,
    );

    const last = screen.getByRole("heading", { name: /Week of Jan 11, 2027/ });
    expect(screen.getByText(sentence).compareDocumentPosition(last)).toBe(
      Node.DOCUMENT_POSITION_FOLLOWING,
    );
  });

  it.each([
    jobInterviewPlan({ plan: longPlan, pastWeeks }),
    jobInterviewPlan({
      interview: jobInterview({ status: "done" }),
      plan: { state: "closed" },
      pastWeeks,
    }),
  ])("shows_the_two_counts_of_a_past_week", (data) => {
    render(<PlanView data={data} practiceHrefs={{}} />);

    const week = screen.getByRole("listitem", { name: "Week of Dec 14, 2026" });
    expect(week.textContent).toContain("Learning Activity: 5");
    expect(week.textContent).toContain("Interviews ended: 2");
  });

  it("asks_how_a_passed_interview_went_and_saves_the_answer", async () => {
    apiFetchMock.mockResolvedValue({} as never);
    const data = jobInterviewPlan({
      interview: jobInterview({ interviewDate: "2026-12-20" }),
      plan: { state: "passed", daysUntil: -6 },
    });
    render(<PlanView data={data} practiceHrefs={{}} />);

    expect(screen.getByText("The interview date has passed.")).toBeTruthy();
    expect(screen.getByRole("heading", { name: "How did it go?" })).toBeTruthy();
    expect(screen.getByRole("link", { name: "Add the record" }).getAttribute("href")).toBe(
      "/job-interviews/row-1/record",
    );
    expect(screen.queryByRole("button", { name: "Mark as done" })).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Skip" }));

    await waitFor(() => expect(refresh).toHaveBeenCalled());
    const [path, init] = apiFetchMock.mock.calls[0];
    expect(path).toBe("/api/v1/job-interviews/row-1/record");
    expect(init?.method).toBe("PUT");
    expect(JSON.parse(String(init?.body))).toEqual({
      result: null,
      notes: null,
      recordedAt: null,
      questions: [],
    });
  });

  it("asks_on_the_interview_day_without_saying_that_the_date_has_passed", () => {
    const data = jobInterviewPlan({
      interview: jobInterview({ interviewDate: "2026-12-26" }),
      plan: { state: "short", daysUntil: 0 },
    });
    render(<PlanView data={data} practiceHrefs={{}} />);

    expect(screen.getByRole("button", { name: "Skip" })).toBeTruthy();
    expect(screen.queryByText("The interview date has passed.")).toBeNull();
  });

  it("saves_a_new_date_or_a_cancellation_and_shows_a_refusal", async () => {
    apiFetchMock.mockResolvedValueOnce({} as never);
    const data = jobInterviewPlan({
      interview: jobInterview({ interviewDate: "2026-12-20" }),
      plan: { state: "passed", daysUntil: -6 },
    });
    render(<PlanView data={data} practiceHrefs={{}} />);

    fireEvent.change(screen.getByLabelText("New date"), { target: { value: "2027-02-01" } });
    fireEvent.click(screen.getByRole("button", { name: "Change the date" }));
    await waitFor(() => expect(apiFetchMock).toHaveBeenCalledTimes(1));
    expect(JSON.parse(String(apiFetchMock.mock.calls[0][1]?.body))).toMatchObject({
      interviewDate: "2027-02-01",
      status: "planned",
    });

    apiFetchMock.mockRejectedValueOnce(
      new ApiError(400, "One or more validation errors occurred.", "VALIDATION", {
        status: ["That status is not allowed."],
      }),
    );
    const cancel = screen.getByRole("button", { name: "Mark as cancelled" });
    await waitFor(() => expect((cancel as HTMLButtonElement).disabled).toBe(false));
    fireEvent.click(cancel);

    expect((await screen.findByRole("alert")).textContent).toBe("That status is not allowed.");
    expect(JSON.parse(String(apiFetchMock.mock.calls[1][1]?.body))).toMatchObject({
      status: "cancelled",
    });
  });
});

describe("PlanView today (R48)", () => {
  const solid = () =>
    screen
      .queryAllByRole("link")
      .filter((link) => link.classList.contains("bg-primary"))
      .map((link) => link.getAttribute("aria-label") ?? link.textContent);
  const interview30 = { durationMinutes: 30, mode: "learning" };

  it("marks only the week that contains today", () => {
    render(<PlanView data={jobInterviewPlan({ plan: longPlan })} practiceHrefs={practiceHrefs} />);

    expect(screen.getAllByRole("heading", { level: 2 }).map((node) => node.textContent)).toEqual([
      "This week · Week of Dec 21, 2026",
      "Week of Jan 11, 2027 · Review",
    ]);
    expect(solid()).toEqual(["Practice: Caching"]);
  });

  it.each(["2026-12-21", "2026-12-27"])("counts %s as a day of that week", (today) => {
    render(<PlanView data={jobInterviewPlan({ today, plan: longPlan })} practiceHrefs={{}} />);

    expect(screen.getByRole("heading", { name: /^This week · Week of Dec 21, 2026/ })).toBeTruthy();
  });

  it("gives the solid button to the first interview when no competency has practice", () => {
    render(<PlanView data={jobInterviewPlan({ plan: longPlan })} practiceHrefs={{}} />);

    expect(solid()).toEqual(["Start a 30-minute interview in Learning Mode"]);
  });

  it("uses only today in a short plan", () => {
    const day = (date: string) => ({
      date,
      kind: "study" as const,
      prepBrief: false,
      competencies: [caching],
      practice: [interview30],
    });
    render(
      <PlanView
        data={jobInterviewPlan({
          plan: { state: "short", days: [day("2026-12-26"), day("2026-12-27")] },
        })}
        practiceHrefs={practiceHrefs}
      />,
    );

    expect(solid()).toEqual(["Practice: Caching"]);
    expect(
      within(screen.getByRole("region", { name: /Today/ })).getByRole("link", {
        name: "Practice: Caching",
      }).classList.contains("bg-primary"),
    ).toBe(true);
  });

  it("has no solid practice for an unselected profile or a week that is not this one", () => {
    const { rerender } = render(
      <PlanView
        data={jobInterviewPlan({ profileSelected: false, plan: longPlan })}
        practiceHrefs={practiceHrefs}
      />,
    );
    expect(solid()).toEqual([]);

    rerender(
      <PlanView
        data={jobInterviewPlan({ today: "2027-01-05", plan: longPlan })}
        practiceHrefs={practiceHrefs}
      />,
    );
    expect(solid()).toEqual([]);
  });

  it("leaves the solid button to Add the record", () => {
    const data = jobInterviewPlan({
      interview: jobInterview({ interviewDate: "2026-12-26" }),
      plan: {
        state: "short",
        daysUntil: 0,
        days: [
          {
            date: "2026-12-26",
            kind: "interview",
            prepBrief: false,
            competencies: [],
            practice: [interview30],
          },
        ],
      },
    });
    render(<PlanView data={data} practiceHrefs={{}} />);

    expect(solid()).toEqual(["Add the record"]);
  });
});
