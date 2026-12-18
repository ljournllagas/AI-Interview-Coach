import { mkdirSync } from "node:fs";
import path from "node:path";
import { expect, test, type Page } from "@playwright/test";

import { resetAppState } from "./reset";

// Visual evidence harness: signs in with the test auth handler and captures
// every top-level screen at desktop and mobile widths in light and dark.
// Screenshots land in artifacts/ui-audit/ so a reviewer can look at them.

const outDir = path.resolve(process.cwd(), "../artifacts/ui-audit");

const routes = [
  ["dashboard", "/"],
  ["career-profiles", "/career-profiles"],
  ["interviews", "/interviews"],
  ["interview-new", "/interviews/new"],
  ["job-descriptions", "/job-descriptions"],
  ["job-description-new", "/job-descriptions/new"],
  ["resumes", "/resumes"],
  ["coding", "/coding"],
  ["progress", "/progress"],
  ["settings", "/settings"],
  ["privacy", "/privacy"],
] as const;

const viewports = [
  ["desktop", { width: 1440, height: 900 }],
  ["mobile", { width: 390, height: 844 }],
] as const;

test.beforeEach(async ({ request }) => {
  await resetAppState(request);
});

async function signIn(page: Page) {
  await page.goto("/signin");
  await page.getByRole("link", { name: "Sign in with Google" }).click();
  await expect(page.getByRole("heading", { name: /Welcome back/ })).toBeVisible();
}

test("capture every screen", async ({ page }) => {
  mkdirSync(outDir, { recursive: true });

  await page.setViewportSize({ width: 1440, height: 900 });
  await page.goto("/signin");
  await page.screenshot({ path: path.join(outDir, "signin-desktop-light.png"), fullPage: true });

  await signIn(page);

  for (const [scheme, label] of [
    ["light", "light"],
    ["dark", "dark"],
  ] as const) {
    await page.emulateMedia({ colorScheme: scheme });
    for (const [name, url] of routes) {
      await page.goto(url);
      await page.waitForLoadState("networkidle");
      for (const [suffix, size] of viewports) {
        await page.setViewportSize({ width: size.width, height: size.height });
        await page.waitForTimeout(150);
        await page.screenshot({
          path: path.join(outDir, `${name}-${suffix}-${label}.png`),
          fullPage: true,
        });
      }
    }
  }
});
