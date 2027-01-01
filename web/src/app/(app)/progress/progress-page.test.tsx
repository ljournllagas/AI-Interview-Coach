// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { AiAccessProvider } from "@/components/ai/ai-access-provider";
import { apiFetch, type AiAccess } from "@/lib/api/client";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson, serverApiJsonOrNull } from "@/lib/api/server-fetch";
import type { CareerProfileRubricStudy } from "@/lib/career-profiles/types";
import { formatManilaDate } from "@/lib/dates";
import type {
  CareerProfileSummary,
  LearningPlanView,
  LearningRecommendationView,
  ProgressActivityView,
  ProgressOverviewView,
  ReadinessView,
  SkillsProgressView,
} from "@/lib/progress/types";

import ProgressPage from "./page";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/progress" }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
  useRouter: () => ({ refresh: vi.fn(), push: vi.fn() }),
}));

vi.mock("@/lib/api/server-fetch", () => ({
  serverApiJson: vi.fn(),
  serverApiJsonOrNull: vi.fn(),
}));
vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));
vi.mock("@/lib/leaderboards/api", () => ({
  getScoreEvents: vi.fn(async () => ({ items: [], nextCursor: null })),
}));

const serverApiJsonMock = vi.mocked(serverApiJson);
const serverApiJsonOrNullMock = vi.mocked(serverApiJsonOrNull);
const apiFetchMock = vi.mocked(apiFetch);

function profile(key: string, displayName: string): CareerProfileSummary {
  return { key, displayName, description: "", currentVersion: 2 };
}

const dotnet = profile("dotnet-backend-engineer", ".NET Backend Engineer");
const ai = profile("ai-engineer", "AI Engineer");

function overview(overrides: Partial<ProgressOverviewView> = {}): ProgressOverviewView {
  return {
    careerProfileKey: dotnet.key,
    displayName: dotnet.displayName,
    profileVersionNumber: 2,
    rubricVersion: "1",
    completedReportCount: 0,
    recentReports: [],
    comparable: [],
    latest: null,
    previous: null,
    delta: null,
    dimensions: [],
    recurringGaps: [],
    ...overrides,
  };
}

function comparableReport(
  interviewId: string,
  overall: number,
  targetLevel = "senior",
): NonNullable<ProgressOverviewView["latest"]> {
  return {
    interviewId,
    endedAt: "2026-12-12T00:30:00Z",
    targetLevel,
    rubricVersion: "1",
    overall,
    dimensions: [],
  };
}

function skillsOverview(overrides: Partial<SkillsProgressView> = {}): SkillsProgressView {
  return {
    careerProfileKey: dotnet.key,
    displayName: dotnet.displayName,
    profileVersionNumber: 2,
    rubricVersion: "1",
    skills: [
      {
        id: "skill-1",
        skillKey: "async-await",
        displayName: "Async/await",
        category: "C# and .NET runtime",
        competencies: [{ key: "dotnet.async-concurrency", displayName: "Async and concurrency" }],
        proficiency: "intermediate",
        source: "ai",
        confidence: "medium",
        evidenceCount: 4,
        qualifyingCount: 3,
        lastAssessedAt: "2026-12-12T00:30:00Z",
        manualExplanation: null,
        history: [
          {
            id: "assess-1",
            source: "ai",
            proficiency: "intermediate",
            confidence: "medium",
            evidence: "Explained async deadlocks clearly.",
            explanation: null,
            assessedAt: "2026-12-12T00:30:00Z",
            interviewId: "i2",
            turnId: "turn-1",
            competencyKey: "dotnet.async-concurrency",
          },
        ],
      },
      {
        id: "skill-2",
        skillKey: "linq",
        displayName: "LINQ",
        category: "C# and .NET runtime",
        competencies: [{ key: "dotnet.async-concurrency", displayName: "Async and concurrency" }],
        proficiency: null,
        source: null,
        confidence: null,
        evidenceCount: 0,
        qualifyingCount: 0,
        lastAssessedAt: null,
        manualExplanation: null,
        history: [],
      },
    ],
    ...overrides,
  };
}

function recommendation(
  overrides: Partial<LearningRecommendationView> = {},
): LearningRecommendationView {
  return {
    id: "rec-1",
    careerProfileKey: dotnet.key,
    competencyKey: "dotnet.async-concurrency",
    competencyDisplayName: "Async and concurrency",
    skillId: "skill-1",
    skillKey: "async-await",
    skillDisplayName: "Async/await",
    title: "Practice cancellation tokens",
    activity: "Refactor a slow endpoint to cancel work on disconnect.",
    rationale: "Cancellation was missing in two reports.",
    recurrenceCount: 2,
    status: "active",
    sourceInterviewId: "i2",
    createdAt: "2026-12-12T00:30:00Z",
    updatedAt: "2026-12-12T00:30:00Z",
    completedAt: null,
    ...overrides,
  };
}

function rubricFor(
  dimensions: Array<{ key: string; displayName: string }>,
  rubricVersion = "1",
): CareerProfileRubricStudy {
  return {
    key: dotnet.key,
    version: 2,
    rubricVersion,
    dimensions: dimensions.map(({ key, displayName }) => ({
      key,
      displayName,
      weight: 0.25,
      evidenceRequirement: "",
      anchors: [
        { band: "1-2", description: "Basic." },
        { band: "3-4", description: "Developing." },
        { band: "5-6", description: "Solid." },
        { band: "7-8", description: "Strong." },
        { band: "9-10", description: "Exceptional." },
      ],
    })),
  };
}

type ProfileData = {
  overview: ProgressOverviewView;
  skills: SkillsProgressView;
  recommendations: LearningRecommendationView[];
  plan?: LearningPlanView | null;
  rubric?: CareerProfileRubricStudy | null;
  failRubric?: boolean;
  readiness?: ReadinessView;
};

function learningPlan(overrides: Partial<LearningPlanView> = {}): LearningPlanView {
  return {
    careerProfileKey: ai.key,
    displayName: ai.displayName,
    profileVersionNumber: 2,
    completedCount: 0,
    items: [
      {
        id: "plan-item-1",
        competencyKey: "ai.retrieval-search",
        competencyDisplayName: "Retrieval",
        category: "RAG and retrieval",
        coverageWeight: 0.07,
        mastery: "developing",
        masteryScore: 75,
        evidenceCount: 1,
        interviewEvidenceCount: 1,
        drillEvidenceCount: 0,
        codingEvidenceCount: 0,
        lastPracticedAt: "2026-12-12T00:30:00Z",
        nextReviewAt: "2026-12-15T00:30:00Z",
        reviewDue: false,
        createdAt: "2026-12-10T00:30:00Z",
        updatedAt: "2026-12-12T00:30:00Z",
      },
    ],
    suggested: [],
    ...overrides,
  };
}

function activityView(overrides: Partial<ProgressActivityView> = {}): ProgressActivityView {
  return {
    weekStart: "2026-12-21T00:00:00+08:00",
    weekEnd: "2026-12-28T00:00:00+08:00",
    counts: {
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
      total: 0,
    },
    timeline: [],
    ...overrides,
  };
}

function competenciesFixture(key: string) {
  return {
    key,
    version: 2,
    rubricVersion: "1",
    competencies: [
      {
        key: "dotnet.async-concurrency",
        category: "C# and .NET runtime",
        displayName: "Async and concurrency",
        description: "Async.",
        coverageWeight: 0.07,
        levelExpectations: {},
        skills: [],
      },
    ],
    rubricDimensions: [],
  };
}

function mockServerApiJsonOrNull(activity: ProgressActivityView | null = activityView()) {
  serverApiJsonOrNullMock.mockImplementation((async (path: string) => {
    if (path === "/api/v1/progress/activity") return activity as never;
    const match = path.match(/^\/api\/v1\/career-profiles\/(.+)\/competencies$/);
    if (match) {
      return competenciesFixture(decodeURIComponent(match[1])) as never;
    }
    throw new Error(`unexpected path: ${path}`);
  }) as typeof serverApiJsonOrNull);
}

