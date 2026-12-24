import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { OnboardingFlow } from "@/components/onboarding/onboarding-flow";
import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { LeaderboardMe } from "@/lib/leaderboards/types";
import type { GeminiKeyMetadata, OnboardingStep, OnboardingView } from "@/lib/onboarding/types";

type Profile = {
  displayName: string | null;
  currentRole: string | null;
  yearsExperience: number | null;
  defaultTargetLevel: string | null;
};

type Selection = {
  profileKey: string;
  displayName: string;
  description: string;
  isPrimary: boolean;
  selectedAt: string;
};

type CareerProfileOption = { key: string; displayName: string; description: string };

function localPath(value: string | string[] | undefined): string {
  if (typeof value !== "string") return "/";
  if (!value.startsWith("/") || value.startsWith("//") || value.includes("\\")) return "/";
  return value;
}

export const metadata = {
  title: "Onboarding - AI Interview Coach",
};

export default async function OnboardingPage({
  searchParams,
}: {
  searchParams: Promise<Record<string, string | string[] | undefined>>;
}) {
  const params = await searchParams;
  const path = (await headers()).get("x-pathname") ?? "/onboarding";
  const returnUrl = localPath(params.returnUrl);
  const editMode = params.mode === "edit";
  let onboarding: OnboardingView;
  let profile: Profile;
  let selections: { profiles: Selection[] };
  let careerProfiles: CareerProfileOption[];
  let keyMetadata: GeminiKeyMetadata;
  let leaderboard: LeaderboardMe | null;

  try {
    [onboarding, profile, selections, careerProfiles, keyMetadata, leaderboard] = await Promise.all([
      serverApiJson<OnboardingView>("/api/v1/onboarding"),
      serverApiJson<Profile>("/api/v1/developer-profile"),
      serverApiJson<{ profiles: Selection[] }>("/api/v1/career-profile-selections"),
      serverApiJson<CareerProfileOption[]>("/api/v1/career-profiles"),
      serverApiJson<GeminiKeyMetadata>("/api/v1/settings/gemini-key"),
      // An older API has no leaderboard route; onboarding then asks for AI Consent only (R22).
      serverApiJson<LeaderboardMe>("/api/v1/leaderboard/me").catch((error: unknown) => {
        if (error instanceof ApiError && (error.status === 403 || error.status === 404)) return null;
        throw error;
      }),
    ]);
  } catch (error) {
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;
    throw error;
  }

  if (onboarding.completedAt && !editMode) {
    redirect("/");
  }

  const requestedStep = typeof params.step === "string" ? params.step : null;
  if (!editMode && onboarding.currentStep && requestedStep !== onboarding.currentStep) {
    redirect(
      `/onboarding?step=${encodeURIComponent(onboarding.currentStep)}&returnUrl=${encodeURIComponent(returnUrl)}`,
    );
  }

  const initialStep: OnboardingStep = editMode
    ? (["profile", "career-profiles", "gemini-key", "consent"].includes(requestedStep ?? "")
        ? (requestedStep as OnboardingStep)
        : "profile")
    : onboarding.currentStep ?? "profile";

  return (
    <OnboardingFlow
      initialOnboarding={onboarding}
      initialStep={initialStep}
      editMode={editMode}
      returnUrl={returnUrl}
      profile={profile}
      selections={selections.profiles}
      careerProfiles={Array.isArray(careerProfiles) ? careerProfiles : []}
      keyMetadata={keyMetadata}
      leaderboard={leaderboard}
    />
  );
}
