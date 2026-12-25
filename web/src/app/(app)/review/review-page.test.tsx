// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import type { Bootstrap } from "@/lib/api/client";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import { formatManilaDate } from "@/lib/dates";
import type { ReviewItemView, ReviewQueueView } from "@/lib/review/types";

import ReviewPage from "./page";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/review" }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
}));

vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn() }));

const serverApiJsonMock = vi.mocked(serverApiJson);

function item(overrides: Partial<ReviewItemView> = {}): ReviewItemView {
  return {
    source: "learning_plan",
    itemKey: "8f0c2a41-3b6d-4e5f-9a7b-1c2d3e4f5a6b",
    profileKey: "dotnet-backend-engineer",
    profileDisplayName: ".NET Backend Engineer",
    competencyKey: "dotnet.async-concurrency",
    competencyDisplayName: "Async and concurrency",
    title: "Async and concurrency",
    description: "Review due — practice this competency again.",
    dueAt: "2026-12-20T04:00:00Z",
    drillId: null,
    studyWorkspaceId: null,
    studyLessonId: null,
    quizQuestionId: null,
    ...overrides,
  };
}

function queue(overrides: Partial<ReviewQueueView> = {}): ReviewQueueView {
  return {
    today: "2026-12-21",
    totalCount: 1,
    counts: { learningPlan: 1, quizMiss: 0, drill: 0, prepBank: 0, total: 1 },
    nextReviewAt: null,
    items: [item()],
    ...overrides,
  };
}

