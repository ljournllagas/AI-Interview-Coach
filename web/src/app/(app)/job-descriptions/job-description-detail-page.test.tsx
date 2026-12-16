// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import type { Bootstrap } from "@/lib/api/client";
import { apiFetch } from "@/lib/api/client";
import { ApiError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";

import JobDescriptionPage from "./[id]/page";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/job-descriptions/job-1" }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
  notFound: () => {
    throw new Error("notFound");
  },
  useRouter: () => ({ push: vi.fn(), refresh: vi.fn() }),
}));

vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn() }));
vi.mock("@/lib/api/client", () => ({
  apiFetch: vi.fn(),
  invalidateBootstrap: vi.fn(),
  getBootstrap: vi.fn(async () => ({ consentVersion: "2026-12-10" })),
}));

const serverApiJsonMock = vi.mocked(serverApiJson);
const apiFetchMock = vi.mocked(apiFetch);

const bootstrap: Bootstrap = {
  appVersion: "dev",
  profileComplete: true,
  aiConsentState: "current",
  consentVersion: "2026-12-10",
  voiceConsentState: "current",
  voiceConsentVersion: "2026-12-13",
  csrfToken: "token",
  budget: {
    capPhp: 1000,
    spentPhp: 100,
    reservedPhp: 0,
    remainingPhp: 900,
    warning: false,
  },
};

const job = {
  id: "job-1",
  title: "Backend Engineer",
  company: "Acme",
  status: "active",
  latestVersion: {
    id: "version-1",
    versionNumber: 2,
    text: "Build APIs",
    analysis: {
      title: "Backend Engineer",
      company: "Acme",
      summary: "Build APIs",
      seniority: "senior",
      requiredSkills: [{ name: "C#", skillKey: "csharp" }],
      niceToHaveSkills: [],
      responsibilities: ["Design APIs"],
    },
    analysisStatus: "completed",
    analysisEdited: false,
    used: false,
    updatedAt: "2026-12-16T00:00:00Z",
  },
};

const profiles = [
  {
    key: "dotnet-backend-engineer",
    displayName: ".NET Backend Engineer",
    description: "",
    currentVersion: 2,
  },
];

const resumes = [
  {
    id: "resume-1",
    displayName: "Backend CV",
    status: "active",
    latestVersionNumber: 2,
    extractionStatus: "completed",
    analysisStatus: "completed",
    updatedAt: "2026-12-16T00:00:00Z",
  },
];

const resumeDetail = {
  id: "resume-1",
  displayName: "Backend CV",
  status: "active",
  latestVersion: {
    id: "resume-version-1",
    versionNumber: 2,
    originalFileName: "cv.pdf",
    contentType: "application/pdf",
    fileSizeBytes: 1,
    extractionStatus: "completed",
    extractionError: null,
    extractedText: "Six years of C#.",
    analysis: {
      summary: "Backend engineer.",
      senioritySignal: "senior",
      yearsOfExperience: 6,
      skills: [{ name: "C#", skillKey: "csharp" }],
      roles: [],
    },
    analysisStatus: "completed",
    analysisEdited: false,
    used: false,
    updatedAt: "2026-12-16T00:00:00Z",
  },
};

function setupApi() {
  serverApiJsonMock.mockImplementation(async (path: string) => {
    switch (path) {
      case "/api/v1/job-descriptions/job-1":
        return job as never;
      case "/api/v1/skills":
        return [] as never;
      case "/api/v1/bootstrap":
        return bootstrap as never;
      case "/api/v1/career-profiles":
        return profiles as never;
      case "/api/v1/resumes":
        return resumes as never;
      case "/api/v1/developer-profile":
        return { defaultCareerProfileKey: "dotnet-backend-engineer" } as never;
      case "/api/v1/resumes/resume-1":
        return resumeDetail as never;
      default:
        throw new Error(`unexpected path: ${path}`);
    }
  });
}

beforeEach(() => {
  serverApiJsonMock.mockReset();
  apiFetchMock.mockReset();
});

afterEach(cleanup);

