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
  consentVersion: "2026-12-22-grounded-explainer",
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
}: {
  review?: ReviewQueueView;
  reviewError?: Error;
  developerProfile?: { defaultTargetLevel: string | null };
  developerProfileError?: Error;
  bootstrap?: Bootstrap;
  bootstrapError?: Error;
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
        .getByRole("link", { name: "Practice Async and concurrency" })
        .getAttribute("href"),
    ).toBe(
      "/interviews/new?profile=dotnet-backend-engineer&level=senior&mode=learning&competency=dotnet.async-concurrency",
    );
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
        .getByRole("link", { name: "Practice Async and concurrency" })
        .getAttribute("href"),
    ).toBe(
      "/interviews/new?profile=dotnet-backend-engineer&level=mid&mode=learning&competency=dotnet.async-concurrency",
    );
  });

  it("keeps Practice available when the bootstrap fetch fails", async () => {
    setupApi({ bootstrapError: new Error("offline") });

    render(await ReviewPage());

    expect(screen.getByRole("link", { name: "Practice Async and concurrency" })).toBeTruthy();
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

    expect(screen.queryByRole("link", { name: /^Practice/ })).toBeNull();
    expect(
      screen
        .getByRole("link", { name: "Add Gemini API key for Async and concurrency" })
        .getAttribute("href"),
    ).toBe("/settings#gemini-key");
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

    expect(screen.queryByRole("link", { name: /^Practice/ })).toBeNull();
    expect(
      screen
        .getByRole("link", { name: "Review AI consent for Async and concurrency" })
        .getAttribute("href"),
    ).toBe("/settings#privacy");
  });
});
