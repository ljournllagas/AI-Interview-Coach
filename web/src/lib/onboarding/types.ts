export type OnboardingStep = "profile" | "career-profiles" | "gemini-key" | "consent";

export type OnboardingView = {
  completedAt: string | null;
  currentStep: OnboardingStep | null;
  steps: {
    profile: { complete: boolean };
    careerProfiles: { complete: boolean; selectedProfileKeys: string[]; primaryProfileKey: string | null };
    geminiKey: { complete: boolean; state: string; source: string; limitedModeAcknowledged: boolean };
    consent: { complete: boolean; state: string; currentVersion: string };
  };
};

export type GeminiKeyMetadata = {
  state: "missing" | "active" | "invalid" | "revoked";
  source: "personal" | "app_managed" | "none";
  maskedKey: string | null;
  tier: "free" | "paid" | "unknown" | null;
  verifiedAt: string | null;
  tierObservedAt: string | null;
  invalidatedAt: string | null;
  revokedAt: string | null;
  appManagedKeyEnabled: boolean | null;
};

export const stepLabels: Record<OnboardingStep, string> = {
  profile: "Profile",
  "career-profiles": "Career profiles",
  "gemini-key": "API key",
  consent: "Privacy & AI",
};

export const stepOrder: OnboardingStep[] = ["profile", "career-profiles", "gemini-key", "consent"];