function setupApi(
  profiles: CareerProfileSummary[],
  byProfile: Record<string, ProfileData>,
  developerProfile: {
    primaryCareerProfileKey: string | null;
    defaultTargetLevel: string | null;
    selectedCareerProfileKeys?: string[];
  } = { primaryCareerProfileKey: null, defaultTargetLevel: null },
  activity: ProgressActivityView | null = activityView(),
) {
  mockServerApiJsonOrNull(activity);
  serverApiJsonMock.mockImplementation(async (path: string) => {
    if (path === "/api/v1/career-profiles") return profiles as never;
    if (path === "/api/v1/developer-profile") return { defaultTargetLevel: developerProfile.defaultTargetLevel } as never;
    if (path === "/api/v1/bootstrap") {
      return {
        primaryCareerProfileKey: developerProfile.primaryCareerProfileKey,
        selectedCareerProfileKeys: developerProfile.selectedCareerProfileKeys,
      } as never;
    }
    if (path === "/api/v1/coding-challenges") {
      return [{ careerProfileKey: dotnet.key }] as never;
    }
    const url = new URL(path, "http://test");
    const rubricMatch = url.pathname.match(/^\/api\/v1\/career-profiles\/([^/]+)\/rubric$/);
    if (rubricMatch) {
      const rubricKey = decodeURIComponent(rubricMatch[1]);
      const rubricData = byProfile[rubricKey];
      if (rubricData?.failRubric) throw new Error("rubric unavailable");
      return (rubricData?.rubric ?? null) as never;
    }
    const key = url.searchParams.get("careerProfileKey") ?? "";
    const data = key ? byProfile[key] : undefined;
    if (url.pathname === "/api/v1/progress/readiness" && data?.readiness) {
      return data.readiness as never;
    }
    if (url.pathname === "/api/v1/progress/overview" && data) return data.overview as never;
    if (url.pathname === "/api/v1/progress/skills" && data) return data.skills as never;
    if (url.pathname === "/api/v1/learning-recommendations" && data) {
      return data.recommendations as never;
    }
    if (url.pathname === "/api/v1/learning-plan" && data) {
      return (data.plan ?? null) as never;
    }
    throw new Error(`unexpected path: ${path}`);
  });
}

beforeEach(() => {
  serverApiJsonMock.mockReset();
  serverApiJsonOrNullMock.mockReset();
  mockServerApiJsonOrNull();
  apiFetchMock.mockReset();
});

afterEach(cleanup);

