// @vitest-environment jsdom
import { cleanup, render, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import type { Bootstrap } from "@/lib/api/client";
import { serverApiJson } from "@/lib/api/server-fetch";
import { formatManilaDate } from "@/lib/dates";
import { jobInterview } from "@/lib/job-interviews/test-data";
import type { InterviewHistoryItem } from "@/lib/interviews/types";
import { leaderboardBoard, leaderboardRow } from "@/lib/leaderboards/test-data";
import type { ReviewQueueView } from "@/lib/review/types";

import { WhatsNewProvider } from "@/components/whats-new/whats-new-provider";

import DashboardPage from "./page";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/" }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
}));

vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn() }));

const serverApiJsonMock = vi.mocked(serverApiJson);

const bootstrap: Bootstrap = {
  appVersion: "dev",
  profileComplete: false,
  aiConsentState: "never",
  consentVersion: "2026-12-10",
  voiceConsentState: "never",
  voiceConsentVersion: "2026-12-13",
  csrfToken: "token",
  budget: {
    capPhp: 1000,
    spentPhp: 120,
    reservedPhp: 30,
    remainingPhp: 850,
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

function interview(status: InterviewHistoryItem["status"]): InterviewHistoryItem {
  return {
    id: "6f9619ff-8b86-d011-b42d-00cf4fc964ff",
    status,
    careerProfileKey: "dotnet-backend-engineer",
    careerProfileDisplayName: "Dotnet Backend Engineer",
    targetLevel: "mid",
    mode: "interview",
    channel: "text",
    durationLimitMinutes: 30,
    activeSeconds: 60,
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

const emptyReviewQueue: ReviewQueueView = {
  today: "2026-12-21",
  totalCount: 0,
  counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 0, total: 0 },
  nextReviewAt: null,
  items: [],
};

function reviewItem(
  source: string,
  itemKey: string,
  title: string,
): ReviewQueueView["items"][number] {
  return {
    source,
    itemKey,
    profileKey: "dotnet-backend-engineer",
    profileDisplayName: ".NET Backend Engineer",
    competencyKey: "dotnet.async-concurrency",
    competencyDisplayName: "Async and concurrency",
    title,
    description: "Review due — practice this competency again.",
    dueAt: "2026-12-20T04:00:00Z",
    drillId: null,
    studyWorkspaceId: null,
    studyLessonId: null,
    quizQuestionId: null,
  };
}

function apiReturns(
  displayName: string | null,
  overrides: Partial<Bootstrap> = {},
  interviews: InterviewHistoryItem[] = [],
  reviewQueue: ReviewQueueView = emptyReviewQueue,
) {
  serverApiJsonMock.mockImplementation(async (path: string) => {
    if (path === "/api/v1/developer-profile") return { displayName };
    if (path === "/api/v1/interviews") return interviews;
    if (path === "/api/v1/review") return reviewQueue;
    return { ...bootstrap, ...overrides };
  });
}

function nextStepButtons(): HTMLElement[] {
  const nextStep = document.querySelector("[data-tour='next-step']");
  if (!nextStep) return [];
  return [...nextStep.querySelectorAll<HTMLElement>("a[data-slot='button']")];
}

beforeEach(() => {
  serverApiJsonMock.mockReset();
});

afterEach(cleanup);

describe("DashboardPage", () => {
  it("greets_a_new_learner_by_display_name", async () => {
    apiReturns("Ada");

    render(await DashboardPage());

    const heading = screen.getByRole("heading", { level: 1, name: "Welcome, Ada" });
    expect(heading).toBeTruthy();
    expect(heading.previousElementSibling).toBeNull();
    const date = screen.getByText(
      /^(Monday|Tuesday|Wednesday|Thursday|Friday|Saturday|Sunday), [A-Z][a-z]+ \d{1,2}$/,
    );
    expect(heading.compareDocumentPosition(date) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(date.tagName).toBe("P");
    expect(date.className).not.toContain("uppercase");
    expect(date.className).not.toContain("eyebrow");
    expect(date.className).not.toContain("tracking-");
  });

  it("neutral_greeting_without_name", async () => {
    apiReturns(null);

    render(await DashboardPage());

    expect(screen.getByRole("heading", { name: "Welcome" })).toBeTruthy();
  });

  it("says_welcome_back_for_a_returning_learner", async () => {
    apiReturns("Ada", {}, [interview("ended")]);

    render(await DashboardPage());

    expect(screen.getByRole("heading", { level: 1, name: "Welcome back, Ada" })).toBeTruthy();
  });

  it("shows_profile_prompt_when_incomplete", async () => {
    apiReturns("Ada", { profileComplete: false });

    render(await DashboardPage());

    expect(screen.getByRole("link", { name: /Complete your Developer Profile/ }).getAttribute("href")).toBe(
      "/settings#developer-profile",
    );
  });

  it("hides_profile_prompt_when_complete", async () => {
    apiReturns("Ada", { profileComplete: true });

    render(await DashboardPage());

    expect(screen.queryByRole("link", { name: /Complete your Developer Profile/ })).toBeNull();
  });

  it("shows_consent_link_unless_current", async () => {
    apiReturns("Ada", { aiConsentState: "current" });

    const { unmount } = render(await DashboardPage());
    expect(screen.queryByRole("link", { name: /^AI Consent:/ })).toBeNull();
    unmount();

    apiReturns("Ada", { aiConsentState: "withdrawn" });
    render(await DashboardPage());

    expect(screen.getByRole("link", { name: /AI Consent: Withdrawn/ }).getAttribute("href")).toBe(
      "/settings#privacy",
    );
  });

  it("asks_for_consent_review_not_a_first_interview_once_history_exists", async () => {
    apiReturns("Ada", { aiConsentState: "never" }, [interview("ended")]);

    render(await DashboardPage());

    expect(
      screen.getByText("Review what is sent to the AI provider and confirm your consent."),
    ).toBeTruthy();
  });

  it("offers_a_new_interview_entry_point_without_an_open_interview", async () => {
    apiReturns("Ada");

    render(await DashboardPage());

    expect(screen.getAllByRole("link", { name: "Start interview" })[0].getAttribute("href")).toBe(
      "/interviews/new",
    );
    expect(screen.queryByRole("link", { name: /Resume interview/ })).toBeNull();
  });

  it("treats_a_closed_interview_as_no_open_interview", async () => {
    apiReturns("Ada", {}, [interview("ended")]);

    render(await DashboardPage());

    expect(screen.getAllByRole("link", { name: "Start interview" }).length).toBeGreaterThan(0);
    expect(screen.queryByRole("link", { name: /Resume interview/ })).toBeNull();
  });

  it("shows_when_the_open_interview_resume_window_expires", async () => {
    apiReturns("Ada", {}, [
      { ...interview("paused"), resumeExpiresAt: "2026-12-19T00:00:00Z" },
    ]);

    render(await DashboardPage());

    expect(
      screen.getByText(
        `Resume available until ${formatManilaDate("2026-12-19T00:00:00Z")}`,
      ),
    ).toBeTruthy();
  });

  it("resumes_the_open_interview", async () => {
    apiReturns("Ada", {}, [interview("paused")]);

    render(await DashboardPage());

    const resumeLinks = screen.getAllByRole("link", { name: "Resume interview" });
    expect(resumeLinks.length).toBeGreaterThan(0);
    for (const link of resumeLinks) {
      expect(link.getAttribute("href")).toBe(`/interviews/${interview("paused").id}`);
    }
    expect(screen.queryByRole("link", { name: "Start interview" })).toBeNull();
  });

  it("dates_the_ready_interview_as_created_not_started", async () => {
    apiReturns("Ada", {}, [interview("ready")]);

    render(await DashboardPage());

    expect(screen.getByText(/session · created/)).toBeTruthy();
    expect(screen.queryByText(/session · started/)).toBeNull();
  });

  it("offers_to_reuse_the_latest_active_job_description", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/developer-profile") return { displayName: "Ada" };
      if (path === "/api/v1/interviews") return [];
      if (path === "/api/v1/job-descriptions") {
        return [
          {
            id: "jd-old",
            title: "Old role",
            company: null,
            status: "active",
            latestVersionNumber: 1,
            analysisStatus: "completed",
            updatedAt: "2026-12-01T00:00:00Z",
          },
          {
            id: "jd-new",
            title: "Payments platform engineer",
            company: null,
            status: "active",
            latestVersionNumber: 2,
            analysisStatus: "completed",
            updatedAt: "2026-12-12T00:00:00Z",
          },
          {
            id: "jd-archived",
            title: "Archived role",
            company: null,
            status: "archived",
            latestVersionNumber: 1,
            analysisStatus: "completed",
            updatedAt: "2026-12-13T00:00:00Z",
          },
        ];
      }

      if (path === "/api/v1/review") return emptyReviewQueue;
      return bootstrap;
    });

    render(await DashboardPage());

    const link = screen.getByRole("link", { name: /Payments platform engineer/ });
    expect(link.getAttribute("href")).toBe("/interviews/new?jd=jd-new");
  });

  it("labels_an_empty_budget_meter_as_zero_spent", async () => {
    apiReturns("Ada", {
      budget: { ...bootstrap.budget, spentPhp: 0, remainingPhp: 1000, capPhp: 1000 },
    });

    render(await DashboardPage());

    expect(screen.getByText("₱0 of ₱1,000 used this month")).toBeTruthy();
    expect(screen.getByText(/^This app never charges you\./)).toBeTruthy();
  });

  it("reads_the_latest_score_caption_as_a_sentence", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/developer-profile") return { displayName: "Ada" };
      if (path === "/api/v1/interviews") {
        return [{ ...interview("ended"), reportStatus: "completed" }];
      }
      if (path.endsWith("/report")) {
        return {
          id: "report-1",
          interviewId: interview("ended").id,
          version: 1,
          status: "completed",
          report: { overall: 7.5, dimensions: [], weaknesses: [] },
          createdAt: "2026-12-12T00:30:00Z",
        };
      }

      if (path === "/api/v1/review") return emptyReviewQueue;
      return bootstrap;
    });

    render(await DashboardPage());

    expect(
      screen.getByText("Strong performance · 7.5 of 10 · Dotnet Backend Engineer · Dec 12, 2026"),
    ).toBeTruthy();
  });

  it("points a blocked new learner at Interview Drills and hides duplicate limited-mode panels", async () => {
    const limitedAccess = {
      keyState: "missing" as const,
      keySource: "none" as const,
      maskedKey: null,
      tier: null,
      limitedMode: true,
      aiAvailable: false,
    };
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/developer-profile") {
        return { displayName: "Ada", defaultTargetLevel: "senior" };
      }
      if (path === "/api/v1/interviews") return [];
      if (path === "/api/v1/career-profiles") {
        return [
          {
            key: "dotnet-backend-engineer",
            displayName: ".NET Backend Engineer",
            description: "Backend engineering.",
            currentVersion: 2,
          },
        ];
      }
      if (path === "/api/v1/study-workspaces") return [];
      if (path === "/api/v1/coding-challenges") {
        return [{ careerProfileKey: "dotnet-backend-engineer" }];
      }
      if (path === "/api/v1/review") return emptyReviewQueue;
      if (path.startsWith("/api/v1/learning-plan")) {
        return {
          careerProfileKey: "dotnet-backend-engineer",
          displayName: ".NET Backend Engineer",
          profileVersionNumber: 2,
          completedCount: 0,
          items: [],
          suggested: [],
        };
      }
      return {
        ...bootstrap,
        profileComplete: true,
        aiConsentState: "never",
        aiAccess: limitedAccess,
      };
    });

    render(await DashboardPage());

    const primary = screen.getByRole("link", { name: "Start your first drill" });
    expect(primary.getAttribute("href")).toBe("/drills?profile=dotnet-backend-engineer");
    expect(primary.className).toContain("bg-[linear-gradient");
    const unlock = screen.getByRole("link", { name: "Add Gemini API key" });
    expect(unlock.getAttribute("href")).toBe("/settings#gemini-key");
    expect(unlock.className).toContain("border-white/15");
    // R30
    expect(screen.getByRole("link", { name: "See a sample report" }).getAttribute("href")).toBe(
      "/sample-report?from=key",
    );
    expect(screen.queryByRole("link", { name: "Start interview" })).toBeNull();
    expect(document.querySelector("[data-feature='dashboard']")).toBeNull();
    expect(screen.queryByRole("heading", { name: "AI budget" })).toBeNull();
    expect(screen.queryByText(/AI features need your own Gemini API key/)).toBeNull();
    expect(screen.getByRole("link", { name: /AI Consent: Never given/ }).getAttribute("href")).toBe(
      "/settings#privacy",
    );
    expect(screen.queryByRole("heading", { name: "Due for review" })).toBeNull();
    expect(screen.queryByText("Recent interviews")).toBeNull();

    const firstWeek = screen
      .getByRole("heading", { name: "Your first week" })
      .closest("[data-slot='card']") as HTMLElement;
    expect(
      within(firstWeek).getByRole("link", { name: "Study one competency" }).getAttribute("href"),
    ).toBe("/career-profiles?profile=dotnet-backend-engineer&level=senior");
    expect(
      within(firstWeek).getByRole("link", { name: "Try a Coding Lab challenge" }).getAttribute("href"),
    ).toBe("/coding");
    expect(
      within(firstWeek).getByRole("link", { name: "Try an Interview Drill" }).getAttribute("href"),
    ).toBe("/drills?profile=dotnet-backend-engineer");
    const interviewStep = within(firstWeek).getByRole("link", {
      name: "Run a learning interview",
    });
    expect(interviewStep.getAttribute("href")).toBe("/settings#gemini-key");
    expect(within(firstWeek).getByText("Needs your Gemini API key.")).toBeTruthy();
    const firstWeekSteps = within(firstWeek).getAllByRole("listitem");
    expect(
      within(firstWeekSteps[0]).getByRole("link", { name: "Try an Interview Drill" }),
    ).toBeTruthy();
    expect(
      within(firstWeekSteps[0]).getByText(
        "Answer a role-specific prompt, reveal the key points and rate yourself. No AI key needed.",
      ),
    ).toBeTruthy();
    expect(within(firstWeekSteps[0]).queryByText(/ - no AI key needed/)).toBeNull();

    const nextStep = document.querySelector("[data-tour='next-step']") as HTMLElement;
    expect(nextStep).toBeTruthy();
    expect(
      within(nextStep)
        .getByRole("link", { name: "Explore this Career Profile" })
        .getAttribute("href"),
    ).toBe("/career-profiles?profile=dotnet-backend-engineer&level=senior");
    expect(
      within(nextStep).getByRole("link", { name: "Switch track" }).getAttribute("href"),
    ).toBe("/settings#developer-profile");
    expect(within(nextStep).queryByRole("link", { name: "Open Study" })).toBeNull();
    expect(within(nextStep).queryByRole("link", { name: "Open Interview Drills" })).toBeNull();
  });

  it("points an interview-only limited profile to Study and Career Profiles instead of Coding Lab", async () => {
    const limitedAccess = {
      keyState: "missing" as const,
      keySource: "none" as const,
      maskedKey: null,
      tier: null,
      limitedMode: true,
      aiAvailable: false,
    };
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/developer-profile") {
        return { displayName: "Riley", defaultTargetLevel: "mid" };
      }
      if (path === "/api/v1/interviews") return [];
      if (path === "/api/v1/review") return emptyReviewQueue;
      if (path === "/api/v1/career-profiles") {
        return [
          {
            key: "engineering-manager",
            displayName: "Engineering Manager",
            description: "Leads teams.",
            currentVersion: 2,
          },
        ];
      }
      if (path === "/api/v1/study-workspaces") return [];
      if (path === "/api/v1/coding-challenges") {
        return [{ careerProfileKey: "dotnet-backend-engineer" }];
      }
      if (path.startsWith("/api/v1/learning-plan")) {
        return {
          careerProfileKey: "engineering-manager",
          displayName: "Engineering Manager",
          profileVersionNumber: 2,
          completedCount: 0,
          items: [],
          suggested: [],
        };
      }
      return {
        ...bootstrap,
        profileComplete: true,
        aiConsentState: "current",
        primaryCareerProfileKey: "engineering-manager",
        selectedCareerProfileKeys: ["engineering-manager"],
        aiAccess: limitedAccess,
      };
    });

    render(await DashboardPage());

    expect(screen.queryByRole("link", { name: /Coding Lab/ })).toBeNull();
    expect(screen.queryByText("Try a Coding Lab challenge")).toBeNull();
    expect(
      screen.getByText("Drills and study topics follow this Career Profile."),
    ).toBeTruthy();
    expect(screen.queryByText(/and challenges/)).toBeNull();
    expect(screen.queryByText("Your first step")).toBeNull();
    const primary = screen.getByRole("link", { name: "Start your first drill" });
    expect(primary.getAttribute("href")).toBe("/drills?profile=engineering-manager");
    expect(screen.getByRole("link", { name: "Add Gemini API key" }).getAttribute("href")).toBe(
      "/settings#gemini-key",
    );
    const firstWeek = screen
      .getByRole("heading", { name: "Your first week" })
      .closest("[data-slot='card']") as HTMLElement;
    expect(
      within(firstWeek)
        .getByRole("link", { name: "Explore your learning map" })
        .getAttribute("href"),
    ).toBe("/career-profiles?profile=engineering-manager&level=mid");
    expect(
      within(firstWeek).getByRole("link", { name: "Try an Interview Drill" }).getAttribute("href"),
    ).toBe("/drills?profile=engineering-manager");
    expect(
      within(firstWeek).getByRole("link", { name: "Run a learning interview" }).getAttribute("href"),
    ).toBe("/settings#gemini-key");
    expect(within(firstWeek).getByText("Needs your Gemini API key.")).toBeTruthy();
    const nextStep = document.querySelector("[data-tour='next-step']") as HTMLElement;
    expect(
      within(nextStep)
        .getByRole("link", { name: "Explore this Career Profile" })
        .getAttribute("href"),
    ).toBe("/career-profiles?profile=engineering-manager&level=mid");
    expect(within(nextStep).getByRole("link", { name: "Switch track" })).toBeTruthy();
    expect(screen.queryByText(/Study workspaces, Interview Drills and Career Profiles stay available/)).toBeNull();
  });

  it("gives a new learner a learning track card and a first-week checklist", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/developer-profile") {
        return { displayName: "Ada", defaultTargetLevel: "senior" };
      }
      if (path === "/api/v1/interviews") return [];
      if (path === "/api/v1/career-profiles") {
        return [
          {
            key: "dotnet-backend-engineer",
            displayName: ".NET Backend Engineer",
            description: "Backend engineering.",
            currentVersion: 2,
          },
        ];
      }
      if (path === "/api/v1/study-workspaces") return [];
      if (path === "/api/v1/coding-challenges") {
        return [{ careerProfileKey: "dotnet-backend-engineer" }];
      }
      if (path === "/api/v1/review") return emptyReviewQueue;
      if (path.startsWith("/api/v1/learning-plan")) {
        return {
          careerProfileKey: "dotnet-backend-engineer",
          displayName: ".NET Backend Engineer",
          profileVersionNumber: 2,
          completedCount: 0,
          items: [],
          suggested: [],
        };
      }
      return {
        ...bootstrap,
        profileComplete: true,
        aiConsentState: "current",
        aiAccess: { ...bootstrap.aiAccess, aiAvailable: true, keyState: "active" as const },
      };
    });

    render(await DashboardPage());

    const trackLabel = screen.getByText("Your learning track");
    expect(trackLabel.tagName).toBe("SPAN");
    expect(trackLabel.className).toContain("rounded-full");
    expect(trackLabel.className).not.toContain("eyebrow");
    expect(screen.queryByText("Your first step")).toBeNull();
    const trackHeading = screen.getByRole("heading", { level: 2, name: ".NET Backend Engineer" });
    expect(
      trackHeading.compareDocumentPosition(trackLabel) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(
      screen.getByText("Drills, study topics and challenges follow this Career Profile."),
    ).toBeTruthy();
    // R30
    expect(screen.getByRole("link", { name: "See a sample report" }).getAttribute("href")).toBe(
      "/sample-report",
    );
    const trackCard = trackHeading.closest("[data-slot='card']") as HTMLElement;
    expect(trackCard.className).toContain("gap-0");
    expect(trackCard.className).toContain("py-0");
    expect(trackCard.className).toContain("overflow-hidden");
    const firstWeek = screen
      .getByRole("heading", { name: "Your first week" })
      .closest("[data-slot='card']") as HTMLElement;
    expect(
      within(firstWeek).getByRole("link", { name: "Study one competency" }).getAttribute("href"),
    ).toBe("/career-profiles?profile=dotnet-backend-engineer&level=senior");
    expect(
      within(firstWeek).getByRole("link", { name: "Try a Coding Lab challenge" }).getAttribute("href"),
    ).toBe("/coding");
    expect(
      within(firstWeek).getByRole("link", { name: "Run a learning interview" }).getAttribute("href"),
    ).toBe("/interviews/new?profile=dotnet-backend-engineer&level=senior&mode=learning&duration=15");
    const availableSteps = within(firstWeek).getAllByRole("listitem");
    expect(availableSteps).toHaveLength(3);
    expect(
      within(availableSteps[0]).getByRole("link", { name: "Study one competency" }),
    ).toBeTruthy();
    expect(
      within(availableSteps[1]).getByRole("link", { name: "Try a Coding Lab challenge" }),
    ).toBeTruthy();
    expect(
      within(availableSteps[2]).getByRole("link", { name: "Run a learning interview" }),
    ).toBeTruthy();
    expect(within(firstWeek).queryByRole("link", { name: "Try an Interview Drill" })).toBeNull();
    expect(within(firstWeek).queryByText("Done")).toBeNull();
    const firstItem = availableSteps[0] as HTMLElement;
    const firstTitle = within(firstItem).getByRole("link", { name: "Study one competency" });
    const badge = firstItem.querySelector("[aria-hidden='true']") as HTMLElement;
    expect(badge.parentElement?.className).toContain("items-center");
    expect(badge.parentElement?.contains(firstTitle)).toBe(true);
    expect(firstTitle.className).toContain("tap-link");
    expect(firstTitle.className).not.toContain("min-h-11");
    expect(
      within(firstItem)
        .getByText("Pick a topic on your learning map and follow its short steps.")
        .className,
    ).toContain("pl-9");
    expect(screen.queryByRole("heading", { name: "Focus next" })).toBeNull();
    expect(screen.queryByRole("heading", { name: "Due for review" })).toBeNull();
    expect(screen.queryByText("Recent interviews")).toBeNull();
    expect(nextStepButtons()).toHaveLength(0);
  });

  it("shows the default learning track, next plan step and workspace shortcut without a zero-stat wall", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/developer-profile") {
        return {
          displayName: "Ada",
          defaultTargetLevel: "senior",
        };
      }
      if (path === "/api/v1/interviews") return [];
      if (path === "/api/v1/career-profiles") {
        return [
          {
            key: "dotnet-backend-engineer",
            displayName: ".NET Backend Engineer",
            description: "Backend engineering.",
            currentVersion: 2,
          },
        ];
      }
      if (path === "/api/v1/study-workspaces") {
        return [
          {
            id: "ws-1",
            topic: "Distributed systems",
            careerProfileKey: "dotnet-backend-engineer",
            careerProfileDisplayName: ".NET Backend Engineer",
            competencyKey: "dotnet.async-concurrency",
            resourceCount: 2,
            lessonCount: 1,
            referenceDocCount: 0,
            learningRecordCount: 1,
            createdAt: "2026-12-19T00:00:00Z",
            updatedAt: "2026-12-19T00:00:00Z",
          },
        ];
      }
      if (path === "/api/v1/review") return emptyReviewQueue;
      if (path === "/api/v1/learning-plan?careerProfileKey=dotnet-backend-engineer") {
        return {
          careerProfileKey: "dotnet-backend-engineer",
          displayName: ".NET Backend Engineer",
          profileVersionNumber: 2,
          completedCount: 0,
          items: [
            {
              id: "item-1",
              competencyKey: "dotnet.async-concurrency",
              competencyDisplayName: "Async and concurrency",
              category: "Runtime",
              coverageWeight: 0.07,
              mastery: "not_started",
              masteryScore: null,
              evidenceCount: 0,
              interviewEvidenceCount: 0,
              drillEvidenceCount: 0,
              codingEvidenceCount: 0,
              lastPracticedAt: null,
              nextReviewAt: null,
              reviewDue: false,
              createdAt: "2026-12-19T00:00:00Z",
              updatedAt: "2026-12-19T00:00:00Z",
            },
          ],
          suggested: [],
        };
      }
      return { ...bootstrap, profileComplete: true, aiConsentState: "current" };
    });

    render(await DashboardPage());

    const trackHeading = screen.getByRole("heading", { name: ".NET Backend Engineer" });
    expect(trackHeading).toBeTruthy();
    const trackLabel = screen.getByText("Your learning track");
    expect(trackLabel.tagName).toBe("SPAN");
    expect(trackLabel.className).toContain("rounded-full");
    expect(trackLabel.className).not.toContain("eyebrow");
    expect(
      trackHeading.compareDocumentPosition(trackLabel) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(screen.getByText(/Next up: Async and concurrency/)).toBeTruthy();
    expect(screen.getByRole("link", { name: /Practice next/ }).getAttribute("href")).toBe(
      "/interviews/new?profile=dotnet-backend-engineer&level=senior&mode=learning&competency=dotnet.async-concurrency",
    );
    expect(
      screen.getByRole("link", { name: /Continue studying: Distributed systems/ }).getAttribute("href"),
    ).toBe("/study/ws-1");
    expect(screen.queryByText("Interviews completed")).toBeNull();
  });

  it("shows_the_review_card_with_counts_previews_and_review_link", async () => {
    // An open interview keeps the hero, so the card shows (R31).
    apiReturns("Ada", {}, [interview("paused")], {
      today: "2026-12-21",
      totalCount: 6,
      counts: { learningPlan: 2, quizMiss: 1, drill: 3, prepBank: 0, total: 6 },
      nextReviewAt: null,
      items: [
        reviewItem("learning_plan", "lp-1", "First preview"),
        reviewItem("quiz_miss", "qm-1", "Second preview"),
        reviewItem("drill", "dr-1", "Third preview"),
        reviewItem("drill", "dr-2", "Fourth preview"),
      ],
    });

    render(await DashboardPage());

    expect(screen.getByRole("heading", { name: "Due for review" })).toBeTruthy();
    expect(screen.getByText("6 due today")).toBeTruthy();
    expect(screen.getByText("2 learning plans · 1 quiz miss · 3 drills")).toBeTruthy();
    // Previews follow Today's review order: in-place recall items before learning plans.
    expect(screen.getByText("Second preview")).toBeTruthy();
    expect(screen.getByText("Third preview")).toBeTruthy();
    expect(screen.getByText("Fourth preview")).toBeTruthy();
    expect(screen.queryByText("First preview")).toBeNull();
    expect(screen.getByText("Quiz question")).toBeTruthy();
    expect(screen.getAllByText("Interview drill")).toHaveLength(2);
    expect(
      screen.getByRole("link", { name: /Open today's review/ }).getAttribute("href"),
    ).toBe("/review");
  });

  it("shows_the_review_empty_copy_with_and_without_a_next_review_date", async () => {
    const nextReviewAt = "2026-12-24T04:00:00Z";
    apiReturns("Ada", {}, [interview("ended")], {
      ...emptyReviewQueue,
      nextReviewAt,
    });

    render(await DashboardPage());
    expect(
      screen.getByText(`Nothing due today; next review on ${formatManilaDate(nextReviewAt)}.`),
    ).toBeTruthy();

    cleanup();
    apiReturns("Ada", {}, [interview("ended")], emptyReviewQueue);
    render(await DashboardPage());
    expect(screen.getByText("Nothing due today.")).toBeTruthy();
  });

  it("falls_back_to_the_review_card_retry_alert_when_the_review_fetch_fails", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/developer-profile") return { displayName: "Ada" };
      if (path === "/api/v1/interviews") return [interview("ended")];
      if (path === "/api/v1/review") throw new Error("offline");
      return { ...bootstrap, profileComplete: true, aiConsentState: "current" };
    });

    render(await DashboardPage());

    expect(screen.getByText("Couldn't load today's review. Try again.")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Retry" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Welcome back, Ada" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Recent interviews" })).toBeTruthy();
  });

  it("treats plan items with zero evidence as new and one with evidence as returning", async () => {
    function planMock(evidenceCount: number) {
      serverApiJsonMock.mockImplementation(async (path: string) => {
        if (path === "/api/v1/developer-profile") return { displayName: "Ada" };
        if (path === "/api/v1/interviews") return [];
        if (path === "/api/v1/review") return emptyReviewQueue;
        if (path === "/api/v1/study-workspaces") return [];
        if (path === "/api/v1/career-profiles") {
          return [
            {
              key: "dotnet-backend-engineer",
              displayName: ".NET Backend Engineer",
              description: "Backend.",
              currentVersion: 2,
            },
          ];
        }
        if (path.startsWith("/api/v1/learning-plan")) {
          return {
            careerProfileKey: "dotnet-backend-engineer",
            displayName: ".NET Backend Engineer",
            profileVersionNumber: 2,
            completedCount: 0,
            items: [
              {
                id: "item-1",
                competencyKey: "dotnet.async-concurrency",
                competencyDisplayName: "Async and concurrency",
                category: "Runtime",
                coverageWeight: 0.07,
                mastery: "not_started",
                masteryScore: null,
                evidenceCount,
                interviewEvidenceCount: 0,
                drillEvidenceCount: 0,
                codingEvidenceCount: 0,
                lastPracticedAt: null,
                nextReviewAt: null,
                reviewDue: false,
                createdAt: "2026-12-19T00:00:00Z",
                updatedAt: "2026-12-19T00:00:00Z",
              },
            ],
            suggested: [],
          };
        }
        return { ...bootstrap, profileComplete: true, aiConsentState: "current" };
      });
    }

    planMock(0);
    const first = render(await DashboardPage());
    expect(screen.getByRole("heading", { level: 1, name: "Welcome, Ada" })).toBeTruthy();
    expect(screen.queryByRole("heading", { name: "Due for review" })).toBeNull();
    expect(screen.queryByText("Recent interviews")).toBeNull();
    first.unmount();

    planMock(1);
    render(await DashboardPage());
    expect(screen.getByRole("heading", { level: 1, name: "Welcome back, Ada" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Due for review" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Recent interviews" })).toBeTruthy();
  });

  it("puts the first-week card directly after the hero and before What's new for a new learner", async () => {
    apiReturns("Ada", { profileComplete: true, aiConsentState: "current" });

    const page = await DashboardPage();
    render(<WhatsNewProvider initialUnread>{page}</WhatsNewProvider>);

    const hero = screen.getByRole("heading", { level: 1, name: "Welcome, Ada" });
    const firstWeek = screen.getByRole("heading", { name: "Your first week" });
    const whatsNew = screen.getByRole("region", { name: "What's new" });
    expect(hero.compareDocumentPosition(firstWeek) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(firstWeek.compareDocumentPosition(whatsNew) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("labels a new learner's drill action from progress and hides the first-week card", async () => {
    const limitedAccess = {
      keyState: "missing" as const,
      keySource: "none" as const,
      maskedKey: null,
      tier: null,
      limitedMode: true,
      aiAvailable: false,
    };
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/developer-profile") return { displayName: "Ada" };
      if (path === "/api/v1/interviews") return [];
      if (path === "/api/v1/study-workspaces") return [];
      if (path === "/api/v1/career-profiles") {
        return [
          {
            key: "dotnet-backend-engineer",
            displayName: ".NET Backend Engineer",
            description: "Backend.",
            currentVersion: 2,
          },
        ];
      }
      if (path === "/api/v1/coding-challenges") {
        return [{ careerProfileKey: "dotnet-backend-engineer" }];
      }
      if (path === "/api/v1/review") return emptyReviewQueue;
      if (path === "/api/v1/interview-drill-progress") {
        return [
          {
            profileKey: "dotnet-backend-engineer",
            drillId: "dotnet-async-threadpool",
            rating: "solid",
            updatedAt: "2026-12-20T00:00:00Z",
          },
        ];
      }
      if (path.startsWith("/api/v1/learning-plan")) {
        return {
          careerProfileKey: "dotnet-backend-engineer",
          displayName: ".NET Backend Engineer",
          profileVersionNumber: 2,
          completedCount: 0,
          items: [],
          suggested: [],
        };
      }
      return { ...bootstrap, profileComplete: true, aiConsentState: "current", aiAccess: limitedAccess };
    });

    render(await DashboardPage());

    expect(screen.getByRole("link", { name: "Continue your drills" }).getAttribute("href")).toBe(
      "/drills?profile=dotnet-backend-engineer",
    );
    expect(screen.queryByRole("heading", { name: "Your first week" })).toBeNull();
  });

  it("marks study and interview steps Done only when their evidence exists", async () => {
    const limitedAccess = {
      keyState: "missing" as const,
      keySource: "none" as const,
      maskedKey: null,
      tier: null,
      limitedMode: true,
      aiAvailable: false,
    };
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/developer-profile") return { displayName: "Ada" };
      if (path === "/api/v1/interviews") return [interview("ended")];
      if (path === "/api/v1/study-workspaces") {
        return [
          {
            id: "ws-1",
            topic: "Distributed systems",
            careerProfileKey: "dotnet-backend-engineer",
            careerProfileDisplayName: ".NET Backend Engineer",
            competencyKey: "dotnet.async-concurrency",
            resourceCount: 1,
            lessonCount: 1,
            referenceDocCount: 0,
            learningRecordCount: 0,
            createdAt: "2026-12-19T00:00:00Z",
            updatedAt: "2026-12-19T00:00:00Z",
          },
        ];
      }
      if (path === "/api/v1/career-profiles") {
        return [
          {
            key: "dotnet-backend-engineer",
            displayName: ".NET Backend Engineer",
            description: "Backend.",
            currentVersion: 2,
          },
        ];
      }
      if (path === "/api/v1/coding-challenges") return [];
      if (path === "/api/v1/review") return emptyReviewQueue;
      if (path === "/api/v1/interview-drill-progress") {
        return [];
      }
      if (path.startsWith("/api/v1/learning-plan")) {
        return {
          careerProfileKey: "dotnet-backend-engineer",
          displayName: ".NET Backend Engineer",
          profileVersionNumber: 2,
          completedCount: 0,
          items: [],
          suggested: [],
        };
      }
      return { ...bootstrap, profileComplete: true, aiConsentState: "current", aiAccess: limitedAccess };
    });

    render(await DashboardPage());

    const firstWeek = screen
      .getByRole("heading", { name: "Your first week" })
      .closest("[data-slot='card']") as HTMLElement;
    const steps = within(firstWeek).getAllByRole("listitem");
    expect(steps).toHaveLength(4);
    expect(within(steps[0]).getByRole("link", { name: "Try an Interview Drill" })).toBeTruthy();
    expect(within(steps[0]).queryByText("Done")).toBeNull();
    expect(
      within(steps[1]).getByRole("link", { name: "Study one competency" }).getAttribute("href"),
    ).toBe("/career-profiles?profile=dotnet-backend-engineer&level=mid");
    expect(within(steps[1]).getByText("Done")).toBeTruthy();
    expect(within(steps[2]).getByRole("link", { name: "Explore your learning map" })).toBeTruthy();
    expect(within(steps[2]).queryByText("Done")).toBeNull();
    expect(
      within(steps[3]).getByRole("link", { name: "Run a learning interview" }).getAttribute("href"),
    ).toBe("/settings#gemini-key");
    expect(within(steps[3]).getByText("Done")).toBeTruthy();
  });

  it.each([
    ["full-stack-product-engineer", "csharp", "Write C# against real tests, for the server side of this role. No AI key required."],
    ["data-engineer", "python", "Write Python against real tests, with no AI key required."],
  ])("opens the first topic's guided path and names the right language for %s", async (key, language, copy) => {
    serverApiJsonMock.mockImplementation(async (path) => {
      if (path === "/api/v1/developer-profile") {
        return { displayName: "Ada", defaultTargetLevel: "mid" };
      }
      if (path === "/api/v1/interviews" || path === "/api/v1/study-workspaces") return [];
      if (path === "/api/v1/career-profiles") {
        return [{ key, displayName: "Role", description: "Role.", currentVersion: 1 }];
      }
      if (path === `/api/v1/career-profiles/${key}/competencies`) {
        return {
          competencies: [
            { key: "topic.light", displayName: "Light topic", coverageWeight: 0.02 },
            { key: "topic.heavy", displayName: "Heavy topic", coverageWeight: 0.2 },
          ],
        };
      }
      if (path === "/api/v1/coding-challenges") {
        return [
          { careerProfileKey: key, language },
          { careerProfileKey: "another-profile", language: language === "python" ? "csharp" : "python" },
        ];
      }
      if (path === "/api/v1/review") return emptyReviewQueue;
      if (path.startsWith("/api/v1/learning-plan")) return { items: [], suggested: [] };
      return { ...bootstrap, primaryCareerProfileKey: key, profileComplete: true };
    });

    render(await DashboardPage());

    const step = screen.getByRole("link", { name: "Study one competency" });
    expect(step.getAttribute("href")).toBe(`/career-profiles/${key}/competencies/topic.heavy`);
    const item = step.closest("li") as HTMLElement;
    expect(
      within(item).getByText("Start with Heavy topic: short steps for 10, 20 or 30 minutes."),
    ).toBeTruthy();
    expect(within(item).queryByText("Done")).toBeNull();
    expect(screen.getByText(copy)).toBeTruthy();
  });

  it("shows no Done status for the drill step when the drill progress call fails", async () => {
    const limitedAccess = {
      keyState: "missing" as const,
      keySource: "none" as const,
      maskedKey: null,
      tier: null,
      limitedMode: true,
      aiAvailable: false,
    };
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/developer-profile") return { displayName: "Ada" };
      if (path === "/api/v1/interviews") return [interview("ended")];
      if (path === "/api/v1/study-workspaces") return [];
      if (path === "/api/v1/career-profiles") return [];
      if (path === "/api/v1/review") return emptyReviewQueue;
      if (path === "/api/v1/interview-drill-progress") throw new Error("offline");
      if (path.startsWith("/api/v1/learning-plan")) return null;
      return { ...bootstrap, profileComplete: true, aiConsentState: "current", aiAccess: limitedAccess };
    });

    render(await DashboardPage());

    const firstWeek = screen
      .getByRole("heading", { name: "Your first week" })
      .closest("[data-slot='card']") as HTMLElement;
    const drillStep = within(firstWeek)
      .getByRole("link", { name: "Try an Interview Drill" })
      .closest("li") as HTMLElement;
    expect(within(drillStep).queryByText("Done")).toBeNull();
    expect(
      within(firstWeek).getByRole("link", { name: "Run a learning interview" }).closest("li")
        ?.textContent,
    ).toContain("Done");
  });

  it("shows a returning blocked learner one compact notice and a key-free primary action", async () => {
    const limitedAccess = {
      keyState: "missing" as const,
      keySource: "none" as const,
      maskedKey: null,
      tier: null,
      limitedMode: true,
      aiAvailable: false,
    };
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/developer-profile") return { displayName: "Ada" };
      if (path === "/api/v1/interviews") return [interview("ended")];
      if (path === "/api/v1/study-workspaces") return [];
      if (path === "/api/v1/career-profiles") return [];
      if (path === "/api/v1/review") return emptyReviewQueue;
      if (path.startsWith("/api/v1/learning-plan")) return null;
      return { ...bootstrap, profileComplete: true, aiConsentState: "current", aiAccess: limitedAccess };
    });

    render(await DashboardPage());

    const notice = document.querySelector("[data-feature='dashboard']") as HTMLElement;
    expect(notice).toBeTruthy();
    expect(notice.querySelectorAll("p")).toHaveLength(1);
    expect(notice.textContent).toContain("AI features need your own Gemini API key.");
    expect(
      [...notice.querySelectorAll("a")].map((link) => link.getAttribute("href")),
    ).toEqual(["/settings#gemini-key"]);
    const primary = screen.getByRole("link", { name: "Practice an interview drill" });
    expect(primary.getAttribute("href")).toBe("/drills");
    expect(primary.className).toContain("bg-[linear-gradient");
    const unlockLinks = screen.getAllByRole("link", { name: "Add Gemini API key" });
    expect(unlockLinks).toHaveLength(1);
    expect(notice.contains(unlockLinks[0])).toBe(true);
    expect(screen.queryByText(/You're in limited mode/)).toBeNull();
  });

  it("starts today's review for a returning blocked learner when a review is due", async () => {
    const limitedAccess = {
      keyState: "missing" as const,
      keySource: "none" as const,
      maskedKey: null,
      tier: null,
      limitedMode: true,
      aiAvailable: false,
    };
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/developer-profile") return { displayName: "Ada" };
      if (path === "/api/v1/interviews") return [interview("ended")];
      if (path === "/api/v1/study-workspaces") return [];
      if (path === "/api/v1/career-profiles") return [];
      if (path === "/api/v1/review") {
        return {
          ...emptyReviewQueue,
          totalCount: 1,
          counts: { learningPlan: 0, quizMiss: 0, drill: 1, prepBank: 0, total: 1 },
          items: [reviewItem("drill", "dr-1", "Rate this drill again")],
        } satisfies ReviewQueueView;
      }
      if (path.startsWith("/api/v1/learning-plan")) return null;
      return { ...bootstrap, profileComplete: true, aiConsentState: "current", aiAccess: limitedAccess };
    });

    render(await DashboardPage());

    const primary = screen.getByRole("link", { name: "Start today's review" });
    expect(primary.getAttribute("href")).toBe("/review");
    expect(primary.className).toContain("bg-[linear-gradient");
    expect(screen.queryByRole("link", { name: "Practice an interview drill" })).toBeNull();
    expect(screen.queryByRole("link", { name: /Progress & insights/ })).toBeNull();
    expect(screen.getByRole("link", { name: "Add Gemini API key" }).getAttribute("href")).toBe(
      "/settings#gemini-key",
    );
  });

  it("says AI consent is missing on the interview step when only consent blocks AI", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/developer-profile") return { displayName: "Ada" };
      if (path === "/api/v1/interviews") return [];
      if (path === "/api/v1/study-workspaces") return [];
      if (path === "/api/v1/career-profiles") return [];
      if (path === "/api/v1/coding-challenges") return [];
      if (path === "/api/v1/review") return emptyReviewQueue;
      if (path === "/api/v1/interview-drill-progress") return [];
      if (path.startsWith("/api/v1/learning-plan")) return null;
      return {
        ...bootstrap,
        profileComplete: true,
        aiConsentState: "never",
        aiAccess: {
          keyState: "active",
          keySource: "personal",
          maskedKey: "••••••••1234",
          tier: "paid",
          limitedMode: false,
          aiAvailable: false,
        },
      };
    });

    render(await DashboardPage());

    const firstWeek = screen
      .getByRole("heading", { name: "Your first week" })
      .closest("[data-slot='card']") as HTMLElement;
    const interviewStep = within(firstWeek).getByRole("link", {
      name: "Run a learning interview",
    });
    expect(interviewStep.getAttribute("href")).toBe("/settings#privacy");
    expect(within(firstWeek).getByText("Needs your AI consent.")).toBeTruthy();
    expect(screen.getByRole("link", { name: "Review AI consent" }).getAttribute("href")).toBe(
      "/settings#privacy",
    );
  });

  it("starts today's review first when a review is due for an AI learner and places AI budget below Recent interviews", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/developer-profile") {
        return { displayName: "Ada", defaultTargetLevel: "senior" };
      }
      if (path === "/api/v1/interviews") return [interview("ended")];
      if (path === "/api/v1/study-workspaces") return [];
      if (path === "/api/v1/career-profiles") {
        return [
          {
            key: "dotnet-backend-engineer",
            displayName: ".NET Backend Engineer",
            description: "Backend.",
            currentVersion: 2,
          },
        ];
      }
      if (path === "/api/v1/review") {
        return {
          ...emptyReviewQueue,
          totalCount: 1,
          counts: { learningPlan: 1, quizMiss: 0, drill: 0, prepBank: 0, total: 1 },
          items: [reviewItem("learning_plan", "lp-1", "Async and concurrency")],
        } satisfies ReviewQueueView;
      }
      if (path === "/api/v1/job-descriptions") {
        return [
          {
            id: "jd-1",
            title: "Backend engineer",
            company: null,
            status: "active",
            latestVersionNumber: 1,
            analysisStatus: "completed",
            updatedAt: "2026-12-20T00:00:00Z",
          },
        ];
      }
      if (path.startsWith("/api/v1/learning-plan")) return null;
      return {
        ...bootstrap,
        profileComplete: true,
        aiConsentState: "current",
        aiAccess: { ...bootstrap.aiAccess, aiAvailable: true, keyState: "active" },
      };
    });

    render(await DashboardPage());

    const reviewAction = screen.getByRole("link", { name: "Start today's review" });
    expect(reviewAction.getAttribute("href")).toBe("/review");
    expect(reviewAction.className).toContain("bg-[linear-gradient");
    const startInterview = screen.getByRole("link", { name: "Start interview" });
    expect(startInterview.getAttribute("href")).toBe("/interviews/new");
    expect(startInterview.className).toContain("border-white/15");
    expect(
      reviewAction.compareDocumentPosition(startInterview) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(screen.queryByRole("link", { name: /Progress & insights/ })).toBeNull();
    expect(screen.getByText("Reuse your latest job description:")).toBeTruthy();
    expect(screen.getByRole("link", { name: "Backend engineer" }).getAttribute("href")).toBe(
      "/interviews/new?jd=jd-1",
    );

    const budgetHeadings = screen.getAllByRole("heading", { name: "AI budget" });
    expect(budgetHeadings).toHaveLength(1);
    const recentHeading = screen.getByRole("heading", { name: "Recent interviews" });
    const firstWeekHeading = screen.getByRole("heading", { name: "Your first week" });
    expect(
      recentHeading.compareDocumentPosition(firstWeekHeading) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(
      firstWeekHeading.compareDocumentPosition(budgetHeadings[0]!) &
        Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    const budgetWrapper = budgetHeadings[0]!.closest("[data-slot='card']")
      ?.parentElement as HTMLElement;
    expect(budgetWrapper.className).toContain("xl:col-start-1");
    expect(budgetWrapper.className).toContain("xl:row-start-2");
    const rightColumn = firstWeekHeading.closest("[data-slot='card']")
      ?.parentElement as HTMLElement;
    expect(rightColumn.className).toContain("xl:col-start-2");
    expect(rightColumn.className).toContain("xl:row-start-1");
    expect(rightColumn.className).toContain("xl:row-span-2");
    const grid = rightColumn.parentElement as HTMLElement;
    expect(grid.className).toContain("xl:grid-rows-[auto_1fr]");
  });

  it("names AI consent instead of a Gemini API key when only consent blocks AI", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/developer-profile") return { displayName: "Ada" };
      if (path === "/api/v1/interviews") return [];
      if (path === "/api/v1/study-workspaces") {
        return [
          {
            id: "ws-1",
            topic: "Queued work",
            resourceCount: 1,
            lessonCount: 0,
            referenceDocCount: 0,
            learningRecordCount: 0,
            createdAt: "2026-12-19T00:00:00Z",
            updatedAt: "2026-12-20T00:00:00Z",
          },
        ];
      }
      if (path === "/api/v1/career-profiles") return [];
      if (path === "/api/v1/coding-challenges") return [];
      if (path === "/api/v1/review") return emptyReviewQueue;
      if (path === "/api/v1/interview-drill-progress") return [];
      if (path.startsWith("/api/v1/learning-plan")) return null;
      if (path === "/api/v1/job-descriptions") return [];
      return {
        ...bootstrap,
        profileComplete: true,
        aiConsentState: "outdated",
        aiAccess: {
          keyState: "active",
          keySource: "personal",
          maskedKey: "••••••••1234",
          tier: "paid",
          limitedMode: false,
          aiAvailable: false,
        },
      };
    });

    render(await DashboardPage());

    const hero = screen.getByText(/Try an interview drill/);
    expect(hero.textContent).toMatch(/AI consent/);
    expect(hero.textContent).not.toMatch(/Gemini API key/);
    const recentEmpty = screen.getByText(
      /Your completed and in-progress sessions will appear here/,
    );
    expect(recentEmpty.textContent).toMatch(/AI consent/);
    expect(recentEmpty.textContent).not.toMatch(/Gemini API key/);
  });

  it("starts today's review in place of the due review card for a new AI learner", async () => {
    const dueQueue: ReviewQueueView = {
      ...emptyReviewQueue,
      totalCount: 1,
      counts: { learningPlan: 1, quizMiss: 0, drill: 0, prepBank: 0, total: 1 },
      items: [reviewItem("learning_plan", "lp-1", "Async and concurrency")],
    };
    apiReturns("Ada", { profileComplete: true, aiConsentState: "current" }, [], dueQueue);

    render(await DashboardPage());

    expect(screen.getByRole("heading", { level: 1, name: "Welcome, Ada" })).toBeTruthy();
    const review = screen.getByRole("link", { name: "Start today's review" });
    expect(review.getAttribute("href")).toBe("/review");
    expect(review.className).toContain("bg-[linear-gradient");
    const startInterview = screen.getByRole("link", { name: "Start interview" });
    expect(
      review.compareDocumentPosition(startInterview) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(screen.queryByRole("link", { name: /Progress & insights/ })).toBeNull();
    expect(screen.getByText("You have 1 item due for review today.")).toBeTruthy();
    expect(screen.queryByRole("heading", { name: "Due for review" })).toBeNull();
  });

  it("starts today's review in place of the due review card for a blocked new learner", async () => {
    const limitedAccess = {
      keyState: "missing" as const,
      keySource: "none" as const,
      maskedKey: null,
      tier: null,
      limitedMode: true,
      aiAvailable: false,
    };
    const dueQueue: ReviewQueueView = {
      ...emptyReviewQueue,
      totalCount: 1,
      counts: { learningPlan: 1, quizMiss: 0, drill: 0, prepBank: 0, total: 1 },
      items: [reviewItem("learning_plan", "lp-1", "Async and concurrency")],
    };
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/developer-profile") {
        return { displayName: "Ada", defaultTargetLevel: "senior" };
      }
      if (path === "/api/v1/interviews") return [];
      if (path === "/api/v1/study-workspaces") return [];
      if (path === "/api/v1/coding-challenges") return [];
      if (path === "/api/v1/review") return dueQueue;
      if (path === "/api/v1/interview-drill-progress") return [];
      if (path.startsWith("/api/v1/learning-plan")) return null;
      if (path === "/api/v1/career-profiles") {
        return [
          {
            key: "dotnet-backend-engineer",
            displayName: ".NET Backend Engineer",
            description: "Backend.",
            currentVersion: 2,
          },
        ];
      }
      return {
        ...bootstrap,
        profileComplete: true,
        aiConsentState: "current",
        aiAccess: limitedAccess,
      };
    });

    render(await DashboardPage());

    const primary = screen.getByRole("link", { name: "Start today's review" });
    expect(primary.getAttribute("href")).toBe("/review");
    expect(primary.className).toContain("bg-[linear-gradient");
    expect(screen.queryByRole("link", { name: /Progress & insights/ })).toBeNull();
    expect(screen.getByText("You have 1 item due for review today.")).toBeTruthy();
    expect(screen.queryByRole("heading", { name: "Due for review" })).toBeNull();
  });

  it("keeps Resume interview primary for an AI learner with an open interview and a review due", async () => {
    const paused = interview("paused");
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/developer-profile") return { displayName: "Ada" };
      if (path === "/api/v1/interviews") return [paused];
      if (path === "/api/v1/study-workspaces") return [];
      if (path === "/api/v1/career-profiles") return [];
      if (path === "/api/v1/review") {
        return {
          ...emptyReviewQueue,
          totalCount: 1,
          counts: { learningPlan: 1, quizMiss: 0, drill: 0, prepBank: 0, total: 1 },
          items: [reviewItem("learning_plan", "lp-1", "Async and concurrency")],
        } satisfies ReviewQueueView;
      }
      if (path.startsWith("/api/v1/learning-plan")) return null;
      return {
        ...bootstrap,
        profileComplete: true,
        aiConsentState: "current",
        aiAccess: { ...bootstrap.aiAccess, aiAvailable: true, keyState: "active" },
      };
    });

    render(await DashboardPage());

    expect(screen.queryByRole("link", { name: "Start today's review" })).toBeNull();
    expect(screen.queryByText(/due for review today/)).toBeNull();
    expect(screen.getByRole("heading", { name: "Due for review" })).toBeTruthy();
    expect(screen.getByRole("link", { name: /Progress & insights/ })).toBeTruthy();
    const resumeLinks = screen.getAllByRole("link", { name: "Resume interview" });
    expect(resumeLinks.some((link) => link.className.includes("bg-[linear-gradient"))).toBe(true);
    for (const link of resumeLinks) {
      expect(link.getAttribute("href")).toBe(`/interviews/${paused.id}`);
    }
  });
});

