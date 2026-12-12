import { headers } from "next/headers";
import Link from "next/link";
import { redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import type { Bootstrap } from "@/lib/api/client";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import { openInterviewStatuses, type InterviewHistoryItem } from "@/lib/interviews/types";


const consentLabels = {
  never: "Never given",
  outdated: "Outdated",
  withdrawn: "Withdrawn",
} as const;

type DeveloperProfile = { displayName: string | null };

export default async function DashboardPage() {
  const path = (await headers()).get("x-pathname") ?? "/";
  let profile: DeveloperProfile;
  let bootstrap: Bootstrap;
  let interviews: InterviewHistoryItem[];

  try {
    [profile, bootstrap, interviews] = await Promise.all([
      serverApiJson<DeveloperProfile>("/api/v1/developer-profile"),
      serverApiJson<Bootstrap>("/api/v1/bootstrap"),
      serverApiJson<InterviewHistoryItem[]>("/api/v1/interviews"),
    ]);
  } catch (error) {
    // Pages and layouts render concurrently, so this page needs the same two guards.
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;

    throw error;
  }

  const displayName = profile.displayName?.trim();
  const openInterview = interviews.find((interview) =>
    openInterviewStatuses.includes(interview.status),
  );

  return (
    <div className="flex flex-col gap-6">
      <h1 className="font-heading text-2xl font-semibold text-text-primary">
        {displayName ? `Welcome back, ${displayName}` : "Welcome back"}
      </h1>

      {openInterview ? (
        <Card>
          <CardHeader>
            <CardTitle>
              <Link href={`/interviews/${openInterview.id}`}>Resume interview</Link>
            </CardTitle>
          </CardHeader>
          <CardContent className="text-text-secondary">
            {openInterview.careerProfileKey} · {openInterview.durationLimitMinutes} minutes
          </CardContent>
        </Card>
      ) : (
        <Card>
          <CardHeader>
            <CardTitle>
              <Link href="/interviews/new">Start a new interview</Link>
            </CardTitle>
          </CardHeader>
          <CardContent className="text-text-secondary">
            Pick a Career Profile and duration, then answer the questions at your own pace.
          </CardContent>
        </Card>
      )}

      {!bootstrap.profileComplete && (
        <Card>
          <CardHeader>
            <CardTitle>
              <Link href="/settings#developer-profile">Complete your Developer Profile</Link>
            </CardTitle>
          </CardHeader>
          <CardContent className="text-text-secondary">
            Your name, role and Target Level tailor every interview.
          </CardContent>
        </Card>
      )}

      {bootstrap.aiConsentState !== "current" && (
        <Card>
          <CardHeader>
            <CardTitle>
              <Link href="/settings#privacy">
                AI Consent: {consentLabels[bootstrap.aiConsentState]}
              </Link>
            </CardTitle>
          </CardHeader>
          <CardContent className="text-text-secondary">
            Review what is sent to the AI provider before your first interview.
          </CardContent>
        </Card>
      )}
    </div>
  );
}
