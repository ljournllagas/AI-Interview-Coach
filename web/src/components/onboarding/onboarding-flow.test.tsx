// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type { GeminiKeyMetadata, OnboardingStep, OnboardingView } from "@/lib/onboarding/types";

import { OnboardingFlow } from "./onboarding-flow";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);
const invalidateBootstrapMock = vi.mocked(invalidateBootstrap);

const profile = { displayName: null, currentRole: null, yearsExperience: null, defaultTargetLevel: null };
const careerProfiles = [
  { key: "dotnet-backend-engineer", displayName: ".NET Backend Engineer", description: "Backend" },
  { key: "ai-engineer", displayName: "AI Engineer", description: "AI systems" },
];
const missingKey: GeminiKeyMetadata = {
  state: "missing",
  source: "none",
  maskedKey: null,
  tier: null,
  verifiedAt: null,
  tierObservedAt: null,
  invalidatedAt: null,
  revokedAt: null,
  appManagedKeyEnabled: null,
};

function onboardingView(
  currentStep: OnboardingStep | null,
  overrides: Partial<OnboardingView["steps"]> = {},
  completedAt: string | null = null,
): OnboardingView {
  return {
    completedAt,
    currentStep,
    steps: {
      profile: { complete: currentStep !== "profile" },
      careerProfiles: {
        complete: currentStep === "gemini-key" || currentStep === "consent" || currentStep === null,
        selectedProfileKeys:
          currentStep === "gemini-key" || currentStep === "consent" || currentStep === null
            ? ["dotnet-backend-engineer", "ai-engineer"]
            : [],
        primaryProfileKey:
          currentStep === "gemini-key" || currentStep === "consent" || currentStep === null
            ? "ai-engineer"
            : null,
      },
      geminiKey: {
        complete: currentStep === "consent" || currentStep === null,
        state: "missing",
        source: "none",
        limitedModeAcknowledged: currentStep === "consent" || currentStep === null,
      },
      consent: {
        complete: currentStep === null,
        state: currentStep === null ? "current" : "never",
        currentVersion: "2026-12-19-user-keys",
      },
      ...overrides,
    },
  };
}

const assign = vi.fn();

beforeEach(() => {
  apiFetchMock.mockReset();
  invalidateBootstrapMock.mockReset();
  assign.mockReset();
  Object.defineProperty(window, "location", {
    value: { pathname: "/onboarding", search: "", assign },
    writable: true,
    configurable: true,
  });
});

afterEach(cleanup);

