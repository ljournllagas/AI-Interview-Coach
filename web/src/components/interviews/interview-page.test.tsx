// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import InterviewPage from "@/app/(app)/interviews/[id]/page";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson, serverApiJsonOrNull } from "@/lib/api/server-fetch";
import type { InterviewDetail } from "@/lib/interviews/types";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/interviews/interview-1" }),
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

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn() }));
vi.mock("@/lib/api/server-fetch", () => ({
  serverApiJson: vi.fn(),
  serverApiJsonOrNull: vi.fn(),
}));
vi.mock("@/components/interviews/interview-room", () => ({
  InterviewRoom: (props: {
    profileName?: string;
    competencyGuidance?: unknown;
    codeLanguage?: string;
    studyHubCompetencyKeys?: readonly string[] | null;
    rubric?: unknown;
  }) => (
    <div
      data-testid="room"
      data-profile={props.profileName ?? ""}
      data-guidance={JSON.stringify(props.competencyGuidance ?? null)}
      data-code-language={props.codeLanguage ?? ""}
      data-study-hub={JSON.stringify(props.studyHubCompetencyKeys ?? null)}
      data-rubric={JSON.stringify(props.rubric ?? null)}
    />
  ),
}));

const serverApiJsonMock = vi.mocked(serverApiJson);
const serverApiJsonOrNullMock = vi.mocked(serverApiJsonOrNull);

const competenciesFixture = {
  key: "dotnet-backend-engineer",
  version: 2,
  rubricVersion: "1",
  rubricDimensions: [],
  competencies: [
    {
      key: "dotnet.async-concurrency",
      category: "C# and .NET runtime",
      displayName: "Async and concurrency",
      description: "Async description.",
      coverageWeight: 0.07,
      levelExpectations: {
        junior: "Junior async expectation.",
        mid: "Mid async expectation.",
        senior: "Senior async expectation.",
        architect: "Architect async expectation.",
      },
      skills: [],
    },
  ],
};

const readyInterview: InterviewDetail = {
  id: "interview-1",
  status: "ready",
  pausedReason: null,
  careerProfileKey: "dotnet-backend-engineer",
  profileVersionNumber: 1,
  rubricVersion: "r1",
  targetLevel: "mid",
  startingLevel: "mid",
  targetRoleTitle: "Engineer",
  mode: "interview",
  channel: "text",
  durationLimitMinutes: 30,
  activeSeconds: 0,
  coverage: [],
  reservationPhp: 12.88,
  createdAt: "2026-12-13T00:00:00Z",
  startedAt: null,
  endedAt: null,
  abandonedAt: null,
  expiredAt: null,
  lastSeenAt: null,
  jobDescriptionVersionId: null,
  jobDescriptionId: null,
  jobDescriptionName: null,
  jobDescriptionVersionNumber: null,
  resumeVersionId: null,
  resumeId: null,
  resumeName: null,
  resumeVersionNumber: null,
  resumeExpiresAt: null,
};

const rubricFixture = {
  key: "dotnet-backend-engineer",
  version: 3,
  rubricVersion: "r2",
  dimensions: [
    {
      key: "technical_accuracy",
      displayName: "Technical accuracy",
      weight: 0.35,
      evidenceRequirement: "Show worked reasoning.",
      anchors: [
        { band: "7-8", description: "Strong." },
        { band: "9-10", description: "Exceptional." },
      ],
    },
  ],
};

function mockInterview(
  interview: InterviewDetail,
  options: {
    failCompetencies?: boolean;
    failCurrentCompetencies?: boolean;
    failProfileDetail?: boolean;
    failRubric?: boolean;
    rubric?: unknown;
    profiles?: { key: string; displayName: string }[];
    profileDetail?: { codingCapabilities?: unknown };
  } = {},
) {
  const rubricPath = `/api/v1/career-profiles/${encodeURIComponent(interview.careerProfileKey)}/rubric?version=${interview.profileVersionNumber}`;
  serverApiJsonOrNullMock.mockImplementation(async (path: string) => {
    if (path === "/api/v1/career-profiles/dotnet-backend-engineer/competencies") {
      if (options.failCurrentCompetencies) return null as never;
      return competenciesFixture as never;
    }
    throw new Error(`unexpected serverApiJsonOrNull path: ${path}`);
  });
  serverApiJsonMock.mockImplementation(async (path: string) => {
    switch (path) {
      case "/api/v1/interviews/interview-1":
        return interview as never;
      case "/api/v1/bootstrap":
        return {
          budget: { capPhp: 1000, spentPhp: 0, reservedPhp: 12.88, remainingPhp: 987.12 },
          voiceConsentState: "current",
          voiceConsentVersion: "2026-12-13",
        } as never;
      case "/api/v1/career-profiles":
        return (options.profiles ?? []) as never;
      case "/api/v1/career-profiles/dotnet-backend-engineer":
      case "/api/v1/career-profiles/ai-engineer":
        if (options.failProfileDetail) throw new Error("profile detail unavailable");
        return (options.profileDetail ?? { codingCapabilities: [] }) as never;
      case "/api/v1/career-profiles/dotnet-backend-engineer/competencies?version=1":
        if (options.failCompetencies) throw new Error("competencies unavailable");
        return competenciesFixture as never;
      case rubricPath:
        if (options.failRubric) throw new Error("rubric unavailable");
        return (options.rubric ?? null) as never;
      case "/api/v1/interviews/interview-1/transcript":
        return { interview, turns: [] } as never;
      default:
        throw new Error(`unexpected path: ${path}`);
    }
  });
}

