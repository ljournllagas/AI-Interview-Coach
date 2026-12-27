import { BookOpen, Dumbbell } from "lucide-react";
import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { StudyWorkspaceIndex } from "@/components/study/study-workspace-index";
import { LinkButton } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import { PageHeader } from "@/components/ui/page-header";
import type { Bootstrap } from "@/lib/api/client";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { CareerProfileCompetencies, CareerProfileSummary } from "@/lib/career-profiles/types";
import type { LearningPlanView } from "@/lib/progress/types";
import { suggestedStudyTopics, type SuggestedStudyTopic } from "@/lib/study/suggested-topics";
import type {
  StudyCompetencyOption,
  StudyProfileOption,
  StudyWorkspaceSummary,
} from "@/lib/study/types";

export default async function StudyPage(props?: {
  searchParams?: Promise<{ profile?: string | string[]; competency?: string | string[] }>;
}) {
  const path = (await headers()).get("x-pathname") ?? "/study";
  const params = await props?.searchParams;
  const requestedProfile = typeof params?.profile === "string" ? params.profile : null;
  const requestedCompetency =
    typeof params?.competency === "string" ? params.competency : null;

  let workspaces: StudyWorkspaceSummary[] = [];
  let profiles: StudyProfileOption[] = [];
  let competenciesByProfile: Record<string, StudyCompetencyOption[]> = {};
  let defaultProfileKey: string | null = null;
  let suggestedTopics: SuggestedStudyTopic[] = [];
  let lessonsReady = false;

  try {
    const [loadedWorkspaces, loadedProfiles, bootstrap] = await Promise.all([
      serverApiJson<StudyWorkspaceSummary[]>("/api/v1/study-workspaces"),
      serverApiJson<CareerProfileSummary[]>("/api/v1/career-profiles"),
      serverApiJson<Bootstrap>("/api/v1/bootstrap").catch(() => null),
    ]);
    workspaces = Array.isArray(loadedWorkspaces) ? loadedWorkspaces : [];
    defaultProfileKey = bootstrap?.primaryCareerProfileKey ?? null;
    lessonsReady =
      bootstrap !== null &&
      bootstrap.aiAccess.aiAvailable &&
      bootstrap.aiConsentState === "current" &&
      bootstrap.budget.remainingPhp > 0;
    const profileRows = Array.isArray(loadedProfiles) ? loadedProfiles : [];
    profiles = profileRows.map((profile) => ({
      key: profile.key,
      displayName: profile.displayName,
    }));
    const competencyRows = await Promise.all(
      profileRows.map((profile) =>
        serverApiJson<CareerProfileCompetencies>(
          `/api/v1/career-profiles/${encodeURIComponent(profile.key)}/competencies`,
        ).catch(() => null),
      ),
    );
    competenciesByProfile = profileRows.reduce<Record<string, StudyCompetencyOption[]>>(
      (accumulator, profile, index) => {
        const result = competencyRows[index];
        accumulator[profile.key] = (result?.competencies ?? []).map((competency) => ({
          key: competency.key,
          displayName: competency.displayName,
        }));
        return accumulator;
      },
      {},
    );
    const requestedOption =
      requestedProfile !== null
        ? competenciesByProfile[requestedProfile]?.find(
            (competency) => competency.key === requestedCompetency,
          )
        : undefined;
    const primaryIndex =
      defaultProfileKey !== null
        ? profileRows.findIndex((profile) => profile.key === defaultProfileKey)
        : -1;
    if (requestedProfile !== null || requestedCompetency !== null) {
      // A link that names a topic offers that one topic, unless it already has a workspace. Without
      // AI the prefilled form stays: the topic's own page is where this link comes from.
      const alreadyStudied = workspaces.some(
        (workspace) =>
          workspace.careerProfileKey === requestedProfile &&
          workspace.competencyKey === requestedCompetency,
      );
      if (requestedOption && lessonsReady && !alreadyStudied) {
        suggestedTopics = [
          { competencyKey: requestedOption.key, displayName: requestedOption.displayName },
        ];
      }
    } else if (workspaces.length === 0 && primaryIndex >= 0 && defaultProfileKey !== null) {
      const plan = await serverApiJson<LearningPlanView>(
        `/api/v1/learning-plan?careerProfileKey=${encodeURIComponent(defaultProfileKey)}`,
      ).catch(() => null);
      suggestedTopics = suggestedStudyTopics(plan, competencyRows[primaryIndex]);
    }
  } catch (error) {
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;

    throw error;
  }

  const drillsProfileKey = defaultProfileKey ?? requestedProfile;

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Study"
        description="Pick a topic to get a short lesson with a quiz. Your lessons, sources and notes stay in one workspace."
        actions={
          <LinkButton
            href={
              drillsProfileKey
                ? `/drills?profile=${encodeURIComponent(drillsProfileKey)}`
                : "/drills"
            }
            variant="outline"
          >
            <Dumbbell aria-hidden />
            Open Interview Drills
          </LinkButton>
        }
      />
      {profiles.length === 0 && workspaces.length === 0 ? (
        <EmptyState
          icon={BookOpen}
          title="Study workspaces"
          description="Create a topic-agnostic study workspace. Link a Career Profile or competency when you want progress evidence included."
        />
      ) : null}
      <StudyWorkspaceIndex
        workspaces={workspaces}
        profiles={profiles}
        competenciesByProfile={competenciesByProfile}
        initialProfileKey={requestedProfile}
        initialCompetencyKey={requestedCompetency}
        defaultProfileKey={defaultProfileKey}
        suggestedTopics={suggestedTopics}
        lessonsReady={lessonsReady}
      />
    </div>
  );
}
