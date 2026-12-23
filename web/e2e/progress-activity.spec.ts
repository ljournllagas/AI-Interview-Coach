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

test("fresh key-free account shows empty learning activity on progress", async ({ page }) => {
  const errors = collectErrors(page);
  await signIn(page);

  await page.goto("/progress");
  const main = page.locator("main#main-content");
  const section = main.getByRole("region", { name: "Learning activity" });
  await expect(section).toBeVisible();
  await expect(section.getByRole("heading", { name: "Learning activity" })).toBeVisible();
  await expect(
    section.getByText(
      "Your learning actions across all Career Profiles, grouped by week. Activity is not mastery or Proficiency evidence and does not change review scheduling.",
    ),
  ).toBeVisible();
  await expect(section.getByText(/^This week \(week of .+\)$/)).toBeVisible();
  await expect(section).not.toContainText("Asia/Manila");
  await expect(
    section.getByText(
      "No learning activity logged this week yet. A quick review, study lesson, drill rating or Coding Lab challenge will show up here.",
    ),
  ).toBeVisible();
  await expect(
    section.getByText(
      "No recent activity yet. Complete a review item, study lesson, drill, quiz or practice session to start your timeline.",
    ),
  ).toBeVisible();
  await expect(
    section.getByRole("list", { name: "This week's activity counts" }),
  ).toHaveCount(0);
  // The Learning plan comes before Learning activity on Progress.
  const plan = main.getByRole("region", { name: "Learning plan" });
  await expect(plan).toBeVisible();
  expect(
    await page.evaluate(() => {
      const planNode = document.querySelector('section[aria-label="Learning plan"]');
      const activityNode = document.querySelector('section[aria-label="Learning activity"]');
      return Boolean(
        planNode &&
          activityNode &&
          planNode.compareDocumentPosition(activityNode) & Node.DOCUMENT_POSITION_FOLLOWING,
      );
    }),
  ).toBe(true);
  expect(errors).toEqual([]);
});

test("key-free glossary rating appears in weekly counts and timeline", async ({ page }) => {
  const errors = collectErrors(page);
  await signIn(page);

  await page.goto("/glossary?practice=ai-retrieval-search");
  const panel = page.getByRole("region", { name: "Glossary practice" });
  await expect(panel).toBeVisible();
  await panel
    .getByRole("button", { name: "Reveal definition for Retrieval and search" })
    .click();
  await panel
    .getByRole("button", { name: "Needs practice for Retrieval and search" })
    .click();
  await expect(
    panel.getByRole("button", { name: "Needs practice for Retrieval and search" }),
  ).toHaveAttribute("aria-pressed", "true");

  await page.goto("/progress");
  const section = page
    .locator("main#main-content")
    .getByRole("region", { name: "Learning activity" });
  await expect(section).toBeVisible();
  await expect(section.getByText(/^This week \(week of .+\)$/)).toBeVisible();
  await expect(section).not.toContainText("Asia/Manila");
  await expect(section.getByText("1 activity this week.")).toBeVisible();
  const counts = section.getByRole("list", { name: "This week's activity counts" });
  await expect(counts.getByRole("listitem")).toHaveCount(1);
  await expect(counts.getByText("Glossary terms rated: 1")).toBeVisible();
  await expect(counts.getByText("Reviews completed: 0")).toHaveCount(0);
  const timeline = section.getByRole("list", { name: "Recent learning activity" });
  const link = timeline.getByRole("link", { name: /Rated a glossary term/ });
  await expect(link).toBeVisible();
  await expect(link).toHaveAttribute("href", "/glossary?practice=ai-retrieval-search");
  await expect(link).toContainText(/\d{4}/);
  expect(errors).toEqual([]);
});
