import { expect, test } from "@playwright/test";

const label = "Sample report. The person and the answers are not real.";

// A visitor with no session and no Gemini key. Neither page calls the API, so nothing is reset.
test("a visitor reads the sample report from the sign-in page", async ({ page }) => {
  const errors: string[] = [];
  page.on("console", (message) => {
    if (message.type() === "error") errors.push(message.text());
  });
  page.on("pageerror", (error) => errors.push(error.message));
  const apiRequests: string[] = [];
  page.on("request", (request) => {
    if (new URL(request.url()).pathname.startsWith("/api/")) apiRequests.push(request.url());
  });

  for (const colorScheme of ["light", "dark"] as const) {
    for (const width of [390, 1440]) {
      await page.emulateMedia({ colorScheme, media: "screen" });
      await page.setViewportSize({ width, height: 900 });
      await page.goto("/signin");
      await page.getByRole("link", { name: "See a sample report" }).click();

      await expect(page).toHaveURL(/\/sample-report$/);
      await expect(page.getByRole("heading", { level: 1, name: "Sample report" })).toBeVisible();
      await expect(page.getByText(label)).toBeVisible();
      await expect(page.getByRole("link", { name: "Continue with Google" })).toBeVisible();
      await expect(page.getByRole("complementary")).toBeVisible({ visible: width >= 1280 });

      const levels = await page
        .getByRole("main")
        .locator("h1, h2, h3, h4, h5, h6")
        .evaluateAll((headings) => headings.map((heading) => Number(heading.tagName[1])));
      expect(levels.filter((level) => level === 1)).toHaveLength(1);
      expect(levels.filter((level, index) => level > (levels[index - 1] ?? 0) + 1)).toEqual([]);

      // Closed answers hide the widest content, so open them all before measuring.
      const overflow = await page.evaluate(() => {
        for (const details of document.querySelectorAll("details")) details.open = true;
        return document.documentElement.scrollWidth - document.documentElement.clientWidth;
      });
      expect(overflow, `${colorScheme} at ${width}px`).toBeLessThanOrEqual(0);

      await page.emulateMedia({ media: "print" });
      await expect(page.getByText(label)).toBeVisible();
    }
  }

  expect(apiRequests).toEqual([]);
  expect(errors).toEqual([]);
});