const defaultBootstrap: Bootstrap = {
  appVersion: "dev",
  profileComplete: true,
  aiConsentState: "current",
  consentVersion: "2026-12-24-leaderboards",
  voiceConsentState: "current",
  voiceConsentVersion: "2026-12-19-user-keys",
  csrfToken: "token",
  budget: { capPhp: 1000, spentPhp: 0, reservedPhp: 0, remainingPhp: 1000, warning: false },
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

function setupApi({
  review = queue(),
  reviewError,
  developerProfile = { defaultTargetLevel: "mid" as string | null },
  developerProfileError,
  bootstrap = defaultBootstrap,
  bootstrapError,
  drillProgress = [] as unknown[],
  drillProgressError,
  prepBank,
}: {
  review?: ReviewQueueView;
  reviewError?: Error;
  developerProfile?: { defaultTargetLevel: string | null };
  developerProfileError?: Error;
  bootstrap?: Bootstrap;
  bootstrapError?: Error;
  drillProgress?: unknown[];
  drillProgressError?: Error;
  /** The Prep Bank catalogue and progress the plan fallback reads; unset paths fail. */
  prepBank?: { catalogue: unknown; progress: unknown[] };
} = {}) {
  serverApiJsonMock.mockImplementation(async (path: string) => {
    if (path === "/api/v1/review") {
      if (reviewError) throw reviewError;
      return review;
    }
    if (path === "/api/v1/developer-profile") {
      if (developerProfileError) throw developerProfileError;
      return developerProfile;
    }
    if (path === "/api/v1/bootstrap") {
      if (bootstrapError) throw bootstrapError;
      return bootstrap;
    }
    if (path === "/api/v1/interview-drill-progress") {
      if (drillProgressError) throw drillProgressError;
      return drillProgress;
    }
    if (prepBank && path === "/api/v1/interview-prep/dotnet-backend-engineer") return prepBank.catalogue;
    if (prepBank && path === "/api/v1/prep-bank-progress") return prepBank.progress;
    throw new Error(`unexpected ${path}`);
  });
}

function setupFailure(key: "review" | "developerProfile" | "bootstrap", error: Error) {
  if (key === "review") setupApi({ reviewError: error });
  else if (key === "developerProfile") setupApi({ developerProfileError: error });
  else setupApi({ bootstrapError: error });
}

beforeEach(() => {
  serverApiJsonMock.mockReset();
});

afterEach(cleanup);

describe("ReviewPage", () => {
  it("renders the page header, due item and practice link with the saved level", async () => {
    setupApi({ developerProfile: { defaultTargetLevel: "senior" } });

    render(await ReviewPage());

    expect(screen.getByRole("heading", { level: 1, name: "Today's review" })).toBeTruthy();
    expect(screen.getByRole("heading", { level: 2, name: "Async and concurrency" })).toBeTruthy();
    expect(
      screen
        .getByRole("link", { name: "Mock interview Async and concurrency" })
        .getAttribute("href"),
    ).toBe(
      "/interviews/new?profile=dotnet-backend-engineer&level=senior&mode=learning&competency=dotnet.async-concurrency",
    );
  });

  it("loads saved drill ratings so a learning plan item doesn't recall a drill rated today", async () => {
    setupApi({
      drillProgress: [
        {
          profileKey: "dotnet-backend-engineer",
          drillId: "dotnet-async-threadpool",
          rating: "solid",
          // Dec 21 in Manila, the queue's today.
          updatedAt: "2026-12-20T16:30:00Z",
        },
      ],
    });

    render(await ReviewPage());

    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/interview-drill-progress");
    expect(screen.queryByRole("button", { name: /Practice question/ })).toBeNull();
    expect(
      screen.getByRole("link", { name: "Study Async and concurrency" }).classList.contains("bg-primary"),
    ).toBe(true);
  });

  it("falls back to a Prep Bank question at the saved level when the plan's drill was rated today", async () => {
    setupApi({
      drillProgress: [
        {
          profileKey: "dotnet-backend-engineer",
          drillId: "dotnet-async-threadpool",
          rating: "solid",
          updatedAt: "2026-12-20T16:30:00Z",
        },
      ],
      prepBank: {
        catalogue: {
          profileKey: "dotnet-backend-engineer",
          profileVersion: 1,
          items: ["junior", "mid", "senior"].map((level) => ({
            id: `dotnet-backend-engineer:dotnet.async-concurrency:${level}:1`,
            competencyKey: "dotnet.async-concurrency",
            competencyDisplayName: "Async and concurrency",
            level,
            question: `The ${level} async question?`,
            modelAnswer: "Model answer.",
            rubricSignal: "Accuracy: names the risk.",
            source: { title: "Docs", publisher: "Microsoft Learn", url: "https://learn.microsoft.com/a" },
          })),
        },
        progress: [],
      },
    });

    render(await ReviewPage());

    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/interview-prep/dotnet-backend-engineer");
    const practice = screen.getByRole("button", { name: "Practice question Async and concurrency" });
    expect(practice.classList.contains("bg-primary")).toBe(true);
  });

  it("loads no Prep Bank data when the plan item has an eligible drill", async () => {
    setupApi();
    render(await ReviewPage());
    expect(serverApiJsonMock).not.toHaveBeenCalledWith("/api/v1/prep-bank-progress");
  });

  it("keeps the plan recall when saved drill ratings can't be loaded", async () => {
    setupApi({ drillProgressError: new Error("offline") });

    render(await ReviewPage());

    expect(screen.getByRole("button", { name: "Practice question Async and concurrency" })).toBeTruthy();
  });

  it("redirects to sign-in when the drill ratings fetch is unauthorized", async () => {
    setupApi({ drillProgressError: new UnauthorizedError() });
    await expect(ReviewPage()).rejects.toThrow("redirect:/signin?returnUrl=%2Freview");
  });

  it("renders the empty state with the next review date", async () => {
    const nextReviewAt = "2026-12-24T04:00:00Z";
    setupApi({
      review: queue({
        totalCount: 0,
        counts: { learningPlan: 0, quizMiss: 0, drill: 0, prepBank: 0, total: 0 },
        nextReviewAt,
        items: [],
      }),
    });

    render(await ReviewPage());

    expect(screen.getByRole("heading", { level: 1, name: "Today's review" })).toBeTruthy();
    expect(
      screen.getByText(`Nothing due today; next review on ${formatManilaDate(nextReviewAt)}.`),
    ).toBeTruthy();
  });

  it("redirects to sign-in when any of the three fetches is unauthorized", async () => {
    for (const key of ["review", "developerProfile", "bootstrap"] as const) {
      setupFailure(key, new UnauthorizedError());
      await expect(ReviewPage()).rejects.toThrow("redirect:/signin?returnUrl=%2Freview");
    }
  });

  it("renders the connecting shell when any of the three fetches is not ready", async () => {
    for (const key of ["review", "developerProfile", "bootstrap"] as const) {
      setupFailure(key, new NotReadyError());
      const { unmount } = render(await ReviewPage());
      expect(screen.getByText("Connecting")).toBeTruthy();
      unmount();
    }
  });

  it("treats a non-session review failure as the load-failed state", async () => {
    setupApi({ reviewError: new Error("offline") });

    render(await ReviewPage());

    expect(screen.getByText("Couldn't load today's review. Try again.")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Retry" })).toBeTruthy();
    expect(screen.getByRole("heading", { level: 1, name: "Today's review" })).toBeTruthy();
  });

  it("falls back to the Mid-level practice level when the developer profile fetch fails", async () => {
    setupApi({ developerProfileError: new Error("offline") });

    render(await ReviewPage());

    expect(
      screen
        .getByRole("link", { name: "Mock interview Async and concurrency" })
        .getAttribute("href"),
    ).toBe(
      "/interviews/new?profile=dotnet-backend-engineer&level=mid&mode=learning&competency=dotnet.async-concurrency",
    );
  });

  it("keeps Practice available when the bootstrap fetch fails", async () => {
    setupApi({ bootstrapError: new Error("offline") });

    render(await ReviewPage());

    expect(screen.getByRole("link", { name: "Mock interview Async and concurrency" })).toBeTruthy();
    expect(screen.queryByRole("link", { name: /Add Gemini API key/ })).toBeNull();
    expect(screen.queryByRole("link", { name: /Review AI consent/ })).toBeNull();
  });

  it("replaces Practice with the key settings link when AI is blocked by a missing key", async () => {
    setupApi({
      bootstrap: {
        ...defaultBootstrap,
        aiConsentState: "current",
        aiAccess: {
          ...defaultBootstrap.aiAccess,
          keyState: "missing",
          keySource: "none",
          limitedMode: true,
          aiAvailable: false,
        },
      },
    });

    render(await ReviewPage());

    const practice = screen.getByRole("link", {
      name: "Practice questions Async and concurrency",
    });
    expect(practice.getAttribute("href")).toBe(
      "/drills?view=prep-bank&profile=dotnet-backend-engineer&competency=dotnet.async-concurrency",
    );
    // The in-place drill recall for the competency leads; Practice questions is secondary.
    expect(practice.classList.contains("bg-primary")).toBe(false);
    expect(
      screen
        .getByRole("button", { name: "Practice question Async and concurrency" })
        .classList.contains("bg-primary"),
    ).toBe(true);
    const settingsLinks = screen.getAllByRole("link", { name: "Add Gemini API key" });
    expect(settingsLinks).toHaveLength(1);
    expect(settingsLinks[0].getAttribute("href")).toBe("/settings#gemini-key");
    expect(
      settingsLinks[0].compareDocumentPosition(
        screen.getByRole("list", { name: "Due review items" }),
      ) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(screen.queryByRole("link", { name: /Add Gemini API key for/ })).toBeNull();
    expect(screen.getByRole("link", { name: "Study Async and concurrency" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Mark reviewed Async and concurrency" })).toBeTruthy();
  });

  it("replaces Practice with the consent settings link when AI is blocked by consent", async () => {
    setupApi({
      bootstrap: {
        ...defaultBootstrap,
        aiConsentState: "withdrawn",
        aiAccess: {
          ...defaultBootstrap.aiAccess,
          aiAvailable: false,
        },
      },
    });

    render(await ReviewPage());

    expect(
      screen
        .getByRole("link", { name: "Practice questions Async and concurrency" })
        .getAttribute("href"),
    ).toBe(
      "/drills?view=prep-bank&profile=dotnet-backend-engineer&competency=dotnet.async-concurrency",
    );
    const consentLinks = screen.getAllByRole("link", { name: "Review AI consent" });
    expect(consentLinks).toHaveLength(1);
    expect(consentLinks[0].getAttribute("href")).toBe("/settings#privacy");
    expect(screen.queryByRole("link", { name: /Review AI consent for/ })).toBeNull();
  });
});
