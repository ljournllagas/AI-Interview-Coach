import Link from "next/link";

import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { formatManilaDate } from "@/lib/dates";
import { progressActivityLabels, progressActivityWeekLabel } from "@/lib/progress/activity";
import type { ProgressActivityView } from "@/lib/progress/types";

export function LearningActivity({ activity }: { activity: ProgressActivityView | null }) {
  const countLines = activity
    ? [
        {
          key: "reviews",
          count: activity.counts.reviews,
          label: `Reviews completed: ${activity.counts.reviews}`,
        },
        {
          key: "lessons",
          count: activity.counts.lessons,
          label: `Lessons completed: ${activity.counts.lessons}`,
        },
        {
          key: "quizAttempts",
          count: activity.counts.quizAttempts,
          label: `Quizzes taken: ${activity.counts.quizAttempts}${
            activity.counts.quizMisses > 0
              ? ` (${activity.counts.quizMisses} with missed questions)`
              : ""
          }`,
        },
        {
          key: "drillRatings",
          count: activity.counts.drillRatings,
          label: `Interview Drills rated: ${activity.counts.drillRatings}`,
        },
        {
          key: "prepBankRatings",
          count: activity.counts.prepBankRatings,
          label: `Prep Bank questions rated: ${activity.counts.prepBankRatings}`,
        },
        {
          key: "glossaryRatings",
          count: activity.counts.glossaryRatings,
          label: `Glossary terms rated: ${activity.counts.glossaryRatings}`,
        },
        {
          key: "practiceDrills",
          count: activity.counts.practiceDrills,
          label: `Practice drills started: ${activity.counts.practiceDrills}`,
        },
        {
          key: "codingAttempts",
          count: activity.counts.codingAttempts,
          label: `Coding Lab attempts: ${activity.counts.codingAttempts}`,
        },
        {
          key: "interviews",
          count: activity.counts.interviews,
          label: `Interviews finished: ${activity.counts.interviews}`,
        },
      ].filter((entry) => entry.count > 0)
    : [];

  return (
    <section aria-label="Learning activity">
      <Card>
        <CardHeader>
          <CardTitle>Learning activity</CardTitle>
          <p className="max-w-prose text-sm text-text-muted">
            {"Your learning actions across all Career Profiles, grouped by week. Activity is not mastery or Proficiency evidence and does not change review scheduling."}
          </p>
        </CardHeader>
        <CardContent>
          {activity === null ? (
            <p
              role="alert"
              className="rounded-field border border-danger/30 bg-danger/5 px-3 py-2 text-sm text-danger"
            >
              {"Couldn't load learning activity. Refresh the page to try again."}
            </p>
          ) : (
            <div className="flex flex-col gap-3">
              <p className="text-sm font-medium text-text-primary">
                {progressActivityWeekLabel(activity.weekStart)}
              </p>
              {activity.counts.total === 0 ? (
                <p className="text-sm text-text-secondary">
                  {"No learning activity logged this week yet. A quick review, study lesson, drill rating or Coding Lab challenge will show up here."}
                </p>
              ) : (
                <>
                  <p className="text-xs text-text-muted">
                    {`${activity.counts.total} ${
                      activity.counts.total === 1 ? "activity" : "activities"
                    } this week.`}
                  </p>
                  <ul
                    aria-label="This week's activity counts"
                    className="grid gap-2 text-sm text-text-secondary sm:grid-cols-2"
                  >
                    {countLines.map((line) => (
                      <li key={line.key}>{line.label}</li>
                    ))}
                  </ul>
                </>
              )}
              <h3 className="text-sm font-medium text-text-primary">Recent activity</h3>
              {activity.timeline.length === 0 ? (
                <p className="text-sm text-text-secondary">
                  {"No recent activity yet. Complete a review item, study lesson, drill, quiz or practice session to start your timeline."}
                </p>
              ) : (
                <ul aria-label="Recent learning activity" className="flex flex-col">
                  {activity.timeline.map((event) => (
                    <li
                      key={event.id}
                      className="border-t border-border py-1.5 first:border-t-0 first:pt-0"
                    >
                      <Link
                        href={event.href}
                        className="tap-link flex min-h-11 flex-wrap items-center justify-between gap-2 rounded-field px-2 text-sm hover:bg-primary-subtle/60 hover:text-primary"
                      >
                        <span className="min-w-0 break-words text-text-secondary">
                          {progressActivityLabels[event.type]}
                        </span>
                        <span className="whitespace-nowrap text-xs text-text-muted">
                          {formatManilaDate(event.occurredAt)}
                        </span>
                      </Link>
                    </li>
                  ))}
                </ul>
              )}
            </div>
          )}
        </CardContent>
      </Card>
    </section>
  );
}
