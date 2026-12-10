import { expect, test } from "@playwright/test";

test("sign in, edit the Developer Profile, accept AI Consent, sign out", async ({ page }) => {
  // 1. Signed out, the Dashboard sends the browser to the sign-in page.
  await page.goto("/");
  await expect(page).toHaveURL(/\/signin\?returnUrl=%2F/);

  // 2. The test auth handler signs in and lands back on the Dashboard.
  await page.getByRole("link", { name: "Sign in with Google" }).click();
  await expect(page).toHaveURL("http://localhost:3000/");
  await expect(page.getByRole("heading", { name: "Welcome back" })).toBeVisible();
  await expect(page.getByText("Complete your Developer Profile")).toBeVisible();

  // 3. Settings › Developer Profile saves.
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

  // 5. Settings › Privacy accepts the current AI Consent notice.
  await page.getByRole("link", { name: "Settings", exact: true }).click();
  const privacy = page.locator("#privacy");
  await expect(privacy.getByText("AI Consent: Never given", { exact: true })).toBeVisible();
  await privacy.getByRole("button", { name: "Accept" }).click();
  await expect(privacy.getByText("AI Consent: Current", { exact: true })).toBeVisible();

  // 6. Sign out returns to the sign-in page.
  await page.getByRole("banner").getByRole("button", { name: "Sign out" }).click();
  await expect(page).toHaveURL(/\/signin$/);
  await expect(page.getByRole("link", { name: "Sign in with Google" })).toBeVisible();
});
