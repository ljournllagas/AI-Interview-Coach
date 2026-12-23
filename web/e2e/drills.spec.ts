import { expect, test } from "@playwright/test";

import { signIn } from "./helpers";
import { resetAppState } from "./reset";

test.beforeEach(async ({ request }) => {
  await resetAppState(request);
});

test("interview drills run without an AI key and persist self-ratings", async ({ page }) => {
  const errors: string[] = [];
  const answerCoachPosts: string[] = [];
  page.on("pageerror", (error) => errors.push(`pageerror: ${error.message}`));
  page.on("console", (message) => {
    if (message.type() === "error") errors.push(`console: ${message.text()}`);
  });
  page.on("request", (request) => {
    if (request.method() === "POST" && request.url().includes("/api/v1/answer-coach/")) {
      answerCoachPosts.push(request.url());
    }
  });

  await signIn(page);
  await page.goto("/drills");

  await expect(page.getByRole("heading", { level: 1, name: "Interview Drills" })).toBeVisible();
  await expect(page.getByText(/No Gemini API key needed/)).toBeVisible();
  await expect(page.getByText("0 of 5 drilled")).toBeVisible();

  // The owner account has AI available, and the optional answer draft stays local until requested.
  const drillDraft = page.getByLabel("Write your answer (optional)");
  await expect(drillDraft).toBeVisible();
  await expect(drillDraft).toHaveAttribute("maxlength", "2000");
  await expect(
    page.getByText(
      "Your draft stays on this page until you request AI feedback. Requesting feedback saves your answer with the feedback.",
    ),
  ).toBeVisible();
  const drillCoach = page.locator('section[aria-label="AI answer coach"]').first();
  await expect(drillCoach).toBeVisible();
  await expect(drillCoach.getByRole("button", { name: "Get AI feedback" })).toBeDisabled();
  await expect(drillCoach.getByText("Write your answer to get AI feedback.")).toBeVisible();
  await expect(page.getByText("AI features need your own Gemini API key")).toHaveCount(0);
  await drillDraft.fill("Draft answer for the AI coach.");
  await expect(drillCoach.getByRole("button", { name: "Get AI feedback" })).toBeEnabled();
  await expect(
    drillCoach.getByText(
      "Requesting feedback saves your answer and feedback to your account. Your rating stays the same.",
    ),
  ).toBeVisible();
  await expect(drillDraft).toHaveValue("Draft answer for the AI coach.");
  const prepBankCoach = page.locator('#prep-bank section[aria-label="AI answer coach"]');
  await expect(prepBankCoach).toBeVisible();
  await expect(prepBankCoach.getByRole("button", { name: "Get AI feedback" })).toBeDisabled();
  await expect(page.getByText(/AI features need your own Gemini API key/)).toHaveCount(0);

  await expect(page.getByRole("heading", { level: 2, name: "Interview Prep Bank for .NET Backend Engineer" })).toBeVisible();
  await expect(page.getByText(/57 questions across 19 competencies/)).toBeVisible();
  await page.getByRole("button", { name: "Mid (19)" }).click();
  await expect(page.getByText("Showing 19 of 57 questions for .NET Backend Engineer.")).toBeVisible();
  await page.getByRole("button", { name: "Reveal model answer" }).click();
  await expect(page.getByRole("region", { name: "Model answer" })).toBeVisible();
  await expect(page.getByRole("region", { name: "Rubric signal" })).toBeVisible();
  await expect(page.getByRole("region", { name: "Source" }).getByRole("link")).toBeVisible();

  await page.getByRole("button", { name: "Reveal key points" }).click();
  await expect(page.getByRole("region", { name: "Key points" })).toBeVisible();
  await expect(page.getByRole("region", { name: "Model answer outline" })).toBeVisible();

  await page.getByRole("radio", { name: "Solid" }).check();
  await expect(page.getByRole("region", { name: "Coaching feedback" })).toBeVisible();
  await expect(page.getByText("1 of 5 drilled")).toBeVisible();
  await expect(drillDraft).toHaveValue("Draft answer for the AI coach.");
  expect(answerCoachPosts).toEqual([]);
  const announcement = page.locator(
    'section[aria-label="Career Profile and drill progress"] p[role="status"].sr-only',
  );
  await expect(announcement).toContainText("Saved rating: Solid.");
  await expect(page.getByRole("radio", { name: "Solid" })).toBeEnabled();

  // Progress survives a reload from the server even with no browser storage.
  await page.evaluate(() => window.localStorage.clear());
  await page.reload();
  await expect(page.getByText("1 of 5 drilled")).toBeVisible();

  // Reset progress clears the server rows and stays cleared after reload.
  await page.getByRole("button", { name: /Reset progress/ }).click();
  const confirmGroup = page.getByRole("group", { name: "Confirm reset progress" });
  await expect(confirmGroup).toContainText("Reset 1 saved rating for .NET Backend Engineer?");
  await confirmGroup.getByRole("button", { name: "Reset progress" }).click();
  await expect(page.getByText("0 of 5 drilled")).toBeVisible();
  await expect(confirmGroup).toHaveCount(0);
  await page.reload();
  await expect(page.getByText("0 of 5 drilled")).toBeVisible();
  expect(
    await page.evaluate(
      () =>
        Object.keys(window.localStorage).filter((key) => key.startsWith("interview-drills-v1"))
          .length,
    ),
  ).toBe(0);
  expect(answerCoachPosts).toEqual([]);

  // All eight career profiles remain reachable; Engineering Manager has its own deck.
  await page.getByRole("navigation", { name: "Career Profile" }).getByRole("button", { name: /Engineering Manager/ }).click();
  await expect(page.getByRole("heading", { name: "Drills for Engineering Manager" })).toBeVisible();
  await expect(page.getByText("0 of 6 drilled")).toBeVisible();
  await expect(page.getByRole("heading", { level: 2, name: "Interview Prep Bank for Engineering Manager" })).toBeVisible();
  await expect(page.getByText(/69 questions across 23 competencies/)).toBeVisible();
  await page.getByRole("button", { name: /AI Engineer/ }).click();
  await expect(page.getByRole("heading", { name: "Drills for AI Engineer" })).toBeVisible();
  await expect(page.getByRole("heading", { level: 2, name: "Interview Prep Bank for AI Engineer" })).toBeVisible();
  await expect(page.getByText(/66 questions across 22 competencies/)).toBeVisible();

  // Rate a drill on a different profile, then sign out and back in.
  await page.getByRole("button", { name: "Reveal key points" }).click();
  await page.getByRole("radio", { name: "Solid" }).check();
  await expect(page.getByText("1 of 5 drilled")).toBeVisible();
  await expect(announcement).toContainText("Saved rating: Solid.");
  await expect(page.getByRole("radio", { name: "Solid" })).toBeEnabled();

  await page.getByRole("banner").getByRole("button", { name: "Sign out" }).click();
  await expect(page).toHaveURL(/\/signin$/);
  await signIn(page);
  await page.goto("/drills");
  await expect(page.getByText("0 of 5 drilled")).toBeVisible();
  await expect(page.getByRole("button", { name: "Get AI feedback" })).toHaveCount(2);
  await page.getByRole("navigation", { name: "Career Profile" }).getByRole("button", { name: /AI Engineer/ }).click();
  await expect(page.getByRole("heading", { name: "Drills for AI Engineer" })).toBeVisible();
  await expect(page.getByText("1 of 5 drilled")).toBeVisible();
  const drillList = page.getByRole("complementary", { name: "Drill list" });
  await expect(drillList.getByText("Rated: Solid")).toBeVisible();
  await drillList.getByRole("button").first().click();
  await page.getByRole("button", { name: "Reveal key points" }).click();
  await expect(page.getByRole("radio", { name: "Solid" })).toBeChecked();

  expect(errors).toEqual([]);
});

