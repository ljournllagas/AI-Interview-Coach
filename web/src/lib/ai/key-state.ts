export type KeyTier = "free" | "paid" | "unknown" | null;

export type AiConsentStateValue = "never" | "current" | "outdated" | "withdrawn";

/** Where users create their own Google Gemini API key. */
export const GEMINI_KEY_URL = "https://aistudio.google.com/apikey";

/** Why AI features are unavailable: a missing/inactive key, stale consent, or both. */
export function aiAccessBlockers(
  aiAccess: {
    aiAvailable: boolean;
    keyState: string;
    keySource?: string | null;
    limitedMode: boolean;
  },
  consentState: AiConsentStateValue = "current",
): { needsKey: boolean; needsConsent: boolean } {
  if (aiAccess.aiAvailable) return { needsKey: false, needsConsent: false };

  const hasKey = aiAccess.keyState === "active" && aiAccess.keySource !== "none";
  const needsConsent = consentState !== "current";
  const needsKey = !hasKey || aiAccess.limitedMode || !needsConsent;

  return { needsKey, needsConsent };
}

export function tierDisclosure(tier: KeyTier, source?: string | null): string | null {
  void source;
  if (tier === "free") {
    return "This Gemini API key is on the free tier. Google may use your content to improve its products. Paid-tier content is not used to improve products. Enable billing in Google AI Studio to use the paid tier.";
  }
  if (tier === "unknown") {
    return "We couldn't confirm this key's Gemini billing tier. If it is on the free tier, Google may use your content to improve its products; paid-tier content is not used to improve products.";
  }
  if (tier === "paid") {
    return "Gemini quota metadata indicates a paid tier. Google states paid-tier content is not used to improve products.";
  }
  return null;
}

export function keyUnavailableMessage(
  state: string,
  limitedMode: boolean,
  source?: string | null,
): string {
  void source;
  if (limitedMode) {
    return "You're in limited mode. AI features need your own Gemini API key. Add one to enable them; key-free Study tools, Career Profiles, available Coding Lab challenges and Interview Drills stay available.";
  }
  if (state === "invalid") {
    return "Your Gemini API key was rejected by Google. Replace it in Settings to use AI features.";
  }
  if (state === "revoked") {
    return "You revoked your Gemini API key. Add a new key in Settings to use AI features.";
  }
  return "AI features need your own Gemini API key. Add one to enable them; key-free Study tools, Career Profiles, available Coding Lab challenges and Interview Drills stay available.";
}

export function addKeyHref(fromOnboarding = false): string {
  return fromOnboarding ? "/onboarding?step=gemini-key" : "/settings#gemini-key";
}
