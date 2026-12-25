import { expect, test } from "@playwright/test";

import { interviewDrills } from "../src/lib/drills/interview-drills";
import { signIn, signOutFromHeader, skipTour } from "./helpers";
import { resetAppState } from "./reset";

const dotnetDrillCount = interviewDrills["dotnet-backend-engineer"].length;
const aiDrillCount = interviewDrills["ai-engineer"].length;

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
  const practiceType = page.getByRole("navigation", { name: "Practice type" });
  await expect(
    practiceType.getByRole("link", { name: "Practice drills" }),
  ).toHaveAttribute("aria-current", "page");
  await expect(practiceType.getByRole("link", { name: "Prep Bank" })).toHaveAttribute(
    "href",
    "/drills?view=prep-bank&profile=dotnet-backend-engineer",
  );
  const profileSelect = page.getByLabel("Career Profile", { exact: true });
  await expect(profileSelect).toHaveValue("dotnet-backend-engineer");
  await expect(
    page.getByRole("heading", { level: 2, name: "Interview Prep Bank for .NET Backend Engineer" }),
  ).toHaveCount(0);
  await expect(page.getByText(`0 of ${dotnetDrillCount} drilled`)).toBeVisible();

  // The owner account has AI available, and the optional answer draft saves to the account.
  const drillDraft = page.getByLabel("Write your answer (optional)");
  await expect(drillDraft).toBeVisible();
  await expect(drillDraft).toHaveAttribute("maxlength", "2000");
  await expect(
    page
      .locator('section[aria-label="Answer draft"]:visible')
      .getByText("Saved to your account so you can compare it with the model answer."),
  ).toBeVisible();
  const drillCoach = page.locator('section[aria-label="AI answer coach"]:visible');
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

  // The reveal control precedes the coach in reading order.
  const revealButton = page.getByRole("button", { name: "Reveal key points" });
  await expect(revealButton).toBeVisible();
  expect(
    await revealButton.evaluate((button) => {
      const coach = [...document.querySelectorAll('section[aria-label="AI answer coach"]')].find(
        (section) => (section as HTMLElement).offsetParent !== null,
      );
      return Boolean(coach) &&
        Boolean(button.compareDocumentPosition(coach!) & Node.DOCUMENT_POSITION_FOLLOWING);
    }),
  ).toBe(true);

  await revealButton.click();
  await expect(page.getByRole("region", { name: "Key points" })).toBeVisible();
  await expect(page.getByRole("region", { name: "Model answer outline" })).toBeVisible();

  await page.getByRole("radio", { name: "Solid" }).check();
  await expect(page.getByRole("region", { name: "Coaching feedback" })).toBeVisible();
  await expect(page.getByText(`1 of ${dotnetDrillCount} drilled`)).toBeVisible();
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
  await expect(page.getByText(`1 of ${dotnetDrillCount} drilled`)).toBeVisible();

  // Reset progress clears the server rows and stays cleared after reload.
  await page.getByRole("button", { name: /Reset progress/ }).click();
  const confirmGroup = page.getByRole("group", { name: "Confirm reset progress" });
  await expect(confirmGroup).toContainText("Reset 1 saved rating for .NET Backend Engineer?");
  await confirmGroup.getByRole("button", { name: "Reset progress" }).click();
  await expect(page.getByText(`0 of ${dotnetDrillCount} drilled`)).toBeVisible();
  await expect(confirmGroup).toHaveCount(0);
  await page.reload();
  await expect(page.getByText(`0 of ${dotnetDrillCount} drilled`)).toBeVisible();
  expect(
    await page.evaluate(
      () =>
        Object.keys(window.localStorage).filter((key) => key.startsWith("interview-drills-v1"))
          .length,
    ),
  ).toBe(0);
  expect(answerCoachPosts).toEqual([]);

  // All career profiles remain reachable through one select; one view shows at a time.
  await profileSelect.selectOption("engineering-manager");
  await expect(page.getByRole("heading", { name: "Drills for Engineering Manager" })).toBeVisible();
  await expect(page.getByText(`0 of ${interviewDrills["engineering-manager"].length} drilled`)).toBeVisible();
  await practiceType.getByRole("link", { name: "Prep Bank" }).click();
  await expect(page).toHaveURL(/\/drills\?view=prep-bank&profile=engineering-manager$/);
  await expect(
    page.getByRole("heading", { level: 2, name: "Interview Prep Bank for Engineering Manager" }),
  ).toBeVisible();
  await expect(page.getByText(/92 questions across 23 competencies and junior, mid, senior and architect levels/)).toBeVisible();
  await practiceType.getByRole("link", { name: "Practice drills" }).click();
  await expect(page).toHaveURL(/\/drills\?view=drills&profile=engineering-manager$/);
  await expect(page.getByRole("heading", { name: "Drills for Engineering Manager" })).toBeVisible();

  await profileSelect.selectOption("ai-engineer");
  await expect(page.getByRole("heading", { name: "Drills for AI Engineer" })).toBeVisible();
  await practiceType.getByRole("link", { name: "Prep Bank" }).click();
  await expect(
    page.getByRole("heading", { level: 2, name: "Interview Prep Bank for AI Engineer" }),
  ).toBeVisible();
  await expect(page.getByText(/88 questions across 22 competencies and junior, mid, senior and architect levels/)).toBeVisible();
  await practiceType.getByRole("link", { name: "Practice drills" }).click();
  await expect(page.getByRole("heading", { name: "Drills for AI Engineer" })).toBeVisible();

  // Rate a drill on a different profile, then sign out and back in.
  await page.getByRole("button", { name: "Reveal key points" }).click();
  await page.getByRole("radio", { name: "Solid" }).check();
  await expect(page.getByText(`1 of ${aiDrillCount} drilled`)).toBeVisible();
  await expect(announcement).toContainText("Saved rating: Solid.");
  await expect(page.getByRole("radio", { name: "Solid" })).toBeEnabled();

  await signOutFromHeader(page);
  await expect(page).toHaveURL(/\/signin$/);
  await signIn(page);
  await page.goto("/drills");
  await expect(page.getByText(`0 of ${dotnetDrillCount} drilled`)).toBeVisible();
  await expect(
    page.locator('section[aria-label="AI answer coach"]:visible').getByRole("button", {
      name: "Get AI feedback",
    }),
  ).toHaveCount(1);
  await expect(page.locator("#prep-bank")).toBeHidden();
  await page.getByLabel("Career Profile", { exact: true }).selectOption("ai-engineer");
  await expect(page.getByRole("heading", { name: "Drills for AI Engineer" })).toBeVisible();
  await expect(page.getByText(`1 of ${aiDrillCount} drilled`)).toBeVisible();
  const drillList = page.getByRole("complementary", { name: "Drill list" });
  await expect(drillList.getByText("Rated: Solid")).toBeVisible();
  await drillList.getByRole("button").first().click();
  await page.getByRole("button", { name: "Reveal key points" }).click();
  // The radios speak for this attempt only; the stored rating is shown as text.
  await expect(page.getByRole("radio", { name: "Solid" })).not.toBeChecked();
  await expect(page.getByText("Last time: Solid")).toBeVisible();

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
  const filterGroup = page.getByRole("group", { name: "Filter prep questions" });
  const statusSelect = page.getByLabel("Status", { exact: true });
  const questionList = page.getByRole("complementary", { name: "Prep question list" });
  const draftBox = page.getByLabel("Write your answer first (optional)");
  const practiceType = page.getByRole("navigation", { name: "Practice type" });

  const awaitDefaultPrepBankReady = async () => {
    await expect(prepBankHeading(".NET Backend Engineer")).toBeVisible();
    await expect(filterGroup).toBeVisible();
    await expect(statusSelect).toBeVisible();
    await expect(page.getByText("Loading saved practice progress.")).toHaveCount(0);
  };
  const assertPersistedPractice = async () => {
    await awaitDefaultPrepBankReady();
    await expect(draftBox).toHaveValue(draftText);
    await expect(
      questionList.getByRole("button").first().getByText("Needs practice", { exact: true }),
    ).toBeVisible();
    await statusSelect.selectOption("needs-review");
    await page.getByRole("button", { name: "Bookmarked only" }).click();
    await expect(questionList.getByRole("button")).toHaveCount(1);
    await expect(
      questionList.getByRole("button").first().getByText("Needs practice", { exact: true }),
    ).toBeVisible();
    await page.getByRole("button", { name: "Reveal model answer" }).click();
    await expect(page.getByRole("button", { name: "Needs practice", exact: true })).toHaveAttribute(
      "aria-pressed",
      "false",
    );
    await expect(page.locator("#prep-bank").getByText("Last time: Needs practice")).toBeVisible();
    const savedToggle = page.locator("#prep-bank").getByRole("button", { name: "Bookmarked", exact: true });
    await expect(savedToggle).toHaveAttribute("aria-pressed", "true");
  };

  await signIn(page);
  await page.goto("/drills?view=prep-bank");
  await awaitDefaultPrepBankReady();
  await expect(
    practiceType.getByRole("link", { name: "Prep Bank" }),
  ).toHaveAttribute("aria-current", "page");
  await expect(page.getByRole("button", { name: "Reveal model answer" })).toBeVisible();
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

  // An unrated list row shows no practice status pill.
  const unratedRow = questionList.getByRole("button").first();
  await expect(unratedRow).not.toContainText("Not practiced");
  await expect(unratedRow).not.toContainText("Needs practice");
  await expect(unratedRow).not.toContainText("Got it");

  await page.getByRole("button", { name: "Needs practice", exact: true }).click();
  await expect(practiceAnnouncement).toContainText("Saved rating: Needs practice.");
  await expect(page.getByRole("button", { name: "Needs practice", exact: true })).toHaveAttribute(
    "aria-pressed",
    "true",
  );
  await expect(
    questionList.getByRole("button").first().getByText("Needs practice", { exact: true }),
  ).toBeVisible();

  await page.getByRole("button", { name: "Bookmark", exact: true }).click();
  await expect(practiceAnnouncement).toHaveText("Question bookmarked.");
  const savedToggle = page.locator("#prep-bank").getByRole("button", { name: "Bookmarked", exact: true });
  await expect(savedToggle).toHaveAttribute("aria-pressed", "true");

  await statusSelect.selectOption("needs-review");
  await page.getByRole("button", { name: "Bookmarked only" }).click();
  await expect(questionList.getByRole("button")).toHaveCount(1);
  await expect(page.getByRole("button", { name: "Bookmarked only" })).toHaveAttribute(
    "aria-pressed",
    "true",
  );

  await page.reload();
  await assertPersistedPractice();

  await signOutFromHeader(page);
  await expect(page).toHaveURL(/\/signin$/);
  await signIn(page);
  await page.goto("/drills?view=prep-bank");
  await assertPersistedPractice();

  await statusSelect.selectOption("all");
  await page.getByRole("button", { name: "Bookmarked only" }).click();
  await expect(page.getByRole("button", { name: "Bookmarked only" })).toHaveAttribute(
    "aria-pressed",
    "false",
  );
  await questionList.getByRole("button").first().click();
  await page.getByRole("button", { name: "Reveal model answer" }).click();
  await expect(page.getByRole("region", { name: "Model answer" })).toBeVisible();
  await page.getByRole("button", { name: "Clear rating" }).click();
  await expect(practiceAnnouncement).toHaveText("Rating cleared. Status: Not practiced.");
  // After clearing, the list row drops the status pill; only the detail header shows Not practiced.
  await expect(questionList.getByRole("button").first()).not.toContainText("Not practiced");
  await expect(page.locator("#prep-bank").getByText("Not practiced", { exact: true })).toHaveCount(1);
  await expect(page.getByRole("button", { name: "Needs practice", exact: true })).toHaveAttribute(
    "aria-pressed",
    "false",
  );
  await expect(page.getByRole("region", { name: "Model answer" })).toBeVisible();

  const profileSelect = page.getByLabel("Career Profile", { exact: true });
  await profileSelect.selectOption("ai-engineer");
  await expect(prepBankHeading("AI Engineer")).toBeVisible();
  await expect(statusSelect).toBeVisible();
  await expect(page.getByText("Loading saved practice progress.")).toHaveCount(0);
  await expect(draftBox).toHaveValue("");
  await expect(prepBankCoach.getByRole("button", { name: "Get AI feedback" })).toBeDisabled();
  expect(answerCoachPosts).toEqual([]);

  expect(errors).toEqual([]);
});

