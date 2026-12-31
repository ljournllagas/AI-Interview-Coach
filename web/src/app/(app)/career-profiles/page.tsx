import { Layers } from "lucide-react";
import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { CareerProfileExplorer } from "@/components/career-profiles/career-profile-explorer";
import { ConnectingShell } from "@/components/connecting-shell";
import { LeaderboardPreview } from "@/components/leaderboards/leaderboard-preview";
import { EmptyState } from "@/components/ui/empty-state";
import { PageHeader } from "@/components/ui/page-header";
import type { Bootstrap } from "@/lib/api/client";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import { resolveCareerProfile, resolveLearningLevel } from "@/lib/career-profiles/defaults";
import type {
  CareerProfileCompetencies,
  CareerProfileDetail,
  CareerProfileRubricStudy,
  CareerProfileSummary,
  LearningLevel,
} from "@/lib/career-profiles/types";
import type { CodingChallenge } from "@/lib/coding/types";
import type { LeaderboardBoard } from "@/lib/leaderboards/types";
import { levelPractice } from "@/lib/progress/level-practice";
import { loadSelfRatedSources, type SelfRatedSources } from "@/lib/progress/weak-spot";
import type { SkillsProgressView } from "@/lib/progress/types";
import type { ProjectProgress } from "@/lib/projects/types";

type DeveloperProfile = {
  defaultTargetLevel: string | null;
  currentRole?: string | null;
};

const headerDescription =
  "Choose a Career Profile and see what it covers, how it is scored and what to learn next.";

export default async function CareerProfilesPage(props?: {
  searchParams?: Promise<{ profile?: string | string[]; level?: string | string[] }>;
}) {
  const path = (await headers()).get("x-pathname") ?? "/career-profiles";
  const params = await props?.searchParams;
  const requestedProfile = typeof params?.profile === "string" ? params.profile : null;
  const requestedLevel = typeof params?.level === "string" ? params.level : null;

  let profiles: CareerProfileSummary[] = [];
  // null: the profile was not read, which is not the same as no saved level.
  let developerProfile: DeveloperProfile | null = null;
  let bootstrap: Bootstrap | null = null;

  try {
    [profiles, developerProfile, bootstrap] = await Promise.all([
      serverApiJson<CareerProfileSummary[]>("/api/v1/career-profiles"),
      serverApiJson<DeveloperProfile>("/api/v1/developer-profile").catch(() => null),
      serverApiJson<Bootstrap>("/api/v1/bootstrap").catch(() => null),
    ]);
  } catch (error) {
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;

    throw error;
  }

  if (profiles.length === 0) {
    return (
      <div className="flex flex-col gap-6">
        <PageHeader title="Career Profiles" description={headerDescription} />
        <EmptyState
          icon={Layers}
          title="No active career profiles"
          description="No active Career Profiles are available right now. A learning map appears once a Career Profile is published."
        />
      </div>
    );
  }

  const primaryProfileKey = bootstrap?.primaryCareerProfileKey ?? null;
  const selected =
    resolveCareerProfile(profiles, requestedProfile, primaryProfileKey) ?? profiles[0];
  const level: LearningLevel = resolveLearningLevel(
    requestedLevel,
    developerProfile?.defaultTargetLevel,
    developerProfile?.currentRole,
  );

  let detail: CareerProfileDetail;
  let competencies: CareerProfileCompetencies;
  let skillsProgress: SkillsProgressView | null;
  let codingChallenges: CodingChallenge[];
  let rubricStudy: CareerProfileRubricStudy | null;
  let board: LeaderboardBoard | null;
  let sources: SelfRatedSources;
  let prepBank: unknown;
  let project: ProjectProgress | null;
  const offersProject = level === "junior" || level === "mid";

  try {
    const key = encodeURIComponent(selected.key);
    [
      detail,
      competencies,
      skillsProgress,
      codingChallenges,
      rubricStudy,
      board,
      sources,
      prepBank,
      project,
    ] = await Promise.all([
      serverApiJson<CareerProfileDetail>(`/api/v1/career-profiles/${key}`),
      serverApiJson<CareerProfileCompetencies>(`/api/v1/career-profiles/${key}/competencies`),
      serverApiJson<SkillsProgressView>(
        `/api/v1/progress/skills?careerProfileKey=${key}`,
      ).catch(() => null),
      serverApiJson<CodingChallenge[]>("/api/v1/coding-challenges").catch(() => []),
      serverApiJson<CareerProfileRubricStudy>(`/api/v1/career-profiles/${key}/rubric`).catch(
        () => null,
      ),
      serverApiJson<LeaderboardBoard>(`/api/v1/leaderboards/${key}?window=week&level=all`).catch(
        () => null,
      ),
      loadSelfRatedSources(serverApiJson),
      serverApiJson<unknown>(`/api/v1/interview-prep/${key}`).catch(() => null),
      offersProject
        ? serverApiJson<ProjectProgress>(`/api/v1/career-profiles/${key}/project`).catch(() => null)
        : null,
    ]);
  } catch (error) {
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;

    throw error;
  }

  return (
    <div className="flex flex-col gap-6">
      <PageHeader title="Career Profiles" description={headerDescription} />
      <CareerProfileExplorer
        profiles={profiles}
        primaryProfileKey={primaryProfileKey}
        selectedProfileKeys={bootstrap?.selectedCareerProfileKeys ?? []}
        selectedProfile={selected}
        detail={detail}
        competencies={competencies}
        skillsProgress={skillsProgress}
        selectedLevel={level}
        showReadyCheck={
          level === "junior" || (developerProfile !== null && !developerProfile.defaultTargetLevel)
        }
        project={project}
        codingChallenges={codingChallenges}
        rubricStudy={rubricStudy}
        levelRows={levelPractice(
          selected.key,
          level,
          competencies.competencies,
          sources,
          prepBank,
        )}
      />
      <LeaderboardPreview key={selected.key} board={board} />
    </div>
  );
}
