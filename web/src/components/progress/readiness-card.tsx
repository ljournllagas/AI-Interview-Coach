import { ChevronRight } from "lucide-react";
import Link from "next/link";

import { levelName } from "@/components/drills/level-gap";
import { LinkButton } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { StatusPill } from "@/components/ui/status-pill";
import { learningLevels, type LearningLevel } from "@/lib/career-profiles/types";
import type { ReadinessRequirement, ReadinessView } from "@/lib/progress/types";
import { cn } from "@/lib/utils";

const labels: Record<ReadinessRequirement["key"], string> = {
  interviews: "Assessed Interviews",
  score: "Score",
  coverage: "Coverage",
  weak_skills: "Weak skills",
  behavioral: "Behavioral answers",
};

const states = {
  met: { label: "Met", tone: "success" },
  not_met: { label: "Not met", tone: "warning" },
  no_data: { label: "No data", tone: "neutral" },
} as const;

function valueText({ key, current, target, clearParts }: ReadinessRequirement): string {
  const format = (value: number) =>
    key === "score" ? value.toFixed(1) : key === "coverage" ? `${value}%` : `${value}`;

  if (current === null) return `Target ${format(target)}`;
  if (key === "weak_skills") return `${current} weak, target ${target}`;

  const value = `${format(current)} of ${format(target)}`;

  return clearParts === null
    ? value
    : `${value} · ${clearParts} of 4 parts clear in the newest answer`;
}

function nextStep(
  { action }: ReadinessRequirement,
  profileKey: string,
  level: LearningLevel,
): { text: string; href: string } | null {
  if (!action) return null;

  const query = new URLSearchParams({ profile: profileKey, level, mode: "interview" });
  const start = () => `/interviews/new?${query.toString()}`;
  const forCompetency = () => {
    if (action.competencyKey) query.set("competency", action.competencyKey);
    return start();
  };

  switch (action.type) {
    case "interview": {
      const name = levelName(level).toLowerCase();
      return { text: `Complete ${level === "architect" ? "an" : "a"} ${name} Interview`, href: start() };
    }
    case "practice_dimension":
      return { text: `Practice ${action.dimensionName}`, href: `/interviews/${action.interviewId}` };
    case "competency_evidence":
      return { text: `Get evidence for ${action.competencyName}`, href: forCompetency() };
    case "competency_practice":
      return { text: `Practice ${action.competencyName}`, href: forCompetency() };
    case "behavioral_interview":
      query.set("duration", "30");
      return { text: "Do an Interview of 30 minutes or more", href: start() };
  }
}

/** The requirements for one profile at one level. It never states an overall score. */
export function ReadinessCard({ view, level }: { view: ReadinessView; level: LearningLevel }) {
  const summary =
    view.state === "not_enough_evidence"
      ? "Not enough evidence yet"
      : view.state === "all_met"
        ? "All requirements met"
        : `${view.met} of ${view.total} requirements met`;

  const requirements = (
    <>
      <nav aria-label="Readiness level" className="flex flex-wrap gap-2">
        {learningLevels.map(({ value, label }) => (
          <Link
            key={value}
            href={`/progress?profile=${encodeURIComponent(view.careerProfileKey)}&level=${value}`}
            scroll={false}
            aria-current={value === level ? "true" : undefined}
            className={cn(
              "inline-flex min-h-11 items-center rounded-full border px-3.5 text-sm transition-colors",
              value === level
                ? "border-primary bg-primary-subtle font-semibold text-primary shadow-[inset_0_0_0_1px_var(--color-primary)]"
                : "border-border bg-surface text-text-secondary hover:border-border-strong hover:text-text-primary",
            )}
          >
            {label}
          </Link>
        ))}
      </nav>
      <ul aria-label="Requirements" className="flex flex-col">
        {view.requirements.map((requirement) => {
          const state = states[requirement.state];
          const step = nextStep(requirement, view.careerProfileKey, level);

          return (
            <li
              key={requirement.key}
              className="flex flex-col gap-1 border-t border-border py-3 last:pb-0"
            >
              <div className="flex flex-wrap items-center gap-2">
                <span className="font-medium text-text-primary">{labels[requirement.key]}</span>
                <StatusPill tone={state.tone}>{state.label}</StatusPill>
              </div>
              <p className="text-sm text-text-secondary">{valueText(requirement)}</p>
              {step && (
                <LinkButton
                  href={step.href}
                  variant="link"
                  size="sm"
                  className="h-auto min-h-11 w-fit max-w-full justify-start px-0 text-left break-words whitespace-normal"
                >
                  {step.text}
                </LinkButton>
              )}
            </li>
          );
        })}
      </ul>
    </>
  );

  return (
    <Card>
      <CardHeader>
        <CardTitle>Interview readiness</CardTitle>
        <p className="font-medium text-text-primary">{summary}</p>
        <p className="max-w-prose text-sm leading-relaxed text-text-secondary">
          Built from your assessed Interviews and drills at this level in the last{" "}
          {view.windowDays} days. It is not a hiring prediction.
        </p>
        {view.rubricChanged && (
          <p className="max-w-prose text-sm leading-relaxed text-text-secondary">
            This profile has a new rubric. Interviews scored with the old rubric do not count.
          </p>
        )}
      </CardHeader>
      <CardContent className="flex flex-col gap-3">
        {view.state === "not_enough_evidence" ? (
          <details className="group/requirements">
            <summary className="tap-link inline-flex min-h-11 cursor-pointer list-none items-center gap-1.5 rounded-field text-sm font-medium text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]">
              <ChevronRight
                aria-hidden
                className="size-4 shrink-0 transition-transform group-open/requirements:rotate-90"
              />
              See the requirements
            </summary>
            <div className="flex flex-col gap-3 pt-2">{requirements}</div>
          </details>
        ) : (
          requirements
        )}
      </CardContent>
    </Card>
  );
}
