// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import { jobInterview, jobInterviewPlan } from "@/lib/job-interviews/test-data";
import type { JobInterview, JobInterviewPlan } from "@/lib/job-interviews/types";

import { RealInterviewsCard } from "./real-interviews-card";

vi.mock("next/navigation", () => ({ useRouter: () => ({ refresh: vi.fn() }) }));
vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

const profiles = [
  { key: "dotnet-backend-engineer", displayName: "Dotnet Backend Engineer" },
  { key: "ai-engineer", displayName: "AI Engineer" },
];

const plan = jobInterviewPlan({
  plan: {
    weeks: [
      {
        weekStart: "2026-12-21",
        review: false,
        competencies: [{ key: "caching", displayName: "Caching", masteryScore: 20 }],
        practice: [],
      },
    ],
  },
});

function serve(rows: JobInterview[], planView: JobInterviewPlan = plan) {
  apiFetchMock.mockImplementation(async (path: string, init?: RequestInit) => {
    if (init?.method) return undefined as never;
    if (path === "/api/v1/job-interviews") return rows as never;
    return planView as never;
  });
}

function writes() {
  return apiFetchMock.mock.calls.filter(([, init]) => init?.method);
}

async function item(label: string) {
  return (await screen.findByRole("link", { name: label })).closest("li")!;
}

beforeEach(() => {
  apiFetchMock.mockReset();
  vi.useFakeTimers({ toFake: ["Date"] });
  vi.setSystemTime(new Date("2026-12-26T04:00:00Z"));
});

afterEach(() => {
  cleanup();
  vi.useRealTimers();
});

