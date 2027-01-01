import { ChevronRight } from "lucide-react";
import Link from "next/link";

import { HubSelfRated } from "@/components/progress/hub-self-rated";
import { LinkButton } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { PageHeader } from "@/components/ui/page-header";
import {
  codingChallengeHref,
  interviewDrillHref,
  learningInterviewHref,
  prepBankQuestionHref,
  studyWorkspaceFormHref,
} from "@/lib/career-profiles/links";
import { difficultyLabel, formatWeight, languageLabel } from "@/lib/career-profiles/presentation";
import {
  learningLevels,
  type CompetencyHubMasteryView,
  type CompetencyHubView,
  type LearningLevel,
} from "@/lib/career-profiles/types";
import { formatManilaDate } from "@/lib/dates";
import { renderInlineCode } from "@/lib/glossary/inline-code";

import { GuidedPath } from "./guided-path";

const linkClass =
  "tap-link inline-flex min-h-11 items-center font-medium text-primary hover:underline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary";

const questionLinkClass =
  "tap-link inline-flex min-h-11 min-w-0 max-w-prose items-start py-1.5 text-left text-sm font-medium break-words text-primary hover:underline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary";

const masteryLabels: Record<string, string> = {
  not_started: "Not started",
  developing: "Developing",
  proficient: "Proficient",
};

const prepLevelLabels: Record<string, string> = {
  junior: "Junior",
  mid: "Mid",
  senior: "Senior",
  architect: "Architect",
};

const resourceKindLabels: Record<string, string> = {
  knowledge: "Knowledge",
  community: "Community",
};

function levelLabel(level: LearningLevel): string {
  return learningLevels.find((entry) => entry.value === level)?.label ?? level;
}

function expectationFor(hub: CompetencyHubView, level: string): string | null {
  const expectation = hub.competency.levelExpectations[level];
  return expectation && expectation.trim().length > 0 ? expectation : null;
}

function evidenceSummary(mastery: CompetencyHubMasteryView): string {
  if (mastery.evidenceCount === 0) {
    return "Interviews, report drills and Coding Lab runs add scored evidence.";
  }

  const parts = [
    mastery.interviewEvidenceCount > 0 &&
      `${mastery.interviewEvidenceCount} ${
        mastery.interviewEvidenceCount === 1 ? "interview" : "interviews"
      }`,
    mastery.drillEvidenceCount > 0 &&
      `${mastery.drillEvidenceCount} ${mastery.drillEvidenceCount === 1 ? "drill" : "drills"}`,
    mastery.codingEvidenceCount > 0 &&
      `${mastery.codingEvidenceCount} Coding Lab ${
        mastery.codingEvidenceCount === 1 ? "attempt" : "attempts"
      }`,
  ].filter((part): part is string => Boolean(part));

  return parts.length > 0
    ? `Evidence: ${mastery.evidenceCount} · ${parts.join(", ")}`
    : `Evidence: ${mastery.evidenceCount}`;
}

