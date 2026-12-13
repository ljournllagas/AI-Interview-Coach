import { BriefcaseBusiness, ChevronRight, Plus } from "lucide-react";
import Link from "next/link";
import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { StatusBadge } from "@/components/documents/status-badge";
import { ConnectingShell } from "@/components/connecting-shell";
import { EmptyState } from "@/components/ui/empty-state";
import { PageHeader } from "@/components/ui/page-header";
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

  try {
    jobs = await serverApiJson<JobDescriptionSummary[]>(
      `/api/v1/job-descriptions?status=${status}`,
    );
  } catch (error) {
    // Pages and layouts render concurrently, so this page needs the same two guards.
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;

    throw error;
  }

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Job Descriptions"
        description="Paste a real job description once, then reuse its immutable versions across interviews. Each interview records the version it used."
        actions={
          <>
            <Link
              href={status === "archived" ? "/job-descriptions" : "/job-descriptions?status=archived"}
              className="inline-flex h-11 items-center whitespace-nowrap rounded-[var(--radius-control)] border border-border bg-surface px-3 text-sm text-text-secondary hover:border-border-strong hover:text-text-primary"
            >
              {status === "archived" ? "Show active" : "Show archived"}
            </Link>
            <Link
              href="/job-descriptions/new"
              className="inline-flex h-11 items-center gap-2 whitespace-nowrap rounded-[var(--radius-control)] bg-primary px-3.5 text-sm font-medium text-primary-foreground hover:bg-primary-hover"
            >
              <Plus aria-hidden className="size-4" />
              New job description
            </Link>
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
            <Link
              href={status === "active" ? "/job-descriptions/new" : "/job-descriptions"}
              className="inline-flex h-11 items-center whitespace-nowrap rounded-[var(--radius-control)] border border-border bg-surface px-4 text-sm font-medium text-text-primary hover:border-border-strong hover:bg-primary-subtle"
            >
              {status === "active" ? "Add your first job description" : "Show active job descriptions"}
            </Link>
          }
        />
      ) : (
        <ul aria-label="Job descriptions" className="flex flex-col gap-2">
          {jobs.map((job) => (
            <li key={job.id}>
              <Link
                href={`/job-descriptions/${job.id}`}
                className={cn(
                  "group grid grid-cols-[1fr_auto] items-center gap-x-4 gap-y-2 rounded-[var(--radius-card)] border border-border bg-surface p-4 transition-colors outline-none",
                  "hover:border-border-strong hover:bg-primary-subtle focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] md:grid-cols-[minmax(0,2fr)_auto_auto_auto_auto]",
                )}
              >
                <span className="flex min-w-0 flex-col">
                  <span className="truncate font-medium text-text-primary">
                    {job.title ?? "Untitled job description"}
                  </span>
                  <span className="truncate text-xs text-text-secondary">
                    {job.company ?? "No company set"}
                    <span className="md:hidden"> · Version {job.latestVersionNumber}</span>
                  </span>
                </span>
                <span className="hidden text-xs text-text-secondary md:block">
                  Version {job.latestVersionNumber}
                </span>
                <StatusBadge status={job.analysisStatus} />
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




