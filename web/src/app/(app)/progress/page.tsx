import { ArrowDownRight, ArrowUpRight, ChartNoAxesCombined, Target } from "lucide-react";
import { headers } from "next/headers";
import Link from "next/link";
import { redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { LearningRecommendations } from "@/components/progress/learning-recommendations";
import { SkillCatalogue } from "@/components/progress/skill-catalogue";
import { LinkButton } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { EmptyState } from "@/components/ui/empty-state";
import { PageHeader } from "@/components/ui/page-header";
import { ScoreBar } from "@/components/ui/score-bar";
import { StatusPill } from "@/components/ui/status-pill";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import { formatManilaDate } from "@/lib/dates";
import { scoreBand } from "@/lib/interviews/score-band";
import type {
  CareerProfileSummary,
  LearningRecommendationView,
  ProgressOverviewView,
  SkillsProgressView,
} from "@/lib/progress/types";
import { cn } from "@/lib/utils";

const levelLabels: Record<string, string> = {
  junior: "Junior",
  mid: "Mid-level",
  senior: "Senior",
  architect: "Architect",
  ai_assessed: "AI-assessed",
};

function levelLabel(level: string | undefined): string {
  if (!level) return "—";

  return levelLabels[level] ?? level;
}

function startInterviewLabel(displayName: string): string {
  return /^[aeiou]/i.test(displayName)
    ? `Start an ${displayName} interview`
    : `Start a ${displayName} interview`;
}

export default async function ProgressPage(
  props?: {
    searchParams?: Promise<{ profile?: string | string[] }>;
  },
) {
  const path = (await headers()).get("x-pathname") ?? "/progress";
  const requested = (await props?.searchParams)?.profile;
  const requestedKey = typeof requested === "string" ? requested : null;

  let profiles: CareerProfileSummary[] = [];
  let selected: CareerProfileSummary | null = null;
  let overview: ProgressOverviewView | null = null;
  let skills: SkillsProgressView | null = null;
  let recommendations: LearningRecommendationView[] = [];

  try {
    profiles = await serverApiJson<CareerProfileSummary[]>("/api/v1/career-profiles");
    if (profiles.length > 0) {
      selected = profiles.find((profile) => profile.key === requestedKey) ?? profiles[0];
      const query = `careerProfileKey=${encodeURIComponent(selected.key)}`;
      [overview, skills, recommendations] = await Promise.all([
        serverApiJson<ProgressOverviewView>(`/api/v1/progress/overview?${query}`),
        serverApiJson<SkillsProgressView>(`/api/v1/progress/skills?${query}`),
        serverApiJson<LearningRecommendationView[]>(
          `/api/v1/learning-recommendations?${query}`,
        ),
      ]);
    }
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
        <PageHeader
          title="Progress & Insights"
          description="Scores, recurring gaps and recommendations per Career Profile. Profiles are never mixed, so each picture stands on its own."
        />
        <EmptyState
          icon={ChartNoAxesCombined}
          title="No active career profiles"
          description="No active Career Profiles are available right now. Progress insights appear once a Career Profile is published."
        />
      </div>
    );
  }

  if (!selected || !overview || !skills) {
    return (
      <div className="flex flex-col gap-6">
        <PageHeader
          title="Progress & Insights"
          description="Scores, recurring gaps and recommendations per Career Profile. Profiles are never mixed, so each picture stands on its own."
        />
        <EmptyState
          icon={ChartNoAxesCombined}
          title="No active career profiles"
          description="No active Career Profiles are available right now. Progress insights appear once a Career Profile is published."
        />
      </div>
    );
  }

  const hasReports = overview.completedReportCount > 0;
  const dimensions = [...overview.dimensions].sort(
    (left, right) => left.score - right.score || left.key.localeCompare(right.key),
  );
  const practiceQuery = new URLSearchParams({ profile: selected.key });
  const latestLevel =
    overview.latest?.targetLevel ?? overview.recentReports[0]?.targetLevel ?? null;
  if (latestLevel) practiceQuery.set("level", latestLevel);
  const practiceHref = `/interviews/new?${practiceQuery.toString()}`;
  const latestHref = overview.latest
    ? `/interviews/${overview.latest.interviewId}`
    : overview.recentReports[0]
      ? `/interviews/${overview.recentReports[0].interviewId}`
      : null;

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Progress & Insights"
        description="Scores, recurring gaps and recommendations per Career Profile. Profiles are never mixed, so each picture stands on its own."
      />

      <div className="flex flex-col gap-6">
        <nav aria-label="Career Profile" className="flex flex-wrap gap-2">
          {profiles.map((profile) => {
            const current = profile.key === selected.key;

            return (
              <Link
                key={profile.key}
                href={`/progress?profile=${encodeURIComponent(profile.key)}`}
                aria-current={current ? "page" : undefined}
                className={cn(
                  "inline-flex min-h-11 items-center rounded-[var(--radius-pill)] border px-4 text-sm transition-colors",
                  current
                    ? "border-primary bg-primary-subtle font-medium text-primary"
                    : "border-border bg-surface text-text-secondary hover:border-border-strong hover:text-text-primary",
                )}
              >
                {profile.displayName}
              </Link>
            );
          })}
        </nav>

        <section className="flex flex-col gap-4">
          <div className="flex flex-wrap items-end justify-between gap-2">
            <div>
              <h2 className="font-heading text-xl font-semibold text-text-primary">
                {selected.displayName}
              </h2>
              <p className="text-sm text-text-secondary">
                {hasReports
                  ? `Based on ${overview.completedReportCount} ${
                      overview.completedReportCount === 1 ? "completed report" : "completed reports"
                    } · version ${overview.profileVersionNumber} · rubric ${overview.rubricVersion}`
                  : "No completed reports for this profile yet."}
              </p>
            </div>
            {hasReports && (
              <Link
                href={`/interviews?careerProfileKey=${encodeURIComponent(selected.key)}`}
                className="tap-link inline-flex min-h-11 items-center text-sm font-medium text-primary hover:underline"
              >
                View sessions
              </Link>
            )}
          </div>

          {!hasReports ? (
            <EmptyState
              icon={ChartNoAxesCombined}
              title={`No completed reports for ${selected.displayName} yet`}
              description="Finish an interview in this Career Profile to see its score trend, dimension breakdown and recurring gaps. Your skill catalogue and recommendations stay available below."
              action={<LinkButton href={practiceHref}>{startInterviewLabel(selected.displayName)}</LinkButton>}
            />
          ) : (
            <>
              <div className="grid gap-4 lg:grid-cols-[1fr_1.4fr]">
                {overview.latest ? (
                  <Card className="self-start border-primary/25 bg-primary-subtle">
                    <CardContent className="flex flex-col gap-2 pt-5">
                      <p className="text-xs font-medium tracking-[0.12em] text-text-muted uppercase">
                        Latest comparable score
                      </p>
                      <p className="font-heading text-5xl leading-none font-semibold text-primary">
                        {overview.latest.overall.toFixed(1)}
                        <span className="ml-1 text-base font-normal text-text-muted">/ 10</span>
                      </p>
                      <p className="text-sm text-text-secondary">
                        {scoreBand(overview.latest.overall).label}
                      </p>
                      <Link
                        href={latestHref ?? `/interviews/${overview.latest.interviewId}`}
                        className="tap-link inline-flex min-h-11 items-center text-sm font-medium text-primary hover:underline"
                      >
                        View latest report
                      </Link>
                      {overview.delta !== null && overview.previous !== null ? (
                        <p className="text-sm text-text-secondary">
                          <span className="inline-flex items-center gap-1">
                            {overview.delta >= 0 ? (
                              <ArrowUpRight aria-hidden className="size-4 text-success" />
                            ) : (
                              <ArrowDownRight aria-hidden className="size-4 text-warning" />
                            )}
                            {`${overview.delta >= 0 ? "+" : ""}${overview.delta.toFixed(1)} from the previous report (${overview.previous.overall.toFixed(1)} → ${overview.latest.overall.toFixed(1)})`}
                          </span>
                        </p>
                      ) : (
                        <p className="text-sm text-text-secondary">
                          First comparable data point. A trend appears once two comparable reports
                          exist.
                        </p>
                      )}
                      <p className="text-xs text-text-secondary">
                        Latest report: {formatManilaDate(overview.latest.endedAt)} ·{" "}
                        {levelLabel(overview.latest.targetLevel)} · rubric{" "}
                        {overview.latest.rubricVersion}
                      </p>
                      <p className="text-xs text-text-secondary">
                        Only comparable interviews (same profile, target level and rubric version)
                        are trended.
                      </p>
                      <p className="mt-auto text-xs text-text-muted">
                        A score is evidence for practice, not a hiring prediction.
                      </p>
                    </CardContent>
                  </Card>
                ) : (
                  <Card className="self-start">
                    <CardHeader>
                      <CardTitle>Comparable trend</CardTitle>
                    </CardHeader>
                    <CardContent className="flex flex-col gap-2">
                      <p className="text-sm text-text-secondary">
                        No comparable interview reports yet.
                      </p>
                      <p className="text-xs text-text-muted">
                        Only comparable interviews (same profile, target level and rubric version)
                        are trended.
                      </p>
                    </CardContent>
                  </Card>
                )}

                <Card>
                  <CardHeader>
                    <CardTitle>Dimension breakdown</CardTitle>
                    <p className="text-xs text-text-muted">
                      Weakest first, averaged across comparable reports.
                    </p>
                  </CardHeader>
                  <CardContent className="flex flex-col gap-3">
                    {dimensions.length === 0 ? (
                      <p className="text-sm text-text-secondary">
                        No dimension scores yet. Finish an interview in this Career Profile and
                        each rubric dimension is averaged here.
                      </p>
                    ) : (
                      <>
                        {dimensions.map((dimension) => (
                          <div key={dimension.key} className="flex flex-col gap-1">
                            <div className="flex items-baseline justify-between gap-2 text-sm">
                              <span className="text-text-primary">{dimension.displayName}</span>
                              <span className="font-medium text-text-secondary">
                                {dimension.score.toFixed(1)}
                              </span>
                            </div>
                            <ScoreBar value={dimension.score} />
                            <div className="flex flex-wrap items-center justify-between gap-2 text-xs text-text-muted">
                              <span>
                                Assessed in {dimension.assessedCount}{" "}
                                {dimension.assessedCount === 1 ? "report" : "reports"}
                              </span>
                              <Link
                                href={`/interviews/${dimension.latestInterviewId}#report-dimensions`}
                                className="tap-link inline-flex min-h-11 items-center font-medium text-primary hover:underline"
                              >
                                See evidence
                              </Link>
                            </div>
                          </div>
                        ))}
                        <div className="flex justify-between text-xs text-text-muted">
                          <span>0</span>
                          <span>5</span>
                          <span>10</span>
                        </div>
                      </>
                    )}
                  </CardContent>
                </Card>
              </div>

              <Card>
                <CardHeader>
                  <CardTitle className="flex items-center gap-2">
                    <Target aria-hidden className="size-4 text-text-muted" />
                    Recurring gaps to practice
                  </CardTitle>
                </CardHeader>
                <CardContent>
                  {overview.recurringGaps.length === 0 ? (
                    <p className="text-sm text-text-secondary">
                      No recurring gaps across these reports yet.
                    </p>
                  ) : (
                    <ul className="flex flex-col gap-2">
                      {overview.recurringGaps.map((gap) => (
                        <li key={gap.label} className="flex gap-2 text-sm text-text-secondary">
                          <span
                            aria-hidden
                            className="mt-1.5 size-1.5 shrink-0 rounded-full bg-warning"
                          />
                          <span className="flex flex-1 flex-wrap items-center justify-between gap-2">
                            <span>
                              {gap.label}
                              {gap.count > 1 && (
                                <span className="ml-1 text-text-muted">
                                  (reported {gap.count} times)
                                </span>
                              )}
                            </span>
                            <Link
                              href={`/interviews/${gap.latestInterviewId}`}
                              className="tap-link inline-flex min-h-11 items-center text-xs font-medium text-primary hover:underline"
                            >
                              See evidence
                            </Link>
                          </span>
                        </li>
                      ))}
                    </ul>
                  )}
                </CardContent>
              </Card>

              <Card>
                <CardHeader>
                  <CardTitle>Recent reports</CardTitle>
                </CardHeader>
                <CardContent>
                  {overview.recentReports.length === 0 ? (
                    <p className="text-sm text-text-secondary">
                      Finish an interview in this Career Profile to see its reports here.
                    </p>
                  ) : (
                    <ul className="flex flex-col">
                      {overview.recentReports.map((report) => (
                        <li
                          key={report.interviewId}
                          className="border-t border-border py-2 first:border-t-0 first:pt-0"
                        >
                          <Link
                            href={`/interviews/${report.interviewId}`}
                            className="flex min-h-11 flex-wrap items-center justify-between gap-2 text-sm hover:text-primary"
                          >
                            <span className="text-text-secondary">
                              {formatManilaDate(report.endedAt)} ·{" "}
                              {levelLabel(report.targetLevel)} · rubric {report.rubricVersion}
                              {report.mode === "learning" && " · Learning Mode"}
                            </span>
                            <span className="flex flex-wrap items-center gap-2">
                              <StatusPill tone={report.comparable ? "primary" : "neutral"}>
                                {report.comparable ? "Comparable" : "Not comparable"}
                              </StatusPill>
                              <span className="font-medium text-text-primary tabular-nums">
                                {report.overall.toFixed(1)}
                              </span>
                              <span className="whitespace-nowrap text-primary">View report</span>
                            </span>
                          </Link>
                        </li>
                      ))}
                    </ul>
                  )}
                </CardContent>
              </Card>
            </>
          )}

          <Card>
            <CardHeader>
              <CardTitle>Learning recommendations</CardTitle>
            </CardHeader>
            <CardContent>
              <LearningRecommendations
                key={selected.key}
                careerProfileKey={selected.key}
                recommendations={recommendations}
              />
            </CardContent>
          </Card>

          <SkillCatalogue key={selected.key} careerProfileKey={selected.key} skills={skills.skills} />
        </section>
      </div>
    </div>
  );
}
