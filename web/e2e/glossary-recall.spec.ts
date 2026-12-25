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

function glossaryStatus(page: Page) {
  return page.locator('#main-content [role="status"]');
}

const DEFINITION =
  "Finding relevant chunks with vector, keyword or hybrid search, metadata filters and reranking.";

test("glossary practice saves, filters, reveals, rates and deep links from Today's review", async ({
  page,
}) => {
  const errors = collectErrors(page);
  await signIn(page);

  await page.goto("/glossary?practice=ai-retrieval-search");
  const panel = page.getByRole("region", { name: "Glossary practice" });
  await expect(panel).toBeVisible();
  await expect(panel.getByRole("heading", { level: 3, name: "Retrieval and search" })).toBeVisible();
  await expect(panel.getByText(DEFINITION)).toHaveCount(0);
  // While practice is open the filters and entry list do not render, and ratings stay hidden until reveal.
  await expect(page.getByLabel("Search glossary")).toHaveCount(0);
  await expect(page.locator("article#ai-retrieval-search")).toHaveCount(0);
  const revealButton = panel.getByRole("button", {
    name: "Reveal definition for Retrieval and search",
  });
  await expect(revealButton).toBeVisible();
  await expect(revealButton).toHaveAttribute("aria-expanded", "false");
  await expect(
    panel.getByRole("button", { name: "Needs practice for Retrieval and search" }),
  ).toHaveCount(0);
  await expect(panel.getByRole("button", { name: "Got it for Retrieval and search" })).toHaveCount(0);

  await panel
    .getByRole("button", { name: "Save term in practice for Retrieval and search" })
    .click();
  await expect(
    panel.getByRole("button", { name: "Saved in practice for Retrieval and search" }),
  ).toBeVisible();

  await revealButton.click();
  await expect(panel.getByText(DEFINITION)).toBeVisible();
  await expect(panel.getByText(DEFINITION)).toBeFocused();
  await expect(panel.getByText("Example", { exact: true })).toBeVisible();

  await panel
    .getByRole("button", { name: "Needs practice for Retrieval and search" })
    .click();
  await expect(
    panel.getByRole("button", { name: "Needs practice for Retrieval and search" }),
  ).toHaveAttribute("aria-pressed", "true");

  await panel.getByRole("button", { name: "Exit practice" }).click();
  await expect(panel).toHaveCount(0);

  await page.getByRole("button", { name: "Saved only" }).click();
  await expect(glossaryStatus(page)).toHaveText("Showing 1 of 553 terms.");
  await expect(page.locator("article#ai-retrieval-search")).toBeVisible();
  await expect(page.locator("article#ai-llm-mechanics")).toHaveCount(0);

  await page.goto("/review");
  await expect(page.getByRole("heading", { level: 1, name: "Today's review" })).toBeVisible();
  const glossaryItem = page
    .locator('ul[aria-label="Due review items"] li')
    .filter({ hasText: "Retrieval and search" });
  await expect(glossaryItem).toBeVisible();
  await glossaryItem
    .getByRole("link", { name: "Open in glossary Retrieval and search" })
    .click();
  await expect(page).toHaveURL(/\/glossary\?practice=ai-retrieval-search$/);
  const linkedPanel = page.getByRole("region", { name: "Glossary practice" });
  await expect(
    linkedPanel.getByRole("heading", { level: 3, name: "Retrieval and search" }),
  ).toBeVisible();
  expect(errors).toEqual([]);
});
