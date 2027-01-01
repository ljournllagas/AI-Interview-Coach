import { expect, test, type Page } from "@playwright/test";

import { apiJson, signIn } from "./helpers";
import { resetAppState } from "./reset";

const last = "distinct-in-order";
// One line, so the editor's auto-indent and auto-close cannot change it.
const solution = [
  "using System; using System.Collections.Generic;",
  "public static class Solution { public static int[] DistinctInOrder(int[] values) {",
  "if (values is null) throw new ArgumentNullException(nameof(values));",
  "var seen = new HashSet<int>(); var result = new List<int>();",
  "foreach (var value in values) if (seen.Add(value)) result.Add(value);",
  "return result.ToArray(); } }",
].join(" ");

/** The size in points of each page of the printed document. */
async function printedPages(page: Page, format: "A4" | "Letter") {
  const pdf = (await page.pdf({ format, preferCSSPageSize: true })).toString("latin1");
  return [...pdf.matchAll(/\/MediaBox\s*\[\s*0 0 ([\d.]+) ([\d.]+)\s*\]/g)].map((box) => ({
    width: Number(box[1]),
    height: Number(box[2]),
  }));
}

test.beforeEach(async ({ request }) => {
  await resetAppState(request);
});

test("a learner earns, prints and deletes a certificate without AI", async ({ page }) => {
  const aiRequests: string[] = [];
  page.on("request", (request) => {
    if (/\/feedback|answer-coach|explain|live-token|generativelanguage/.test(request.url())) {
      aiRequests.push(request.url());
    }
  });
  await signIn(page);

  const challenges = await apiJson<{ key: string; careerProfileKey: string }[]>(
    page,
    "/api/v1/coding-challenges",
  );
  const rest = challenges
    .filter((item) => item.careerProfileKey === "dotnet-backend-engineer" && item.key !== last)
    .map((item) => item.key);
  await apiJson(page, "/api/v1/test/coding-passes", { method: "POST", data: { challengeKeys: rest } });

  const stateLoaded = page.waitForResponse((response) => response.url().includes("/api/v1/certificates?"));
  await page.goto(`/coding?challenge=${last}#challenge-${last}`);
  await stateLoaded;
  const card = page.locator(`#challenge-${last}`);
  const editor = card.locator(".monaco-editor").first();
  await expect(editor).toBeVisible();
  await editor.locator(".view-lines").click();
  await page.keyboard.press("Control+A");
  await page.keyboard.insertText(solution);
  await card.getByRole("button", { name: "Run tests for Distinct values in order" }).click();
  await expect(card.getByText("That was the last one.")).toBeVisible({ timeout: 60_000 });

  // The run is saved, so leaving the page asks nothing.
  await card.getByRole("link", { name: "Create my certificate" }).click();
  await expect(page).toHaveURL(/\/certificates\?profile=dotnet-backend-engineer$/);
  await expect(page.getByRole("heading", { level: 2, name: "Coding Lab" })).toBeVisible();
  // No Knowledge Check is passed, so these belong to the Coding Lab part.
  const section = page.locator("#main-content");
  await section.getByRole("button", { name: "Create my certificate" }).click();
  await section.getByRole("textbox", { name: /Your name/ }).fill("Ada Tester");
  await section.getByRole("button", { name: "Create my certificate" }).click();

  await expect(page).toHaveURL(/\/certificates\/[0-9a-f-]{36}$/);
  const certificate = new URL(page.url()).pathname;
  await expect(page.getByRole("heading", { level: 1, name: "Certificate of practice" })).toBeVisible();
  await expect(page.getByRole("article").getByText("Ada Tester")).toBeVisible();

  for (const format of ["A4", "Letter"] as const) {
    const pages = await printedPages(page, format);
    expect(pages, `${format}: one page`).toHaveLength(1);
    expect(pages[0].width, `${format}: landscape`).toBeGreaterThan(pages[0].height);
  }

  await page.setViewportSize({ width: 320, height: 800 });
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
  expect(overflow, "horizontal scroll at 320px").toBeLessThanOrEqual(0);
  await page.setViewportSize({ width: 1280, height: 900 });

  // A move inside the app must take the landscape rule away with the page.
  await page.locator('nav[aria-label="Main"]:visible').getByRole("link", { name: "Certificates" }).click();
  await expect(page.getByRole("heading", { level: 1, name: "Certificates" })).toBeVisible();
  const list = (await printedPages(page, "A4"))[0];
  expect(list.height, "Certificates prints upright").toBeGreaterThan(list.width);

  await page.goto("/certificates/00000000-0000-0000-0000-000000000000");
  await expect(page.getByRole("heading", { name: "This page doesn't exist" })).toBeVisible();

  await page.goto(certificate);
  // A click before React hydrates the button does not stick.
  await page.waitForLoadState("networkidle");
  await page.getByRole("button", { name: "Delete", exact: true }).click();
  await page.getByRole("dialog").getByRole("button", { name: "Delete", exact: true }).click();
  await expect(page).toHaveURL(/\/certificates\?profile=dotnet-backend-engineer$/);
  await expect(page.getByText(/^You passed all /)).toBeVisible();

  expect(aiRequests).toEqual([]);
});
