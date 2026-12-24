import { expect, test } from "@playwright/test";

import { signIn, signOutFromHeader, skipTour } from "./helpers";
import { resetAppState } from "./reset";

test.beforeEach(async ({ request }) => {
  await resetAppState(request);
});

test("sign in, complete onboarding, edit the Developer Profile, accept AI Consent, sign out", async ({
  page,
}) => {
  // 1. Signed out, the Dashboard sends the browser to the sign-in page.
  await page.goto("/");
  await expect(page).toHaveURL(/\/signin\?returnUrl=%2F/);

  // 2. The test auth handler signs in a new account and lands on mandatory onboarding.
  await page.getByRole("link", { name: /Continue with Google/ }).click();
  await expect(page).toHaveURL(/\/onboarding\?step=profile/);
  await expect(
    page.getByRole("heading", { name: "Set up your rehearsal room" }),
  ).toBeVisible();

  // Step 1: Profile basics.
  await expect(page.getByText("Display name and Current role are required.")).toBeVisible();
  await page.getByLabel("Display name").fill("Ada");
  await page.getByLabel("Current role").fill("Engineer");
  await page.getByLabel("Default target level (optional)").selectOption("senior");
  await page.getByRole("button", { name: "Save and continue" }).click();

  // Step 2: Career Profiles with primary.
  await expect(page.getByRole("heading", { name: "Choose your Career Profiles" })).toBeVisible();
  await page.getByRole("checkbox", { name: /\.NET Backend Engineer/ }).check();
  await expect(
    page.getByRole("radio", { name: "Primary profile: .NET Backend Engineer" }),
  ).toBeChecked();
  await page.getByRole("button", { name: "Save and continue" }).click();

  // Owner accounts have an active app-managed key, so the next step is consent.
  await expect(
    page.getByRole("heading", { name: "What is sent to Gemini and what stays private" }),
  ).toBeVisible();
  await expect(page.getByText("Updated December 24, 2026", { exact: true })).toBeVisible();
  await expect(page.getByRole("link", { name: "Open the privacy page (new tab)" })).toBeVisible();
  await page.getByText("Show full notice text").click();
  await expect(page.getByText(/Your content stays private to your account/).first()).toBeVisible();
  await expect(
    page.getByText(
      /the lesson section, reference document, Prep Bank question, model answer and rubric signal, or interview report evidence, improvement point or stronger answer with its question that you choose to explain, together with the explanation type you select/,
    ),
  ).toBeVisible();
  await page.getByRole("button", { name: "Accept and finish" }).click();

  // 3. Onboarding finishes on the Dashboard, greeted by name.
  await expect(page).toHaveURL("http://localhost:3000/");
  await skipTour(page);
  await expect(page.getByRole("heading", { name: "Welcome, Ada" })).toBeVisible();

  // 4. Settings > Developer Profile saved the onboarding profile and still saves edits.
  await page.getByRole("link", { name: "Settings", exact: true }).click();
  const profile = page.locator("#developer-profile");
  await expect(profile.getByLabel("Display name")).toHaveValue("Ada");
  await profile.getByLabel("Current role").fill("Engineer II");
  await profile.getByRole("button", { name: "Save profile" }).click();
  await expect(profile.getByRole("status")).toHaveText("Saved");

  // 5. Settings > Privacy shows consent as current.
  const privacy = page.locator("#privacy");
  await expect(privacy.getByText("You accepted the current AI notice.")).toBeVisible();

  // 6. Sign out returns to the sign-in page.
  await signOutFromHeader(page);
  await expect(page).toHaveURL(/\/signin$/);
  await expect(page.getByRole("link", { name: /Continue with Google/ })).toBeVisible();
});

test("holds a second link while the unsaved-changes dialog is open", async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });

  await signIn(page);
  await page.goto("/settings");

  await page.locator("#developer-profile").getByLabel("Display name").fill("Guard probe");

  await page.getByRole("button", { name: "Open menu" }).click();
  await page.getByRole("link", { name: "Interview History" }).click();

  const dialog = page.getByRole("dialog", { name: "Leave without saving?" });
  await expect(dialog.getByText("Leave without saving?")).toBeVisible();

  const held = page.url();
  await page.evaluate(() => {
    const link = document.createElement("a");
    link.href = "/";
    document.body.append(link);
    link.dispatchEvent(new MouseEvent("click", { bubbles: true, cancelable: true }));
  });

  // A delivered activation must not navigate behind the open dialog.
  await expect(page).toHaveURL(held);
  await expect(dialog.getByText("Leave without saving?")).toBeVisible();

  await page.getByRole("button", { name: "Stay" }).click();
  await expect(dialog).toBeHidden();
});