beforeEach(() => {
  serverApiJsonMock.mockReset();
  serverApiJsonOrNullMock.mockReset();
});

afterEach(cleanup);

describe("InterviewPage", () => {
  it("names_the_review_task_in_the_heading_of_a_ready_session", async () => {
    mockInterview(readyInterview);

    render(await InterviewPage({ params: Promise.resolve({ id: "interview-1" }), searchParams: Promise.resolve({}) }));

    expect(screen.getByRole("heading", { level: 1 }).textContent).toBe("Review your interview");
  });

  it("keeps_the_role_as_the_heading_once_the_session_has_begun", async () => {
    mockInterview({ ...readyInterview, status: "active", startedAt: "2026-12-14T00:00:00Z" });

    render(await InterviewPage({ params: Promise.resolve({ id: "interview-1" }), searchParams: Promise.resolve({}) }));

    expect(screen.getByRole("heading", { level: 1 }).textContent).toBe("Engineer");
  });

  it("stacks_the_title_above_the_status_pill_before_the_small_breakpoint", async () => {
    mockInterview(readyInterview);

    render(await InterviewPage({ params: Promise.resolve({ id: "interview-1" }), searchParams: Promise.resolve({}) }));

    const heading = screen.getByRole("heading", { level: 1 });

    expect(heading.parentElement?.className).toContain("flex-col");
    expect(heading.className).toContain("text-xl");
    expect(heading.parentElement?.className).toContain("sm:flex-row");
  });

  it("shows_document_versions_from_the_interview_without_query_parameters", async () => {
    mockInterview({
      ...readyInterview,
      jobDescriptionVersionId: "jdv-2",
      jobDescriptionId: "jd-1",
      jobDescriptionName: "Senior .NET Engineer",
      jobDescriptionVersionNumber: 2,
      resumeVersionId: "rv-3",
      resumeId: "r-1",
      resumeName: "CV 2026",
      resumeVersionNumber: 3,
    });

    render(
      await InterviewPage({
        params: Promise.resolve({ id: "interview-1" }),
        searchParams: Promise.resolve({}),
      }),
    );

    expect(screen.getAllByText(/Job description:/).length).toBeGreaterThan(0);
    expect(screen.getAllByText(/Job description:/)[0].textContent).toContain("Senior .NET Engineer");
    expect(screen.getAllByText(/Job description:/)[0].textContent).toContain("version 2");
    expect(screen.getAllByText(/^Resume:/)[0].textContent).toContain("CV 2026");
    expect(screen.getAllByText(/^Resume:/)[0].textContent).toContain("version 3");
  });

  it("describes_a_ready_session_as_created_not_started", async () => {
    mockInterview(readyInterview);

    render(await InterviewPage({ params: Promise.resolve({ id: "interview-1" }), searchParams: Promise.resolve({}) }));

    expect(screen.getByText(/· created /)).toBeTruthy();
    expect(screen.queryByText(/· started /)).toBeNull();
  });

  it("uses_the_start_date_once_the_session_has_begun", async () => {
    mockInterview({
      ...readyInterview,
      status: "active",
      startedAt: "2026-12-14T00:00:00Z",
    });

    render(await InterviewPage({ params: Promise.resolve({ id: "interview-1" }), searchParams: Promise.resolve({}) }));

    expect(screen.getByText(/· started /)).toBeTruthy();
    expect(
      serverApiJsonMock.mock.calls.some(([path]) => path.includes("/competencies")),
    ).toBe(false);
    expect(serverApiJsonMock.mock.calls.some(([path]) => path.includes("/rubric"))).toBe(false);
    expect(serverApiJsonOrNullMock).not.toHaveBeenCalled();
  });

  it("ended_interview_requests_competencies_and_passes_guidance", async () => {
    mockInterview(
      {
        ...readyInterview,
        status: "ended",
        startedAt: "2026-12-14T00:00:00Z",
        endedAt: "2026-12-14T00:30:00Z",
      },
      {
        profiles: [{ key: "dotnet-backend-engineer", displayName: ".NET Backend Engineer" }],
      },
    );

    render(
      await InterviewPage({
        params: Promise.resolve({ id: "interview-1" }),
        searchParams: Promise.resolve({}),
      }),
    );

    const room = screen.getByTestId("room");
    expect(room.getAttribute("data-profile")).toBe(".NET Backend Engineer");
    expect(JSON.parse(room.getAttribute("data-guidance") ?? "null")).toEqual([
      {
        competencyKey: "dotnet.async-concurrency",
        description: "Async description.",
        levelExpectations: {
          junior: "Junior async expectation.",
          mid: "Mid async expectation.",
          senior: "Senior async expectation.",
          architect: "Architect async expectation.",
        },
      },
    ]);
    expect(serverApiJsonMock.mock.calls.map(([path]) => path)).toContain(
      "/api/v1/career-profiles/dotnet-backend-engineer/competencies?version=1",
    );
    expect(serverApiJsonMock.mock.calls.map(([path]) => path)).not.toContain(
      "/api/v1/career-profiles/dotnet-backend-engineer/competencies",
    );
    expect(serverApiJsonOrNullMock).toHaveBeenCalledWith(
      "/api/v1/career-profiles/dotnet-backend-engineer/competencies",
    );
    expect(JSON.parse(room.getAttribute("data-study-hub") ?? "null")).toEqual([
      "dotnet.async-concurrency",
    ]);
  });

  it("ended_interview_requests_exact_version_rubric_and_passes_it_to_room", async () => {
    mockInterview(
      {
        ...readyInterview,
        status: "ended",
        profileVersionNumber: 3,
        startedAt: "2026-12-14T00:00:00Z",
        endedAt: "2026-12-14T00:30:00Z",
      },
      {
        profiles: [{ key: "dotnet-backend-engineer", displayName: ".NET Backend Engineer" }],
        rubric: rubricFixture,
      },
    );

    render(
      await InterviewPage({
        params: Promise.resolve({ id: "interview-1" }),
        searchParams: Promise.resolve({}),
      }),
    );

    const expectedPath = "/api/v1/career-profiles/dotnet-backend-engineer/rubric?version=3";
    expect(serverApiJsonMock.mock.calls.map(([path]) => path)).toContain(expectedPath);
    const room = screen.getByTestId("room");
    expect(JSON.parse(room.getAttribute("data-rubric") ?? "null")).toEqual(rubricFixture);
  });

  it("ended_interview_tolerates_rubric_failure", async () => {
    mockInterview(
      {
        ...readyInterview,
        status: "ended",
        startedAt: "2026-12-14T00:00:00Z",
        endedAt: "2026-12-14T00:30:00Z",
      },
      { failRubric: true },
    );

    render(
      await InterviewPage({
        params: Promise.resolve({ id: "interview-1" }),
        searchParams: Promise.resolve({}),
      }),
    );

    const room = screen.getByTestId("room");
    expect(JSON.parse(room.getAttribute("data-rubric") ?? "null")).toBeNull();
    expect(serverApiJsonMock.mock.calls.map(([path]) => path)).toContain(
      "/api/v1/career-profiles/dotnet-backend-engineer/rubric?version=1",
    );
  });

  it("ended_interview_tolerates_competencies_failure", async () => {
    mockInterview(
      {
        ...readyInterview,
        status: "ended",
        startedAt: "2026-12-14T00:00:00Z",
        endedAt: "2026-12-14T00:30:00Z",
      },
      {
        failCompetencies: true,
        profiles: [{ key: "dotnet-backend-engineer", displayName: ".NET Backend Engineer" }],
      },
    );

    render(
      await InterviewPage({
        params: Promise.resolve({ id: "interview-1" }),
        searchParams: Promise.resolve({}),
      }),
    );

    const room = screen.getByTestId("room");
    expect(JSON.parse(room.getAttribute("data-guidance") ?? "null")).toBeNull();
  });

  it("ended_interview_tolerates_current_competencies_failure_and_hides_links", async () => {
    mockInterview(
      {
        ...readyInterview,
        status: "ended",
        startedAt: "2026-12-14T00:00:00Z",
        endedAt: "2026-12-14T00:30:00Z",
      },
      { failCurrentCompetencies: true },
    );

    render(
      await InterviewPage({
        params: Promise.resolve({ id: "interview-1" }),
        searchParams: Promise.resolve({}),
      }),
    );

    const room = screen.getByTestId("room");
    expect(JSON.parse(room.getAttribute("data-study-hub") ?? "null")).toBeNull();
    expect(serverApiJsonOrNullMock).toHaveBeenCalledWith(
      "/api/v1/career-profiles/dotnet-backend-engineer/competencies",
    );
  });

  it("ended_interview_redirects_or_connects_when_current_competencies_auth_or_not_ready", async () => {
    mockInterview({
      ...readyInterview,
      status: "ended",
      startedAt: "2026-12-14T00:00:00Z",
      endedAt: "2026-12-14T00:30:00Z",
    });
    serverApiJsonOrNullMock.mockRejectedValue(new UnauthorizedError());

    await expect(
      InterviewPage({
        params: Promise.resolve({ id: "interview-1" }),
        searchParams: Promise.resolve({}),
      }),
    ).rejects.toThrow("redirect:/signin?returnUrl=%2Finterviews%2Finterview-1");

    serverApiJsonOrNullMock.mockRejectedValue(new NotReadyError());
    render(
      await InterviewPage({
        params: Promise.resolve({ id: "interview-1" }),
        searchParams: Promise.resolve({}),
      }),
    );
    expect(screen.getByText("Connecting")).toBeTruthy();
  });

  it("ready_interview_does_not_request_competencies", async () => {
    mockInterview(readyInterview);

    render(
      await InterviewPage({
        params: Promise.resolve({ id: "interview-1" }),
        searchParams: Promise.resolve({}),
      }),
    );

    expect(serverApiJsonMock.mock.calls.map(([path]) => path)).not.toContain(
      "/api/v1/career-profiles/dotnet-backend-engineer/competencies",
    );
    expect(
      serverApiJsonMock.mock.calls.some(([path]) => path.includes("/rubric")),
    ).toBe(false);
    expect(serverApiJsonOrNullMock).not.toHaveBeenCalled();
  });

  it("passes_python_code_language_from_the_profile_detail_for_ai_interviews", async () => {
    mockInterview(
      {
        ...readyInterview,
        careerProfileKey: "ai-engineer",
        status: "active",
        startedAt: "2026-12-14T00:00:00Z",
      },
      {
        profileDetail: {
          codingCapabilities: [
            { language: "python", editorMode: "static-review", staticReview: true, execution: false },
          ],
        },
      },
    );

    render(
      await InterviewPage({
        params: Promise.resolve({ id: "interview-1" }),
        searchParams: Promise.resolve({}),
      }),
    );

    expect(screen.getByTestId("room").getAttribute("data-code-language")).toBe("python");
    expect(serverApiJsonMock.mock.calls.map(([path]) => path)).toContain(
      "/api/v1/career-profiles/ai-engineer",
    );
  });

  it("tolerates_profile_detail_failure_for_code_language", async () => {
    mockInterview(
      {
        ...readyInterview,
        careerProfileKey: "ai-engineer",
        status: "active",
        startedAt: "2026-12-14T00:00:00Z",
      },
      { failProfileDetail: true },
    );

    render(
      await InterviewPage({
        params: Promise.resolve({ id: "interview-1" }),
        searchParams: Promise.resolve({}),
      }),
    );

    expect(screen.getByTestId("room").getAttribute("data-code-language")).toBe("");
  });

  it("defaults_code_language_when_profile_detail_has_no_supported_capability", async () => {
    mockInterview(
      {
        ...readyInterview,
        careerProfileKey: "ai-engineer",
        status: "active",
        startedAt: "2026-12-14T00:00:00Z",
      },
      {
        profileDetail: {
          codingCapabilities: [
            { language: "python", editorMode: "static-review", staticReview: false, execution: false },
            { language: "ruby", editorMode: "static-review", staticReview: true, execution: false },
          ],
        },
      },
    );

    render(
      await InterviewPage({
        params: Promise.resolve({ id: "interview-1" }),
        searchParams: Promise.resolve({}),
      }),
    );

    expect(screen.getByTestId("room").getAttribute("data-code-language")).toBe("");
  });
});

it("says_design_round_beside_the_profile_of_one", async () => {
  mockInterview({ ...readyInterview, format: "design_round" });

  render(await InterviewPage({ params: Promise.resolve({ id: "interview-1" }), searchParams: Promise.resolve({}) }));

  expect(screen.getAllByText(/Design round/).length).toBeGreaterThan(0);
});
