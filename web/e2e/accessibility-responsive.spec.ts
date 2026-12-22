import { expect, test, type Page } from "@playwright/test";

import { signIn } from "./helpers";
import { resetAppState } from "./reset";

const widths = [320, 390, 768, 1024, 1280, 1440] as const;
const appRoutes = [
  "/",
  "/review",
  "/drills",
  "/career-profiles",
  "/interviews",
  "/interviews/new",
  "/job-descriptions",
  "/coding",
  "/glossary",
  "/progress",
  "/answers",
  "/settings",
] as const;

test.beforeEach(async ({ request }) => {
  await resetAppState(request);
});

function collectErrors(page: Page): string[] {
  const errors: string[] = [];
  page.on("pageerror", (error) => errors.push(`pageerror: ${error.message}`));
  page.on("console", (message) => {
    if (message.type() === "error") errors.push(`console: ${message.text()}`);
  });
  return errors;
}

function expectSecurityHeaders(response: { headers(): Record<string, string> } | null) {
  expect(response, "navigation response").not.toBeNull();
  const headers = response!.headers();
  expect(headers["x-content-type-options"]).toBe("nosniff");
  expect(headers["x-frame-options"]).toBe("DENY");
  expect(headers["referrer-policy"]).toBe("no-referrer");
  expect(headers["permissions-policy"]).toBe("camera=(), microphone=(self), geolocation=()");
  const csp = headers["content-security-policy"];
  expect(csp, "content-security-policy header").toBeTruthy();
  expect(csp).toContain("default-src 'self'");
  expect(csp).toContain("base-uri 'self'");
  expect(csp).toContain("object-src 'none'");
  expect(csp).toContain("frame-ancestors 'none'");
  expect(csp).toContain("form-action 'self'");
  expect(csp).toContain("worker-src 'self' blob:");
  expect(csp).toContain("connect-src");
  expect(csp).toContain("https://generativelanguage.googleapis.com");
  expect(csp).toContain("wss://generativelanguage.googleapis.com");
  expect(csp).toContain("https://*.r2.cloudflarestorage.com");
  expect(headers["strict-transport-security"], "HSTS is production-only").toBeUndefined();
}

async function assertNoOverflow(page: Page, route: string) {
  for (const width of widths) {
    await page.setViewportSize({ width, height: 900 });
    await page.evaluate(
      () => new Promise<void>((resolve) => requestAnimationFrame(() => resolve())),
    );
    const metrics = await page.evaluate(() => ({
      scrollWidth: document.documentElement.scrollWidth,
      innerWidth: window.innerWidth,
    }));
    expect(
      metrics.scrollWidth,
      `${route} at ${width}px: scrollWidth ${metrics.scrollWidth} > innerWidth ${metrics.innerWidth}`,
    ).toBeLessThanOrEqual(metrics.innerWidth);
  }
}

async function assertHeadings(page: Page, rootSelector: string, route: string) {
  const levels = await page.evaluate((selector) => {
    const root = document.querySelector(selector);
    if (!root) return [];
    const headings = [...root.querySelectorAll<HTMLElement>("h1, h2, h3, h4, h5, h6")].filter(
      (element) =>
        element.getClientRects().length > 0 &&
        element.closest('[aria-hidden="true"]') === null,
    );
    return headings.map((element) => Number(element.tagName.slice(1)));
  }, rootSelector);

  expect(levels.length, `${route}: main content has headings`).toBeGreaterThan(0);
  expect(levels[0], `${route}: first heading is h1`).toBe(1);
  for (let index = 1; index < levels.length; index += 1) {
    expect(
      levels[index],
      `${route}: heading level jumps from h${levels[index - 1]} to h${levels[index]}`,
    ).toBeLessThanOrEqual(levels[index - 1] + 1);
  }
}

