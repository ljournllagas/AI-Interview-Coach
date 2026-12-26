import type { JobInterview, PlanPractice } from "./types";

export function planHref(id: string): string {
  return `/job-interviews/${encodeURIComponent(id)}`;
}

export function recordHref(id: string): string {
  return `${planHref(id)}/record`;
}

function activeJobId(interview: JobInterview): string | null {
  return interview.jobArchived ? null : interview.jobDescriptionId;
}

/** `from=plan` tells the setup form to leave a saved draft alone. */
export function planInterviewHref(interview: JobInterview, practice: PlanPractice): string {
  const query = new URLSearchParams({
    profile: interview.careerProfileKey,
    level: interview.targetLevel,
    duration: String(practice.durationMinutes),
    mode: practice.mode,
    from: "plan",
  });
  const job = activeJobId(interview);
  if (job) query.set("jd", job);
  if (practice.format) query.set("format", practice.format);
  return `/interviews/new?${query}`;
}

export function prepBriefHref(interview: JobInterview): string | null {
  const job = activeJobId(interview);
  return job
    ? `/job-descriptions/${encodeURIComponent(job)}?profile=${encodeURIComponent(interview.careerProfileKey)}#prep-brief`
    : null;
}

export function daysUntilText(days: number): string {
  if (days === 0) return "today";
  return days === 1 ? "tomorrow" : `in ${days} days`;
}
