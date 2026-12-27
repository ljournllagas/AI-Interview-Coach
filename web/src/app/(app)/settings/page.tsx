import { headers } from "next/headers";
import Link from "next/link";
import { redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { DeleteAllData } from "@/components/deletion/delete-all-data";
import { AccountSection } from "@/components/settings/account-section";
import { AppearanceForm, type Theme } from "@/components/settings/appearance-form";
import { BudgetForm } from "@/components/settings/budget-form";
import {
  CareerProfilesSection,
  type ProfileOption,
  type SelectedProfileRow,
} from "@/components/settings/career-profiles-section";
import { DeveloperProfileForm, type DeveloperProfile } from "@/components/settings/developer-profile-form";
import { GeminiKeySection } from "@/components/settings/gemini-key-section";
import { LeaderboardsSection } from "@/components/settings/leaderboards-section";
import { PrivacySection, type AiConsent } from "@/components/settings/privacy-section";
import { SettingsNav } from "@/components/settings/settings-nav";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { LinkButton } from "@/components/ui/button";
import { PageHeader } from "@/components/ui/page-header";
import { StatusPill } from "@/components/ui/status-pill";
import type { Bootstrap } from "@/lib/api/client";
import { aiAccessBlockers } from "@/lib/ai/key-state";
import type { GeminiKeyMetadata, OnboardingView } from "@/lib/onboarding/types";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { LeaderboardMe } from "@/lib/leaderboards/types";

type SettingsView = {
  theme: Theme;
  monthlyBudgetPhp: number;
  defaultDurationMinutes: number;
  aiConsent: AiConsent;
  voiceConsent: AiConsent;
};

const sections = [
  { id: "appearance", label: "Appearance" },
  { id: "developer-profile", label: "Developer Profile" },
  { id: "career-profiles", label: "Career Profiles" },
  { id: "leaderboards", label: "Leaderboards" },
  { id: "gemini-key", label: "Gemini API key" },
  { id: "ai-budget", label: "AI Budget" },
  { id: "privacy", label: "Privacy" },
  { id: "data", label: "Data" },
  { id: "account", label: "Account" },
];

export default async function SettingsPage() {
  const path = (await headers()).get("x-pathname") ?? "/settings";
  let settings: SettingsView;
  let profile: DeveloperProfile;
  let careerProfiles: ProfileOption[];
  let selections: { profiles: SelectedProfileRow[] };
  let keyMetadata: GeminiKeyMetadata;
  let onboarding: OnboardingView;
  let email: string;
  let bootstrap: Bootstrap | null = null;
  let budget: { spentPhp: number; capPhp: number; remainingPhp: number } | null;
  let leaderboard: LeaderboardMe | null;

  try {
    const [settingsView, developerProfile, me, profileOptions, bootstrapValue, selectionView, key, onboardingView, leaderboardValue] =
      await Promise.all([
        serverApiJson<SettingsView>("/api/v1/settings"),
        serverApiJson<DeveloperProfile>("/api/v1/developer-profile"),
        serverApiJson<{ email: string }>("/auth/me"),
        serverApiJson<ProfileOption[]>("/api/v1/career-profiles").catch(() => []),
        serverApiJson<Bootstrap>("/api/v1/bootstrap").catch(() => null),
        serverApiJson<{ profiles: SelectedProfileRow[] }>("/api/v1/career-profile-selections"),
        serverApiJson<GeminiKeyMetadata>("/api/v1/settings/gemini-key"),
        serverApiJson<OnboardingView>("/api/v1/onboarding"),
        serverApiJson<LeaderboardMe>("/api/v1/leaderboard/me").catch(() => null),
      ]);
    bootstrap = bootstrapValue;
    settings = settingsView;
    profile = developerProfile;
    email = me.email;
    careerProfiles = Array.isArray(profileOptions) ? profileOptions : [];
    budget = bootstrapValue?.budget ?? null;
    selections = selectionView;
    keyMetadata = key;
    onboarding = onboardingView;
    leaderboard = leaderboardValue;
  } catch (error) {
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;
    throw error;
  }

  const aiAccess = bootstrap?.aiAccess;
  const aiConsentState = bootstrap?.aiConsentState ?? "current";
  const aiBlocked = aiAccess ? !aiAccess.aiAvailable : false;
  const blockers = aiAccess
    ? aiAccessBlockers(aiAccess, aiConsentState)
    : { needsKey: false, needsConsent: false };
  const aiInactiveAction =
    blockers.needsKey && blockers.needsConsent
      ? "add a Gemini API key and review AI consent"
      : blockers.needsKey
        ? "add a Gemini API key"
        : "review AI consent";

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Settings"
        description="Manage your profile, Career Profiles, Gemini API key, appearance, AI budget, privacy and account."
      />

      {aiBlocked && aiAccess && (
        <div
          role="status"
          className="flex flex-col items-start gap-2 rounded-tile border border-warning/30 bg-warning/5 px-3.5 py-2.5 text-sm text-text-secondary sm:flex-row sm:flex-wrap sm:items-center sm:gap-x-3 sm:gap-y-1"
        >
          <StatusPill tone="warning">
            {blockers.needsKey
              ? aiAccess.limitedMode
                ? "Limited mode"
                : "Gemini API key needed"
              : "AI consent needed"}
          </StatusPill>
          <span className="w-full min-w-0 max-w-lg leading-relaxed sm:w-auto sm:flex-1">
            {blockers.needsKey
              ? "AI interviews and generation are off. Study workspaces, Career Profiles, available Coding Lab challenges and key-free Interview Drills stay available."
              : "Review and accept the current AI privacy notice to use AI features."}
          </span>
          <Link
            href={blockers.needsKey ? "/settings#gemini-key" : "/settings#privacy"}
            className="tap-link inline-flex min-h-11 items-center text-sm font-medium text-primary-hover hover:underline"
          >
            {blockers.needsKey ? "Add Gemini API key" : "Review AI consent"}
          </Link>
        </div>
      )}

      <div className="grid grid-cols-[minmax(0,1fr)] gap-6 lg:grid-cols-[12rem_minmax(0,1fr)]">
        <SettingsNav sections={sections} />

        <div className="flex w-full min-w-0 max-w-3xl flex-col gap-4">
          <Card id="appearance" className="scroll-mt-16 lg:scroll-mt-4">
            <CardHeader>
              <CardTitle>Appearance</CardTitle>
              <CardDescription>Light, dark, or follow your operating system.</CardDescription>
            </CardHeader>
            <CardContent>
              <AppearanceForm initialTheme={settings.theme} />
            </CardContent>
          </Card>

          <Card id="developer-profile" className="scroll-mt-16 lg:scroll-mt-4">
            <CardHeader>
              <CardTitle>Developer Profile</CardTitle>
              <CardDescription>Used to prefill new interviews and set a default level.</CardDescription>
            </CardHeader>
            <CardContent className="flex flex-col gap-4">
              <DeveloperProfileForm initialProfile={profile} account={email} />
              <div className="flex flex-wrap items-center justify-between gap-2 border-t border-border pt-4">
                <p className="text-sm text-text-muted">
                  Walk through onboarding again; your saved profile and selections are kept.
                </p>
                <LinkButton href="/onboarding?mode=edit" variant="outline" size="sm">
                  Re-run guided setup
                </LinkButton>
              </div>
            </CardContent>
          </Card>

          <Card id="career-profiles" className="scroll-mt-16 lg:scroll-mt-4">
            <CardHeader>
              <CardTitle>Career Profiles</CardTitle>
              <CardDescription>Add, remove and choose the primary profile for quick starts.</CardDescription>
            </CardHeader>
            <CardContent>
              <CareerProfilesSection initialProfiles={selections.profiles} allProfiles={careerProfiles} />
            </CardContent>
          </Card>

          <Card id="leaderboards" className="scroll-mt-16 lg:scroll-mt-4">
            <CardHeader>
              <CardTitle>Leaderboards</CardTitle>
              <CardDescription>Choose what other signed-in users see on the leaderboards.</CardDescription>
            </CardHeader>
            <CardContent>
              {/* The key remounts the form when the notice dialog confirms the notice. */}
              <LeaderboardsSection key={String(leaderboard?.noticeSeen)} initial={leaderboard} />
            </CardContent>
          </Card>

          <Card
            id="gemini-key"
            tabIndex={-1}
            aria-labelledby="gemini-key-heading"
            className="scroll-mt-16 focus:outline-none lg:scroll-mt-4"
          >
            <CardHeader>
              <CardTitle id="gemini-key-heading">Gemini API key</CardTitle>
              <CardDescription>AI features use your own verified, encrypted Gemini API key.</CardDescription>
            </CardHeader>
            <CardContent>
              <GeminiKeySection
                initialMetadata={keyMetadata}
                isOwner={keyMetadata.appManagedKeyEnabled !== null}
                limitedModeAcknowledged={onboarding.steps.geminiKey.limitedModeAcknowledged}
              />
            </CardContent>
          </Card>

          <Card id="ai-budget" className="scroll-mt-16 lg:scroll-mt-4">
            <CardHeader>
              <CardTitle>AI Budget</CardTitle>
              <CardDescription>
                {aiBlocked
                  ? `Used for AI interviews and study generation once you ${aiInactiveAction}.`
                  : "Limit your estimated monthly Google cost and set the default session length."}
              </CardDescription>
            </CardHeader>
            <CardContent>
              <BudgetForm
                monthlyBudgetPhp={settings.monthlyBudgetPhp}
                defaultDurationMinutes={settings.defaultDurationMinutes}
                usage={budget}
                account={email}
                aiInactive={aiBlocked}
                aiInactiveAction={aiInactiveAction}
              />
            </CardContent>
          </Card>

          <Card id="privacy" className="scroll-mt-16 lg:scroll-mt-4">
            <CardHeader>
              <CardTitle>Privacy &amp; AI</CardTitle>
              <CardDescription>What is sent to the AI provider, and your consent.</CardDescription>
            </CardHeader>
            <CardContent>
              <PrivacySection aiConsent={settings.aiConsent} voiceConsent={settings.voiceConsent} />
            </CardContent>
          </Card>

          <Card id="data" className="scroll-mt-16 border-danger/40 lg:scroll-mt-4">
            <CardHeader>
              <CardTitle>Data</CardTitle>
              <CardDescription>Permanently remove every record in this workspace.</CardDescription>
            </CardHeader>
            <CardContent>
              <DeleteAllData email={email} />
            </CardContent>
          </Card>

          <Card id="account" className="scroll-mt-16 lg:scroll-mt-4">
            <CardHeader>
              <CardTitle>Account</CardTitle>
              <CardDescription>Export or delete your account and session.</CardDescription>
            </CardHeader>
            <CardContent>
              <AccountSection email={email} />
            </CardContent>
          </Card>
        </div>
      </div>
    </div>
  );
}
