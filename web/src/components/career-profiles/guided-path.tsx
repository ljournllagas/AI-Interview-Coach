"use client";

import Link from "next/link";
import { useId, useState } from "react";

import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import {
  codingChallengeHref,
  glossaryCompetencyHref,
  interviewDrillHref,
  learningInterviewHref,
  prepBankQuestionHref,
  studyWorkspaceFormHref,
} from "@/lib/career-profiles/links";
import { learningLevels, type CompetencyHubView, type LearningLevel } from "@/lib/career-profiles/types";

type GuidedDuration = 10 | 20 | 30;

type GuidedStep = {
  id: "know-target" | "learn" | "check-terms" | "recall-practice" | "prove-it";
  title: string;
  description: string;
  visibleFrom: GuidedDuration;
};

const durations: readonly GuidedDuration[] = [10, 20, 30];

const linkClass =
  "tap-link inline-flex min-h-11 items-start text-sm font-medium text-primary hover:underline lg:items-center";

const GUIDED_STEPS: readonly GuidedStep[] = [
  {
    id: "know-target",
    title: "Know the target",
    description: "Read the level expectation for this competency.",
    visibleFrom: 10,
  },
  {
    id: "learn",
    title: "Learn",
    description: "Skim the curated resources and open a Prep Bank answer.",
    visibleFrom: 10,
  },
  {
    id: "check-terms",
    title: "Check terms",
    description: "Open the glossary filtered to this competency.",
    visibleFrom: 10,
  },
  {
    id: "recall-practice",
    title: "Recall and practice",
    description:
      "Write a Prep Bank answer, reveal the model answer and rate it, or try an Interview Drill or Coding Lab challenge.",
    visibleFrom: 20,
  },
  {
    id: "prove-it",
    title: "Prove it",
    description: "Start an optional learning interview or open a study workspace when you are ready.",
    visibleFrom: 30,
  },
];