describe("ProgressPage", () => {
  it("shows_the_real_interviews_card", async () => {
    setupApi([dotnet], {
      [dotnet.key]: { overview: overview(), skills: skillsOverview(), recommendations: [] },
    });

    render(await ProgressPage());

    expect(screen.getByRole("heading", { name: "Real interviews" })).toBeTruthy();
  });

  it("lists_signal_points", async () => {
    setupApi([dotnet, ai], {
      [dotnet.key]: { overview: overview(), skills: skillsOverview(), recommendations: [] },
    });

    render(await ProgressPage());

    expect(screen.getByRole("heading", { name: "Signal Points" })).toBeTruthy();
    expect(await screen.findByText("No Signal Points yet.")).toBeTruthy();
  });

  it("loads_the_selected_profile_and_its_progress_endpoints", async () => {
    setupApi([dotnet, ai], {
      [dotnet.key]: {
        overview: overview({ latest: comparableReport("i1", 8), completedReportCount: 1 }),
        skills: skillsOverview(),
        recommendations: [],
      },
      [ai.key]: {
        overview: overview({
          careerProfileKey: ai.key,
          displayName: ai.displayName,
          completedReportCount: 1,
          recentReports: [
            {
              interviewId: "ai1",
              endedAt: "2026-12-12T00:30:00Z",
              targetLevel: "mid",
              rubricVersion: "1",
              mode: "interview",
              overall: 5,
              comparable: true,
            },
          ],
          latest: comparableReport("ai1", 5, "mid"),
        }),
        skills: skillsOverview({
          careerProfileKey: ai.key,
          displayName: ai.displayName,
          skills: [
            {
              ...skillsOverview().skills[0],
              id: "ai-skill",
              displayName: "Retrieval",
              category: "AI systems",
            },
          ],
        }),
        recommendations: [],
      },
    },
    undefined,
    activityView({
      counts: {
        reviews: 1,
        lessons: 0,
        quizAttempts: 0,
        quizMisses: 0,
        drillRatings: 0,
        prepBankRatings: 0,
        glossaryRatings: 0,
        practiceDrills: 0,
        codingAttempts: 0,
        interviews: 0,
        total: 1,
      },
      timeline: [
        {
          id: "review_completed:1",
          type: "review_completed",
          occurredAt: "2026-12-22T09:00:00Z",
          href: "/review",
        },
      ],
    }));

    render(await ProgressPage({ searchParams: Promise.resolve({ profile: ai.key }) }));

    expect(screen.getByRole("heading", { name: "AI Engineer" })).toBeTruthy();
    expect(screen.getAllByText("5.0").length).toBeGreaterThan(0);
    expect(serverApiJsonOrNullMock).toHaveBeenCalledWith("/api/v1/progress/activity");
    expect(screen.getByText("1 activity this week.")).toBeTruthy();
    const activityLink = screen.getByRole("link", { name: /Completed a review item/ });
    expect(activityLink.getAttribute("href")).toBe("/review");
    expect(screen.getByText("Retrieval")).toBeTruthy();
    expect(screen.getByRole("link", { name: ".NET Backend Engineer" })).toBeTruthy();
    expect(screen.getByRole("link", { name: "My Answers" }).getAttribute("href")).toBe("/answers");
    expect(screen.getByRole("link", { name: "Practice next" })).toBeTruthy();
    expect(
      serverApiJsonMock.mock.calls.every(([path]) =>
        path === "/api/v1/career-profiles" ||
        path === "/api/v1/developer-profile" ||
        path === "/api/v1/bootstrap" ||
        path === "/api/v1/coding-challenges" ||
        path === "/api/v1/interview-drill-progress" ||
        path === "/api/v1/prep-bank-progress" ||
        path === "/api/v1/coding-attempts/results" ||
        path === "/api/v1/glossary" ||
        path === "/api/v1/glossary-progress" ||
        path === `/api/v1/interview-prep/${ai.key}` ||
        path.includes(`careerProfileKey=${ai.key}`) ||
        path === `/api/v1/career-profiles/${ai.key}/rubric?version=2`,
      ),
    ).toBe(true);
    expect(serverApiJsonMock.mock.calls.some(([path]) => path.includes(dotnet.key))).toBe(false);
  });

  it("falls_back_to_the_first_profile_for_an_unknown_or_missing_profile", async () => {
    setupApi([dotnet, ai], {
      [dotnet.key]: {
        overview: overview({ completedReportCount: 1, latest: comparableReport("i1", 7) }),
        skills: skillsOverview(),
        recommendations: [],
      },
      [ai.key]: {
        overview: overview({ careerProfileKey: ai.key, displayName: ai.displayName }),
        skills: skillsOverview({ careerProfileKey: ai.key, displayName: ai.displayName }),
        recommendations: [],
      },
    });

    render(await ProgressPage({ searchParams: Promise.resolve({ profile: "missing" }) }));

    expect(screen.getByRole("heading", { name: ".NET Backend Engineer" })).toBeTruthy();
    expect(
      serverApiJsonMock.mock.calls.some(
        ([path]) => path.includes("/api/v1/progress/overview?careerProfileKey=dotnet-backend-engineer"),
      ),
    ).toBe(true);
  });

  it("defaults_to_the_saved_career_profile_and_uses_its_default_practice_level", async () => {
    setupApi(
      [dotnet, ai],
      {
        [dotnet.key]: {
          overview: overview(),
          skills: skillsOverview(),
          recommendations: [],
        },
        [ai.key]: {
          overview: overview({ careerProfileKey: ai.key, displayName: ai.displayName }),
          skills: skillsOverview({ careerProfileKey: ai.key, displayName: ai.displayName }),
          recommendations: [],
          plan: learningPlan(),
        },
      },
      { primaryCareerProfileKey: ai.key, defaultTargetLevel: "senior" },
    );

    render(await ProgressPage());

    expect(screen.getByRole("heading", { name: "AI Engineer" })).toBeTruthy();
    const practice = screen.getByRole("link", {
      name: "Practice Retrieval with a learning interview",
    });
    expect(practice.getAttribute("href")).toBe(
      "/interviews/new?profile=ai-engineer&level=senior&mode=learning&competency=ai.retrieval-search",
    );
    expect(serverApiJsonMock).not.toHaveBeenCalledWith(
      expect.stringContaining("careerProfileKey=dotnet-backend-engineer"),
    );
  });

  it("shows_the_learning_plan_section_and_normalizes_ai_assessed_practice_level", async () => {
    setupApi([dotnet, ai], {
      [ai.key]: {
        overview: overview({
          careerProfileKey: ai.key,
          displayName: ai.displayName,
          completedReportCount: 1,
          recentReports: [
            {
              interviewId: "ai1",
              endedAt: "2026-12-12T00:30:00Z",
              targetLevel: "ai_assessed",
              rubricVersion: "1",
              mode: "interview",
              overall: 5,
              comparable: false,
            },
          ],
        }),
        skills: skillsOverview({ careerProfileKey: ai.key, displayName: ai.displayName }),
        recommendations: [],
        plan: learningPlan(),
      },
    });

    render(await ProgressPage({ searchParams: Promise.resolve({ profile: ai.key }) }));

    expect(screen.getByRole("heading", { name: "Learning plan" })).toBeTruthy();
    expect(screen.getByText("Next best action")).toBeTruthy();
    const practice = screen.getByRole("link", {
      name: "Practice Retrieval with a learning interview",
    });
    expect(practice.getAttribute("href")).toBe(
      "/interviews/new?profile=ai-engineer&level=mid&mode=learning&competency=ai.retrieval-search",
    );
  });

  it("shows_a_no_profiles_message_and_skips_progress_requests", async () => {
    setupApi([], {});

    render(await ProgressPage());

    expect(screen.getByText("No active career profiles")).toBeTruthy();
    expect(serverApiJsonMock).toHaveBeenCalledTimes(1);
    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/career-profiles");
    expect(screen.getByRole("link", { name: "My Answers" }).getAttribute("href")).toBe("/answers");
    expect(screen.queryByRole("region", { name: "Learning activity" })).toBeNull();
    expect(serverApiJsonOrNullMock).not.toHaveBeenCalledWith("/api/v1/progress/activity");
  });

  it("shows_the_my_answers_link_when_progress_overview_or_skills_is_unavailable", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/career-profiles") return [dotnet] as never;
      if (path === "/api/v1/developer-profile") return { defaultTargetLevel: null } as never;
      if (path === "/api/v1/bootstrap") return { primaryCareerProfileKey: null } as never;
      const url = new URL(path, "http://test");
      if (url.pathname === "/api/v1/progress/overview") return null as never;
      if (url.pathname === "/api/v1/progress/skills") return null as never;
      if (url.pathname === "/api/v1/learning-recommendations") return [] as never;
      if (url.pathname === "/api/v1/learning-plan") return null as never;
      if (url.pathname === "/api/v1/coding-challenges") return [] as never;
      throw new Error(`unexpected path: ${path}`);
    });

    render(await ProgressPage());

    expect(screen.getByText("No active career profiles")).toBeTruthy();
    expect(screen.getByRole("link", { name: "My Answers" }).getAttribute("href")).toBe("/answers");
  });

  it("shows_no_completed_reports_without_a_score_but_keeps_catalogue_and_recommendations", async () => {
    setupApi([dotnet, ai], {
      [ai.key]: {
        overview: overview({
          careerProfileKey: ai.key,
          displayName: ai.displayName,
          completedReportCount: 0,
        }),
        skills: skillsOverview({
          careerProfileKey: ai.key,
          displayName: ai.displayName,
          skills: [
            {
              ...skillsOverview().skills[0],
              displayName: "Retrieval",
              category: "AI systems",
            },
          ],
        }),
        recommendations: [recommendation({ careerProfileKey: ai.key })],
      },
    });

    render(await ProgressPage({ searchParams: Promise.resolve({ profile: ai.key }) }));

    expect(
      screen.getByRole("heading", { name: "No completed reports for AI Engineer yet" }),
    ).toBeTruthy();
    expect(screen.getByRole("link", { name: "My Answers" }).getAttribute("href")).toBe("/answers");
    expect(screen.queryByRole("link", { name: "Practice next" })).toBeNull();
    expect(screen.queryByText(/^Based on/)).toBeNull();
    expect(screen.queryByText("No completed reports for this profile yet.")).toBeNull();
    expect(
      screen.getByText(/Finish an interview in this Career Profile to see its score trend/),
    ).toBeTruthy();
    expect(screen.queryByText("Latest comparable score")).toBeNull();
    expect(screen.queryByText("View sessions")).toBeNull();
    const start = screen.getByRole("link", { name: "Start an AI Engineer interview" });
    expect(start.getAttribute("href")).toBe("/interviews/new?profile=ai-engineer");
    expect(screen.getByText("Skill catalogue")).toBeTruthy();
    expect(screen.getByText("Retrieval")).toBeTruthy();
    expect(screen.getByText("Practice cancellation tokens")).toBeTruthy();
    expect(screen.getByRole("region", { name: "Learning activity" })).toBeTruthy();
  });

  it("shows_a_conservative_caveat_and_no_trend_with_zero_comparable_reports", async () => {
    setupApi([dotnet], {
      [dotnet.key]: {
        overview: overview({
          completedReportCount: 1,
          recentReports: [
            {
              interviewId: "learning-1",
              endedAt: "2026-12-12T00:30:00Z",
              targetLevel: "senior",
              rubricVersion: "1",
              mode: "learning",
              overall: 6,
              comparable: false,
            },
          ],
        }),
        skills: skillsOverview(),
        recommendations: [],
      },
    });

    render(await ProgressPage());

    expect(screen.getByText("No comparable interview reports yet.")).toBeTruthy();
    expect(
      screen.getByText(
        "Only comparable interviews (same profile, target level and rubric version) are trended.",
      ),
    ).toBeTruthy();
    expect(screen.queryByText("Latest comparable score")).toBeNull();
    expect(screen.queryByText("First comparable data point. A trend appears once two comparable reports exist.")).toBeNull();
    expect(screen.getByText("Not comparable")).toBeTruthy();
  });

  it("shows_the_latest_comparable_score_without_previous_or_delta_when_only_one_exists", async () => {
    setupApi([dotnet], {
      [dotnet.key]: {
        overview: overview({
          completedReportCount: 1,
          recentReports: [
            {
              interviewId: "i1",
              endedAt: "2026-12-12T00:30:00Z",
              targetLevel: "senior",
              rubricVersion: "1",
              mode: "interview",
              overall: 7.4,
              comparable: true,
            },
          ],
          latest: comparableReport("i1", 7.4),
        }),
        skills: skillsOverview(),
        recommendations: [],
      },
    });

    render(await ProgressPage());

    expect(screen.getByText("Latest comparable score")).toBeTruthy();
    expect(screen.getAllByText("7.4").length).toBeGreaterThan(0);
    expect(
      screen.getByText("First comparable data point. A trend appears once two comparable reports exist."),
    ).toBeTruthy();
    expect(screen.queryByText(/from the previous report/)).toBeNull();
    expect(screen.getByText("Comparable")).toBeTruthy();
    expect(
      screen.getByText(
        "Only comparable interviews (same profile, target level and rubric version) are trended.",
      ),
    ).toBeTruthy();
  });

  it("shows_previous_and_delta_only_when_the_delta_is_non_null", async () => {
    setupApi([dotnet], {
      [dotnet.key]: {
        overview: overview({
          completedReportCount: 2,
          recentReports: [
            {
              interviewId: "i2",
              endedAt: "2026-12-12T00:30:00Z",
              targetLevel: "senior",
              rubricVersion: "1",
              mode: "interview",
              overall: 7.5,
              comparable: true,
            },
          ],
          latest: comparableReport("i2", 7.5),
          previous: comparableReport("i1", 6.8),
          delta: 0.7,
        }),
        skills: skillsOverview(),
        recommendations: [],
      },
    });

    render(await ProgressPage());

    expect(screen.getByText("+0.7 from the previous report (6.8 → 7.5)")).toBeTruthy();
    expect(screen.getByRole("link", { name: "View latest report" }).getAttribute("href")).toBe(
      "/interviews/i2",
    );
    expect(screen.queryByText(/First comparable data point/)).toBeNull();
  });

  it("renders_the_displayed_score_change_with_matching_arrow_direction", async () => {
    setupApi([dotnet], {
      [dotnet.key]: {
        overview: overview({
          completedReportCount: 2,
          recentReports: [
            {
              interviewId: "i2",
              endedAt: "2026-12-12T00:30:00Z",
              targetLevel: "senior",
              rubricVersion: "1",
              mode: "interview",
              overall: 8.24,
              comparable: true,
            },
          ],
          latest: comparableReport("i2", 8.24),
          previous: comparableReport("i1", 6.75),
          delta: 1.49,
        }),
        skills: skillsOverview(),
        recommendations: [],
      },
    });

    const first = render(await ProgressPage());

    expect(screen.getByText(/\+1\.4 from the previous report \(6\.8\s*→\s*8\.2\)/)).toBeTruthy();
    first.unmount();

    cleanup();
    setupApi([dotnet], {
      [dotnet.key]: {
        overview: overview({
          completedReportCount: 2,
          recentReports: [
            {
              interviewId: "i2",
              endedAt: "2026-12-12T00:30:00Z",
              targetLevel: "senior",
              rubricVersion: "1",
              mode: "interview",
              overall: 6.96,
              comparable: true,
            },
          ],
          latest: comparableReport("i2", 6.96),
          previous: comparableReport("i1", 7.04),
          delta: -0.08,
        }),
        skills: skillsOverview(),
        recommendations: [],
      },
    });

    render(await ProgressPage());

    expect(screen.getByText(/\+0\.0 from the previous report \(7\.0\s*→\s*7\.0\)/)).toBeTruthy();
    expect(document.querySelector(".lucide-arrow-up-right")).toBeTruthy();
    expect(document.querySelector(".lucide-arrow-down-right")).toBeNull();
  });

  it("renders_dimensions_weakest_first_gaps_with_links_and_recent_report_labels", async () => {
    setupApi([dotnet], {
      [dotnet.key]: {
        overview: overview({
          completedReportCount: 2,
          dimensions: [
            {
              key: "technical_accuracy",
              displayName: "Technical accuracy",
              score: 8,
              assessedCount: 2,
              latestInterviewId: "i2",
            },
            {
              key: "communication",
              displayName: "Communication",
              score: 5,
              assessedCount: 1,
              latestInterviewId: "i1",
            },
          ],
          recurringGaps: [
            {
              label: "Rarely mentions monitoring",
              count: 2,
              latestInterviewId: "i2",
            },
          ],
          recentReports: [
            {
              interviewId: "i2",
              endedAt: "2026-12-12T00:30:00Z",
              targetLevel: "senior",
              rubricVersion: "1",
              mode: "interview",
              overall: 7.5,
              comparable: true,
            },
            {
              interviewId: "i1",
              endedAt: "2026-12-11T00:30:00Z",
              targetLevel: "mid",
              rubricVersion: "1",
              mode: "learning",
              overall: 5.5,
              comparable: false,
            },
          ],
          latest: comparableReport("i2", 7.5),
          previous: comparableReport("i1", 6.8),
          delta: 0.7,
        }),
        skills: skillsOverview(),
        recommendations: [],
        rubric: rubricFor([
          { key: "technical_accuracy", displayName: "Technical accuracy" },
          { key: "communication", displayName: "Communication" },
        ]),
      },
    });

    render(await ProgressPage());

    const communication = screen.getByText("Communication");
    const technical = screen.getByText("Technical accuracy");
    expect(
      communication.compareDocumentPosition(technical) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    const assessed = screen.getByText("Assessed in 1 report");
    const dimensionRow = assessed.parentElement as HTMLElement;
    expect(dimensionRow.className).toContain("flex-wrap");
    expect(dimensionRow.className).toContain("[&_details[open]]:basis-full");
    expect(dimensionRow.querySelector("details")).not.toBeNull();
    const dimensionEvidence = within(dimensionRow).getByRole("link", { name: "See evidence" });
    expect(dimensionEvidence.getAttribute("href")).toBe("/interviews/i1#report-dimensions");
    expect(dimensionEvidence.className).toContain("min-h-11");

    expect(screen.getByText("Rarely mentions monitoring")).toBeTruthy();
    expect(screen.getByText("(reported 2 times)")).toBeTruthy();
    const gapLink = screen
      .getAllByRole("link", { name: "See evidence" })
      .find((link) => link.getAttribute("href") === "/interviews/i2");
    expect(gapLink).toBeTruthy();
    const gapText = gapLink?.parentElement as HTMLElement;
    expect(gapText.textContent).toContain("Rarely mentions monitoring");
    expect(gapText.textContent).toContain("(reported 2 times)");
    expect(gapText.className).toContain("min-w-0");
    expect(gapText.className).toContain("leading-relaxed");
    expect(gapText.className).not.toContain("justify-between");
    expect(gapLink?.className).toContain("tap-link");
    expect(gapLink?.className).toContain("text-xs");
    expect(gapLink?.className).not.toContain("inline-flex");
    expect(gapLink?.className).not.toContain("min-h-11");
    expect(gapLink?.className).not.toContain("items-center");
    expect(screen.getByText("Comparable")).toBeTruthy();
    expect(screen.getByText("Not comparable")).toBeTruthy();
    expect(screen.getAllByText(/rubric 1/).length).toBeGreaterThan(0);
    expect(serverApiJsonMock.mock.calls.map(([path]) => path)).toContain(
      "/api/v1/career-profiles/dotnet-backend-engineer/rubric?version=2",
    );
    expect(screen.getByText("Band 7-8: Strong.")).toBeTruthy();
    expect(screen.getByText("To reach band 9-10: Exceptional.")).toBeTruthy();
    expect(screen.getByText("Band 5-6: Solid.")).toBeTruthy();
    expect(screen.getByText("To reach band 7-8: Strong.")).toBeTruthy();
  });

  it("hides_dimension_guidance_when_the_rubric_version_mismatches_the_cohort", async () => {
    setupApi([dotnet], {
      [dotnet.key]: {
        overview: overview({
          completedReportCount: 2,
          dimensions: [
            {
              key: "technical_accuracy",
              displayName: "Technical accuracy",
              score: 8,
              assessedCount: 2,
              latestInterviewId: "i2",
            },
          ],
          latest: comparableReport("i2", 7.5),
        }),
        skills: skillsOverview(),
        recommendations: [],
        rubric: rubricFor(
          [{ key: "technical_accuracy", displayName: "Technical accuracy" }],
          "old",
        ),
      },
    });

    const { container } = render(await ProgressPage());

    expect(serverApiJsonMock.mock.calls.map(([path]) => path)).toContain(
      "/api/v1/career-profiles/dotnet-backend-engineer/rubric?version=2",
    );
    expect(screen.getByText("Technical accuracy")).toBeTruthy();
    expect(screen.getByText("8.0")).toBeTruthy();
    expect(container.querySelector('section[aria-label^="Rubric guidance for"]')).toBeNull();
    expect(screen.queryByText(/^Band /)).toBeNull();
    expect(screen.queryByText(/^To reach band /)).toBeNull();
  });

  it("keeps_dimension_scores_when_the_rubric_fetch_fails", async () => {
    setupApi([dotnet], {
      [dotnet.key]: {
        overview: overview({
          completedReportCount: 2,
          dimensions: [
            {
              key: "technical_accuracy",
              displayName: "Technical accuracy",
              score: 8,
              assessedCount: 2,
              latestInterviewId: "i2",
            },
          ],
          latest: comparableReport("i2", 7.5),
        }),
        skills: skillsOverview(),
        recommendations: [],
        failRubric: true,
      },
    });

    const { container } = render(await ProgressPage());

    expect(serverApiJsonMock.mock.calls.map(([path]) => path)).toContain(
      "/api/v1/career-profiles/dotnet-backend-engineer/rubric?version=2",
    );
    expect(screen.getByText("Technical accuracy")).toBeTruthy();
    expect(screen.getByText("8.0")).toBeTruthy();
    expect(container.querySelector('section[aria-label^="Rubric guidance for"]')).toBeNull();
  });

  it("shows_the_collapsed_skill_catalogue_with_confidence_history_and_recommendations", async () => {
    setupApi([dotnet], {
      [dotnet.key]: {
        overview: overview({ completedReportCount: 1, latest: comparableReport("i2", 7.5) }),
        skills: skillsOverview(),
        recommendations: [recommendation()],
      },
    });

    render(await ProgressPage());

    const catalogueSummary = screen.getByText("Skill catalogue");
    expect(catalogueSummary.closest("details")?.hasAttribute("open")).toBe(false);
    const asyncSkill = within(
      screen.getByRole("heading", { name: "Async/await" }).closest("li")!,
    );
    expect(asyncSkill.getByText("Intermediate", { selector: "span" })).toBeTruthy();
    expect(asyncSkill.getByText("Source: AI · Confidence: Medium")).toBeTruthy();
    expect(asyncSkill.getByText("Evidence: 4 · Qualifying: 3")).toBeTruthy();
    expect(
      asyncSkill.getByText(`Last assessed: ${formatManilaDate("2026-12-12T00:30:00Z")}`),
    ).toBeTruthy();
    expect(asyncSkill.getByText("History (1)")).toBeTruthy();
    expect(asyncSkill.getByText("Explained async deadlocks clearly.")).toBeTruthy();
    expect(asyncSkill.getByRole("link", { name: "View interview" }).getAttribute("href")).toBe(
      "/interviews/i2",
    );
    const linqSkill = within(screen.getByText("LINQ").closest("li")!);
    expect(linqSkill.getByText("Not yet assessed")).toBeTruthy();
    expect(linqSkill.getByText("Source: — · Confidence: —")).toBeTruthy();
    expect(linqSkill.getByText("Last assessed: Never")).toBeTruthy();

    const recommendationItem = screen.getByText("Practice cancellation tokens").closest("li")!;
    const item = within(recommendationItem);
    expect(item.getByText("Async and concurrency")).toBeTruthy();
    expect(item.getByText("Async/await")).toBeTruthy();
    expect(item.getByText("Refactor a slow endpoint to cancel work on disconnect.")).toBeTruthy();
    expect(item.getByText("Cancellation was missing in two reports.")).toBeTruthy();
    expect(item.getByText("Repeated 2 times")).toBeTruthy();
    expect(item.getByRole("button", { name: "Mark complete" })).toBeTruthy();

    const form = screen.getByRole("form", {
      name: "Manual proficiency for Async/await",
    });
    expect(within(form).getByLabelText("Proficiency")).toBeTruthy();
    expect(within(form).getByLabelText("Explanation")).toBeTruthy();
    expect(within(form).getByRole("button", { name: "Save proficiency" })).toBeTruthy();
  });

  it("resets_skill_form_state_when_switching_profiles_with_a_shared_skill_id", async () => {
    const sharedSkill = {
      ...skillsOverview().skills[0],
      id: "shared-skill-1",
      skillKey: "unit-testing",
      displayName: "Unit testing",
    };
    setupApi([dotnet, ai], {
      [dotnet.key]: {
        overview: overview({ completedReportCount: 1, latest: comparableReport("i1", 7) }),
        skills: skillsOverview({ skills: [sharedSkill] }),
        recommendations: [],
      },
      [ai.key]: {
        overview: overview({
          careerProfileKey: ai.key,
          displayName: ai.displayName,
          completedReportCount: 0,
        }),
        skills: skillsOverview({
          careerProfileKey: ai.key,
          displayName: ai.displayName,
          skills: [sharedSkill],
        }),
        recommendations: [],
      },
    });
    apiFetchMock.mockResolvedValue({ ...sharedSkill, proficiency: "advanced", source: "manual" });

    const { rerender } = render(await ProgressPage());
    const form = screen.getByRole("form", { name: "Manual proficiency for Unit testing" });
    fireEvent.change(within(form).getByLabelText("Proficiency"), {
      target: { value: "advanced" },
    });
    fireEvent.change(within(form).getByLabelText("Explanation"), {
      target: { value: "Dotnet note." },
    });
    fireEvent.click(within(form).getByRole("button", { name: "Save proficiency" }));
    expect(await within(form).findByText("Saved")).toBeTruthy();

    rerender(await ProgressPage({ searchParams: Promise.resolve({ profile: ai.key }) }));

    expect(screen.getByRole("heading", { name: "AI Engineer" })).toBeTruthy();
    const nextForm = screen.getByRole("form", { name: "Manual proficiency for Unit testing" });
    expect((within(nextForm).getByLabelText("Proficiency") as HTMLSelectElement).value).toBe("");
    expect((within(nextForm).getByLabelText("Explanation") as HTMLTextAreaElement).value).toBe("");
    expect(within(nextForm).queryByText("Saved")).toBeNull();
  });

  it("swaps limited-mode progress actions to unlock and non-AI study paths", async () => {
    const limitedAccess: AiAccess = {
      keyState: "missing",
      keySource: "none",
      maskedKey: null,
      tier: null,
      limitedMode: true,
      aiAvailable: false,
    };
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/career-profiles") return [dotnet] as never;
      if (path === "/api/v1/developer-profile") return { defaultTargetLevel: "senior" } as never;
      if (path === "/api/v1/bootstrap") {
        return {
          primaryCareerProfileKey: dotnet.key,
          aiConsentState: "current",
          aiAccess: limitedAccess,
        } as never;
      }
      if (path === "/api/v1/coding-challenges") {
        return [{ careerProfileKey: dotnet.key }] as never;
      }
      const url = new URL(path, "http://test");
      if (url.pathname === "/api/v1/progress/overview") return overview() as never;
      if (url.pathname === "/api/v1/progress/skills") return skillsOverview() as never;
      if (url.pathname === "/api/v1/learning-recommendations") return [] as never;
      if (url.pathname === "/api/v1/learning-plan") {
        return learningPlan({
          careerProfileKey: dotnet.key,
          displayName: dotnet.displayName,
        }) as never;
      }
      throw new Error(`unexpected path: ${path}`);
    });

    const page = await ProgressPage();
    render(
      <AiAccessProvider initialAiAccess={limitedAccess} initialAiConsentState="current">
        {page}
      </AiAccessProvider>,
    );

    const notice = document.querySelector('[data-feature="progress"]') as HTMLElement;
    expect(notice).toBeTruthy();
    expect(notice.textContent).toContain("AI features need your own Gemini API key.");
    expect(notice.textContent).not.toContain("You're in limited mode");
    expect(
      within(notice).getByRole("link", { name: "Add Gemini API key" }).getAttribute("href"),
    ).toBe("/settings#gemini-key");
    expect(screen.queryByRole("link", { name: /Start a .NET Backend Engineer interview/ })).toBeNull();
    expect(
      screen.getByRole("link", { name: "Open Interview Drills" }).getAttribute("href"),
    ).toBe("/drills?profile=dotnet-backend-engineer");
    expect(
      screen.getAllByRole("link", { name: "Open Interview Drills" }),
    ).toHaveLength(1);
    expect(screen.getByRole("link", { name: "Open Study" }).getAttribute("href")).toBe("/study");
    expect(screen.getByRole("link", { name: "Open Coding Lab" }).getAttribute("href")).toBe(
      "/coding",
    );
    expect(
      screen.queryByRole("link", { name: /Practice Retrieval with a learning interview/ }),
    ).toBeNull();
    const unlock = screen.getAllByRole("link", { name: "Add Gemini API key" });
    expect(unlock.length).toBeGreaterThan(0);
    expect(unlock.every((link) => link.getAttribute("href") === "/settings#gemini-key")).toBe(
      true,
    );
    expect(
      screen.getByRole("link", { name: "Practice questions for Retrieval" }).getAttribute("href"),
    ).toBe(
      "/drills?view=prep-bank&profile=dotnet-backend-engineer&competency=ai.retrieval-search",
    );
    expect(screen.getByRole("region", { name: "Learning activity" })).toBeTruthy();
  });

  it("names AI consent when only consent blocks progress AI features", async () => {
    const consentOnlyAccess: AiAccess = {
      keyState: "active",
      keySource: "personal",
      maskedKey: "••••••••1234",
      tier: "paid",
      limitedMode: false,
      aiAvailable: false,
    };
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/career-profiles") return [dotnet] as never;
      if (path === "/api/v1/developer-profile") return { defaultTargetLevel: "senior" } as never;
      if (path === "/api/v1/bootstrap") {
        return {
          primaryCareerProfileKey: dotnet.key,
          aiConsentState: "outdated",
          aiAccess: consentOnlyAccess,
        } as never;
      }
      if (path === "/api/v1/coding-challenges") return [] as never;
      const url = new URL(path, "http://test");
      if (url.pathname === "/api/v1/progress/overview") return overview() as never;
      if (url.pathname === "/api/v1/progress/skills") return skillsOverview() as never;
      if (url.pathname === "/api/v1/learning-recommendations") return [] as never;
      if (url.pathname === "/api/v1/learning-plan") return learningPlan() as never;
      throw new Error(`unexpected path: ${path}`);
    });

    const page = await ProgressPage();
    render(
      <AiAccessProvider initialAiAccess={consentOnlyAccess} initialAiConsentState="outdated">
        {page}
      </AiAccessProvider>,
    );

    const description = screen.getByText(/AI interviews and report scoring unlock/);
    expect(description.textContent).toMatch(/review AI consent/);
    expect(description.textContent).not.toMatch(/Gemini API key/);
  });

  it("points an interview-only limited profile to Study and its learning map instead of Coding Lab", async () => {
    const em = profile("engineering-manager", "Engineering Manager");
    const limitedAccess: AiAccess = {
      keyState: "missing",
      keySource: "none",
      maskedKey: null,
      tier: null,
      limitedMode: true,
      aiAvailable: false,
    };
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/career-profiles") return [em] as never;
      if (path === "/api/v1/developer-profile") return { defaultTargetLevel: "mid" } as never;
      if (path === "/api/v1/bootstrap") {
        return {
          primaryCareerProfileKey: em.key,
          aiConsentState: "current",
          aiAccess: limitedAccess,
        } as never;
      }
      if (path === "/api/v1/coding-challenges") {
        return [{ careerProfileKey: dotnet.key }] as never;
      }
      const url = new URL(path, "http://test");
      if (url.pathname === "/api/v1/progress/overview") {
        return overview({
          careerProfileKey: em.key,
          displayName: em.displayName,
          completedReportCount: 0,
        }) as never;
      }
      if (url.pathname === "/api/v1/progress/skills") {
        return skillsOverview({
          careerProfileKey: em.key,
          displayName: em.displayName,
          skills: [],
        }) as never;
      }
      if (url.pathname === "/api/v1/learning-recommendations") return [] as never;
      if (url.pathname === "/api/v1/learning-plan") return null as never;
      throw new Error(`unexpected path: ${path}`);
    });

    const page = await ProgressPage();
    render(
      <AiAccessProvider initialAiAccess={limitedAccess} initialAiConsentState="current">
        {page}
      </AiAccessProvider>,
    );

    expect(screen.queryByRole("link", { name: "Open Coding Lab" })).toBeNull();
    expect(
      screen.getByText(/Interview drills, Study workspaces and Career Profiles stay available/),
    ).toBeTruthy();
    expect(
      screen.getByRole("link", { name: "Open Interview Drills" }).getAttribute("href"),
    ).toBe("/drills?profile=engineering-manager");
    expect(
      screen.getByRole("link", { name: "Explore Career Profile" }).getAttribute("href"),
    ).toBe("/career-profiles?profile=engineering-manager&level=mid");
    expect(screen.getByRole("region", { name: "Learning activity" })).toBeTruthy();
  });

  it("replaces the header practice action when reports exist in limited mode", async () => {
    const limitedAccess = {
      keyState: "active",
      keySource: "personal",
      maskedKey: "••••••••1234",
      tier: "paid",
      limitedMode: false,
      aiAvailable: false,
    };
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/career-profiles") return [dotnet] as never;
      if (path === "/api/v1/developer-profile") return { defaultTargetLevel: "senior" } as never;
      if (path === "/api/v1/bootstrap") {
        return {
          primaryCareerProfileKey: dotnet.key,
          aiConsentState: "outdated",
          aiAccess: limitedAccess,
        } as never;
      }
      const url = new URL(path, "http://test");
      if (url.pathname === "/api/v1/progress/overview") {
        return overview({ completedReportCount: 1, latest: comparableReport("i1", 7) }) as never;
      }
      if (url.pathname === "/api/v1/progress/skills") return skillsOverview() as never;
      if (url.pathname === "/api/v1/learning-recommendations") return [] as never;
      if (url.pathname === "/api/v1/learning-plan") return null as never;
      throw new Error(`unexpected path: ${path}`);
    });

    render(await ProgressPage());

    expect(screen.getByText(/The AI privacy notice was updated/)).toBeTruthy();
    expect(screen.queryByRole("link", { name: "Practice next" })).toBeNull();
    expect(screen.getByRole("link", { name: "My Answers" }).getAttribute("href")).toBe("/answers");
    const notice = document.querySelector('[data-feature="progress"]') as HTMLElement;
    expect(notice).toBeTruthy();
    expect(notice.textContent).toContain("The AI privacy notice was updated.");
    const consent = within(notice).getByRole("link", { name: "Review AI consent" });
    expect(consent.getAttribute("href")).toBe("/settings#privacy");
    expect(screen.getByRole("region", { name: "Learning activity" })).toBeTruthy();
  });

  it("gives the back-to-default-profile link a 44px target", async () => {
    setupApi(
      [dotnet, ai],
      {
        [ai.key]: {
          overview: overview({ careerProfileKey: ai.key, displayName: ai.displayName }),
          skills: skillsOverview({ careerProfileKey: ai.key, displayName: ai.displayName }),
          recommendations: [],
        },
      },
      { primaryCareerProfileKey: dotnet.key, defaultTargetLevel: null },
    );

    render(await ProgressPage({ searchParams: Promise.resolve({ profile: ai.key }) }));

    const back = screen.getByRole("link", { name: "Back to your default profile" });
    expect(back.getAttribute("href")).toBe("/progress?profile=dotnet-backend-engineer");
    expect(back.className).toContain("min-h-11");
  });

  it("redirects_to_signin_when_unauthorized", async () => {
    serverApiJsonMock.mockRejectedValue(new UnauthorizedError());

    await expect(ProgressPage()).rejects.toThrow("redirect:/signin?returnUrl=%2Fprogress");
  });

  it("renders_the_connecting_shell_when_the_progress_api_is_not_ready", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/career-profiles") return [dotnet] as never;
      throw new NotReadyError();
    });

    render(await ProgressPage());

    expect(screen.getByText("Connecting")).toBeTruthy();
  });

  it("shows_study_this_gap_for_current_competencies_and_omits_stale_or_failed_keys", async () => {
    setupApi([dotnet], {
      [dotnet.key]: {
        overview: overview({ completedReportCount: 1, latest: comparableReport("i2", 7.5) }),
        skills: skillsOverview(),
        recommendations: [recommendation()],
      },
    });

    const { unmount } = render(await ProgressPage());
    const gap = screen.getByRole("link", {
      name: "Study this gap: Practice cancellation tokens",
    });
    expect(gap.getAttribute("href")).toBe(
      "/career-profiles/dotnet-backend-engineer/competencies/dotnet.async-concurrency",
    );
    expect(serverApiJsonOrNullMock).toHaveBeenCalledWith(
      "/api/v1/career-profiles/dotnet-backend-engineer/competencies",
    );
    unmount();

    serverApiJsonOrNullMock.mockImplementation((async () => ({
      key: dotnet.key,
      version: 2,
      rubricVersion: "1",
      competencies: [
        {
          key: "dotnet.retired-competency",
          category: "Other",
          displayName: "Retired",
          description: "Retired.",
          coverageWeight: 0.1,
          levelExpectations: {},
          skills: [],
        },
      ],
      rubricDimensions: [],
    })) as typeof serverApiJsonOrNull);
    cleanup();
    render(await ProgressPage());
    expect(screen.queryByRole("link", { name: /Study this gap/ })).toBeNull();

    serverApiJsonOrNullMock.mockResolvedValue(null as never);
    cleanup();
    render(await ProgressPage());
    expect(screen.getByRole("heading", { name: ".NET Backend Engineer" })).toBeTruthy();
    expect(screen.queryByRole("link", { name: /Study this gap/ })).toBeNull();
  });

  it("redirects_or_connects_when_the_competencies_fetch_is_unauthorized_or_not_ready", async () => {
    setupApi([dotnet], {
      [dotnet.key]: {
        overview: overview({ completedReportCount: 1, latest: comparableReport("i2", 7.5) }),
        skills: skillsOverview(),
        recommendations: [recommendation()],
      },
    });
    serverApiJsonOrNullMock.mockRejectedValue(new UnauthorizedError());

    await expect(ProgressPage()).rejects.toThrow("redirect:/signin?returnUrl=%2Fprogress");

    serverApiJsonOrNullMock.mockRejectedValue(new NotReadyError());
    render(await ProgressPage());
    expect(screen.getByText("Connecting")).toBeTruthy();
  });

  it("places_the_learning_plan_before_learning_activity_after_the_profile_nav", async () => {
    setupApi(
      [dotnet, ai],
      {
        [dotnet.key]: {
          overview: overview({ completedReportCount: 1, latest: comparableReport("i1", 7) }),
          skills: skillsOverview(),
          recommendations: [],
          plan: learningPlan({
            careerProfileKey: dotnet.key,
            displayName: dotnet.displayName,
          }),
        },
        [ai.key]: {
          overview: overview({
            careerProfileKey: ai.key,
            displayName: ai.displayName,
            completedReportCount: 1,
            latest: comparableReport("i2", 6, "mid"),
          }),
          skills: skillsOverview({ careerProfileKey: ai.key, displayName: ai.displayName }),
          recommendations: [],
          plan: learningPlan(),
        },
      },
      { primaryCareerProfileKey: dotnet.key, defaultTargetLevel: null },
    );

    render(await ProgressPage({ searchParams: Promise.resolve({ profile: ai.key }) }));

    const nav = screen.getByRole("navigation", { name: "Career Profile" });
    const viewing = screen.getByText(/Viewing a track\./);
    const activity = screen.getByRole("region", { name: "Learning activity" });
    const plan = screen.getByRole("region", { name: "Learning plan" });
    expect(nav.compareDocumentPosition(plan) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(viewing.compareDocumentPosition(plan) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(plan.compareDocumentPosition(activity) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("orders_plan_score_dimensions_and_gaps_before_activity_and_signal_points", async () => {
    setupApi(
      [dotnet],
      {
        [dotnet.key]: {
          overview: overview({ completedReportCount: 1, latest: comparableReport("i1", 7) }),
          skills: skillsOverview(),
          recommendations: [],
          plan: learningPlan({ careerProfileKey: dotnet.key, displayName: dotnet.displayName }),
        },
      },
      { primaryCareerProfileKey: dotnet.key, defaultTargetLevel: null },
    );

    render(await ProgressPage());

    const order = [
      screen.getByRole("region", { name: "Learning plan" }),
      screen.getByText("Latest comparable score"),
      screen.getByText("Dimension breakdown"),
      screen.getByText("Recurring gaps to practice"),
      screen.getByRole("region", { name: "Learning activity" }),
      screen.getByRole("heading", { name: "Signal Points" }),
    ];
    for (let index = 1; index < order.length; index += 1) {
      expect(
        order[index - 1].compareDocumentPosition(order[index]) & Node.DOCUMENT_POSITION_FOLLOWING,
      ).toBeTruthy();
    }
  });

  it("states_the_gap_between_the_latest_score_and_the_target_level", async () => {
    setupApi([dotnet], {
      [dotnet.key]: {
        overview: overview({ completedReportCount: 1, latest: comparableReport("i1", 7) }),
        skills: skillsOverview(),
        recommendations: [],
      },
    });

    const { container } = render(await ProgressPage());

    const gap = container.querySelector("[data-target-gap]") as HTMLElement;
    expect(gap.textContent).toBe("Senior target 7.5 · 0.5 below target");
  });

  it("labels_the_mastery_scale_next_to_scores_out_of_ten", async () => {
    setupApi([dotnet], {
      [dotnet.key]: {
        overview: overview({ completedReportCount: 1, latest: comparableReport("i1", 7) }),
        skills: skillsOverview(),
        recommendations: [],
        plan: learningPlan({ careerProfileKey: dotnet.key, displayName: dotnet.displayName }),
      },
    });

    render(await ProgressPage());

    expect(
      screen.getByText(/Mastery is a practice-evidence score from 0 to 100; interview scores below are out of 10\./),
    ).toBeTruthy();
  });

  it("shows_the_learners_profiles_first_and_the_rest_behind_other_profiles", async () => {
    setupApi(
      [ai, dotnet],
      {
        [dotnet.key]: { overview: overview(), skills: skillsOverview(), recommendations: [] },
      },
      {
        primaryCareerProfileKey: dotnet.key,
        defaultTargetLevel: null,
        selectedCareerProfileKeys: [dotnet.key],
      },
    );

    render(await ProgressPage());

    const nav = screen.getByRole("navigation", { name: "Career Profile" });
    const other = nav.querySelector("details") as HTMLDetailsElement;
    expect(other.open).toBe(false);
    expect(within(other).getByText("Other profiles (1)")).toBeTruthy();
    expect(within(other).getByRole("link", { name: ai.displayName })).toBeTruthy();
    const mine = within(nav).getByRole("link", { name: dotnet.displayName });
    expect(other.contains(mine)).toBe(false);
    expect(mine.getAttribute("aria-current")).toBe("page");
  });

  it("keeps_a_viewed_profile_outside_the_learners_set_in_the_main_row", async () => {
    setupApi(
      [ai, dotnet],
      {
        [ai.key]: {
          overview: overview({ careerProfileKey: ai.key, displayName: ai.displayName }),
          skills: skillsOverview({ careerProfileKey: ai.key, displayName: ai.displayName }),
          recommendations: [],
        },
      },
      {
        primaryCareerProfileKey: dotnet.key,
        defaultTargetLevel: null,
        selectedCareerProfileKeys: [dotnet.key],
      },
    );

    render(await ProgressPage({ searchParams: Promise.resolve({ profile: ai.key }) }));

    const nav = screen.getByRole("navigation", { name: "Career Profile" });
    expect(nav.querySelector("details")).toBeNull();
    expect(within(nav).getByRole("link", { name: ai.displayName }).getAttribute("aria-current")).toBe(
      "page",
    );
  });

  it("shows_the_learning_activity_error_alert_for_null_or_invalid_activity_payloads", async () => {
    setupApi(
      [dotnet],
      {
        [dotnet.key]: {
          overview: overview({ completedReportCount: 1, latest: comparableReport("i1", 7) }),
          skills: skillsOverview(),
          recommendations: [],
          plan: learningPlan({
            careerProfileKey: dotnet.key,
            displayName: dotnet.displayName,
          }),
        },
      },
      undefined,
      null,
    );

    render(await ProgressPage());

    const alert = screen.getByRole("alert");
    expect(alert.textContent).toBe(
      "Couldn't load learning activity. Refresh the page to try again.",
    );
    expect(screen.getByRole("heading", { name: "Learning plan" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: ".NET Backend Engineer" })).toBeTruthy();
    expect(screen.queryByRole("button", { name: /retry/i })).toBeNull();
    cleanup();

    serverApiJsonOrNullMock.mockImplementation((async (path: string) => {
      if (path === "/api/v1/progress/activity") return { counts: {} } as never;
      const match = path.match(/^\/api\/v1\/career-profiles\/(.+)\/competencies$/);
      if (match) return competenciesFixture(decodeURIComponent(match[1])) as never;
      throw new Error(`unexpected path: ${path}`);
    }) as typeof serverApiJsonOrNull);

    render(await ProgressPage());

    expect(screen.getByRole("alert").textContent).toBe(
      "Couldn't load learning activity. Refresh the page to try again.",
    );
    expect(screen.getByRole("heading", { name: "Learning plan" })).toBeTruthy();
    expect(screen.queryByRole("button", { name: /retry/i })).toBeNull();
  });

  it("redirects_or_connects_when_the_activity_fetch_is_unauthorized_or_not_ready", async () => {
    setupApi([dotnet], {
      [dotnet.key]: {
        overview: overview({ completedReportCount: 1, latest: comparableReport("i1", 7) }),
        skills: skillsOverview(),
        recommendations: [],
      },
    });
    const rejectActivity = (error: Error) =>
      serverApiJsonOrNullMock.mockImplementation((async (path: string) => {
        if (path === "/api/v1/progress/activity") throw error;
        const match = path.match(/^\/api\/v1\/career-profiles\/(.+)\/competencies$/);
        if (match) return competenciesFixture(decodeURIComponent(match[1])) as never;
        throw new Error(`unexpected path: ${path}`);
      }) as typeof serverApiJsonOrNull);

    rejectActivity(new UnauthorizedError());
    await expect(ProgressPage()).rejects.toThrow("redirect:/signin?returnUrl=%2Fprogress");

    rejectActivity(new NotReadyError());
    render(await ProgressPage());
    expect(screen.getByText("Connecting")).toBeTruthy();
  });
});

describe("ProgressPage self-rated practice", () => {
  const rated = (rating: string, extra: Record<string, string>) => ({
    profileKey: ai.key,
    competencyKey: "ai.retrieval-search",
    rating,
    updatedAt: "2026-12-20T00:00:00Z",
    ...extra,
  });

  async function renderWithRatings(
    drills: unknown,
    prep: unknown,
    bank?: unknown,
    coding: unknown = [],
  ) {
    setupApi([ai], {
      [ai.key]: {
        overview: overview({
          careerProfileKey: ai.key,
          displayName: ai.displayName,
          completedReportCount: 1,
          latest: comparableReport("ai1", 5, "mid"),
        }),
        skills: skillsOverview({ careerProfileKey: ai.key, displayName: ai.displayName }),
        recommendations: [],
        plan: learningPlan(),
      },
    });
    const base = serverApiJsonMock.getMockImplementation()!;
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/interview-drill-progress") return drills as never;
      if (path === "/api/v1/prep-bank-progress") return prep as never;
      if (path === "/api/v1/coding-attempts/results") return coding as never;
      if (path === "/api/v1/glossary" || path === "/api/v1/glossary-progress") return [] as never;
      if (path === `/api/v1/interview-prep/${ai.key}` && bank) return bank as never;
      return base(path) as never;
    });
    render(await ProgressPage({ searchParams: Promise.resolve({ profile: ai.key }) }));
  }

  it("lists practised competencies before the plan and leaves one solid action", async () => {
    await renderWithRatings(
      [rated("needs-practice", { drillId: "weak-drill" })],
      [rated("got-it", { questionId: "q1" })],
    );

    const region = screen.getByRole("region", { name: "Self-rated practice" });
    expect(region.textContent).toContain("They are not an assessment");
    expect(region.textContent).toContain("2 practiced, 1 needs practice");
    expect(region.textContent).toContain("Not practiced yet (");
    expect(within(region).getByText(/^Not practiced yet/).querySelector("svg")).toBeTruthy();
    const action = within(region).getByRole("link", { name: /Practice it/ });
    expect(action.getAttribute("href")).toBe("/drills?profile=ai-engineer&drill=weak-drill");
    expect(action.className).toContain("bg-primary");
    const plan = screen.getByRole("region", { name: "Learning plan" });
    expect(region.compareDocumentPosition(plan) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(
      within(plan)
        .getByRole("link", { name: "Practice Retrieval with a learning interview" })
        .className,
    ).not.toContain("bg-primary ");
    expect(screen.getByRole("link", { name: "Practice next" }).className).not.toContain(
      "bg-primary ",
    );
  });

  it("counts code runs and hides the section when they cannot be read", async () => {
    await renderWithRatings([], [], undefined, [rated("needs-practice", { challengeKey: "c" })]);

    const region = screen.getByRole("region", { name: "Self-rated practice" });
    expect(region.textContent).toContain("From your ratings and code runs.");
    expect(
      within(region).getByRole("link", { name: /Practice it/ }).getAttribute("href"),
    ).toBe("/coding?challenge=c#challenge-c");

    cleanup();
    await renderWithRatings([], [], undefined, null);

    expect(screen.queryByRole("region", { name: "Self-rated practice" })).toBeNull();
  });

  it("says when nothing is rated", async () => {
    await renderWithRatings([], []);

    const region = screen.getByRole("region", { name: "Self-rated practice" });
    expect(region.textContent).toContain("Nothing rated in this profile yet.");
    expect(within(region).queryByRole("link", { name: /Practice it/ })).toBeNull();
  });

  it("replaces the card with the level list once the Prep Bank is readable", async () => {
    const competencyKey = "dotnet.async-concurrency";
    await renderWithRatings(
      [],
      [rated("needs-practice", { questionId: "q1", competencyKey })],
      { items: [{ id: "q1", competencyKey, level: "mid" }] },
    );

    const region = screen.getByRole("region", { name: "Self-rated practice" });
    // The level is the learning plan's: here the latest report's.
    expect(within(region).getByRole("heading", { name: "Practice for Mid-level" })).toBeTruthy();
    expect(region.textContent).toContain("1 of 1 Mid-level item practiced · 1 needs practice");
    expect(region.textContent).not.toContain("Not practiced yet (");
    expect(within(region).queryByRole("link", { name: /Practice it/ })).toBeNull();
    const next = within(region).getByRole("link", { name: /^Practice next/ });
    expect(next.getAttribute("href")).toBe(
      "/drills?view=prep-bank&profile=ai-engineer&question=q1",
    );
    expect(next.className).toContain("bg-primary ");
    expect(screen.getByRole("link", { name: "Start an interview" }).className).not.toContain(
      "bg-primary ",
    );
    expect(screen.queryByRole("link", { name: "Practice next" })).toBeNull();
    expect(
      within(screen.getByRole("region", { name: "Learning plan" }))
        .getByRole("link", { name: "Practice Retrieval with a learning interview" })
        .className,
    ).not.toContain("bg-primary ");
  });

  it("hides the section when the ratings cannot be read", async () => {
    await renderWithRatings(null, []);

    expect(screen.queryByRole("region", { name: "Self-rated practice" })).toBeNull();
    expect(screen.getByRole("heading", { name: "AI Engineer" })).toBeTruthy();
  });
});

describe("ProgressPage interview readiness", () => {
  const readiness: ReadinessView = {
    careerProfileKey: dotnet.key,
    targetLevel: "mid",
    rubricVersion: "1",
    state: "not_enough_evidence",
    met: 0,
    total: 4,
    requirements: [],
    windowDays: 120,
    computedAt: "2026-12-26T00:00:00Z",
    rubricChanged: false,
  };

  function setup() {
    setupApi([dotnet], {
      [dotnet.key]: {
        overview: overview({ completedReportCount: 1, latest: comparableReport("i1", 7, "mid") }),
        skills: skillsOverview(),
        recommendations: [],
        plan: learningPlan({ careerProfileKey: dotnet.key, displayName: dotnet.displayName }),
        readiness,
      },
    });
    // Empty rating sources, so the self-rated practice list renders.
    const base = serverApiJsonMock.getMockImplementation()!;
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/interview-drill-progress") return [] as never;
      if (path === "/api/v1/prep-bank-progress") return [] as never;
      if (path === "/api/v1/coding-attempts/results") return [] as never;
      if (path === "/api/v1/glossary" || path === "/api/v1/glossary-progress") return [] as never;
      return base(path) as never;
    });
  }

  const readinessCalls = () =>
    serverApiJsonMock.mock.calls
      .map(([path]) => path)
      .filter((path) => path.startsWith("/api/v1/progress/readiness"));

  const picked = () =>
    within(screen.getByRole("navigation", { name: "Readiness level" }))
      .getAllByRole("link")
      .filter((link) => link.getAttribute("aria-current") === "true")
      .map((link) => link.textContent);

  it("R26 R28 puts_self_rated_practice_after_the_profile_chips_and_before_the_other_cards", async () => {
    setup();
    const base = serverApiJsonMock.getMockImplementation()!;
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path !== "/api/v1/bootstrap") return base(path) as never;
      return {
        aiConsentState: "current",
        aiAccess: {
          keyState: "missing",
          keySource: "none",
          maskedKey: null,
          tier: null,
          limitedMode: true,
          aiAvailable: false,
        },
      } as never;
    });

    render(await ProgressPage());

    const order = [
      screen.getByRole("navigation", { name: "Career Profile" }),
      screen.getByRole("region", { name: "Self-rated practice" }),
      screen.getByRole("region", { name: "AI access status" }),
      screen.getByRole("region", { name: "Interview readiness" }),
      screen.getByRole("region", { name: "Learning plan" }),
    ];
    for (const [index, item] of order.slice(1).entries()) {
      expect(
        order[index].compareDocumentPosition(item) & Node.DOCUMENT_POSITION_FOLLOWING,
      ).toBeTruthy();
    }
    expect(
      order[1].compareDocumentPosition(screen.getByRole("heading", { name: "Real interviews" })) &
        Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
  });

  it("asks_for_the_practice_level_by_default", async () => {
    setup();

    render(await ProgressPage());

    expect(readinessCalls()).toEqual([
      `/api/v1/progress/readiness?careerProfileKey=${dotnet.key}&targetLevel=mid`,
    ]);
    expect(picked()).toEqual(["Mid-level"]);
  });

  it("asks_for_the_picked_level_and_leaves_the_other_cards", async () => {
    setup();

    render(await ProgressPage({ searchParams: Promise.resolve({ level: "senior" }) }));

    expect(readinessCalls()).toEqual([
      `/api/v1/progress/readiness?careerProfileKey=${dotnet.key}&targetLevel=senior`,
    ]);
    expect(picked()).toEqual(["Senior"]);
    // The rest of the page keeps the practice level.
    expect(screen.getByRole("link", { name: "Practice next" }).getAttribute("href")).toBe(
      `/interviews/new?profile=${dotnet.key}&level=mid`,
    );
    expect(
      within(screen.getByRole("navigation", { name: "Career Profile" }))
        .getByRole("link", { name: dotnet.displayName })
        .getAttribute("href"),
    ).toBe(`/progress?profile=${dotnet.key}`);
  });

  it("uses_the_default_for_a_level_it_does_not_know", async () => {
    setup();

    render(await ProgressPage({ searchParams: Promise.resolve({ level: "principal" }) }));

    expect(readinessCalls()).toEqual([
      `/api/v1/progress/readiness?careerProfileKey=${dotnet.key}&targetLevel=mid`,
    ]);
    expect(picked()).toEqual(["Mid-level"]);
  });

  it("shows_the_page_without_the_card_when_the_request_fails", async () => {
    setupApi([dotnet], {
      [dotnet.key]: {
        overview: overview({ completedReportCount: 1, latest: comparableReport("i1", 7, "mid") }),
        skills: skillsOverview(),
        recommendations: [],
      },
    });

    render(await ProgressPage());

    expect(readinessCalls()).toHaveLength(1);
    expect(screen.queryByRole("region", { name: "Interview readiness" })).toBeNull();
    expect(screen.getByRole("heading", { name: dotnet.displayName })).toBeTruthy();
  });
});