async function assertAccessibleNames(page: Page, route: string) {
  const unnamed = await page.evaluate(() => {
    const selector = [
      "button",
      "a[href]",
      "input:not([type='hidden'])",
      "select",
      "textarea",
      "[role='button']",
      "[role='link']",
      "[role='switch']",
      "[role='radio']",
      "[role='checkbox']",
      "[role='tab']",
      "[role='combobox']",
      "[role='textbox']",
      "[contenteditable='true']",
    ].join(",");
    const normalize = (value: string | null | undefined) =>
      (value ?? "").replace(/\s+/g, " ").trim();

    function nameOf(element: Element): string {
      const ariaLabel = normalize(element.getAttribute("aria-label"));
      if (ariaLabel) return ariaLabel;

      const labelledBy = normalize(element.getAttribute("aria-labelledby"));
      if (labelledBy) {
        const text = labelledBy
          .split(/\s+/)
          .map((id) => normalize(document.getElementById(id)?.textContent))
          .filter(Boolean)
          .join(" ");
        if (text) return text;
      }

      if (
        element instanceof HTMLInputElement ||
        element instanceof HTMLSelectElement ||
        element instanceof HTMLTextAreaElement
      ) {
        const labels = element.labels
          ? [...element.labels].map((label) => normalize(label.textContent)).filter(Boolean).join(" ")
          : "";
        if (labels) return labels;
        if (
          element instanceof HTMLInputElement &&
          ["button", "submit", "reset"].includes(element.type) &&
          normalize(element.value)
        ) {
          return normalize(element.value);
        }
      }

      const text = normalize(element.textContent);
      if (text) return text;

      const title = normalize(element.getAttribute("title"));
      if (title) return title;

      const imageAlt = normalize(element.querySelector("img[alt]")?.getAttribute("alt"));
      if (imageAlt) return imageAlt;

      return "";
    }

    return [...document.querySelectorAll(selector)]
      .filter((element) => {
        if (!(element instanceof HTMLElement)) return false;
        if (element.closest('[aria-hidden="true"]') !== null) return false;
        const style = window.getComputedStyle(element);
        if (style.display === "none" || style.visibility === "hidden") return false;
        return element.getClientRects().length > 0;
      })
      .filter((element) => nameOf(element) === "")
      .map((element) => element.outerHTML.slice(0, 200));
  });

  expect(unnamed, `${route}: interactive elements without an accessible name`).toEqual([]);
}

test("signed-in routes stay responsive and accessible", async ({ page }) => {
  const errors = collectErrors(page);

  await page.setViewportSize({ width: 1280, height: 900 });
  await signIn(page);

  // Skip link is the first keyboard stop and moves focus into the main content.
  await page.keyboard.press("Tab");
  const skipLink = page.getByRole("link", { name: "Skip to content" });
  await expect(skipLink).toBeFocused();
  await expect(skipLink).toBeVisible();
  await page.keyboard.press("Enter");
  await expect
    .poll(() => page.evaluate(() => document.activeElement?.id))
    .toBe("main-content");

  // Mobile drawer opens, keeps focus inside, closes on Escape and restores focus.
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto("/");
  await expect(page.getByRole("heading", { name: "Welcome back" })).toBeVisible();
  const menuButton = page.getByRole("button", { name: "Open menu" });
  await menuButton.click();
  const drawer = page.getByRole("dialog", { name: "Navigation" });
  await expect(drawer).toBeVisible();
  await expect
    .poll(() => drawer.evaluate((element) => element.contains(document.activeElement)))
    .toBe(true);
  for (let step = 0; step < 12; step += 1) {
    await page.keyboard.press("Tab");
    expect(
      await drawer.evaluate((element) => element.contains(document.activeElement)),
      `focus stayed inside the drawer after Tab ${step + 1}`,
    ).toBe(true);
  }
  await page.keyboard.press("Escape");
  await expect(drawer).toBeHidden();
  await expect(menuButton).toBeFocused();

  await page.setViewportSize({ width: 1280, height: 900 });

  for (const route of appRoutes) {
    const response = await page.goto(route);
    await expect(page.locator("main#main-content")).toBeVisible();
    await expect(page.getByRole("heading", { level: 1 }).first()).toBeVisible();
    expectSecurityHeaders(response);

    await expect(page.locator('aside[aria-label="Workspace navigation"]')).toBeVisible();
    await expect(page.locator('nav[aria-label="Main"]:visible')).toBeVisible();
    if (route === "/answers") {
      await expect(page.locator('nav[aria-label="Main"] a[aria-current="page"]:visible')).toHaveCount(0);
    } else {
      await expect(
        page.locator('nav[aria-label="Main"] a[aria-current="page"]:visible').first(),
      ).toBeVisible();
    }
    if (route === "/drills") {
      await expect(
        page.getByRole("heading", { level: 2, name: "Interview Prep Bank for .NET Backend Engineer" }),
      ).toBeVisible();
      await expect(
        page.getByRole("group", { name: "Filter prep questions by status" }),
      ).toBeVisible();
      await expect(page.getByText("Loading saved practice progress.")).toHaveCount(0);
    }

    await assertAccessibleNames(page, route);
    await assertHeadings(page, "#main-content", route);
    await assertNoOverflow(page, route);
    await page.setViewportSize({ width: 1280, height: 900 });
  }

  expect(errors).toEqual([]);
});

