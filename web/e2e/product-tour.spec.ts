import { expect, test, type Locator, type Page } from "@playwright/test";

import { tourStops } from "../src/lib/tour/stops";
import { completeOnboardingViaApi, enterOnboarding, signIn } from "./helpers";
import { resetAppState } from "./reset";

const tour = (page: Page) => page.getByRole("dialog", { name: "Product tour" });
const goOn = (page: Page) => tour(page).getByRole("button", { name: /^Tap anywhere to/ });

/** Signs in a new user who has finished onboarding and has not seen the tour. */
async function signInNewUser(page: Page): Promise<void> {
  await enterOnboarding(page);
  await completeOnboardingViaApi(page, undefined, { tourSeen: false });
}

/** Adds one study workspace so the dashboard has content below the tour target. */
async function addStudyWorkspace(page: Page): Promise<void> {
  const bootstrap = await page.request
    .get("/api/v1/bootstrap")
    .then((response) => response.json() as Promise<{ csrfToken: string }>);
  const created = await page.request.post("/api/v1/study-workspaces", {
    headers: { "X-CSRF-TOKEN": bootstrap.csrfToken },
    data: {
      topic: "Tour scroll check",
      missionMarkdown: "",
      notesMarkdown: "",
      careerProfileKey: "dotnet-backend-engineer",
      competencyKey: null,
    },
  });
  expect(created.ok()).toBeTruthy();
}

/** Waits until the stop shows its full message. */
async function expectStop(page: Page, number: number): Promise<void> {
  const stop = tourStops[number - 1];
  await expect(page.locator("[data-typed]")).toHaveText(stop.message);
  await expect(page).toHaveURL(`http://localhost:3000${stop.page}`);
}

async function goToStop(page: Page, number: number): Promise<void> {
  await expectStop(page, 1);
  for (let next = 2; next <= number; next++) {
    await goOn(page).click();
    await expectStop(page, next);
  }
}

/** The tour starts after a request, so this gives it time to appear. */
async function expectNoTour(page: Page): Promise<void> {
  await expect(page.getByRole("heading", { name: /^Welcome/ })).toBeVisible();
  await page.waitForLoadState("networkidle");
  await expect(tour(page)).toHaveCount(0);
}

const tourSeen = async (page: Page) =>
  ((await (await page.request.get("/api/v1/bootstrap")).json()) as { tourSeen: boolean }).tourSeen;

async function box(locator: Locator) {
  const found = await locator.boundingBox();
  if (!found) throw new Error("The element has no box.");
  return found;
}

/** The light has a margin of 6px around the element. */
async function expectLit(page: Page, element: Locator): Promise<void> {
  await expect(async () => {
    const light = await box(page.locator("[data-tour-light]"));
    const target = await box(element);
    expect(Math.abs(light.x + 6 - target.x)).toBeLessThan(2);
    expect(Math.abs(light.y + 6 - target.y)).toBeLessThan(2);
    expect(Math.abs(light.width - 12 - target.width)).toBeLessThan(2);
  }).toPass();
}

test.beforeEach(async ({ request }) => {
  await resetAppState(request);
});

test("a new user goes through all nine stops one time", async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 800 });
  await signInNewUser(page);
  await page.goto("/");
  const entries = await page.evaluate(() => history.length);

  await goToStop(page, 2);
  await expectLit(page, page.locator('[data-tour="career-profiles"]:visible'));
  for (let next = 3; next <= tourStops.length; next++) {
    await goOn(page).click();
    await expectStop(page, next);
    // The Gemini key section must not take the focus at stop 8.
    await expect(goOn(page)).toBeFocused();
  }
  await expect(tour(page).getByRole("button", { name: "Skip" })).toHaveCount(0);
  expect(await page.evaluate(() => history.length)).toBe(entries);

  await goOn(page).click();
  await expect(tour(page)).toHaveCount(0);
  await expect(page.getByRole("button", { name: /^Account menu/ })).toBeFocused();
  await expect.poll(() => tourSeen(page)).toBe(true);

  await page.reload();
  await expectNoTour(page);
});

test("Skip stays on the page and ends the tour for good", async ({ page }) => {
  await signInNewUser(page);
  await page.goto("/");
  await goToStop(page, 3);

  await tour(page).getByRole("button", { name: "Skip" }).click();

  await expect(tour(page)).toHaveCount(0);
  await expect(page).toHaveURL("http://localhost:3000/study");
  await expect(page.getByRole("button", { name: /^Account menu/ })).toBeFocused();
  await expect.poll(() => tourSeen(page)).toBe(true);
  await page.goto("/");
  await expectNoTour(page);
});