describe("RealInterviewsCard", () => {
  it("lists_all_rows_in_order_with_their_plan_links", async () => {
    serve([
      jobInterview({ id: "b", label: "Passed round", interviewDate: "2026-12-20" }),
      jobInterview({ id: "c", label: "Closed round", status: "cancelled" }),
      jobInterview({ id: "a", label: "Next round", jobDescriptionId: null, jobTitle: null }),
    ]);
    render(<RealInterviewsCard profiles={profiles} />);

    const link = await screen.findByRole("link", { name: "Next round" });
    expect(link.getAttribute("href")).toBe("/job-interviews/a");
    const list = screen.getByRole("list", { name: "Interview dates" });
    expect(
      within(list)
        .getAllByRole("link")
        .map((entry) => entry.textContent),
    ).toEqual(["Next round", "Passed round", "Add the record", "Closed round"]);
    const next = await item("Next round");
    expect(next.textContent).toContain("Jan 12, 2027");
    expect(next.textContent).toContain("Technical");
    expect(next.textContent).toContain("Planned");
    expect(within(await item("Passed round")).getByRole("heading", { name: "How did it go?" })).toBeTruthy();
    expect(within(next).queryByRole("heading", { name: "How did it go?" })).toBeNull();
  });

  it("shows_the_current_week_of_the_nearest_upcoming_row", async () => {
    serve([jobInterview()]);
    render(<RealInterviewsCard profiles={profiles} />);

    expect(await screen.findByText("This week: Caching")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/job-interviews/row-1/plan");
  });

  it("shows_today_of_a_short_plan", async () => {
    serve(
      [jobInterview()],
      jobInterviewPlan({
        plan: {
          state: "short",
          days: [
            {
              date: "2026-12-26",
              kind: "study",
              prepBrief: false,
              competencies: [{ key: "testing", displayName: "Testing", masteryScore: null }],
              practice: [],
            },
          ],
        },
      }),
    );
    render(<RealInterviewsCard profiles={profiles} />);

    expect(await screen.findByText("Today: Testing")).toBeTruthy();
  });

  it("shows_only_the_rows_of_its_job_and_adds_one_for_it", async () => {
    serve([jobInterview({ id: "other", label: "Other job", jobDescriptionId: "jd-2" })]);
    render(
      <RealInterviewsCard
        jobDescriptionId="jd-1"
        profiles={profiles}
        defaultProfileKey="ai-engineer"
      />,
    );

    expect(await screen.findByText("No interview dates yet.")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Add an interview date" }));
    expect((screen.getByLabelText("Label") as HTMLInputElement).value).toBe("");
    expect((screen.getByLabelText("Round type") as HTMLSelectElement).value).toBe("");
    expect((screen.getByLabelText("Hours each week") as HTMLInputElement).value).toBe("5");
    fireEvent.change(screen.getByLabelText("Label"), { target: { value: "Onsite" } });
    fireEvent.change(screen.getByLabelText("Round type"), { target: { value: "final" } });
    fireEvent.change(screen.getByLabelText("Interview date"), { target: { value: "2027-01-20" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(screen.queryByLabelText("Label")).toBeNull());
    const [path, init] = writes()[0];
    expect(path).toBe("/api/v1/job-interviews");
    expect(init?.method).toBe("POST");
    expect(JSON.parse(String(init?.body))).toEqual({
      jobDescriptionId: "jd-1",
      careerProfileKey: "ai-engineer",
      targetLevel: "mid",
      label: "Onsite",
      roundType: "final",
      interviewDate: "2027-01-20",
      hoursPerWeek: 5,
    });
  });

  it("edits_a_row_and_keeps_its_unselected_profile_as_an_option", async () => {
    serve([jobInterview({ careerProfileKey: "data-engineer", careerProfileName: "Data Engineer" })]);
    render(<RealInterviewsCard profiles={profiles} />);

    fireEvent.click(within(await item("Acme technical round")).getByRole("button", { name: "Edit" }));
    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).value).toBe(
      "data-engineer",
    );
    fireEvent.change(screen.getByLabelText("Label"), { target: { value: "Acme final" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(writes()).toHaveLength(1));
    const [path, init] = writes()[0];
    expect(path).toBe("/api/v1/job-interviews/row-1");
    expect(init?.method).toBe("PUT");
    expect(JSON.parse(String(init?.body))).toMatchObject({
      label: "Acme final",
      careerProfileKey: "data-engineer",
      interviewDate: "2027-01-12",
    });
  });

  it("keeps_the_form_open_with_the_reason_when_a_save_is_refused", async () => {
    serve([]);
    render(<RealInterviewsCard profiles={profiles} />);
    fireEvent.click(await screen.findByRole("button", { name: "Add an interview date" }));
    fireEvent.change(screen.getByLabelText("Label"), { target: { value: "Onsite" } });
    fireEvent.change(screen.getByLabelText("Round type"), { target: { value: "final" } });
    fireEvent.change(screen.getByLabelText("Interview date"), { target: { value: "2027-01-20" } });
    apiFetchMock.mockRejectedValueOnce(
      new ApiError(400, "One or more validation errors occurred.", "VALIDATION", {
        interviewDate: ["Choose a date from today to 365 days from today."],
      }),
    );
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect((await screen.findByRole("alert")).textContent).toBe(
      "Choose a date from today to 365 days from today.",
    );
    expect((screen.getByLabelText("Label") as HTMLInputElement).value).toBe("Onsite");
  });

  it("deletes_a_row_only_after_confirmation", async () => {
    serve([jobInterview()]);
    render(<RealInterviewsCard profiles={profiles} />);

    fireEvent.click(within(await item("Acme technical round")).getByRole("button", { name: "Delete" }));
    const dialog = await screen.findByRole("dialog", { name: "Delete this interview date?" });
    expect(writes()).toHaveLength(0);
    expect(
      within(dialog).getByText(
        "The date, its plan and its record (result, notes, questions and answers) are removed, with every practice drill made from those questions and its feedback. This cannot be undone.",
      ),
    ).toBeTruthy();
    fireEvent.click(within(dialog).getByRole("button", { name: "Delete" }));

    await waitFor(() => expect(writes()).toHaveLength(1));
    expect(writes()[0]).toEqual(["/api/v1/job-interviews/row-1", { method: "DELETE" }]);
  });

  it.each([
    ["/api/v1/job-interviews", "Your interview dates could not be loaded."],
    ["/api/v1/job-interviews/row-1/plan", "The plan of your next interview could not be loaded."],
  ])(
    "shows_an_error_and_loads_again_after_a_failed_%s",
    async (failing, message) => {
      let failed = false;
      apiFetchMock.mockImplementation(async (path: string) => {
        if (path === failing && !failed) {
          failed = true;
          throw new ApiError(500, "Boom");
        }
        return (path === "/api/v1/job-interviews" ? [jobInterview()] : plan) as never;
      });
      render(<RealInterviewsCard profiles={profiles} />);

      expect((await screen.findByRole("alert")).textContent).toBe(message);
      fireEvent.click(screen.getByRole("button", { name: "Try again" }));

      expect(await screen.findByText("This week: Caching")).toBeTruthy();
      expect(screen.queryByRole("button", { name: "Try again" })).toBeNull();
    },
  );

  it("drops_the_dates_error_as_soon_as_a_retry_loads_the_dates", async () => {
    let calls = 0;
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path !== "/api/v1/job-interviews") return new Promise(() => {}) as never;
      calls += 1;
      if (calls === 1) throw new ApiError(500, "Boom");
      return [jobInterview()] as never;
    });
    render(<RealInterviewsCard profiles={profiles} />);

    fireEvent.click(await screen.findByRole("button", { name: "Try again" }));

    await screen.findByRole("list", { name: "Interview dates" });
    expect(screen.queryByRole("alert")).toBeNull();
  });

  const dateLocked =
    "This interview has a record, so its date cannot change. Add the next round instead.";
  const today = jobInterview({ interviewDate: "2026-12-26" });

  it("asks_about_a_due_row_with_the_record_link_and_skip", async () => {
    serve([today]);
    render(<RealInterviewsCard profiles={profiles} />);
    const row = within(await item("Acme technical round"));

    expect(row.getByRole("heading", { name: "How did it go?" })).toBeTruthy();
    expect(row.getByRole("link", { name: "Add the record" }).getAttribute("href")).toBe(
      "/job-interviews/row-1/record",
    );
    for (const name of ["Skip", "Change the date", "Mark as cancelled"]) {
      expect(row.getByRole("button", { name })).toBeTruthy();
    }
    expect(row.queryByRole("button", { name: "Mark as done" })).toBeNull();
  });

  it("skips_with_an_empty_record_and_reads_the_rows_again", async () => {
    serve([today]);
    render(<RealInterviewsCard profiles={profiles} />);
    const skip = await screen.findByRole("button", { name: "Skip" });
    serve([{ ...today, status: "done", recordedAt: "2026-12-26T04:00:00Z" }]);
    fireEvent.click(skip);

    await waitFor(() => expect(screen.queryByRole("button", { name: "Skip" })).toBeNull());
    const [path, init] = writes()[0];
    expect(path).toBe("/api/v1/job-interviews/row-1/record");
    expect(init?.method).toBe("PUT");
    expect(JSON.parse(String(init?.body))).toEqual({
      result: null,
      notes: null,
      recordedAt: null,
      questions: [],
    });
  });

  it("reads_the_rows_again_and_keeps_the_server_text_when_skip_is_refused", async () => {
    serve([today]);
    render(<RealInterviewsCard profiles={profiles} />);
    const skip = await screen.findByRole("button", { name: "Skip" });
    apiFetchMock.mockImplementation(async (path: string, init?: RequestInit) => {
      if (init?.method) {
        throw new ApiError(409, "A record is there already.", "JOB_INTERVIEW_RECORD_CHANGED");
      }
      if (path === "/api/v1/job-interviews") {
        return [{ ...today, status: "done", recordedAt: "2026-12-26T04:00:00Z" }] as never;
      }
      return plan as never;
    });
    fireEvent.click(skip);

    await waitFor(() => expect(screen.queryByRole("button", { name: "Skip" })).toBeNull());
    expect(screen.getByRole("alert").textContent).toBe("A record is there already.");
  });

  it.each([
    ["the prompt", "New date", "Change the date"],
    ["the edit form", "Interview date", "Save"],
  ])("says_that_a_recorded_date_cannot_change_from_%s", async (from, label, submit) => {
    serve([today]);
    render(<RealInterviewsCard profiles={profiles} />);
    await screen.findByRole("button", { name: "Skip" });
    if (from === "the edit form") fireEvent.click(screen.getByRole("button", { name: "Edit" }));
    apiFetchMock.mockRejectedValue(new ApiError(409, dateLocked, "JOB_INTERVIEW_RECORDED"));
    fireEvent.change(screen.getByLabelText(label), { target: { value: "2027-02-01" } });
    fireEvent.click(screen.getByRole("button", { name: submit }));

    expect((await screen.findByRole("alert")).textContent).toBe(dateLocked);
  });
});
