import { expect, type Page } from "@playwright/test";

const signInLinkName = /Continue with Google/i;

type Bootstrap = { csrfToken: string };
type OnboardingView = {
  completedAt: string | null;
  currentStep: string | null;
  steps: {
    profile: { complete: boolean };
    careerProfiles: { complete: boolean };
    geminiKey: { complete: boolean; limitedModeAcknowledged: boolean };
    consent: { complete: boolean; currentVersion: string };
  };
};

async function apiJson<T>(page: Page, path: string, init?: { method?: string; data?: unknown }): Promise<T> {
  const bootstrap = await page.request.get("/api/v1/bootstrap").then((response) => response.json() as Promise<Bootstrap>);
  const response = await page.request.fetch(path, {
    method: init?.method ?? "GET",
    headers: { "X-CSRF-TOKEN": bootstrap.csrfToken },
    data: init?.data,
  });
  if (!response.ok()) {
    throw new Error(`${init?.method ?? "GET"} ${path} failed with ${response.status()}: ${await response.text()}`);
  }
  const text = await response.text();
  return (text ? JSON.parse(text) : undefined) as T;
}

/** Completes the mandatory onboarding steps through the API for a signed-in account. */
export async function completeOnboardingViaApi(
  page: Page,
  profile: { displayName: string; currentRole: string; defaultTargetLevel?: string } = {
    displayName: "Ada",
    currentRole: "Senior .NET Engineer",
    defaultTargetLevel: "senior",
  },
): Promise<void> {
  const onboarding = await page.request.get("/api/v1/onboarding").then((response) => response.json() as Promise<OnboardingView>);
  if (onboarding.completedAt) return;

  if (!onboarding.steps.profile.complete) {
    await apiJson(page, "/api/v1/developer-profile", {
      method: "PUT",
      data: {
        displayName: profile.displayName,
        currentRole: profile.currentRole,
        yearsExperience: 5,
        defaultTargetLevel: profile.defaultTargetLevel ?? "senior",
      },
    });
  }
  if (!onboarding.steps.careerProfiles.complete) {
    await apiJson(page, "/api/v1/career-profile-selections", {
      method: "PUT",
      data: { profileKeys: ["dotnet-backend-engineer"], primaryProfileKey: "dotnet-backend-engineer" },
    });
  }
  if (!onboarding.steps.geminiKey.complete) {
    await apiJson(page, "/api/v1/onboarding/limited-mode", {
      method: "POST",
      data: { acknowledge: true },
    });
  }
  if (!onboarding.steps.consent.complete) {
    await apiJson(page, "/api/v1/settings/consent", {
      method: "POST",
      data: { version: onboarding.steps.consent.currentVersion },
    });
  }
}

/** Signs in with the test handler and lands on the Dashboard with onboarding complete. */
export async function signIn(page: Page): Promise<void> {
  await page.goto("/signin");
  await page.getByRole("link", { name: signInLinkName }).click();
  await expect(
    page.getByRole("heading", { name: /Welcome back|Set up your rehearsal room/ }),
  ).toBeVisible();
  if (page.url().includes("/onboarding")) {
    await completeOnboardingViaApi(page);
    await page.goto("/");
  }
  await expect(page.getByRole("heading", { name: /Welcome back/ })).toBeVisible();
}

/** Clicks Sign out in the Account menu. */
export async function signOutFromHeader(page: Page): Promise<void> {
  await page.getByRole("button", { name: /^Account menu/ }).click();
  await page.getByRole("dialog", { name: "Account" }).getByRole("button", { name: "Sign out" }).click();
}

/** Signs in without completing onboarding (fresh account lands on onboarding). */
export async function enterOnboarding(page: Page): Promise<void> {
  await page.goto("/signin");
  await page.getByRole("link", { name: signInLinkName }).click();
  await expect(page.getByRole("heading", { name: "Set up your rehearsal room" })).toBeVisible();
  await expect(page).toHaveURL(/\/onboarding/);
}
