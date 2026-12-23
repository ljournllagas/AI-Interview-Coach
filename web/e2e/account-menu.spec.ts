import { expect, test, type Page } from "@playwright/test";

import { signIn, signOutFromHeader } from "./helpers";
import { resetAppState } from "./reset";

const signOutError = "Couldn't sign you out. Check your connection and try again.";

test.beforeEach(async ({ request }) => {
  await resetAppState(request);
});

const sessionStatus = async (page: Page) => (await page.request.get("/auth/me")).status();

for (const width of [320, 1280]) {
  test(`the account menu fits at ${width}px`, async ({ page }) => {
    await page.setViewportSize({ width, height: 720 });
    await signIn(page);

    const avatar = page.getByRole("button", { name: /^Account menu/ });
    const box = await avatar.boundingBox();
    expect(box!.width).toBeGreaterThanOrEqual(44);
    expect(box!.height).toBeGreaterThanOrEqual(44);

    await avatar.click();
    const menu = page.getByRole("dialog", { name: "Account" });
    await expect(menu.getByRole("button", { name: "Sign out" })).toBeInViewport({ ratio: 1 });
    await expect(menu).toBeInViewport({ ratio: 1 });
    const overflow = await page.evaluate(
      () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    );
    expect(overflow).toBeLessThanOrEqual(0);

    await page.keyboard.press("Escape");
    await expect(menu).toBeHidden();
    await expect(avatar).toBeFocused();
  });
}

for (const failure of ["503", "network failure"]) {
  test(`a failed sign-out (${failure}) keeps the session and says so`, async ({ page }) => {
    await signIn(page);
    await page.route("**/auth/logout", (route) =>
      failure === "503" ? route.fulfill({ status: 503 }) : route.abort(),
    );
    const url = page.url();

    await signOutFromHeader(page);

    await expect(page.getByRole("dialog", { name: "Account" }).getByRole("alert")).toHaveText(
      signOutError,
    );
    expect(page.url()).toBe(url);
    expect(await sessionStatus(page)).toBe(200);
  });
}

test("sign-out gets a new token when the first one is out of date", async ({ page }) => {
  await signIn(page);
  let requests = 0;
  await page.route("**/auth/logout", (route) => {
    requests += 1;
    if (requests > 1) return route.continue();
    return route.continue({ headers: { ...route.request().headers(), "x-csrf-token": "stale" } });
  });

  await signOutFromHeader(page);

  await expect(page).toHaveURL("http://localhost:3000/signin");
  expect(requests).toBe(2);
  expect(await sessionStatus(page)).toBe(401);
});

test("sign-out of an ended session opens the sign-in page without a return address", async ({
  page,
}) => {
  await signIn(page);
  await page.context().clearCookies();

  await signOutFromHeader(page);

  await expect(page).toHaveURL("http://localhost:3000/signin");
});

test("an unsaved edit is confirmed first, then the menu shows the sign-out", async ({ page }) => {
  await signIn(page);
  await page.goto("/settings");
  await page.locator("#developer-profile").getByLabel("Current role").fill("Changed");
  await page.route("**/auth/logout", (route) => route.fulfill({ status: 503 }));

  await signOutFromHeader(page);
  await page.getByRole("button", { name: "Discard and leave" }).click();

  await expect(page.getByRole("dialog", { name: "Account" }).getByRole("alert")).toHaveText(
    signOutError,
  );
});