describe("JobDescriptionPage", () => {
  it("renders_job_page_with_prep_brief_options", async () => {
    setupApi();
    apiFetchMock.mockRejectedValueOnce(
      new ApiError(404, "Prep brief not found.", "PREP_BRIEF_NOT_FOUND"),
    );

    render(await JobDescriptionPage({ params: Promise.resolve({ id: "job-1" }) }));

    expect(screen.getByRole("heading", { name: "Job description: Backend Engineer" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Prep brief" })).toBeTruthy();
    expect(
      await screen.findByText("No prep brief yet. Generate one for this job description."),
    ).toBeTruthy();
    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).value).toBe(
      "dotnet-backend-engineer",
    );
    expect((screen.getByLabelText("Resume") as HTMLSelectElement).value).toBe("resume-version-1");
    expect(screen.getByRole("option", { name: "Backend CV · version 2" })).toBeTruthy();
    const paths = serverApiJsonMock.mock.calls.map(([path]) => path);
    expect(paths).toContain("/api/v1/job-descriptions/job-1");
    expect(paths).toContain("/api/v1/career-profiles");
    expect(paths).toContain("/api/v1/resumes");
    expect(paths).toContain("/api/v1/developer-profile");
    expect(paths).toContain("/api/v1/resumes/resume-1");
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/job-descriptions/job-1/prep-brief?careerProfileKey=dotnet-backend-engineer&resumeVersionId=resume-version-1",
    );
  });

  it("tolerates_profile_resume_and_default_profile_fetch_failures", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      switch (path) {
        case "/api/v1/job-descriptions/job-1":
          return job as never;
        case "/api/v1/skills":
          return [] as never;
        case "/api/v1/bootstrap":
          return bootstrap as never;
        case "/api/v1/career-profiles":
          throw new Error("profiles unavailable");
        case "/api/v1/resumes":
          throw new Error("resumes unavailable");
        case "/api/v1/developer-profile":
          throw new Error("profile unavailable");
        default:
          throw new Error(`unexpected path: ${path}`);
      }
    });

    render(await JobDescriptionPage({ params: Promise.resolve({ id: "job-1" }) }));

    expect(screen.getByRole("heading", { name: "Job description: Backend Engineer" })).toBeTruthy();
    expect(
      screen.getByText("No active Career Profile is available to generate a prep brief."),
    ).toBeTruthy();
    expect(apiFetchMock).not.toHaveBeenCalled();
  });

  it("drops_an_active_resume_when_its_detail_fetch_fails", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      switch (path) {
        case "/api/v1/job-descriptions/job-1":
          return job as never;
        case "/api/v1/skills":
          return [] as never;
        case "/api/v1/bootstrap":
          return bootstrap as never;
        case "/api/v1/career-profiles":
          return profiles as never;
        case "/api/v1/resumes":
          return resumes as never;
        case "/api/v1/developer-profile":
          return { defaultCareerProfileKey: "dotnet-backend-engineer" } as never;
        case "/api/v1/resumes/resume-1":
          throw new Error("resume detail unavailable");
        default:
          throw new Error(`unexpected path: ${path}`);
      }
    });
    apiFetchMock.mockRejectedValueOnce(
      new ApiError(404, "Prep brief not found.", "PREP_BRIEF_NOT_FOUND"),
    );

    render(await JobDescriptionPage({ params: Promise.resolve({ id: "job-1" }) }));

    expect(
      await screen.findByText("No prep brief yet. Generate one for this job description."),
    ).toBeTruthy();
    expect(screen.queryByRole("option", { name: "Backend CV · version 2" })).toBeNull();
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/job-descriptions/job-1/prep-brief?careerProfileKey=dotnet-backend-engineer",
    );
  });

  it("skips_inactive_resumes_without_fetching_their_details", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      switch (path) {
        case "/api/v1/job-descriptions/job-1":
          return job as never;
        case "/api/v1/skills":
          return [] as never;
        case "/api/v1/bootstrap":
          return bootstrap as never;
        case "/api/v1/career-profiles":
          return profiles as never;
        case "/api/v1/resumes":
          return [
            ...resumes,
            {
              id: "resume-2",
              displayName: "Archived CV",
              status: "archived",
              latestVersionNumber: 1,
              extractionStatus: "completed",
              analysisStatus: "completed",
              updatedAt: "2026-12-15T00:00:00Z",
            },
          ] as never;
        case "/api/v1/developer-profile":
          return { defaultCareerProfileKey: "dotnet-backend-engineer" } as never;
        case "/api/v1/resumes/resume-1":
          return resumeDetail as never;
        default:
          throw new Error(`unexpected path: ${path}`);
      }
    });
    apiFetchMock.mockRejectedValueOnce(
      new ApiError(404, "Prep brief not found.", "PREP_BRIEF_NOT_FOUND"),
    );

    render(await JobDescriptionPage({ params: Promise.resolve({ id: "job-1" }) }));

    expect(
      await screen.findByText("No prep brief yet. Generate one for this job description."),
    ).toBeTruthy();
    expect(screen.queryByRole("option", { name: /Archived CV/ })).toBeNull();
    expect(screen.getByRole("option", { name: "Backend CV · version 2" })).toBeTruthy();
    const paths = serverApiJsonMock.mock.calls.map(([path]) => path);
    expect(paths).not.toContain("/api/v1/resumes/resume-2");
  });

  it("redirects_unauthenticated_and_not_found_on_404", async () => {
    serverApiJsonMock.mockRejectedValue(new UnauthorizedError());
    await expect(
      JobDescriptionPage({ params: Promise.resolve({ id: "job-1" }) }),
    ).rejects.toThrow("redirect:/signin?returnUrl=%2Fjob-descriptions%2Fjob-1");

    serverApiJsonMock.mockReset();
    serverApiJsonMock.mockRejectedValue(
      new ApiError(404, "Job description not found.", "JOB_DESCRIPTION_NOT_FOUND"),
    );
    await expect(
      JobDescriptionPage({ params: Promise.resolve({ id: "job-1" }) }),
    ).rejects.toThrow("notFound");
  });
});
