import {
  ArrowDownRight,
  ArrowUpRight,
  ChartNoAxesCombined,
  ChevronRight,
  Sparkles,
  Target,
} from "lucide-react";
import { headers } from "next/headers";
import Link from "next/link";
import { redirect } from "next/navigation";

import { AiAccessNotice } from "@/components/ai/ai-unavailable-notice";
import { CertificatesCard } from "@/components/certificates/certificates-card";
import { ConnectingShell } from "@/components/connecting-shell";
import { RealInterviewsCard } from "@/components/job-interviews/real-interviews-card";
import { LearningActivity } from "@/components/progress/learning-activity";
import { LearningPlanPanel } from "@/components/progress/learning-plan-panel";
import { LearningRecommendations } from "@/components/progress/learning-recommendations";
import { LevelPracticeList } from "@/components/progress/level-practice-list";
import { ReadinessCard } from "@/components/progress/readiness-card";
import { SignalPointsList } from "@/components/progress/signal-points-list";
import { SkillCatalogue } from "@/components/progress/skill-catalogue";
import { drillCompetencyNames, WeakSpot } from "@/components/progress/weak-spot";
import { RubricBandExplainer } from "@/components/rubric/rubric-band-explainer";
import { LinkButton } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { EmptyState } from "@/components/ui/empty-state";
import { PageHeader } from "@/components/ui/page-header";
import { ScoreBar } from "@/components/ui/score-bar";
import { SignalOrb } from "@/components/ui/signal-orb";
import { StatusPill } from "@/components/ui/status-pill";
import type { Bootstrap } from "@/lib/api/client";
import { aiAccessBlockers } from "@/lib/ai/key-state";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson, serverApiJsonOrNull } from "@/lib/api/server-fetch";
import { resolveCareerProfile, resolveLearningLevel } from "@/lib/career-profiles/defaults";
import { profilePresentation } from "@/lib/career-profiles/presentation";
import {
  isLearningLevel,
  type CareerProfileCompetencies,
  type CareerProfileRubricStudy,
  type LearningLevel,
} from "@/lib/career-profiles/types";
import type { CertificateListView } from "@/lib/certificates/types";
import { formatManilaDate } from "@/lib/dates";
import { scoreBand } from "@/lib/interviews/score-band";
import { targetScoreForLevel } from "@/lib/interviews/study-prompt";
import { normalizeProgressActivity } from "@/lib/progress/activity";
import { levelPractice } from "@/lib/progress/level-practice";
import type {
  CareerProfileSummary,
  LearningPlanView,
  LearningRecommendationView,
  ProgressActivityView,
  ProgressOverviewView,
  ReadinessView,
  SkillsProgressView,
} from "@/lib/progress/types";
import {
  loadSelfRatedSources,
  selfRatedCounts,
  selfRatedPractice,
  weakestSpot,
  type SelfRatedCompetency,
  type SelfRatedSources,
} from "@/lib/progress/weak-spot";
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
    searchParams?: Promise<{ profile?: string | string[]; level?: string | string[] }>;
  },
) {
  const path = (await headers()).get("x-pathname") ?? "/progress";
  const { profile: requested, level: requestedLevel } = (await props?.searchParams) ?? {};
  const requestedKey = typeof requested === "string" ? requested : null;

  let profiles: CareerProfileSummary[] = [];
  let selected: CareerProfileSummary | null = null;
  let overview: ProgressOverviewView | null = null;
  let skills: SkillsProgressView | null = null;
  let recommendations: LearningRecommendationView[] = [];
  let plan: LearningPlanView | null = null;
  let activity: ProgressActivityView | null = null;
  let codingChallenges: { careerProfileKey: string }[] = [];
  let validCompetencyKeys: string[] | null = null;
  let competencies: CareerProfileCompetencies["competencies"] = [];
  let selfRated: SelfRatedCompetency[] | null = null;
  let sources: SelfRatedSources = {
    drills: null,
    prep: null,
    coding: null,
    glossary: null,
    glossaryProgress: null,
  };
  let prepBank: unknown = null;
  let defaultProfileKey: string | null = null;
  let defaultTargetLevel: string | null = null;
  let bootstrap: Bootstrap | null = null;
  let rubric: CareerProfileRubricStudy | null = null;

  try {
    profiles = await serverApiJson<CareerProfileSummary[]>("/api/v1/career-profiles");
    if (profiles.length > 0) {
      const [developerProfile, bootstrapValue] = await Promise.all([
        serverApiJson<{ defaultTargetLevel: string | null }>("/api/v1/developer-profile").catch(
          () => null,
        ),
        serverApiJson<Bootstrap>("/api/v1/bootstrap").catch(() => null),
      ]);
      bootstrap = bootstrapValue;
      defaultProfileKey = bootstrapValue?.primaryCareerProfileKey ?? null;
      defaultTargetLevel = developerProfile?.defaultTargetLevel ?? null;
      selected = resolveCareerProfile(profiles, requestedKey, defaultProfileKey) ?? null;
      if (selected) {
        const query = `careerProfileKey=${encodeURIComponent(selected.key)}`;
        let loadedChallenges: { careerProfileKey: string }[] = [];
        let loadedCompetencies: CareerProfileCompetencies | null = null;
        [
          overview,
          skills,
          recommendations,
          plan,
          loadedChallenges,
          loadedCompetencies,
          sources,
          prepBank,
        ] = await Promise.all([
            serverApiJson<ProgressOverviewView>(`/api/v1/progress/overview?${query}`),
            serverApiJson<SkillsProgressView>(`/api/v1/progress/skills?${query}`),
            serverApiJson<LearningRecommendationView[]>(
              `/api/v1/learning-recommendations?${query}`,
            ),
            serverApiJson<LearningPlanView>(`/api/v1/learning-plan?${query}`).catch(() => null),
            serverApiJson<{ careerProfileKey: string }[]>("/api/v1/coding-challenges").catch(
              () => [],
            ),
            serverApiJsonOrNull<CareerProfileCompetencies>(
              `/api/v1/career-profiles/${encodeURIComponent(selected.key)}/competencies`,
            ),
            loadSelfRatedSources(serverApiJson),
            serverApiJson<unknown>(
              `/api/v1/interview-prep/${encodeURIComponent(selected.key)}`,
            ).catch(() => null),
          ]);
        codingChallenges = Array.isArray(loadedChallenges) ? loadedChallenges : [];
        competencies = loadedCompetencies?.competencies ?? [];
        selfRated = selfRatedPractice(selected.key, sources);
        validCompetencyKeys = loadedCompetencies
          ? loadedCompetencies.competencies.map((competency) => competency.key)
          : null;
        if (overview) {
          rubric = await serverApiJson<CareerProfileRubricStudy>(
            `/api/v1/career-profiles/${encodeURIComponent(selected.key)}/rubric?version=${overview.profileVersionNumber}`,
          ).catch(() => null);
        }
        if (overview && skills) {
          activity = normalizeProgressActivity(
            await serverApiJsonOrNull<unknown>("/api/v1/progress/activity"),
          );
        }
      }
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
          description="See how you are doing in each Career Profile, with practice scores, gaps and next steps."
          actions={
            <LinkButton href="/answers" variant="outline">
              My Answers
            </LinkButton>
          }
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
          description="See how you are doing in each Career Profile, with practice scores, gaps and next steps."
          actions={
            <LinkButton href="/answers" variant="outline">
              My Answers
            </LinkButton>
          }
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
  const aiAccess = bootstrap?.aiAccess;
  const aiConsentState = bootstrap?.aiConsentState ?? "current";
  const aiBlocked = aiAccess ? !aiAccess.aiAvailable : false;
  const blockers = aiAccess
    ? aiAccessBlockers(aiAccess, aiConsentState)
    : { needsKey: false, needsConsent: false };
  const unlockHref = blockers.needsKey ? "/settings#gemini-key" : "/settings#privacy";
  const unlockLabel = blockers.needsKey ? "Add Gemini API key" : "Review AI consent";
  const aiUnlockAction =
    blockers.needsKey && blockers.needsConsent
      ? "you add a Gemini API key and review AI consent"
      : blockers.needsKey
        ? "you add a Gemini API key"
        : "you review AI consent";
  const dimensions = [...overview.dimensions].sort(
    (left, right) => left.score - right.score || left.key.localeCompare(right.key),
  );
  const showRubric = rubric !== null && rubric.rubricVersion === overview.latest?.rubricVersion;
  const practiceQuery = new URLSearchParams({ profile: selected.key });
  const latestLevel =
    overview.latest?.targetLevel ?? overview.recentReports[0]?.targetLevel ?? null;
  const planLevel: LearningLevel = isLearningLevel(latestLevel)
    ? latestLevel
    : resolveLearningLevel(null, defaultTargetLevel);
  const readinessLevel = isLearningLevel(requestedLevel) ? requestedLevel : planLevel;
  // Null when the request fails or the feature is off; the page then has no readiness card.
  const readiness = await serverApiJson<ReadinessView>(
    `/api/v1/progress/readiness?careerProfileKey=${encodeURIComponent(selected.key)}&targetLevel=${readinessLevel}`,
  ).catch(() => null);
  // Null when the request fails; the page then has no certificate card.
  const certificates = await serverApiJson<CertificateListView>(
    `/api/v1/certificates?careerProfileKey=${encodeURIComponent(selected.key)}`,
  ).catch(() => null);
  // Keyed by profile, so an open name form never moves to another track.
  const certificatesCard = certificates && (
    <CertificatesCard key={selected.key} view={certificates} profileName={selected.displayName} />
  );
  // Null when an input failed; the card and header then keep their plain self-rated content.
  const levelRows = levelPractice(
    selected.key,
    planLevel,
    validCompetencyKeys ? competencies : null,
    sources,
    prepBank,
  );
  const selectedPresentation = profilePresentation(selected.key);
  const SelectedProfileIcon = selectedPresentation.icon;
  const canCodeLab =
    Array.isArray(codingChallenges) &&
    codingChallenges.some((challenge) => challenge?.careerProfileKey === selected.key);
  if (latestLevel) practiceQuery.set("level", latestLevel);
  const practiceHref = `/interviews/new?${practiceQuery.toString()}`;
  const displayedChange =
    overview.latest && overview.previous
      ? Number(overview.latest.overall.toFixed(1)) - Number(overview.previous.overall.toFixed(1))
      : null;
  const latestHref = overview.latest
    ? `/interviews/${overview.latest.interviewId}`
    : overview.recentReports[0]
      ? `/interviews/${overview.recentReports[0].interviewId}`
      : null;
  const latestTarget = overview.latest ? targetScoreForLevel(overview.latest.targetLevel) : null;
  const latestGap =
    overview.latest && latestTarget !== null
      ? Number(overview.latest.overall.toFixed(1)) - latestTarget
      : null;

  // Names come from the published profile, else from the drill catalogue.
  const competencyNames = new Map([
    ...drillCompetencyNames(selected.key),
    ...competencies.map((competency) => [competency.key, competency.displayName] as const),
  ]);
  const nameOf = (key: string) => competencyNames.get(key) ?? key;
  const weakSpot = weakestSpot(selfRated);
  const notPractised = [...competencyNames].filter(
    ([key]) => !selfRated?.some((item) => item.competencyKey === key),
  );

  // The learner's own Career Profiles lead; the rest wait behind "Other profiles".
  const learnerKeys = new Set(bootstrap?.selectedCareerProfileKeys ?? []);
  const orderedProfiles =
    defaultProfileKey === null
      ? profiles
      : [...profiles].sort(
          (left, right) =>
            Number(right.key === defaultProfileKey) - Number(left.key === defaultProfileKey),
        );
  const myProfiles =
    learnerKeys.size === 0
      ? orderedProfiles
      : orderedProfiles.filter(
          (profile) =>
            learnerKeys.has(profile.key) ||
            profile.key === defaultProfileKey ||
            profile.key === selected.key,
        );
  const otherProfiles = orderedProfiles.filter((profile) => !myProfiles.includes(profile));
  const profileChip = (profile: CareerProfileSummary) => {
    const current = profile.key === selected.key;
    const presentation = profilePresentation(profile.key);
    const Icon = presentation.icon;

    return (
      <Link
        key={profile.key}
        href={`/progress?profile=${encodeURIComponent(profile.key)}`}
        aria-current={current ? "page" : undefined}
        data-profile-accent={presentation.accent}
        className={cn(
          "inline-flex min-h-11 h-full items-center justify-start gap-1.5 rounded-full border px-3.5 py-2 text-left text-sm leading-snug transition-colors sm:whitespace-nowrap",
          current
            ? "border-primary bg-primary-subtle font-medium text-primary shadow-[inset_0_0_0_1px_var(--color-primary)]"
            : "border-border bg-surface text-text-secondary hover:border-border-strong hover:text-text-primary",
        )}
      >
        <Icon aria-hidden className="size-3.5 shrink-0" />
        {profile.displayName}
      </Link>
    );
  };

  return (
    <div className="flex flex-col gap-6 lg:gap-7">
      <PageHeader
        title="Progress & Insights"
        description="See how you are doing in each Career Profile, with practice scores, gaps and next steps."
        actions={
          <>
            <LinkButton href="/answers" variant="outline">
              My Answers
            </LinkButton>
            {hasReports &&
              (aiBlocked ? (
                <LinkButton href={unlockHref} variant="outline">
                  <Sparkles aria-hidden className="size-4" />
                  {unlockLabel}
                </LinkButton>
              ) : (
                <LinkButton
                  href={practiceHref}
                  variant={
                    levelRows || weakSpot || (plan && plan.items.length > 0) ? "outline" : "default"
                  }
                >
                  <Sparkles aria-hidden className="size-4" />
                  {levelRows ? "Start an interview" : "Practice next"}
                </LinkButton>
              ))}
          </>
        }
      />

      <div className="flex flex-col gap-6">
        <nav aria-label="Career Profile" className="flex flex-col gap-2">
          <div className="grid grid-cols-2 gap-2 sm:flex sm:flex-wrap">
            {myProfiles.map((profile) => profileChip(profile))}
          </div>
          {otherProfiles.length > 0 && (
            <details className="group/other">
              <summary className="tap-link inline-flex min-h-11 cursor-pointer list-none items-center gap-1.5 rounded-field text-sm font-medium text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background">
                <ChevronRight
                  aria-hidden
                  className="size-4 shrink-0 transition-transform group-open/other:rotate-90"
                />
                {`Other profiles (${otherProfiles.length})`}
              </summary>
              <div className="grid grid-cols-2 gap-2 pt-2 sm:flex sm:flex-wrap">
                {otherProfiles.map((profile) => profileChip(profile))}
              </div>
            </details>
          )}
        </nav>
        {defaultProfileKey && selected.key !== defaultProfileKey && (
          <p className="max-w-prose text-sm text-text-muted">
            Viewing a track.{" "}
            <Link
              href={`/progress?profile=${encodeURIComponent(defaultProfileKey)}`}
              className="tap-link inline-flex min-h-11 items-center font-medium text-primary hover:underline"
            >
              Back to your default profile
            </Link>
          </p>
        )}

        {selfRated && (
          <section aria-label="Self-rated practice">
            {levelRows ? (
              <LevelPracticeList level={planLevel} rows={levelRows} primary />
            ) : (
              <Card>
                <CardHeader>
                  <CardTitle>Self-rated practice</CardTitle>
                  <p className="max-w-prose text-sm text-text-muted">
                    From your ratings and code runs. They are not an assessment and do not change
                    mastery or scores.
                  </p>
                </CardHeader>
                <CardContent className="flex flex-col gap-4">
                  {weakSpot && (
                    <WeakSpot
                      profileKey={selected.key}
                      name={nameOf(weakSpot.competencyKey)}
                      spot={weakSpot}
                      primary
                    />
                  )}
                  {selfRated.length === 0 ? (
                    <p className="text-sm text-text-secondary">Nothing rated in this profile yet.</p>
                  ) : (
                    <ul className="flex flex-col gap-2">
                      {selfRated.map((item) => (
                        <li
                          key={item.competencyKey}
                          className="flex flex-wrap justify-between gap-x-3 border-t border-border pt-2 text-sm"
                        >
                          <span className="font-medium text-text-primary">
                            {nameOf(item.competencyKey)}
                          </span>
                          <span className="text-text-secondary">
                            {selfRatedCounts(item.practised, item.needsPractice)}
                          </span>
                        </li>
                      ))}
                    </ul>
                  )}
                  {notPractised.length > 0 && (
                    <details className="group/unpractised">
                      <summary className="inline-flex min-h-11 cursor-pointer list-none items-center gap-1.5 rounded-field text-sm font-medium text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]">
                        <ChevronRight
                          aria-hidden
                          className="size-4 shrink-0 transition-transform group-open/unpractised:rotate-90"
                        />
                        {`Not practiced yet (${notPractised.length})`}
                      </summary>
                      <ul className="flex flex-col gap-1 text-sm text-text-secondary">
                        {notPractised.map(([key, name]) => (
                          <li key={key}>{name}</li>
                        ))}
                      </ul>
                    </details>
                  )}
                </CardContent>
              </Card>
            )}
          </section>
        )}

        {aiBlocked && aiAccess && (
          <section aria-label="AI access status">
            <AiAccessNotice
              aiAccess={aiAccess}
              aiConsentState={aiConsentState}
              feature="progress"
              compact
            />
          </section>
        )}

        <RealInterviewsCard
          profiles={profiles.filter((profile) => learnerKeys.size === 0 || learnerKeys.has(profile.key))}
          defaultProfileKey={defaultProfileKey ?? undefined}
        />

        {readiness && (
          <section aria-label="Interview readiness">
            <ReadinessCard view={readiness} level={readinessLevel} />
          </section>
        )}
        {certificatesCard}

        {plan && (
          <section aria-label="Learning plan">
            <Card>
              <CardHeader>
                <CardTitle>Learning plan</CardTitle>
                <p className="max-w-prose text-sm text-text-muted">
                  Your saved priorities and review schedule for {selected.displayName}. Mastery is
                  a practice-evidence score from 0 to 100; interview scores below are out of 10.
                </p>
              </CardHeader>
              <CardContent>
                <LearningPlanPanel
                  key={selected.key}
                  careerProfileKey={selected.key}
                  level={planLevel}
                  plan={plan}
                  showDrillsLink={hasReports}
                  demotePrimary={levelRows !== null || weakSpot !== null}
                />
              </CardContent>
            </Card>
          </section>
        )}

        <section className="flex flex-col gap-5">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div className="flex min-w-0 items-center gap-3">
              <span
                data-profile-accent={selectedPresentation.accent}
                className="profile-icon grid size-10 shrink-0 place-items-center rounded-tile"
              >
                <SelectedProfileIcon aria-hidden className="size-5" />
              </span>
              <div>
                <h2 className="font-heading text-2xl font-semibold tracking-[-0.035em] text-text-primary">
                  {selected.displayName}
                </h2>
                {hasReports && (
                  <p className="mt-0.5 text-sm text-text-secondary">
                    {`Based on ${overview.completedReportCount} ${
                      overview.completedReportCount === 1 ? "completed report" : "completed reports"
                    } in this Career Profile.`}
                  </p>
                )}
              </div>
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
              description={
                aiBlocked
                  ? `AI interviews and report scoring unlock once ${aiUnlockAction}. Interview drills, Study workspaces and ${
                      canCodeLab ? "Coding Lab stay" : "Career Profiles stay"
                    } available while AI features are off.`
                  : "Finish an interview in this Career Profile to see its score trend, dimension breakdown and recurring gaps. Your skill catalogue and recommendations stay available below."
              }
              action={
                aiBlocked ? (
                  <>
                    <LinkButton
                      href={`/drills?profile=${encodeURIComponent(selected.key)}`}
                      variant="outline"
                    >
                      Open Interview Drills
                    </LinkButton>
                    <LinkButton href="/study" variant="outline">
                      Open Study
                    </LinkButton>
                    {canCodeLab ? (
                      <LinkButton href="/coding" variant="outline">
                        Open Coding Lab
                      </LinkButton>
                    ) : (
                      <LinkButton
                        href={`/career-profiles?profile=${encodeURIComponent(selected.key)}&level=${planLevel}`}
                        variant="outline"
                      >
                        Explore Career Profile
                      </LinkButton>
                    )}
                  </>
                ) : (
                  <LinkButton href={practiceHref} variant={levelRows ? "outline" : "default"}>
                    {startInterviewLabel(selected.displayName)}
                  </LinkButton>
                )
              }
              className="py-8 sm:py-10"
            />
          ) : (
            <>
              <div className="grid gap-4 xl:grid-cols-[minmax(0,0.9fr)_minmax(0,1.25fr)] xl:gap-5">
                {overview.latest ? (
                  <div className="stage-panel flex flex-col gap-3.5 self-start p-5 sm:p-6">
                    <div className="flex items-start justify-between gap-3">
                      <div className="flex flex-col gap-2">
                        <p className="text-xs font-semibold tracking-[0.14em] text-stage-muted uppercase">
                          Latest comparable score
                        </p>
                        <p className="metric flex items-baseline gap-1.5 leading-none text-stage-mint">
                          <span className="text-6xl font-semibold tracking-[-0.045em]">
                            {overview.latest.overall.toFixed(1)}
                          </span>
                          <span className="text-base font-normal text-stage-muted">
                            / 10
                          </span>
                        </p>
                        <p className="text-sm font-medium text-stage-faint">
                          {scoreBand(overview.latest.overall).label}
                        </p>
                        {latestTarget !== null && latestGap !== null && (
                          <p data-target-gap className="text-sm text-stage-soft">
                            {`${levelLabel(overview.latest.targetLevel)} target ${latestTarget.toFixed(1)} · ${
                              Math.abs(latestGap) < 0.05
                                ? "on target"
                                : `${Math.abs(latestGap).toFixed(1)} ${latestGap > 0 ? "above" : "below"} target`
                            }`}
                          </p>
                        )}
                      </div>
                      <SignalOrb live={false} className="hidden w-20 shrink-0 sm:block" />
                    </div>

                    <Link
                      href={latestHref ?? `/interviews/${overview.latest.interviewId}`}
                      className="tap-link inline-flex min-h-11 w-fit items-center gap-1 text-sm font-medium text-stage-mint underline-offset-4 hover:underline focus-visible:rounded focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-stage-mint-strong"
                    >
                      View latest report
                    </Link>

                    {overview.delta !== null &&
                    overview.previous !== null &&
                    displayedChange !== null ? (
                      <p className="text-sm text-stage-soft">
                        <span className="inline-flex items-center gap-1">
                          {displayedChange >= 0 ? (
                            <ArrowUpRight aria-hidden className="size-4 text-stage-mint" />
                          ) : (
                            <ArrowDownRight aria-hidden className="size-4 text-stage-warning" />
                          )}
                          {`${displayedChange >= 0 ? "+" : ""}${displayedChange.toFixed(1)} from the previous report (${overview.previous.overall.toFixed(1)}\u00a0→\u00a0${overview.latest.overall.toFixed(1)})`}
                        </span>
                      </p>
                    ) : (
                      <p className="text-sm text-stage-soft">
                        First comparable data point. A trend appears once two comparable reports
                        exist.
                      </p>
                    )}

                    <div className="flex flex-col gap-3 rounded-tile border border-white/10 bg-white/[0.04] p-4">
                      <p className="text-xs font-semibold tracking-[0.12em] text-stage-muted uppercase">
                        {overview.previous ? "Comparable scores" : "Score position"}
                      </p>
                      {overview.previous && (
                        <div className="flex flex-col gap-1.5">
                          <div className="flex items-baseline justify-between gap-2 text-xs text-stage-secondary">
                            <span>Previous</span>
                            <span className="metric font-semibold text-stage-soft">
                              {overview.previous.overall.toFixed(1)}
                            </span>
                          </div>
                          <div aria-hidden className="h-1.5 overflow-hidden rounded-full bg-white/10">
                            <div
                              className="h-full rounded-full bg-white/35"
                              style={{
                                width: `${Math.max(0, Math.min(100, overview.previous.overall * 10))}%`,
                              }}
                            />
                          </div>
                        </div>
                      )}
                      <div className="flex flex-col gap-1.5">
                        <div className="flex items-baseline justify-between gap-2 text-xs text-stage-secondary">
                          <span>Latest</span>
                          <span className="metric font-semibold text-stage-mint">
                            {overview.latest.overall.toFixed(1)}
                          </span>
                        </div>
                        <div aria-hidden className="h-1.5 overflow-hidden rounded-full bg-white/10">
                          <div
                            className="h-full rounded-full bg-stage-mint-strong"
                            style={{
                              width: `${Math.max(0, Math.min(100, overview.latest.overall * 10))}%`,
                            }}
                          />
                        </div>
                      </div>
                      {!overview.previous && (
                        <p className="max-w-prose text-sm leading-relaxed text-stage-muted">
                          A second comparable report adds movement here.
                        </p>
                      )}
                    </div>

                    <div className="flex max-w-prose flex-col gap-1.5 border-t border-white/10 pt-3.5 text-sm leading-relaxed text-stage-muted">
                      <p>
                        Latest report: {formatManilaDate(overview.latest.endedAt)} ·{" "}
                        {levelLabel(overview.latest.targetLevel)} · rubric{" "}
                        {overview.latest.rubricVersion}
                      </p>
                      <p>
                        Only comparable interviews (same profile, target level and rubric version)
                        are trended.
                      </p>
                      <p>A score is evidence for practice, not a hiring prediction.</p>
                    </div>
                  </div>
                ) : (
                  <Card className="self-start">
                    <CardHeader>
                      <CardTitle>Comparable trend</CardTitle>
                    </CardHeader>
                    <CardContent className="flex flex-col gap-2">
                      <p className="text-sm text-text-secondary">
                        No comparable interview reports yet.
                      </p>
                      <p className="max-w-prose text-sm text-text-muted">
                        Only comparable interviews (same profile, target level and rubric version)
                        are trended.
                      </p>
                    </CardContent>
                  </Card>
                )}

                <Card>
                  <CardHeader>
                    <CardTitle>Dimension breakdown</CardTitle>
                    <p className="max-w-prose text-sm text-text-muted">
                      Weakest first, averaged across comparable reports.
                    </p>
                  </CardHeader>
                  <CardContent className="flex flex-col gap-4">
                    {dimensions.length === 0 ? (
                      <p className="text-sm text-text-secondary">
                        No dimension scores yet. Finish an interview in this Career Profile and
                        each rubric dimension is averaged here.
                      </p>
                    ) : (
                      <>
                        {dimensions.map((dimension) => (
                          <div key={dimension.key} className="flex flex-col gap-1.5">
                            <div className="flex items-baseline justify-between gap-2 text-sm">
                              <span className="font-medium text-text-primary">
                                {dimension.displayName}
                              </span>
                              <span className="metric text-base font-semibold text-text-primary tabular-nums">
                                {dimension.score.toFixed(1)}
                              </span>
                            </div>
                            <ScoreBar value={dimension.score} />
                            <div className="flex flex-wrap items-center gap-x-3 gap-y-1 [&_details[open]]:basis-full">
                              <RubricBandExplainer
                                rubric={showRubric ? rubric : null}
                                dimensionKey={dimension.key}
                                displayName={dimension.displayName}
                                score={dimension.score}
                              />
                              <span className="text-xs text-text-muted">
                                Assessed in {dimension.assessedCount}{" "}
                                {dimension.assessedCount === 1 ? "report" : "reports"}
                              </span>
                              <Link
                                href={`/interviews/${dimension.latestInterviewId}#report-dimensions`}
                                className="tap-link inline-flex min-h-11 items-center text-xs font-medium text-primary hover:underline"
                              >
                                See evidence
                              </Link>
                            </div>
                          </div>
                        ))}
                        <div className="flex justify-between border-t border-border pt-1 text-xs text-text-muted">
                          <span>0</span>
                          <span>5</span>
                          <span>10</span>
                        </div>
                      </>
                    )}
                  </CardContent>
                </Card>
              </div>

              <div className="grid items-start gap-4 xl:grid-cols-2 xl:gap-5">
                <Card>
                  <CardHeader>
                    <CardTitle className="flex items-center gap-2">
                      <span className="grid size-7 place-items-center rounded-field bg-warning/10 text-warning">
                        <Target aria-hidden className="size-4" />
                      </span>
                      Recurring gaps to practice
                    </CardTitle>
                  </CardHeader>
                  <CardContent>
                    {overview.recurringGaps.length === 0 ? (
                      <p className="text-sm leading-relaxed text-text-secondary">
                        No recurring gaps across these reports yet.
                      </p>
                    ) : (
                      <ul className="flex flex-col gap-1.5">
                        {overview.recurringGaps.map((gap) => (
                          <li key={gap.label} className="flex gap-2.5 border-t border-border py-2 text-sm text-text-secondary first:border-t-0 first:pt-0">
                            <span
                              aria-hidden
                              className="mt-2 size-1.5 shrink-0 rounded-full bg-warning"
                            />
                            <span className="min-w-0 flex-1 leading-relaxed">
                              {gap.label}
                              {gap.count > 1 && (
                                <span className="ml-1 text-text-muted">
                                  (reported {gap.count} times)
                                </span>
                              )}{" "}
                              <Link
                                href={`/interviews/${gap.latestInterviewId}`}
                                className="tap-link text-xs font-medium text-primary hover:underline"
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
                      <p className="text-sm leading-relaxed text-text-secondary">
                        Finish an interview in this Career Profile to see its reports here.
                      </p>
                    ) : (
                      <ul className="flex flex-col">
                        {overview.recentReports.map((report) => (
                          <li
                            key={report.interviewId}
                            className="border-t border-border py-1.5 first:border-t-0 first:pt-0"
                          >
                            <Link
                              href={`/interviews/${report.interviewId}`}
                              className="flex min-h-11 flex-wrap items-center justify-between gap-2 rounded-field px-2 text-sm hover:bg-primary-subtle/60 hover:text-primary"
                            >
                              <span className="text-text-secondary">
                                {formatManilaDate(report.endedAt)} ·{" "}
                                {levelLabel(report.targetLevel)} · rubric {report.rubricVersion}
                                {report.mode === "learning" && " · Learning Mode"}
                                {report.format === "design_round" && " · Design round"}
                              </span>
                              <span className="flex flex-wrap items-center gap-2">
                                <StatusPill tone={report.comparable ? "primary" : "neutral"}>
                                  {report.comparable ? "Comparable" : "Not comparable"}
                                </StatusPill>
                                <span className="metric font-semibold text-text-primary tabular-nums">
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
              </div>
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
                hasCompletedReports={hasReports}
                validCompetencyKeys={validCompetencyKeys}
              />
            </CardContent>
          </Card>

          <SkillCatalogue key={selected.key} careerProfileKey={selected.key} skills={skills.skills} />
        </section>

        {/* Activity and points come after the readiness signal: plan, score, dimensions, gaps. */}
        <LearningActivity activity={activity} />

        <SignalPointsList />
      </div>
    </div>
  );
}
