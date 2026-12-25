import { expect, test, type Page } from "@playwright/test";

import { signIn } from "./helpers";
import { resetAppState } from "./reset";

const Dotnet = "dotnet-backend-engineer";
const QuestionId = "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1";
const CompetencyKey = "dotnet.csharp-type-system";
const CompetencyDisplayName = "C# type system and language features";

type PrepBankItem = {
  id: string;
  competencyKey: string;
  competencyDisplayName: string;
  question: string;
};

type PrepBankResponse = {
  items: PrepBankItem[];
};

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

function clipQuestion(question: string): string {
  const normalized = question.replace(/\s+/g, " ").trim();
  const runes = [...normalized];
  if (runes.length <= 120) return normalized;
  let prefix = runes.slice(0, 119).join("");
  // The API cuts at a word boundary.
  if (runes[119] !== " ") prefix = prefix.replace(/ [^ ]*$/u, "");
  prefix = prefix.trimEnd();
  return `${prefix}…`;
}

test("fresh_account_sees_empty_answer_library_from_progress", async ({ page }) => {
  const errors = collectErrors(page);
  await signIn(page);

  await page.goto("/progress");
  await page.getByRole("link", { name: "My Answers" }).click();

  await expect(page).toHaveURL(/\/answers$/);
  await expect(page.getByRole("heading", { level: 1, name: "My Answers" })).toBeVisible();
  await expect(
    page.getByText(
      "Revisit your saved answers, practice drills, interview answers, coding attempts and AI feedback in one read-only place.",
    ),
  ).toBeVisible();
  await expect(page.getByRole("heading", { level: 2, name: "No answers yet" })).toBeVisible();
  await expect(
    page.getByText(
      "Save a Prep Bank draft, answer an interview question, run a practice drill or try a Coding Lab challenge; your answers and attempts will show up here.",
    ),
  ).toBeVisible();
  await expect(page.getByRole("group", { name: "Answer sources" })).toHaveCount(0);
  expect(errors).toEqual([]);
});

