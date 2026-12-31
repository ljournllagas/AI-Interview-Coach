// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { ApiError, NotReadyError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import { leaderboardMe } from "@/lib/leaderboards/test-data";

import { hasUnsavedChanges } from "@/lib/use-unsaved-changes";

import SettingsPage from "@/app/(app)/settings/page";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/settings" }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
  useRouter: () => ({ push: vi.fn(), refresh: vi.fn() }),
}));

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn() }));

vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn() }));

const serverApiJsonMock = vi.mocked(serverApiJson);
const apiFetchMock = vi.mocked(apiFetch);
const invalidateBootstrapMock = vi.mocked(invalidateBootstrap);

const settingsView = {
  theme: "system" as const,
  monthlyBudgetPhp: 1000,
  defaultDurationMinutes: 30,
  aiConsent: {
    state: "never" as const,
    acceptedVersion: null,
    acceptedAt: null,
    withdrawnAt: null,
    currentVersion: "1",
  },
  voiceConsent: {
    state: "current" as const,
    acceptedVersion: "2026-12-13",
    acceptedAt: "2026-12-13T00:00:00Z",
    withdrawnAt: null,
    currentVersion: "2026-12-13",
  },
};

const keyMetadata = {
  state: "missing" as const,
  source: "none" as const,
  maskedKey: null,
  tier: null,
  verifiedAt: null,
  tierObservedAt: null,
  invalidatedAt: null,
  revokedAt: null,
  appManagedKeyEnabled: null,
};

const onboardingView = {
  completedAt: "2026-12-19T00:00:00Z",
  currentStep: null,
  steps: {
    profile: { complete: true },
    careerProfiles: {
      complete: true,
      selectedProfileKeys: ["ai-engineer"],
      primaryProfileKey: "ai-engineer",
    },
    geminiKey: { complete: true, state: "missing", source: "none", limitedModeAcknowledged: true },
    consent: { complete: true, state: "current", currentVersion: "2026-12-24-leaderboards" },
  },
};

function mockSettings(bootstrapOverride: Record<string, unknown> | null = null) {
  serverApiJsonMock.mockImplementation(async (path: string) => {
    switch (path) {
      case "/api/v1/leaderboard/me":
        return leaderboardMe({ noticeSeen: true }) as never;
      case "/api/v1/settings":
        return settingsView as never;
      case "/api/v1/developer-profile":
        return {
          displayName: "Ada",
          currentRole: "Engineer",
          yearsExperience: 4.5,
          defaultTargetLevel: "senior",
        } as never;
      case "/auth/me":
        return { email: "ada@example.com" } as never;
      case "/api/v1/career-profiles":
        return [
          { key: "ai-engineer", displayName: "AI Engineer", description: "AI profile." },
        ] as never;
      case "/api/v1/bootstrap":
        return (bootstrapOverride ?? {
          budget: { capPhp: 1000, spentPhp: 0, reservedPhp: 0, remainingPhp: 1000, warning: false },
        }) as never;
      case "/api/v1/career-profile-selections":
        return {
          profiles: [
            {
              profileKey: "ai-engineer",
              displayName: "AI Engineer",
              description: "AI profile.",
              isPrimary: true,
              selectedAt: "2026-12-19T00:00:00Z",
            },
          ],
        } as never;
      case "/api/v1/settings/gemini-key":
        return keyMetadata as never;
      case "/api/v1/onboarding":
        return onboardingView as never;
      default:
        throw new Error(`unexpected path: ${path}`);
    }
  });
}

function budgetForm() {
  return screen.getByLabelText("Monthly AI budget").closest("form")!;
}

beforeEach(() => {
  serverApiJsonMock.mockReset();
  apiFetchMock.mockReset();
  invalidateBootstrapMock.mockReset();
  sessionStorage.clear();
});

afterEach(cleanup);

