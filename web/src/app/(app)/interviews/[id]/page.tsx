import { headers } from "next/headers";
import Link from "next/link";
import { notFound, redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { InterviewReview } from "@/components/interviews/interview-review";
import { InterviewRoom } from "@/components/interviews/interview-room";
import { StatusPill } from "@/components/ui/status-pill";
import type { Bootstrap } from "@/lib/api/client";
import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { InterviewDetail, InterviewStatus, TranscriptView } from "@/lib/interviews/types";
import { formatManilaDate } from "@/lib/dates";

const statusLabels: Record<InterviewStatus, string> = {
  ready: "Ready to start",
  active: "In progress",
  paused: "Paused",
  interrupted: "Interrupted",
  ended: "Completed",
  abandoned: "Abandoned",
  expired: "Expired",
};

const statusTones = {
  ready: "info",
  active: "primary",
  paused: "warning",
  interrupted: "warning",
  ended: "success",
  abandoned: "danger",
  expired: "neutral",
} as const;

export default async function InterviewPage({
  params,
  searchParams,
}: {
  params: Promise<{ id: string }>;
  searchParams: Promise<{ jd?: string; resume?: string; from?: string }>;
}) {
  const path = (await headers()).get("x-pathname") ?? "/interviews";
  const { id } = await params;
  const { jd, resume, from } = await searchParams;
  // The list passes its own filtered address so the back link doesn't undo it.
  const backHref =
    from && from.startsWith("/interviews") && !from.startsWith("//") ? from : "/interviews";
  let interview: InterviewDetail;
  let bootstrap: Bootstrap;
  let transcript: TranscriptView | undefined;
  let profileName: string;

  try {
    const [loadedInterview, loadedBootstrap, profiles] = await Promise.all([
      serverApiJson<InterviewDetail>(`/api/v1/interviews/${id}`),
      serverApiJson<Bootstrap>("/api/v1/bootstrap"),
      serverApiJson<{ key: string; displayName: string }[]>("/api/v1/career-profiles").catch(
        () => [],
      ),
    ]);
    interview = loadedInterview;
    bootstrap = loadedBootstrap;
    profileName =
      profiles.find((profile) => profile.key === interview.careerProfileKey)?.displayName ??
      interview.careerProfileKey;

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
      <div className="print:hidden">
        <Link href={backHref} className="tap-link text-sm font-medium text-primary hover:underline">
          ← Interview History
        </Link>
      </div>

      <div className="flex flex-col gap-1 lg:border-b lg:border-border lg:pb-4">
        <p className="hidden items-center gap-2 text-xs font-semibold tracking-[0.14em] text-text-muted uppercase lg:flex">
          <span
            aria-hidden
            className="size-1.5 rounded-full bg-signal shadow-[0_0_8px_var(--signal)]"
          />
          {profileName}
        </p>
        <div className="flex items-center justify-between gap-3">
          <h1 className="min-w-0 flex-1 font-heading text-2xl leading-tight font-semibold text-text-primary lg:text-3xl">
            {interview.targetRoleTitle || "Interview"}
          </h1>
          <StatusPill tone={statusTones[interview.status]} className="lg:hidden">
            {interview.status === "ended" ? "Session completed" : statusLabels[interview.status]}
          </StatusPill>
        </div>
        <p className="text-xs text-text-secondary">
          <span className="lg:hidden">
            {profileName} ·{" "}
            {interview.status === "ended" ? "" : `${interview.durationLimitMinutes} min · `}
            {interview.mode === "learning" ? "Learning Mode" : "Interview Mode"}
          </span>
          <span className="hidden lg:inline">
            {interview.durationLimitMinutes} min ·{" "}
            {interview.mode === "learning" ? "Learning Mode" : "Interview Mode"} ·{" "}
            {interview.startedAt ? "started" : "created"}{" "}
            {formatManilaDate(interview.startedAt ?? interview.createdAt)}
          </span>
        </p>
      </div>

      {transcript ? (
        <InterviewRoom transcript={transcript} profileName={profileName} />
      ) : (
        <InterviewReview
          interview={interview}
          budget={bootstrap.budget}
          voiceConsentState={bootstrap.voiceConsentState}
          voiceConsentVersion={bootstrap.voiceConsentVersion}
          jobDescriptionId={jd}
          resumeId={resume}
        />
      )}
    </div>
  );
}
