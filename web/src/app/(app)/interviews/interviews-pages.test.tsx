// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import type { Bootstrap } from "@/lib/api/client";
import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { InterviewDetail, InterviewHistoryItem } from "@/lib/interviews/types";

import InterviewPage from "./[id]/page";
import NewInterviewPage from "./new/page";

const push = vi.fn();
const refresh = vi.fn();

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/interviews/new" }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
  notFound: () => {
    throw new Error("notFound");
  },
  useRouter: () => ({ push, refresh }),
}));

vi.mock("@/lib/api/client", () => ({
  apiFetch: vi.fn(),
  invalidateBootstrap: vi.fn(),
  getBootstrap: vi.fn(async () => ({ consentVersion: "2026-12-10" })),
}));

vi.mock("@/lib/api/server-fetch", () => ({
  serverApiJson: vi.fn(),
  serverApiJsonOrNull: vi.fn(),
}));

const serverApiJsonMock = vi.mocked(serverApiJson);
const apiFetchMock = vi.mocked(apiFetch);
const invalidateBootstrapMock = vi.mocked(invalidateBootstrap);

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
    reservedPhp: 12.5,
    remainingPhp: 887.5,
    warning: false,
  },
  onboarding: { complete: true, currentStep: null },
  primaryCareerProfileKey: "dotnet-backend-engineer",
  selectedCareerProfileKeys: ["dotnet-backend-engineer"],
  aiAccess: {
    keyState: "active",
    keySource: "personal",
    maskedKey: "••••••••1234",
    tier: "paid",
    limitedMode: false,
    aiAvailable: true,
  },
};

