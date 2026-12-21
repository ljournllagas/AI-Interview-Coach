import { expect, test } from "@playwright/test";

import { signIn } from "./helpers";
import { resetAppState } from "./reset";

test.beforeEach(async ({ request }) => {
  await resetAppState(request);
});

test("interview drills run without an AI key and persist self-ratings", async ({ page }) => {
  const errors: string[] = [];
  page.on("pageerror", (error) => errors.push(`pageerror: ${error.message}`));
  page.on("console", (message) => {
    if (message.type() === "error") errors.push(`console: ${message.text()}`);
  });

  await signIn(page);
  await page.goto("/drills");

  await expect(page.getByRole("heading", { level: 1, name: "Interview Drills" })).toBeVisible();
  await expect(page.getByText(/No Gemini API key needed/)).toBeVisible();
  await expect(page.getByText("0 of 3 drilled")).toBeVisible();

  await expect(page.getByRole("heading", { level: 2, name: "Interview Prep Bank for .NET Backend Engineer" })).toBeVisible();
  await expect(page.getByText(/57 questions across 19 competencies/)).toBeVisible();
  await page.getByRole("button", { name: "Mid (19)" }).click();
  await expect(page.getByText("Showing 19 of 57 questions for .NET Backend Engineer.")).toBeVisible();
  await page.getByRole("button", { name: "Reveal model answer" }).click();
  await expect(page.getByRole("region", { name: "Model answer" })).toBeVisible();
  await expect(page.getByRole("region", { name: "Rubric signal" })).toBeVisible();
  await expect(page.getByRole("region", { name: "Source" }).getByRole("link")).toBeVisible();

  await page.getByRole("button", { name: "Reveal key points" }).click();
  await expect(page.getByRole("region", { name: "Key points" })).toBeVisible();
  await expect(page.getByRole("region", { name: "Model answer outline" })).toBeVisible();

  await page.getByRole("radio", { name: "Solid" }).check();
  await expect(page.getByRole("region", { name: "Coaching feedback" })).toBeVisible();
  await expect(page.getByText("1 of 3 drilled")).toBeVisible();
  const announcement = page.locator('p[role="status"].sr-only');
  await expect(announcement).toContainText("Saved rating: Solid.");
  await expect(page.getByRole("radio", { name: "Solid" })).toBeEnabled();

  // Progress survives a reload from the server even with no browser storage.
  await page.evaluate(() => window.localStorage.clear());
  await page.reload();
  await expect(page.getByText("1 of 3 drilled")).toBeVisible();

  // Reset progress clears the server rows and stays cleared after reload.
  await page.getByRole("button", { name: /Reset progress/ }).click();
  const confirmGroup = page.getByRole("group", { name: "Confirm reset progress" });
  await expect(confirmGroup).toContainText("Reset 1 saved rating for .NET Backend Engineer?");
  await confirmGroup.getByRole("button", { name: "Reset progress" }).click();
  await expect(page.getByText("0 of 3 drilled")).toBeVisible();
  await expect(confirmGroup).toHaveCount(0);
  await page.reload();
  await expect(page.getByText("0 of 3 drilled")).toBeVisible();
  expect(
    await page.evaluate(
      () =>
        Object.keys(window.localStorage).filter((key) => key.startsWith("interview-drills-v1"))
          .length,
    ),
  ).toBe(0);

  // All eight career profiles remain reachable; Engineering Manager has its own deck.
  await page.getByRole("navigation", { name: "Career Profile" }).getByRole("button", { name: /Engineering Manager/ }).click();
  await expect(page.getByRole("heading", { name: "Drills for Engineering Manager" })).toBeVisible();
  await expect(page.getByText("0 of 4 drilled")).toBeVisible();
  await expect(page.getByRole("heading", { level: 2, name: "Interview Prep Bank for Engineering Manager" })).toBeVisible();
  await expect(page.getByText(/69 questions across 23 competencies/)).toBeVisible();
  await page.getByRole("button", { name: /AI Engineer/ }).click();
  await expect(page.getByRole("heading", { name: "Drills for AI Engineer" })).toBeVisible();
  await expect(page.getByRole("heading", { level: 2, name: "Interview Prep Bank for AI Engineer" })).toBeVisible();
  await expect(page.getByText(/66 questions across 22 competencies/)).toBeVisible();

  // Rate a drill on a different profile, then sign out and back in.
  await page.getByRole("button", { name: "Reveal key points" }).click();
  await page.getByRole("radio", { name: "Solid" }).check();
  await expect(page.getByText("1 of 3 drilled")).toBeVisible();
  await expect(announcement).toContainText("Saved rating: Solid.");
  await expect(page.getByRole("radio", { name: "Solid" })).toBeEnabled();

  await page.getByRole("banner").getByRole("button", { name: "Sign out" }).click();
  await expect(page).toHaveURL(/\/signin$/);
  await signIn(page);
  await page.goto("/drills");
  await expect(page.getByText("0 of 3 drilled")).toBeVisible();
  await page.getByRole("navigation", { name: "Career Profile" }).getByRole("button", { name: /AI Engineer/ }).click();
  await expect(page.getByRole("heading", { name: "Drills for AI Engineer" })).toBeVisible();
  await expect(page.getByText("1 of 3 drilled")).toBeVisible();
  const drillList = page.getByRole("complementary", { name: "Drill list" });
  await expect(drillList.getByText("Rated: Solid")).toBeVisible();
  await drillList.getByRole("button").first().click();
  await page.getByRole("button", { name: "Reveal key points" }).click();
  await expect(page.getByRole("radio", { name: "Solid" })).toBeChecked();

  expect(errors).toEqual([]);
});
