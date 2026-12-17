import { expect, test } from "@playwright/test";

import { resetAppState } from "./reset";

test.beforeEach(async ({ request }) => {
  await resetAppState(request);
});

test("sign in, edit the Developer Profile, accept AI Consent, sign out", async ({ page }) => {
  // 1. Signed out, the Dashboard sends the browser to the sign-in page.
  await page.goto("/");
  await expect(page).toHaveURL(/\/signin\?returnUrl=%2F/);

  // 2. The test auth handler signs in and lands back on the Dashboard.
  await page.getByRole("link", { name: "Sign in with Google" }).click();
  await expect(page).toHaveURL("http://localhost:3000/");
  await expect(page.getByRole("heading", { name: "Welcome back" })).toBeVisible();
  await expect(page.getByText("Complete your Developer Profile")).toBeVisible();

  // 3. Settings > Developer Profile saves.
  await page.getByRole("link", { name: "Settings", exact: true }).click();
  const profile = page.locator("#developer-profile");
  await profile.getByLabel("Display name").fill("Ada");
  await profile.getByLabel("Current role").fill("Engineer");
  await profile.getByRole("button", { name: "Save" }).click();
  await expect(profile.getByRole("status")).toHaveText("Saved");

  // 4. The Dashboard greets by display name and drops the profile prompt.
  await page.getByRole("link", { name: "Dashboard", exact: true }).click();
  await expect(page.getByRole("heading", { name: "Welcome back, Ada" })).toBeVisible();
  await expect(page.getByText("Complete your Developer Profile")).toHaveCount(0);

  // 5. Settings > Privacy accepts the current AI Consent notice.
  await page.getByRole("link", { name: "Settings", exact: true }).click();
  const privacy = page.locator("#privacy");
  await expect(
    privacy.getByText("Review what is sent to Google Gemini before using AI features."),
  ).toBeVisible();
  await privacy.getByRole("button", { name: "Accept", exact: true }).click();
  await expect(privacy.getByText("You accepted the current AI notice.")).toBeVisible();

  // 6. Sign out returns to the sign-in page.
  await page.getByRole("banner").getByRole("button", { name: "Sign out" }).click();
  await expect(page).toHaveURL(/\/signin$/);
  await expect(page.getByRole("link", { name: "Sign in with Google" })).toBeVisible();
});

test("holds a second link while the unsaved-changes dialog is open", async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });

  await page.goto("/signin");
  await page.getByRole("link", { name: "Sign in with Google" }).click();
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
