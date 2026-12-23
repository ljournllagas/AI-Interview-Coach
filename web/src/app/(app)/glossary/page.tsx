import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { GlossaryBrowser } from "@/components/glossary/glossary-browser";
import { PageHeader } from "@/components/ui/page-header";
import type { Bootstrap } from "@/lib/api/client";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson, serverApiJsonOrNull } from "@/lib/api/server-fetch";
import {
  glossaryAllOption,
  glossaryCompetencyOptions,
  glossaryProfileOptions,
} from "@/lib/glossary/filter";
import {
  normalizeGlossaryEntries,
  normalizeGlossaryProgress,
  type GlossaryEntryView,
  type GlossaryProgress,
} from "@/lib/glossary/types";

function firstValue(value: string | string[] | undefined): string | undefined {
  return Array.isArray(value) ? value[0] : value;
}

function normalizeParam(value: string | string[] | undefined): string {
  const first = firstValue(value);
  return typeof first === "string" ? first.trim().slice(0, 100) : "";
}

export default async function GlossaryPage({
  searchParams,
}: {
  searchParams?: Promise<{
    q?: string | string[];
    profile?: string | string[];
    competency?: string | string[];
    practice?: string | string[];
  }>;
}) {
  const path = (await headers()).get("x-pathname") ?? "/glossary";
  const params = (searchParams ? await searchParams : undefined) ?? {};
  const initialQuery = normalizeParam(params.q);
  const rawProfile = normalizeParam(params.profile);
  const rawCompetency = normalizeParam(params.competency);
  const practiceValue = firstValue(params.practice);
  const initialPracticeTermId =
    typeof practiceValue === "string" ? practiceValue.trim().slice(0, 200) : "";

  let entries: GlossaryEntryView[] = [];
  let primaryProfileKey: string | null = null;
  let loadFailed = false;
  let initialProgress: GlossaryProgress | null = null;
  try {
    const [payload, bootstrap] = await Promise.all([
      serverApiJson<unknown>("/api/v1/glossary"),
      serverApiJson<Bootstrap>("/api/v1/bootstrap").catch(() => null),
    ]);
    entries = normalizeGlossaryEntries(payload);
    primaryProfileKey = bootstrap?.primaryCareerProfileKey ?? null;
    try {
      const progressPayload = await serverApiJsonOrNull<unknown>("/api/v1/glossary-progress");
      initialProgress = Array.isArray(progressPayload)
        ? normalizeGlossaryProgress(progressPayload)
        : null;
    } catch (progressError) {
      if (progressError instanceof UnauthorizedError || progressError instanceof NotReadyError) {
        throw progressError;
      }
      initialProgress = null;
    }
  } catch (error) {
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;
    loadFailed = true;
  }

  const profileOptions = glossaryProfileOptions(entries);
  const validProfile =
    rawProfile.length > 0 && profileOptions.some((option) => option.profileKey === rawProfile);
  const primaryDefaultProfile =
    rawProfile.length === 0 &&
    initialQuery.length === 0 &&
    initialPracticeTermId.length === 0 &&
    primaryProfileKey !== null &&
    profileOptions.some((option) => option.profileKey === primaryProfileKey)
      ? primaryProfileKey
      : null;
  const initialProfileKey = validProfile
    ? rawProfile
    : (primaryDefaultProfile ?? glossaryAllOption);
  const competencyOptions = validProfile ? glossaryCompetencyOptions(entries, rawProfile) : [];
  const matchedCompetency =
    validProfile && rawCompetency.length > 0
      ? competencyOptions.find(
          (option) => option.profileKey === rawProfile && option.competencyKey === rawCompetency,
        )
      : undefined;
  const initialCompetencyKey = matchedCompetency?.value ?? glossaryAllOption;

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Glossary"
        description="Plain-language definitions for technical terms in lessons, Prep Bank answers and drills. No Gemini API key needed."
      />
      <GlossaryBrowser
        initialEntries={entries}
        loadFailed={loadFailed}
        initialQuery={initialQuery}
        initialProfileKey={initialProfileKey}
        initialCompetencyKey={initialCompetencyKey}
        initialProgress={initialProgress}
        initialPracticeTermId={initialPracticeTermId || null}
      />
    </div>
  );
}
