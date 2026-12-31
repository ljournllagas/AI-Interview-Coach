import { expect, test } from "@playwright/test";

import { apiJson, completeOnboardingViaApi, enterOnboarding } from "./helpers";
import { resetAppState } from "./reset";

test.beforeEach(async ({ request }) => {
  await resetAppState(request);
});

test("a junior learner starts the guided project and keeps the ticks and notes", async ({ page }) => {
  const aiCalls: string[] = [];
  page.on("request", (request) => {
    const path = new URL(request.url()).pathname;
    if (/^\/api\/v1\/(interviews|answer-coach|explainer)(\/|$)/.test(path)) aiCalls.push(path);
  });

  await enterOnboarding(page);
  await completeOnboardingViaApi(page, {
    displayName: "Ada",
    currentRole: "Junior .NET Developer",
    defaultTargetLevel: "junior",
  });
  await page.goto("/career-profiles");
  await expect(page.getByRole("heading", { name: "Build a project you can show" })).toBeVisible();
  await page.getByRole("link", { name: "See the project" }).click();

  const firstCheck = page.getByRole("checkbox").first();
  await firstCheck.check();
  await expect(page.getByText("Saved", { exact: true })).toBeVisible();
  await page.reload();
  await expect(page.getByRole("checkbox").first()).toBeChecked();

  const notes = page.locator('textarea[aria-labelledby="project-question-q1"]');
  await expect(page.getByRole("heading", { name: /^These open when step 5 is done/ })).toBeVisible();
  await expect(notes).toHaveCount(0);
  const { project } = await apiJson<{ project: { projectKey: string } }>(
    page,
    "/api/v1/career-profiles/dotnet-backend-engineer/project",
  );
  for (const id of ["s5-1", "s5-2", "s5-3"]) {
    await apiJson(page, `/api/v1/projects/${project.projectKey}/checks/${id}`, {
      method: "PUT",
      data: { done: true },
    });
  }
  await page.reload();

  await notes.fill("It is a loan desk for spare laptops.");
  await page.locator("li", { has: notes }).getByRole("button", { name: "Save notes" }).click();
  await expect(page.getByText("Notes saved.")).toBeVisible();
  await page.reload();
  await expect(notes).toHaveValue("It is a loan desk for spare laptops.");

  await page.goto("/career-profiles");
  await expect(
    page.getByText("1 of 8 steps done. Next: An empty API that runs."),
  ).toBeVisible();
  expect(aiCalls).toEqual([]);
});
