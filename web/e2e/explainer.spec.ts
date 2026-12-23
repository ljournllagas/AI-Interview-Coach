import { expect, test } from "@playwright/test";

import { skipTour } from "./helpers";
import { resetAppState } from "./reset";

test.beforeEach(async ({ request }) => {
  await resetAppState(request);
});

test("limited-mode Prep Bank explainers stay disabled and never call AI on reveal or selection", async ({
  page,
}) => {
  const errors: string[] = [];
  const explainerPosts: string[] = [];
  page.on("pageerror", (error) => errors.push(`pageerror: ${error.message}`));
  page.on("console", (message) => {
    if (message.type() === "error") errors.push(`console: ${message.text()}`);
  });
  page.on("request", (request) => {
    if (request.method() === "POST" && request.url().includes("/api/v1/explainer/")) {
      explainerPosts.push(request.url());
    }
  });

  await page.setViewportSize({ width: 1280, height: 900 });
  await page.setExtraHTTPHeaders({
    "X-Test-Email": "explainer-limited@example.test",
    "X-Test-Google-Sub": "test-sub:explainer-limited@example.test",
  });

  await page.goto("/signin");
  await page.getByRole("link", { name: /Continue with Google/ }).click();
  await expect(page).toHaveURL(/\/onboarding\?step=profile/);
  await page.getByLabel("Display name").fill("Explainer Limited");
  await page.getByLabel("Current role").fill("Career switcher");
  await page.getByRole("button", { name: "Save and continue" }).click();
  await page.getByRole("checkbox", { name: /\.NET Backend Engineer/ }).check();
  await page.getByRole("button", { name: "Save and continue" }).click();
  await page.getByRole("radio", { name: /Continue in limited mode/ }).check();
  await page.getByRole("button", { name: "Continue in limited mode" }).click();
  await page.getByRole("button", { name: "Accept and finish" }).click();
  await expect(page).toHaveURL("http://localhost:3000/");
  await skipTour(page);

  await page.goto("/drills?view=prep-bank");
  await expect(page.getByRole("group", { name: "Filter prep questions" })).toBeVisible();
  await expect(page.getByText("Loading saved AI feedback.")).toHaveCount(0);

  const explainer = page.locator('#prep-bank section[aria-label="Explain this"]');
  const questionList = page.getByRole("complementary", { name: "Prep question list" });
  const assertLimitedExplainer = async () => {
    await expect(explainer).toBeVisible();
    const notice = explainer.locator('[role="status"][data-feature="explainer"]');
    await expect(notice).toContainText("AI features need your own Gemini API key");
    await expect(notice.getByRole("link", { name: "Add Gemini API key" })).toHaveAttribute(
      "href",
      "/settings#gemini-key",
    );
    const modeButton = explainer.getByRole("button", {
      name: /^Explain this simply for Prep Bank:/,
    });
    await expect(modeButton).toBeDisabled();
    await expect(
      explainer.getByRole("button", { name: /^Give another example for Prep Bank:/ }),
    ).toBeDisabled();
    await expect(
      explainer.getByRole("button", { name: /^Why does this matter\? for Prep Bank:/ }),
    ).toBeDisabled();
  };

  await page.getByRole("button", { name: "Reveal model answer" }).click();
  await assertLimitedExplainer();
  expect(explainerPosts).toEqual([]);

  await questionList.getByRole("button").nth(1).click();
  await page.getByRole("button", { name: "Reveal model answer" }).click();
  await assertLimitedExplainer();
  expect(explainerPosts).toEqual([]);
  expect(errors).toEqual([]);
});
