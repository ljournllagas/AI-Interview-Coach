import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { PlanView } from "@/components/job-interviews/plan-view";
import { RetryButton } from "@/components/job-interviews/retry-button";
import { LinkButton } from "@/components/ui/button";
import { PageHeader } from "@/components/ui/page-header";
import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { CareerProfileCompetencies } from "@/lib/career-profiles/types";
import { formatManilaDate } from "@/lib/dates";
import { daysUntilText, recordHref } from "@/lib/job-interviews/links";
import { manilaToday } from "@/lib/job-interviews/rows";
import type { JobInterviewPlan } from "@/lib/job-interviews/types";
import { levelPractice } from "@/lib/progress/level-practice";
import { loadSelfRatedSources } from "@/lib/progress/weak-spot";

const eyebrow = "Interview date plan";

/** The first practice item of each competency; empty when a source cannot be read. */
async function loadPracticeHrefs({
  interview,
}: JobInterviewPlan): Promise<Record<string, string>> {
  const key = encodeURIComponent(interview.careerProfileKey);
  const [detail, bank, sources] = await Promise.all([
    serverApiJson<CareerProfileCompetencies>(`/api/v1/career-profiles/${key}/competencies`).catch(
      () => null,
    ),
    serverApiJson<unknown>(`/api/v1/interview-prep/${key}`).catch(() => null),
    loadSelfRatedSources(serverApiJson),
  ]);
  const rows = levelPractice(
    interview.careerProfileKey,
    interview.targetLevel,
    detail?.competencies,
    sources,
    bank,
  );
  return Object.fromEntries(
    (rows ?? []).flatMap((row) => (row.href ? [[row.competencyKey, row.href]] : [])),
  );
}

export default async function JobInterviewPlanPage({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  const path = (await headers()).get("x-pathname") ?? "/progress";
  const { id } = await params;
  let data: JobInterviewPlan;
  let practiceHrefs: Record<string, string> = {};
  try {
    data = await serverApiJson<JobInterviewPlan>(
      `/api/v1/job-interviews/${encodeURIComponent(id)}/plan`,
    );
    const hasPlan = data.plan.weeks.length > 0 || data.plan.days.length > 0;
    if (hasPlan && data.profileSelected) practiceHrefs = await loadPracticeHrefs(data);
  } catch (error) {
    // Pages and layouts render concurrently, so this page needs the same two guards.
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;

    const notFound = error instanceof ApiError && error.status === 404;
    return (
      <PageHeader
        eyebrow={eyebrow}
        title={notFound ? "Interview date not found" : "Plan not loaded"}
        description={
          notFound ? "This interview date was not found." : "The plan could not be loaded."
        }
        actions={
          notFound ? (
            <LinkButton href="/progress" variant="outline">
              Go to Progress
            </LinkButton>
          ) : (
            <RetryButton />
          )
        }
      />
    );
  }

  const { interview, plan } = data;
  const when = formatManilaDate(interview.interviewDate);
  const upcoming = interview.status === "planned" && plan.daysUntil >= 0;

  const hasRecordPage =
    Boolean(interview.recordedAt) ||
    (interview.status !== "cancelled" && interview.interviewDate <= manilaToday());

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        eyebrow={eyebrow}
        title={interview.label}
        description={[
          interview.careerProfileName,
          upcoming ? `${when}, ${daysUntilText(plan.daysUntil)}` : when,
        ].join(" · ")}
        actions={
          hasRecordPage && (
            <LinkButton href={recordHref(interview.id)} variant="outline">
              Interview record
            </LinkButton>
          )
        }
      />
      <PlanView data={data} practiceHrefs={practiceHrefs} />
    </div>
  );
}
