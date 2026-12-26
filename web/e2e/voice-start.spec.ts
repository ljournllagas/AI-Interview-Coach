import { expect, test } from "@playwright/test";

import { signIn } from "./helpers";
import { resetAppState } from "./reset";

// A fake microphone, so the real capture path runs under the real security policy.
test.use({
  permissions: ["microphone"],
  launchOptions: {
    args: ["--use-fake-device-for-media-stream", "--use-fake-ui-for-media-stream"],
  },
});

test.beforeEach(async ({ request }) => {
  await resetAppState(request);
});

test("a voice interview starts and sends microphone audio", async ({ page }) => {
  // The token and the Gemini Live socket are faked, so no model is called.
  await page.route("**/api/v1/interviews/*/live-token", (route) =>
    route.fulfill({
      json: {
        token: "test-token",
        model: "test-live",
        websocketUrl: "wss://generativelanguage.googleapis.com/ws/test",
        expiresAt: new Date(Date.now() + 30 * 60_000).toISOString(),
        newSessionExpiresAt: new Date(Date.now() + 5 * 60_000).toISOString(),
      },
    }),
  );
  let audioFrames = 0;
  await page.routeWebSocket(/generativelanguage\.googleapis\.com/, (socket) => {
    socket.onMessage((raw) => {
      const message = JSON.parse(raw.toString()) as {
        setup?: unknown;
        realtimeInput?: { audio?: { data: string } };
      };
      if (message.setup) socket.send(JSON.stringify({ setupComplete: {} }));
      if (message.realtimeInput?.audio?.data) audioFrames += 1;
    });
  });

  await signIn(page);
  await page.goto("/interviews/new");
  await page.locator('input[name="career-profile"][value="dotnet-backend-engineer"]').check();
  await page.getByRole("radio", { name: /^Senior/ }).check();
  await page.locator('input[name="channel"][value="voice"]').check();
  await page.getByRole("button", { name: "Review session plan" }).first().click();
  await page.getByRole("button", { name: "Start interview" }).click();
  await page.getByRole("dialog").getByRole("button", { name: "Accept" }).click();

  const room = page.getByRole("region", { name: "Voice interview" });
  await expect(room.getByRole("button", { name: "Done answering" })).toBeVisible();
  await expect(room.getByRole("alert")).toHaveCount(0);
  await expect.poll(() => audioFrames).toBeGreaterThan(0);
});
