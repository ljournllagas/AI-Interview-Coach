import Link from "next/link";

import { buttonVariants, LinkButton } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { competencyHubHref } from "@/lib/career-profiles/links";
import { formatManilaDate } from "@/lib/dates";
import { planInterviewHref, prepBriefHref } from "@/lib/job-interviews/links";
import { daysBetween, isDue } from "@/lib/job-interviews/rows";
import type {
  JobInterviewPlan,
  PlanCompetency,
  PlanDay,
  PlanPractice,
  PlanWeek,
} from "@/lib/job-interviews/types";

import { StatusPrompt } from "./status-prompt";

const dayKinds: Record<PlanDay["kind"], string> = {
  study: "Study",
  review: "Review",
  interview: "Interview day",
};

const linkClass =
  "inline-flex min-h-11 items-center text-sm font-semibold text-primary underline-offset-4 hover:underline";

export function PlanView({
  data,
  practiceHrefs,
}: {
  data: JobInterviewPlan;
  /** The first practice item of each competency, by competency key. */
  practiceHrefs: Record<string, string>;
}) {
  const { interview, today, profileSelected, plan, pastWeeks } = data;
  const prepBrief = prepBriefHref(interview);

  const due = isDue(interview, today);
  const isThisWeek = (week: PlanWeek) => {
    const day = daysBetween(week.weekStart, today);
    return day >= 0 && day < 7;
  };

  const competencyList = (
    competencies: PlanCompetency[],
    withPractice: boolean,
    solidKey?: string,
  ) =>
    competencies.length > 0 && (
      <ul className="flex flex-col gap-2">
        {competencies.map((competency) => {
          const practice =
            withPractice && profileSelected ? practiceHrefs[competency.key] : undefined;
          return (
            <li key={competency.key} className="flex flex-wrap items-center gap-x-4 gap-y-1">
              <span className="min-w-0 font-medium break-words text-text-primary">
                {competency.displayName}
              </span>
              <Link
                href={competencyHubHref(interview.careerProfileKey, competency.key)}
                aria-label={`Study this gap: ${competency.displayName}`}
                className={linkClass}
              >
                Study this gap
              </Link>
              {practice && (
                <Link
                  href={practice}
                  aria-label={`Practice: ${competency.displayName}`}
                  className={
                    competency.key === solidKey ? buttonVariants({ size: "sm" }) : linkClass
                  }
                >
                  Practice
                </Link>
              )}
            </li>
          );
        })}
      </ul>
    );

  const interviewLinks = (practice: PlanPractice[], firstIsSolid: boolean) =>
    practice.length > 0 && (
      <div className="flex flex-wrap gap-2">
        {practice.map((item, index) => (
          <LinkButton
            key={`${item.durationMinutes}-${item.mode}`}
            href={planInterviewHref(interview, item)}
            variant={firstIsSolid && index === 0 ? "default" : "outline"}
            // Buttons do not shrink by default; this label is wider than a card on a phone.
            className="h-auto min-h-11 max-w-full shrink py-2 whitespace-normal"
          >
            Start a {item.durationMinutes}-minute{" "}
            {item.format === "design_round" ? "design round" : "interview"} in{" "}
            {item.mode === "learning" ? "Learning Mode" : "Interview Mode"}
          </LinkButton>
        ))}
      </div>
    );

  /** `current` is the week or the day of today. Its first practice action is the solid one. */
  const actions = (part: PlanWeek | PlanDay, withPractice: boolean, current: boolean) => {
    // "Add the record" is the solid button while it shows.
    const leads = current && profileSelected && !due;
    const solidKey =
      leads && withPractice
        ? part.competencies.find((competency) => practiceHrefs[competency.key])?.key
        : undefined;
    return (
      <>
        {competencyList(part.competencies, withPractice, solidKey)}
        {interviewLinks(part.practice, leads && !solidKey)}
      </>
    );
  };

  return (
    <div className="flex flex-col gap-4">
      {plan.state === "passed" && (
        <p className="text-text-primary">The interview date has passed.</p>
      )}
      <StatusPrompt
        interview={interview}
        due={due}
        className="rounded-panel border border-border bg-surface p-5"
      />
      {plan.state === "closed" && (
        <p className="text-text-secondary">This interview is marked as {interview.status}.</p>
      )}
      {!data.profileActive && (
        <p className="text-text-secondary">This Career Profile is no longer available.</p>
      )}
      {!profileSelected && (plan.state === "long" || plan.state === "short") && (
        <p className="text-text-secondary">Select this Career Profile to practise it.</p>
      )}

      {plan.weeks.map((week, index) => (
        <div key={week.weekStart} className="contents">
          {plan.hiddenWeeks > 0 && index === plan.weeks.length - 1 && (
            <p className="text-sm text-text-muted">
              {plan.hiddenWeeks === 1
                ? "1 week is not shown."
                : `${plan.hiddenWeeks} weeks are not shown.`}
            </p>
          )}
          <section aria-labelledby={`week-${week.weekStart}`}>
            <Card>
              <CardHeader>
                <CardTitle id={`week-${week.weekStart}`}>
                  {isThisWeek(week) && "This week · "}
                  Week of {formatManilaDate(week.weekStart)}
                  {week.review && " · Review"}
                </CardTitle>
              </CardHeader>
              <CardContent className="flex flex-col gap-3">
                {actions(week, true, isThisWeek(week))}
              </CardContent>
            </Card>
          </section>
        </div>
      ))}

      {plan.days.map((day) => (
        <section key={day.date} aria-labelledby={`day-${day.date}`}>
          <Card>
            <CardHeader>
              <CardTitle id={`day-${day.date}`}>
                {[
                  day.date === today ? "Today" : null,
                  dayKinds[day.kind],
                  formatManilaDate(day.date),
                ]
                  .filter(Boolean)
                  .join(" · ")}
              </CardTitle>
            </CardHeader>
            <CardContent className="flex flex-col gap-3">
              {day.prepBrief && prepBrief && (
                <Link href={prepBrief} className={linkClass}>
                  Prep Brief
                </Link>
              )}
              {day.kind === "interview" && !day.prepBrief && day.competencies.length === 0 && (
                <p className="text-text-secondary">Nothing new today. Good luck.</p>
              )}
              {actions(day, day.kind !== "interview", day.date === today)}
            </CardContent>
          </Card>
        </section>
      ))}

      {pastWeeks.length > 0 && (
        <Card>
          <CardHeader>
            <CardTitle>Past weeks</CardTitle>
          </CardHeader>
          <CardContent>
            <ul className="flex flex-col gap-2">
              {pastWeeks.map((week) => (
                <li
                  key={week.weekStart}
                  aria-label={`Week of ${formatManilaDate(week.weekStart)}`}
                  className="flex flex-wrap gap-x-4 gap-y-1 text-text-secondary"
                >
                  <span className="font-medium text-text-primary">
                    Week of {formatManilaDate(week.weekStart)}
                  </span>
                  <span>Learning Activity: {week.activityTotal}</span>
                  <span>Interviews ended: {week.interviewsEnded}</span>
                </li>
              ))}
            </ul>
          </CardContent>
        </Card>
      )}

      <p className="text-sm text-text-muted">
        This plan is a suggestion. It is not a hiring prediction.
      </p>
    </div>
  );
}
