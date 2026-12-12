import Link from "next/link";
import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { StatusBadge } from "@/components/documents/status-badge";
import { ConnectingShell } from "@/components/connecting-shell";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { JobDescriptionSummary } from "@/lib/documents/types";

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
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="font-heading text-2xl font-semibold text-text-primary">
          Job descriptions
        </h1>
        <div className="flex items-center gap-2">
          <Link
            href={status === "archived" ? "/job-descriptions" : "/job-descriptions?status=archived"}
            className="rounded-control px-2 py-1 text-sm text-text-secondary hover:bg-primary-subtle hover:text-text-primary"
          >
            {status === "archived" ? "Active" : "Archived"}
          </Link>
          <Link
            href="/job-descriptions/new"
            className="rounded-control border border-border px-3 py-1.5 text-sm text-text-primary hover:bg-primary-subtle"
          >
            New job description
          </Link>
        </div>
      </div>

      <ul className="flex flex-col gap-2">
        {jobs.map((job) => (
          <li key={job.id}>
            <Link
              href={`/job-descriptions/${job.id}`}
              className="flex flex-wrap items-center justify-between gap-3 rounded-card border border-border p-4 hover:bg-primary-subtle"
            >
              <span className="flex flex-col">
                <span className="text-text-primary">{job.title ?? "Untitled job description"}</span>
                {job.company && <span className="text-sm text-text-secondary">{job.company}</span>}
              </span>
              <span className="flex items-center gap-3 text-sm text-text-secondary">
                <span>Version {job.latestVersionNumber}</span>
                <StatusBadge status={job.analysisStatus} />
                <time dateTime={job.updatedAt}>{new Date(job.updatedAt).toLocaleDateString()}</time>
              </span>
            </Link>
          </li>
        ))}
      </ul>
    </div>
  );
}