describe("Dashboard rank card", () => {
  function mockBoard(board: () => unknown) {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/developer-profile") return { displayName: null };
      if (path === "/api/v1/interviews") return [];
      if (path === "/api/v1/review") return emptyReviewQueue;
      if (path.startsWith("/api/v1/leaderboards/")) return board();
      return { ...bootstrap, primaryCareerProfileKey: "ai-engineer" };
    });
  }

  it("shows the viewer's row on the board of the Primary Career Profile", async () => {
    mockBoard(() =>
      leaderboardBoard({
        profileKey: "ai-engineer",
        viewer: { row: leaderboardRow({ isViewer: true }), hidden: false, nextAbove: null },
      }),
    );

    render(await DashboardPage());

    expect(screen.getByText("90 points this week")).toBeTruthy();
    expect(serverApiJsonMock).toHaveBeenCalledWith(
      "/api/v1/leaderboards/ai-engineer?window=week&level=all",
    );
  });

  it("comes_after_the_learning_track_todays_review_and_the_score_cards", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/developer-profile") return { displayName: null };
      if (path === "/api/v1/interviews") return [interview("ended")];
      if (path === "/api/v1/career-profiles") {
        return [
          { key: "ai-engineer", displayName: "AI Engineer", description: "AI.", currentVersion: 2 },
        ];
      }
      if (path === "/api/v1/study-workspaces") return [];
      if (path === "/api/v1/coding-challenges") return [];
      if (path.startsWith("/api/v1/learning-plan")) {
        return {
          careerProfileKey: "ai-engineer",
          displayName: "AI Engineer",
          profileVersionNumber: 2,
          completedCount: 0,
          items: [],
          suggested: [],
        };
      }
      if (path === "/api/v1/review") {
        return {
          ...emptyReviewQueue,
          totalCount: 1,
          counts: { ...emptyReviewQueue.counts, learningPlan: 1, total: 1 },
          items: [reviewItem("learning_plan", "lp-1", "First preview")],
        };
      }
      if (path.startsWith("/api/v1/leaderboards/")) {
        return leaderboardBoard({
          profileKey: "ai-engineer",
          viewer: { row: leaderboardRow({ isViewer: true }), hidden: false, nextAbove: null },
        });
      }
      return { ...bootstrap, primaryCareerProfileKey: "ai-engineer" };
    });

    render(await DashboardPage());

    const leaderboard = screen.getByText("Leaderboard");
    const nextStep = document.querySelector("[data-tour='next-step']") as HTMLElement;
    expect(nextStep.compareDocumentPosition(leaderboard) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    // The sparse points card sits below the score cards, not above them.
    const scoreCard = screen.getByText("Interviews completed");
    expect(scoreCard.compareDocumentPosition(leaderboard) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("keeps the page when the leaderboard fails", async () => {
    mockBoard(() => {
      throw new Error("leaderboard unavailable");
    });

    render(await DashboardPage());

    expect(screen.getByRole("heading", { level: 1 })).toBeTruthy();
    expect(screen.queryByRole("link", { name: "View leaderboard" })).toBeNull();
  });
});

