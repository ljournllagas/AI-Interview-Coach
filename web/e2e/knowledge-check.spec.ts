import { readFileSync } from "node:fs";

import { expect, test } from "@playwright/test";

import { signIn } from "./helpers";
import { resetAppState } from "./reset";

type Bank = { questions: { text: string; options: string[]; correctIndex: number }[] };

// Playwright runs in web/. The attempt shuffles the options, so the spec finds each one by its text.
const bank = JSON.parse(
  readFileSync("../content/knowledge-checks/dotnet-backend-engineer.json", "utf8"),
) as Bank;
// The page shows backtick spans as code, so its text has no backticks.
const plain = (text: string) => text.replaceAll("`", "");
const correct = new Map(
  bank.questions.map((item) => [plain(item.text), plain(item.options[item.correctIndex]!)]),
);

test.beforeEach(async ({ request }) => {
  await resetAppState(request);
});

test("a learner passes the Knowledge Check and gets a certificate without AI", async ({ page }) => {
  const aiRequests: string[] = [];
  page.on("request", (request) => {
    if (/\/feedback|answer-coach|explain|live-token|generativelanguage/.test(request.url())) {
      aiRequests.push(request.url());
    }
  });
  await signIn(page);

  await page.goto("/");
  await page.locator('nav[aria-label="Main"]:visible').getByRole("link", { name: "Certificates" }).click();
  await expect(page.getByRole("heading", { level: 1, name: "Certificates" })).toBeVisible();

  await page.goto("/certificates?profile=dotnet-backend-engineer");
  // A click before React hydrates the button does not stick.
  await page.waitForLoadState("networkidle");
  await page.getByRole("button", { name: "Start the Knowledge Check" }).click();
  await expect(page).toHaveURL(/\/certificates\/attempts\/[0-9a-f-]{36}$/);
  await page.waitForLoadState("networkidle");

  const groups = page.locator("#main-content fieldset");
  await expect(groups).toHaveCount(30);
  for (const group of await groups.all()) {
    const legend = await group.locator("legend").innerText();
    const answer = correct.get(legend.replace(/^\d+\.\s+/, ""));
    expect(answer, legend).toBeTruthy();
    await group.getByRole("radio", { name: answer!, exact: true }).check();
  }
  await expect(page.getByText("30 of 30 answered")).toBeVisible();
  // Back shows the page data of the first load; the saved answers must still show.
  await page.waitForLoadState("networkidle");
  await page.getByRole("link", { name: "Back to Certificates" }).click();
  await expect(page.getByRole("heading", { level: 1, name: "Certificates" })).toBeVisible();
  await page.goBack();
  await expect(page.getByText("30 of 30 answered")).toBeVisible();
  await page.getByRole("button", { name: "Submit" }).click();
  await expect(page.getByText("You got 30 of 30. You passed.")).toBeVisible();

  await page.getByRole("link", { name: "Back to Certificates" }).click();
  await page.getByRole("button", { name: "Create my certificate" }).click();
  await page.getByRole("textbox", { name: /Your name/ }).fill("Ada Tester");
  await page.getByRole("button", { name: "Create my certificate" }).click();

  await expect(page).toHaveURL(/\/certificates\/[0-9a-f-]{36}$/);
  await expect(page.getByRole("heading", { level: 1, name: "Certificate of practice" })).toBeVisible();
  await expect(page.getByRole("article")).toContainText("30 of 30");

  expect(aiRequests).toEqual([]);
});
