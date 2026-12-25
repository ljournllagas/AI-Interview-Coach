import { Dumbbell } from "lucide-react";
import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { DrillDeck } from "@/components/drills/drill-deck";
import { EmptyState } from "@/components/ui/empty-state";
import { PageHeader } from "@/components/ui/page-header";
import type { Bootstrap } from "@/lib/api/client";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import { resolveCareerProfile } from "@/lib/career-profiles/defaults";
import { accountStorageKey } from "@/lib/drills/drafts";
import type { CareerProfileSummary } from "@/lib/career-profiles/types";
import type { PrepBank } from "@/lib/prep-bank/types";

export default async function DrillsPage(props?: {
  searchParams?: Promise<{
    profile?: string | string[];
    drill?: string | string[];
    view?: string | string[];
    competency?: string | string[];
    question?: string | string[];
  }>;
}) {
  const path = (await headers()).get("x-pathname") ?? "/drills";
  const searchParams = await props?.searchParams;
  const requested = searchParams?.profile;
  const requestedKey = typeof requested === "string" ? requested : null;
  const requestedView = searchParams?.view;
  const requestedViewValue = Array.isArray(requestedView) ? requestedView[0] : requestedView;
  const trimmedView = requestedViewValue?.trim();
  const explicitView =
    trimmedView === "drills" || trimmedView === "prep-bank" ? trimmedView : null;
  const requestedDrillValue = searchParams?.drill;
  const requestedDrill =
    typeof requestedDrillValue === "string"
      ? requestedDrillValue
      : Array.isArray(requestedDrillValue)
        ? (requestedDrillValue[0] ?? null)
        : null;
  const initialDrillId = requestedDrill?.trim() ? requestedDrill : null;
  const requestedCompetency = searchParams?.competency;
  const requestedCompetencyValue = Array.isArray(requestedCompetency)
    ? requestedCompetency[0]
    : requestedCompetency;
  const initialCompetencyKey = requestedCompetencyValue?.trim()
    ? requestedCompetencyValue.trim()
    : null;
  const requestedQuestion = searchParams?.question;
  const requestedQuestionValue = Array.isArray(requestedQuestion)
    ? requestedQuestion[0]
    : requestedQuestion;
  const initialQuestionId = requestedQuestionValue?.trim()
    ? requestedQuestionValue.trim()
    : null;
  const initialView =
    explicitView ??
    (initialCompetencyKey || initialQuestionId ? "prep-bank" : "drills");

  let profiles: CareerProfileSummary[] = [];
  let bootstrap: Bootstrap | null = null;
  let selected: CareerProfileSummary | null = null;
  let initialPrepBank: PrepBank | null = null;
  let defaultLevel: string | null = null;
  let accountKey: string | null = null;

  try {
    const [loadedProfiles, loadedBootstrap, developerProfile, me] = await Promise.all([
      serverApiJson<CareerProfileSummary[]>("/api/v1/career-profiles"),
      serverApiJson<Bootstrap>("/api/v1/bootstrap").catch(() => null),
      // Without a default level the Prep Bank opens on all levels.
      serverApiJson<{ defaultTargetLevel?: string | null }>("/api/v1/developer-profile").catch(
        () => null,
      ),
      // Without an account key the level choice is not kept for the tab.
      serverApiJson<{ email?: string | null }>("/auth/me").catch(() => null),
    ]);
    profiles = Array.isArray(loadedProfiles) ? loadedProfiles : [];
    bootstrap = loadedBootstrap;
    defaultLevel = developerProfile?.defaultTargetLevel ?? null;
    accountKey = accountStorageKey(me?.email);
    selected =
      resolveCareerProfile(
        profiles,
        requestedKey,
        loadedBootstrap?.primaryCareerProfileKey ?? null,
      ) ?? null;
    if (selected) {
      initialPrepBank = await serverApiJson<PrepBank>(
        `/api/v1/interview-prep/${encodeURIComponent(selected.key)}`,
      ).catch(() => null);
    }
  } catch (error) {
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;

    throw error;
  }

  const primaryProfileKey = bootstrap?.primaryCareerProfileKey ?? null;
  const orderedProfiles =
    primaryProfileKey === null
      ? profiles
      : [...profiles].sort(
          (left, right) =>
            Number(right.key === primaryProfileKey) - Number(left.key === primaryProfileKey),
        );

  return (
    <div className="flex flex-col gap-3">
      {/* On phones the description would push the prompt off the first screen. */}
      <div className="max-sm:[&_p]:sr-only">
        <PageHeader
          title="Interview Drills"
          description="Practice role-specific interview answers and a full prep bank. No Gemini API key needed."
        />
      </div>
      {profiles.length === 0 || !selected ? (
        <EmptyState
          icon={Dumbbell}
          title="No active career profiles"
          description="Interview Drills appear once a Career Profile is published."
        />
      ) : (
        <DrillDeck
          profiles={orderedProfiles.map((profile) => ({
            key: profile.key,
            displayName: profile.displayName,
          }))}
          initialProfileKey={selected.key}
          initialPrepBank={initialPrepBank}
          initialView={initialView}
          initialDrillId={initialDrillId}
          initialCompetencyKey={initialCompetencyKey}
          initialQuestionId={initialQuestionId}
          defaultLevel={defaultLevel}
          accountKey={accountKey}
        />
      )}
    </div>
  );
}
