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
import type {
  StudyCompetencyOption,
  StudyProfileOption,
  StudyWorkspaceSummary,
} from "@/lib/study/types";

type SuggestedStudyTopic = { competencyKey: string; displayName: string };

function suggestedTopicsFromPlan(plan: LearningPlanView | null): SuggestedStudyTopic[] {
  if (!plan) return [];
  return plan.items
    .filter((item) => item.mastery !== "proficient")
    .slice(0, 3)
    .map((item) => ({
      competencyKey: item.competencyKey,
      displayName: item.competencyDisplayName,
    }));
}

function suggestedTopicsFromCompetencies(
  competencies: CareerProfileCompetencies | null | undefined,
): SuggestedStudyTopic[] {
  if (!competencies) return [];
  return [...competencies.competencies]
    .sort((left, right) => right.coverageWeight - left.coverageWeight)
    .slice(0, 3)
    .map((competency) => ({
      competencyKey: competency.key,
      displayName: competency.displayName,
    }));
}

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

  try {
    const [loadedWorkspaces, loadedProfiles, bootstrap] = await Promise.all([
      serverApiJson<StudyWorkspaceSummary[]>("/api/v1/study-workspaces"),
      serverApiJson<CareerProfileSummary[]>("/api/v1/career-profiles"),
      serverApiJson<Bootstrap>("/api/v1/bootstrap").catch(() => null),
    ]);
    workspaces = Array.isArray(loadedWorkspaces) ? loadedWorkspaces : [];
    defaultProfileKey = bootstrap?.primaryCareerProfileKey ?? null;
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
    const primaryIndex =
      defaultProfileKey !== null
        ? profileRows.findIndex((profile) => profile.key === defaultProfileKey)
        : -1;
    if (workspaces.length === 0 && primaryIndex >= 0 && defaultProfileKey !== null) {
      const plan = await serverApiJson<LearningPlanView>(
        `/api/v1/learning-plan?careerProfileKey=${encodeURIComponent(defaultProfileKey)}`,
      ).catch(() => null);
      suggestedTopics = suggestedTopicsFromPlan(plan);
      if (suggestedTopics.length === 0) {
        suggestedTopics = suggestedTopicsFromCompetencies(competencyRows[primaryIndex] ?? null);
      }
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
        description="Build a source-grounded study workspace from your own resources; generate lessons, retrieval quizzes and references with a Gemini key, and keep learning records."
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
      />
    </div>
  );
}
