"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";

import { DeleteDialog } from "@/components/deletion/delete-dialog";
import { AnalysisPanel } from "@/components/documents/analysis-panel";
import { InlineName } from "@/components/documents/inline-name";
import { JobDescriptionAnalysisForm } from "@/components/documents/job-description-analysis-form";
import { StatusBadge, analysisStatusWithConsent } from "@/components/documents/status-badge";
import { PrepBriefPanel } from "@/components/prep-briefs/prep-brief-panel";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { StatusPill } from "@/components/ui/status-pill";
import type { Bootstrap } from "@/lib/api/client";
import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import { useUnsavedChanges } from "@/lib/use-unsaved-changes";
import type {
  CatalogueSkill,
  JobDescriptionAnalysis,
  JobDescriptionDetail as Detail,
} from "@/lib/documents/types";
import type {
  PrepBriefProfileOption,
  PrepBriefResumeOption,
} from "@/lib/prep-briefs/types";

const jsonHeaders = { "Content-Type": "application/json" };

function messageFor(caught: unknown): string {
  return caught instanceof ApiError && caught.fieldErrors
    ? (Object.values(caught.fieldErrors).flat()[0] ?? "Couldn't save. Try again.")
    : "Couldn't save. Try again.";
}

export function JobDescriptionDetail({
  initial,
  catalogue,
  aiConsentState,
  profiles = [],
  resumes = [],
  primaryCareerProfileKey = null,
  children,
}: {
  initial: Detail;
  catalogue: CatalogueSkill[];
  aiConsentState: Bootstrap["aiConsentState"];
  profiles?: PrepBriefProfileOption[];
  resumes?: PrepBriefResumeOption[];
  primaryCareerProfileKey?: string | null;
  /** Cards that follow the Prep Brief. */
  children?: React.ReactNode;
}) {
  const [job, setJob] = useState(initial);
  const [text, setText] = useState(initial.latestVersion.text);
  const [busy, setBusy] = useState<"text" | "status" | null>(null);
  const [error, setError] = useState<string | null>(null);
  const router = useRouter();

  const persisted = async (request: Promise<Detail>) => {
    const detail = await request;
    setJob(detail);
    setText(detail.latestVersion.text);
  };

  const saveTitle = async (next: string) => {
    await persisted(
      apiFetch<Detail>(`/api/v1/job-descriptions/${job.id}`, {
        method: "PUT",
        headers: jsonHeaders,
        body: JSON.stringify({ title: next }),
      }),
    );
  };

  const saveText = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setBusy("text");
    setError(null);

    try {
      await persisted(
        apiFetch<Detail>(`/api/v1/job-descriptions/${job.id}`, {
          method: "PUT",
          headers: jsonHeaders,
          body: JSON.stringify({ text }),
        }),
      );
    } catch (caught) {
      setError(messageFor(caught));
    } finally {
      setBusy(null);
    }
  };

  const textDirty = text !== job.latestVersion.text;
  const consentCurrent = aiConsentState === "current";
  const analysisStatus = analysisStatusWithConsent(job.latestVersion.analysisStatus, consentCurrent);

  useUnsavedChanges(textDirty);

  const toggleStatus = async () => {
    const action = job.status === "archived" ? "restore" : "archive";
    setBusy("status");
    setError(null);

    try {
      await persisted(
        apiFetch<Detail>(`/api/v1/job-descriptions/${job.id}/${action}`, { method: "POST" }),
      );
    } catch (caught) {
      setError(messageFor(caught));
    } finally {
      setBusy(null);
    }
  };

  return (
    <div className="flex max-w-4xl flex-col gap-6">
      <Link
        href="/job-descriptions"
        className="tap-link inline-flex min-h-11 items-center text-sm font-medium text-primary hover:underline"
      >
        ← Job Descriptions
      </Link>

      <div className="flex flex-col gap-4 border-b border-border pb-6 sm:flex-row sm:items-start sm:justify-between">
        <div className="flex min-w-0 flex-1 flex-col gap-2">
          <InlineName
            value={job.title}
            placeholder="Untitled job"
            headingPrefix="Job description: "
            onSave={saveTitle}
          />
          <div className="flex flex-wrap items-center gap-3 text-sm text-text-secondary">
            {job.status === "archived" && <StatusPill tone="neutral">Archived</StatusPill>}
            {analysisStatus === "consent_required" ? (
              <Link
                href="/settings#privacy"
                className="rounded-full outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]"
              >
                <StatusBadge status="consent_required" />
              </Link>
            ) : (
              <StatusBadge status={analysisStatus} />
            )}
            <span>Version {job.latestVersion.versionNumber}</span>
            {job.company && <span className="text-text-muted">{job.company}</span>}
          </div>
        </div>

        <div className="flex flex-wrap items-start gap-2">
          <Button variant="outline" disabled={busy !== null} onClick={() => void toggleStatus()}>
            {job.status === "archived" ? "Restore" : "Archive"}
          </Button>
        </div>
      </div>

      {error && (
        <p role="alert" className="rounded-field border border-danger/30 bg-danger/5 dark:border-danger/50 dark:bg-danger/10 px-3 py-2 text-sm text-danger">
          {error}
        </p>
      )}

      <Card>
        <CardHeader>
          <CardTitle>Job description text</CardTitle>
        </CardHeader>
        <CardContent>
          <form onSubmit={saveText} className="flex flex-col gap-3">
            <textarea
              aria-label="Job description text"
              value={text}
              maxLength={50_000}
              rows={12}
              onChange={(event) => setText(event.target.value)}
              className="field-textarea"
            />
            <div className="sticky bottom-0 z-10 flex flex-wrap items-center justify-between gap-3 bg-surface/95 py-2">
              <p className="text-xs text-text-muted">
                {text.length.toLocaleString("en-US")} / 50,000 characters
                {textDirty && <span className="ml-2 font-medium text-warning">Unsaved changes</span>}
                {!textDirty && busy === null && (
                  <span className="ml-2">Nothing to save yet</span>
                )}
              </p>
              <div className="flex flex-wrap gap-2">
                <Button
                  type="button"
                  variant="outline"
                  disabled={busy !== null || !textDirty}
                  onClick={() => setText(job.latestVersion.text)}
                >
                  Discard
                </Button>
                <Button type="submit" disabled={busy !== null || !textDirty}>
                  Save description text
                </Button>
              </div>
            </div>
          </form>
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>Analysis</CardTitle>
        </CardHeader>
        <CardContent>
          {textDirty && (
            <p role="status" className="mb-3 rounded-field border border-warning/30 bg-warning/5 px-3 py-2 text-sm text-warning">
              Save or discard the text changes above before editing the analysis. The two edits are
              saved separately.
            </p>
          )}
          {!textDirty && <AnalysisPanel
            key={job.latestVersion.id}
            documentPath={`/api/v1/job-descriptions/${job.id}`}
            version={job.latestVersion}
            textAvailable={job.latestVersion.text.trim().length > 0}
            consentCurrent={consentCurrent}
            onUpdated={(detail) => {
              const next = detail as Detail;
              setJob(next);
              setText(next.latestVersion.text);
            }}
            renderForm={(analysis, onChange) => (
              <JobDescriptionAnalysisForm
                analysis={analysis as JobDescriptionAnalysis}
                catalogue={catalogue}
                fallbackTitle={job.title}
                fallbackCompany={job.company}
                onChange={onChange as (next: JobDescriptionAnalysis) => void}
              />
            )}
            />}
        </CardContent>
      </Card>

      <PrepBriefPanel
        jobDescriptionId={job.id}
        jobVersionId={job.latestVersion.id}
        jobAnalysisUpdatedAt={job.latestVersion.updatedAt}
        jobAnalysisStatus={job.latestVersion.analysisStatus}
        jobTitle={job.title ?? ""}
        jobCompany={job.company ?? ""}
        textDirty={textDirty}
        aiConsentState={aiConsentState}
        profiles={profiles}
        resumes={resumes}
        primaryCareerProfileKey={primaryCareerProfileKey}
      />

      {children}

      <div className="flex flex-col gap-2 rounded-panel border border-danger/30 bg-danger/5 dark:border-danger/50 dark:bg-danger/10 p-4">
        <p className="text-xs font-semibold tracking-wide text-danger uppercase">Danger zone</p>
        <p className="text-sm text-text-secondary">
          Deleting removes this job description and all of its versions. This cannot be undone.
        </p>
        <div>
          <DeleteDialog
            path={`/api/v1/job-descriptions/${job.id}`}
            title="Delete this job description?"
            triggerLabel="Delete this job description"
            confirmLabel="Delete job description"
            body="This deletes the job description, its versions and its interview dates. The records of those dates (result, notes, questions and answers) and the practice drills made from them, with their feedback, are deleted too. This can't be undone."
            onDeleted={() => router.push("/job-descriptions")}
          />
        </div>
      </div>
    </div>
  );
}
