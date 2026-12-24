// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import { leaderboardMe } from "@/lib/leaderboards/test-data";

import OnboardingPage from "./page";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/onboarding" }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
  useRouter: () => ({ refresh: vi.fn(), push: vi.fn() }),
}));

vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn() }));

const serverApiJsonMock = vi.mocked(serverApiJson);

function onboarding(currentStep: string | null, completedAt: string | null = null) {
  return {
    completedAt,
    currentStep,
    steps: {
      profile: { complete: currentStep !== "profile" },
      careerProfiles: {
        complete: currentStep !== "profile" && currentStep !== "career-profiles",
        selectedProfileKeys: currentStep === "career-profiles" || currentStep === "profile" ? [] : ["dotnet-backend-engineer"],
        primaryProfileKey: currentStep === "career-profiles" || currentStep === "profile" ? null : "dotnet-backend-engineer",
      },
      geminiKey: { complete: currentStep === "consent" || currentStep === null, state: "missing", source: "none", limitedModeAcknowledged: false },
      consent: { complete: currentStep === null, state: currentStep === null ? "current" : "never", currentVersion: "2026-12-24-leaderboards" },
    },
  };
}

function mockPage(
  onboardingView: ReturnType<typeof onboarding>,
  leaderboard: () => unknown = () => leaderboardMe(),
) {
  serverApiJsonMock.mockImplementation(async (path: string) => {
    switch (path) {
      case "/api/v1/leaderboard/me":
        return leaderboard() as never;
      case "/api/v1/onboarding":
        return onboardingView as never;
      case "/api/v1/developer-profile":
        return { displayName: null, currentRole: null, yearsExperience: null, defaultTargetLevel: null } as never;
      case "/api/v1/career-profile-selections":
        return { profiles: [] } as never;
      case "/api/v1/career-profiles":
        return [] as never;
      case "/api/v1/settings/gemini-key":
        return { state: "missing", source: "none", maskedKey: null, tier: null, verifiedAt: null, tierObservedAt: null, invalidatedAt: null, revokedAt: null, appManagedKeyEnabled: null } as never;
      default:
        throw new Error(`unexpected path: ${path}`);
    }
  });
}

beforeEach(() => {
  serverApiJsonMock.mockReset();
});

afterEach(cleanup);

describe("OnboardingPage", () => {
  it("canonicalizes a deep link to the current unfinished step and preserves returnUrl", async () => {
    mockPage(onboarding("profile"));

    await expect(
      OnboardingPage({ searchParams: Promise.resolve({ step: "consent", returnUrl: "/interviews/1" }) }),
    ).rejects.toThrow("redirect:/onboarding?step=profile&returnUrl=%2Finterviews%2F1");
  });

  it("redirects a completed account to the app unless editing", async () => {
    mockPage(onboarding(null, "2026-12-19T00:00:00Z"));

    await expect(
      OnboardingPage({ searchParams: Promise.resolve({}) }),
    ).rejects.toThrow("redirect:/");
  });

  it("renders edit mode for a completed account", async () => {
    mockPage(onboarding(null, "2026-12-19T00:00:00Z"));

    render(await OnboardingPage({ searchParams: Promise.resolve({ mode: "edit" }) }));

    expect(screen.getByRole("heading", { name: "Edit your setup" })).toBeTruthy();
  });

  it("renders the current step form", async () => {
    mockPage(onboarding("profile"));

    render(await OnboardingPage({ searchParams: Promise.resolve({ step: "profile" }) }));

    expect(screen.getByRole("heading", { name: "Profile basics" })).toBeTruthy();
  });

  it("redirects unauthenticated visitors to signin and renders connecting when not ready", async () => {
    serverApiJsonMock.mockRejectedValue(new UnauthorizedError());
    await expect(OnboardingPage({ searchParams: Promise.resolve({}) })).rejects.toThrow(
      "redirect:/signin?returnUrl=%2Fonboarding",
    );

    serverApiJsonMock.mockReset();
    serverApiJsonMock.mockRejectedValue(new NotReadyError());
    render(await OnboardingPage({ searchParams: Promise.resolve({}) }));
    expect(screen.getByText("Connecting")).toBeTruthy();
  });
  const consentPage = () => OnboardingPage({ searchParams: Promise.resolve({ step: "consent" }) });

  it("shows the leaderboard notice on the Privacy step", async () => {
    mockPage(onboarding("consent"));

    render(await consentPage());

    expect(screen.getByRole("switch", { name: "Show me on leaderboards" })).toBeTruthy();
  });

  it.each([403, 404])("leaves out the leaderboard notice when the API answers %i", async (status) => {
    mockPage(onboarding("consent"), () => {
      throw new ApiError(status, "No leaderboard route.");
    });

    render(await consentPage());

    expect(screen.queryByRole("switch", { name: "Show me on leaderboards" })).toBeNull();
    expect(screen.getByRole("button", { name: "Accept and finish" })).toBeTruthy();
  });

  it("does not hide another leaderboard error", async () => {
    mockPage(onboarding("consent"), () => {
      throw new ApiError(500, "Broken.");
    });

    await expect(consentPage()).rejects.toThrow("Broken.");
  });
});
