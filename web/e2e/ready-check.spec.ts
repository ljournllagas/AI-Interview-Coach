import { expect, test } from "@playwright/test";

// A visitor with no session. The page calls no API, so nothing is reset (F12 R1, R13, R16, R17).
test("a visitor answers the ready check at 320 px", async ({ page }) => {
  const errors: string[] = [];
  page.on("console", (message) => {
    if (message.type() === "error") errors.push(message.text());
  });
  page.on("pageerror", (error) => errors.push(error.message));
  const calls: string[] = [];
  page.on("request", (request) => {
    if (/^\/(api|auth)\//.test(new URL(request.url()).pathname)) calls.push(request.url());
  });
  const fits = () =>
    page.evaluate(
      () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    );
  const title = page.getByRole("heading", { level: 1 });
  const next = page.getByRole("button", { name: "Next", exact: true });

  await page.setViewportSize({ width: 320, height: 700 });
  await page.goto("/ready");

  for (const language of ["C#", "Python", "JavaScript"]) {
    await page.getByRole("radio", { name: language, exact: true }).check();
    await next.click();

    for (let number = 1; number <= 5; number++) {
      await expect(page.getByText(`Question ${number} of 5 · ${language}`)).toBeVisible();
      await expect(title).toBeFocused();
      expect(await fits(), `${language} question ${number}`).toBeLessThanOrEqual(0);
      // No ligatures: a learner must see `<=` as the two characters to type.
      await expect(page.locator("pre")).toHaveCSS("font-variant-ligatures", "none");
      await page.getByRole("radio", { name: "I am not sure" }).check();
      await next.click();
    }

    await expect(title).toHaveText("Start with a free course");
    await expect(title).toBeFocused();
    expect(await fits(), `${language} result`).toBeLessThanOrEqual(0);
    await page.getByRole("button", { name: "See free courses" }).click();
    await expect(page.getByRole("heading", { name: "Free courses" })).toBeFocused();

    await page.reload();
    await expect(page.getByRole("group", { name: "Which language do you know best?" })).toBeVisible();
  }

  expect(calls).toEqual([]);
  expect(errors).toEqual([]);
});
