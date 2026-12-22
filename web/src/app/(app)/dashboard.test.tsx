// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import type { Bootstrap } from "@/lib/api/client";
import { serverApiJson } from "@/lib/api/server-fetch";
import { formatManilaDate } from "@/lib/dates";
import type { InterviewHistoryItem } from "@/lib/interviews/types";
import type { ReviewQueueView } from "@/lib/review/types";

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

beforeEach(() => {
  serverApiJsonMock.mockReset();
});

afterEach(cleanup);

describe("DashboardPage", () => {
  it("greets_by_display_name", async () => {
    apiReturns("Ada");

    render(await DashboardPage());

    const heading = screen.getByRole("heading", { level: 1, name: "Welcome back, Ada" });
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

    expect(screen.getByRole("heading", { name: "Welcome back" })).toBeTruthy();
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

    expect(screen.getByText("₱0 of ₱1,000 spent this month")).toBeTruthy();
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

  it("turns limited mode into an unlock path with non-AI routes and no spendable budget promise", async () => {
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
        aiConsentState: "current",
        aiAccess: limitedAccess,
      };
    });

    render(await DashboardPage());

    const stageUnlock = screen.getAllByRole("link", { name: "Add Gemini API key" });
    expect(stageUnlock).toHaveLength(1);
    expect(stageUnlock[0].getAttribute("href")).toBe("/settings#gemini-key");
    expect(screen.getByRole("link", { name: "Get a Gemini API key" }).getAttribute("href")).toBe(
      "https://aistudio.google.com/apikey",
    );
    expect(screen.queryByRole("link", { name: "Start interview" })).toBeNull();
    expect(screen.getByText(/You're in limited mode/)).toBeTruthy();
    expect(screen.getByText("Your first step")).toBeTruthy();
    expect(screen.getByRole("link", { name: /Explore Coding Lab/ }).getAttribute("href")).toBe(
      "/coding",
    );
    expect(
      screen.getByRole("link", { name: "Open Interview Drills" }).getAttribute("href"),
    ).toBe("/drills?profile=dotnet-backend-engineer");
    expect(screen.getByText("Try an Interview Drill")).toBeTruthy();
    expect(screen.getAllByRole("link", { name: "Open Study" })).toHaveLength(1);
    expect(screen.queryByRole("link", { name: "Open Coding Lab" })).toBeNull();
    expect(screen.queryByRole("link", { name: "Explore Career Profile" })).toBeNull();
    expect(screen.getByRole("link", { name: "Explore this Career Profile" })).toBeTruthy();
    expect(screen.queryByRole("link", { name: /Practice next/ })).toBeNull();
    expect(screen.getByText(/No AI budget is used while AI features are off/)).toBeTruthy();
    expect(screen.queryByText(/spent this month/)).toBeNull();
    expect(screen.getByRole("heading", { name: "Your first week" })).toBeTruthy();
    expect(screen.getByText(/Available once you add a Gemini API key/)).toBeTruthy();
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
    expect(screen.getByText(/explore the Engineering Manager learning map/)).toBeTruthy();
    expect(screen.getByText("Explore your learning map")).toBeTruthy();
    const profileLink = screen.getByRole("link", { name: "Explore this Career Profile" });
    expect(profileLink.getAttribute("href")).toBe(
      "/career-profiles?profile=engineering-manager&level=mid",
    );
    expect(screen.queryByRole("link", { name: "Explore Career Profile" })).toBeNull();
    expect(screen.getAllByRole("link", { name: "Open Study" })).toHaveLength(1);
    expect(screen.getAllByRole("link", { name: "Add Gemini API key" })).toHaveLength(1);
    expect(
      screen.getByRole("link", { name: "Open Interview Drills" }).getAttribute("href"),
    ).toBe("/drills?profile=engineering-manager");
    expect(
      screen.getByText(/Study workspaces, Interview Drills and Career Profiles stay available/),
    ).toBeTruthy();
  });

  it("gives a new learner a concrete first step and a first-week checklist", async () => {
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

    const firstStep = screen.getByText("Your first step");
    expect(firstStep.tagName).toBe("SPAN");
    expect(firstStep.className).toContain("rounded-full");
    expect(firstStep.className).not.toContain("eyebrow");
    const trackHeading = screen.getByRole("heading", { level: 2, name: ".NET Backend Engineer" });
    expect(
      trackHeading.compareDocumentPosition(firstStep) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(
      screen.getByText(/Start with a 15-minute learning interview, or study a competency first\./),
    ).toBeTruthy();
    expect(
      screen.getByRole("link", { name: "Start a learning interview" }).getAttribute("href"),
    ).toBe("/interviews/new?profile=dotnet-backend-engineer&level=senior&mode=learning&duration=15");
    expect(screen.getByRole("link", { name: "Study first" }).getAttribute("href")).toBe("/study");
    expect(screen.getByRole("heading", { name: "Your first week" })).toBeTruthy();
    expect(screen.queryByRole("heading", { name: "Focus next" })).toBeNull();
    expect(screen.getByText("Study one competency")).toBeTruthy();
    expect(screen.getByText("Try a Coding Lab challenge")).toBeTruthy();
    expect(screen.getByText("Run a learning interview")).toBeTruthy();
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
    apiReturns("Ada", {}, [], {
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
    expect(screen.getByText("First preview")).toBeTruthy();
    expect(screen.getByText("Second preview")).toBeTruthy();
    expect(screen.getByText("Third preview")).toBeTruthy();
    expect(screen.queryByText("Fourth preview")).toBeNull();
    expect(screen.getByText("Learning plan")).toBeTruthy();
    expect(screen.getByText("Quiz question")).toBeTruthy();
    expect(screen.getByText("Interview drill")).toBeTruthy();
    expect(
      screen.getByRole("link", { name: /Open today's review/ }).getAttribute("href"),
    ).toBe("/review");
  });

  it("shows_the_review_empty_copy_with_and_without_a_next_review_date", async () => {
    const nextReviewAt = "2026-12-24T04:00:00Z";
    apiReturns("Ada", {}, [], {
      ...emptyReviewQueue,
      nextReviewAt,
    });

    render(await DashboardPage());
    expect(
      screen.getByText(`Nothing due today; next review on ${formatManilaDate(nextReviewAt)}.`),
    ).toBeTruthy();

    cleanup();
    apiReturns("Ada", {}, [], emptyReviewQueue);
    render(await DashboardPage());
    expect(screen.getByText("Nothing due today.")).toBeTruthy();
  });

  it("falls_back_to_the_review_card_retry_alert_when_the_review_fetch_fails", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/developer-profile") return { displayName: "Ada" };
      if (path === "/api/v1/interviews") return [];
      if (path === "/api/v1/review") throw new Error("offline");
      return { ...bootstrap, profileComplete: true, aiConsentState: "current" };
    });

    render(await DashboardPage());

    expect(screen.getByText("Couldn't load today's review. Try again.")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Retry" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Welcome back, Ada" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Recent interviews" })).toBeTruthy();
  });
});
