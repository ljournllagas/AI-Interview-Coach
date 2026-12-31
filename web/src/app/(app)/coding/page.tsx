import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { CodingLab } from "@/components/coding/coding-lab";
import { ConnectingShell } from "@/components/connecting-shell";
import { PageHeader } from "@/components/ui/page-header";
import type { Bootstrap } from "@/lib/api/client";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type {
  CodingAttemptHistoryView,
  CodingChallenge,
  CodingJobContext,
} from "@/lib/coding/types";
import type { PrepBriefView } from "@/lib/prep-briefs/types";
import type { ProjectSummary } from "@/lib/projects/types";

export default async function CodingPage(props?: {
  searchParams?: Promise<{
    challenge?: string | string[];
    prepBriefId?: string | string[];
    from?: string;
  }>;
}) {
  const path = (await headers()).get("x-pathname") ?? "/coding";
  const params = await props?.searchParams;
  const requestedChallenge = params?.challenge;
  const focusChallengeKey = typeof requestedChallenge === "string" ? requestedChallenge : null;
  const requestedPrepBriefId = params?.prepBriefId;
  const prepBriefId =
    typeof requestedPrepBriefId === "string" ? requestedPrepBriefId.trim() : "";
  let challenges: CodingChallenge[];

  try {
    challenges = await serverApiJson<CodingChallenge[]>("/api/v1/coding-challenges");
  } catch (error) {
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;

    throw error;
  }

  const loadDefaultProfile = async (): Promise<{
    key: string | null;
    name: string | null;
  }> => {
    try {
      const bootstrap = await serverApiJson<Bootstrap>("/api/v1/bootstrap");
      const key = bootstrap?.primaryCareerProfileKey ?? null;
      if (!key) return { key: null, name: null };
      try {
        const profiles = await serverApiJson<{ key: string; displayName: string }[]>(
          "/api/v1/career-profiles",
        );
        const match = Array.isArray(profiles)
          ? profiles.find((profile) => profile.key === key)
          : undefined;
        return { key, name: match?.displayName ?? null };
      } catch {
        return { key, name: null };
      }
    } catch {
      return { key: null, name: null };
    }
  };
  const historiesPromise = Promise.all(
    challenges.map(async (challenge) => {
      try {
        const rows = await serverApiJson<CodingAttemptHistoryView[]>(
          `/api/v1/coding-attempts/history?challengeKey=${encodeURIComponent(challenge.key)}`,
        );
        return [challenge.key, rows] as const;
      } catch {
        return [challenge.key, null] as const;
      }
    }),
  );
  const briefPromise: Promise<PrepBriefView | null> =
    prepBriefId === ""
      ? Promise.resolve(null)
      : (async () => {
          try {
            return await serverApiJson<PrepBriefView>(
              `/api/v1/prep-briefs/${encodeURIComponent(prepBriefId)}`,
            );
          } catch {
            return null;
          }
        })();
  const loadProjectProfileKeys = async (): Promise<string[]> => {
    try {
      const projects = await serverApiJson<ProjectSummary[]>("/api/v1/projects");
      return Array.isArray(projects) ? projects.map((project) => project.profileKey) : [];
    } catch {
      return [];
    }
  };
  const [defaultProfile, histories, brief, projectProfileKeys] = await Promise.all([
    loadDefaultProfile(),
    historiesPromise,
    briefPromise,
    loadProjectProfileKeys(),
  ]);
  const initialHistory: Record<string, CodingAttemptHistoryView[]> = Object.fromEntries(
    histories.map(([key, rows]) => [key, rows ?? []]),
  );
  const historyLoadFailedKeys = histories
    .filter(([, rows]) => rows === null)
    .map(([key]) => key);
  const prepBriefContext: CodingJobContext | null = brief
    ? { prepBriefId: brief.id, jobDescriptionTitle: brief.jobDescriptionTitle }
    : null;

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Coding Lab"
        description="Pick a challenge for your Career Profile and run real tests against your solution."
      />
      <CodingLab
        challenges={challenges}
        initialHistory={initialHistory}
        historyLoadFailedKeys={historyLoadFailedKeys}
        focusChallengeKey={focusChallengeKey}
        fromReview={params?.from === "review"}
        jobContext={prepBriefContext}
        defaultProfileKey={defaultProfile.key}
        defaultProfileName={defaultProfile.name}
        projectProfileKeys={projectProfileKeys}
      />
    </div>
  );
}
