"use client";

import Link from "next/link";
import { useEffect, useId, useState } from "react";

import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import {
  codingChallengeHref,
  glossaryCompetencyHref,
  interviewDrillHref,
  learningInterviewHref,
  prepBankQuestionHref,
  studyWorkspaceFormHref,
} from "@/lib/career-profiles/links";
import {
  guidedPathStorageKey,
  readGuidedPathChecks,
  writeGuidedPathChecks,
} from "@/lib/career-profiles/guided-path-progress";
import { learningLevels, type CompetencyHubView, type LearningLevel } from "@/lib/career-profiles/types";
import { levelDistance } from "@/lib/drills/drill-levels";
import { cn } from "@/lib/utils";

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

// A drill title can be wider than a phone, so the label wraps.
const solidClass = cn(
  buttonVariants({ size: "sm" }),
  "h-auto min-h-11 max-w-full shrink py-2 whitespace-normal",
);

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

/** Steps whose evidence the hub already carries; these check themselves and cannot be unchecked. */
function evidenceSteps(hub: CompetencyHubView): Set<GuidedStep["id"]> {
  const steps = new Set<GuidedStep["id"]>();
  if (hub.mastery.drillEvidenceCount > 0 || hub.mastery.codingEvidenceCount > 0) {
    steps.add("recall-practice");
  }
  if (hub.mastery.interviewEvidenceCount > 0 || hub.studyWorkspaces.length > 0) {
    steps.add("prove-it");
  }

  return steps;
}

export function GuidedPath({
  hub,
  learningLevel,
  aiBlocked,
  blockers,
  account,
}: {
  hub: CompetencyHubView;
  learningLevel: LearningLevel;
  aiBlocked: boolean;
  blockers: { needsKey: boolean; needsConsent: boolean };
  /** The signed-in email; without it the checks stay in this page only. */
  account?: string | null;
}) {
  const [duration, setDuration] = useState<GuidedDuration>(10);
  const [checked, setChecked] = useState<Record<string, boolean>>({});
  const instanceId = useId();
  const storageKey = account ? guidedPathStorageKey(account, hub.profileKey, hub.competency.key) : null;
  const fromEvidence = evidenceSteps(hub);
  const completed = (id: GuidedStep["id"]) => fromEvidence.has(id) || Boolean(checked[id]);

  useEffect(() => {
    if (!storageKey) return;
    const saved = readGuidedPathChecks(storageKey);
    if (saved.length === 0) return;
    // Saved checks are only readable in the browser, after hydration.
    // eslint-disable-next-line react-hooks/set-state-in-effect
    setChecked(Object.fromEntries(saved.map((id) => [id, true])));
  }, [storageKey]);

  const toggleStep = (id: GuidedStep["id"], value: boolean) => {
    setChecked((previous) => {
      const next = { ...previous, [id]: value };
      if (storageKey) {
        writeGuidedPathChecks(
          storageKey,
          Object.keys(next).filter((key) => next[key]),
        );
      }
      return next;
    });
  };

  const visibleSteps = GUIDED_STEPS.filter((step) => duration >= step.visibleFrom);
  const nextStep = visibleSteps.find((step) => !completed(step.id)) ?? null;
  // The one solid action of the hub belongs to the next step.
  const mainClass = (id: GuidedStep["id"]) => (id === nextStep?.id ? solidClass : linkClass);
  const levelLabel = learningLevels.find((entry) => entry.value === learningLevel)?.label ?? learningLevel;
  const firstPrep =
    hub.prepQuestions.find((item) => item.level === learningLevel) ?? hub.prepQuestions[0];
  // The drill closest to the chosen level; the first one wins a tie.
  const firstDrill = hub.drills.reduce<(typeof hub.drills)[number] | undefined>(
    (best, drill) =>
      best && levelDistance(best.id, learningLevel) <= levelDistance(drill.id, learningLevel)
        ? best
        : drill,
    undefined,
  );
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
            {storageKey
              ? "Pick a session length and work down the steps; practice you have already done is checked for you, and your checks are saved in this browser."
              : "Pick a session length and work down the steps; practice you have already done is checked for you, and your checks stay on this page only."}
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
                className="flex flex-col border-t border-border pt-3 first:border-t-0 first:pt-0 lg:flex-row lg:items-start lg:justify-between lg:gap-4"
              >
                <div className="flex min-w-0 flex-col lg:flex-1">
                  <label
                    htmlFor={`${instanceId}-${step.id}`}
                    className="inline-flex min-h-11 min-w-11 cursor-pointer items-center gap-2 self-start font-heading text-sm font-semibold text-text-primary"
                  >
                    <input
                      type="checkbox"
                      id={`${instanceId}-${step.id}`}
                      checked={completed(step.id)}
                      disabled={fromEvidence.has(step.id)}
                      aria-describedby={
                        fromEvidence.has(step.id) ? `${instanceId}-${step.id}-evidence` : undefined
                      }
                      onChange={(event) => toggleStep(step.id, event.target.checked)}
                      className="size-4 shrink-0 accent-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary disabled:cursor-default"
                    />
                    <span>{step.title}</span>
                  </label>
                  {fromEvidence.has(step.id) && (
                    <p
                      id={`${instanceId}-${step.id}-evidence`}
                      className="text-xs font-medium text-success"
                    >
                      Done from your practice history
                    </p>
                  )}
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
                        Study opens with this topic ready. Nothing is created until you choose to start.
                        Interview practice needs a Gemini API key and current AI consent.
                      </p>
                    </div>
                  )}
                </div>
                {/* Links share the title row: both start at the top and are 44px high. */}
                <div className="flex flex-wrap items-start gap-x-4 lg:justify-end">
                  {step.id === "know-target" && (
                    <a href="#hub-target-expectation" className={mainClass(step.id)}>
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
                          className={mainClass(step.id)}
                        >
                          Open Prep Bank question
                        </Link>
                      ) : (
                        <Link href={profilePrepBankHref} className={mainClass(step.id)}>
                          Open Prep Bank
                        </Link>
                      )}
                    </>
                  )}
                  {step.id === "check-terms" && (
                    <Link
                      href={glossaryCompetencyHref(hub.profileKey, hub.competency.key)}
                      className={mainClass(step.id)}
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
                          className={mainClass(step.id)}
                        >
                          Practice Prep Bank question
                        </Link>
                      ) : firstDrill || firstCoding ? null : (
                        <Link href={profilePrepBankHref} className={mainClass(step.id)}>
                          Practice Prep Bank
                        </Link>
                      )}
                      {firstDrill && (
                        <Link
                          href={interviewDrillHref(hub.profileKey, firstDrill.id)}
                          className={firstPrep ? linkClass : mainClass(step.id)}
                        >
                          {`Open Interview Drill: ${firstDrill.title}`}
                        </Link>
                      )}
                      {firstCoding && (
                        <Link
                          href={codingChallengeHref(firstCoding.key)}
                          className={firstPrep || firstDrill ? linkClass : mainClass(step.id)}
                        >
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
                          className={mainClass(step.id)}
                        >
                          Start learning interview
                        </Link>
                      )}
                      <Link
                        href={studyWorkspaceFormHref(hub.profileKey, hub.competency.key)}
                        className={aiBlocked ? mainClass(step.id) : linkClass}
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
