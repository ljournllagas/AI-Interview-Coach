// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { ApiError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import { interviewRecord } from "@/lib/job-interviews/test-data";
import type { InterviewRecord } from "@/lib/job-interviews/types";

import JobInterviewRecordPage from "./page";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/job-interviews/row-1/record" }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
  useRouter: () => ({ refresh: vi.fn(), push: vi.fn() }),
}));

vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn() }));

const serverApiJsonMock = vi.mocked(serverApiJson);

function serve(record: Partial<InterviewRecord>) {
  serverApiJsonMock.mockImplementation(async (path: string) => {
    if (path === "/api/v1/job-interviews/row-1/record") return interviewRecord(record) as never;
    if (path === "/api/v1/career-profiles") {
      return [{ key: "dotnet-backend-engineer", displayName: "Dotnet Backend Engineer" }] as never;
    }
    throw new ApiError(500, "Boom");
  });
}

async function renderPage() {
  render(await JobInterviewRecordPage({ params: Promise.resolve({ id: "row-1" }) }));
}

beforeEach(() => {
  serverApiJsonMock.mockReset();
  vi.useFakeTimers({ toFake: ["Date"] });
  vi.setSystemTime(new Date("2026-12-26T04:00:00Z"));
});
afterEach(() => {
  cleanup();
  vi.useRealTimers();
});

describe("JobInterviewRecordPage", () => {
  it("shows_the_form_on_the_interview_date_also_when_the_other_reads_fail", async () => {
    serve({ interviewDate: "2026-12-26" });
    await renderPage();

    expect(screen.getByRole("heading", { name: "Acme technical round" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Add questions" })).toBeTruthy();
  });

  it("shows_no_form_before_the_interview_date", async () => {
    serve({ interviewDate: "2026-12-27" });
    await renderPage();

    expect(screen.getByText("The record opens on the interview date.")).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Save" })).toBeNull();
  });

  it("shows_no_form_for_a_cancelled_date", async () => {
    serve({ status: "cancelled" });
    await renderPage();

    expect(
      screen.getByText("This interview is cancelled, so its record cannot change."),
    ).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Save" })).toBeNull();
  });

  it("says_that_an_unknown_date_was_not_found", async () => {
    serverApiJsonMock.mockRejectedValue(new ApiError(404, "Not found", "JOB_INTERVIEW_NOT_FOUND"));
    await renderPage();

    expect(screen.getByText("This interview date was not found.")).toBeTruthy();
    expect(screen.getByRole("link", { name: "Go to Progress" }).getAttribute("href")).toBe(
      "/progress",
    );
  });

  it("offers_another_try_after_a_failed_load", async () => {
    serverApiJsonMock.mockRejectedValue(new ApiError(500, "Boom"));
    await renderPage();

    expect(screen.getByRole("button", { name: "Try again" })).toBeTruthy();
  });
});
