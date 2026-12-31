import { headers } from "next/headers";
import { notFound, redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { ProjectGuide } from "@/components/projects/project-guide";
import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import { projectHref } from "@/lib/career-profiles/links";
import type { CareerProfileCompetencies } from "@/lib/career-profiles/types";
import type { ProjectProgress } from "@/lib/projects/types";

export default async function ProjectPage({ params }: { params: Promise<{ profileKey: string }> }) {
  const { profileKey } = await params;
  const key = encodeURIComponent(profileKey);
  const path = (await headers()).get("x-pathname") ?? projectHref(profileKey);

  let progress: ProjectProgress;
  let competencies: CareerProfileCompetencies | null;
  try {
    [progress, competencies] = await Promise.all([
      serverApiJson<ProjectProgress>(`/api/v1/career-profiles/${key}/project`),
      // Only the link names need this; the steps show without them.
      serverApiJson<CareerProfileCompetencies>(`/api/v1/career-profiles/${key}/competencies`).catch(() => null),
    ]);
  } catch (error) {
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;
    if (error instanceof ApiError && error.status === 404) notFound();

    throw error;
  }

  const competencyNames = competencies
    ? Object.fromEntries(competencies.competencies.map((item) => [item.key, item.displayName]))
    : null;

  return <ProjectGuide profileKey={profileKey} progress={progress} competencyNames={competencyNames} />;
}
