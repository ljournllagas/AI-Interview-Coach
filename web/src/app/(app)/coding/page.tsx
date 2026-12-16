import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { CodingLab } from "@/components/coding/coding-lab";
import { ConnectingShell } from "@/components/connecting-shell";
import { PageHeader } from "@/components/ui/page-header";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type {
  CodingAttemptHistoryView,
  CodingChallenge,
  CodingJobContext,
} from "@/lib/coding/types";
import type { PrepBriefView } from "@/lib/prep-briefs/types";

export default async function CodingPage(props?: {
  searchParams?: Promise<{ challenge?: string | string[]; prepBriefId?: string | string[] }>;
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

  const historiesPromise = Promise.all(
    challenges.map(async (challenge) => {
      try {
        const rows = await serverApiJson<CodingAttemptHistoryView[]>(
          `/api/v1/coding-attempts/history?challengeKey=${encodeURIComponent(challenge.key)}`,
        );
        return [challenge.key, rows] as const;
      } catch {
        return [challenge.key, []] as const;
      }
    }),
  );
  const briefPromise: Promise<PrepBriefView | null> =
    prepBriefId === ""
      ? Promise.resolve(null)
      : serverApiJson<PrepBriefView>(
          `/api/v1/prep-briefs/${encodeURIComponent(prepBriefId)}`,
        ).catch(() => null);
  const [histories, brief] = await Promise.all([historiesPromise, briefPromise]);
  const initialHistory: Record<string, CodingAttemptHistoryView[]> = Object.fromEntries(histories);
  const prepBriefContext: CodingJobContext | null = brief
    ? { prepBriefId: brief.id, jobDescriptionTitle: brief.jobDescriptionTitle }
    : null;

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Coding Lab"
        description="Practice C# and Python challenges and run real tests against your solution."
      />
      <CodingLab
        challenges={challenges}
        initialHistory={initialHistory}
        focusChallengeKey={focusChallengeKey}
        jobContext={prepBriefContext}
      />
    </div>
  );
}
