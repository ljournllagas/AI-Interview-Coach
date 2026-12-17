import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { DeleteAllData } from "@/components/deletion/delete-all-data";
import { AccountSection } from "@/components/settings/account-section";
import { AppearanceForm, type Theme } from "@/components/settings/appearance-form";
import { BudgetForm } from "@/components/settings/budget-form";
import { DeveloperProfileForm, type CareerProfileOption, type DeveloperProfile } from "@/components/settings/developer-profile-form";
import { PrivacySection, type AiConsent } from "@/components/settings/privacy-section";
import { SettingsNav } from "@/components/settings/settings-nav";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { PageHeader } from "@/components/ui/page-header";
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
  { id: "ai-budget", label: "AI Budget" },
  { id: "privacy", label: "Privacy" },
  { id: "data", label: "Data" },
  { id: "account", label: "Account" },
];

export default async function SettingsPage() {
  const path = (await headers()).get("x-pathname") ?? "/settings";
  let settings: SettingsView;
  let profile: DeveloperProfile;
  let careerProfiles: CareerProfileOption[] | null;
  let email: string;
  let budget: { spentPhp: number; capPhp: number; remainingPhp: number } | null;

  try {
    const [settingsView, developerProfile, me, profileOptions, bootstrap] = await Promise.all([
      serverApiJson<SettingsView>("/api/v1/settings"),
      serverApiJson<DeveloperProfile>("/api/v1/developer-profile"),
      serverApiJson<{ email: string }>("/auth/me"),
      serverApiJson<CareerProfileOption[]>("/api/v1/career-profiles").catch(() => null),
      serverApiJson<{ budget: { spentPhp: number; capPhp: number; remainingPhp: number } }>(
        "/api/v1/bootstrap",
      ).catch(() => null),
    ]);
    settings = settingsView;
    profile = developerProfile;
    email = me.email;
    careerProfiles = profileOptions;
    budget = bootstrap?.budget ?? null;
  } catch (error) {
    // Pages and layouts render concurrently, so this page needs the same two guards.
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
        description="Appearance, defaults, privacy and account access. Theme, consent and data actions save immediately. Developer Profile and AI Budget use Save."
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
              <DeveloperProfileForm
                initialProfile={profile}
                careerProfiles={careerProfiles}
                account={email}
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
              <CardDescription>Session and access to this workspace.</CardDescription>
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
