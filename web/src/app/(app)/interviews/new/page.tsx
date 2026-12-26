import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { NewInterviewForm } from "@/components/interviews/new-interview-form";
import { PageHeader } from "@/components/ui/page-header";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { JobDescriptionSummary, ResumeSummary } from "@/lib/documents/types";
import {
  openInterviewStatuses,
  type DesignAvailability,
  type InterviewHistoryItem,
} from "@/lib/interviews/types";

type CareerProfileOption = { key: string; displayName: string; description: string };
type DeveloperProfile = {
  defaultTargetLevel: string | null;
};
type Bootstrap = {
  primaryCareerProfileKey: string | null;
  selectedCareerProfileKeys: string[];
};
type SettingsView = { defaultDurationMinutes: number };

export default async function NewInterviewPage({
  searchParams,
}: {
  searchParams: Promise<{
    profile?: string;
    level?: string;
    duration?: string;
    mode?: string;
    channel?: string;
    role?: string;
    competency?: string;
    jd?: string;
    resume?: string;
    notice?: string;
    from?: string;
    format?: string;
  }>;
}) {
  const path = (await headers()).get("x-pathname") ?? "/interviews/new";
  const params = await searchParams;
  let account: { email: string };
  let interviews: InterviewHistoryItem[];
  let profiles: CareerProfileOption[];
  let developerProfile: DeveloperProfile;
  let bootstrap: Bootstrap;
  let settings: SettingsView;
  let jobDescriptions: JobDescriptionSummary[];
  let resumes: ResumeSummary[];
  let codingChallenges: { careerProfileKey: string }[];
  let designAvailability: DesignAvailability[];

  try {
    [
      account,
      interviews,
      profiles,
      developerProfile,
      bootstrap,
      settings,
      jobDescriptions,
      resumes,
      codingChallenges,
      designAvailability,
    ] = await Promise.all([
      serverApiJson<{ email: string }>("/auth/me"),
      serverApiJson<InterviewHistoryItem[]>("/api/v1/interviews"),
      serverApiJson<CareerProfileOption[]>("/api/v1/career-profiles"),
      serverApiJson<DeveloperProfile>("/api/v1/developer-profile"),
      serverApiJson<Bootstrap>("/api/v1/bootstrap"),
      serverApiJson<SettingsView>("/api/v1/settings"),
      serverApiJson<JobDescriptionSummary[]>("/api/v1/job-descriptions"),
      serverApiJson<ResumeSummary[]>("/api/v1/resumes"),
      serverApiJson<{ careerProfileKey: string }[]>("/api/v1/coding-challenges").catch(() => []),
      serverApiJson<DesignAvailability[]>("/api/v1/design-availability").catch(() => []),
    ]);
  } catch (error) {
    // Pages and layouts render concurrently, so this page needs the same two guards.
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;

    throw error;
  }

  const openInterview = interviews.find((interview) =>
    openInterviewStatuses.includes(interview.status),
  );
  if (openInterview) redirect(`/interviews/${openInterview.id}?notice=open-session`);

  const codingProfileKeys = [
    ...new Set(
      (Array.isArray(codingChallenges) ? codingChallenges : [])
        .map((challenge) => challenge?.careerProfileKey)
        .filter((key): key is string => typeof key === "string" && key.length > 0),
    ),
  ];

  return (
    <div className="flex flex-col gap-6">
      {params.notice === "abandoned" && (
        <p
          role="status"
          className="rounded-field border border-info/30 bg-info/5 px-3 py-2 text-sm text-text-secondary dark:bg-info/10"
        >
          Plan abandoned — nothing was charged. Set up a new plan whenever you&apos;re ready.
        </p>
      )}
      <PageHeader
        title="New Interview"
        description="Choose the Career Profile and level you want to be challenged at. You can pause at any point."
      />
      <NewInterviewForm
        account={account.email}
        profiles={profiles}
        developerProfile={{
          defaultTargetLevel: developerProfile.defaultTargetLevel,
          primaryCareerProfileKey: bootstrap.primaryCareerProfileKey,
          selectedCareerProfileKeys: bootstrap.selectedCareerProfileKeys,
        }}
        defaultDurationMinutes={settings.defaultDurationMinutes}
        jobDescriptions={jobDescriptions}
        resumes={resumes}
        codingProfileKeys={codingProfileKeys}
        designAvailability={Array.isArray(designAvailability) ? designAvailability : []}
        fromPlan={params?.from === "plan"}
        initial={{
          careerProfileKey: params?.profile,
          targetLevel: params?.level,
          durationMinutes: params?.duration === undefined ? undefined : Number(params.duration),
          mode: params?.mode,
          channel: params?.channel,
          targetRoleTitle: params?.role,
          competencyKey: params?.competency,
          jobDescriptionId: params?.jd,
          resumeId: params?.resume,
          format: params?.format,
        }}
      />
    </div>
  );
}
