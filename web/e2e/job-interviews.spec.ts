import { expect, test, type Page } from "@playwright/test";

import { signIn } from "./helpers";
import { resetAppState } from "./reset";

test.beforeEach(async ({ request }) => {
  await resetAppState(request);
});

// One long word: the hardest label for every place that shows it (80 characters at most).
const label = "Acme_platform_engineering_technical_round_with_the_hiring_manager_onsite_loop_01";
const jobLabel = "Contoso final round";

const manilaDay = (daysAhead: number) =>
  new Intl.DateTimeFormat("en-CA", { timeZone: "Asia/Manila" }).format(
    Date.now() + daysAhead * 86_400_000,
  );

async function addInterviewDate(page: Page, text: string, date: string) {
  await page.getByRole("button", { name: "Add an interview date" }).click();
  await page.getByLabel("Label", { exact: true }).fill(text);
  await page.getByLabel("Round type").selectOption("technical");
  await page.getByLabel("Interview date", { exact: true }).fill(date);
  await page.getByRole("button", { name: "Save", exact: true }).click();
  await expect(page.getByRole("link", { name: text, exact: true })).toBeVisible();
}

async function expectNoOverflow(page: Page, where: string) {
  const { scrollWidth, clientWidth } = await page.evaluate(() => ({
    scrollWidth: document.documentElement.scrollWidth,
    clientWidth: document.documentElement.clientWidth,
  }));
  expect(scrollWidth, where).toBeLessThanOrEqual(clientWidth);
}

test("a saved interview date has a plan and no page overflows", async ({ page }) => {
  const errors: string[] = [];
  page.on("pageerror", (error) => errors.push(error.message));
  await signIn(page);

  await page.goto("/job-descriptions/new");
  await page.getByLabel("Name").fill("Senior Engineer at Contoso");
  await page.getByLabel("Job description text").fill("Build and run .NET services.");
  await page.getByRole("button", { name: /^Save & / }).click();
  await expect(page).toHaveURL(/\/job-descriptions\/[0-9a-f-]{36}$/);
  const jobPath = new URL(page.url()).pathname;
  await addInterviewDate(page, jobLabel, manilaDay(20));
  await expect(page.getByText(/^This week: /)).toBeVisible();

  await page.goto("/progress");
  await addInterviewDate(page, label, manilaDay(3));
  await page.getByRole("link", { name: label, exact: true }).click();
  await expect(page).toHaveURL(/\/job-interviews\/[0-9a-f-]{36}$/);
  const planPath = new URL(page.url()).pathname;
  await expect(
    page.getByText("This plan is a suggestion. It is not a hiring prediction."),
  ).toBeVisible();
  await expect(page.getByRole("heading", { name: /^Today · / })).toBeVisible();

  // A button can stick out of its card before it widens the page, and how far depends on the
  // machine's text rendering, so measure each link against its card.
  await page.setViewportSize({ width: 390, height: 900 });
  const sticking = await page.locator("main section a").evaluateAll((links) =>
    links
      .filter(
        (link) =>
          link.getBoundingClientRect().right > link.closest("section")!.getBoundingClientRect().right,
      )
      .map((link) => link.textContent),
  );
  expect(sticking, "plan links wider than their card at 390px").toEqual([]);

  const routes = [
    { path: "/progress", ready: () => page.getByRole("link", { name: label, exact: true }) },
    { path: planPath, ready: () => page.getByRole("heading", { level: 1, name: label }) },
    { path: jobPath, ready: () => page.getByRole("link", { name: jobLabel }) },
    { path: "/", ready: () => page.getByRole("link", { name: `${label} in 3 days` }) },
  ];
  for (const colorScheme of ["light", "dark"] as const) {
    await page.emulateMedia({ colorScheme });
    for (const width of [390, 1440]) {
      await page.setViewportSize({ width, height: 900 });
      for (const { path, ready } of routes) {
        await page.goto(path);
        await expect(ready()).toBeVisible();
        await expectNoOverflow(page, `${path} at ${width}px, ${colorScheme}`);
      }
    }
  }

  // The open form and the delete confirmation on a narrow screen.
  await page.setViewportSize({ width: 390, height: 900 });
  await page.goto(jobPath);
  // The job description has its own Edit button; take the one of the row.
  await page.getByRole("list", { name: "Interview dates" }).getByRole("button", { name: "Edit" }).click();
  await expect(page.getByLabel("Label", { exact: true })).toHaveValue(jobLabel);
  await expectNoOverflow(page, "job page with the form open at 390px");
  await page.getByRole("list", { name: "Interview dates" }).getByRole("button", { name: "Delete" }).click();
  const dialog = page.getByRole("dialog", { name: "Delete this interview date?" });
  await expect(dialog).toBeVisible();
  // A fixed dialog never widens the document, so measure the dialog itself.
  await expect(dialog).toBeInViewport({ ratio: 1 });
  expect(await dialog.evaluate((node) => node.scrollWidth - node.clientWidth)).toBeLessThanOrEqual(0);
  expect(errors).toEqual([]);
});

test("a real interview becomes a record and a question becomes a practice drill", async ({ page }) => {
  const errors: string[] = [];
  page.on("pageerror", (error) => errors.push(error.message));
  await signIn(page);
  await page.goto("/progress");
  await addInterviewDate(page, label, manilaDay(0));

  await expect(page.getByRole("heading", { name: "How did it go?" })).toBeVisible();
  await page.getByRole("link", { name: "Add the record" }).click();
  await expect(page).toHaveURL(/\/job-interviews\/[0-9a-f-]{36}\/record$/);
  const recordPath = new URL(page.url()).pathname;

  // One long word again, so that a question can also widen the page.
  const badly = "How_would_you_design_an_idempotent_payment_endpoint_behind_a_retrying_client?";
  await page
    .getByLabel("Write one question on each line")
    .fill(`${badly}\nWhat is dependency injection?`);
  await page.getByRole("button", { name: "Add questions" }).click();
  const first = page.getByRole("list", { name: "Questions" }).getByRole("listitem").first();
  await first.getByLabel("Went badly").check();
  await page.getByRole("button", { name: "Save", exact: true }).click();
  await expect(page.getByText("Saved.", { exact: true })).toBeVisible();

  for (const colorScheme of ["light", "dark"] as const) {
    await page.emulateMedia({ colorScheme });
    for (const width of [390, 1440]) {
      await page.setViewportSize({ width, height: 900 });
      await page.goto(recordPath);
      await expect(first.getByRole("button", { name: "Practice this question" })).toBeVisible();
      await expectNoOverflow(page, `record at ${width}px, ${colorScheme}`);
    }
  }

  await first.getByRole("button", { name: "Practice this question" }).click();
  await expect(page).toHaveURL(/\/practice\/[0-9a-f-]{36}$/);
  await expect(page.getByText(badly)).toBeVisible();
  expect(errors).toEqual([]);
});