test("limited-mode accounts see compact answer coach notices without feedback controls", async ({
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
  await page.getByRole("checkbox", { name: "AI Engineer", exact: true }).check();
  await page.getByRole("button", { name: "Save and continue" }).click();
  await page.getByRole("radio", { name: /Continue in limited mode/ }).check();
  await page.getByRole("button", { name: "Continue in limited mode" }).click();
  await page.getByRole("button", { name: "Accept and finish" }).click();
  await expect(page).toHaveURL("http://localhost:3000/");
  await skipTour(page);

  await page.goto("/drills?view=drills");
  await expect(page.getByText(`0 of ${aiDrillCount} drilled`)).toBeVisible();
  const drillCoach = page.locator('section[aria-label="AI answer coach"]:visible');
  await expect(drillCoach).toBeVisible();
  await expect(drillCoach.getByRole("status")).toContainText(
    "AI features need your own Gemini API key.",
  );
  await expect(drillCoach.getByRole("link", { name: "Add Gemini API key" })).toHaveAttribute(
    "href",
    "/settings#gemini-key",
  );
  await expect(drillCoach.getByRole("button", { name: "Get AI feedback" })).toHaveCount(0);
  const drillDraft = page.getByLabel("Write your answer (optional)");
  await drillDraft.fill("Limited-mode drill draft.");
  await expect(drillCoach.getByRole("button", { name: "Get AI feedback" })).toHaveCount(0);
  await expect(drillDraft).toHaveValue("Limited-mode drill draft.");

  await page.goto("/drills?view=prep-bank");
  await expect(page.getByRole("group", { name: "Filter prep questions" })).toBeVisible();
  await expect(page.getByText("Loading saved practice progress.")).toHaveCount(0);
  await expect(page.getByText("Loading saved AI feedback.")).toHaveCount(0);
  const prepBankCoach = page.locator('#prep-bank section[aria-label="AI answer coach"]');
  await expect(prepBankCoach).toBeVisible();
  await expect(prepBankCoach.getByRole("status")).toContainText(
    "AI features need your own Gemini API key.",
  );
  await expect(prepBankCoach.getByRole("link", { name: "Add Gemini API key" })).toHaveAttribute(
    "href",
    "/settings#gemini-key",
  );
  await expect(prepBankCoach.getByRole("button", { name: "Get AI feedback" })).toHaveCount(0);

  expect(answerCoachPosts).toEqual([]);
  expect(errors).toEqual([]);
});