test("signed-out sign-in route stays responsive and accessible", async ({ browser }) => {
  const context = await browser.newContext({ viewport: { width: 1280, height: 900 } });
  const page = await context.newPage();
  const errors = collectErrors(page);

  const response = await page.goto("/signin");
  await expect(page.getByRole("heading", { name: /Sign in or create an account/ })).toBeVisible();
  expectSecurityHeaders(response);
  await assertAccessibleNames(page, "/signin");
  await assertHeadings(page, "main", "/signin");
  await assertNoOverflow(page, "/signin");
  expect(errors).toEqual([]);

  // Phone widths: every text/interactive element must stay inside the viewport.
  for (const width of [320, 360, 390, 414] as const) {
    await page.setViewportSize({ width, height: 844 });
    await page.goto("/signin");
    const clipped = await page.evaluate(() => {
      const elements = [
        ...document.querySelectorAll(
          "main h1, main h2, main p, main a, main button, main img, main li, main span",
        ),
      ].filter((element) => {
        const rect = element.getBoundingClientRect();
        const style = getComputedStyle(element);
        if (rect.width === 0 || rect.height === 0) return false;
        if (style.visibility === "hidden" || style.display === "none") return false;
        if (element.closest('[aria-hidden="true"]') !== null) return false;
        return rect.left < -1 || rect.right > window.innerWidth + 1;
      });
      return elements.map((element) => ({
        tag: element.tagName,
        text: (element.textContent ?? "").trim().slice(0, 40),
        rect: element.getBoundingClientRect().toJSON(),
      }));
    });
    expect(clipped, `sign-in content clipped at ${width}px`).toEqual([]);
  }

  await context.close();
});

test("compact height tablet rail scrolls to settings", async ({ page }) => {
  await signIn(page);
  await page.setViewportSize({ width: 768, height: 650 });
  await page.goto("/glossary");
  await expect(page.getByRole("heading", { level: 1, name: "Glossary" })).toBeVisible();

  const rail = page.locator('aside[aria-label="Compact navigation"]');
  await expect(rail).toBeVisible();
  const nav = rail.locator('nav[aria-label="Main"]');
  await expect(nav).toBeVisible();
  const overflow = await nav.evaluate((element) => getComputedStyle(element).overflowY);
  expect(overflow).toBe("auto");

  const settings = rail.getByRole("link", { name: "Settings" });
  await settings.scrollIntoViewIfNeeded();
  await expect(settings).toBeVisible();
  await settings.focus();
  await expect(settings).toBeFocused();
});

test("compact height collapsed sidebar scrolls to settings", async ({ page, context }) => {
  await signIn(page);
  await context.addCookies([
    { name: "sidebar-collapsed", value: "true", url: "http://localhost:3000" },
  ]);
  await page.setViewportSize({ width: 1280, height: 650 });
  await page.goto("/glossary");
  await expect(page.getByRole("heading", { level: 1, name: "Glossary" })).toBeVisible();

  const sidebar = page.locator('aside[aria-label="Workspace navigation"]');
  await expect(sidebar).toBeVisible();
  await expect(sidebar).toHaveAttribute("data-collapsed", "true");
  const nav = sidebar.locator('nav[aria-label="Main"]');
  const overflow = await nav.evaluate((element) => getComputedStyle(element).overflowY);
  expect(overflow).toBe("auto");

  const settings = sidebar.getByRole("link", { name: "Settings" });
  await settings.scrollIntoViewIfNeeded();
  await expect(settings).toBeVisible();
  await settings.focus();
  await expect(settings).toBeFocused();
});