test("prep bank active practice works without an AI key and persists across reload and sign-in", async ({
  page,
}) => {
  const errors: string[] = [];
  const answerCoachPosts: string[] = [];
  page.on("pageerror", (error) => errors.push(`pageerror: ${error.message}`));
  page.on("console", (message) => {
    if (message.type() === "error") errors.push(`console: ${message.text()}`);
  });
  page.on("request", (request) => {
    if (request.method() === "POST" && request.url().includes("/api/v1/answer-coach/")) {
      answerCoachPosts.push(request.url());
    }
  });
  const draftText = "Active practice draft answer written before reveal.";
  const practiceAnnouncement = page.locator(
    '#prep-bank [role="status"][aria-label="Prep Bank practice updates"]',
  );
  const prepBankCoach = page.locator('#prep-bank section[aria-label="AI answer coach"]');
  const prepBankHeading = (profileName: string) =>
    page.getByRole("heading", { level: 2, name: `Interview Prep Bank for ${profileName}` });
  const statusGroup = page.getByRole("group", { name: "Filter prep questions by status" });
  const questionList = page.getByRole("complementary", { name: "Prep question list" });
  const draftBox = page.getByLabel("Write your answer first (optional)");

  const awaitDefaultPrepBankReady = async () => {
    await expect(prepBankHeading(".NET Backend Engineer")).toBeVisible();
    await expect(statusGroup).toBeVisible();
    await expect(page.getByText("Loading saved practice progress.")).toHaveCount(0);
  };
  const assertPersistedPractice = async () => {
    await awaitDefaultPrepBankReady();
    await expect(draftBox).toHaveValue(draftText);
    await expect(page.locator("#prep-bank").getByText("Needs review", { exact: true }).first()).toBeVisible();
    await page.getByRole("button", { name: "Needs review (1)" }).click();
    await page.getByRole("button", { name: "Saved only" }).click();
    await expect(questionList.getByRole("button")).toHaveCount(1);
    await page.getByRole("button", { name: "Reveal model answer" }).click();
    await expect(page.getByRole("button", { name: "Needs practice" })).toHaveAttribute(
      "aria-pressed",
      "true",
    );
    const savedToggle = page.locator("#prep-bank").getByRole("button", { name: "Saved", exact: true });
    await expect(savedToggle).toHaveAttribute("aria-pressed", "true");
  };

  await signIn(page);
  await page.goto("/drills");
  await awaitDefaultPrepBankReady();
  await expect(prepBankCoach).toBeVisible();
  await expect(prepBankCoach.getByText("Save your draft, then get AI feedback.")).toBeVisible();
  await expect(prepBankCoach.getByRole("button", { name: "Get AI feedback" })).toBeDisabled();
  await expect(page.getByText("AI features need your own Gemini API key")).toHaveCount(0);

  await draftBox.fill(draftText);
  await page.getByRole("button", { name: "Save draft" }).click();
  await expect(practiceAnnouncement).toHaveText("Draft answer saved.");
  await expect(
    prepBankCoach.getByText("Feedback uses your saved draft. Your draft and rating stay the same."),
  ).toBeVisible();
  await expect(prepBankCoach.getByRole("button", { name: "Get AI feedback" })).toBeEnabled();

  await page.getByRole("button", { name: "Reveal model answer" }).click();
  await expect(page.getByRole("region", { name: "Model answer" })).toBeVisible();
  await expect(draftBox).toHaveValue(draftText);
  expect(answerCoachPosts).toEqual([]);

  await page.getByRole("button", { name: "Needs practice" }).click();
  await expect(practiceAnnouncement).toHaveText("Saved rating: Needs practice. Status: Needs review.");
  await expect(page.getByRole("button", { name: "Needs practice" })).toHaveAttribute(
    "aria-pressed",
    "true",
  );
  await expect(page.locator("#prep-bank").getByText("Needs review", { exact: true }).first()).toBeVisible();

  await page.getByRole("button", { name: "Save question" }).click();
  await expect(practiceAnnouncement).toHaveText("Question saved.");
  const savedToggle = page.locator("#prep-bank").getByRole("button", { name: "Saved", exact: true });
  await expect(savedToggle).toHaveAttribute("aria-pressed", "true");

  await page.getByRole("button", { name: "Needs review (1)" }).click();
  await page.getByRole("button", { name: "Saved only" }).click();
  await expect(questionList.getByRole("button")).toHaveCount(1);
  await expect(page.getByRole("button", { name: "Saved only" })).toHaveAttribute(
    "aria-pressed",
    "true",
  );

  await page.reload();
  await assertPersistedPractice();

  await page.getByRole("banner").getByRole("button", { name: "Sign out" }).click();
  await expect(page).toHaveURL(/\/signin$/);
  await signIn(page);
  await page.goto("/drills");
  await assertPersistedPractice();

  await page.getByRole("button", { name: /^All statuses/ }).click();
  await page.getByRole("button", { name: "Saved only" }).click();
  await expect(page.getByRole("button", { name: "Saved only" })).toHaveAttribute(
    "aria-pressed",
    "false",
  );
  await questionList.getByRole("button").first().click();
  await page.getByRole("button", { name: "Reveal model answer" }).click();
  await expect(page.getByRole("region", { name: "Model answer" })).toBeVisible();
  await page.getByRole("button", { name: "Clear rating" }).click();
  await expect(practiceAnnouncement).toHaveText("Rating cleared. Status: Not practiced.");
  await expect(page.locator("#prep-bank").getByText("Not practiced", { exact: true }).first()).toBeVisible();
  await expect(page.getByRole("button", { name: "Needs practice" })).toHaveAttribute(
    "aria-pressed",
    "false",
  );
  await expect(page.getByRole("region", { name: "Model answer" })).toBeVisible();

  await page.getByRole("navigation", { name: "Career Profile" }).getByRole("button", { name: /AI Engineer/ }).click();
  await expect(page.getByRole("heading", { name: "Drills for AI Engineer" })).toBeVisible();
  await expect(prepBankHeading("AI Engineer")).toBeVisible();
  await expect(statusGroup).toBeVisible();
  await expect(page.getByText("Loading saved practice progress.")).toHaveCount(0);
  await expect(draftBox).toHaveValue("");
  await expect(prepBankCoach.getByRole("button", { name: "Get AI feedback" })).toBeDisabled();
  expect(answerCoachPosts).toEqual([]);

  expect(errors).toEqual([]);
});

