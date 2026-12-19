import { ApiError, userMessage } from "@/lib/api/errors";

export type AiErrorAction = { message: string; actionHref?: string };

const keyStateCodes = new Set(["GEMINI_KEY_MISSING", "GEMINI_KEY_INVALID", "GEMINI_KEY_REVOKED"]);

export function aiErrorAction(caught: unknown): AiErrorAction | null {
  if (!(caught instanceof ApiError) || !caught.code) return null;
  switch (caught.code) {
    case "GEMINI_KEY_MISSING":
      return { message: caught.message, actionHref: "/settings#gemini-key" };
    case "GEMINI_KEY_INVALID":
    case "GEMINI_KEY_REVOKED":
    case "GEMINI_FREE_TIER_QUOTA":
    case "GEMINI_BILLING_REQUIRED":
      return { message: caught.message, actionHref: "/settings#gemini-key" };
    case "GEMINI_RATE_LIMITED":
    case "GEMINI_QUOTA_EXCEEDED":
    case "GEMINI_KEY_VERIFICATION_FAILED":
    case "GEMINI_KEY_VERIFICATION_UNAVAILABLE":
      return { message: caught.message };
    default:
      return null;
  }
}

/** True when the provider rejected the user's key, so cached AI state is stale. */
export function isKeyStateError(caught: unknown): boolean {
  return caught instanceof ApiError && typeof caught.code === "string" && keyStateCodes.has(caught.code);
}

/** Actionable provider guidance first, then the generic coded-message fallback. */
export function aiErrorMessage(caught: unknown, fallback: string): string {
  return aiErrorAction(caught)?.message ?? userMessage(caught, fallback);
}
