import { ArrowDownRight, ArrowUpRight, ChartNoAxesCombined, Target } from "lucide-react";
import { headers } from "next/headers";
import Link from "next/link";
import { redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { LinkButton } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { ScoreBar } from "@/components/ui/score-bar";
import { EmptyState } from "@/components/ui/empty-state";
import { PageHeader } from "@/components/ui/page-header";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import { formatManilaDate } from "@/lib/dates";
import { average, loadCompletedReports } from "@/lib/interviews/reports";
import type { InterviewDetail, InterviewHistoryItem, InterviewReportView } from "@/lib/interviews/types";
import { cn } from "@/lib/utils";

function proficiency(score: number | null): string {
  if (score === null) return "Not assessed";
  if (score >= 8) return "Advanced";
  if (score >= 6.5) return "Proficient";
  if (score >= 5) return "Developing";

  return "Needs practice";
}

function evidenceBase(points: number): string {
  if (points === 0) return "No evidence";
  if (points <= 2) return "Low";
  if (points <= 5) return "Medium";

  return "High";
}

type ProfileProgress = {
  key: string;
  displayName: string;
  reports: InterviewReportView[];
  scores: number[];
  dimensions: { displayName: string; score: number }[];
  gaps: { label: string; count: number }[];
  skills: {
    key: string;
    displayName: string;
    covered: number;
    evidence: number;
    score: number | null;
    lastPracticed: string | null;
    latestInterviewId: string;
  }[];
};

function groupByProfile(
  interviews: InterviewHistoryItem[],
  reports: InterviewReportView[],
  details: Map<string, InterviewDetail>,
): ProfileProgress[] {
  const byId = new Map(interviews.map((interview) => [interview.id, interview]));
  const groups = new Map<string, ProfileProgress>();

  for (const report of reports) {
    const interview = byId.get(report.interviewId);
    if (!interview) continue;

    const group = groups.get(interview.careerProfileKey) ?? {
      key: interview.careerProfileKey,
      displayName: interview.careerProfileDisplayName,
      reports: [],
      scores: [],
      dimensions: [],
      gaps: [],
      skills: [],
    };
    group.reports.push(report);
    groups.set(interview.careerProfileKey, group);
  }

  for (const group of groups.values()) {
    group.reports.sort((a, b) => Date.parse(a.createdAt) - Date.parse(b.createdAt));
    group.scores = group.reports
      .map((report) => report.report?.overall)
      .filter((score): score is number => typeof score === "number");

    const dimensionScores = new Map<string, number[]>();
    const gapCounts = new Map<string, number>();

    for (const report of group.reports) {
      for (const dimension of report.report?.dimensions ?? []) {
        if (!dimension.assessed || dimension.score === null) continue;
        dimensionScores.set(dimension.displayName, [
          ...(dimensionScores.get(dimension.displayName) ?? []),
          dimension.score,
        ]);
      }
      for (const weakness of report.report?.weaknesses ?? []) {
        gapCounts.set(weakness, (gapCounts.get(weakness) ?? 0) + 1);
      }
    }

    group.dimensions = [...dimensionScores.entries()]
      .map(([displayName, scores]) => ({ displayName, score: average(scores) ?? 0 }))
      .sort((a, b) => a.score - b.score);
    group.gaps = [...gapCounts.entries()]
      .map(([label, count]) => ({ label, count }))
      .sort((a, b) => b.count - a.count)
      .slice(0, 4);

    const skillMap = new Map<string, ProfileProgress["skills"][number]>();
    const sampledScores = new Map<string, number[]>();
    for (const report of group.reports) {
      for (const evaluation of report.evaluations) {
        const scores = evaluation.dimensions
          .filter((dimension) => dimension.assessed && dimension.score !== null)
          .map((dimension) => dimension.score as number);
        sampledScores.set(evaluation.competencyKey, [
          ...(sampledScores.get(evaluation.competencyKey) ?? []),
          ...scores,
        ]);
      }
    }

    for (const report of group.reports) {
      const detail = details.get(report.interviewId);
      if (!detail) continue;

      for (const competency of detail.coverage) {
        const entry = skillMap.get(competency.competencyKey) ?? {
          key: competency.competencyKey,
          displayName: competency.displayName,
          covered: 0,
          evidence: 0,
          score: null,
          lastPracticed: null,
          latestInterviewId: report.interviewId,
        };
        const scores = sampledScores.get(competency.competencyKey) ?? [];
        entry.covered += 1;
        entry.evidence = scores.length;
        entry.score = average(scores);
        entry.lastPracticed = detail.endedAt ?? detail.createdAt;
        entry.latestInterviewId = report.interviewId;
        skillMap.set(competency.competencyKey, entry);
      }
    }
    group.skills = [...skillMap.values()].sort((a, b) => b.covered - a.covered);
  }

  return [...groups.values()];
}

export default async function ProgressPage(
  props?: {
    searchParams?: Promise<{ profile?: string | string[] }>;
  },
) {
  const path = (await headers()).get("x-pathname") ?? "/progress";
  let interviews: InterviewHistoryItem[];

  try {
    interviews = await serverApiJson<InterviewHistoryItem[]>("/api/v1/interviews");
  } catch (error) {
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;

    throw error;
  }

  const reports = await loadCompletedReports(interviews, 20);
  const detailList = await Promise.all(
    reports.map((report) =>
      serverApiJson<InterviewDetail>(`/api/v1/interviews/${report.interviewId}`).catch(() => null),
    ),
  );
  const details = new Map(
    detailList.filter((detail): detail is InterviewDetail => detail !== null).map((detail) => [
      detail.id,
      detail,
    ]),
  );
  const profiles = groupByProfile(interviews, reports, details);
  const requested = (await props?.searchParams)?.profile;
  const requestedKey = typeof requested === "string" ? requested : null;
  const selected =
    profiles.find((profile) => profile.key === requestedKey) ?? profiles[0] ?? null;
  const score = selected ? average(selected.scores) : null;
  const latest = selected && selected.scores.length > 0 ? selected.scores.at(-1)! : null;
  const prior = selected && selected.scores.length > 1 ? selected.scores.at(-2)! : null;
  const strengths = selected?.dimensions.filter((dimension) => dimension.score >= 8) ?? [];
  const drills = selected?.dimensions.slice(0, 2) ?? [];
  const latestDetail = selected?.reports.length
    ? details.get(selected.reports.at(-1)!.interviewId)
    : undefined;
  // The setup takes the profile and level; a single dimension cannot be carried, so the link says so.
  const practiceQuery = selected ? new URLSearchParams({ profile: selected.key }) : null;
  if (practiceQuery && latestDetail) {
    practiceQuery.set("level", latestDetail.targetLevel);
    if (latestDetail.targetRoleTitle) practiceQuery.set("role", latestDetail.targetRoleTitle);
  }
  const practiceHref = practiceQuery ? `/interviews/new?${practiceQuery.toString()}` : "/interviews/new";
  const languageKeys = ["grammar", "communication", "delivery", "confidence"];
  const technicalDimensions =
    selected?.dimensions.filter(
      (dimension) => !languageKeys.some((key) => dimension.displayName.toLowerCase().includes(key)),
    ) ?? [];
  const languageDimensions =
    selected?.dimensions.filter((dimension) =>
      languageKeys.some((key) => dimension.displayName.toLowerCase().includes(key)),
    ) ?? [];

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Progress & Insights"
        description="Scores, recurring gaps and recommendations per Career Profile. Profiles are never mixed, so each picture stands on its own."
      />

      {profiles.length === 0 ? (
        <EmptyState
          icon={ChartNoAxesCombined}
          title="Insights unlock after your first completed interview"
          description="Finish an interview to see your score trend, dimension breakdown and recurring gaps for that Career Profile."
          action={
            <LinkButton href="/interviews/new" variant="outline">
              Start interview
            </LinkButton>
          }
        />
      ) : (
        <div className="flex flex-col gap-6">
          <nav aria-label="Career Profile" className="flex flex-wrap gap-2">
            {profiles.map((profile) => {
              const current = profile.key === selected?.key;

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

          {selected && (
            <section className="flex flex-col gap-4">
              <div className="flex flex-wrap items-end justify-between gap-2">
                <div>
                  <h2 className="font-heading text-xl font-semibold text-text-primary">
                    {selected.displayName}
                  </h2>
                  <p className="text-sm text-text-secondary">
                    Based on {selected.reports.length}{" "}
                    {selected.reports.length === 1 ? "completed report" : "completed reports"}.
                    {/* One profile at a time keeps unlike Career Profiles apart. */}
                  </p>
                </div>
                <Link
                  href={`/interviews?careerProfileKey=${encodeURIComponent(selected.key)}`}
                  className="tap-link text-sm font-medium text-primary hover:underline"
                >
                  View sessions
                </Link>
              </div>

              <div className="grid gap-4 lg:grid-cols-[1fr_1.4fr]">
                <Card className="self-start border-primary/25 bg-primary-subtle">
                  <CardContent className="flex flex-col gap-2 pt-5">
                    <p className="text-xs font-medium tracking-[0.12em] text-text-muted uppercase">
                      Average score
                    </p>
                    <p className="font-heading text-5xl leading-none font-semibold text-primary">
                      {score === null ? "—" : score.toFixed(1)}
                      <span className="ml-1 text-base font-normal text-text-muted">/ 10</span>
                    </p>
                    {latest !== null && (
                      <p className="text-sm text-text-secondary">
                        {prior === null ? (
                          "First data point in this profile."
                        ) : (
                          <span className="inline-flex items-center gap-1">
                            {latest >= prior ? (
                              <ArrowUpRight aria-hidden className="size-4 text-success" />
                            ) : (
                              <ArrowDownRight aria-hidden className="size-4 text-warning" />
                            )}
                            {`${latest >= prior ? "+" : ""}${(latest - prior).toFixed(1)} from the previous report (${prior.toFixed(1)} → ${latest.toFixed(1)})`}
                          </span>
                        )}
                      </p>
                    )}
                    <p className="text-xs text-text-secondary">
                      Latest report:{" "}
                      {selected.reports.at(-1)
                        ? formatManilaDate(selected.reports.at(-1)!.createdAt)
                        : "—"}
                      {latest !== null && ` · ${latest.toFixed(1)} / 10`}
                    </p>
                    <p className="mt-auto text-xs text-text-muted">
                      A score is evidence for practice, not a hiring prediction.
                    </p>
                  </CardContent>
                </Card>

                <Card>
                  <CardHeader>
                    <CardTitle>Dimension breakdown</CardTitle>
                    <p className="text-xs text-text-muted">Weakest first, averaged across reports.</p>
                  </CardHeader>
                  <CardContent className="flex flex-col gap-3">
                    {technicalDimensions.map((dimension) => (
                      <div key={dimension.displayName} className="flex flex-col gap-1">
                        <div className="flex items-baseline justify-between gap-2 text-sm">
                          <span className="text-text-primary">{dimension.displayName}</span>
                          <span className="font-medium text-text-secondary">
                            {dimension.score.toFixed(1)}
                          </span>
                        </div>
                        <ScoreBar value={dimension.score} />
                      </div>
                    ))}
                    <div className="flex justify-between text-xs text-text-muted">
                      <span>0</span>
                      <span>5</span>
                      <span>10</span>
                    </div>
                    {languageDimensions.length > 0 && (
                      <div className="mt-2 flex flex-col gap-2 border-t border-border pt-3">
                        <p className="text-xs font-medium tracking-[0.12em] text-text-muted uppercase">
                          Language &amp; delivery
                        </p>
                        {languageDimensions.map((dimension) => (
                          <div key={dimension.displayName} className="flex items-baseline justify-between text-sm">
                            <span className="text-text-secondary">{dimension.displayName}</span>
                            <span className="font-medium text-text-primary">
                              {dimension.score.toFixed(1)}
                            </span>
                          </div>
                        ))}
                      </div>
                    )}
                  </CardContent>
                </Card>
              </div>

              <Card>
                <CardHeader>
                  <CardTitle>Skill coverage and evidence</CardTitle>
                  <p className="text-xs text-text-muted">
                    What recent sessions covered, and how many evaluation points support it. This is
                    coverage, not a proficiency score.
                  </p>
                </CardHeader>
                <CardContent>
                  {selected.skills.length === 0 ? (
                    <p className="text-sm text-text-secondary">
                      Competency detail appears once a completed report is available.
                    </p>
                  ) : (
                    <>
                      <ul className="flex flex-col gap-2 xl:hidden">
                        {selected.skills.map((skill) => (
                          <li
                            key={skill.key}
                            className="flex flex-col gap-1 rounded-[var(--radius-control)] border border-border p-3"
                          >
                            <div className="flex items-center justify-between gap-2">
                              <span className="font-medium text-text-primary">{skill.displayName}</span>
                              <span className="rounded-[var(--radius-pill)] bg-surface px-2 py-0.5 text-xs text-text-secondary ring-1 ring-border">
                                {proficiency(skill.score)}
                              </span>
                            </div>
                            <p className="text-xs text-text-secondary">
                              Covered {skill.covered}× · {skill.evidence} evidence points ·{" "}
                              {evidenceBase(skill.evidence)}
                            </p>
                            <div className="flex items-center justify-between gap-2 text-xs">
                              <span className="text-text-muted">
                                Last Practiced{" "}
                                {skill.lastPracticed ? formatManilaDate(skill.lastPracticed) : "—"}
                              </span>
                              <Link
                                href={`/interviews/${skill.latestInterviewId}`}
                                aria-label={`View report for ${skill.displayName}`}
                                className="tap-link font-medium text-primary hover:underline"
                              >
                                View report
                              </Link>
                            </div>
                          </li>
                        ))}
                      </ul>
                      <p className="mb-2 text-sm text-text-secondary">
                        Covered = planned in a session. Evidence = graded evaluation points. A skill
                        can be covered without graded evidence.
                      </p>
                      <div className="hidden overflow-x-auto xl:block">
                    <table className="w-full min-w-[40rem] text-left text-sm">
                      <thead className="text-xs tracking-wide text-text-muted uppercase">
                        <tr>
                          <th className="py-2 font-medium">Skill</th>
                          <th className="py-2 font-medium">Covered</th>
                          <th className="py-2 font-medium">Sampled score</th>
                          <th className="py-2 font-medium">Evidence</th>
                          <th className="py-2 font-medium">Last Practiced</th>
                          <th className="py-2 font-medium">Evidence base</th>
                          <th className="py-2 font-medium">Proficiency</th>
                          <th className="py-2">
                            <span className="sr-only">Report</span>
                          </th>
                        </tr>
                      </thead>
                      <tbody>
                        {selected.skills.map((skill) => (
                          <tr key={skill.key} className="border-t border-border">
                            <td className="py-2 font-medium text-text-primary">{skill.displayName}</td>
                            <td className="py-2 text-text-secondary">{skill.covered}×</td>
                            <td className="py-2 font-medium text-text-primary tabular-nums">
                              {skill.score === null ? "—" : skill.score.toFixed(1)}
                            </td>
                            <td className="py-2 text-text-secondary">{skill.evidence}</td>
                            <td className="py-2 text-text-secondary">
                              {skill.lastPracticed ? formatManilaDate(skill.lastPracticed) : "—"}
                            </td>
                            <td className="py-2 text-text-secondary">
                              {evidenceBase(skill.evidence)}
                            </td>
                            <td className="py-2">
                              <span className="rounded-[var(--radius-pill)] bg-surface px-2 py-0.5 text-xs text-text-secondary ring-1 ring-border">
                                {proficiency(skill.score)}
                              </span>
                            </td>
                            <td className="py-2 text-right">
                              <Link
                                href={`/interviews/${skill.latestInterviewId}`}
                                aria-label={`View report for ${skill.displayName}`}
                                className="tap-link text-sm font-medium text-primary hover:underline"
                              >
                                View report
                              </Link>
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                    </div>
                    </>
                  )}
                </CardContent>
              </Card>

              <Card>
                <CardHeader>
                  <CardTitle className="flex items-center gap-2">
                    <Target aria-hidden className="size-4 text-text-muted" />
                    Recurring gaps to practice
                  </CardTitle>
                </CardHeader>
                <CardContent>
                  {selected.gaps.length === 0 ? (
                    <p className="text-sm text-text-secondary">
                      No recurring gaps across these reports yet.
                    </p>
                  ) : (
                    <ul className="flex flex-col gap-2">
                      {selected.gaps.map((gap) => (
                        <li key={gap.label} className="flex gap-2 text-sm text-text-secondary">
                          <span
                            aria-hidden
                            className="mt-1.5 size-1.5 shrink-0 rounded-full bg-warning"
                          />
                          <span>
                            {gap.label}
                            {gap.count > 1 && (
                              <span className="ml-1 text-text-muted">
                                (reported {gap.count} times)
                              </span>
                            )}
                          </span>
                        </li>
                      ))}
                    </ul>
                  )}
                </CardContent>
              </Card>

              <div className="grid gap-4 md:grid-cols-2">
                <Card>
                  <CardHeader>
                    <CardTitle>Recurring strengths</CardTitle>
                  </CardHeader>
                  <CardContent>
                    {strengths.length === 0 ? (
                      <p className="text-sm text-text-secondary">
                        Strengths appear once a dimension averages 8.0 or higher across this
                        profile&apos;s reports.
                      </p>
                    ) : (
                      <ul className="flex flex-col gap-2">
                        {strengths.map((strength) => (
                          <li key={strength.displayName} className="flex gap-2 text-sm text-text-secondary">
                            <span aria-hidden className="mt-1.5 size-1.5 shrink-0 rounded-full bg-success" />
                            <span>
                              <span className="font-medium text-text-primary">{strength.displayName}</span>{" "}
                              {strength.score.toFixed(1)}
                            </span>
                          </li>
                        ))}
                      </ul>
                    )}
                  </CardContent>
                </Card>

                <Card>
                  <CardHeader>
                    <CardTitle>Practice next</CardTitle>
                  </CardHeader>
                  <CardContent className="flex flex-col gap-2 text-sm text-text-secondary">
                    {drills.length === 0 ? (
                      <p>Complete a report to get a practice recommendation.</p>
                    ) : (
                      drills.map((drill) => (
                        <Link
                          key={drill.displayName}
                          href={practiceHref}
                          className="flex items-center justify-between gap-2 rounded-[var(--radius-control)] border border-border px-3 py-2 hover:border-border-strong hover:bg-primary-subtle hover:text-primary"
                        >
                          <span className="flex flex-col">
                            <span>New interview</span>
                            <span className="text-xs text-text-muted">Focus: {drill.displayName}</span>
                          </span>
                          <span className="text-xs text-text-muted">{drill.score.toFixed(1)}</span>
                        </Link>
                      ))
                    )}
                  </CardContent>
                </Card>
              </div>

              <Card>
                <CardHeader>
                  <CardTitle>Recent reports</CardTitle>
                </CardHeader>
                <CardContent>
                  <ul className="flex flex-col">
                    {[...selected.reports].reverse().map((report) => (
                      <li key={report.id} className="border-t border-border py-2 first:border-t-0 first:pt-0">
                        <Link
                          href={`/interviews/${report.interviewId}`}
                          className="flex min-h-11 items-center justify-between gap-2 text-sm hover:text-primary"
                        >
                          <span className="text-text-secondary">
                            {formatManilaDate(report.createdAt)} · level{" "}
                            {report.report?.assessedLevel ?? "—"}
                          </span>
                          <span className="flex items-center gap-3">
                            <span className="font-medium text-text-primary tabular-nums">
                              {report.report?.overall.toFixed(1)}
                            </span>
                            <span className="text-primary">View report</span>
                          </span>
                        </Link>
                      </li>
                    ))}
                  </ul>
                </CardContent>
              </Card>
            </section>
          )}
        </div>
      )}
    </div>
  );
}



