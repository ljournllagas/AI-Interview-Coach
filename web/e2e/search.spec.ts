import { expect, test } from "@playwright/test";

import { signIn } from "./helpers";
import { resetAppState } from "./reset";

test.beforeEach(async ({ request }) => {
  await resetAppState(request);
});

test("header command palette searches and deep-links to prep and coding content", async ({
  page,
}) => {
  const errors: string[] = [];
  page.on("pageerror", (error) => errors.push(`pageerror: ${error.message}`));
  page.on("console", (message) => {
    if (message.type() === "error") errors.push(`console: ${message.text()}`);
  });

  await signIn(page);
  await expect(page.getByRole("heading", { name: /^Welcome/ })).toBeVisible();

  const trigger = page.getByRole("banner").getByRole("button", { name: "Search", exact: true });
  const dialog = page.getByRole("dialog", { name: "Search" });
  const input = page.getByRole("combobox", { name: "Search content" });

  await trigger.click();
  await expect(dialog).toBeVisible();
  await expect(input).toBeFocused();
  await page.keyboard.press("Escape");
  await expect(dialog).toBeHidden();
  await expect(trigger).toBeFocused();

  await page.keyboard.press("Control+K");
  await expect(dialog).toBeVisible();
  await expect(input).toBeFocused();
  await input.fill("miscounts characters");

  const prepOption = page
    .getByRole("listbox", { name: "Search results" })
    .getByRole("option")
    .filter({ hasText: "miscounts characters" });
  await expect(prepOption).toBeVisible();
  await expect(page.locator("#search-group-prep_question")).toContainText("Prep Bank questions");
  await expect(prepOption).toHaveAttribute("aria-selected", "true");
  await page.keyboard.press("Enter");

  await expect(page).toHaveURL(/\/drills\?/);
  const prepUrl = new URL(page.url());
  expect(prepUrl.pathname).toBe("/drills");
  expect(prepUrl.searchParams.get("profile")).toBe("ai-engineer");
  expect(prepUrl.searchParams.get("competency")).toBe("ai.llm-mechanics");
  expect(prepUrl.searchParams.get("question")).toBe("ai-engineer:ai.llm-mechanics:junior:1");
  expect(prepUrl.hash).toBe("#prep-bank");
  await expect(
    page.getByRole("heading", { level: 2, name: "Interview Prep Bank for AI Engineer" }),
  ).toBeVisible();
  const prepBank = page.locator("#prep-bank");
  await expect(prepBank).toBeVisible();
  await expect(
    page.getByRole("navigation", { name: "Practice type" }).getByRole("link", { name: "Prep Bank" }),
  ).toHaveAttribute("aria-current", "page");
  await expect(
    prepBank.locator('button[aria-pressed="true"]').filter({ hasText: "miscounts characters" }),
  ).toBeVisible();
  await expect(prepBank.locator('button[aria-pressed="true"]').first()).not.toContainText("`");

  await trigger.click();
  await expect(dialog).toBeVisible();
  await page.keyboard.press("Escape");
  await expect(dialog).toBeHidden();
  await expect(trigger).toBeFocused();

  await page.keyboard.press("Control+K");
  await expect(dialog).toBeVisible();
  await page.getByLabel("Content type").selectOption("coding_challenge");
  await input.fill("Distinct values in order");
  const codingOption = page
    .getByRole("listbox", { name: "Search results" })
    .getByRole("option")
    .filter({ hasText: "Distinct values in order" });
  await expect(codingOption).toBeVisible();
  await expect(page.locator("#search-group-coding_challenge")).toContainText(
    "Coding Lab challenges",
  );
  await codingOption.click();

  await expect(page).toHaveURL(/\/coding\?challenge=distinct-in-order#challenge-distinct-in-order/);
  const codingUrl = new URL(page.url());
  expect(codingUrl.pathname).toBe("/coding");
  expect(codingUrl.searchParams.get("challenge")).toBe("distinct-in-order");
  expect(codingUrl.hash).toBe("#challenge-distinct-in-order");
  await expect(page.getByRole("heading", { level: 1, name: "Coding Lab" })).toBeVisible();
  const card = page.locator("#challenge-distinct-in-order");
  await expect(card).toBeVisible();
  await expect(card.getByText("Distinct values in order").first()).toBeVisible();
  await expect(page.getByLabel("Challenge", { exact: true })).toHaveValue("distinct-in-order");

  await page.reload();
  await expect(page).toHaveURL(/\/coding\?challenge=distinct-in-order#challenge-distinct-in-order/);
  await expect(page.getByRole("heading", { level: 1, name: "Coding Lab" })).toBeVisible();
  const reloadedCard = page.locator("#challenge-distinct-in-order");
  await expect(reloadedCard).toBeVisible();
  await expect(reloadedCard.getByText("Distinct values in order").first()).toBeVisible();
  await expect(page.getByLabel("Challenge", { exact: true })).toHaveValue("distinct-in-order");

  expect(errors).toEqual([]);
});
