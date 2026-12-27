import { expect, test, type Page } from "@playwright/test";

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

const chunkSolution = [
  "using System; using System.Collections.Generic; using System.Linq;",
  "public static class Solution { public static List<List<int>> ChunkBySize(int[] values, int size) {",
  "if (values is null) throw new ArgumentNullException(nameof(values));",
  "if (size <= 0) throw new ArgumentException(nameof(size)); var result = new List<List<int>>();",
  "for (var i = 0; i < values.Length; i += size) result.Add(values.Skip(i).Take(size).ToList());",
  "return result; } }",
].join(" ");

/** Types a solution into the open Coding Lab challenge and waits for its points. */
async function pass(page: Page, key: string, title: string, solution: string) {
  const card = page.locator(`#challenge-${key}`);
  const editor = card.locator(".monaco-editor").first();
  await expect(editor).toBeVisible();
  await editor.locator(".view-lines").click();
  await page.keyboard.press("Control+A");
  await page.keyboard.insertText(solution);
  await card.getByRole("button", { name: `Run tests for ${title}` }).click();
  await expect(card.getByText("+10 Signal Points")).toBeVisible({ timeout: 60_000 });
}

test.beforeEach(async ({ request }) => {
  await resetAppState(request);
});

test("an existing user sees the leaderboard notice until they confirm it", async ({ page }) => {
  await enterOnboarding(page);
  await completeOnboardingViaApi(page, undefined, { leaderboardNotice: false });
  await page.goto("/");

  const notice = page.getByRole("dialog", { name: "Choose if you want to be on leaderboards" });
  await expect(notice).toBeVisible();
  await page.keyboard.press("Escape");
  await expect(notice).toBeHidden();

  await page.reload();
  await expect(notice).toBeVisible();
  await expect(notice.getByRole("switch", { name: "Show me on leaderboards" })).not.toBeChecked();
  await notice.getByRole("button", { name: "Continue" }).click();
  await expect(notice).toBeHidden();

  await page.reload();
  await expect(page.getByRole("heading", { name: /^Welcome/ })).toBeVisible();
  await expect(notice).toHaveCount(0);
  await page.goto(board);
  await expect(page.getByText("You are hidden from leaderboards.")).toBeVisible();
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
  await pass(page, "distinct-in-order", "Distinct values in order", passingSolution);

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

test("two members can follow, cheer, challenge and block", async ({ page, browser }) => {
  test.setTimeout(300_000);
  const context = await browser.newContext({
    extraHTTPHeaders: {
      "X-Test-Email": "rival@example.test",
      "X-Test-Google-Sub": "test-sub:rival@example.test",
    },
  });
  const rival = await context.newPage();
  const ownRow = (of: Page) => of.locator("tbody tr").filter({ hasText: "Your row" });
  const otherRow = (of: Page) => of.locator("tbody tr").filter({ hasNotText: "Your row" });

  await signIn(page);
  await page.goto("/coding?challenge=distinct-in-order#challenge-distinct-in-order");
  await pass(page, "distinct-in-order", "Distinct values in order", passingSolution);
  await signIn(rival);
  await rival.goto("/coding?challenge=chunk-by-size#challenge-chunk-by-size");
  await pass(rival, "chunk-by-size", "Chunk values by size", chunkSolution);

  // R31, R34: follow and kudos from the player card.
  await rival.goto(board);
  await otherRow(rival).getByRole("button").click();
  const rivalCard = rival.getByRole("dialog");
  await rivalCard.getByRole("button", { name: "Follow" }).click();
  await expect(rivalCard.getByRole("button", { name: "Unfollow" })).toBeVisible();
  await rivalCard.getByRole("button", { name: "Send kudos" }).click();
  await expect(rivalCard.getByRole("button", { name: "Take back kudos" })).toBeVisible();
  await rival.keyboard.press("Escape");
  await rival.getByRole("navigation", { name: "Members" }).getByRole("link", { name: "Following" }).click();
  await expect(rival).toHaveURL(/filter=following/);
  await expect(otherRow(rival)).toHaveCount(1);

  // R37: the challenge.
  await page.goto(board);
  await expect(ownRow(page).getByText("1 person cheered you this week")).toBeVisible();
  await otherRow(page).getByRole("button").click();
  const card = page.getByRole("dialog");
  await card.getByLabel("Challenge to send").selectOption({ label: "Distinct values in order" });
  await card.getByRole("button", { name: "Challenge", exact: true }).click();
  await expect(card.getByText("Challenge sent.")).toBeVisible();
  await page.keyboard.press("Escape");

  await rival.goto(board);
  await expect(rival.getByText("challenged you to pass Distinct values in order.")).toBeVisible();
  await rival.getByRole("link", { name: "Open in Coding Lab" }).click();
  await pass(rival, "distinct-in-order", "Distinct values in order", passingSolution);

  await page.goto(board);
  await expect(ownRow(page).getByRole("cell").last()).toHaveText("15");

  // R42a: a block removes the other row, and Settings can undo it.
  await otherRow(page).getByRole("button").click();
  await card.getByRole("button", { name: "Block", exact: true }).click();
  await card.getByRole("button", { name: "Block member" }).click();
  await expect(card).toBeHidden();
  await expect(otherRow(page)).toHaveCount(0);
  await page.goto("/settings#leaderboards");
  await expect(page.locator("#leaderboards").getByRole("button", { name: /^Unblock / })).toBeVisible();

  await context.close();
});