test("prep_bank_practice_shows_in_my_answers_and_opens_the_question", async ({ page }) => {
  const errors = collectErrors(page);
  const draftText = "Active practice draft for My Answers.";
  await signIn(page);

  await page.goto("/drills?view=prep-bank");
  await expect(
    page.getByRole("heading", { level: 2, name: "Interview Prep Bank for .NET Backend Engineer" }),
  ).toBeVisible();
  await expect(page.getByText("Loading saved practice progress.")).toHaveCount(0);

  // Prep Bank opens at the learner's target level; the junior question needs all levels.
  const prepBank = page.locator("#prep-bank");
  const draftBox = page.getByLabel("Write your answer first (optional)");
  await expect(prepBank.getByText(/starting at your target level: Senior\.$/)).toBeVisible();
  await expect(draftBox).toHaveAttribute("id", /:senior:/);
  await prepBank.getByRole("button", { name: "Show all levels" }).click();
  await expect(prepBank.getByRole("button", { name: "Show all levels" })).toHaveCount(0);
  await expect(prepBank.getByLabel("Level", { exact: true })).toHaveValue("all");
  await expect(draftBox).toHaveAttribute("id", `prep-bank-draft-${QuestionId}`);

  const bankResponse = await page.request.get(`/api/v1/interview-prep/${Dotnet}`);
  expect(bankResponse.ok()).toBeTruthy();
  const bank = (await bankResponse.json()) as PrepBankResponse;
  const selectedItem = bank.items.find((item) => item.id === QuestionId);
  expect(selectedItem).toBeTruthy();

  const announcement = page.locator(
    '#prep-bank [role="status"][aria-label="Prep Bank practice updates"]',
  );
  await draftBox.fill(draftText);
  await page.getByRole("button", { name: "Save draft" }).click();
  await expect(announcement).toHaveText("Draft answer saved.");
  await page.getByRole("button", { name: "Reveal model answer" }).click();
  await page.getByRole("button", { name: "Needs practice" }).click();
  await expect(announcement).toContainText("Saved rating: Needs practice.");
  await page.getByRole("button", { name: "Bookmark", exact: true }).click();
  await expect(announcement).toHaveText("Question bookmarked.");

  await page.goto("/progress");
  await page.getByRole("link", { name: "My Answers" }).click();
  await expect(page).toHaveURL(/\/answers$/);
  await expect(page.getByRole("heading", { level: 1, name: "My Answers" })).toBeVisible();

  const status = page.locator('#main-content [role="status"]');
  await expect(status).toHaveText("Showing 1 of 1 answers.");
  await expect(page.getByRole("button", { name: "All (1)" })).toHaveAttribute("aria-pressed", "true");
  await expect(page.getByRole("button", { name: "Prep Bank (1)" })).toBeVisible();
  await expect(page.getByRole("button", { name: "Practice Drills (0)" })).toBeVisible();
  await expect(page.getByRole("button", { name: "Interviews (0)" })).toBeVisible();
  await expect(page.getByRole("button", { name: "Coding Lab (0)" })).toBeVisible();
  await expect(page.getByRole("button", { name: "AI feedback (0)" })).toBeVisible();

  const card = page.locator('ul[aria-label="My answers"] li').first();
  await expect(card).toBeVisible();
  await expect(card).toContainText("Prep Bank");
  await expect(card).toContainText(".NET Backend Engineer");
  await expect(card).toContainText(CompetencyDisplayName);
  await expect(card).toContainText("Updated ");
  const title = card.locator("p.text-base").first();
  const titleText = (await title.textContent()) ?? "";
  expect(titleText.length).toBeGreaterThan(0);
  expect(titleText).toBe(clipQuestion(selectedItem!.question).replace(/`/g, ""));
  expect(titleText).not.toContain("`");
  expect([...titleText].length).toBeLessThanOrEqual(120);
  expect(titleText.endsWith("…")).toBe(true);
  expect(await title.locator("code").allTextContents()).toEqual([
    "object",
    "ArrayList",
    "List<T>",
  ]);
  await expect(card.getByText(`Your draft: ${draftText}`)).toBeVisible();
  await expect(card.getByText("Rating: Needs practice")).toBeVisible();
  await expect(card.getByText("Bookmarked", { exact: true })).toBeVisible();
  const openLink = page.getByRole("link", { name: /^Open question:/ });
  await expect(openLink).toBeVisible();
  await expect(openLink).toHaveText("Open question");
  expect(await openLink.getAttribute("aria-label")).not.toContain("`");

  const search = page.getByLabel("Search answers");
  await search.fill("Active practice draft");
  await expect(status).toHaveText("Showing 1 of 1 answers.");
  await expect(card).toBeVisible();
  await search.fill("no-such-answer-text");
  await expect(
    page.getByRole("heading", { level: 2, name: "No answers match these filters." }),
  ).toBeVisible();
  await expect(page.getByText("Try a different search, source or competency.")).toBeVisible();
  await page.getByRole("button", { name: "Clear filters" }).click();
  await expect(status).toHaveText("Showing 1 of 1 answers.");
  await expect(card).toBeVisible();

  await page
    .getByLabel("Competency")
    .selectOption(`${Dotnet}:${CompetencyKey}`);
  await expect(page.getByLabel("Competency").locator("option:checked")).toHaveText(
    `${CompetencyDisplayName} - .NET Backend Engineer`,
  );
  await expect(status).toHaveText("Showing 1 of 1 answers.");
  await page.getByLabel("Sort").selectOption("oldest");
  await expect(page.getByRole("button", { name: "Clear filters" })).toBeVisible();
  await page.getByRole("button", { name: "Clear filters" }).click();
  await expect(page.getByLabel("Sort")).toHaveValue("recent");
  await expect(status).toHaveText("Showing 1 of 1 answers.");

  await page.getByRole("link", { name: /^Open question:/ }).click();
  await expect(page).toHaveURL(
    `/drills?profile=${Dotnet}&competency=${CompetencyKey}&question=dotnet-backend-engineer%3Adotnet.csharp-type-system%3Ajunior%3A1#prep-bank`,
  );
  await expect(page.getByText("Loading saved practice progress.")).toHaveCount(0);
  await expect(page.getByLabel("Write your answer first (optional)")).toHaveValue(draftText);
  expect(errors).toEqual([]);
});