it("says_design_round_on_a_recent_report_of_one", async () => {
  setupApi([dotnet], {
    [dotnet.key]: {
      overview: overview({
        completedReportCount: 1,
        recentReports: [
          {
            interviewId: "i1",
            endedAt: "2026-12-12T00:30:00Z",
            targetLevel: "senior",
            rubricVersion: "1",
            mode: "interview",
            overall: 7,
            comparable: false,
            format: "design_round",
          },
        ],
      }),
      skills: skillsOverview(),
      recommendations: [],
    },
  });

  render(await ProgressPage());

  expect(screen.getByRole("link", { name: /Design round/ }).getAttribute("href")).toBe("/interviews/i1");
});

describe("ProgressPage certificates", () => {
  function setup({ readiness, fail = false }: { readiness?: ReadinessView; fail?: boolean } = {}) {
    setupApi([dotnet], {
      [dotnet.key]: {
        overview: overview(),
        skills: skillsOverview(),
        recommendations: [],
        readiness,
      },
    });
    const base = serverApiJsonMock.getMockImplementation()!;
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === `/api/v1/certificates?careerProfileKey=${dotnet.key}`) {
        if (fail) throw new Error("unavailable");
        // A profile with no track and no certificate has no card (R41).
        return {
          enabled: true,
          certificates: [],
          track: {
            careerProfileKey: dotnet.key,
            trackName: "Dotnet Backend Engineer",
            state: "none",
            total: 8,
            passedKeys: [],
            ownPassed: 0,
            ownNeeded: 6,
            openedBeforePass: [],
            nextChallengeKey: "first-challenge",
          },
          closedByDataDeletion: [],
        } as never;
      }
      if (path === "/api/v1/interview-drill-progress") return [] as never;
      if (path === "/api/v1/prep-bank-progress") return [] as never;
      if (path === "/api/v1/coding-attempts/results") return [] as never;
      if (path === "/api/v1/glossary" || path === "/api/v1/glossary-progress") return [] as never;
      return base(path) as never;
    });
  }

  const follows = (first: HTMLElement, second: HTMLElement) =>
    Boolean(first.compareDocumentPosition(second) & Node.DOCUMENT_POSITION_FOLLOWING);

  const region = (name: string) => screen.getByRole("region", { name });

  it("puts_the_card_after_the_readiness_card", async () => {
    setup({
      readiness: {
        careerProfileKey: dotnet.key,
        targetLevel: "mid",
        rubricVersion: "1",
        state: "not_enough_evidence",
        met: 0,
        total: 4,
        requirements: [],
        windowDays: 120,
        computedAt: "2026-12-26T00:00:00Z",
        rubricChanged: false,
      },
    });

    render(await ProgressPage());

    expect(follows(region("Interview readiness"), region("Certificates"))).toBe(true);
    expect(follows(region("Self-rated practice"), region("Interview readiness"))).toBe(true);
  });

  it("puts_the_card_after_self_rated_practice_without_readiness", async () => {
    setup();

    render(await ProgressPage());

    expect(follows(region("Self-rated practice"), region("Certificates"))).toBe(true);
    expect(region("Certificates").id).toBe("certificates");
  });

  it("works_without_the_card_when_the_request_fails", async () => {
    setup({ fail: true });

    render(await ProgressPage());

    expect(screen.queryByRole("region", { name: "Certificates" })).toBeNull();
    expect(region("Self-rated practice")).toBeTruthy();
  });
});
