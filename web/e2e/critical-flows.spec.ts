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

  await page.getByRole("button", { name: "Edit title" }).click();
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

  // The saved primary Career Profile (.NET Backend Engineer) is preselected in one labelled select.
  const profileSelect = page.getByLabel("Career Profile", { exact: true });
  await expect(profileSelect).toHaveValue("dotnet-backend-engineer");
  await profileSelect.selectOption("ai-engineer");
  const challengeSelect = page.getByLabel("Challenge", { exact: true });
  await expect(challengeSelect).toHaveValue("cosine-similarity");
  await expect(challengeSelect.locator("option:checked")).toContainText("Medium");

  const firstCard = page.locator("#challenge-cosine-similarity");
  await expect(firstCard.getByRole("heading", { name: "Cosine similarity" })).toBeVisible();
  await expect(firstCard.getByRole("heading", { name: "Examples" })).toBeVisible();
  await expect(firstCard.getByText("Example 1")).toBeVisible();
  await expect(firstCard.getByText("Input", { exact: true }).first()).toBeVisible();
  await expect(firstCard.getByText("Output", { exact: true }).first()).toBeVisible();
  const moreExamples = firstCard
    .locator("details")
    .filter({ hasText: /More examples \(\d+\)/ })
    .first();
  await expect(moreExamples.locator("summary")).toHaveText(/^More examples \(\d+\)$/);
  await expect(moreExamples).toHaveJSProperty("open", false);
  await moreExamples.locator("summary").click();
  await expect(moreExamples).toHaveJSProperty("open", true);
  await expect(moreExamples.getByText("Example 2")).toBeVisible();
  await moreExamples.locator("summary").click();
  await expect(moreExamples).toHaveJSProperty("open", false);
  await expect(firstCard.getByRole("heading", { name: "Hints" })).toBeVisible();
  // The reference solution stays locked until the learner runs their own (changed) code.
  await expect(
    firstCard.getByText(
      "Change the starter code and run the tests to unlock the reference solution.",
      { exact: true },
    ),
  ).toBeVisible();
  await expect(firstCard.getByRole("button", { name: "Reveal reference solution" })).toHaveCount(0);
  await firstCard.getByRole("button", { name: "Show hint 1" }).click();
  await expect(firstCard.getByText("Approach nudge")).toBeVisible();
  await expect(firstCard.getByRole("button", { name: "Show hint 2" })).toBeVisible();
  await firstCard.getByRole("button", { name: "Run tests for Cosine similarity" }).click();

  const result = firstCard.getByRole("status").filter({ hasText: /tests passed|failed/i });
  await expect(result).toBeVisible();
  await expect(firstCard.getByRole("alert")).toHaveCount(0);
  await expect(firstCard.getByRole("heading", { name: "Attempt history" })).toBeVisible();

  // A run of the unchanged starter code does not unlock it; with hints left, "I'm stuck" is not offered yet.
  await expect(
    firstCard.getByText(
      "Change the starter code and run the tests to unlock the reference solution. Trying it yourself first helps you remember it.",
      { exact: true },
    ),
  ).toBeVisible();
  await expect(
    firstCard.getByText("Still stuck? Work through the hints first.", { exact: true }),
  ).toBeVisible();
  await expect(firstCard.getByRole("button", { name: "Reveal reference solution" })).toHaveCount(0);
  await expect(
    firstCard.getByRole("button", { name: "I'm stuck, show the reference solution" }),
  ).toHaveCount(0);

  const passingSolution = [
    "import math",
    "",
    "def cosine_similarity(a, b):",
    "    if len(a) == 0 and len(b) == 0:",
    "        return 0.0",
    "    if len(a) != len(b):",
    "        raise ValueError('length mismatch')",
    "    norm_a = math.sqrt(sum(x * x for x in a))",
    "    norm_b = math.sqrt(sum(y * y for y in b))",
    "    if norm_a == 0 or norm_b == 0:",
    "        raise ValueError('zero norm')",
    "    return sum(x * y for x, y in zip(a, b)) / (norm_a * norm_b)",
    "",
  ].join("\n");
  const bootstrapResponse = await page.request.get("/api/v1/bootstrap");
  expect(bootstrapResponse.ok()).toBeTruthy();
  const bootstrap = (await bootstrapResponse.json()) as { csrfToken: string };
  const submit = await page.request.post("/api/v1/coding-attempts", {
    headers: { "X-CSRF-TOKEN": bootstrap.csrfToken },
    data: { challengeKey: "cosine-similarity", code: passingSolution },
  });
  expect(submit.status()).toBe(201);

  await page.reload();
  await page.getByLabel("Career Profile", { exact: true }).selectOption("ai-engineer");
  await expect(page.getByLabel("Challenge", { exact: true })).toHaveValue("cosine-similarity");
  const reloadedCard = page.locator("#challenge-cosine-similarity");
  await expect(reloadedCard.getByRole("heading", { name: "Cosine similarity" })).toBeVisible();
  await expect(reloadedCard.getByRole("heading", { name: "Attempt history" })).toBeVisible();
  const loadAttempt = reloadedCard.getByRole("button", { name: /Load attempt/ }).first();

  await expect(loadAttempt).toBeVisible();
  await loadAttempt.click();

  await expect(
    reloadedCard.getByRole("status").filter({ hasText: /tests passed|failed/i }),
  ).toBeVisible();
  await expect(reloadedCard.getByRole("alert")).toHaveCount(0);
  await expect(reloadedCard.getByText("Time complexity")).toBeVisible();
  await expect(reloadedCard.getByText("Space complexity")).toBeVisible();
  const solutionCode = reloadedCard.getByRole("region", { name: "Reference solution code" });
  await expect(solutionCode).toBeVisible();
  await expect(solutionCode).toHaveAttribute("tabindex", "0");
  await expect(solutionCode).toContainText("def cosine_similarity");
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