describe("Dashboard weakest topic", () => {
  const rated = (rating: string, extra: Record<string, string>) => ({
    profileKey: "dotnet-backend-engineer",
    competencyKey: "dotnet.async-concurrency",
    rating,
    updatedAt: "2026-12-20T00:00:00Z",
    ...extra,
  });

  function weakApi(
    drills: unknown[],
    prep: unknown[] | Error,
    reviewQueue: ReviewQueueView = emptyReviewQueue,
    other: { coding?: unknown[]; glossary?: unknown; glossaryProgress?: unknown[] } = {},
  ) {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/coding-attempts/results") return other.coding ?? [];
      if (path === "/api/v1/glossary") {
        if (other.glossary instanceof Error) throw other.glossary;
        return other.glossary ?? [];
      }
      if (path === "/api/v1/glossary-progress") return other.glossaryProgress ?? [];
      if (path === "/api/v1/developer-profile") return { displayName: "Ada" };
      if (path === "/api/v1/interviews") return [interview("ended")];
      if (path === "/api/v1/review") return reviewQueue;
      if (path === "/api/v1/career-profiles") {
        return [
          {
            key: "dotnet-backend-engineer",
            displayName: ".NET Backend Engineer",
            description: "",
            currentVersion: 2,
          },
        ];
      }
      if (path === "/api/v1/study-workspaces" || path === "/api/v1/coding-challenges") return [];
      if (path === "/api/v1/interview-drill-progress") return drills;
      if (path === "/api/v1/prep-bank-progress") {
        if (prep instanceof Error) throw prep;
        return prep;
      }
      if (path.startsWith("/api/v1/learning-plan")) return null;
      return { ...bootstrap, profileComplete: true, aiConsentState: "current" };
    });
  }

  const block = () => screen.queryByRole("region", { name: "Weakest topic" });
  const heroStart = () => screen.getAllByRole("link", { name: "Start interview" })[0];

  it("names the weakest competency and takes the solid action from the hero", async () => {
    weakApi(
      [rated("needs-practice", { drillId: "dotnet-async-deadlock" })],
      [rated("needs-practice", { questionId: "q1" }), rated("needs-practice", { questionId: "q2" })],
    );

    render(await DashboardPage());

    const region = block() as HTMLElement;
    expect(region.textContent).toContain("From your ratings and code runs: 1 drill, 2 questions Needs practice");
    const action = within(region).getByRole("link", { name: /Practice it/ });
    expect(action.getAttribute("href")).toBe(
      "/drills?profile=dotnet-backend-engineer&drill=dotnet-async-deadlock",
    );
    expect(action.className).toContain("bg-primary");
    expect(heroStart().className).not.toContain("bg-[linear-gradient");
  });

  const glossaryTerm = {
    id: "deadlock",
    term: "Deadlock",
    definition: "Two waits.",
    relatedCompetencies: [
      {
        profileKey: "dotnet-backend-engineer",
        profileDisplayName: ".NET Backend Engineer",
        competencyKey: "dotnet.async-concurrency",
        competencyDisplayName: "Async",
        deepLink: "/x",
      },
    ],
  };
  const otherResults = {
    coding: [rated("needs-practice", { challengeKey: "retry-delays" })],
    glossary: [glossaryTerm],
    glossaryProgress: [
      {
        termId: "deadlock",
        rating: "needs-practice",
        ratedAt: "2026-12-20T00:00:00Z",
        saved: false,
        updatedAt: "2026-12-20T00:00:00Z",
      },
    ],
  };

  it("counts code runs and glossary ratings, and opens the challenge first", async () => {
    weakApi([], [], emptyReviewQueue, otherResults);

    render(await DashboardPage());

    const region = block() as HTMLElement;
    expect(region.textContent).toContain(
      "From your ratings and code runs: 1 coding challenge, 1 glossary term Needs practice",
    );
    expect(within(region).getByRole("link", { name: /Practice it/ }).getAttribute("href")).toBe(
      "/coding?challenge=retry-delays#challenge-retry-delays",
    );
  });

  it("hides the block when the glossary catalogue cannot be read", async () => {
    weakApi([rated("needs-practice", { drillId: "d" })], [], emptyReviewQueue, {
      glossary: new Error("offline"),
    });

    render(await DashboardPage());

    expect(block()).toBeNull();
  });

  it("stays secondary while a review is due", async () => {
    weakApi([], [rated("needs-practice", { questionId: "q1" })], {
      ...emptyReviewQueue,
      totalCount: 1,
      counts: { learningPlan: 0, quizMiss: 0, drill: 1, prepBank: 0, total: 1 },
      items: [reviewItem("drill", "dr-1", "Rate this drill again")],
    });

    render(await DashboardPage());

    const action = within(block() as HTMLElement).getByRole("link", { name: /Practice it/ });
    expect(action.getAttribute("href")).toBe(
      "/drills?view=prep-bank&profile=dotnet-backend-engineer&question=q1",
    );
    expect(action.className).not.toContain("bg-primary ");
  });

  it("R30 counts the items due in the hero", async () => {
    weakApi([], [], { ...emptyReviewQueue, totalCount: 13 });

    render(await DashboardPage());

    expect(screen.getByText("You have 13 items due for review today.")).toBeTruthy();
    expect(screen.queryByRole("heading", { name: "Due for review" })).toBeNull();
  });

  describe("R32 R33 cards for a learner with a rating", () => {
    type Viewer = { points: number; kudos?: number; openChallenges?: number };

    async function dashboard(
      sources: { drills?: unknown; prep?: unknown; coding?: unknown; glossaryProgress?: unknown },
      { interviews = [], viewer = { points: 0 } }: { interviews?: InterviewHistoryItem[]; viewer?: Viewer } = {},
    ) {
      cleanup();
      weakApi([], []);
      const base = serverApiJsonMock.getMockImplementation()!;
      serverApiJsonMock.mockImplementation(async (path: string) => {
        if (path === "/api/v1/interview-drill-progress") return (sources.drills ?? null) as never;
        if (path === "/api/v1/prep-bank-progress") return (sources.prep ?? null) as never;
        if (path === "/api/v1/coding-attempts/results") return (sources.coding ?? null) as never;
        if (path === "/api/v1/glossary-progress") return (sources.glossaryProgress ?? null) as never;
        if (path === "/api/v1/interviews") return interviews as never;
        // A workspace makes a returning learner, who has the two-column part of the page.
        if (path === "/api/v1/study-workspaces") {
          return [
            { id: "w1", topic: "Queues", resourceCount: 1, lessonCount: 1, updatedAt: "2026-12-20T00:00:00Z" },
          ] as never;
        }
        if (path.startsWith("/api/v1/leaderboards/")) {
          const { openChallenges, ...row } = viewer;
          return leaderboardBoard({
            viewer: {
              row: leaderboardRow({ isViewer: true, ...row }),
              hidden: false,
              nextAbove: null,
              openChallenges,
            },
          }) as never;
        }
        const value = await base(path);
        return (path === "/api/v1/bootstrap"
          ? { ...(value as Bootstrap), primaryCareerProfileKey: "dotnet-backend-engineer" }
          : value) as never;
      });
      render(await DashboardPage());
      return ["Your first week", "Leaderboard", "Recent interviews"].filter((name) =>
        screen.queryByText(name),
      );
    }
    const all = ["Your first week", "Leaderboard", "Recent interviews"];
    const got = (extra: Record<string, string>) => [rated("got-it", extra)];

    it.each([
      ["drills", { drills: [rated("solid", { drillId: "d" })] }],
      ["Prep Bank", { prep: got({ questionId: "q" }) }],
      ["coding", { coding: got({ challengeKey: "c" }) }],
      ["glossary", { glossaryProgress: [{ termId: "t", rating: "got-it", ratedAt: "2026-12-20T00:00:00Z" }] }],
    ])("hides the three cards after a rating in %s", async (_name, sources) => {
      expect(await dashboard(sources)).toEqual([]);
      // Only the budget card is left, so nothing keeps a column free.
      expect(screen.getByText("AI budget").closest(".grid-cols-1, [class*='xl:grid-cols-']")).toBeNull();
    });

    it("shows the cards of today without a rating, or when the ratings fail to load", async () => {
      expect(await dashboard({ drills: [], prep: [], coding: [], glossaryProgress: [] })).toEqual(all);
      expect(await dashboard({})).toEqual(all);
      expect(screen.getByText("AI budget").closest("[class*='xl:grid-cols-']")).toBeTruthy();
    });

    it("keeps the leaderboard with points, cheers or an open challenge, and the interviews with one", async () => {
      const sources = { drills: [rated("solid", { drillId: "d" })] };
      for (const viewer of [{ points: 5 }, { points: 0, kudos: 1 }, { points: 0, openChallenges: 1 }]) {
        expect(await dashboard(sources, { viewer })).toEqual(["Leaderboard"]);
      }
      expect(await dashboard(sources, { interviews: [interview("ended")] })).toEqual([
        "Recent interviews",
      ]);
      expect(screen.getByText("AI budget").closest("[class*='xl:grid-cols-']")).toBeNull();
    });
  });

  it("shows nothing when nothing needs practice or a fetch fails", async () => {
    weakApi([rated("solid", { drillId: "dotnet-async-deadlock" })], []);
    const { unmount } = render(await DashboardPage());
    expect(block()).toBeNull();
    unmount();

    weakApi([rated("needs-practice", { drillId: "dotnet-async-deadlock" })], new Error("offline"));
    render(await DashboardPage());
    expect(block()).toBeNull();
    expect(screen.getByRole("heading", { level: 1 })).toBeTruthy();
  });
});