test("limited-mode accounts see answer coach notices with disabled feedback controls", async ({
  page,
}) => {
  const errors: string[] = [];
  const answerCoachPosts: string[] = [];
  page.on("pageerror", (error) => errors.push(`pageerror: ${error.message}`));
  page.on("console", (message) => {
    if (message.type() === "error") errors.push(`console: ${message.text()}`);
  });
  page.on("request", (request) => {
    if (request.method() === "POST" && request.url().includes("/api/v1/answer-coach/")) {
      answerCoachPosts.push(request.url());
    }
  });
  await page.setViewportSize({ width: 1280, height: 900 });
  await page.setExtraHTTPHeaders({
    "X-Test-Email": "coach-limited@example.test",
    "X-Test-Google-Sub": "test-sub:coach-limited@example.test",
  });

  await page.goto("/signin");
  await page.getByRole("link", { name: /Continue with Google/ }).click();
  await expect(page).toHaveURL(/\/onboarding\?step=profile/);
  await page.getByLabel("Display name").fill("Coach Limited");
  await page.getByLabel("Current role").fill("Career switcher");
  await page.getByRole("button", { name: "Save and continue" }).click();
  await page.getByRole("checkbox", { name: /AI Engineer/ }).check();
  await page.getByRole("button", { name: "Save and continue" }).click();
  await page.getByRole("radio", { name: /Continue in limited mode/ }).check();
  await page.getByRole("button", { name: "Continue in limited mode" }).click();
  await page.getByRole("button", { name: "Accept and finish" }).click();
  await expect(page).toHaveURL("http://localhost:3000/");

  await page.goto("/drills");
  await expect(page.getByText("0 of 5 drilled")).toBeVisible();
  await expect(page.getByRole("group", { name: "Filter prep questions by status" })).toBeVisible();
  await expect(page.getByText("Loading saved AI feedback.")).toHaveCount(0);

  const drillCoach = page.locator('section[aria-label="AI answer coach"]').first();
  const prepBankCoach = page.locator('#prep-bank section[aria-label="AI answer coach"]');
  for (const coach of [drillCoach, prepBankCoach]) {
    await expect(coach).toBeVisible();
    await expect(coach.getByRole("status")).toContainText(
      "AI features need your own Gemini API key",
    );
    await expect(coach.getByRole("link", { name: "Add Gemini API key" })).toHaveAttribute(
      "href",
      "/settings#gemini-key",
    );
    await expect(coach.getByRole("button", { name: "Get AI feedback" })).toBeDisabled();
  }

  const drillDraft = page.getByLabel("Write your answer (optional)");
  await drillDraft.fill("Limited-mode drill draft.");
  await expect(drillCoach.getByRole("button", { name: "Get AI feedback" })).toBeDisabled();
  await expect(drillDraft).toHaveValue("Limited-mode drill draft.");
  expect(answerCoachPosts).toEqual([]);
  expect(errors).toEqual([]);
});
