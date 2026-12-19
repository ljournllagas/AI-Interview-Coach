import { describe, expect, it } from "vitest";

import { aiErrorAction, aiErrorMessage, isKeyStateError } from "./ai-errors";
import { ApiError } from "./errors";

describe("ai error mapping", () => {
  it("maps provider key, quota and billing codes to actionable actions", () => {
    expect(aiErrorAction(new ApiError(409, "Add a Gemini API key.", "GEMINI_KEY_MISSING"))).toEqual({
      message: "Add a Gemini API key.",
      actionHref: "/settings#gemini-key",
    });
    for (const code of [
      "GEMINI_KEY_INVALID",
      "GEMINI_KEY_REVOKED",
      "GEMINI_FREE_TIER_QUOTA",
      "GEMINI_BILLING_REQUIRED",
    ]) {
      expect(aiErrorAction(new ApiError(429, "Action needed.", code))?.actionHref).toBe(
        "/settings#gemini-key",
      );
    }
    expect(
      aiErrorAction(new ApiError(429, "Rate limit reached. Wait 42s and try again.", "GEMINI_RATE_LIMITED")),
    ).toEqual({ message: "Rate limit reached. Wait 42s and try again." });
    expect(aiErrorAction(new ApiError(429, "Quota reached.", "GEMINI_QUOTA_EXCEEDED"))).toEqual({
      message: "Quota reached.",
    });
    expect(aiErrorAction(new ApiError(400, "Other", "VALIDATION_FAILED"))).toBeNull();
    expect(aiErrorAction(new Error("boom"))).toBeNull();
  });

  it("identifies key-state errors and falls back to userMessage", () => {
    expect(isKeyStateError(new ApiError(409, "x", "GEMINI_KEY_INVALID"))).toBe(true);
    expect(isKeyStateError(new ApiError(429, "x", "GEMINI_RATE_LIMITED"))).toBe(false);
    expect(isKeyStateError(new Error("x"))).toBe(false);
    expect(aiErrorMessage(new ApiError(429, "Free-tier quota reached.", "GEMINI_FREE_TIER_QUOTA"), "fallback")).toBe(
      "Free-tier quota reached.",
    );
    expect(aiErrorMessage(new Error("boom"), "fallback")).toBe("fallback");
  });
});
