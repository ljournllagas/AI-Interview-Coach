import { randomUUID } from "node:crypto";
import { expect, test, type Page } from "@playwright/test";

import { signIn } from "./helpers";
import { resetAppState } from "./reset";

test.beforeEach(async ({ request }) => {
  await resetAppState(request);
});

function collectErrors(page: Page): string[] {
  const errors: string[] = [];
  page.on("pageerror", (error) => errors.push(`pageerror: ${error.message}`));
  page.on("console", (message) => {
    if (message.type() === "error") errors.push(`console: ${message.text()}`);
  });
  return errors;
}

test("job description: create, rename, archive, restore and delete", async ({ page }) => {
  const errors = collectErrors(page);
  const suffix = randomUUID().slice(0, 8);
  const title = `E2E JD ${suffix}`;
  const renamed = `E2E JD ${suffix} renamed`;
  const text = `We are hiring a senior engineer for integration testing ${suffix}.`;

  await signIn(page);

  await page.goto("/job-descriptions/new");
  await page.getByLabel("Name").fill(title);
  await page.getByLabel("Job description text").fill(text);
  await page.getByRole("button", { name: /^Save & / }).click();

  await expect(page).toHaveURL(/\/job-descriptions\/[0-9a-f-]{36}$/);
  const id = page.url().split("/").pop();
  expect(id).toMatch(/^[0-9a-f-]{36}$/);
  await expect(page.getByRole("heading", { level: 1 })).toHaveText(
    `Job description: ${title}`,
  );
  await expect(page.getByLabel("Job description text")).toHaveValue(text);

  const nameField = page.getByLabel("Name");
  await nameField.fill(renamed);
  await Promise.all([
    page.waitForResponse(
      (response) =>
        response.url().endsWith(`/api/v1/job-descriptions/${id}`) &&
        response.request().method() === "PUT",
    ),
    nameField.press("Enter"),
  ]);
  await expect(page.getByRole("heading", { level: 1 })).toHaveText(
    `Job description: ${renamed}`,
  );

  await page.getByRole("button", { name: "Archive", exact: true }).click();
  await expect(page.getByText("Archived", { exact: true })).toBeVisible();
  await page.getByRole("button", { name: "Restore", exact: true }).click();
  await expect(page.getByRole("button", { name: "Archive", exact: true })).toBeVisible();
  await expect(page.getByText("Archived", { exact: true })).toHaveCount(0);

  await page.getByRole("button", { name: "Delete this job description" }).click();
  const dialog = page.getByRole("dialog", { name: "Delete this job description?" });
  await expect(dialog).toBeVisible();
  await dialog.getByRole("button", { name: "Delete job description" }).click();

  await expect(page).toHaveURL(/\/job-descriptions$/);
  await expect(
    page.getByRole("heading", { name: "Job Descriptions", exact: true }),
  ).toBeVisible();
  await expect(page.getByText(renamed, { exact: true })).toHaveCount(0);
  expect(errors).toEqual([]);
});

test("coding lab: run the first challenge, reload history and load the attempt", async ({
  page,
}) => {
  const errors = collectErrors(page);

  await signIn(page);
  await page.goto("/coding");

  // The saved primary Career Profile (.NET Backend Engineer) is preselected.
  await expect(
    page.getByRole("navigation", { name: "Career Profile" }).getByRole("button", { name: /\.NET Backend Engineer/ }),
  ).toHaveAttribute("aria-pressed", "true");
  await page.getByRole("button", { name: /AI Engineer/ }).click();

  const firstCard = page.locator('[id^="challenge-"]').first();
  await expect(firstCard.getByRole("heading", { name: "Cosine similarity" })).toBeVisible();
  await firstCard.getByRole("button", { name: "Run tests for Cosine similarity" }).click();

  const result = firstCard.getByRole("status").filter({ hasText: /tests passed|failed/i });
  await expect(result).toBeVisible();
  await expect(firstCard.getByRole("alert")).toHaveCount(0);
  await expect(firstCard.getByRole("heading", { name: "Attempt history" })).toBeVisible();

  await page.reload();
  await page.getByRole("button", { name: /AI Engineer/ }).click();
  const reloadedCard = page.locator('[id^="challenge-"]').first();
  await expect(reloadedCard.getByRole("heading", { name: "Cosine similarity" })).toBeVisible();
  await expect(reloadedCard.getByRole("heading", { name: "Attempt history" })).toBeVisible();
  const loadAttempt = reloadedCard.getByRole("button", { name: /Load attempt/ }).first();

  await expect(loadAttempt).toBeVisible();
  await loadAttempt.click();

  await expect(
    reloadedCard.getByRole("status").filter({ hasText: /tests passed|failed/i }),
  ).toBeVisible();
  await expect(reloadedCard.getByRole("alert")).toHaveCount(0);
  expect(errors).toEqual([]);
});

test("interview setup: create a ready session and clean it up", async ({ page }) => {
  const errors = collectErrors(page);

  await signIn(page);

  await page.goto("/settings");
  const privacy = page.locator("#privacy");
  const accept = privacy.getByRole("button", { name: "Accept", exact: true });
  if (await accept.isVisible()) {
    await accept.click();
  }
  await expect(privacy.getByText("You accepted the current AI notice.")).toBeVisible();

  await page.goto("/interviews/new");
  await expect(page.getByRole("heading", { name: "New Interview" })).toBeVisible();
  await page.locator('input[name="career-profile"]').first().check();
  await page.getByRole("radio", { name: /Mid-level/ }).check();
  await page.getByRole("button", { name: "Review session plan" }).click();

  await expect(page).toHaveURL(/\/interviews\/[0-9a-f-]{36}/);
  const id = new URL(page.url()).pathname.split("/").pop();
  expect(id).toMatch(/^[0-9a-f-]{36}$/);
  await expect(page.getByRole("heading", { name: "Review your interview" })).toBeVisible();
  await expect(page.getByText("Ready to start", { exact: true })).toBeVisible();

  await page.getByRole("button", { name: "Abandon", exact: true }).click();
  const dialog = page.getByRole("dialog");
  await expect(dialog.getByText("Abandon this interview?")).toBeVisible();
  await dialog.getByRole("button", { name: "Abandon interview" }).click();
  await expect(page).toHaveURL(/\/interviews\/new\?notice=abandoned/);

  const bootstrapResponse = await page.request.get("/api/v1/bootstrap");
  expect(bootstrapResponse.ok()).toBeTruthy();
  const bootstrap = (await bootstrapResponse.json()) as { csrfToken: string };
  const deleted = await page.request.delete(`/api/v1/interviews/${id}`, {
    headers: { "X-CSRF-TOKEN": bootstrap.csrfToken },
  });
  expect(deleted.ok()).toBeTruthy();

  const listResponse = await page.request.get("/api/v1/interviews");
  expect(listResponse.ok()).toBeTruthy();
  const list = (await listResponse.json()) as { id: string }[];
  expect(list.some((interview) => interview.id === id)).toBe(false);
  expect(errors).toEqual([]);
});