describe("DashboardPage next interview line", () => {
  // 00:30 on 27 December in Manila, while UTC is still on the 26th.
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-12-26T16:30:00Z"));
  });
  afterEach(() => vi.useRealTimers());

  async function renderWithRows(rows: unknown) {
    apiReturns("Ada");
    const read = serverApiJsonMock.getMockImplementation()!;
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path !== "/api/v1/job-interviews") return read(path);
      if (rows instanceof Error) throw rows;
      return rows as never;
    });
    render(await DashboardPage());
  }

  it.each([
    ["2026-12-27", "Acme technical round for Senior Engineer today"],
    ["2026-12-28", "Acme technical round for Senior Engineer tomorrow"],
    ["2027-01-08", "Acme technical round for Senior Engineer in 12 days"],
  ])("names_the_nearest_interview_on_%s", async (interviewDate, text) => {
    await renderWithRows([jobInterview({ interviewDate })]);

    expect(screen.getByRole("link", { name: text }).getAttribute("href")).toBe(
      "/job-interviews/row-1",
    );
  });

  it("leaves_out_the_job_when_there_is_none_and_skips_an_archived_job", async () => {
    await renderWithRows([
      jobInterview({ id: "old", jobArchived: true, interviewDate: "2026-12-28" }),
      jobInterview({ jobDescriptionId: null, jobTitle: null, interviewDate: "2026-12-29" }),
    ]);

    const section = screen.getByRole("region", { name: "Next interview" });
    expect(section.textContent).toBe("Acme technical round in 2 days");
  });

  it("asks_about_the_newest_due_row_below_the_upcoming_line", async () => {
    await renderWithRows([
      jobInterview({ id: "old", interviewDate: "2026-12-01" }),
      jobInterview({ id: "due", label: "Beta round", interviewDate: "2026-12-20" }),
      jobInterview({ id: "archived", jobArchived: true, interviewDate: "2026-12-25" }),
      jobInterview({ interviewDate: "2026-12-29" }),
    ]);

    expect(
      screen.getByRole("link", { name: "How did it go? Beta round" }).getAttribute("href"),
    ).toBe("/job-interviews/due/record");
    expect(screen.getByRole("region", { name: "Next interview" })).toBeTruthy();
  });

  it("asks_nothing_without_a_due_row", async () => {
    await renderWithRows([jobInterview({ interviewDate: "2026-12-29" })]);

    expect(screen.queryByRole("link", { name: /How did it go/ })).toBeNull();
  });

  it.each([
    [[jobInterview({ interviewDate: "2026-12-26" })]],
    [new Error("rows unavailable")],
  ])("shows_no_line_without_an_upcoming_row", async (rows) => {
    await renderWithRows(rows);

    expect(screen.queryByRole("region", { name: "Next interview" })).toBeNull();
    expect(screen.getByRole("heading", { level: 1 })).toBeTruthy();
  });
});

it("says_design_round_beside_the_profile_of_one", async () => {
  serverApiJsonMock.mockImplementation(async (path: string) => {
    if (path === "/api/v1/developer-profile") return { displayName: "Ada" };
    if (path === "/api/v1/interviews") {
      return [{ ...interview("ended"), reportStatus: "completed", format: "design_round" }];
    }
    if (path.endsWith("/report")) {
      return {
        id: "report-1",
        interviewId: interview("ended").id,
        version: 1,
        status: "completed",
        report: { overall: 7.5, dimensions: [], weaknesses: [] },
        createdAt: "2026-12-12T00:30:00Z",
      };
    }
    if (path === "/api/v1/review") return emptyReviewQueue;
    return bootstrap;
  });

  render(await DashboardPage());

  expect(
    screen.getByText("Strong performance · 7.5 of 10 · Dotnet Backend Engineer · Design round · Dec 12, 2026"),
  ).toBeTruthy();
  expect(screen.getByText(/Dotnet Backend Engineer · Design round · Mid/)).toBeTruthy();
});
