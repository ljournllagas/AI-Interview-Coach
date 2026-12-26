// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { ApiError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import { jobInterviewPlan } from "@/lib/job-interviews/test-data";

import JobInterviewPlanPage from "./page";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/job-interviews/row-1" }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
  useRouter: () => ({ refresh: vi.fn() }),
}));

vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn() }));

const serverApiJsonMock = vi.mocked(serverApiJson);

async function renderPage() {
  render(await JobInterviewPlanPage({ params: Promise.resolve({ id: "row-1" }) }));
}

beforeEach(() => {
  serverApiJsonMock.mockReset();
});
afterEach(cleanup);

describe("JobInterviewPlanPage", () => {
  it("says_that_an_unknown_date_was_not_found_and_links_to_progress", async () => {
    serverApiJsonMock.mockRejectedValue(new ApiError(404, "Not found", "JOB_INTERVIEW_NOT_FOUND"));
    await renderPage();

    expect(screen.getByRole("heading", { name: "Interview date not found" })).toBeTruthy();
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

  it("links_each_competency_to_its_first_practice_item_for_the_level", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/job-interviews/row-1/plan") {
        return jobInterviewPlan({
          plan: {
            weeks: [
              {
                weekStart: "2026-12-21",
                review: false,
                competencies: [{ key: "no-drills", displayName: "Caching", masteryScore: null }],
                practice: [],
              },
            ],
          },
        }) as never;
      }
      if (path === "/api/v1/career-profiles/dotnet-backend-engineer/competencies") {
        return {
          competencies: [{ key: "no-drills", displayName: "Caching", coverageWeight: 10 }],
        } as never;
      }
      if (path === "/api/v1/interview-prep/dotnet-backend-engineer") {
        return {
          items: [
            { id: "junior-question", competencyKey: "no-drills", level: "junior" },
            { id: "senior-question", competencyKey: "no-drills", level: "senior" },
          ],
        } as never;
      }
      return [] as never;
    });
    await renderPage();

    expect(screen.getByRole("link", { name: "Practice: Caching" }).getAttribute("href")).toBe(
      "/drills?profile=dotnet-backend-engineer&competency=no-drills&question=senior-question#prep-bank",
    );
  });

  it("renders_the_plan_when_the_practice_sources_cannot_be_read", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/job-interviews/row-1/plan") {
        return jobInterviewPlan({
          plan: {
            weeks: [
              {
                weekStart: "2026-12-21",
                review: true,
                competencies: [{ key: "caching", displayName: "Caching", masteryScore: null }],
                practice: [],
              },
            ],
          },
        }) as never;
      }
      throw new ApiError(500, "Boom");
    });
    await renderPage();

    expect(screen.getByRole("heading", { name: "Acme technical round" })).toBeTruthy();
    expect(screen.getByRole("link", { name: "Study this gap: Caching" })).toBeTruthy();
    expect(screen.queryByRole("link", { name: "Practice: Caching" })).toBeNull();
  });
});
