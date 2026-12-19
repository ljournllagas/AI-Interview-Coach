import { headers } from "next/headers";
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
import { PrivacySection, type AiConsent } from "@/components/settings/privacy-section";
import { SettingsNav } from "@/components/settings/settings-nav";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { PageHeader } from "@/components/ui/page-header";
import type { GeminiKeyMetadata, OnboardingView } from "@/lib/onboarding/types";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";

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
  let budget: { spentPhp: number; capPhp: number; remainingPhp: number } | null;

  try {
    const [settingsView, developerProfile, me, profileOptions, bootstrap, selectionView, key, onboardingView] =
      await Promise.all([
        serverApiJson<SettingsView>("/api/v1/settings"),
        serverApiJson<DeveloperProfile>("/api/v1/developer-profile"),
        serverApiJson<{ email: string }>("/auth/me"),
        serverApiJson<ProfileOption[]>("/api/v1/career-profiles").catch(() => []),
        serverApiJson<{ budget: { spentPhp: number; capPhp: number; remainingPhp: number } }>(
          "/api/v1/bootstrap",
        ).catch(() => null),
        serverApiJson<{ profiles: SelectedProfileRow[] }>("/api/v1/career-profile-selections"),
        serverApiJson<GeminiKeyMetadata>("/api/v1/settings/gemini-key"),
        serverApiJson<OnboardingView>("/api/v1/onboarding"),
      ]);
    settings = settingsView;
    profile = developerProfile;
    email = me.email;
    careerProfiles = Array.isArray(profileOptions) ? profileOptions : [];
    budget = bootstrap?.budget ?? null;
    selections = selectionView;
    keyMetadata = key;
    onboarding = onboardingView;
  } catch (error) {
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;
    throw error;
  }

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Settings"
        description="Manage your profile, Career Profiles, Gemini API key, appearance, AI budget, privacy and account."
      />

      <div className="grid gap-6 lg:grid-cols-[12rem_minmax(0,1fr)]">
        <SettingsNav sections={sections} />

        <div className="flex max-w-3xl flex-col gap-4">
          <Card id="appearance" className="scroll-mt-36 lg:scroll-mt-24">
            <CardHeader>
              <CardTitle>Appearance</CardTitle>
              <CardDescription>Light, dark, or follow your operating system.</CardDescription>
            </CardHeader>
            <CardContent>
              <AppearanceForm initialTheme={settings.theme} />
            </CardContent>
          </Card>

          <Card id="developer-profile" className="scroll-mt-36 lg:scroll-mt-24">
            <CardHeader>
              <CardTitle>Developer Profile</CardTitle>
              <CardDescription>Used to prefill new interviews and set a default level.</CardDescription>
            </CardHeader>
            <CardContent>
              <DeveloperProfileForm initialProfile={profile} account={email} />
            </CardContent>
          </Card>

          <Card id="career-profiles" className="scroll-mt-36 lg:scroll-mt-24">
            <CardHeader>
              <CardTitle>Career Profiles</CardTitle>
              <CardDescription>Add, remove and choose the primary profile for quick starts.</CardDescription>
            </CardHeader>
            <CardContent>
              <CareerProfilesSection initialProfiles={selections.profiles} allProfiles={careerProfiles} />
            </CardContent>
          </Card>

          <Card id="gemini-key" className="scroll-mt-36 lg:scroll-mt-24">
            <CardHeader>
              <CardTitle>Gemini API key</CardTitle>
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

          <Card id="ai-budget" className="scroll-mt-36 lg:scroll-mt-24">
            <CardHeader>
              <CardTitle>AI Budget</CardTitle>
              <CardDescription>Cap monthly spend and set the default session length.</CardDescription>
            </CardHeader>
            <CardContent>
              <BudgetForm
                monthlyBudgetPhp={settings.monthlyBudgetPhp}
                defaultDurationMinutes={settings.defaultDurationMinutes}
                usage={budget}
                account={email}
              />
            </CardContent>
          </Card>

          <Card id="privacy" className="scroll-mt-36 lg:scroll-mt-24">
            <CardHeader>
              <CardTitle>Privacy &amp; AI</CardTitle>
              <CardDescription>What is sent to the AI provider, and your consent.</CardDescription>
            </CardHeader>
            <CardContent>
              <PrivacySection aiConsent={settings.aiConsent} voiceConsent={settings.voiceConsent} />
            </CardContent>
          </Card>

          <Card id="data" className="scroll-mt-36 border-danger/40 lg:scroll-mt-24">
            <CardHeader>
              <CardTitle>Data</CardTitle>
              <CardDescription>Permanently remove every record in this workspace.</CardDescription>
            </CardHeader>
            <CardContent>
              <DeleteAllData />
            </CardContent>
          </Card>

          <Card id="account" className="scroll-mt-36 lg:scroll-mt-24">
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