test("a reload during the tour does not save it", async ({ page }) => {
  await signInNewUser(page);
  await page.goto("/");
  await goToStop(page, 2);

  await page.reload();
  await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
  expect(await tourSeen(page)).toBe(false);

  await page.goto("/");
  await expectStop(page, 1);
});

test("browser Back without a page load counts as a skip", async ({ page }) => {
  await signInNewUser(page);
  await page.goto("/study");
  await page.evaluate(() => void ((window as { sameDocument?: boolean }).sameDocument = true));
  const dashboard = page.getByRole("link", { name: "Dashboard", exact: true }).first();
  await dashboard.click();
  await goToStop(page, 2);

  await page.goBack();

  await expect(tour(page)).toHaveCount(0);
  await expect(page).toHaveURL("http://localhost:3000/study");
  expect(await page.evaluate(() => (window as { sameDocument?: boolean }).sameDocument)).toBe(true);
  await expect.poll(() => tourSeen(page)).toBe(true);

  await dashboard.click();
  await expectNoTour(page);
});

test("every stop fits a 320px screen", async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 568 });
  await signInNewUser(page);
  await page.goto("/");

  for (let number = 1; number <= tourStops.length; number++) {
    if (number > 1) await goOn(page).click();
    await expectStop(page, number);
    const bubble = await box(page.locator("[data-tour-bubble]"));
    const bar = await box(page.locator("[data-tour-bar]"));
    expect(bubble.x).toBeGreaterThanOrEqual(0);
    expect(bubble.y).toBeGreaterThanOrEqual(0);
    expect(bubble.x + bubble.width).toBeLessThanOrEqual(320);
    expect(bubble.y + bubble.height).toBeLessThanOrEqual(bar.y);
    expect(bar.x).toBeGreaterThanOrEqual(0);
    expect(bar.x + bar.width).toBeLessThanOrEqual(320);
    expect(bar.y + bar.height).toBeLessThanOrEqual(568);
    // The start of a tall card stays visible below the 64px header.
    if (number === 1 || number === 8) {
      expect((await box(page.locator("[data-tour-light]"))).y).toBeGreaterThanOrEqual(64);
    }
    const cursor = await box(page.locator("[data-tour-cursor]"));
    expect(cursor.y + cursor.height).toBeLessThanOrEqual(bar.y + 6);
    if (number === 2) await expectLit(page, page.locator("#main-content h1"));
  }
});

test("the light follows a scroll and a resize", async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 800 });
  await signInNewUser(page);
  await addStudyWorkspace(page);
  await page.goto("/");
  await expectStop(page, 1);
  const section = page.locator('[data-tour="next-step"]');
  const before = await box(section);

  await page.evaluate(() => window.scrollBy(0, 120));
  await expect.poll(async () => (await box(section)).y).toBeLessThan(before.y);
  await expectLit(page, section);

  await page.setViewportSize({ width: 900, height: 700 });
  await expect.poll(async () => (await box(section)).width).not.toBe(before.width);
  await expectLit(page, section);
  const bubble = await box(page.locator("[data-tour-bubble]"));
  const bar = await box(page.locator("[data-tour-bar]"));
  expect(bubble.y + bubble.height).toBeLessThanOrEqual(bar.y);
});

test("the cursor stays clear of a bubble that lies over the card", async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 568 });
  await signInNewUser(page);
  await page.goto("/");
  await expectStop(page, 1);
  const card = await box(page.locator('[data-tour="next-step"]'));
  const bar = await box(page.locator("[data-tour-bar]"));
  // The card now ends 40px above the bar, so the bubble has no free place and covers its end.
  const height = Math.ceil(card.y + card.height + bar.height + 40);
  await page.setViewportSize({ width: 320, height });

  await expect(async () => {
    const bubble = await box(page.locator("[data-tour-bubble]"));
    const cursor = await box(page.locator("[data-tour-cursor]"));
    expect((await box(page.locator("[data-tour-bar]"))).y).toBeGreaterThan(card.y + card.height);
    expect(bubble.y).toBeLessThan(card.y + card.height);
    expect(cursor.y + cursor.height).toBeLessThanOrEqual(bubble.y + 1);
  }).toPass({ timeout: 10_000 });
});

