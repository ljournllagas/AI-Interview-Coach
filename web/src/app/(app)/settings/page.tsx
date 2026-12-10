import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { AccountSection } from "@/components/settings/account-section";
import { AppearanceForm, type Theme } from "@/components/settings/appearance-form";
import { DeveloperProfileForm, type DeveloperProfile } from "@/components/settings/developer-profile-form";
import { PrivacySection, type AiConsent } from "@/components/settings/privacy-section";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";

export const instant = false;

type SettingsView = { theme: Theme; aiConsent: AiConsent };

export default async function SettingsPage() {
  const path = (await headers()).get("x-pathname") ?? "/settings";
  let settings: SettingsView;
  let profile: DeveloperProfile;
  let email: string;

  try {
    const [settingsView, developerProfile, me] = await Promise.all([
      serverApiJson<SettingsView>("/api/v1/settings"),
      serverApiJson<DeveloperProfile>("/api/v1/developer-profile"),
      serverApiJson<{ email: string }>("/auth/me"),
    ]);
    settings = settingsView;
    profile = developerProfile;
    email = me.email;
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
          <DeveloperProfileForm initialProfile={profile} />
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
