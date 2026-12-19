import { BriefcaseBusiness, ChevronRight, Plus } from "lucide-react";
import Link from "next/link";
import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { StatusBadge, analysisStatusWithConsent } from "@/components/documents/status-badge";
import { ConnectingShell } from "@/components/connecting-shell";
import { LinkButton } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import { PageHeader } from "@/components/ui/page-header";
import type { Bootstrap } from "@/lib/api/client";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { JobDescriptionSummary } from "@/lib/documents/types";
import { cn } from "@/lib/utils";

export default async function JobDescriptionsPage({
  searchParams,
}: {
  searchParams: Promise<{ status?: string | string[] }>;
}) {
  const path = (await headers()).get("x-pathname") ?? "/job-descriptions";
  const requested = (await searchParams)?.status;
  const status = requested === "archived" ? "archived" : "active";
  let jobs: JobDescriptionSummary[];
  let bootstrap: Bootstrap | null;

  try {
    [jobs, bootstrap] = await Promise.all([
      serverApiJson<JobDescriptionSummary[]>(`/api/v1/job-descriptions?status=${status}`),
      serverApiJson<Bootstrap>("/api/v1/bootstrap").catch(() => null),
    ]);
  } catch (error) {
    // Pages and layouts render concurrently, so this page needs the same two guards.
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;

    throw error;
  }

  const consentCurrent = bootstrap?.aiConsentState === "current";

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Job Descriptions"
        description="Paste a real job description once, then reuse it across interviews. Each interview keeps the version it used."
        actions={
          <>
            {(status === "archived" || jobs.length > 0) && (
              <LinkButton
                href={status === "archived" ? "/job-descriptions" : "/job-descriptions?status=archived"}
                variant="outline"
              >
                {status === "archived" ? "Show active" : "Show archived"}
              </LinkButton>
            )}
            {!(status === "active" && jobs.length === 0) && (
              <LinkButton href="/job-descriptions/new">
                <Plus aria-hidden className="size-4" />
                New job description
              </LinkButton>
            )}
          </>
        }
      />

      {jobs.length > 0 && (
        <p className="text-sm text-text-secondary">
          {`Showing ${status} job descriptions · ${jobs.length}`}
        </p>
      )}

      {jobs.length === 0 ? (
        <EmptyState
          icon={BriefcaseBusiness}
          title={status === "archived" ? "No archived job descriptions" : "No job descriptions yet"}
          description={
            status === "archived"
              ? "Archived records stay here so past interviews still point at the right version."
              : "Add a target role to tailor competencies, questions and the final report."
          }
          className="w-full"
          action={
            status === "active" ? (
              <LinkButton href="/job-descriptions/new">
                <Plus aria-hidden className="size-4" />
                New job description
              </LinkButton>
            ) : undefined
          }
        />
      ) : (
        <ul aria-label="Job descriptions" className="flex flex-col gap-2">
          {jobs.map((job) => (
            <li key={job.id}>
              <Link
                href={`/job-descriptions/${job.id}`}
                className={cn(
                  "group grid grid-cols-[1fr_auto] items-center gap-x-4 gap-y-2 rounded-panel border border-border bg-surface p-4 transition-colors outline-none",
                  "hover:border-border-strong hover:bg-primary-subtle focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] md:grid-cols-[minmax(0,2fr)_auto_auto_auto_auto]",
                )}
              >
                <span className="col-span-2 flex min-w-0 items-start gap-2 md:col-span-1">
                  <span className="flex min-w-0 flex-col">
                    <span className="line-clamp-2 font-medium text-text-primary">
                      {job.title ?? "Untitled job description"}
                    </span>
                    <span className="truncate text-xs text-text-secondary">
                      {job.company ?? "No company set"}
                      <span className="md:hidden"> · Version {job.latestVersionNumber}</span>
                    </span>
                  </span>
                  <ChevronRight
                    aria-hidden
                    className="mt-0.5 size-4 shrink-0 text-text-muted transition-colors group-hover:text-primary md:hidden"
                  />
                </span>
                <span className="hidden text-xs text-text-secondary md:block">
                  Version {job.latestVersionNumber}
                </span>
                <span className="justify-self-start">
                  <StatusBadge status={analysisStatusWithConsent(job.analysisStatus, consentCurrent)} />
                </span>
                <time dateTime={job.updatedAt} className="text-xs text-text-muted">
                  {new Date(job.updatedAt).toLocaleDateString("en-PH", {
                    dateStyle: "medium",
                    timeZone: "Asia/Manila",
                  })}
                </time>
                <span className="hidden text-text-muted md:block" aria-hidden>
                  <ChevronRight className="size-4 transition-colors group-hover:text-primary" />
                </span>
              </Link>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}




