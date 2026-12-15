import { ArrowDownRight, ArrowUpRight, ChartNoAxesCombined, ChevronDown, Target } from "lucide-react";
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
import { scoreBand } from "@/lib/interviews/score-band";
import type { InterviewDetail, InterviewHistoryItem, InterviewReportView } from "@/lib/interviews/types";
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

function proficiency(score: number | null): string {
  if (score === null) return "Not assessed";
  if (score >= 8) return "Advanced";
  if (score >= 6.5) return "Proficient";
  if (score >= 5) return "Developing";

  return "Needs practice";
}

type ProfileProgress = {
  key: string;
  displayName: string;
  reports: InterviewReportView[];
  rubrics: Record<string, string>;
  targetLevels: Record<string, string>;
  scores: number[];
  dimensions: { displayName: string; score: number; latestInterviewId: string | null }[];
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

type ProfileCompetency = {
  key: string;
  displayName: string;
  skills: { key: string; displayName: string; category: string }[];
};

type ProfileCompetencies = { competencies: ProfileCompetency[] };

type CatalogueSkill = {
  key: string;
  displayName: string;
  category: string;
  covered: number;
  evidence: number;
  score: number | null;
  latestInterviewId: string | null;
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
      rubrics: {},
      targetLevels: {},
      scores: [],
      dimensions: [],
      gaps: [],
      skills: [],
    };
    group.reports.push(report);
    group.targetLevels[report.interviewId] = interview.targetLevel;
    const rubric = details.get(report.interviewId)?.rubricVersion;
    if (rubric !== undefined) group.rubrics[report.interviewId] = rubric;
    groups.set(interview.careerProfileKey, group);
  }

  for (const group of groups.values()) {
    group.reports.sort((a, b) => Date.parse(a.createdAt) - Date.parse(b.createdAt));
    group.scores = group.reports
      .map((report) => report.report?.overall)
      .filter((score): score is number => typeof score === "number");

    const dimensionScores = new Map<string, number[]>();
    const dimensionReport = new Map<string, string>();
    const gapCounts = new Map<string, number>();

    for (const report of group.reports) {
      for (const dimension of report.report?.dimensions ?? []) {
        if (!dimension.assessed || dimension.score === null) continue;
        dimensionScores.set(dimension.displayName, [
          ...(dimensionScores.get(dimension.displayName) ?? []),
          dimension.score,
        ]);
        dimensionReport.set(dimension.displayName, report.interviewId);
      }
      for (const weakness of report.report?.weaknesses ?? []) {
        gapCounts.set(weakness, (gapCounts.get(weakness) ?? 0) + 1);
      }
    }

    group.dimensions = [...dimensionScores.entries()]
      .map(([displayName, scores]) => ({
        displayName,
        score: average(scores) ?? 0,
        latestInterviewId: dimensionReport.get(displayName) ?? null,
      }))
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
  // Every published profile gets a pill, so a profile without a report still shows its catalogue.
  const published = await serverApiJson<{ key: string; displayName: string }[]>(
    "/api/v1/career-profiles",
  ).catch(() => []);
  for (const profile of published) {
    if (!profiles.some((group) => group.key === profile.key)) {
      profiles.push({
        key: profile.key,
        displayName: profile.displayName,
        reports: [],
        rubrics: {},
        targetLevels: {},
        scores: [],
        dimensions: [],
        gaps: [],
        skills: [],
      });
    }
  }

  const requested = (await props?.searchParams)?.profile;
  const requestedKey = typeof requested === "string" ? requested : null;
  const selected =
    profiles.find((profile) => profile.key === requestedKey) ?? profiles[0] ?? null;
  const profileCompetencies = selected
    ? await serverApiJson<ProfileCompetencies>(
        `/api/v1/career-profiles/${encodeURIComponent(selected.key)}/competencies`,
      ).catch(() => null)
    : null;
  const coverageByCompetency = new Map(
    (selected?.skills ?? []).map((skill) => [skill.key, skill]),
  );
  const catalogue = new Map<string, CatalogueSkill>();
  for (const competency of profileCompetencies?.competencies ?? []) {
    const coverage = coverageByCompetency.get(competency.key);
    for (const skill of competency.skills) {
      const entry = catalogue.get(skill.key) ?? {
        key: skill.key,
        displayName: skill.displayName,
        category: skill.category,
        covered: 0,
        evidence: 0,
        score: null,
        latestInterviewId: null,
      };
      if (coverage) {
        entry.covered = Math.max(entry.covered, coverage.covered);
        entry.evidence = Math.max(entry.evidence, coverage.evidence);
        if (coverage.score !== null && (entry.score === null || coverage.score > entry.score)) {
          entry.score = coverage.score;
        }
        entry.latestInterviewId ??= coverage.latestInterviewId;
      }
      catalogue.set(skill.key, entry);
    }
  }
  const catalogueSkills = [...catalogue.values()].sort((left, right) =>
    left.displayName.localeCompare(right.displayName),
  );
  const evidencedSkills = catalogueSkills.filter((skill) => skill.evidence > 0).length;
  const score = selected ? average(selected.scores) : null;
  const latest = selected && selected.scores.length > 0 ? selected.scores.at(-1)! : null;
  const prior = selected && selected.scores.length > 1 ? selected.scores.at(-2)! : null;
  // The delta must reproduce from the one-decimal scores printed beside it.
  const delta =
    latest === null || prior === null
      ? null
      : Number(latest.toFixed(1)) - Number(prior.toFixed(1));
  const strengths = selected?.dimensions.filter((dimension) => dimension.score >= 8) ?? [];
  const drills = selected?.dimensions.slice(0, 2) ?? [];
  const latestDetail = selected?.reports.length
    ? details.get(selected.reports.at(-1)!.interviewId)
    : undefined;
  // The setup takes the profile and level; a single dimension cannot be carried, so the link says so.
  const practiceQuery = selected ? new URLSearchParams({ profile: selected.key }) : null;
  if (practiceQuery && latestDetail) {
    practiceQuery.set("level", latestDetail.targetLevel);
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
                    {selected.reports.length === 0
                      ? "No completed reports for this profile yet."
                      : `Based on ${selected.reports.length} ${
                          selected.reports.length === 1 ? "completed report" : "completed reports"
                        }.`}
                    {/* One profile at a time keeps unlike Career Profiles apart. */}
                  </p>
                </div>
                {selected.reports.length > 0 && (
                  <Link
                    href={`/interviews?careerProfileKey=${encodeURIComponent(selected.key)}`}
                    className="tap-link inline-flex min-h-11 items-center text-sm font-medium text-primary hover:underline"
                  >
                    View sessions
                  </Link>
                )}
              </div>

              {selected.reports.length === 0 ? (
                <EmptyState
                  icon={ChartNoAxesCombined}
                  title={`No ${selected.displayName} reports yet`}
                  description="Finish an interview in this Career Profile to see its score trend, dimension breakdown and recurring gaps."
                  action={
                    <LinkButton href={practiceHref}>
                      {/^[aeiou]/i.test(selected.displayName)
                        ? `Start an ${selected.displayName} interview`
                        : `Start a ${selected.displayName} interview`}
                    </LinkButton>
                  }
                />
              ) : (
                <>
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
                    {score !== null && (
                      <p className="text-sm text-text-secondary">{scoreBand(score).label}</p>
                    )}
                    {selected.reports.length > 0 && (
                      <Link
                        href={`/interviews/${selected.reports.at(-1)!.interviewId}`}
                        className="tap-link inline-flex min-h-11 items-center text-sm font-medium text-primary hover:underline"
                      >
                        View latest report
                      </Link>
                    )}
                    {latest !== null && (
                      <p className="text-sm text-text-secondary">
                        {delta === null ? (
                          "First data point in this profile."
                        ) : (
                          <span className="inline-flex items-center gap-1">
                            {delta >= 0 ? (
                              <ArrowUpRight aria-hidden className="size-4 text-success" />
                            ) : (
                              <ArrowDownRight aria-hidden className="size-4 text-warning" />
                            )}
                            {`${delta >= 0 ? "+" : ""}${delta.toFixed(1)} from the previous report (${prior!.toFixed(1)} → ${latest.toFixed(1)})`}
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
                    {technicalDimensions.length === 0 ? (
                      <p className="text-sm text-text-secondary">
                        No dimension scores yet. Finish an interview in this Career Profile and
                        each rubric dimension is averaged here.
                      </p>
                    ) : (
                      <>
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
                      </>
                    )}
                    {languageDimensions.length > 0 && (
                      <div className="mt-2 flex flex-col gap-2 border-t border-border pt-3">
                        <p className="text-xs font-medium tracking-[0.12em] text-text-muted uppercase">
                          Language &amp; delivery
                        </p>
                        {languageDimensions.map((dimension) => (
                          <div key={dimension.displayName} className="flex flex-col gap-1">
                            <div className="flex items-baseline justify-between text-sm">
                              <span className="text-text-secondary">{dimension.displayName}</span>
                              <span className="font-medium text-text-primary">
                                {dimension.score.toFixed(1)}
                              </span>
                            </div>
                            <ScoreBar value={dimension.score} className="h-1" />
                          </div>
                        ))}
                      </div>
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
                        <div
                          key={drill.displayName}
                          className="flex flex-wrap items-center justify-between gap-x-2 gap-y-1 rounded-[var(--radius-control)] border border-border-control px-3 py-2"
                        >
                          <span className="flex min-w-0 flex-col">
                            <span className="font-medium text-text-primary">{drill.displayName}</span>
                            <span className="text-xs text-text-muted">
                              Last score {drill.score.toFixed(1)} out of 10
                            </span>
                          </span>
                          <span className="flex shrink-0 items-center gap-3">
                            {drill.latestInterviewId && (
                              <Link
                                href={`/interviews/${drill.latestInterviewId}#report-dimensions`}
                                className="tap-link inline-flex min-h-11 items-center text-xs font-medium text-primary hover:underline"
                              >
                                See evidence
                              </Link>
                            )}
                            <Link
                              href={practiceHref}
                              className="tap-link inline-flex min-h-11 items-center text-xs font-medium text-primary hover:underline"
                            >
                              New interview
                            </Link>
                          </span>
                        </div>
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
                  {selected.reports.length === 0 ? (
                    <p className="text-sm text-text-secondary">
                      Finish an interview in this Career Profile to see its reports here.
                    </p>
                  ) : (
                    <ul className="flex flex-col">
                      {[...selected.reports].reverse().map((report) => (
                      <li key={report.id} className="border-t border-border py-2 first:border-t-0 first:pt-0">
                        <Link
                          href={`/interviews/${report.interviewId}`}
                          className="flex min-h-11 items-center justify-between gap-2 text-sm hover:text-primary"
                        >
                          <span className="text-text-secondary">
                            {formatManilaDate(report.createdAt)} ·{" "}
                            {levelLabel(selected.targetLevels[report.interviewId])}
                            {selected.rubrics[report.interviewId] &&
                              ` · rubric ${selected.rubrics[report.interviewId]}`}
                          </span>
                          <span className="flex items-center gap-3">
                            <span className="font-medium text-text-primary tabular-nums">
                              {report.report?.overall.toFixed(1)}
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
                <details className="group">
                  <summary className="flex min-h-11 cursor-pointer list-none items-start justify-between gap-3 rounded-[var(--radius-control)] px-(--card-spacing) outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]">
                    <span className="flex flex-col gap-1">
                      <span className="font-heading text-base leading-snug font-semibold text-text-primary">
                        Skill catalogue
                      </span>
                      <span className="text-xs text-text-muted">
                        {catalogueSkills.length === 0
                          ? "The skill catalogue for this profile is not available right now."
                          : `${evidencedSkills} of ${catalogueSkills.length} skills evidenced in sessions. Open to see every skill in this Career Profile.`}
                      </span>
                    </span>
                    <ChevronDown
                      aria-hidden
                      className="mt-0.5 size-4 shrink-0 text-text-muted transition-transform group-open:rotate-180"
                    />
                  </summary>
                  <CardContent className="pt-4">
                    {catalogueSkills.length > 0 && (
                      <>
                        <p className="mb-2 text-xs text-text-muted">
                          A skill is marked evidenced when a completed session graded a competency
                          that includes it; the score is that competency&apos;s graded result.
                        </p>
                        <ul className="flex flex-col">
                          {catalogueSkills.map((skill) => (
                            <li
                              key={skill.key}
                              className="flex flex-wrap items-center justify-between gap-x-3 gap-y-1 border-t border-border py-2 first:border-t-0 first:pt-0"
                            >
                              <span className="flex min-w-0 flex-col">
                                <span className="text-sm font-medium text-text-primary">
                                  {skill.displayName}
                                </span>
                                <span className="text-xs text-text-muted">{skill.category}</span>
                              </span>
                              {skill.evidence > 0 ? (
                                <span className="flex flex-wrap items-center gap-2 text-xs">
                                  <span className="rounded-[var(--radius-pill)] bg-primary-subtle px-2 py-0.5 font-medium text-primary">
                                    Evidenced in sessions
                                  </span>
                                  <span className="text-text-secondary">
                                    {skill.score === null
                                      ? "Not assessed"
                                      : `${skill.score.toFixed(1)} · ${proficiency(skill.score)}`}
                                  </span>
                                  {skill.latestInterviewId && (
                                    <Link
                                      href={`/interviews/${skill.latestInterviewId}`}
                                      aria-label={`View report for ${skill.displayName}`}
                                      className="tap-link inline-flex min-h-11 items-center font-medium text-primary hover:underline"
                                    >
                                      View report
                                    </Link>
                                  )}
                                </span>
                              ) : skill.covered > 0 ? (
                                <span className="text-xs text-text-muted">
                                  Covered, no graded evidence
                                </span>
                              ) : (
                                <span className="text-xs text-text-muted">Not yet covered</span>
                              )}
                            </li>
                          ))}
                        </ul>
                      </>
                    )}
                  </CardContent>
                </details>
              </Card>
            </section>
          )}
        </div>
      )}
    </div>
  );
}



