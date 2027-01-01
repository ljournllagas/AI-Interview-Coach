import {
  ArrowRight,
  ArrowUpRight,
  BookOpen,
  CalendarDays,
  ChartNoAxesCombined,
  Dumbbell,
  FileText,
  GraduationCap,
  ShieldCheck,
  Sparkles,
  UserRound,
} from "lucide-react";
import { headers } from "next/headers";
import Link from "next/link";
import { redirect } from "next/navigation";

import { AiAccessNotice } from "@/components/ai/ai-unavailable-notice";
import { ConnectingShell } from "@/components/connecting-shell";
import {
  profileSampleLanguage,
  sampleLanguage,
  sampleLanguageLabels,
} from "@/components/markdown/code-samples";
import { RankCard } from "@/components/leaderboards/rank-card";
import { drillCompetencyNames, WeakSpot } from "@/components/progress/weak-spot";
import { ReviewQueueCard } from "@/components/review/review-queue-card";
import { SampleReportLink } from "@/components/sample-report/sample-report-link";
import { LinkButton } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { EmptyState } from "@/components/ui/empty-state";
import { ScoreBar } from "@/components/ui/score-bar";
import { SignalOrb } from "@/components/ui/signal-orb";
import { StatCard } from "@/components/ui/stat-card";
import { StatusPill } from "@/components/ui/status-pill";
import { WhatsNewCard } from "@/components/whats-new/whats-new-card";
import type { Bootstrap } from "@/lib/api/client";
import { AI_COST_NOTE } from "@/lib/ai/cost-copy";
import { aiAccessBlockers } from "@/lib/ai/key-state";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { resolveCareerProfile, resolveLearningLevel } from "@/lib/career-profiles/defaults";
import { competencyHubHref } from "@/lib/career-profiles/links";
import { profilePresentation } from "@/lib/career-profiles/presentation";
import type { CareerProfileCompetencies, CareerProfileSummary } from "@/lib/career-profiles/types";
import type { JobDescriptionSummary } from "@/lib/documents/types";
import { daysUntilText, planHref, recordHref } from "@/lib/job-interviews/links";
import {
  daysBetween,
  latestDue,
  manilaToday,
  nextInterview,
} from "@/lib/job-interviews/rows";
import type { JobInterview } from "@/lib/job-interviews/types";
import type { LeaderboardBoard } from "@/lib/leaderboards/types";
import { serverApiJson } from "@/lib/api/server-fetch";
import { formatManilaDate } from "@/lib/dates";
import { drillRatingOptions } from "@/lib/drills/interview-drills";
import { pesos } from "@/lib/money";
import { scoreBand } from "@/lib/interviews/score-band";
import { loadCompletedReports } from "@/lib/interviews/reports";
import { sessionStatus } from "@/lib/interviews/status";
import { openInterviewStatuses, type InterviewHistoryItem } from "@/lib/interviews/types";
import type { LearningPlanView } from "@/lib/progress/types";
import {
  loadSelfRatedSources,
  selfRatedPractice,
  weakestSpot,
} from "@/lib/progress/weak-spot";
import type { ReviewQueueView } from "@/lib/review/types";
import { suggestedStudyTopics } from "@/lib/study/suggested-topics";
import type { StudyWorkspaceSummary } from "@/lib/study/types";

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

type DeveloperProfile = {
  displayName: string | null;
  defaultTargetLevel?: string | null;
};

const longDate = new Intl.DateTimeFormat("en-PH", {
  weekday: "long",
  month: "long",
  day: "numeric",
  timeZone: "Asia/Manila",
});

const recallRatings = ["needs-practice", "got-it"];

