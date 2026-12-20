import { Dumbbell } from "lucide-react";
import { createHash } from "node:crypto";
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
import type { CareerProfileSummary } from "@/lib/career-profiles/types";
import type { PrepBank } from "@/lib/prep-bank/types";

export default async function DrillsPage(props?: {
  searchParams?: Promise<{ profile?: string | string[] }>;
}) {
  const path = (await headers()).get("x-pathname") ?? "/drills";
  const requested = (await props?.searchParams)?.profile;
  const requestedKey = typeof requested === "string" ? requested : null;

  let profiles: CareerProfileSummary[] = [];
  let bootstrap: Bootstrap | null = null;
  let accountKey = "";
  let selected: CareerProfileSummary | null = null;
  let initialPrepBank: PrepBank | null = null;

  try {
    const [loadedProfiles, loadedBootstrap, me] = await Promise.all([
      serverApiJson<CareerProfileSummary[]>("/api/v1/career-profiles"),
      serverApiJson<Bootstrap>("/api/v1/bootstrap").catch(() => null),
      serverApiJson<{ email: string }>("/auth/me"),
    ]);
    profiles = Array.isArray(loadedProfiles) ? loadedProfiles : [];
    bootstrap = loadedBootstrap;
    accountKey = createHash("sha256")
      .update((me.email ?? "").trim().toLowerCase())
      .digest("hex")
      .slice(0, 24);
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
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Interview Drills"
        description="Practice role-specific interview answers with pre-written prompts, key points and self-ratings, plus the full source-validated prep bank. No Gemini API key needed."
      />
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
          accountKey={accountKey}
          initialPrepBank={initialPrepBank}
        />
      )}
    </div>
  );
}