describe("SettingsPage", () => {
  it("renders_connecting_shell_when_not_ready", async () => {
    serverApiJsonMock.mockRejectedValue(new NotReadyError());

    render(await SettingsPage());

    expect(screen.getByText("Connecting")).toBeTruthy();
  });

  it("settings_page_renders_form_when_career_profiles_fail", async () => {
    mockSettings();
    serverApiJsonMock.mockImplementation(async (path: string) => {
      switch (path) {
        case "/api/v1/settings":
          return settingsView as never;
        case "/api/v1/developer-profile":
          return {
            displayName: "Ada",
            currentRole: "Engineer",
            yearsExperience: 4.5,
            defaultTargetLevel: "senior",
          } as never;
        case "/auth/me":
          return { email: "ada@example.com" } as never;
        case "/api/v1/career-profiles":
          throw new ApiError(500, "x");
        case "/api/v1/bootstrap":
          return { budget: { capPhp: 1000, spentPhp: 0, reservedPhp: 0, remainingPhp: 1000, warning: false } } as never;
        case "/api/v1/career-profile-selections":
          return {
            profiles: [
              {
                profileKey: "ai-engineer",
                displayName: "AI Engineer",
                description: "AI profile.",
                isPrimary: true,
                selectedAt: "2026-12-19T00:00:00Z",
              },
            ],
          } as never;
        case "/api/v1/settings/gemini-key":
          return keyMetadata as never;
        case "/api/v1/onboarding":
          return onboardingView as never;
        default:
          throw new Error(`unexpected path: ${path}`);
      }
    });

    render(await SettingsPage());

    expect(screen.getByText("AI Engineer")).toBeTruthy();
    expect(screen.getAllByRole("button", { name: /Save/ }).length).toBeGreaterThan(0);
  });

  it("renders_budget_and_duration_and_keeps_the_privacy_card", async () => {
    mockSettings();

    render(await SettingsPage());

    expect(
      screen.getByText("Manage your profile, Career Profiles, Gemini API key, appearance, AI budget, privacy and account."),
    ).toBeTruthy();
    expect((screen.getByLabelText("Monthly AI budget") as HTMLInputElement).value).toBe("1000");
    expect((screen.getByLabelText("Default interview duration") as HTMLSelectElement).value).toBe(
      "30",
    );
    expect(screen.getByText("Privacy & AI")).toBeTruthy();
  });

  it("links to the guided setup edit flow from the Developer Profile card", async () => {
    mockSettings();

    render(await SettingsPage());

    const link = screen.getByRole("link", { name: "Re-run guided setup" });
    expect(link.getAttribute("href")).toBe("/onboarding?mode=edit");
    expect(link.className).toContain("h-11");
  });

  it("renders_voice_consent_row_and_withdraw_posts", async () => {
    mockSettings();
    apiFetchMock.mockResolvedValue(undefined as never);

    render(await SettingsPage());

    expect(screen.getByText("Voice consent")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Withdraw voice consent" }));

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith(
        "/api/v1/settings/voice-consent",
        expect.objectContaining({ method: "DELETE" }),
      ),
    );
  });

  it("saves_the_budget_alone_and_refreshes_bootstrap", async () => {
    mockSettings();
    apiFetchMock.mockResolvedValue({ ...settingsView, monthlyBudgetPhp: 800 });

    render(await SettingsPage());

    const form = budgetForm();
    fireEvent.change(screen.getByLabelText("Monthly AI budget"), { target: { value: "800" } });
    fireEvent.click(within(form).getByRole("button", { name: "Save budget" }));

    await waitFor(() => expect(within(form).getByText("Saved")).toBeTruthy());
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/settings",
      expect.objectContaining({
        method: "PUT",
        body: JSON.stringify({ monthlyBudgetPhp: 800 }),
      }),
    );
    expect(invalidateBootstrapMock).toHaveBeenCalled();
  });

  it("saves_the_duration_alone", async () => {
    mockSettings();
    apiFetchMock.mockResolvedValue({ ...settingsView, defaultDurationMinutes: 60 });

    render(await SettingsPage());

    const form = budgetForm();
    fireEvent.change(screen.getByLabelText("Default interview duration"), {
      target: { value: "60" },
    });
    fireEvent.click(within(form).getByRole("button", { name: "Save budget" }));

    await waitFor(() => expect(within(form).getByText("Saved")).toBeTruthy());
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/settings",
      expect.objectContaining({
        method: "PUT",
        body: JSON.stringify({ defaultDurationMinutes: 60 }),
      }),
    );
  });

  it("reverting_a_saved_value_sends_it_again_instead_of_an_empty_body", async () => {
    mockSettings();
    apiFetchMock
      .mockResolvedValueOnce({ ...settingsView, monthlyBudgetPhp: 800 })
      .mockResolvedValueOnce({ ...settingsView, monthlyBudgetPhp: 1000 });

    render(await SettingsPage());

    const form = budgetForm();
    const input = screen.getByLabelText("Monthly AI budget");
    fireEvent.change(input, { target: { value: "800" } });
    fireEvent.click(within(form).getByRole("button", { name: "Save budget" }));
    await waitFor(() => expect(within(form).getByText("Saved")).toBeTruthy());

    fireEvent.change(input, { target: { value: "1000" } });
    fireEvent.click(within(form).getByRole("button", { name: "Save budget" }));

    await waitFor(() => expect(apiFetchMock).toHaveBeenCalledTimes(2));
    expect(apiFetchMock).toHaveBeenLastCalledWith(
      "/api/v1/settings",
      expect.objectContaining({ body: JSON.stringify({ monthlyBudgetPhp: 1000 }) }),
    );
  });

  it("shows_a_server_budget_error_and_clears_it_on_edit", async () => {
    mockSettings();
    apiFetchMock.mockRejectedValue(
      new ApiError(400, "One or more validation errors occurred.", undefined, {
        monthlyBudgetPhp: ["Choose a budget between 500 and 1,000."],
      }),
    );

    render(await SettingsPage());

    const form = budgetForm();
    const input = screen.getByLabelText("Monthly AI budget") as HTMLInputElement;
    fireEvent.change(input, { target: { value: "800" } });
    fireEvent.click(within(form).getByRole("button", { name: "Save budget" }));

    await waitFor(() =>
      expect(within(form).getByRole("alert").textContent).toContain(
        "Choose a budget between 500 and 1,000.",
      ),
    );
    expect(input.getAttribute("aria-invalid")).toBe("true");

    fireEvent.change(input, { target: { value: "900" } });
    expect(within(form).queryByRole("alert")).toBeNull();
  });

  it("rejects_an_empty_budget_without_calling_the_api", async () => {
    mockSettings();

    render(await SettingsPage());

    const form = budgetForm();
    fireEvent.change(screen.getByLabelText("Monthly AI budget"), { target: { value: "" } });
    fireEvent.click(within(form).getByRole("button", { name: "Save budget" }));

    expect(await within(form).findByText("Choose a budget between 500 and 1,000.")).toBeTruthy();
    expect(apiFetchMock).not.toHaveBeenCalled();
  });

  it("keeps_limited_mode_visible_and_annotates_the_budget_card", async () => {
    mockSettings();
    serverApiJsonMock.mockImplementation(async (path: string) => {
      switch (path) {
        case "/api/v1/settings":
          return settingsView as never;
        case "/api/v1/developer-profile":
          return {
            displayName: "Ada",
            currentRole: "Engineer",
            yearsExperience: 4.5,
            defaultTargetLevel: "senior",
          } as never;
        case "/auth/me":
          return { email: "ada@example.com" } as never;
        case "/api/v1/career-profiles":
          return [{ key: "ai-engineer", displayName: "AI Engineer", description: "AI profile." }] as never;
        case "/api/v1/bootstrap":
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
            budget: { capPhp: 1000, spentPhp: 0, reservedPhp: 0, remainingPhp: 1000, warning: false },
          } as never;
        case "/api/v1/career-profile-selections":
          return {
            profiles: [
              {
                profileKey: "ai-engineer",
                displayName: "AI Engineer",
                description: "AI profile.",
                isPrimary: true,
                selectedAt: "2026-12-19T00:00:00Z",
              },
            ],
          } as never;
        case "/api/v1/settings/gemini-key":
          return keyMetadata as never;
        case "/api/v1/onboarding":
          return onboardingView as never;
        default:
          throw new Error(`unexpected path: ${path}`);
      }
    });

    const { container } = render(await SettingsPage());

    expect(screen.getByRole("status").textContent).toContain("Limited mode");
    const banner = screen.getByRole("status");
    expect(banner.className).toContain("flex-col");
    expect(banner.className).toContain("sm:flex-row");
    expect(
      screen.getByText(
        /AI interviews and generation are off\. Study workspaces, Career Profiles, available Coding Lab challenges and key-free Interview Drills stay available\./,
      ),
    ).toBeTruthy();
    const keyLink = within(banner).getByRole("link", { name: "Add Gemini API key" });
    expect(keyLink.getAttribute("href")).toBe("/settings#gemini-key");
    expect(keyLink.className).toContain("text-primary-hover");
    expect(keyLink.className.split(/\s+/)).not.toContain("text-primary");
    expect(
      screen.getByText("Used for AI interviews and study generation once you add a Gemini API key."),
    ).toBeTruthy();
    expect(screen.getByText(/AI features are off, so this budget is not being used/)).toBeTruthy();
    expect(screen.queryByText(/used this month/)).toBeNull();

    const keyCard = document.getElementById("gemini-key");
    expect(keyCard?.getAttribute("tabindex")).toBe("-1");
    expect(keyCard?.getAttribute("aria-labelledby")).toBe("gemini-key-heading");

    const grid = container.querySelector("div.grid.gap-6");
    expect(grid?.className).toContain("grid-cols-[minmax(0,1fr)]");
    expect(grid?.className).toContain("lg:grid-cols-[12rem_minmax(0,1fr)]");
  });

  it("names AI consent in inactive budget copy when only consent blocks AI", async () => {
    mockSettings({
      aiConsentState: "outdated",
      aiAccess: {
        keyState: "active",
        keySource: "personal",
        maskedKey: "••••••••1234",
        tier: "paid",
        limitedMode: false,
        aiAvailable: false,
      },
      budget: { capPhp: 1000, spentPhp: 0, reservedPhp: 0, remainingPhp: 1000, warning: false },
    });

    render(await SettingsPage());

    expect(
      screen.getByText("Used for AI interviews and study generation once you review AI consent."),
    ).toBeTruthy();
    expect(
      screen.queryByText("Used for AI interviews and study generation once you add a Gemini API key."),
    ).toBeNull();
    const budgetNotice = screen.getByText(/AI features are off, so this budget is not being used/);
    expect(budgetNotice.textContent).toContain("saved for when you review AI consent");
    expect(budgetNotice.textContent).not.toMatch(/Gemini API key/);
  });

  it("deletes_all_data_only_after_typing_DELETE_and_reloads_the_app", async () => {
    mockSettings();
    apiFetchMock.mockImplementation((async (path: string) =>
      path === "/api/v1/certificates"
        ? { enabled: false, certificates: [], track: null, closedByDataDeletion: [] }
        : undefined) as typeof apiFetch);
    const assign = vi.fn();
    Object.defineProperty(window, "location", {
      value: { pathname: "/settings", search: "", assign },
      writable: true,
      configurable: true,
    });

    render(await SettingsPage());

    fireEvent.click(screen.getByRole("button", { name: "Delete all data" }));
    const dialog = await screen.findByRole("dialog");
    await act(async () => {}); // the certificate check
    expect(
      within(dialog).getByText(
        /deletes every interview and its transcript and report, every job description, resume, Prep Brief, Practice Drill, Coding Lab attempt and certificate/,
      ),
    ).toBeTruthy();
    expect(
      within(dialog).getByText(/Backups age out within 30 days/),
    ).toBeTruthy();
    expect(
      within(dialog).getByLabelText("Type DELETE to confirm").getAttribute("aria-describedby"),
    ).toBe("delete-all-consequence");

    fireEvent.change(within(dialog).getByLabelText("Type DELETE to confirm"), {
      target: { value: "delete" },
    });
    fireEvent.click(within(dialog).getByRole("button", { name: "Delete all data" }));
    expect(apiFetchMock).not.toHaveBeenCalledWith("/api/v1/data", expect.anything());

    fireEvent.change(within(dialog).getByLabelText("Type DELETE to confirm"), {
      target: { value: "DELETE" },
    });
    fireEvent.click(within(dialog).getByRole("button", { name: "Delete all data" }));

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith(
        "/api/v1/data",
        expect.objectContaining({ method: "DELETE", body: JSON.stringify({ confirm: "DELETE" }) }),
      ),
    );
    expect(invalidateBootstrapMock).toHaveBeenCalled();
    expect(assign).toHaveBeenCalledWith("/");
  });

  it("shows the Leaderboards section", async () => {
    mockSettings();

    render(await SettingsPage());

    expect(document.getElementById("leaderboards")).not.toBeNull();
    expect(screen.getByRole("switch", { name: "Show me on leaderboards" })).toBeTruthy();
    expect(screen.getByRole("link", { name: "Leaderboards" })).toBeTruthy();
  });

  it("keeps the rest of the page when the leaderboard settings fail", async () => {
    mockSettings();
    const base = serverApiJsonMock.getMockImplementation()!;
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/leaderboard/me") throw new ApiError(500, "x");
      return base(path);
    });

    render(await SettingsPage());

    expect(screen.getByText("Leaderboard settings could not load.")).toBeTruthy();
    expect(screen.getByText("Privacy & AI")).toBeTruthy();
  });

  it("marks_a_profile_edit_as_unsaved_for_in_app_navigation", async () => {
    mockSettings();

    render(await SettingsPage());
    expect(hasUnsavedChanges()).toBe(false);

    fireEvent.change(screen.getByLabelText("Display name"), {
      target: { value: "Grace" },
    });

    expect(hasUnsavedChanges()).toBe(true);
  });
});
