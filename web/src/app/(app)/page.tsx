import { ArrowRight, CalendarDays, ChartNoAxesCombined, FileText, Sparkles } from "lucide-react";
import { headers } from "next/headers";
import Link from "next/link";
import { redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { LinkButton } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { EmptyState } from "@/components/ui/empty-state";
import { ScoreBar } from "@/components/ui/score-bar";
import { SignalOrb } from "@/components/ui/signal-orb";
import { StatCard } from "@/components/ui/stat-card";
import { StatusPill } from "@/components/ui/status-pill";
import type { Bootstrap } from "@/lib/api/client";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import type { JobDescriptionSummary } from "@/lib/documents/types";
import { serverApiJson } from "@/lib/api/server-fetch";
import { formatManilaDate } from "@/lib/dates";
import { scoreBand } from "@/lib/interviews/score-band";
import { loadCompletedReports } from "@/lib/interviews/reports";
import { sessionStatus } from "@/lib/interviews/status";
import { openInterviewStatuses, type InterviewHistoryItem } from "@/lib/interviews/types";

const consentLabels = {
  never: "Never given",
  outdated: "Outdated",
  withdrawn: "Withdrawn",
} as const;

const levelLabels: Record<string, string> = {
  junior: "Junior",
  mid: "Mid-level",
  senior: "Senior",
  architect: "Architect",
  ai_assessed: "AI-assessed",
};

type DeveloperProfile = { displayName: string | null };

const longDate = new Intl.DateTimeFormat("en-PH", {
  weekday: "long",
  month: "long",
  day: "numeric",
  timeZone: "Asia/Manila",
});

import { pesos } from "@/lib/money";

export default async function DashboardPage() {
  const path = (await headers()).get("x-pathname") ?? "/";
  let profile: DeveloperProfile;
  let bootstrap: Bootstrap;
  let interviews: InterviewHistoryItem[];
  let jobDescriptions: JobDescriptionSummary[];

  try {
    [profile, bootstrap, interviews, jobDescriptions] = await Promise.all([
      serverApiJson<DeveloperProfile>("/api/v1/developer-profile"),
      serverApiJson<Bootstrap>("/api/v1/bootstrap"),
      serverApiJson<InterviewHistoryItem[]>("/api/v1/interviews"),
      serverApiJson<JobDescriptionSummary[]>("/api/v1/job-descriptions").catch(() => []),
    ]);
  } catch (error) {
    // Pages and layouts render concurrently, so this page needs the same two guards.
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;

    throw error;
  }

  const displayName = profile.displayName?.trim();
  const openInterview = interviews.find((interview) =>
    openInterviewStatuses.includes(interview.status),
  );
  const completed = interviews.filter((interview) => interview.status === "ended");
  const reports = await loadCompletedReports(interviews);
  const scoreById = Object.fromEntries(
    reports.flatMap((report) =>
      typeof report.report?.overall === "number"
        ? [[report.interviewId, report.report.overall] as const]
        : [],
    ),
  );
  const improvements = [
    ...new Set(reports.flatMap((report) => report.report?.weaknesses ?? [])),
  ].slice(0, 3);
  const recent = interviews
    .filter((interview) => !openInterviewStatuses.includes(interview.status))
    .sort(
      (a, b) =>
        Date.parse(b.closedAt ?? b.createdAt) - Date.parse(a.closedAt ?? a.createdAt),
    )
    .slice(0, 5);
  const detailRows = await Promise.all(
    interviews.slice(0, 8).map((interview) =>
      serverApiJson<{ id: string; targetRoleTitle: string }>(
        `/api/v1/interviews/${interview.id}`,
      ).catch(() => null),
    ),
  );
  const titles = Object.fromEntries(
    detailRows.flatMap((detail) =>
      detail?.targetRoleTitle ? [[detail.id, detail.targetRoleTitle] as const] : [],
    ),
  );
  const recentJobDescription = (Array.isArray(jobDescriptions) ? jobDescriptions : [])
    .filter((job) => job.status === "active")
    .sort((a, b) => Date.parse(b.updatedAt) - Date.parse(a.updatedAt))[0];
  const latestReport = reports[0];
  const latestInterview = latestReport
    ? interviews.find((interview) => interview.id === latestReport.interviewId)
    : undefined;

  const latestDimensions = (latestReport?.report?.dimensions ?? [])
    .filter(
      (dimension) =>
        dimension.assessed &&
        dimension.score !== null &&
        !["grammar", "communication", "delivery", "confidence"].includes(dimension.key),
    )
    .sort((a, b) => (b.score ?? 0) - (a.score ?? 0));
  const strongest = latestDimensions[0]
    ? { displayName: latestDimensions[0].displayName, score: latestDimensions[0].score ?? 0 }
    : undefined;
  const latestOverall =
    typeof latestReport?.report?.overall === "number" ? latestReport.report.overall : null;
  // A lone callout spans the full row instead of stopping at half width.
  const calloutCount =
    (!bootstrap.profileComplete ? 1 : 0) + (bootstrap.aiConsentState !== "current" ? 1 : 0);

  return (
    <div className="flex flex-col gap-6">
      <section className="studio-panel relative overflow-hidden px-5 py-7 sm:px-8 sm:py-9">
        <div className="relative z-10 grid items-center gap-6 sm:grid-cols-[minmax(0,1fr)_auto]">
          <div className="flex min-w-0 flex-col gap-3">
            <p className="flex items-center gap-2 text-xs font-semibold tracking-[0.14em] text-text-muted uppercase">
              <span
                aria-hidden
                className="size-1.5 rounded-full bg-signal shadow-[0_0_8px_var(--palette-mint-400)]"
              />
              {longDate.format(new Date())}
            </p>
            <h1 className="font-heading text-3xl leading-[1.06] font-semibold text-balance text-text-primary sm:text-4xl">
              {displayName ? `Welcome back, ${displayName}` : "Welcome back"}
            </h1>
            <p className="max-w-xl text-sm text-text-secondary">
              Pick up where you left off, or start a focused practice session.
            </p>
            <div className="mt-1 flex flex-wrap items-center gap-2">
              <LinkButton href={openInterview ? `/interviews/${openInterview.id}` : "/interviews/new"}>
                {openInterview ? <ArrowRight aria-hidden /> : <Sparkles aria-hidden />}
                {openInterview ? "Resume interview" : "Start interview"}
              </LinkButton>
              <LinkButton href="/progress" variant="outline">
                <ChartNoAxesCombined aria-hidden />
                Progress &amp; insights
              </LinkButton>
            </div>
            {!openInterview && recentJobDescription && (
              <p className="flex flex-wrap items-center gap-x-2 text-sm text-text-secondary">
                <span>Reuse your latest job description:</span>{" "}
                <Link
                  href={`/interviews/new?jd=${encodeURIComponent(recentJobDescription.id)}`}
                  className="tap-link inline-flex min-h-11 items-center gap-1 font-medium text-primary hover:underline"
                >
                  {recentJobDescription.title?.trim() || "Untitled job description"}
                  <ArrowRight aria-hidden className="size-4" />
                </Link>
              </p>
            )}
          </div>
          <div className="hidden justify-self-end sm:block">
            <SignalOrb live={openInterview !== undefined} className="w-32 lg:w-44" />
          </div>
        </div>
        <SignalOrb
          live={openInterview !== undefined}
          className="pointer-events-none absolute -top-8 -right-10 w-44 opacity-30 sm:hidden"
        />
      </section>

      {calloutCount > 0 && (
        <div className={calloutCount > 1 ? "grid gap-3 sm:grid-cols-2" : "grid gap-3"}>
          {!bootstrap.profileComplete && (
            <Link
              href="/settings#developer-profile"
              className="group rounded-[var(--radius-card)] outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
            >
              <Card className="h-full border-info/30 bg-info/5 transition-colors group-hover:border-info/60">
                <CardHeader className="flex items-start justify-between gap-2">
                  <CardTitle className="text-base group-hover:underline">
                    Complete your Developer Profile
                  </CardTitle>
                  <ArrowRight
                    aria-hidden
                    className="mt-1 size-4 shrink-0 text-text-muted transition-transform group-hover:translate-x-0.5 group-hover:text-text-primary"
                  />
                </CardHeader>
                <CardContent className="text-text-secondary">
                  Your name, role and Target Level tailor every interview.
                </CardContent>
              </Card>
            </Link>
          )}

          {bootstrap.aiConsentState !== "current" && (
            <Link
              href="/settings#privacy"
              className="group rounded-[var(--radius-card)] outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
            >
              <Card className="h-full border-warning/40 bg-warning/5 transition-colors group-hover:border-warning/70">
                <CardHeader className="flex items-start justify-between gap-2">
                  <CardTitle className="text-base group-hover:underline">
                    AI Consent: {consentLabels[bootstrap.aiConsentState]}
                  </CardTitle>
                  <ArrowRight
                    aria-hidden
                    className="mt-1 size-4 shrink-0 text-text-muted transition-transform group-hover:translate-x-0.5 group-hover:text-text-primary"
                  />
                </CardHeader>
                <CardContent className="text-text-secondary">
                  Review what is sent to the AI provider before your first interview.
                </CardContent>
              </Card>
            </Link>
          )}
        </div>
      )}

      {openInterview && (
        <Card className="border-signal/40 bg-primary-subtle">
          <CardContent className="flex flex-col gap-3 pt-5 sm:flex-row sm:items-center sm:justify-between">
            <div className="flex min-w-0 flex-col gap-1.5">
              <div className="flex flex-wrap items-center gap-2">
                <StatusPill tone={sessionStatus(openInterview).tone}>
                  {sessionStatus(openInterview).label}
                </StatusPill>
                <span className="text-sm font-medium text-text-primary">
                  {openInterview.careerProfileDisplayName}
                </span>
              </div>
              <p className="text-sm text-text-secondary">
                {levelLabels[openInterview.targetLevel] ?? openInterview.targetLevel} ·{" "}
                {openInterview.durationLimitMinutes}-minute session · created{" "}
                {formatManilaDate(openInterview.createdAt)}
              </p>
              {openInterview.resumeExpiresAt && (
                <p className="text-xs font-medium text-primary">
                  Resume available until {formatManilaDate(openInterview.resumeExpiresAt)}
                </p>
              )}
            </div>
            <LinkButton
              href={`/interviews/${openInterview.id}`}
              variant="outline"
              className="hidden sm:inline-flex"
            >
              Resume interview
              <ArrowRight aria-hidden />
            </LinkButton>
          </CardContent>
        </Card>
      )}

      <div className="grid grid-cols-1 gap-3 sm:grid-cols-3 sm:gap-4">
        <StatCard
          label="Interviews completed"
          value={String(completed.length)}
          note={completed.length === 0 ? "Your first session is one click away" : "Across all Career Profiles"}
          icon={CalendarDays}
        />
        <StatCard
          label="Latest score"
          value={latestOverall === null ? "—" : latestOverall.toFixed(1)}
          note={
            latestReport
              ? [
                  latestOverall === null ? null : scoreBand(latestOverall).label,
                  latestOverall === null ? null : `${latestOverall.toFixed(1)} of 10`,
                  latestInterview?.careerProfileDisplayName ?? "Profile",
                  formatManilaDate(latestReport.createdAt),
                ]
                  .filter(Boolean)
                  .join(" · ")
              : "Available after your first report"
          }
          href={latestReport ? `/interviews/${latestReport.interviewId}` : undefined}
          icon={FileText}
        />
        <StatCard
          label="Strongest dimension"
          value={strongest?.displayName ?? "—"}
          size="text"
          note={
            strongest === undefined
              ? "Unlocks after your first report"
              : `${strongest.score.toFixed(1)} on the latest report · ${scoreBand(strongest.score).label}`
          }
          href={latestReport ? `/interviews/${latestReport.interviewId}` : undefined}
          icon={Sparkles}
        />
      </div>

      <div className="grid items-start gap-4 lg:grid-cols-[1.6fr_1fr]">
        <Card>
          <CardHeader>
            <div className="flex w-full items-center justify-between gap-2">
              <CardTitle>Recent interviews</CardTitle>
              <Link
                href="/interviews"
                className="tap-link inline-flex min-h-11 items-center text-sm font-medium text-primary hover:underline"
              >
                View all
              </Link>
            </div>
          </CardHeader>
          <CardContent>
            {recent.length === 0 ? (
              <EmptyState
                icon={Sparkles}
                title="No interviews yet"
                description="Your completed and in-progress sessions will appear here."
                action={
                  <LinkButton
                    href={openInterview ? `/interviews/${openInterview.id}` : "/interviews/new"}
                    variant="outline"
                  >
                    {openInterview ? "Resume interview" : "Start interview"}
                  </LinkButton>
                }
                className="border-0 bg-transparent px-0 py-6"
              />
            ) : (
              <ul className="flex flex-col">
                {recent.map((interview) => (
                  <li key={interview.id}>
                    <Link
                      href={`/interviews/${interview.id}`}
                      className="-mx-2 flex flex-wrap items-center justify-between gap-3 rounded-[var(--radius-control)] border-t border-border px-2 py-3 transition-colors first:border-t-0 first:pt-0 hover:bg-primary-subtle/60"
                    >
                      <span className="flex min-w-0 flex-col gap-0.5">
                        <span className="font-medium text-text-primary">
                          {titles[interview.id] ?? interview.careerProfileDisplayName}
                        </span>
                        <span className="text-xs text-text-secondary">
                          {interview.careerProfileDisplayName} ·{" "}
                          {levelLabels[interview.targetLevel] ?? interview.targetLevel} ·{" "}
                          {interview.mode === "learning" ? "Learning" : "Interview"} ·{" "}
                          {interview.durationLimitMinutes} min
                        </span>
                      </span>
                      <span className="flex items-center gap-3">
                        <StatusPill tone={sessionStatus(interview).tone}>
                          {sessionStatus(interview).label}
                        </StatusPill>
                        <time
                          dateTime={interview.closedAt ?? interview.createdAt}
                          className="text-xs text-text-muted"
                        >
                          {formatManilaDate(interview.closedAt ?? interview.createdAt)}
                        </time>
                        <span className="metric text-lg font-semibold tabular-nums text-text-primary">
                          {scoreById[interview.id]?.toFixed(1) ?? "—"}
                        </span>
                      </span>
                    </Link>
                  </li>
                ))}
              </ul>
            )}
          </CardContent>
        </Card>

        <div className="flex flex-col gap-4">
          <Card>
            <CardHeader>
              <CardTitle>Focus next</CardTitle>
            </CardHeader>
            <CardContent className="flex flex-col gap-4">
              {improvements.length === 0 ? (
                <p className="text-sm text-text-secondary">
                  Complete an interview and your priority improvements will show up here.
                </p>
              ) : (
                <ul className="flex flex-col gap-3">
                  {improvements.map((item, index) => (
                    <li key={item} className="flex gap-3 text-sm text-text-secondary">
                      <span
                        aria-hidden
                        className="metric shrink-0 text-xs font-semibold text-primary"
                      >
                        {String(index + 1).padStart(2, "0")}
                      </span>
                      {item}
                    </li>
                  ))}
                </ul>
              )}
              {latestReport && (
                <Link
                  href={`/interviews/${latestReport.interviewId}`}
                  className="tap-link inline-flex min-h-11 items-center gap-1 text-sm font-medium text-primary hover:underline"
                >
                  View the report behind these
                  <ArrowRight aria-hidden className="size-4" />
                </Link>
              )}
            </CardContent>
          </Card>

          <Card>
            <CardHeader>
              <CardTitle>AI budget</CardTitle>
            </CardHeader>
            <CardContent className="flex flex-col gap-2">
              <div className="flex items-baseline justify-between gap-2">
                <span className="text-sm text-text-secondary tabular-nums">
                  {pesos.format(bootstrap.budget.remainingPhp)} left
                </span>
                <Link
                  href="/settings#ai-budget"
                  className="tap-link inline-flex min-h-11 items-center text-sm font-medium text-primary hover:underline"
                >
                  Manage
                </Link>
              </div>
              <ScoreBar
                value={Math.max(0, bootstrap.budget.capPhp - bootstrap.budget.remainingPhp)}
                max={Math.max(1, bootstrap.budget.capPhp)}
              />
              <p className="text-xs text-text-muted">
                {pesos.format(bootstrap.budget.capPhp)} cap this month
              </p>
            </CardContent>
          </Card>
        </div>
      </div>
    </div>
  );
}


