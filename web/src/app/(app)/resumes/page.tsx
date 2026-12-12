import Link from "next/link";
import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { StatusBadge } from "@/components/documents/status-badge";
import { UploadResume } from "@/components/documents/upload-resume";
import { ConnectingShell } from "@/components/connecting-shell";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { ResumeSummary } from "@/lib/documents/types";

export default async function ResumesPage({
  searchParams,
}: {
  searchParams: Promise<{ status?: string | string[] }>;
}) {
  const path = (await headers()).get("x-pathname") ?? "/resumes";
  const requested = (await searchParams)?.status;
  const status = requested === "archived" ? "archived" : "active";
  let resumes: ResumeSummary[];

  try {
    resumes = await serverApiJson<ResumeSummary[]>(`/api/v1/resumes?status=${status}`);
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
        <h1 className="font-heading text-2xl font-semibold text-text-primary">Resumes</h1>
        <div className="flex flex-wrap items-center gap-2">
          <Link
            href={status === "archived" ? "/resumes" : "/resumes?status=archived"}
            className="rounded-control px-2 py-1 text-sm text-text-secondary hover:bg-primary-subtle hover:text-text-primary"
          >
            {status === "archived" ? "Active" : "Archived"}
          </Link>
          <UploadResume label="Upload resume" />
        </div>
      </div>

      <ul className="flex flex-col gap-2">
        {resumes.map((resume) => (
          <li key={resume.id}>
            <Link
              href={`/resumes/${resume.id}`}
              className="flex flex-wrap items-center justify-between gap-3 rounded-card border border-border p-4 hover:bg-primary-subtle"
            >
              <span className="text-text-primary">{resume.displayName}</span>
              <span className="flex items-center gap-3 text-sm text-text-secondary">
                <span>Version {resume.latestVersionNumber}</span>
                <StatusBadge status={resume.analysisStatus} />
                <time dateTime={resume.updatedAt}>
                  {new Date(resume.updatedAt).toLocaleDateString()}
                </time>
              </span>
            </Link>
          </li>
        ))}
      </ul>
    </div>
  );
}
