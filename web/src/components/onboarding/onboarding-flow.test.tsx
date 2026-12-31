// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import { leaderboardMe } from "@/lib/leaderboards/test-data";
import type { LeaderboardMe } from "@/lib/leaderboards/types";
import type { GeminiKeyMetadata, OnboardingStep, OnboardingView } from "@/lib/onboarding/types";

import { OnboardingFlow } from "./onboarding-flow";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);
const invalidateBootstrapMock = vi.mocked(invalidateBootstrap);

const profile: {
  displayName: string | null;
  currentRole: string | null;
  yearsExperience: number | null;
  defaultTargetLevel: string | null;
} = { displayName: null, currentRole: null, yearsExperience: null, defaultTargetLevel: null };
const careerProfiles = [
  { key: "dotnet-backend-engineer", displayName: ".NET Backend Engineer", description: "Backend" },
  { key: "ai-engineer", displayName: "AI Engineer", description: "AI systems" },
];
const allCareerProfiles = [
  ...careerProfiles,
  { key: "ml-platform-engineer", displayName: "ML Platform Engineer", description: "MLOps" },
  { key: "engineering-manager", displayName: "Engineering Manager", description: "Leads teams" },
  { key: "data-engineer", displayName: "Data Engineer", description: "Pipelines" },
  { key: "cloud-solutions-architect", displayName: "Cloud Solutions Architect", description: "Cloud design" },
  { key: "platform-sre-engineer", displayName: "Platform / SRE Engineer", description: "Reliability" },
  { key: "security-engineer", displayName: "Security Engineer", description: "AppSec" },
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
        currentVersion: "2026-12-24-leaderboards",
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

function renderFlow(
  view: OnboardingView,
  options: {
    initialStep?: OnboardingStep;
    editMode?: boolean;
    profile?: typeof profile;
    selections?: {
      profileKey: string;
      displayName: string;
      description: string;
      isPrimary: boolean;
      selectedAt: string;
    }[];
    careerProfiles?: typeof careerProfiles;
    keyMetadata?: GeminiKeyMetadata;
    leaderboard?: LeaderboardMe | null;
  } = {},
) {
  return render(
    <OnboardingFlow
      initialOnboarding={view}
      initialStep={options.initialStep ?? view.currentStep ?? "profile"}
      editMode={options.editMode ?? false}
      returnUrl="/interviews/1"
      profile={options.profile ?? profile}
      selections={options.selections ?? []}
      careerProfiles={options.careerProfiles ?? careerProfiles}
      keyMetadata={options.keyMetadata ?? missingKey}
      leaderboard={options.leaderboard ?? null}
    />,
  );
}

describe("OnboardingFlow", () => {
  it.each([
    ["R28 a missing key", missingKey, false, "/sample-report?from=key&step=onboarding"],
    ["R37 a missing key in edit mode", missingKey, true, "/sample-report?from=key"],
    ["R28 an active key", { ...missingKey, state: "active" as const, source: "personal" as const }, false, "/sample-report"],
  ])("opens the sample report in a new tab for %s", (_, keyMetadata, editMode, href) => {
    renderFlow(onboardingView("gemini-key"), { keyMetadata, editMode });

    const link = screen.getByRole("link", { name: "See a sample report" });
    expect(link.getAttribute("href")).toBe(href);
    expect(link.getAttribute("target")).toBe("_blank");
  });

  it("R14: offers the ready check in a new tab on the career profile step", () => {
    renderFlow(onboardingView("career-profiles"));

    const link = screen.getByRole("link", {
      name: "New to programming? Try five short questions first. (opens in a new tab)",
    });
    expect(link.getAttribute("href")).toBe("/ready");
    expect(link.getAttribute("target")).toBe("_blank");
  });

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

    renderFlow(onboardingView("profile"));

    expect(screen.getByText(/Step 1 of 4/)).toBeTruthy();
    // First load leaves focus where the browser put it.
    expect(document.activeElement).toBe(document.body);
    const saveProfile = screen.getByRole("button", { name: "Save and continue" }) as HTMLButtonElement;
    expect(saveProfile.disabled).toBe(true);
    fireEvent.change(screen.getByLabelText("Display name"), { target: { value: "Ada" } });
    fireEvent.change(screen.getByLabelText("Current role"), { target: { value: "Engineer" } });
    fireEvent.click(screen.getByRole("button", { name: "Save and continue" }));

    await screen.findByRole("heading", { name: "Choose your Career Profiles" });
    await waitFor(() =>
      expect(document.activeElement).toBe(screen.getByRole("heading", { name: "Choose your Career Profiles" })),
    );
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
    const primaryGroup = screen.getByRole("group", { name: "Primary profile" });
    expect(
      (within(primaryGroup).getByRole("radio", {
        name: "Primary profile: .NET Backend Engineer",
      }) as HTMLInputElement).checked,
    ).toBe(true);
    fireEvent.click(
      within(primaryGroup).getByRole("radio", { name: "Primary profile: AI Engineer" }),
    );
    fireEvent.click(screen.getByRole("button", { name: "Save and continue" }));

    await screen.findByRole("heading", { name: "Your Gemini API key" });
    await waitFor(() =>
      expect(document.activeElement).toBe(screen.getByRole("heading", { name: "Your Gemini API key" })),
    );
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

    expect(screen.queryByLabelText(/Continue without AI features/)).toBeNull();
    const addKeyButton = screen.getByRole("button", { name: "Add & verify key" }) as HTMLButtonElement;
    expect(addKeyButton.disabled).toBe(true);

    fireEvent.click(screen.getByRole("radio", { name: /Continue in limited mode/ }));
    const limitedButton = screen.getByRole("button", { name: "Continue in limited mode" }) as HTMLButtonElement;
    expect(limitedButton.disabled).toBe(false);
    expect(screen.queryByRole("button", { name: "Add & verify key" })).toBeNull();
    fireEvent.click(limitedButton);

    await screen.findByRole("heading", { name: "What is sent to Gemini and what stays private" });
    await waitFor(() =>
      expect(document.activeElement).toBe(screen.getByRole("heading", { name: "What is sent to Gemini and what stays private" })),
    );
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/onboarding/limited-mode",
      expect.objectContaining({ method: "POST", body: JSON.stringify({ acknowledge: true }) }),
    );

    expect(screen.getByText("Updated December 24, 2026")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Accept and finish" }));
    await waitFor(() => expect(assign).toHaveBeenCalledWith("/interviews/1"));
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/settings/consent",
      expect.objectContaining({
        method: "POST",
        body: JSON.stringify({ version: "2026-12-24-leaderboards" }),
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

    renderFlow(onboardingView("gemini-key"), {
      initialStep: "gemini-key",
      keyMetadata: ownerMetadata,
      selections: [
        {
          profileKey: "ai-engineer",
          displayName: "AI Engineer",
          description: "AI",
          isPrimary: true,
          selectedAt: "2026-12-19T00:00:00Z",
        },
      ],
    });

    expect(screen.getByText(/owner account uses the app-managed Gemini key/)).toBeTruthy();
    expect(screen.getByText(/couldn't confirm this key's Gemini billing tier/)).toBeTruthy();
    fireEvent.change(screen.getByLabelText("Gemini API key"), { target: { value: "AIza-test" } });
    fireEvent.click(screen.getByRole("button", { name: "Add & verify key" }));

    expect(await screen.findByRole("alert")).toBeTruthy();
    expect(screen.getByRole("alert").textContent).toContain("Google rejected this Gemini API key.");
  });

  it("left panel lists one expectation per step and matches the promised count", () => {
    const { container } = renderFlow(onboardingView("profile"));

    expect(screen.getByText(/Four short steps before your first rehearsal/)).toBeTruthy();
    const aside = container.querySelector("aside") as HTMLElement;
    const items = within(aside).getAllByRole("listitem");
    expect(items).toHaveLength(4);
    expect(items.map((item) => item.textContent)).toEqual([
      "1Tell us your name, role and target level",
      "2Pick your Career Profiles and a primary one",
      "3Add a Gemini API key, or continue in limited mode",
      "4Review what is sent to Gemini and accept the notice",
    ]);
  });

  it("explains required profile fields and uses helpful autocomplete and input modes", () => {
    renderFlow(onboardingView("profile"));

    const save = screen.getByRole("button", { name: "Save and continue" }) as HTMLButtonElement;
    const hint = screen.getByText("Display name and Current role are required.");
    expect(hint.id).toBe("profile-required-hint");
    expect(save.disabled).toBe(true);
    expect(save.getAttribute("aria-describedby")).toBe("profile-required-hint");
    expect(screen.getByLabelText("Display name").getAttribute("autocomplete")).toBe("name");
    expect(screen.getByLabelText("Current role").getAttribute("autocomplete")).toBe(
      "organization-title",
    );
    expect(screen.getByLabelText("Years of experience (optional)").getAttribute("inputmode")).toBe(
      "decimal",
    );

    fireEvent.change(screen.getByLabelText("Display name"), { target: { value: "Ada" } });
    fireEvent.change(screen.getByLabelText("Current role"), { target: { value: "Engineer" } });
    expect(save.disabled).toBe(false);
    expect(save.hasAttribute("aria-describedby")).toBe(false);
    expect(screen.queryByText("Display name and Current role are required.")).toBeNull();
    expect(screen.getByText("Changes save to your profile.").id).toBe("profile-required-hint");
  });

  it("pre-selects a target level from the role until the learner picks one, and saves it", async () => {
    apiFetchMock.mockImplementation(async (path, init) => {
      const method = init?.method ?? "GET";
      if (path === "/api/v1/developer-profile" && method === "PUT") return profile as never;
      if (path === "/api/v1/onboarding" && method === "GET") return onboardingView("career-profiles") as never;
      throw new Error(`unexpected ${method} ${path}`);
    });
    renderFlow(onboardingView("profile"));
    const level = screen.getByLabelText("Default target level (optional)") as HTMLSelectElement;
    expect(level.value).toBe("");
    expect(screen.queryByText("Suggested from your role. Change it if it doesn't fit.")).toBeNull();

    fireEvent.change(screen.getByLabelText("Display name"), { target: { value: "Ada" } });
    fireEvent.change(screen.getByLabelText("Current role"), { target: { value: "Junior developer" } });
    expect(level.value).toBe("junior");
    const hint = screen.getByText("Suggested from your role. Change it if it doesn't fit.");
    expect(level.getAttribute("aria-describedby")).toBe(hint.id);

    fireEvent.change(screen.getByLabelText("Current role"), { target: { value: "Staff engineer" } });
    expect(level.value).toBe("architect");

    fireEvent.change(level, { target: { value: "senior" } });
    expect(screen.queryByText("Suggested from your role. Change it if it doesn't fit.")).toBeNull();
    fireEvent.change(screen.getByLabelText("Current role"), { target: { value: "Junior developer" } });
    expect(level.value).toBe("senior");

    fireEvent.click(screen.getByRole("button", { name: "Save and continue" }));
    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith(
        "/api/v1/developer-profile",
        expect.objectContaining({
          method: "PUT",
          body: JSON.stringify({
            displayName: "Ada",
            currentRole: "Junior developer",
            yearsExperience: null,
            defaultTargetLevel: "senior",
          }),
        }),
      ),
    );
  });

  it("lists target levels with the labels used elsewhere and explains AI-assessed", () => {
    renderFlow(onboardingView("profile"));
    const level = screen.getByLabelText("Default target level (optional)") as HTMLSelectElement;
    expect([...level.options].map((option) => [option.value, option.textContent])).toEqual([
      ["", "No default"],
      ["junior", "Junior"],
      ["mid", "Mid-level"],
      ["senior", "Senior"],
      ["architect", "Architect"],
      ["ai_assessed", "AI-assessed (level set from your answers)"],
    ]);
  });

  it("never replaces a saved target level with the one the role suggests", () => {
    renderFlow(onboardingView("profile"), {
      profile: { displayName: "Ada", currentRole: "Junior developer", yearsExperience: null, defaultTargetLevel: "mid" },
    });
    const level = screen.getByLabelText("Default target level (optional)") as HTMLSelectElement;
    expect(level.value).toBe("mid");
    fireEvent.change(screen.getByLabelText("Current role"), { target: { value: "Principal engineer" } });
    expect(level.value).toBe("mid");
    expect(screen.queryByText("Suggested from your role. Change it if it doesn't fit.")).toBeNull();
  });

  it("pre-selects the suggested level for a stored role with no saved level", () => {
    renderFlow(onboardingView("profile"), {
      profile: { displayName: "Ada", currentRole: "Graduate engineer", yearsExperience: null, defaultTargetLevel: null },
    });
    expect((screen.getByLabelText("Default target level (optional)") as HTMLSelectElement).value).toBe("junior");
    expect(screen.getByText("Suggested from your role. Change it if it doesn't fit.")).toBeTruthy();
  });

  it("renders semantic steps with aria-current, 44px completed-step controls and hidden check icons", () => {
    renderFlow(onboardingView("career-profiles"), { initialStep: "career-profiles" });

    expect(screen.getByText(/Step 2 of 4/)).toBeTruthy();
    const stepLabel = screen.getByText("Career profiles", { selector: "div > span" });
    expect(stepLabel.className).toContain("whitespace-normal");
    expect(stepLabel.className).not.toContain("truncate");
    const current = stepLabel.parentElement as HTMLElement;
    expect(current.getAttribute("aria-current")).toBe("step");

    const completed = screen.getByRole("button", { name: "Step 1 of 4: Profile (complete)" });
    expect(completed.className).toContain("min-h-11");
    expect(completed.textContent).not.toContain("✓");
    expect(screen.queryByRole("button", { name: /Step 3 of 4/ })).toBeNull();
    const currentBadge = current.querySelector("span.metric");
    expect(currentBadge?.className).toContain("text-xs");
    expect(currentBadge?.className).not.toContain("text-[11px]");
    expect(document.querySelector('[class*="text-[11px]"]')).toBeNull();

    fireEvent.click(completed);
    expect(screen.getByRole("heading", { name: "Profile basics" })).toBeTruthy();
  });

  it("renders Career Profile tiles with identity, suggestions from current role and primary explanation", () => {
    renderFlow(onboardingView("career-profiles"), {
      initialStep: "career-profiles",
      profile: { ...profile, displayName: "Ada", currentRole: "Senior .NET Backend Engineer" },
      careerProfiles: allCareerProfiles,
    });

    expect(
      screen.getByText(
        /Your primary profile powers your dashboard quick start, Coding Lab default and Progress view; change it later in Settings\./,
      ),
    ).toBeTruthy();
    expect(screen.getAllByText("Suggested for you")).toHaveLength(1);
    expect(screen.getByText(/Suggested for you from your current role/)).toBeTruthy();
    const items = screen.getAllByRole("listitem").filter((item) => item.hasAttribute("data-profile-accent"));
    expect(items[0].textContent).toContain(".NET Backend Engineer");
    expect(items[0].getAttribute("data-profile-accent")).toBe("mint");
    expect(screen.getByText("Build reliable .NET services")).toBeTruthy();
    expect(screen.getByRole("status").textContent).toContain("Select at least one profile");
    for (const item of items) {
      expect(within(item).queryByRole("radio")).toBeNull();
    }
    const primaryGroup = screen.getByRole("group", { name: "Primary profile" });
    expect(within(primaryGroup).queryAllByRole("radio")).toHaveLength(0);
    expect(
      within(primaryGroup).getByText("Select at least one profile above to choose a primary."),
    ).toBeTruthy();
    for (const key of ["ai-engineer", "dotnet-backend-engineer"]) {
      const desc = document.getElementById(`onboarding-profile-${key}-desc`);
      expect(desc?.className).toContain("line-clamp-2");
      expect(desc?.className).toContain("text-sm");
      expect(desc?.className).not.toContain("sr-only");
    }
    expect(document.getElementById("onboarding-profile-ai-engineer-desc")?.textContent).toBe(
      "AI systems",
    );

    const aiCheckbox = screen.getByRole("checkbox", { name: "AI Engineer" });
    expect(aiCheckbox.getAttribute("aria-labelledby")).toBe("onboarding-profile-ai-engineer-name");
    expect(aiCheckbox.getAttribute("aria-describedby")).not.toContain("suggested");
    expect(aiCheckbox.getAttribute("aria-describedby")).toContain("onboarding-profile-ai-engineer-hook");
    expect(aiCheckbox.getAttribute("aria-describedby")).toContain("onboarding-profile-ai-engineer-desc");
    const dotnetCheckbox = screen.getByRole("checkbox", { name: ".NET Backend Engineer" });
    expect(dotnetCheckbox.getAttribute("aria-describedby")).toBe(
      "onboarding-profile-dotnet-backend-engineer-suggested onboarding-profile-dotnet-backend-engineer-hook onboarding-profile-dotnet-backend-engineer-desc",
    );

    fireEvent.click(aiCheckbox);
    expect(screen.getByRole("status").textContent).toContain("1 selected · Primary: AI Engineer");
    const aiPrimaryRadio = within(primaryGroup).getByRole("radio", {
      name: "Primary profile: AI Engineer",
    }) as HTMLInputElement;
    expect(aiPrimaryRadio.checked).toBe(true);
    expect(aiPrimaryRadio.closest("label")?.textContent).toContain("Selected");
    expect(within(primaryGroup).getAllByRole("radio")).toHaveLength(1);
  });

  it("omits suggestions when the current role has no profile match", () => {
    renderFlow(onboardingView("career-profiles"), {
      initialStep: "career-profiles",
      profile: { ...profile, currentRole: "Generalist" },
      careerProfiles: allCareerProfiles,
    });

    expect(screen.queryByText("Suggested for you")).toBeNull();
    expect(screen.queryByText(/Suggested for you from your current role/)).toBeNull();
    expect(screen.getByText("No profile matches this role yet. Choose the closest one.")).toBeTruthy();
  });

  it("presents the key vs limited-mode choice with one primary action and the key help link", () => {
    renderFlow(onboardingView("gemini-key"), { initialStep: "gemini-key" });

    const useKey = screen.getByRole("radio", { name: /Use my Gemini API key/ }) as HTMLInputElement;
    const limited = screen.getByRole("radio", { name: /Continue in limited mode/ }) as HTMLInputElement;
    expect(useKey.checked).toBe(true);
    expect(limited.checked).toBe(false);
    const help = screen.getByRole("link", { name: "Get a Gemini API key" });
    expect(help.getAttribute("href")).toBe("https://aistudio.google.com/apikey");
    expect(help.getAttribute("rel")).toBe("noreferrer noopener");
    expect(help.getAttribute("target")).toBe("_blank");
    const steps = screen.getByRole("region", { name: "How to get a key" });
    expect(within(steps).getAllByRole("listitem")).toHaveLength(4);
    expect(steps.textContent).toContain("Google's free tier needs no card");
    // Google changed the key format, so an example prefix would make a good key look wrong.
    expect(screen.getByLabelText("Gemini API key").getAttribute("placeholder")).toBeNull();
    expect(
      screen.getByText(
        /Study workspaces, Career Profiles, available Coding Lab challenges and key-free Interview Drills stay available/,
      ),
    ).toBeTruthy();

    fireEvent.click(limited);
    expect(screen.getByRole("button", { name: "Continue in limited mode" })).toBeTruthy();
    expect(
      screen.getByText(/Key-free Interview Drills, Study workspaces and Career Profiles stay usable now/),
    ).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Add & verify key" })).toBeNull();
  });

  it("renders a scannable consent summary with the full notice in an expandable details block", () => {
    const { container } = renderFlow(onboardingView("consent"), { initialStep: "consent" });

    expect(
      screen.getByRole("heading", { name: "What is sent to Gemini and what stays private" }),
    ).toBeTruthy();
    expect(screen.getByText("Updated December 24, 2026")).toBeTruthy();
    for (const lead of ["What is sent", "How Google uses it", "Your controls", "Withdrawing or deleting"]) {
      expect(screen.getByText(`${lead}:`)).toBeTruthy();
    }
    expect(screen.getByText("What is sent:").closest("li")?.textContent).toContain(
      "including any requested lesson focus or style, and the lesson section, reference document or Prep Bank content, or the interview report item, you choose to explain with its explanation type, go to Google Gemini using your own API key (the workspace owner may use the app-managed key).",
    );
    expect(screen.getByText("Your content stays private to your account. If you show yourself on leaderboards, other signed-in users see your leaderboard name and results. Your key is stored encrypted at rest and never shown back.")).toBeTruthy();
    const details = container.querySelector("details");
    expect(details).toBeTruthy();
    expect(screen.getByText("Show full notice text")).toBeTruthy();
    expect(
      screen.getByText(/The data sent can include your Developer Profile fields/),
    ).toBeTruthy();
    expect(screen.getByText("Notice updated December 24, 2026")).toBeTruthy();
    expect(screen.queryByText(/Notice version/)).toBeNull();
    expect(screen.queryByText(/legacy owner/)).toBeNull();
    expect(screen.getAllByText(/the workspace owner may use the app-managed key/).length).toBeGreaterThan(0);
    const link = screen.getByRole("link", { name: "Open the privacy page (new tab)" });
    expect(link.getAttribute("href")).toBe("/privacy");
    expect(link.getAttribute("target")).toBe("_blank");
    expect(link.className).toContain("min-h-11");
    expect(link.querySelector("svg")?.getAttribute("aria-hidden")).toBe("true");
  });

  it("keeps the previous study-focus notice usable as history", () => {
    renderFlow(
      onboardingView("consent", {
        consent: { complete: false, state: "never", currentVersion: "2026-12-21-study-focus" },
      }),
      { initialStep: "consent" },
    );

    expect(screen.getByText("Updated December 21, 2026")).toBeTruthy();
    const sent = screen.getByText("What is sent:").closest("li")?.textContent ?? "";
    expect(sent).toContain(
      "including any requested lesson focus or style, go to Google Gemini",
    );
    expect(sent).not.toContain("you choose to explain");
    expect(
      screen.getByText(/any requested lesson focus or style, resource titles, notes and links, learning records, prior lesson content and quiz outcomes, and optional Career Profile competency and progress evidence/),
    ).toBeTruthy();
    expect(screen.getByText("Notice updated December 21, 2026")).toBeTruthy();
  });

  it("shows honest edit-mode state, a persistent Back to Settings link and advances on save", async () => {
    const view = onboardingView(null, {}, "2026-12-19T00:00:00Z");
    apiFetchMock.mockImplementation(async (path, init) => {
      const method = init?.method ?? "GET";
      if (path === "/api/v1/developer-profile" && method === "PUT") return profile as never;
      if (path === "/api/v1/onboarding" && method === "GET") return view as never;
      throw new Error(`unexpected ${method} ${path}`);
    });

    renderFlow(view, {
      initialStep: "profile",
      editMode: true,
      profile: { displayName: "Ada", currentRole: ".NET Engineer", yearsExperience: 4, defaultTargetLevel: "senior" },
    });

    expect(screen.getByRole("heading", { name: "Edit your setup" })).toBeTruthy();
    expect(screen.getByRole("link", { name: "Back to Settings" }).getAttribute("href")).toBe(
      "/settings",
    );
    expect(screen.getByRole("link", { name: "Back to Settings" }).className).toContain("h-11");
    const current = screen.getByText("Profile", { selector: "div > span" }).parentElement as HTMLElement;
    expect(current.getAttribute("aria-current")).toBe("step");
    expect(screen.queryByRole("button", { name: /\(complete\)/ })).toBeNull();
    expect(screen.getByRole("button", { name: "Step 2 of 4: Career profiles" })).toBeTruthy();
    expect(screen.getByText("Changes save to your profile.")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Save and continue" }));
    await screen.findByRole("heading", { name: "Choose your Career Profiles" });
    expect(screen.getByText(/Step 2 of 4/)).toBeTruthy();
  });

  it("saves consent and returns to Settings in edit mode", async () => {
    const view = onboardingView(null, {}, "2026-12-19T00:00:00Z");
    apiFetchMock.mockImplementation(async (path, init) => {
      const method = init?.method ?? "GET";
      if (path === "/api/v1/settings/consent" && method === "POST") return undefined as never;
      if (path === "/api/v1/onboarding" && method === "GET") return view as never;
      throw new Error(`unexpected ${method} ${path}`);
    });

    renderFlow(view, { initialStep: "consent", editMode: true });

    fireEvent.click(screen.getByRole("button", { name: "Save consent" }));
    await waitFor(() => expect(assign).toHaveBeenCalledWith("/settings"));
  });

  const consentCalls = () =>
    apiFetchMock.mock.calls
      .filter(([, init]) => init?.method === "PUT" || init?.method === "POST")
      .map(([path, init]) => [path, init?.body]);

  function mockConsent(leaderboardSave: () => Promise<unknown> = async () => undefined) {
    apiFetchMock.mockImplementation(async (path, init) => {
      const method = init?.method ?? "GET";
      if (path === "/api/v1/leaderboard/me" && method === "PUT") return (await leaderboardSave()) as never;
      if (path === "/api/v1/settings/consent" && method === "POST") return undefined as never;
      if (path === "/api/v1/onboarding") return onboardingView(null, {}, "2026-12-19T00:00:00Z") as never;
      throw new Error(`unexpected ${method} ${path}`);
    });
  }

  const leaderboardSwitch = () =>
    screen.getByRole("switch", { name: "Show me on leaderboards" }) as HTMLInputElement;

  it.each([
    ["keeps the user off leaderboards unless they turn the switch on", false],
    ["saves the leaderboard choice before AI Consent", true],
  ])("%s", async (_, visible) => {
    mockConsent();
    renderFlow(onboardingView("consent"), { initialStep: "consent", leaderboard: leaderboardMe() });

    expect(leaderboardSwitch().checked).toBe(false);
    if (visible) fireEvent.click(leaderboardSwitch());
    fireEvent.click(screen.getByRole("button", { name: "Accept and finish" }));

    await waitFor(() => expect(assign).toHaveBeenCalledWith("/interviews/1"));
    expect(consentCalls()).toEqual([
      ["/api/v1/leaderboard/me", JSON.stringify({ visible, nameOption: "generated", confirmNotice: true })],
      ["/api/v1/settings/consent", JSON.stringify({ version: "2026-12-24-leaderboards" })],
    ]);
  });

  it("shows the saved leaderboard choice of a member", () => {
    renderFlow(onboardingView("consent"), {
      initialStep: "consent",
      leaderboard: leaderboardMe({ noticeSeen: true, visible: false, nameOption: "nickname", nickname: "Ada L" }),
    });

    expect(leaderboardSwitch().checked).toBe(false);
    expect((screen.getByRole("radio", { name: "Nickname" }) as HTMLInputElement).checked).toBe(true);
    expect((screen.getByRole("textbox", { name: "Your nickname" }) as HTMLInputElement).value).toBe("Ada L");
  });

  it("does not save AI Consent when the leaderboard save fails", async () => {
    mockConsent(async () => {
      throw new ApiError(400, "This nickname is not allowed.", "NAME_INVALID");
    });
    renderFlow(onboardingView("consent"), { initialStep: "consent", leaderboard: leaderboardMe() });

    fireEvent.click(screen.getByRole("button", { name: "Accept and finish" }));

    expect(await screen.findByText("This nickname is not allowed.")).toBeTruthy();
    expect(consentCalls()).toHaveLength(1);
    expect(assign).not.toHaveBeenCalled();
  });

  it("hides the leaderboard notice and saves only AI Consent without leaderboard data", async () => {
    mockConsent();
    renderFlow(onboardingView("consent"), { initialStep: "consent", leaderboard: null });

    expect(screen.queryByRole("switch", { name: "Show me on leaderboards" })).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Accept and finish" }));

    await waitFor(() => expect(assign).toHaveBeenCalledWith("/interviews/1"));
    expect(consentCalls()).toHaveLength(1);
  });

  it("waits for the name warning before it saves consent", () => {
    renderFlow(onboardingView("consent"), { initialStep: "consent", leaderboard: leaderboardMe() });

    fireEvent.click(screen.getByRole("radio", { name: "Email address" }));

    expect((screen.getByRole("button", { name: "Accept and finish" }) as HTMLButtonElement).disabled).toBe(true);
  });
});
