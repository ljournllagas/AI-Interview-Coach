import { headers } from "next/headers";
import { notFound, redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { InterviewReview } from "@/components/interviews/interview-review";
import { InterviewRoom } from "@/components/interviews/interview-room";
import type { Bootstrap } from "@/lib/api/client";
import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { InterviewDetail, TranscriptView } from "@/lib/interviews/types";

export default async function InterviewPage({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  const path = (await headers()).get("x-pathname") ?? "/interviews";
  const { id } = await params;
  let interview: InterviewDetail;
  let bootstrap: Bootstrap;
  let transcript: TranscriptView | undefined;

  try {
    [interview, bootstrap] = await Promise.all([
      serverApiJson<InterviewDetail>(`/api/v1/interviews/${id}`),
      serverApiJson<Bootstrap>("/api/v1/bootstrap"),
    ]);

    if (interview.status !== "ready") {
      transcript = await serverApiJson<TranscriptView>(`/api/v1/interviews/${id}/transcript`);
    }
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
    <div className="flex flex-col gap-6">
      <h1 className="font-heading text-2xl font-semibold text-text-primary">Interview</h1>
      {transcript ? (
        <InterviewRoom transcript={transcript} />
      ) : (
        <InterviewReview interview={interview} budget={bootstrap.budget} />
      )}
    </div>
  );
}
