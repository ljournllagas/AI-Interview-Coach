import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { RecordForm, RecordReadOnly } from "@/components/job-interviews/record-form";
import { RetryButton } from "@/components/job-interviews/retry-button";
import { LinkButton } from "@/components/ui/button";
import { PageHeader } from "@/components/ui/page-header";
import type { Bootstrap } from "@/lib/api/client";
import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { CareerProfileCompetencies, CareerProfileSummary } from "@/lib/career-profiles/types";
import { formatManilaDate } from "@/lib/dates";
import { planHref } from "@/lib/job-interviews/links";
import { manilaToday } from "@/lib/job-interviews/rows";
import type { InterviewRecord } from "@/lib/job-interviews/types";

const eyebrow = "Interview record";

export default async function JobInterviewRecordPage({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  const path = (await headers()).get("x-pathname") ?? "/progress";
  const { id } = await params;
  let record: InterviewRecord;
  let profiles: CareerProfileSummary[];
  let bootstrap: Bootstrap | null;
  let detail: CareerProfileCompetencies | null;
  try {
    record = await serverApiJson<InterviewRecord>(
      `/api/v1/job-interviews/${encodeURIComponent(id)}/record`,
    );
    // The record stays usable without these: they only fill the lists.
    [profiles, bootstrap, detail] = await Promise.all([
      serverApiJson<CareerProfileSummary[]>("/api/v1/career-profiles").catch(() => []),
      serverApiJson<Bootstrap>("/api/v1/bootstrap").catch(() => null),
      serverApiJson<CareerProfileCompetencies>(
        `/api/v1/career-profiles/${encodeURIComponent(record.careerProfileKey)}/competencies`,
      ).catch(() => null),
    ]);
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
        title={notFound ? "Interview date not found" : "Record not loaded"}
        description={
          notFound ? "This interview date was not found." : "The record could not be loaded."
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

  const selected = new Set(bootstrap?.selectedCareerProfileKeys ?? []);
  const competencies = detail?.competencies ?? [];
  const cancelled = record.status === "cancelled";

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        eyebrow={eyebrow}
        title={record.label}
        description={formatManilaDate(record.interviewDate)}
        actions={
          <LinkButton href={planHref(record.id)} variant="outline">
            Back to plan
          </LinkButton>
        }
      />
      {cancelled ? (
        <>
          <p className="text-text-primary">
            This interview is cancelled, so its record cannot change.
          </p>
          {record.recordedAt && <RecordReadOnly record={record} competencies={competencies} />}
        </>
      ) : record.interviewDate > manilaToday() ? (
        <p className="text-text-primary">The record opens on the interview date.</p>
      ) : (
        <RecordForm
          key={record.id}
          initial={record}
          competencies={competencies}
          profiles={profiles
            .filter((profile) => selected.size === 0 || selected.has(profile.key))
            .map(({ key, displayName }) => ({ key, displayName }))}
        />
      )}
    </div>
  );
}