test("a card behind the header scrolls into view", async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 800 });
  await signIn(page);
  await addStudyWorkspace(page);
  await page.goto("/");
  await expect(page.getByRole("heading", { name: /^Welcome/ })).toBeVisible();
  const section = page.locator('[data-tour="next-step"]');
  await section.evaluate((element) => window.scrollBy(0, element.getBoundingClientRect().top - 30));
  await expect.poll(async () => (await box(section)).y).toBeLessThan(64);
  await page.getByRole("button", { name: /^Account menu/ }).click();
  await page.getByRole("button", { name: "Take the tour" }).click();
  await expectStop(page, 1);

  expect((await box(section)).y).toBeGreaterThanOrEqual(64);
});

test("stop 4 stays on the page without a cursor when the interview list fails", async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 568 });
  await signInNewUser(page);
  await page.goto("/");
  await expectStop(page, 1);
  // The tour asks for the list again when it starts from the menu.
  await tour(page).getByRole("button", { name: "Skip" }).click();
  await page.route("**/api/v1/interviews", (route) => route.abort());
  await page.getByRole("button", { name: /^Account menu/ }).click();
  await page.getByRole("button", { name: "Take the tour" }).click();
  await goToStop(page, 3);
  await goOn(page).click();

  await expect(page.locator("[data-typed]")).toHaveText(tourStops[3].message);
  await expect(page).toHaveURL("http://localhost:3000/study");
  await expect(page.locator("[data-tour-cursor]")).toHaveCSS("opacity", "0");
});

test("reduced motion shows the full message at once", async ({ page }) => {
  await page.emulateMedia({ reducedMotion: "reduce" });
  await signInNewUser(page);
  // Records each text that the message shows, from the first one.
  await page.addInitScript(() => {
    const seen: string[] = ((window as unknown as { seen: string[] }).seen = []);
    const read = () => {
      const text = document.querySelector("[data-typed]")?.textContent;
      if (text && seen.at(-1) !== text) seen.push(text);
      requestAnimationFrame(read);
    };
    read();
  });
  await page.goto("/");
  await expectStop(page, 1);

  expect(await page.evaluate(() => (window as unknown as { seen: string[] }).seen)).toEqual([
    tourStops[0].message,
  ]);
});

test("the keyboard alone controls the tour", async ({ page }) => {
  await signInNewUser(page);
  await page.goto("/");
  await expectStop(page, 1);
  const skip = tour(page).getByRole("button", { name: "Skip" });

  await expect(goOn(page)).toBeFocused();
  await page.keyboard.press("Enter");
  await expectStop(page, 2);
  await page.keyboard.press("Tab");
  await expect(skip).toBeFocused();
  await page.keyboard.press("Tab");
  await expect(goOn(page)).toBeFocused();
  await page.keyboard.press("Escape");

  await expect(tour(page)).toHaveCount(0);
  await expect(page).toHaveURL("http://localhost:3000/career-profiles");
  await expect.poll(() => tourSeen(page)).toBe(true);
});

test("a slow page shows Loading and can be skipped", async ({ page }) => {
  await signInNewUser(page);
  await page.goto("/");
  await goToStop(page, 2);
  await page.route(
    (url) => url.pathname === "/study",
    async (route) => {
      await new Promise((done) => setTimeout(done, 3000));
      await route.continue().catch(() => {});
    },
  );

  await goOn(page).click();
  const loading = tour(page).getByRole("button", { name: "Loading…" });
  await expect(loading).toBeFocused();
  // Playwright waits for an aria-disabled button, so the click is forced.
  await loading.click({ force: true });
  await expect(loading).toBeVisible();
  await tour(page).getByRole("button", { name: "Skip" }).click();

  await expect(tour(page)).toHaveCount(0);
});

test("the menu says so when the tour code cannot load", async ({ page }) => {
  await signIn(page);
  await page.waitForLoadState("networkidle");
  await page.route("**/_next/static/**", (route) => route.abort());

  await page.getByRole("button", { name: /^Account menu/ }).click();
  const menu = page.getByRole("dialog", { name: "Account" });
  await menu.getByRole("button", { name: "Take the tour" }).click();

  await expect(menu.getByRole("alert")).toHaveText(
    "Couldn't start the tour. Reload the page and try again.",
  );
  await expect(menu).toBeVisible();
});

test("Take the tour starts it again from another page", async ({ page }) => {
  await signIn(page);
  await page.goto("/progress");

  await page.getByRole("button", { name: /^Account menu/ }).click();
  await page
    .getByRole("dialog", { name: "Account" })
    .getByRole("button", { name: "Take the tour" })
    .click();

  await expectStop(page, 1);
});
