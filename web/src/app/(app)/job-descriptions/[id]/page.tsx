import { headers } from "next/headers";
import { notFound, redirect } from "next/navigation";

import { JobDescriptionDetail } from "@/components/documents/job-description-detail";
import { ConnectingShell } from "@/components/connecting-shell";
import { RealInterviewsCard } from "@/components/job-interviews/real-interviews-card";
import type { Bootstrap } from "@/lib/api/client";
import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type {
  CatalogueSkill,
  JobDescriptionDetail as Detail,
  ResumeDetail,
  ResumeSummary,
} from "@/lib/documents/types";
import type {
  PrepBriefProfileOption,
  PrepBriefResumeOption,
} from "@/lib/prep-briefs/types";
import type { CareerProfileSummary } from "@/lib/progress/types";

export default async function JobDescriptionPage({
  params,
  searchParams,
}: {
  params: Promise<{ id: string }>;
  searchParams?: Promise<{ profile?: string }>;
}) {
  const path = (await headers()).get("x-pathname") ?? "/job-descriptions";
  const { id } = await params;
  // An interview date plan links here with its Career Profile.
  const requested = (await searchParams)?.profile;
  let job: Detail;
  let catalogue: CatalogueSkill[];
  let bootstrap: Bootstrap;
  let profiles: PrepBriefProfileOption[] = [];
  let resumes: PrepBriefResumeOption[] = [];
  try {
    const [loadedJob, loadedCatalogue, loadedBootstrap, profileRows, resumeSummaries] =
      await Promise.all([
        serverApiJson<Detail>(`/api/v1/job-descriptions/${id}`),
        serverApiJson<CatalogueSkill[]>("/api/v1/skills").catch(() => []),
        serverApiJson<Bootstrap>("/api/v1/bootstrap"),
        serverApiJson<CareerProfileSummary[]>("/api/v1/career-profiles").catch(() => []),
        serverApiJson<ResumeSummary[]>("/api/v1/resumes").catch(() => []),
      ]);
    job = loadedJob;
    catalogue = loadedCatalogue;
    bootstrap = loadedBootstrap;
    profiles = (Array.isArray(profileRows) ? profileRows : []).map((profile) => ({
      key: profile.key,
      displayName: profile.displayName,
    }));
    const activeResumes = (Array.isArray(resumeSummaries) ? resumeSummaries : []).filter(
      (resume) => resume.status === "active",
    );
    const resumeDetails = await Promise.all(
      activeResumes.map((resume) =>
        serverApiJson<ResumeDetail>(`/api/v1/resumes/${resume.id}`).catch(() => null),
      ),
    );
    resumes = resumeDetails.flatMap((detail) =>
      detail
        ? [
            {
              resumeId: detail.id,
              displayName: detail.displayName,
              versionId: detail.latestVersion.id,
              versionNumber: detail.latestVersion.versionNumber,
              analysisStatus: detail.latestVersion.analysisStatus,
            },
          ]
        : [],
    );
  } catch (error) {
    // Pages and layouts render concurrently, so this page needs the same two guards.
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;
    if (error instanceof ApiError && error.status === 404) notFound();

    throw error;
  }

  return (
    <JobDescriptionDetail
      initial={job}
      catalogue={catalogue}
      aiConsentState={bootstrap.aiConsentState}
      profiles={profiles}
      resumes={resumes}
      primaryCareerProfileKey={
        profiles.some((profile) => profile.key === requested)
          ? requested
          : (bootstrap.primaryCareerProfileKey ?? null)
      }
    >
      <RealInterviewsCard
        jobDescriptionId={job.id}
        profiles={profiles.filter(
          (profile) =>
            !bootstrap.selectedCareerProfileKeys?.length ||
            bootstrap.selectedCareerProfileKeys.includes(profile.key),
        )}
        defaultProfileKey={bootstrap.primaryCareerProfileKey ?? undefined}
      />
    </JobDescriptionDetail>
  );
}
