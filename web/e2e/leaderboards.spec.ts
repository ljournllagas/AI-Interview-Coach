import { expect, test } from "@playwright/test";

import { completeOnboardingViaApi, enterOnboarding, signIn } from "./helpers";
import { resetAppState } from "./reset";

const board = "/career-profiles/dotnet-backend-engineer/leaderboard";

// One line, so the editor's auto-indent and auto-close cannot change it.
const passingSolution = [
  "using System; using System.Collections.Generic;",
  "public static class Solution { public static int[] DistinctInOrder(int[] values) {",
  "if (values is null) throw new ArgumentNullException(nameof(values));",
  "var seen = new HashSet<int>(); var result = new List<int>();",
  "foreach (var value in values) if (seen.Add(value)) result.Add(value);",
  "return result.ToArray(); } }",
].join(" ");

test.beforeEach(async ({ request }) => {
  await resetAppState(request);
});

test("an existing user sees the leaderboard notice until they confirm it", async ({ page }) => {
  await enterOnboarding(page);
  await completeOnboardingViaApi(page, undefined, { leaderboardNotice: false });
  await page.goto("/");

  const notice = page.getByRole("dialog", { name: "Leaderboards are here" });
  await expect(notice).toBeVisible();
  await page.keyboard.press("Escape");
  await expect(notice).toBeHidden();

  await page.reload();
  await expect(notice).toBeVisible();
  await notice.getByRole("button", { name: "Continue" }).click();
  await expect(notice).toBeHidden();

  await page.reload();
  await expect(page.getByRole("heading", { name: /^Welcome/ })).toBeVisible();
  await expect(notice).toHaveCount(0);
});

test("a Coding Lab pass earns Signal Points that show on the board and the Dashboard", async ({ page }) => {
  await signIn(page);

  await page.goto(board);
  await expect(page.getByText("No one has earned Signal Points on this profile this week.")).toBeVisible();
  await expect(page.getByRole("navigation", { name: "Time window" })).toBeVisible();
  const levels = page.getByRole("navigation", { name: "Target level" });
  await levels.getByRole("link", { name: "Senior" }).click();
  await expect(page.getByText("No one has earned Signal Points at this level this week.")).toBeVisible();
  await expect(levels.getByRole("link", { name: "Senior" })).toHaveAttribute("aria-current", "page");

  await page.goto("/coding?challenge=distinct-in-order#challenge-distinct-in-order");
  const card = page.locator("#challenge-distinct-in-order");
  const editor = card.locator(".monaco-editor").first();
  await expect(editor).toBeVisible();
  await editor.locator(".view-lines").click();
  await page.keyboard.press("Control+A");
  await page.keyboard.insertText(passingSolution);
  await card.getByRole("button", { name: "Run tests for Distinct values in order" }).click();
  await expect(card.getByText("+10 Signal Points")).toBeVisible({ timeout: 60_000 });

  await page.goto(board);
  const ownRow = page.getByRole("row").filter({ hasText: "Your row" });
  await expect(ownRow).toContainText("You");
  await expect(ownRow.getByRole("cell").last()).toHaveText("10");

  // R13: the player card. There is nothing to report on your own.
  await ownRow.getByRole("button").click();
  const playerCard = page.getByRole("dialog");
  await expect(playerCard.getByText(/^Joined /)).toBeVisible();
  await expect(playerCard.getByRole("button", { name: "Report name" })).toHaveCount(0);
  await page.keyboard.press("Escape");
  await expect(playerCard).toBeHidden();

  await page.goto("/");
  await expect(page.getByText("10 points this week")).toBeVisible();

  await page.goto("/settings#leaderboards");
  // A click before React hydrates the switch does not stick.
  await page.waitForLoadState("networkidle");
  const settings = page.locator("#leaderboards");
  await settings.getByRole("switch", { name: "Show me on leaderboards" }).uncheck();
  await settings.getByRole("button", { name: "Save" }).click();
  await expect(settings.getByText("Saved")).toBeVisible();

  await page.goto(board);
  await expect(page.getByText("You are hidden from leaderboards.")).toBeVisible();
});
