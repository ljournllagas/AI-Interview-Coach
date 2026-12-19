import { ChevronRight, FileUser } from "lucide-react";
import Link from "next/link";
import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { StatusBadge, analysisStatusWithConsent } from "@/components/documents/status-badge";
import { UploadResume } from "@/components/documents/upload-resume";
import { ConnectingShell } from "@/components/connecting-shell";
import { LinkButton } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import { PageHeader } from "@/components/ui/page-header";
import type { Bootstrap } from "@/lib/api/client";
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
  let bootstrap: Bootstrap | null;

  try {
    [resumes, bootstrap] = await Promise.all([
      serverApiJson<ResumeSummary[]>(`/api/v1/resumes?status=${status}`),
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
        title="Resume"
        description="Upload a PDF or DOCX once. Every version keeps its extracted text and analysis so you can correct it before an interview uses it."
        actions={
          <>
            {(status === "archived" || resumes.length > 0) && (
              <LinkButton
                href={status === "archived" ? "/resumes" : "/resumes?status=archived"}
                variant="outline"
              >
                {status === "archived" ? "Show active" : "Show archived"}
              </LinkButton>
            )}
            {!(status === "active" && resumes.length === 0) && (
              <UploadResume label="Upload resume" emphasis />
            )}
          </>
        }
      />

      {resumes.length > 0 && (
        <p className="text-sm text-text-secondary">
          {`Showing ${status} resumes · ${resumes.length}`}
        </p>
      )}

      {resumes.length === 0 ? (
        <EmptyState
          icon={FileUser}
          title={status === "archived" ? "No archived resume" : "No resume yet"}
          description={
            status === "archived"
              ? "Archived resumes stay linked to the interviews that used them."
              : "Upload a PDF or DOCX so every interview can reuse its latest version."
          }
          className="w-full"
          action={
            status === "active" ? (
              <UploadResume label="Upload resume" emphasis />
            ) : undefined
          }
        />
      ) : (
        <ul aria-label="Resumes" className="flex flex-col gap-2">
          {resumes.map((resume) => (
            <li key={resume.id}>
              <Link
                href={`/resumes/${resume.id}`}
                className="group grid grid-cols-[1fr_auto] items-center gap-x-4 gap-y-2 rounded-panel border border-border bg-surface p-4 transition-colors outline-none hover:border-border-strong hover:bg-primary-subtle focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] md:grid-cols-[minmax(0,2fr)_auto_auto_auto]"
              >
                <span className="flex min-w-0 flex-col">
                  <span className="truncate font-medium text-text-primary">{resume.displayName}</span>
                  <span className="text-xs text-text-secondary">Version {resume.latestVersionNumber}</span>
                </span>
                <StatusBadge
                  status={analysisStatusWithConsent(resume.analysisStatus, consentCurrent)}
                />
                <time dateTime={resume.updatedAt} className="text-xs text-text-muted">
                  {new Date(resume.updatedAt).toLocaleDateString("en-PH", {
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




