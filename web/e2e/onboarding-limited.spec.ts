import { expect, test } from "@playwright/test";

import { skipTour } from "./helpers";
import { resetAppState } from "./reset";

test.beforeEach(async ({ request }) => {
  await resetAppState(request);
});

async function signInToOnboarding(page: import("@playwright/test").Page) {
  await page.goto("/signin");
  await page.getByRole("link", { name: /Continue with Google/ }).click();
  await expect(page).toHaveURL(/\/onboarding\?step=profile/);
}

test("limited-mode onboarding unlocks Study and Coding Lab and explains the gated interview", async ({
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 900 });
  // A new non-owner account starts without a Gemini key, so onboarding offers limited mode.
  await page.setExtraHTTPHeaders({
    "X-Test-Email": "maya@example.test",
    "X-Test-Google-Sub": "test-sub:maya@example.test",
  });
  await signInToOnboarding(page);

  // Step 1: required hint, accessible fields.
  await expect(page.getByText("Step 1 of 4")).toBeVisible();
  await expect(page.getByRole("button", { name: "Save and continue" })).toBeDisabled();
  await page.getByLabel("Display name").fill("Maya");
  await page.getByLabel("Current role").fill("Career switcher");
  await page.getByLabel("Default target level (optional)").selectOption("mid");
  await page.getByRole("button", { name: "Save and continue" }).click();

  // Step 2: profile tiles with hooks and current-role suggestions.
  await expect(page.getByRole("heading", { name: "Choose your Career Profiles" })).toBeVisible();
  await expect(page.getByRole("status")).toContainText("Select at least one profile");
  await expect(page.getByRole("checkbox", { name: "AI Engineer", exact: true })).toBeVisible();
  await expect(page.getByRole("checkbox", { name: /Security Engineer/ })).toBeVisible();
  await page.getByRole("checkbox", { name: "AI Engineer", exact: true }).check();
  await expect(page.getByRole("status")).toContainText("1 selected");
  await expect(page.getByRole("radio", { name: "Primary profile: AI Engineer" })).toBeChecked();
  await page.getByRole("button", { name: "Save and continue" }).click();

  // Step 3: explicit two-option key/limited choice; single primary action.
  await expect(page.getByRole("heading", { name: "Your Gemini API key" })).toBeVisible();
  const limitedRadio = page.getByRole("radio", { name: /Continue in limited mode/ });
  await limitedRadio.check();
  await expect(limitedRadio).toBeChecked();
  await page.getByRole("button", { name: "Continue in limited mode" }).click();

  // Step 4: scannable consent with expandable exact notice.
  await expect(
    page.getByRole("heading", { name: "What is sent to Gemini and what stays private" }),
  ).toBeVisible();
  await expect(page.getByText("Updated December 24, 2026", { exact: true })).toBeVisible();
  await page.getByText("Show full notice text").click();
  await expect(page.getByText(/Your content stays private to your account/).first()).toBeVisible();
  await expect(
    page.getByText(
      /the lesson section, reference document, Prep Bank question, model answer and rubric signal, or interview report evidence, improvement point or stronger answer with its question that you choose to explain, together with the explanation type you select/,
    ),
  ).toBeVisible();
  await expect(page.getByRole("link", { name: "Open the privacy page (new tab)" })).toBeVisible();
  await page.getByRole("button", { name: "Accept and finish" }).click();

  // Dashboard: limited status visible, primary CTA unlocks AI, no dead-end interview CTA.
  await expect(page).toHaveURL("http://localhost:3000/");
  await skipTour(page);
  await expect(page.getByRole("heading", { name: "Welcome, Maya" })).toBeVisible();
  await expect(page.getByText(/You're in limited mode/)).toHaveCount(0);
  const unlock = page.getByRole("link", { name: "Add Gemini API key" });
  await expect(unlock).toHaveCount(1);
  await expect(unlock).toHaveAttribute("href", "/settings#gemini-key");
  await expect(page.getByRole("link", { name: "Start interview" })).toHaveCount(0);
  await expect(page.getByRole("heading", { name: "AI budget" })).toHaveCount(0);
  const firstWeek = page.locator("[data-slot='card']").filter({
    has: page.getByRole("heading", { name: "Your first week" }),
  });
  await expect(
    firstWeek.getByRole("link", { name: "Try a Coding Lab challenge" }),
  ).toHaveAttribute("href", "/coding");
  await expect(
    firstWeek.getByRole("link", { name: "Try an Interview Drill" }),
  ).toHaveAttribute("href", "/drills?profile=ai-engineer");
  await expect(
    firstWeek.getByRole("link", { name: "Run a learning interview" }),
  ).toHaveAttribute("href", "/settings#gemini-key");

  // New Interview renders a focused gate instead of a fillable blocked form.
  await page.goto("/interviews/new");
  await expect(page.getByRole("heading", { name: "New Interview" })).toBeVisible();
  await expect(page.getByText(/limited mode/i).first()).toBeVisible();
  await expect(page.getByRole("link", { name: "Add Gemini API key" }).first()).toHaveAttribute(
    "href",
    "/settings#gemini-key",
  );
  await expect(page.getByRole("link", { name: "Open Study" }).first()).toBeVisible();
  await expect(page.getByRole("link", { name: "Open Coding Lab" }).first()).toBeVisible();
  await expect(page.getByRole("link", { name: "Open Interview Drills" }).first()).toHaveAttribute(
    "href",
    "/drills?profile=ai-engineer",
  );
  await expect(page.getByRole("button", { name: "Review session plan" })).toHaveCount(0);

  // Progress shows the compact AI notice and does not send the learner to a blocked interview.
  await page.goto("/progress");
  await expect(page.getByRole("heading", { level: 1 }).first()).toBeVisible();
  const progressNotice = page.locator('[data-feature="progress"]');
  await expect(progressNotice).toBeVisible();
  await expect(progressNotice).toContainText("AI features need your own Gemini API key.");
  await expect(progressNotice.getByRole("link", { name: "Add Gemini API key" })).toHaveAttribute(
    "href",
    "/settings#gemini-key",
  );

  // Settings deep link focuses the API key input and the card has one add-key action.
  await page.goto("/settings#gemini-key");
  await expect(page.locator("#gemini-key-input")).toBeVisible();
  await expect
    .poll(() => page.evaluate(() => document.activeElement?.id ?? ""))
    .toBe("gemini-key-input");
  await expect(page.getByRole("link", { name: "Get a Gemini API key" })).toBeVisible();
});

test("onboarding stays inside phone and tablet viewports in light and dark", async ({
  page,
}) => {
  await page.setViewportSize({ width: 320, height: 844 });
  await page.setExtraHTTPHeaders({
    "X-Test-Email": "phone@example.test",
    "X-Test-Google-Sub": "test-sub:phone@example.test",
  });
  await signInToOnboarding(page);

  for (const scheme of ["light", "dark"] as const) {
    await page.emulateMedia({ colorScheme: scheme });
    for (const width of [320, 390, 768] as const) {
      await page.setViewportSize({ width, height: 844 });
      await page.waitForTimeout(80);
      const overflow = await page.evaluate(
        () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
      );
      expect(overflow, `onboarding step 1 overflow at ${width} (${scheme})`).toBeLessThanOrEqual(0);
      const clipped = await page.evaluate(() => {
        return [...document.querySelectorAll("main h1, main h2, main p, main button, main a, main label")]
          .filter((element) => {
            const rect = element.getBoundingClientRect();
            const style = getComputedStyle(element);
            if (rect.width === 0 || rect.height === 0) return false;
            if (style.visibility === "hidden" || style.display === "none") return false;
            if (element.closest('[aria-hidden="true"]') !== null) return false;
            return rect.left < -1 || rect.right > window.innerWidth + 1;
          })
          .map((element) => (element.textContent ?? "").trim().slice(0, 40));
      });
      expect(clipped, `onboarding step 1 clipped at ${width} (${scheme})`).toEqual([]);
    }
  }
});
