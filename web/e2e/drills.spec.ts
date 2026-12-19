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

  await page.getByRole("button", { name: "Reveal key points" }).click();
  await expect(page.getByRole("region", { name: "Key points" })).toBeVisible();
  await expect(page.getByRole("region", { name: "Model answer outline" })).toBeVisible();

  await page.getByRole("radio", { name: "Solid" }).check();
  await expect(page.getByRole("region", { name: "Coaching feedback" })).toBeVisible();
  await expect(page.getByText("1 of 3 drilled")).toBeVisible();

  // Progress survives a reload (localStorage).
  await page.reload();
  await expect(page.getByText("1 of 3 drilled")).toBeVisible();

  // All eight career profiles remain reachable; Engineering Manager has its own deck.
  await page.getByRole("navigation", { name: "Career Profile" }).getByRole("button", { name: /Engineering Manager/ }).click();
  await expect(page.getByRole("heading", { name: "Drills for Engineering Manager" })).toBeVisible();
  await expect(page.getByText("0 of 4 drilled")).toBeVisible();
  await page.getByRole("button", { name: /AI Engineer/ }).click();
  await expect(page.getByRole("heading", { name: "Drills for AI Engineer" })).toBeVisible();

  expect(errors).toEqual([]);
});