export function GuidedPath({
  hub,
  learningLevel,
  aiBlocked,
  blockers,
}: {
  hub: CompetencyHubView;
  learningLevel: LearningLevel;
  aiBlocked: boolean;
  blockers: { needsKey: boolean; needsConsent: boolean };
}) {
  const [duration, setDuration] = useState<GuidedDuration>(10);
  const [completed, setCompleted] = useState<Record<string, boolean>>({});
  const instanceId = useId();
  const visibleSteps = GUIDED_STEPS.filter((step) => duration >= step.visibleFrom);
  const nextStep = visibleSteps.find((step) => !completed[step.id]) ?? null;
  const levelLabel = learningLevels.find((entry) => entry.value === learningLevel)?.label ?? learningLevel;
  const firstPrep = hub.prepQuestions[0];
  const firstDrill = hub.drills[0];
  const firstCoding = hub.codingChallenges[0];
  const unlockHref = blockers.needsKey ? "/settings#gemini-key" : "/settings#privacy";
  const unlockLabel = blockers.needsKey ? "Add Gemini API key" : "Review AI consent";
  const blockedNote = blockers.needsKey
    ? "Guided practice stays locked until you add a Gemini API key."
    : "Guided practice stays locked until you review AI consent.";
  const profilePrepBankHref = `/drills?view=prep-bank&profile=${encodeURIComponent(hub.profileKey)}`;

  return (
    <section aria-label="Guided learning path">
      <Card>
        <CardHeader>
          <CardTitle>Start here</CardTitle>
          <p className="max-w-prose text-sm leading-relaxed text-text-secondary">
            Follow this short path at your own pace. Your checklist stays in this tab only: it is
            not saved and is not mastery, Proficiency, Prep Bank progress or review evidence.
          </p>
        </CardHeader>
        <CardContent className="flex flex-col gap-4">
          <div role="group" aria-label="Session length" className="flex flex-wrap items-center gap-2">
            {durations.map((minutes) => (
              <Button
                key={minutes}
                type="button"
                variant="outline"
                size="sm"
                className="min-h-11"
                aria-pressed={duration === minutes}
                onClick={() => setDuration(minutes)}
              >
                {minutes} min
              </Button>
            ))}
          </div>
          <p role="status" className="text-sm font-medium text-text-primary">
            {nextStep ? `Next step: ${nextStep.title}` : "All steps in this session are checked."}
          </p>
          <ol aria-label="Guided competency path steps" className="flex flex-col gap-3">
            {visibleSteps.map((step) => (
              <li
                key={step.id}
                className="flex flex-col border-t border-border pt-3 first:border-t-0 first:pt-0 lg:flex-row lg:items-center lg:justify-between lg:gap-4"
              >
                <div className="flex min-w-0 flex-col lg:flex-1">
                  <label
                    htmlFor={`${instanceId}-${step.id}`}
                    className="inline-flex min-h-11 min-w-11 cursor-pointer items-center gap-2 self-start font-heading text-sm font-semibold text-text-primary"
                  >
                    <input
                      type="checkbox"
                      id={`${instanceId}-${step.id}`}
                      checked={Boolean(completed[step.id])}
                      onChange={(event) =>
                        setCompleted((prev) => ({ ...prev, [step.id]: event.target.checked }))
                      }
                      className="size-4 shrink-0 accent-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary"
                    />
                    <span>{step.title}</span>
                  </label>
                  <p className="text-sm leading-relaxed text-text-secondary">
                    {step.id === "know-target"
                      ? `Read the ${levelLabel} expectation for this competency.`
                      : step.description}
                  </p>
                  {step.id === "prove-it" && (
                    <div className="flex flex-col">
                      {aiBlocked && (
                        <p className="max-w-prose text-sm leading-relaxed text-text-secondary">
                          {blockedNote}
                        </p>
                      )}
                      <p className="max-w-prose text-sm leading-relaxed text-text-muted">
                        Study opens a prefilled workspace form; nothing is created until you submit.
                        Interview practice needs a Gemini API key and current AI consent.
                      </p>
                    </div>
                  )}
                </div>
                <div className="flex flex-wrap items-start gap-x-4 lg:items-center lg:justify-end">
                  {step.id === "know-target" && (
                    <a href="#hub-target-expectation" className={linkClass}>
                      Read target expectation
                    </a>
                  )}
                  {step.id === "learn" && (
                    <>
                      {hub.studyResources.length > 0 && (
                        <a href="#hub-resources" className={linkClass}>
                          Curated resources
                        </a>
                      )}
                      {firstPrep ? (
                        <Link
                          href={prepBankQuestionHref(
                            hub.profileKey,
                            hub.competency.key,
                            firstPrep.id,
                          )}
                          className={linkClass}
                        >
                          Open Prep Bank question
                        </Link>
                      ) : (
                        <Link href={profilePrepBankHref} className={linkClass}>
                          Open Prep Bank
                        </Link>
                      )}
                    </>
                  )}
                  {step.id === "check-terms" && (
                    <Link
                      href={glossaryCompetencyHref(hub.profileKey, hub.competency.key)}
                      className={linkClass}
                    >
                      Open glossary for this competency
                    </Link>
                  )}
                  {step.id === "recall-practice" && (
                    <>
                      {firstPrep ? (
                        <Link
                          href={prepBankQuestionHref(
                            hub.profileKey,
                            hub.competency.key,
                            firstPrep.id,
                          )}
                          className={linkClass}
                        >
                          Practice Prep Bank question
                        </Link>
                      ) : firstDrill || firstCoding ? null : (
                        <Link href={profilePrepBankHref} className={linkClass}>
                          Practice Prep Bank
                        </Link>
                      )}
                      {firstDrill && (
                        <Link
                          href={interviewDrillHref(hub.profileKey, firstDrill.id)}
                          className={linkClass}
                        >
                          {`Open Interview Drill: ${firstDrill.title}`}
                        </Link>
                      )}
                      {firstCoding && (
                        <Link href={codingChallengeHref(firstCoding.key)} className={linkClass}>
                          {`Practice Coding Lab: ${firstCoding.title}`}
                        </Link>
                      )}
                    </>
                  )}
                  {step.id === "prove-it" && (
                    <>
                      {aiBlocked ? (
                        <Link
                          href={unlockHref}
                          className={linkClass}
                          aria-label={`${unlockLabel} for guided practice`}
                        >
                          {unlockLabel}
                        </Link>
                      ) : (
                        <Link
                          href={learningInterviewHref(
                            hub.profileKey,
                            learningLevel,
                            hub.competency.key,
                          )}
                          className={linkClass}
                        >
                          Start learning interview
                        </Link>
                      )}
                      <Link
                        href={studyWorkspaceFormHref(hub.profileKey, hub.competency.key)}
                        className={linkClass}
                      >
                        Open Study
                      </Link>
                    </>
                  )}
                </div>
              </li>
            ))}
          </ol>
        </CardContent>
      </Card>
    </section>
  );
}
