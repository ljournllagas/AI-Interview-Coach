import { expect, test, type Page } from "@playwright/test";

import { signIn } from "./helpers";
import { resetAppState } from "./reset";

test.beforeEach(async ({ request }) => {
  await resetAppState(request);
});

// The API's Testing-only provider answers a request that holds this marker, so no model is called.
const marker = "[e2e-fake-ai]";

async function expectNoOverflow(page: Page, where: string) {
  const size = page.viewportSize()!;
  for (const width of [390, 1440]) {
    await page.setViewportSize({ width, height: 900 });
    for (const colorScheme of ["light", "dark"] as const) {
      await page.emulateMedia({ colorScheme });
      const { scrollWidth, clientWidth } = await page.evaluate(() => ({
        scrollWidth: document.documentElement.scrollWidth,
        clientWidth: document.documentElement.clientWidth,
      }));
      expect(scrollWidth, `${where} at ${width}px ${colorScheme}`).toBeLessThanOrEqual(clientWidth);
    }
  }
  await page.setViewportSize(size);
  await page.emulateMedia({ colorScheme: "light" });
}

const question = (page: Page, sequence: number) =>
  page.getByText(`Answering now · Question ${sequence}`);

async function answer(page: Page, sequence: number) {
  await page.getByLabel("Your answer").fill(`${marker} answer ${sequence}`);
  await page.getByRole("button", { name: "Send answer" }).click();
}

test("a design round goes from setup to a report with the board and the checklist", async ({
  page,
}) => {
  const errors: string[] = [];
  page.on("pageerror", (error) => errors.push(error.message));
  await signIn(page);

  await page.goto("/interviews/new");
  await page.locator('input[name="career-profile"][value="dotnet-backend-engineer"]').check();
  await page.getByRole("radio", { name: /^Senior/ }).check();
  await page.locator('input[name="format"][value="design_round"]').check();
  await page.getByText("30 minutes", { exact: true }).click();
  await expectNoOverflow(page, "setup");
  await page.getByRole("button", { name: "Review session plan" }).first().click();

  await expect(page.getByRole("heading", { name: "Review your interview" })).toBeVisible();
  await page.getByRole("button", { name: "Start interview" }).click();

  const current = page.getByRole("region", { name: "Current question" });
  await expect(current).toContainText("What do you want to know before you start?");
  const stage = page.getByRole("list", { name: "Design stages" }).locator('[aria-current="step"]');
  await expect(stage).toContainText("Requirements");

  for (let sequence = 1; sequence <= 4; sequence++) {
    await expect(question(page, sequence)).toBeVisible();
    await answer(page, sequence);
  }
  await expect(question(page, 5)).toBeVisible();
  await expect(stage).toContainText("High-level design");

  const board = page.getByRole("region", { name: "Design board" });
  const name = board.getByLabel("Component name");
  await name.fill("API: v2 #1");
  await name.press("Enter");
  await name.fill("Orders database");
  await board.getByLabel("Component type").selectOption("database");
  await name.press("Enter");
  // From starts at the first component and To at the second.
  await board.getByRole("button", { name: "Add link" }).press("Enter");
  await expect(board.getByRole("list", { name: "Links" })).toContainText(
    "API: v2 #1 → Orders database",
  );
  await expect(board.locator('[data-mermaid-diagram="true"]')).toContainText("API: v2 #1");
  await expectNoOverflow(page, "room");

  await page.reload();
  await expect(board.getByRole("list", { name: "Components" })).toContainText("API: v2 #1");
  await answer(page, 5);
  await expect(question(page, 6)).toBeVisible();

  await page.getByRole("button", { name: "End", exact: true }).click();
  await page.getByRole("dialog").getByRole("button", { name: "End interview" }).click();

  const report = page.getByRole("region", { name: "Interview report" });
  await expect(report.getByText("Design checklist", { exact: true }).first()).toBeVisible({
    timeout: 60_000,
  });
  for (const heading of ["Requirements", "High-level design"]) {
    await expect(report.getByRole("heading", { level: 3, name: heading }).first()).toBeAttached();
  }
  const drawn = report.locator('li[id^="review-"]').filter({ hasText: "Question 5" });
  await drawn.locator("> details").evaluate((element: HTMLDetailsElement) => {
    element.open = true;
  });
  await expect(drawn.getByRole("list", { name: "Components" })).toContainText("API: v2 #1");
  await expectNoOverflow(page, "report");
  expect(errors).toEqual([]);
});