const interview: InterviewDetail = {
  id: "interview-1",
  status: "ready",
  pausedReason: null,
  careerProfileKey: "dotnet-backend-engineer",
  profileVersionNumber: 1,
  rubricVersion: "r1",
  targetLevel: "senior",
  startingLevel: "senior",
  targetRoleTitle: "",
  mode: "interview",
  channel: "text",
  durationLimitMinutes: 30,
  activeSeconds: 0,
  coverage: [
    {
      competencyKey: "system-design",
      displayName: "System Design",
      weight: 0.25,
      minutes: 8,
    },
    {
      competencyKey: "csharp",
      displayName: "C# and .NET",
      weight: 0.75,
      minutes: 19,
    },
  ],
  reservationPhp: 12.5,
  createdAt: "2026-12-12T00:00:00Z",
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

function summary(status: InterviewHistoryItem["status"]): InterviewHistoryItem {
  return {
    id: "interview-1",
    status,
    careerProfileKey: "dotnet-backend-engineer",
    careerProfileDisplayName: "Dotnet Backend Engineer",
    targetLevel: "senior",
    mode: "interview",
    channel: "text",
    durationLimitMinutes: 30,
    activeSeconds: 0,
    closedAt: null,
    createdAt: "2026-12-12T00:00:00Z",
    updatedAt: "2026-12-12T00:01:00Z",
    reportStatus: null,
    jobDescriptionVersionId: null,
    jobDescriptionName: null,
    jobDescriptionVersionNumber: null,
    resumeVersionId: null,
    resumeName: null,
    resumeVersionNumber: null,
    resumeExpiresAt: null,
  };
}

function mockSetupApis(interviews: InterviewHistoryItem[]) {
  serverApiJsonMock.mockImplementation(async (path: string) => {
    switch (path) {
      case "/api/v1/interviews":
        return interviews as never;
      case "/api/v1/career-profiles":
        return [
          {
            key: "dotnet-backend-engineer",
            displayName: "Dotnet Backend Engineer",
            description: "",
            currentVersion: 1,
          },
        ] as never;
      case "/auth/me":
        return { email: "ada@example.com" } as never;
      case "/api/v1/developer-profile":
        return {
          displayName: "Ada",
          currentRole: "Engineer",
          yearsExperience: 4.5,
          defaultTargetLevel: "senior",
        } as never;
      case "/api/v1/bootstrap":
        return {
          ...bootstrap,
          primaryCareerProfileKey: "dotnet-backend-engineer",
          selectedCareerProfileKeys: ["dotnet-backend-engineer"],
        } as never;
      case "/api/v1/settings":
        return { theme: "system", monthlyBudgetPhp: 1000, defaultDurationMinutes: 60 } as never;
      case "/api/v1/job-descriptions":
        return [] as never;
      case "/api/v1/resumes":
        return [] as never;
      default:
        throw new Error(`unexpected path: ${path}`);
    }
  });
}

function mockInterviewApis(status: InterviewDetail["status"] = "ready") {
  serverApiJsonMock.mockImplementation(async (path: string) => {
    if (path === "/api/v1/interviews/interview-1") {
      return { ...interview, status } as never;
    }
    if (path === "/api/v1/bootstrap") return bootstrap as never;

    throw new Error(`unexpected path: ${path}`);
  });
}

beforeEach(() => {
  serverApiJsonMock.mockReset();
  apiFetchMock.mockReset();
  invalidateBootstrapMock.mockReset();
  push.mockReset();
  refresh.mockReset();
});

afterEach(cleanup);

describe("NewInterviewPage", () => {
  it("redirects_to_the_open_interview_instead_of_the_form", async () => {
    mockSetupApis([summary("ready")]);

    await expect(NewInterviewPage({ searchParams: Promise.resolve({}) })).rejects.toThrow(
      "redirect:/interviews/interview-1?notice=open-session",
    );
  });

  it("renders_the_form_preselected_from_the_server_data", async () => {
    mockSetupApis([]);

    render(await NewInterviewPage({ searchParams: Promise.resolve({}) }));

    expect(screen.getByRole("heading", { name: "New Interview" })).toBeTruthy();
    expect(
      (screen.getByRole("radio", { name: /Dotnet Backend Engineer/ }) as HTMLInputElement).checked,
    ).toBe(true);
    expect((screen.getByRole("radio", { name: /60 minutes/ }) as HTMLInputElement).checked).toBe(
      true,
    );
  });

  it("acknowledges_an_abandoned_plan_when_returned_to_setup", async () => {
    mockSetupApis([]);

    render(await NewInterviewPage({ searchParams: Promise.resolve({ notice: "abandoned" }) }));

    expect(
      screen.getByText(
        "Plan abandoned. Nothing was used. Set up a new plan whenever you're ready.",
      ),
    ).toBeTruthy();
  });

  it("reopens_the_form_with_the_setup_choices_in_the_url", async () => {
    mockSetupApis([]);

    render(
      await NewInterviewPage({
        searchParams: Promise.resolve({
          profile: "dotnet-backend-engineer",
          level: "mid",
          duration: "30",
          mode: "learning",
          channel: "voice",
          role: "Staff Engineer",
        }),
      }),
    );

    expect((screen.getByRole("radio", { name: /^Mid-level/ }) as HTMLInputElement).checked).toBe(
      true,
    );
    expect(
      (screen.getByRole("radio", { name: /Speak with the interviewer/ }) as HTMLInputElement).checked,
    ).toBe(true);
  });

  it("passes_design_availability_and_the_format_link_param_to_the_form", async () => {
    mockSetupApis([]);
    const setup = serverApiJsonMock.getMockImplementation()!;
    serverApiJsonMock.mockImplementation(async (path: string) =>
      path === "/api/v1/design-availability"
        ? ([{ careerProfileKey: "dotnet-backend-engineer", levels: ["senior"] }] as never)
        : setup(path),
    );

    render(await NewInterviewPage({ searchParams: Promise.resolve({ level: "senior", format: "design_round" }) }));

    expect((screen.getByRole("radio", { name: /^Design round/ }) as HTMLInputElement).checked).toBe(true);
  });

  it("passes_the_competency_query_into_created_interview_body", async () => {
    mockSetupApis([]);
    apiFetchMock.mockResolvedValue({
      interview: { id: "interview-1", status: "ready" },
      latestTurn: null,
      ended: false,
    } as never);

    render(
      await NewInterviewPage({
        searchParams: Promise.resolve({
          profile: "dotnet-backend-engineer",
          level: "mid",
          competency: "dotnet.async-concurrency",
        }),
      }),
    );
    fireEvent.click(screen.getAllByRole("button", { name: "Review session plan" })[0]);

    await waitFor(() => expect(apiFetchMock).toHaveBeenCalled());
    const call = apiFetchMock.mock.calls.find(([, init]) => init?.method === "POST");
    expect(JSON.parse(String(call?.[1]?.body))).toMatchObject({
      targetCompetencyKey: "dotnet.async-concurrency",
    });
  });

  it("signed_out_redirects_to_signin_with_the_return_url", async () => {
    serverApiJsonMock.mockRejectedValue(new UnauthorizedError());

    await expect(NewInterviewPage({ searchParams: Promise.resolve({}) })).rejects.toThrow(
      "redirect:/signin?returnUrl=%2Finterviews%2Fnew",
    );
  });

  it("not_ready_renders_the_connecting_shell", async () => {
    serverApiJsonMock.mockRejectedValue(new NotReadyError());

    render(await NewInterviewPage({ searchParams: Promise.resolve({}) }));

    expect(screen.getByText("Connecting")).toBeTruthy();
  });
});

describe("InterviewPage", () => {
  it("says_why_an_open_interview_opened_instead_of_the_new_setup", async () => {
    mockInterviewApis("ready");

    render(
      await InterviewPage({
        params: Promise.resolve({ id: "interview-1" }),
        searchParams: Promise.resolve({ notice: "open-session" }),
      }),
    );

    expect(screen.getByRole("status").textContent).toContain("already have an open interview");
  });

  it("keeps_the_history_filter_in_the_back_link", async () => {
    mockInterviewApis("ready");

    render(
      await InterviewPage({
        params: Promise.resolve({ id: "interview-1" }),
        searchParams: Promise.resolve({ from: "/interviews?status=ready&q=dot" }),
      }),
    );

    expect(screen.getByRole("link", { name: "← Interview History" }).getAttribute("href")).toBe(
      "/interviews?status=ready&q=dot",
    );
  });

  it("ignores_a_back_link_that_points_outside_history", async () => {
    mockInterviewApis("ready");

    render(
      await InterviewPage({
        params: Promise.resolve({ id: "interview-1" }),
        searchParams: Promise.resolve({ from: "//evil.example/interviews" }),
      }),
    );

    expect(screen.getByRole("link", { name: "← Interview History" }).getAttribute("href")).toBe(
      "/interviews",
    );
  });

  it("ready_review_lists_coverage_start_abandon_and_the_budget", async () => {
    mockInterviewApis("ready");

    render(await InterviewPage({ params: Promise.resolve({ id: "interview-1" }), searchParams: Promise.resolve({}) }));

    expect(
      screen.getByRole("heading", { level: 1, name: "Review your interview" }),
    ).toBeTruthy();
    expect(screen.getByText("System Design")).toBeTruthy();
    expect(screen.getByText("8 min")).toBeTruthy();
    expect(screen.getByText("25%")).toBeTruthy();
    expect(screen.getByText("C# and .NET")).toBeTruthy();
    expect(screen.getByText("Estimated Google cost: up to ₱12.50 for this interview.")).toBeTruthy();
    expect(screen.getByText("₱887.50 left of your monthly limit.")).toBeTruthy();
    expect(screen.getByText(/^This app never charges you\./)).toBeTruthy();
    expect(screen.getByRole("button", { name: "Start interview" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Abandon" })).toBeTruthy();
  });

  it("shows_the_budget_warning_when_the_bootstrap_warning_is_set", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/interviews/interview-1") return interview as never;
      if (path === "/api/v1/bootstrap") {
        return { ...bootstrap, budget: { ...bootstrap.budget, warning: true } } as never;
      }
      throw new Error(`unexpected path: ${path}`);
    });

    render(await InterviewPage({ params: Promise.resolve({ id: "interview-1" }), searchParams: Promise.resolve({}) }));

    expect(screen.getByText("You've used at least 80% of this month's AI budget.")).toBeTruthy();
  });

  it("an_active_interview_renders_the_room_from_the_transcript", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/interviews/interview-1") return { ...interview, status: "active" } as never;
      if (path === "/api/v1/bootstrap") return bootstrap as never;
      if (path === "/api/v1/interviews/interview-1/transcript") {
        return {
          interview: { ...interview, status: "active" },
          turns: [
            {
              id: "turn-1",
              sequence: 1,
              question: "Walk me through a recent design decision.",
              answer: null,
              answerId: null,
              competencyKey: "system-design",
              isFollowUp: false,
              questionType: "system_design",
              createdAt: "2026-12-12T00:01:00Z",
              answeredAt: null,
              hints: [],
              isHinted: false,
            },
          ],
        } as never;
      }

      throw new Error(`unexpected path: ${path}`);
    });

    render(await InterviewPage({ params: Promise.resolve({ id: "interview-1" }), searchParams: Promise.resolve({}) }));

    expect(screen.getByText("Walk me through a recent design decision.")).toBeTruthy();
    expect(screen.getByLabelText("Your answer")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Pause" })).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Start interview" })).toBeNull();
  });

  it("a_failed_start_keeps_the_ready_review_and_shows_the_message", async () => {
    mockInterviewApis("ready");
    apiFetchMock.mockRejectedValue(
      new ApiError(
        409,
        "The monthly AI budget doesn't have room for this interview.",
        "AI_BUDGET_LIMIT_REACHED",
      ),
    );

    render(await InterviewPage({ params: Promise.resolve({ id: "interview-1" }), searchParams: Promise.resolve({}) }));
    fireEvent.click(screen.getByRole("button", { name: "Start interview" }));

    expect(
      await screen.findByText("The monthly AI budget doesn't have room for this interview."),
    ).toBeTruthy();
    expect(screen.getByRole("button", { name: "Start interview" })).toBeTruthy();
    expect(refresh).not.toHaveBeenCalled();
  });

  it("a_successful_start_refreshes_and_invalidates_bootstrap", async () => {
    mockInterviewApis("ready");
    apiFetchMock.mockResolvedValue({
      interview: { ...interview, status: "active" },
      latestTurn: null,
      ended: false,
    });

    render(await InterviewPage({ params: Promise.resolve({ id: "interview-1" }), searchParams: Promise.resolve({}) }));
    fireEvent.click(screen.getByRole("button", { name: "Start interview" }));

    await vi.waitFor(() => expect(refresh).toHaveBeenCalled());
    expect(invalidateBootstrapMock).toHaveBeenCalled();
  });

  it("a_successful_abandon_returns_to_setup_and_invalidates_bootstrap", async () => {
    mockInterviewApis("ready");
    apiFetchMock.mockResolvedValue({
      interview: { ...interview, status: "abandoned" },
      latestTurn: null,
      ended: true,
    });

    render(await InterviewPage({ params: Promise.resolve({ id: "interview-1" }), searchParams: Promise.resolve({}) }));
    fireEvent.click(screen.getByRole("button", { name: "Abandon" }));
    fireEvent.click(await screen.findByRole("button", { name: "Abandon interview" }));

    await vi.waitFor(() =>
      expect(push).toHaveBeenCalledWith("/interviews/new?notice=abandoned"),
    );
    expect(invalidateBootstrapMock).toHaveBeenCalled();
  });

  it("unknown_interview_renders_not_found", async () => {
    serverApiJsonMock.mockRejectedValue(new ApiError(404, "Interview not found.", "INTERVIEW_NOT_FOUND"));

    await expect(
      InterviewPage({
        params: Promise.resolve({ id: "missing" }),
        searchParams: Promise.resolve({}),
      }),
    ).rejects.toThrow("notFound");
  });

  it("signed_out_redirects_to_signin", async () => {
    serverApiJsonMock.mockRejectedValue(new UnauthorizedError());

    await expect(
      InterviewPage({ params: Promise.resolve({ id: "interview-1" }), searchParams: Promise.resolve({}) }),
    ).rejects.toThrow("redirect:/signin?returnUrl=%2Finterviews%2Fnew");
  });
});