describe("OnboardingFlow", () => {
  it("walks profile -> career profiles -> key limited mode -> consent and navigates to returnUrl", async () => {
    const getQueue = [
      onboardingView("career-profiles"),
      onboardingView("gemini-key"),
      onboardingView("consent"),
      onboardingView(null, {}, "2026-12-19T00:00:00Z"),
    ];
    apiFetchMock.mockImplementation(async (path, init) => {
      const method = init?.method ?? "GET";
      if (path === "/api/v1/onboarding" && method === "GET") return getQueue.shift()!;
      if (path === "/api/v1/developer-profile" && method === "PUT") return profile as never;
      if (path === "/api/v1/career-profile-selections" && method === "PUT") return { profiles: [] } as never;
      if (path === "/api/v1/onboarding/limited-mode" && method === "POST") {
        return onboardingView("consent") as never;
      }
      if (path === "/api/v1/settings/consent" && method === "POST") return undefined as never;
      throw new Error(`unexpected ${method} ${path}`);
    });

    render(
      <OnboardingFlow
        initialOnboarding={onboardingView("profile")}
        initialStep="profile"
        editMode={false}
        returnUrl="/interviews/1"
        profile={profile}
        selections={[]}
        careerProfiles={careerProfiles}
        keyMetadata={missingKey}
      />,
    );

    const saveProfile = screen.getByRole("button", { name: "Save and continue" }) as HTMLButtonElement;
    expect(saveProfile.disabled).toBe(true);
    fireEvent.change(screen.getByLabelText("Display name"), { target: { value: "Ada" } });
    fireEvent.change(screen.getByLabelText("Current role"), { target: { value: "Engineer" } });
    fireEvent.click(screen.getByRole("button", { name: "Save and continue" }));

    await screen.findByRole("heading", { name: "Choose your Career Profiles" });
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/developer-profile",
      expect.objectContaining({
        method: "PUT",
        body: JSON.stringify({
          displayName: "Ada",
          currentRole: "Engineer",
          yearsExperience: null,
          defaultTargetLevel: null,
        }),
      }),
    );

    fireEvent.click(screen.getByRole("checkbox", { name: /\.NET Backend Engineer/ }));
    fireEvent.click(screen.getByRole("checkbox", { name: /AI Engineer/ }));
    const aiItem = screen.getByText("AI Engineer").closest("li")!;
    fireEvent.click(within(aiItem).getByRole("radio", { name: "Primary profile" }));
    fireEvent.click(screen.getByRole("button", { name: "Save and continue" }));

    await screen.findByRole("heading", { name: "Your Gemini API key" });
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/career-profile-selections",
      expect.objectContaining({
        method: "PUT",
        body: JSON.stringify({
          profileKeys: ["dotnet-backend-engineer", "ai-engineer"],
          primaryProfileKey: "ai-engineer",
        }),
      }),
    );

    const limitedButton = screen.getByRole("button", { name: "Continue in limited mode" }) as HTMLButtonElement;
    expect(limitedButton.disabled).toBe(true);
    fireEvent.click(screen.getByLabelText("Continue without AI features (limited mode)"));
    fireEvent.click(screen.getByRole("button", { name: "Continue in limited mode" }));

    await screen.findByRole("heading", { name: "AI Consent" });
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/onboarding/limited-mode",
      expect.objectContaining({ method: "POST", body: JSON.stringify({ acknowledge: true }) }),
    );

    fireEvent.click(screen.getByRole("button", { name: "Accept and finish" }));
    await waitFor(() => expect(assign).toHaveBeenCalledWith("/interviews/1"));
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/settings/consent",
      expect.objectContaining({
        method: "POST",
        body: JSON.stringify({ version: "2026-12-19-user-keys" }),
      }),
    );
    expect(invalidateBootstrapMock).toHaveBeenCalled();
  });

  it("shows an invalid key error, tier disclosure and keeps the owner app-managed note", async () => {
    const ownerMetadata: GeminiKeyMetadata = {
      ...missingKey,
      state: "active",
      source: "app_managed",
      tier: "unknown",
      appManagedKeyEnabled: true,
    };
    apiFetchMock.mockRejectedValue(
      new ApiError(422, "Google rejected this Gemini API key.", "GEMINI_KEY_INVALID"),
    );

    render(
      <OnboardingFlow
        initialOnboarding={onboardingView("gemini-key")}
        initialStep="gemini-key"
        editMode={false}
        returnUrl="/"
        profile={profile}
        selections={[{ profileKey: "ai-engineer", displayName: "AI Engineer", description: "AI", isPrimary: true, selectedAt: "2026-12-19T00:00:00Z" }]}
        careerProfiles={careerProfiles}
        keyMetadata={ownerMetadata}
      />,
    );

    expect(screen.getByText(/owner account uses the app-managed Gemini key/)).toBeTruthy();
    expect(screen.getByText(/couldn't confirm this key's Gemini billing tier/)).toBeTruthy();
    fireEvent.change(screen.getByLabelText("Gemini API key"), { target: { value: "AIza-test" } });
    fireEvent.click(screen.getByRole("button", { name: "Add & verify key" }));

    expect(await screen.findByRole("alert")).toBeTruthy();
    expect(screen.getByRole("alert").textContent).toContain("Google rejected this Gemini API key.");
  });
});
