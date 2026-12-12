import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { DeleteAllData } from "@/components/deletion/delete-all-data";
import { AccountSection } from "@/components/settings/account-section";
import { AppearanceForm, type Theme } from "@/components/settings/appearance-form";
import { BudgetForm } from "@/components/settings/budget-form";
import { DeveloperProfileForm, type CareerProfileOption, type DeveloperProfile } from "@/components/settings/developer-profile-form";
import { PrivacySection, type AiConsent } from "@/components/settings/privacy-section";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";


type SettingsView = {
  theme: Theme;
  monthlyBudgetPhp: number;
  defaultDurationMinutes: number;
  aiConsent: AiConsent;
};

export default async function SettingsPage() {
  const path = (await headers()).get("x-pathname") ?? "/settings";
  let settings: SettingsView;
  let profile: DeveloperProfile;
  let careerProfiles: CareerProfileOption[] | null;
  let email: string;

  try {
    const [settingsView, developerProfile, me, profileOptions] = await Promise.all([
      serverApiJson<SettingsView>("/api/v1/settings"),
      serverApiJson<DeveloperProfile>("/api/v1/developer-profile"),
      serverApiJson<{ email: string }>("/auth/me"),
      serverApiJson<CareerProfileOption[]>("/api/v1/career-profiles").catch(() => null),
    ]);
    settings = settingsView;
    profile = developerProfile;
    email = me.email;
    careerProfiles = profileOptions;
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
      <h1 className="font-heading text-2xl font-semibold text-text-primary">Settings</h1>

      <Card id="appearance" className="scroll-mt-6">
        <CardHeader>
          <CardTitle>Appearance</CardTitle>
        </CardHeader>
        <CardContent>
          <AppearanceForm initialTheme={settings.theme} />
        </CardContent>
      </Card>

      <Card id="developer-profile" className="scroll-mt-6">
        <CardHeader>
          <CardTitle>Developer Profile</CardTitle>
        </CardHeader>
        <CardContent>
          <DeveloperProfileForm initialProfile={profile} careerProfiles={careerProfiles} />
        </CardContent>
      </Card>

      <Card id="ai-budget" className="scroll-mt-6">
        <CardHeader>
          <CardTitle>AI Budget</CardTitle>
        </CardHeader>
        <CardContent>
          <BudgetForm
            monthlyBudgetPhp={settings.monthlyBudgetPhp}
            defaultDurationMinutes={settings.defaultDurationMinutes}
          />
        </CardContent>
      </Card>

      <Card id="privacy" className="scroll-mt-6">
        <CardHeader>
          <CardTitle>Privacy &amp; AI</CardTitle>
        </CardHeader>
        <CardContent>
          <PrivacySection aiConsent={settings.aiConsent} />
        </CardContent>
      </Card>

      <Card id="data" className="scroll-mt-6">
        <CardHeader>
          <CardTitle>Data</CardTitle>
        </CardHeader>
        <CardContent>
          <DeleteAllData />
        </CardContent>
      </Card>

      <Card id="account" className="scroll-mt-6">
        <CardHeader>
          <CardTitle>Account</CardTitle>
        </CardHeader>
        <CardContent>
          <AccountSection email={email} />
        </CardContent>
      </Card>
    </div>
  );
}
