import { expect, test, type Locator, type Page } from "@playwright/test";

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

async function openRelatedLearning(article: Locator) {
  const details = article.locator("details").first();
  if (!(await details.evaluate((element) => (element as HTMLDetailsElement).open))) {
    await details.locator("summary").click();
  }
}

test("glossary page is key-free with search, filters, anchors and related deep links", async ({
  page,
}) => {
  const errors = collectErrors(page);
  await signIn(page);

  await page
    .locator('nav[aria-label="Main"]:visible')
    .getByRole("link", { name: "Glossary" })
    .click();
  await expect(page).toHaveURL(/\/glossary$/);
  await expect(page.getByRole("heading", { level: 1, name: "Glossary" })).toBeVisible();
  await expect(
    page.getByText(
      "Plain-language definitions for technical terms in lessons, Prep Bank answers and drills. No Gemini API key needed.",
    ),
  ).toBeVisible();

  const search = page.getByLabel("Search glossary", { exact: true });
  const profile = page.getByLabel("Career Profile", { exact: true });
  const competency = page.getByLabel("Competency", { exact: true });
  const clearFilters = page.getByRole("button", { name: "Clear filters" });

  // With no URL filters the Glossary opens on the learner's primary Career Profile.
  await expect(profile).toHaveValue("dotnet-backend-engineer");
  await profile.selectOption("all");
  await expect(glossaryStatus(page)).toHaveText("Showing 548 of 548 terms.");

  await search.fill("ANN index");
  await expect(glossaryStatus(page)).toHaveText("Showing 1 of 548 terms.");
  await expect(page.getByRole("heading", { level: 3, name: "Retrieval and search" })).toBeVisible();

  await profile.selectOption("ai-engineer");
  await competency.selectOption("ai-engineer:ai.rag-ingestion-chunking");
  await expect(glossaryStatus(page)).toHaveText("Showing 1 of 548 terms.");
  await expect(clearFilters).toHaveCount(1);
  await clearFilters.click();
  await expect(glossaryStatus(page)).toHaveText("Showing 548 of 548 terms.");
  await expect(search).toHaveValue("");
  await expect(profile).toHaveValue("all");
  await expect(competency).toHaveValue("all");
  await expect(clearFilters).toHaveCount(0);

  await page.goto("/glossary?q=ANN%20index");
  await expect(search).toHaveValue("ANN index");
  await expect(glossaryStatus(page)).toHaveText("Showing 1 of 548 terms.");

  await page.goto("/glossary#ai-retrieval-search");
  const anchorEntry = page.locator("article#ai-retrieval-search");
  await expect(anchorEntry).toBeVisible();
  await expect(anchorEntry).toBeFocused();
  expect(new URL(page.url()).hash).toBe("#ai-retrieval-search");

  await page.goto("/glossary");
  await profile.selectOption("all");
  await search.fill("ANN index");
  const sourceArticle = page.locator("article#ai-retrieval-search");
  await expect(sourceArticle).toBeVisible();
  await openRelatedLearning(sourceArticle);
  await sourceArticle.locator('a[href="/glossary#ai-rag-ingestion-chunking"]').click();
  await expect(search).toHaveValue("");
  await expect(glossaryStatus(page)).toHaveText("Showing 548 of 548 terms.");
  const hiddenTarget = page.locator("article#ai-rag-ingestion-chunking");
  await expect(hiddenTarget).toBeVisible();
  await expect(hiddenTarget).toBeFocused();
  let url = new URL(page.url());
  expect(url.pathname).toBe("/glossary");
  expect(url.search).toBe("");
  expect(url.hash).toBe("#ai-rag-ingestion-chunking");

  await page.goto("/glossary?q=chunk");
  await expect(search).toHaveValue("chunk");
  const visibleSource = page.locator("article#ai-retrieval-search");
  await expect(visibleSource).toBeVisible();
  await openRelatedLearning(visibleSource);
  await visibleSource.locator('a[href="/glossary#ai-rag-ingestion-chunking"]').click();
  await expect(search).toHaveValue("chunk");
  await expect(page.locator("article#ai-rag-ingestion-chunking")).toBeFocused();
  url = new URL(page.url());
  expect(url.pathname).toBe("/glossary");
  expect(url.search).toBe("?q=chunk");
  expect(url.hash).toBe("");

  await page.goto("/glossary?q=ANN%20index#ai-rag-ingestion-chunking");
  await expect(search).toHaveValue("");
  await expect(page.locator("article#ai-rag-ingestion-chunking")).toBeFocused();
  url = new URL(page.url());
  expect(url.pathname).toBe("/glossary");
  expect(url.search).toBe("");
  expect(url.hash).toBe("#ai-rag-ingestion-chunking");

  await page.goto("/glossary?q=chunk#ai-rag-ingestion-chunking");
  await expect(search).toHaveValue("chunk");
  await expect(page.locator("article#ai-rag-ingestion-chunking")).toBeFocused();
  url = new URL(page.url());
  expect(url.pathname).toBe("/glossary");
  expect(url.search).toBe("?q=chunk");
  expect(url.hash).toBe("#ai-rag-ingestion-chunking");

  await page.goto("/glossary?q=ANN%20index");
  const entry = page.locator("article#ai-retrieval-search");
  await expect(entry).toBeVisible();
  const related = entry.locator("details").first();
  await expect(related.locator("summary")).toContainText("Related learning");
  await expect(related).toHaveJSProperty("open", false);
  await related.locator("summary").click();
  await expect(related).toHaveJSProperty("open", true);
  const competencyLink = entry.locator(
    'a[href="/career-profiles/ai-engineer/competencies/ai.rag-ingestion-chunking"]',
  );
  await expect(competencyLink).toBeVisible();
  await expect(competencyLink).toHaveAttribute(
    "href",
    "/career-profiles/ai-engineer/competencies/ai.rag-ingestion-chunking",
  );
  const questionItem = entry
    .locator("li")
    .filter({ hasText: "Mid-level" })
    .first();
  await expect(questionItem).toContainText("Mid-level");
  const questionLink = questionItem.getByRole("link");
  await expect(questionLink).toHaveAttribute(
    "href",
    "/drills?profile=ai-engineer&competency=ai.rag-ingestion-chunking&question=ai-engineer%3Aai.rag-ingestion-chunking%3Amid%3A1#prep-bank",
  );
  await questionLink.click();

  await expect(page).toHaveURL(
    /\/drills\?profile=ai-engineer&competency=ai\.rag-ingestion-chunking&question=ai-engineer%3Aai\.rag-ingestion-chunking%3Amid%3A1#prep-bank/,
  );
  await expect(
    page.getByRole("heading", { level: 2, name: "Interview Prep Bank for AI Engineer" }),
  ).toBeVisible();
  await expect(
    page.getByRole("navigation", { name: "Practice type" }).getByRole("link", { name: "Prep Bank" }),
  ).toHaveAttribute("aria-current", "page");
  await expect(page.locator('#prep-bank button[aria-pressed="true"]').first()).toBeVisible();
  await expect(page.locator("#prep-bank h3").first()).not.toContainText("`");
  expect(errors).toEqual([]);
});
