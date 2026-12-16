import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { CodingLab } from "@/components/coding/coding-lab";
import { ConnectingShell } from "@/components/connecting-shell";
import { PageHeader } from "@/components/ui/page-header";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { CodingAttemptHistoryView, CodingChallenge } from "@/lib/coding/types";

export default async function CodingPage(props?: {
  searchParams?: Promise<{ challenge?: string | string[] }>;
}) {
  const path = (await headers()).get("x-pathname") ?? "/coding";
  const requestedChallenge = (await props?.searchParams)?.challenge;
  const focusChallengeKey = typeof requestedChallenge === "string" ? requestedChallenge : null;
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

  const histories = await Promise.all(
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
  const initialHistory: Record<string, CodingAttemptHistoryView[]> = Object.fromEntries(histories);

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
      />
    </div>
  );
}
