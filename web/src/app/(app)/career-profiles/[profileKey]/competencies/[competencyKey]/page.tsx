import { headers } from "next/headers";
import { notFound, redirect } from "next/navigation";

import { CompetencyHub } from "@/components/career-profiles/competency-hub";
import { ConnectingShell } from "@/components/connecting-shell";
import { aiAccessBlockers } from "@/lib/ai/key-state";
import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson, serverApiJsonOrNull } from "@/lib/api/server-fetch";
import type { Bootstrap } from "@/lib/api/client";
import { resolveLearningLevel } from "@/lib/career-profiles/defaults";
import type { CompetencyHubView } from "@/lib/career-profiles/types";

export default async function CompetencyHubPage({
  params,
}: {
  params: Promise<{ profileKey: string; competencyKey: string }>;
}) {
  const { profileKey, competencyKey } = await params;
  const path =
    (await headers()).get("x-pathname") ??
    `/career-profiles/${encodeURIComponent(profileKey)}/competencies/${encodeURIComponent(competencyKey)}`;

  let hub: CompetencyHubView;
  let developerProfile: { defaultTargetLevel?: string | null } | null;
  let bootstrap: Bootstrap | null;
  let me: { email?: string } | null;
  try {
    [hub, developerProfile, bootstrap, me] = await Promise.all([
      serverApiJson<CompetencyHubView>(
        `/api/v1/career-profiles/${encodeURIComponent(profileKey)}/competencies/${encodeURIComponent(competencyKey)}/hub`,
      ),
      serverApiJsonOrNull<{ defaultTargetLevel?: string | null }>("/api/v1/developer-profile"),
      serverApiJsonOrNull<Bootstrap>("/api/v1/bootstrap"),
      // Scopes the saved "Start here" checks to this account; without it they stay on the page.
      serverApiJsonOrNull<{ email?: string }>("/auth/me"),
    ]);
  } catch (error) {
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;
    if (error instanceof ApiError && error.status === 404) notFound();

    throw error;
  }

  const learningLevel = resolveLearningLevel(null, developerProfile?.defaultTargetLevel ?? null);
  const aiAccess = bootstrap?.aiAccess;
  const aiBlocked = aiAccess ? !aiAccess.aiAvailable : false;
  const blockers = aiAccess
    ? aiAccessBlockers(aiAccess, bootstrap?.aiConsentState ?? "current")
    : { needsKey: false, needsConsent: false };

  return (
    <CompetencyHub
      hub={hub}
      learningLevel={learningLevel}
      aiBlocked={aiBlocked}
      blockers={blockers}
      account={me?.email ?? null}
    />
  );
}