/** True when any row of a self-rating list carries one of the known ratings. */
function hasRating(
  rows: unknown,
  known: readonly string[] = drillRatingOptions.map((option) => option.value),
): boolean {
  return (
    Array.isArray(rows) &&
    rows.some((row: unknown) => {
      if (!row || typeof row !== "object" || Array.isArray(row)) return false;
      const rating = (row as { rating?: unknown }).rating;
      return typeof rating === "string" && known.includes(rating);
    })
  );
}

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
  const primaryKey = bootstrap.primaryCareerProfileKey;
  const [
    careerProfiles,
    studyWorkspaces,
    codingChallenges,
    reviewQueue,
    selfRatedSources,
    board,
    jobInterviews,
  ] = await Promise.all([
      serverApiJson<CareerProfileSummary[]>("/api/v1/career-profiles").catch(() => []),
      serverApiJson<StudyWorkspaceSummary[]>("/api/v1/study-workspaces").catch(() => []),
      serverApiJson<{ careerProfileKey: string; language?: string }[]>("/api/v1/coding-challenges").catch(() => []),
      serverApiJson<ReviewQueueView>("/api/v1/review").catch(() => null),
      loadSelfRatedSources(serverApiJson),
      primaryKey
        ? serverApiJson<LeaderboardBoard>(
            `/api/v1/leaderboards/${encodeURIComponent(primaryKey)}?window=week&level=all`,
          ).catch(() => null)
        : null,
      serverApiJson<JobInterview[]>("/api/v1/job-interviews").catch(() => null),
    ]);
  const today = manilaToday();
  // No rows and a failed load look the same here: no line.
  const upcoming = Array.isArray(jobInterviews) ? nextInterview(jobInterviews, today) : undefined;
  const due = Array.isArray(jobInterviews) ? latestDue(jobInterviews, today) : undefined;
  const profileList = Array.isArray(careerProfiles) ? careerProfiles : [];
  const workspaceList = Array.isArray(studyWorkspaces) ? studyWorkspaces : [];
  const hasDrillRating = hasRating(selfRatedSources.drills);
  const learningProfile = resolveCareerProfile(
    profileList,
    null,
    bootstrap.primaryCareerProfileKey,
  );
  const canCodeLab =
    Array.isArray(codingChallenges) &&
    !!learningProfile &&
    codingChallenges.some((challenge) => challenge?.careerProfileKey === learningProfile.key);
  const codingLanguages =
    [
      ...new Set(
        (Array.isArray(codingChallenges) ? codingChallenges : [])
          .filter((challenge) => challenge?.careerProfileKey === learningProfile?.key)
          .flatMap((challenge) => sampleLanguage(challenge.language) ?? []),
      ),
    ]
      .map((language) => sampleLanguageLabels[language])
      .join(" or ") || "code";
  const learningLevel = resolveLearningLevel(null, profile.defaultTargetLevel);
  const learningPlan = learningProfile
    ? await serverApiJson<LearningPlanView>(
        `/api/v1/learning-plan?careerProfileKey=${encodeURIComponent(learningProfile.key)}`,
      ).catch(() => null)
    : null;
  const planItems = Array.isArray(learningPlan?.items) ? learningPlan.items : [];
  const firstCompetencies =
    learningProfile && planItems.length === 0
      ? await serverApiJson<CareerProfileCompetencies>(
          `/api/v1/career-profiles/${encodeURIComponent(learningProfile.key)}/competencies`,
        ).catch(() => null)
      : null;
  const firstTopic = suggestedStudyTopics(learningPlan, firstCompetencies)[0];
  const weakSpot = learningProfile
    ? weakestSpot(selfRatedPractice(learningProfile.key, selfRatedSources))
    : null;
  const nextPlanItem = planItems[0];
  const latestWorkspace = [...workspaceList].sort(
    (left, right) => Date.parse(right.updatedAt) - Date.parse(left.updatedAt),
  )[0];
  const learningPresentation = learningProfile
    ? profilePresentation(learningProfile.key)
    : null;
  const LearningIcon = learningPresentation?.icon;
  const learningStepCopy = nextPlanItem
    ? `Next up: ${nextPlanItem.competencyDisplayName}. ${
        nextPlanItem.reviewDue
          ? "Review due — practice this competency again."
          : nextPlanItem.mastery === "not_started"
            ? "Start with a short learning interview."
            : nextPlanItem.mastery === "proficient"
              ? "Keep it fresh with a spaced review."
              : "Keep practising to build mastery evidence."
      }`
    : latestWorkspace
      ? `Pick up ${latestWorkspace.topic}: ${latestWorkspace.resourceCount} ${
          latestWorkspace.resourceCount === 1 ? "resource" : "resources"
        } and ${latestWorkspace.lessonCount} ${
          latestWorkspace.lessonCount === 1 ? "lesson" : "lessons"
        }.`
      : "Browse competencies, then study a topic or try a learning interview.";
  const nextPracticeHref = learningProfile
    ? `/interviews/new?profile=${encodeURIComponent(learningProfile.key)}&level=${learningLevel}&mode=learning${
        nextPlanItem ? `&competency=${encodeURIComponent(nextPlanItem.competencyKey)}` : ""
      }`
    : "/interviews/new";
  const nextStudyHref = learningProfile
    ? nextPlanItem
      ? `/study?profile=${encodeURIComponent(learningProfile.key)}&competency=${encodeURIComponent(nextPlanItem.competencyKey)}`
      : "/study"
    : "/study";
  const drillsHref = learningProfile
    ? `/drills?profile=${encodeURIComponent(learningProfile.key)}`
    : "/drills";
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
  const aiBlocked = !bootstrap.aiAccess.aiAvailable;
  const blockers = aiAccessBlockers(bootstrap.aiAccess, bootstrap.aiConsentState);
  const unlockHref = blockers.needsKey ? "/settings#gemini-key" : "/settings#privacy";
  const unlockLabel = blockers.needsKey ? "Add Gemini API key" : "Review AI consent";
  const aiUnlockMissing =
    blockers.needsKey && blockers.needsConsent
      ? "Gemini API key and AI consent"
      : blockers.needsKey
        ? "Gemini API key"
        : "AI consent";
  const aiUnlockAction =
    blockers.needsKey && blockers.needsConsent
      ? "add a Gemini API key and review AI consent"
      : blockers.needsKey
        ? "add a Gemini API key"
        : "review AI consent";
  const reviewCount = reviewQueue?.totalCount ?? 0;
  const reviewDue = reviewCount > 0;
  const reviewHero = reviewDue && (aiBlocked || !openInterview);
  // A due review (it is scheduled) and an open interview keep the hero's solid action; otherwise the
  // named weak topic is the most specific next step, so it takes the primary.
  const weakIsPrimary = weakSpot !== null && !reviewDue && !openInterview;
  const heroVariant = weakIsPrimary ? "stageGhost" : "stage";
  const isNewLearner =
    interviews.length === 0 &&
    workspaceList.length === 0 &&
    !planItems.some((item) => (item.evidenceCount ?? 0) > 0);
  const greeting =
    isNewLearner
      ? displayName
        ? `Welcome, ${displayName}`
        : "Welcome"
      : displayName
        ? `Welcome back, ${displayName}`
        : "Welcome back";
  const firstInterviewHref = learningProfile
    ? `/interviews/new?profile=${encodeURIComponent(learningProfile.key)}&level=${learningLevel}&mode=learning&duration=15`
    : "/interviews/new?mode=learning&duration=15";
  // A source that failed to load is null and counts as no rating, so the cards stay.
  const hasAnyRating =
    hasDrillRating ||
    [selfRatedSources.prep, selfRatedSources.coding, selfRatedSources.glossaryProgress].some(
      (rows) => hasRating(rows, recallRatings),
    );
  const viewer = board?.viewer;
  const showRankCard =
    !hasAnyRating ||
    !viewer ||
    viewer.row.points > 0 ||
    Boolean(viewer.row.kudos) ||
    Boolean(viewer.openChallenges);
  const showSideColumn = improvements.length > 0 || (!isNewLearner && !hasAnyRating);
  const twoColumns = !isNewLearner && showSideColumn;
  const firstStepCopy = isNewLearner
    ? canCodeLab
      ? "Drills, study topics and challenges follow this Career Profile."
      : "Drills and study topics follow this Career Profile."
    : learningStepCopy;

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
  const latestReportDate = latestReport ? formatManilaDate(latestReport.createdAt) : null;
  const latestScoreNote = latestReport
    ? [
        latestOverall === null ? null : scoreBand(latestOverall).label,
        latestOverall === null ? null : `${latestOverall.toFixed(1)} of 10`,
        latestInterview?.careerProfileDisplayName ?? "Profile",
        latestInterview?.format === "design_round" ? "Design round" : null,
        latestReportDate,
      ]
        .filter(Boolean)
        .join(" · ")
        .replace(` · ${latestReportDate}`, `\u00a0·\u00a0${latestReportDate}`)
    : "Available after your first report";
  // A lone callout spans the full row instead of stopping at half width.
  const calloutCount =
    (!bootstrap.profileComplete ? 1 : 0) + (bootstrap.aiConsentState !== "current" ? 1 : 0);
  const learningMapHref = learningProfile
    ? `/career-profiles?profile=${encodeURIComponent(learningProfile.key)}&level=${learningLevel}`
    : "/career-profiles";
  const studyStep = {
    key: "study",
    title: "Study one competency",
    // The guided path on the topic's own page, not the Study form: it works without a key and
    // tells the learner what to do first.
    href: !learningProfile
      ? "/career-profiles"
      : firstTopic
        ? competencyHubHref(learningProfile.key, firstTopic.competencyKey)
        : learningMapHref,
    description: firstTopic
      ? `Start with ${firstTopic.displayName}: short steps for 10, 20 or 30 minutes.`
      : "Pick a topic on your learning map and follow its short steps.",
    // A first self-rating hides the whole card, so no step reads the ratings.
    done: workspaceList.length > 0,
  };
  const codingStep = {
    key: "coding",
    title: canCodeLab ? "Try a Coding Lab challenge" : "Explore your learning map",
    href: canCodeLab
      ? "/coding"
      : learningMapHref,
    description: canCodeLab
      ? profileSampleLanguage(learningProfile?.key) === "typescript"
        ? `Write ${codingLanguages} against real tests, for the server side of this role. No AI key required.`
        : `Write ${codingLanguages} against real tests, with no AI key required.`
      : "Open your Career Profile, see how each competency is weighted, and pick one to study.",
    done: false,
  };
  const interviewStep = {
    key: "interview",
    title: "Run a learning interview",
    href: aiBlocked ? unlockHref : firstInterviewHref,
    description: aiBlocked
      ? blockers.needsKey
        ? "Needs your Gemini API key."
        : "Needs your AI consent."
      : "Get a scored report with the evidence behind every score.",
    done: completed.length > 0,
  };
  const firstWeekSteps = aiBlocked
    ? [
        {
          key: "drill",
          title: "Try an Interview Drill",
          href: drillsHref,
          description:
            "Answer a role-specific prompt, reveal the key points and rate yourself. No AI key needed.",
          done: false,
        },
        studyStep,
        codingStep,
        interviewStep,
      ]
    : [studyStep, codingStep, interviewStep];
  const firstWeekCard = (
    <Card>
      <CardHeader>
        <CardTitle>Your first week</CardTitle>
        <p className="max-w-lg text-sm text-text-secondary">
          How this works: build evidence in small steps, then let interviews show you what to
          practice next.
        </p>
      </CardHeader>
      <CardContent className="flex flex-col gap-3">
        <ol className="flex flex-col gap-3 text-sm">
          {firstWeekSteps.map((step, index) => (
            <li key={step.key} className="flex flex-col">
              <div className="flex items-center gap-3">
                <span
                  aria-hidden
                  className="metric grid size-6 shrink-0 place-items-center rounded-full border border-primary/20 bg-primary-subtle text-xs font-semibold text-primary"
                >
                  {index + 1}
                </span>
                <span className="flex min-w-0 flex-1 flex-wrap items-center gap-x-2">
                  <Link
                    href={step.href}
                    className="tap-link inline-flex items-center text-sm font-medium text-primary hover:underline"
                  >
                    {step.title}
                  </Link>
                  {step.done && (
                    <span className="rounded-full border border-success/30 bg-success/10 px-2 py-0.5 text-xs font-medium text-success">
                      Done
                    </span>
                  )}
                </span>
              </div>
              <span className="max-w-lg pl-9 text-sm leading-relaxed text-text-secondary">
                {step.description}
              </span>
            </li>
          ))}
        </ol>
        {latestReport && (
          <Link
            href={`/interviews/${latestReport.interviewId}`}
            className="tap-link inline-flex min-h-11 items-center gap-1 text-sm font-medium text-primary hover:underline"
          >
            View the report behind these
            <ArrowRight aria-hidden className="size-4" />
          </Link>
        )}
        <SampleReportLink href={blockers.needsKey ? "/sample-report?from=key" : "/sample-report"} />
      </CardContent>
    </Card>
  );

  const budgetCard = aiBlocked ? (
    <Card>
      <CardHeader>
        <CardTitle>AI budget</CardTitle>
      </CardHeader>
      <CardContent className="flex flex-col gap-2">
        <p className="text-sm leading-relaxed text-text-secondary">
          No AI budget is used while AI features are off. Study workspaces, Interview Drills
          {canCodeLab ? ", Coding Lab test runs" : ""} and Career Profiles stay available without
          a key.
        </p>
      </CardContent>
    </Card>
  ) : (
    <Card>
      <CardHeader>
        <CardTitle>AI budget</CardTitle>
      </CardHeader>
      <CardContent className="flex flex-col gap-2.5">
        <div className="flex items-baseline justify-between gap-2">
          <span className="metric text-lg font-semibold text-text-primary tabular-nums">
            {pesos.format(bootstrap.budget.remainingPhp)}
            <span className="ml-1.5 font-sans text-xs font-normal text-text-secondary">
              left of your monthly limit
            </span>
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
          {pesos.format(bootstrap.budget.spentPhp)} of{" "}
          {pesos.format(bootstrap.budget.capPhp)} used this month
        </p>
        <p className="text-sm leading-relaxed text-text-secondary">{AI_COST_NOTE}</p>
      </CardContent>
    </Card>
  );

  return (
    <div className="flex flex-col gap-6 lg:gap-7">
      <section className="stage-panel rise-in px-5 py-7 sm:px-8 sm:py-9 lg:px-10 lg:py-10">
        <div className="grid items-center gap-6 lg:grid-cols-[minmax(0,1.35fr)_minmax(15rem,0.65fr)]">
          <div className="flex min-w-0 flex-col gap-4">
            <h1 className="font-heading text-4xl leading-[0.98] font-semibold tracking-[-0.045em] text-balance text-white sm:text-5xl">
              {greeting}
            </h1>
            <p className="max-w-xl text-sm text-stage-muted">
              {longDate.format(new Date())}
            </p>
            <p className="max-w-xl text-base leading-relaxed text-stage-secondary">
              {reviewHero
                ? `You have ${reviewCount} ${reviewCount === 1 ? "item" : "items"} due for review today.`
                : aiBlocked
                  ? canCodeLab
                    ? `Try an interview drill, study a competency or run a Coding Lab challenge — or unlock AI interviews with your ${aiUnlockMissing}.`
                    : `Try an interview drill, study a competency or explore your Career Profile — or unlock AI interviews with your ${aiUnlockMissing}.`
                  : "Pick up where you left off, or start a focused practice session."}
            </p>
            <div className="mt-1 flex flex-wrap items-center gap-2.5">
              {aiBlocked && isNewLearner && !reviewDue ? (
                <>
                  <LinkButton href={drillsHref} variant={heroVariant}>
                    <Dumbbell aria-hidden />
                    {hasDrillRating ? "Continue your drills" : "Start your first drill"}
                  </LinkButton>
                  <LinkButton href={unlockHref} variant="stageGhost">
                    <Sparkles aria-hidden />
                    {unlockLabel}
                  </LinkButton>
                </>
              ) : aiBlocked ? (
                <>
                  <LinkButton href={reviewDue ? "/review" : drillsHref} variant={heroVariant}>
                    {reviewDue ? <CalendarDays aria-hidden /> : <Dumbbell aria-hidden />}
                    {reviewDue ? "Start today's review" : "Practice an interview drill"}
                  </LinkButton>
                  {/* Returning learners get the one compact notice row below instead. */}
                  {isNewLearner && (
                    <LinkButton href={unlockHref} variant="stageGhost">
                      <Sparkles aria-hidden />
                      {unlockLabel}
                    </LinkButton>
                  )}
                  {openInterview && (
                    <LinkButton href={`/interviews/${openInterview.id}`} variant="stageGhost">
                      <ArrowRight aria-hidden />
                      Resume interview
                    </LinkButton>
                  )}
                </>
              ) : reviewDue && !openInterview ? (
                <>
                  <LinkButton href="/review" variant={heroVariant}>
                    <CalendarDays aria-hidden />
                    Start today&apos;s review
                  </LinkButton>
                  <LinkButton href="/interviews/new" variant="stageGhost">
                    <Sparkles aria-hidden />
                    Start interview
                  </LinkButton>
                </>
              ) : (
                <LinkButton
                  href={openInterview ? `/interviews/${openInterview.id}` : "/interviews/new"}
                  variant={heroVariant}
                >
                  {openInterview ? <ArrowRight aria-hidden /> : <Sparkles aria-hidden />}
                  {openInterview ? "Resume interview" : "Start interview"}
                </LinkButton>
              )}
              {!reviewHero && (
                <LinkButton href="/progress" variant="stageGhost">
                  <ChartNoAxesCombined aria-hidden />
                  Progress &amp; insights
                </LinkButton>
              )}
            </div>
            {!openInterview && recentJobDescription && !aiBlocked && (
              <p className="flex flex-wrap items-center gap-x-2 text-sm text-stage-secondary">
                <span>Reuse your latest job description:</span>{" "}
                <Link
                  href={`/interviews/new?jd=${encodeURIComponent(recentJobDescription.id)}`}
                  className="tap-link inline-flex min-h-11 items-center gap-1 font-medium text-stage-mint underline-offset-4 hover:underline focus-visible:rounded focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-stage-mint-strong"
                >
                  {recentJobDescription.title?.trim() || "Untitled job description"}
                  <ArrowRight aria-hidden className="size-4" />
                </Link>
              </p>
            )}
          </div>

          <div className="hidden justify-self-end lg:block">
            <div className="flex flex-col items-center gap-2">
              <SignalOrb live={openInterview !== undefined} className="w-44 xl:w-52" />
              <span className="inline-flex items-center gap-2 rounded-full border border-white/10 bg-white/[0.04] px-3 py-1.5 text-xs text-stage-soft">
                <span aria-hidden className="size-1.5 rounded-full bg-stage-mint-strong" />
                {openInterview ? "Session in progress" : "Ready when you are"}
              </span>
            </div>
          </div>
        </div>

        <SignalOrb
          live={openInterview !== undefined}
          className="pointer-events-none absolute -top-10 -right-12 w-48 opacity-45 max-sm:hidden lg:hidden"
        />
      </section>

      {upcoming && (
        <section aria-label="Next interview">
          <Link
            href={planHref(upcoming.id)}
            className="tap-link inline-flex min-h-11 items-center gap-2 text-sm font-semibold text-primary underline-offset-4 hover:underline"
          >
            <CalendarDays aria-hidden className="size-4 shrink-0" />
            <span className="min-w-0 wrap-anywhere">
              {upcoming.label}
              {upcoming.jobDescriptionId
                ? ` for ${upcoming.jobTitle?.trim() || "Untitled job description"}`
                : ""}{" "}
              {daysUntilText(daysBetween(today, upcoming.interviewDate))}
            </span>
          </Link>
        </section>
      )}

      {due && (
        <section aria-label="Past interview">
          <Link
            href={recordHref(due.id)}
            className="tap-link inline-flex min-h-11 items-center gap-2 text-sm font-semibold text-primary underline-offset-4 hover:underline"
          >
            <CalendarDays aria-hidden className="size-4 shrink-0" />
            <span className="min-w-0 wrap-anywhere">How did it go? {due.label}</span>
          </Link>
        </section>
      )}

      {learningProfile && weakSpot && (
        <section aria-label="Weakest topic">
          <Card>
            <CardContent>
              <WeakSpot
                profileKey={learningProfile.key}
                name={
                  drillCompetencyNames(learningProfile.key).get(weakSpot.competencyKey) ??
                  planItems.find((item) => item.competencyKey === weakSpot.competencyKey)
                    ?.competencyDisplayName ??
                  weakSpot.competencyKey
                }
                spot={weakSpot}
                primary={weakIsPrimary}
              />
            </CardContent>
          </Card>
        </section>
      )}

      {isNewLearner && !hasAnyRating && firstWeekCard}

      <WhatsNewCard />

      {aiBlocked && !isNewLearner && (
        <section aria-label="AI access status">
          <AiAccessNotice
            aiAccess={bootstrap.aiAccess}
            aiConsentState={bootstrap.aiConsentState}
            feature="dashboard"
            showAction={false}
            compact
          />
        </section>
      )}

      {learningProfile && learningPresentation && LearningIcon && (
        <section aria-label="Your next step" data-tour="next-step" className="scroll-mt-4">
          <Card
            data-profile-accent={learningPresentation.accent}
            className="gap-0 overflow-hidden py-0"
          >
            <div className="flex flex-col gap-4 p-5 sm:flex-row sm:items-center sm:justify-between sm:gap-6">
              <div className="flex min-w-0 items-start gap-3.5">
                <span className="profile-icon grid size-11 shrink-0 place-items-center rounded-tile">
                  <LearningIcon aria-hidden className="size-5" />
                </span>
                <div className="flex min-w-0 flex-col gap-1">
                  <div className="flex flex-wrap items-center gap-2">
                    <h2 className="font-heading text-xl leading-snug font-semibold tracking-[-0.03em] text-text-primary">
                      {learningProfile.displayName}
                    </h2>
                    <span className="rounded-full border border-border bg-background px-2.5 py-0.5 text-xs font-medium text-text-secondary">
                      Your learning track
                    </span>
                  </div>
                  <p className="max-w-lg text-sm leading-relaxed text-text-secondary">
                    {firstStepCopy}
                  </p>
                </div>
              </div>
              {!isNewLearner && (
                <div className="flex shrink-0 flex-wrap items-center gap-2.5">
                  {!aiBlocked && (
                    <LinkButton href={nextPracticeHref} variant="outline" size="sm">
                      <GraduationCap aria-hidden className="size-4" />
                      Practice next
                    </LinkButton>
                  )}
                  <LinkButton href={nextStudyHref} variant="outline" size="sm">
                    <BookOpen aria-hidden className="size-4" />
                    {nextPlanItem ? "Study next topic" : "Study"}
                  </LinkButton>
                </div>
              )}
            </div>
            <div className="flex flex-wrap items-center gap-x-4 gap-y-1 border-t border-border px-5 py-2.5 text-xs text-text-secondary">
              {latestWorkspace && (
                <Link
                  href={`/study/${latestWorkspace.id}`}
                  className="tap-link inline-flex min-h-11 items-center gap-1.5 font-medium text-primary hover:underline"
                >
                  Continue studying: {latestWorkspace.topic}
                  <ArrowRight aria-hidden className="size-3.5" />
                </Link>
              )}
              {aiBlocked && !isNewLearner && (
                <Link
                  href={drillsHref}
                  className="tap-link inline-flex min-h-11 items-center gap-1.5 font-medium text-primary hover:underline"
                >
                  Open Interview Drills
                  <ArrowRight aria-hidden className="size-3.5" />
                </Link>
              )}
              {aiBlocked && canCodeLab && !isNewLearner && (
                <Link
                  href="/coding"
                  className="tap-link inline-flex min-h-11 items-center gap-1.5 font-medium text-primary hover:underline"
                >
                  Open Coding Lab
                  <ArrowRight aria-hidden className="size-3.5" />
                </Link>
              )}
              <Link
                href={`/career-profiles?profile=${encodeURIComponent(learningProfile.key)}&level=${learningLevel}`}
                className="tap-link inline-flex min-h-11 items-center gap-1.5 font-medium text-primary hover:underline"
              >
                Explore this Career Profile
                <ArrowRight aria-hidden className="size-3.5" />
              </Link>
              <Link
                href="/settings#developer-profile"
                className="tap-link inline-flex min-h-11 items-center text-text-secondary hover:text-text-primary hover:underline"
              >
                Switch track
              </Link>
            </div>
          </Card>
        </section>
      )}

      {calloutCount > 0 && (
        <section
          aria-label="Before your first session"
          className="rounded-panel border border-border bg-surface p-2 shadow-[var(--shadow-low)] sm:p-2.5"
        >
          <div className={calloutCount > 1 ? "grid gap-1 xl:grid-cols-2" : "grid gap-1"}>
            {!bootstrap.profileComplete && (
              <Link
                href="/settings#developer-profile"
                className="group flex items-start gap-3 rounded-field p-3.5 outline-none transition-colors hover:bg-primary-subtle/70 focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-surface"
              >
                <span className="grid size-9 shrink-0 place-items-center rounded-field bg-info/10 text-info">
                  <UserRound aria-hidden className="size-4" />
                </span>
                <span className="flex min-w-0 flex-1 flex-col gap-0.5">
                  <span className="font-medium text-text-primary group-hover:underline">
                    Complete your Developer Profile
                  </span>
                  <span className="text-sm leading-relaxed text-text-secondary">
                    Your name, role and Target Level tailor every interview.
                  </span>
                </span>
                <ArrowRight
                  aria-hidden
                  className="mt-1 size-4 shrink-0 text-text-muted transition-transform group-hover:translate-x-0.5 group-hover:text-text-primary"
                />
              </Link>
            )}

            {bootstrap.aiConsentState !== "current" && (
              <Link
                href="/settings#privacy"
                className="group flex items-start gap-3 rounded-field p-3.5 outline-none transition-colors hover:bg-warning/10 focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-surface"
              >
                <span className="grid size-9 shrink-0 place-items-center rounded-field bg-warning/10 text-warning">
                  <ShieldCheck aria-hidden className="size-4" />
                </span>
                <span className="flex min-w-0 flex-1 flex-col gap-0.5">
                  <span className="font-medium text-text-primary group-hover:underline">
                    AI Consent: {consentLabels[bootstrap.aiConsentState]}
                  </span>
                  <span className="text-sm leading-relaxed text-text-secondary">
                    {interviews.length > 0
                      ? "Review what is sent to the AI provider and confirm your consent."
                      : "Review what is sent to the AI provider before your first interview."}
                  </span>
                </span>
                <ArrowRight
                  aria-hidden
                  className="mt-1 size-4 shrink-0 text-text-muted transition-transform group-hover:translate-x-0.5 group-hover:text-text-primary"
                />
              </Link>
            )}
          </div>
        </section>
      )}

      {openInterview && (
        <Card className="border-primary/25 bg-primary-subtle">
          <CardContent className="flex flex-col gap-3 pt-0 sm:flex-row sm:items-center sm:justify-between">
            <div className="flex min-w-0 flex-col gap-1.5">
              <div className="flex flex-wrap items-center gap-2">
                <StatusPill tone={sessionStatus(openInterview).tone}>
                  {sessionStatus(openInterview).label}
                </StatusPill>
                <span className="text-sm font-medium text-text-primary">
                  {openInterview.careerProfileDisplayName}
                  {openInterview.format === "design_round" && " · Design round"}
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

      {(!isNewLearner || reviewDue) && !reviewHero && (
        <section aria-label="Due for review">
          <ReviewQueueCard initialQueue={reviewQueue} />
        </section>
      )}

      {(completed.length > 0 || latestReport !== undefined) && (
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 sm:gap-4 xl:grid-cols-3">
          <StatCard
            label="Interviews completed"
            value={String(completed.length)}
            note={completed.length === 0 ? "Your first session is one click away" : "Across all Career Profiles"}
            icon={CalendarDays}
          />
          <StatCard
            label="Latest score"
            value={latestOverall === null ? "—" : latestOverall.toFixed(1)}
            note={latestScoreNote}
            href={latestReport ? `/interviews/${latestReport.interviewId}` : undefined}
            icon={FileText}
          />
          <StatCard
            label="Strongest dimension"
            value={strongest?.displayName ?? "—"}
            size="text"
            className="sm:col-span-2 xl:col-span-1"
            note={
              strongest === undefined
                ? "Unlocks after your first report"
                : `${strongest.score.toFixed(1)} on the latest report · ${scoreBand(strongest.score).label}`
            }
            href={latestReport ? `/interviews/${latestReport.interviewId}` : undefined}
            icon={Sparkles}
          />
        </div>
      )}

      {/* Points come after the learning track, the next step, today's review and the score cards. */}
      {showRankCard && <RankCard board={board} />}

      {(!isNewLearner || !aiBlocked || improvements.length > 0) && (
        <div
          className={
            twoColumns
              ? "grid items-start gap-4 xl:grid-cols-[minmax(0,1.6fr)_minmax(19rem,1fr)] xl:grid-rows-[auto_1fr] xl:gap-5"
              : "flex flex-col gap-4"
          }
        >
          {!isNewLearner && !(hasAnyRating && interviews.length === 0) && (
            <Card>
              <CardHeader>
                <div className="flex w-full items-center justify-between gap-2">
                  <CardTitle>Recent interviews</CardTitle>
                  {recent.length > 0 && (
                    <Link
                      href="/interviews"
                      className="tap-link inline-flex min-h-11 items-center gap-1 text-sm font-medium text-primary hover:underline"
                    >
                      View all
                      <ArrowUpRight aria-hidden className="size-3.5" />
                    </Link>
                  )}
                </div>
              </CardHeader>
              <CardContent>
                {recent.length === 0 ? (
                  <EmptyState
                    icon={Sparkles}
                    title="No interviews yet"
                    description={
                      aiBlocked
                        ? canCodeLab
                          ? `Your completed and in-progress sessions will appear here. Interview Drills, Study and Coding Lab are ready now; AI interviews unlock when you ${aiUnlockAction}.`
                          : `Your completed and in-progress sessions will appear here. Interview Drills, Study and Career Profiles are ready now; AI interviews unlock when you ${aiUnlockAction}.`
                        : "Your completed and in-progress sessions will appear here. Start one from the top of the page when you are ready."
                    }
                    className="border-0 bg-transparent px-0 py-6 shadow-none"
                  />
                ) : (
                  <ul className="flex flex-col gap-1">
                    {recent.map((interview) => (
                      <li key={interview.id}>
                        <Link
                          href={`/interviews/${interview.id}`}
                          className="group grid grid-cols-[minmax(0,1fr)_auto] items-start gap-x-3 gap-y-2 rounded-field border border-transparent px-3 py-3 transition-colors outline-none hover:border-border hover:bg-primary-subtle/60 focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] sm:flex sm:items-center sm:justify-between sm:gap-4"
                        >
                          <span className="col-start-1 row-start-1 flex min-w-0 flex-col gap-1 sm:flex-1">
                            <span className="text-pretty font-medium text-text-primary">
                              {titles[interview.id] ?? interview.careerProfileDisplayName}
                            </span>
                            <span className="text-xs leading-relaxed text-text-secondary">
                              {interview.careerProfileDisplayName}
                              {interview.format === "design_round" && " · Design round"} ·{" "}
                              {levelLabels[interview.targetLevel] ?? interview.targetLevel} ·{" "}
                              {interview.mode === "learning" ? "Learning" : "Interview"} ·{" "}
                              {interview.durationLimitMinutes} min
                            </span>
                          </span>
                          <span className="col-start-2 row-start-1 flex items-center gap-1.5 self-start sm:hidden">
                            <span className="metric text-xl font-semibold tabular-nums text-text-primary">
                              {scoreById[interview.id]?.toFixed(1) ?? "—"}
                            </span>
                            <ArrowUpRight aria-hidden className="size-4 text-text-muted" />
                          </span>
                          <span className="col-span-2 row-start-2 flex flex-wrap items-center gap-x-2 gap-y-1 sm:hidden">
                            <StatusPill tone={sessionStatus(interview).tone}>
                              {sessionStatus(interview).label}
                            </StatusPill>
                            <time
                              dateTime={interview.closedAt ?? interview.createdAt}
                              className="text-xs text-text-muted"
                            >
                              {formatManilaDate(interview.closedAt ?? interview.createdAt)}
                            </time>
                          </span>
                          <span className="hidden shrink-0 items-center gap-2.5 sm:flex">
                            <StatusPill tone={sessionStatus(interview).tone}>
                              {sessionStatus(interview).label}
                            </StatusPill>
                            <time
                              dateTime={interview.closedAt ?? interview.createdAt}
                              className="text-xs text-text-muted"
                            >
                              {formatManilaDate(interview.closedAt ?? interview.createdAt)}
                            </time>
                            <span className="metric min-w-9 text-right text-xl font-semibold tabular-nums text-text-primary">
                              {scoreById[interview.id]?.toFixed(1) ?? "—"}
                            </span>
                            <ArrowUpRight
                              aria-hidden
                              className="size-4 text-text-muted transition-colors group-hover:text-primary"
                            />
                          </span>
                        </Link>
                      </li>
                    ))}
                  </ul>
                )}
              </CardContent>
            </Card>
          )}

          {showSideColumn && (
            <div
              className={
                twoColumns
                  ? "flex flex-col gap-4 xl:col-start-2 xl:row-span-2 xl:row-start-1 xl:gap-5"
                  : "flex flex-col gap-4"
              }
            >
              {improvements.length > 0 ? (
                <Card>
                  <CardHeader>
                    <CardTitle>Focus next</CardTitle>
                  </CardHeader>
                  <CardContent className="flex flex-col gap-4">
                    <ol className="flex flex-col gap-3">
                      {improvements.map((item, index) => (
                        <li
                          key={item}
                          className="flex gap-3 text-sm leading-relaxed text-text-secondary"
                        >
                          <span
                            aria-hidden
                            className="metric mt-0.5 grid size-6 shrink-0 place-items-center rounded-full border border-primary/20 bg-primary-subtle text-xs font-semibold text-primary"
                          >
                            {index + 1}
                          </span>
                          <span>{item}</span>
                        </li>
                      ))}
                    </ol>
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
              ) : (
                firstWeekCard
              )}
            </div>
          )}

          {!(isNewLearner && aiBlocked) && (
            <div className={twoColumns ? "xl:col-start-1 xl:row-start-2" : undefined}>
              {budgetCard}
            </div>
          )}
        </div>
      )}
    </div>
  );
}