/** Read-only learning hub for one Career Profile competency. */
export function CompetencyHub({
  hub,
  learningLevel,
  aiBlocked,
  blockers,
  account = null,
}: {
  hub: CompetencyHubView;
  learningLevel: LearningLevel;
  aiBlocked: boolean;
  blockers: { needsKey: boolean; needsConsent: boolean };
  account?: string | null;
}) {
  const profileKey = encodeURIComponent(hub.profileKey);
  const practiceHref = learningInterviewHref(hub.profileKey, learningLevel, hub.competency.key);
  const studyHref = studyWorkspaceFormHref(hub.profileKey, hub.competency.key);
  const firstPrepQuestion =
    hub.prepQuestions.find((item) => item.level === learningLevel) ?? hub.prepQuestions[0];
  const reviewQuestionsHref = prepBankQuestionHref(
    hub.profileKey,
    hub.competency.key,
    firstPrepQuestion?.id,
  );
  const unlockHref = blockers.needsKey ? "/settings#gemini-key" : "/settings#privacy";
  const unlockLabel = blockers.needsKey ? "Add Gemini API key" : "Review AI consent";
  const blockedPracticeNote = blockers.needsKey
    ? "AI practice is off until you add a Gemini API key."
    : "AI practice is off until you review AI consent.";
  const targetExpectation = expectationFor(hub, learningLevel);
  const allLevelExpectations = learningLevels.filter(
    (level) => expectationFor(hub, level.value) !== null,
  );
  const mastery = hub.mastery;

  return (
    <div className="flex flex-col gap-6">
      <Link
        href={`/career-profiles?profile=${profileKey}`}
        className={`${linkClass} w-fit gap-2 text-sm`}
      >
        <span aria-hidden>←</span>
        Back to Learning Map
      </Link>

      <PageHeader
        title={hub.competency.displayName}
        description={`${hub.profileDisplayName} · ${hub.competency.category} · ${formatWeight(hub.competency.coverageWeight)} coverage weight`}
      />

      <GuidedPath
        key={`${hub.profileKey}:${hub.competency.key}`}
        hub={hub}
        learningLevel={learningLevel}
        aiBlocked={aiBlocked}
        blockers={blockers}
        account={account}
      />

      <div className="grid gap-4 lg:grid-cols-2">
        <Card id="hub-target-expectation" className="scroll-mt-12 xl:scroll-mt-4">
          <CardHeader>
            <CardTitle>Target-level expectation</CardTitle>
          </CardHeader>
          <CardContent className="flex flex-col gap-3">
            <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
              {levelLabel(learningLevel)}
            </p>
            <p className="max-w-prose text-sm leading-relaxed text-text-secondary">
              {targetExpectation ?? "No level expectation is recorded for this level."}
            </p>
            <details className="group/levels text-sm text-text-secondary">
              <summary className="inline-flex min-h-11 cursor-pointer list-none items-center gap-1.5 rounded-field text-sm font-medium text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]">
                <ChevronRight
                  aria-hidden
                  className="size-4 shrink-0 transition-transform group-open/levels:rotate-90"
                />
                All level expectations
              </summary>
              <ul className="mt-2 flex flex-col gap-2">
                {allLevelExpectations.map((level) => (
                  <li key={level.value}>
                    <h3 className="text-sm font-semibold text-text-primary">{level.label}</h3>
                    <p className="text-sm leading-relaxed text-text-secondary">
                      {expectationFor(hub, level.value)}
                    </p>
                  </li>
                ))}
              </ul>
            </details>
          </CardContent>
        </Card>

        <Card>
          <CardHeader>
            <CardTitle>Your mastery</CardTitle>
          </CardHeader>
          <CardContent className="flex flex-col gap-2 text-sm text-text-secondary">
            <p className="font-medium text-text-primary">
              {mastery.evidenceCount === 0
                ? "No scored evidence yet"
                : (masteryLabels[mastery.mastery] ?? mastery.mastery)}
            </p>
            {mastery.masteryScore !== null && (
              <p className="text-xs text-text-secondary">Mastery {mastery.masteryScore}/100</p>
            )}
            <p className="max-w-prose text-sm leading-relaxed text-text-secondary">
              {evidenceSummary(mastery)}
            </p>
            <p className="flex flex-wrap gap-x-3 gap-y-1 text-xs">
              {mastery.lastPracticedAt && (
                <span>Last practiced {formatManilaDate(mastery.lastPracticedAt)}</span>
              )}
              {mastery.reviewDue ? (
                <span>Review due</span>
              ) : (
                mastery.nextReviewAt && (
                  <span>Next review {formatManilaDate(mastery.nextReviewAt)}</span>
                )
              )}
            </p>
            <p className="max-w-prose text-sm leading-relaxed text-text-muted">
              Mastery counts scored evidence only: interviews, practice drills started from an
              interview report, and Coding Lab. Self-rated practice, from your ratings and code
              runs, is counted separately.
            </p>
            <HubSelfRated profileKey={hub.profileKey} competencyKey={hub.competency.key} />
          </CardContent>
        </Card>
      </div>

      {hub.studyWorkspaces.length > 0 && (
        <Card>
          <CardHeader>
            <CardTitle>Your study workspaces</CardTitle>
          </CardHeader>
          <CardContent>
            <ul className="flex flex-col gap-2">
              {hub.studyWorkspaces.map((workspace) => (
                <li
                  key={workspace.id}
                  className="flex flex-wrap items-center justify-between gap-2 border-t border-border pt-2 first:border-t-0 first:pt-0"
                >
                  <span className="min-w-0 max-w-prose text-sm break-words text-text-secondary">
                    {workspace.topic} · {formatManilaDate(workspace.updatedAt)}
                  </span>
                  <Link
                    href={`/study/${workspace.id}`}
                    aria-label={`Open workspace: ${workspace.topic}`}
                    className={`${linkClass} text-sm`}
                  >
                    Open workspace
                  </Link>
                </li>
              ))}
            </ul>
          </CardContent>
        </Card>
      )}

      <section aria-label="Practice and study">
        <Card>
          <CardHeader>
            <CardTitle>Practice and study</CardTitle>
            <p className="max-w-prose text-sm leading-relaxed text-text-secondary">
              Curated resources, Prep Bank questions, Interview Drills and Coding Lab tests work
              without a Gemini API key. Learning interviews and lesson generation need your
              Gemini API key and current AI consent.
            </p>
          </CardHeader>
          <CardContent>
            <div className="grid gap-4 md:grid-cols-3">
              <div className="flex flex-col items-start gap-1.5">
                {aiBlocked ? (
                  <LinkButton href={unlockHref} variant="outline">
                    {unlockLabel}
                  </LinkButton>
                ) : (
                  <LinkButton href={practiceHref} variant="outline">
                    Practice
                  </LinkButton>
                )}
                {aiBlocked ? (
                  <p className="max-w-prose text-sm leading-relaxed text-text-secondary">
                    {blockedPracticeNote} Study, Prep Bank questions, Interview Drills and Coding
                    Lab stay available.
                  </p>
                ) : (
                  <p className="max-w-prose text-sm leading-relaxed text-text-muted">
                    Starts a learning interview on this competency at your target level.
                  </p>
                )}
              </div>
              <div className="flex flex-col items-start gap-1.5">
                <LinkButton href={studyHref} variant="outline">
                  Study
                </LinkButton>
                <p className="max-w-prose text-sm leading-relaxed text-text-muted">
                  Opens Study with this topic ready. Nothing is created until you choose to start.
                </p>
              </div>
              <div className="flex flex-col items-start gap-1.5">
                <LinkButton href={reviewQuestionsHref} variant="outline">
                  Review questions
                </LinkButton>
                <p className="max-w-prose text-sm leading-relaxed text-text-muted">
                  Opens the Prep Bank filtered to this competency. Answers stay hidden until you
                  reveal them.
                </p>
              </div>
            </div>
          </CardContent>
        </Card>
      </section>

      {hub.studyResources.length > 0 && (
        <Card id="hub-resources" className="scroll-mt-12 xl:scroll-mt-4">
          <CardHeader>
            <CardTitle>Curated study resources</CardTitle>
            <p className="max-w-prose text-sm leading-relaxed text-text-secondary">
              Curated starting points for this competency; a new study workspace starts with these
              resources.
            </p>
          </CardHeader>
          <CardContent>
            <ul className="flex flex-col gap-3">
              {hub.studyResources.map((resource, index) => (
                <li
                  key={`${resource.title}-${index}`}
                  className="flex flex-col gap-1 border-t border-border pt-3 first:border-t-0 first:pt-0"
                >
                  <h3 className="min-w-0 text-sm font-semibold break-words text-text-primary">
                    {resource.url ? (
                      <a
                        href={resource.url}
                        target="_blank"
                        rel="noopener noreferrer"
                        className={linkClass}
                      >
                        {resource.title}
                        <span className="sr-only"> (opens in a new tab)</span>
                      </a>
                    ) : (
                      resource.title
                    )}
                  </h3>
                  <p className="text-xs font-medium text-text-muted">
                    {resourceKindLabels[resource.kind] ?? resource.kind}
                  </p>
                  <p className="max-w-prose text-sm leading-relaxed break-words text-text-secondary">
                    {renderInlineCode(resource.notes)}
                  </p>
                </li>
              ))}
            </ul>
          </CardContent>
        </Card>
      )}

      {hub.prepQuestions.length > 0 && (
        <Card>
          <CardHeader>
            <CardTitle>Prep Bank questions</CardTitle>
          </CardHeader>
          <CardContent className="flex flex-col gap-3">
            <ul className="flex flex-col gap-3">
              {hub.prepQuestions.map((item) => (
                <li
                  key={item.id}
                  className="flex flex-col gap-1 border-t border-border pt-3 first:border-t-0 first:pt-0"
                >
                  <h3 className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
                    {prepLevelLabels[item.level] ?? item.level}
                  </h3>
                  <Link
                    href={prepBankQuestionHref(hub.profileKey, hub.competency.key, item.id)}
                    className={questionLinkClass}
                  >
                    <span className="min-w-0 break-words">{renderInlineCode(item.question)}</span>
                  </Link>
                </li>
              ))}
            </ul>
            <Link href={reviewQuestionsHref} className={`${linkClass} text-sm`}>
              Review questions
            </Link>
          </CardContent>
        </Card>
      )}

      {hub.drills.length > 0 && (
        <Card>
          <CardHeader>
            <CardTitle>Interview Drills</CardTitle>
            <p className="max-w-prose text-sm leading-relaxed text-text-secondary">
              Key-free practice prompts with model answers and self-ratings.
            </p>
          </CardHeader>
          <CardContent>
            <ul className="flex flex-col gap-2">
              {hub.drills.map((drill) => (
                <li key={drill.id}>
                  <Link
                    href={interviewDrillHref(hub.profileKey, drill.id)}
                    className={`${linkClass} text-sm`}
                  >
                    {drill.title}
                  </Link>
                </li>
              ))}
            </ul>
          </CardContent>
        </Card>
      )}

      {hub.codingChallenges.length > 0 && (
        <Card>
          <CardHeader>
            <CardTitle>Coding Lab practice</CardTitle>
            <p className="max-w-prose text-sm leading-relaxed text-text-secondary">
              Tests run without a Gemini API key; AI coaching feedback is optional and key-gated.
            </p>
          </CardHeader>
          <CardContent>
            <ul className="flex flex-col gap-2">
              {hub.codingChallenges.map((challenge) => (
                <li key={challenge.key}>
                  <Link
                    href={codingChallengeHref(challenge.key)}
                    className={`${linkClass} text-sm`}
                  >
                    {challenge.title} · {languageLabel(challenge.language)} ·{" "}
                    {difficultyLabel(challenge.difficulty)}
                  </Link>
                </li>
              ))}
            </ul>
          </CardContent>
        </Card>
      )}
    </div>
  );
}
