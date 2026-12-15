"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";

import { DeleteDialog } from "@/components/deletion/delete-dialog";
import { AnalysisPanel } from "@/components/documents/analysis-panel";
import { InlineName } from "@/components/documents/inline-name";
import { ResumeAnalysisForm } from "@/components/documents/resume-analysis-form";
import { StatusBadge } from "@/components/documents/status-badge";
import { UploadResume } from "@/components/documents/upload-resume";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import type { Bootstrap } from "@/lib/api/client";
import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type {
  CatalogueSkill,
  ResumeAnalysis,
  ResumeDetail as Detail,
} from "@/lib/documents/types";

const jsonHeaders = { "Content-Type": "application/json" };

const extractionMessages: Record<string, string> = {
  NO_TEXT: "We couldn't find any text in this file. Scanned PDFs aren't supported.",
  TOO_LONG: "This resume is too long (over 50 pages or 50,000 characters of text).",
  UNREADABLE: "We couldn't read this file.",
};

function messageFor(caught: unknown): string {
  return caught instanceof ApiError && caught.fieldErrors
    ? (Object.values(caught.fieldErrors).flat()[0] ?? "Couldn't save. Try again.")
    : "Couldn't save. Try again.";
}

export function ResumeDetail({
  initial,
  catalogue,
  aiConsentState,
}: {
  initial: Detail;
  catalogue: CatalogueSkill[];
  aiConsentState: Bootstrap["aiConsentState"];
}) {
  const [resume, setResume] = useState(initial);
  const [text, setText] = useState(initial.latestVersion.extractedText ?? "");
  const [busy, setBusy] = useState<"text" | "status" | null>(null);
  const [error, setError] = useState<string | null>(null);
  const router = useRouter();

  const persisted = async (request: Promise<Detail>) => {
    const detail = await request;
    setResume(detail);
    setText(detail.latestVersion.extractedText ?? "");
  };

  const saveName = async (next: string) => {
    await persisted(
      apiFetch<Detail>(`/api/v1/resumes/${resume.id}`, {
        method: "PUT",
        headers: jsonHeaders,
        body: JSON.stringify({ displayName: next }),
      }),
    );
  };

  const saveText = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setBusy("text");
    setError(null);

    try {
      await persisted(
        apiFetch<Detail>(
          `/api/v1/resumes/${resume.id}/versions/${resume.latestVersion.id}/extracted-text`,
          {
            method: "PUT",
            headers: jsonHeaders,
            body: JSON.stringify({ text }),
          },
        ),
      );
    } catch (caught) {
      setError(messageFor(caught));
    } finally {
      setBusy(null);
    }
  };

  const toggleStatus = async () => {
    const action = resume.status === "archived" ? "restore" : "archive";
    setBusy("status");
    setError(null);

    try {
      await persisted(
        apiFetch<Detail>(`/api/v1/resumes/${resume.id}/${action}`, { method: "POST" }),
      );
    } catch (caught) {
      setError(messageFor(caught));
    } finally {
      setBusy(null);
    }
  };

  const extractionCompleted = resume.latestVersion.extractionStatus === "completed";
  const textDirty = text !== (resume.latestVersion.extractedText ?? "");

  useEffect(() => {
    if (!textDirty) return;
    const warn = (event: BeforeUnloadEvent) => {
      event.preventDefault();
    };
    window.addEventListener("beforeunload", warn);
    return () => window.removeEventListener("beforeunload", warn);
  }, [textDirty]);

  return (
    <div className="flex max-w-4xl flex-col gap-6">
      <Link
        href="/resumes"
        className="tap-link inline-flex min-h-11 items-center text-sm font-medium text-primary hover:underline"
      >
        ← Resume
      </Link>

      <div className="flex flex-col gap-4 border-b border-border pb-6 sm:flex-row sm:items-start sm:justify-between">
        <div className="flex min-w-0 flex-1 flex-col gap-2">
          <h1 className="sr-only">Resume: {resume.displayName ?? "Untitled resume"}</h1>
          <InlineName
            value={resume.displayName}
            placeholder="Untitled resume"
            onSave={saveName}
          />
          <div className="flex flex-wrap items-center gap-3 text-sm text-text-secondary">
            <StatusBadge
              status={
                resume.latestVersion.analysisStatus === "consent_required" &&
                aiConsentState === "current"
                  ? "pending"
                  : resume.latestVersion.analysisStatus
              }
            />
            <span>Version {resume.latestVersion.versionNumber}</span>
            <span className="text-text-muted">
              {resume.latestVersion.originalFileName} ·{" "}
              {(resume.latestVersion.fileSizeBytes / 1024).toFixed(0)} KB
            </span>
          </div>
        </div>

        <div className="flex flex-wrap items-start gap-2">
          <UploadResume label="Upload new version" resumeId={resume.id} />
          <Button variant="outline" disabled={busy !== null} onClick={() => void toggleStatus()}>
            {resume.status === "archived" ? "Restore" : "Archive"}
          </Button>
        </div>
      </div>

      {error && (
        <p role="alert" className="rounded-[var(--radius-control)] border border-danger/30 bg-danger/5 dark:border-danger/50 dark:bg-danger/10 px-3 py-2 text-sm text-danger">
          {error}
        </p>
      )}

      <Card>
        <CardHeader>
          <CardTitle>Extracted text</CardTitle>
        </CardHeader>
        <CardContent>
          {extractionCompleted ? (
            <form onSubmit={saveText} className="flex flex-col gap-3">
              <textarea
                aria-label="Resume text"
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
                </p>
                <div className="flex flex-wrap gap-2">
                  <Button
                    type="button"
                    variant="outline"
                    disabled={busy !== null || !textDirty}
                    onClick={() => setText(resume.latestVersion.extractedText ?? "")}
                  >
                    Discard
                  </Button>
                  <Button type="submit" variant="outline" disabled={busy !== null || !textDirty}>
                    Save extracted text
                  </Button>
                </div>
              </div>
            </form>
          ) : (
            <div className="flex flex-col gap-3">
              <p className="text-sm text-text-secondary">
                {extractionMessages[resume.latestVersion.extractionError ?? ""] ??
                  extractionMessages.UNREADABLE}
              </p>
              <UploadResume label="Upload a new file" resumeId={resume.id} />
            </div>
          )}
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>Analysis</CardTitle>
        </CardHeader>
        <CardContent>
          {textDirty && (
            <p role="status" className="mb-3 rounded-[var(--radius-control)] border border-warning/30 bg-warning/5 px-3 py-2 text-sm text-warning">
              Save or discard the extracted-text changes above before editing the analysis.
            </p>
          )}
          {!textDirty && <AnalysisPanel
            key={resume.latestVersion.id}
            documentPath={`/api/v1/resumes/${resume.id}`}
            version={resume.latestVersion}
            textAvailable={extractionCompleted}
            consentCurrent={aiConsentState === "current"}
            onUpdated={(detail) => {
              const next = detail as Detail;
              setResume(next);
              setText(next.latestVersion.extractedText ?? "");
            }}
            renderForm={(analysis, onChange) => (
              <ResumeAnalysisForm
                analysis={analysis as ResumeAnalysis}
                catalogue={catalogue}
                onChange={onChange as (next: ResumeAnalysis) => void}
              />
            )}
            />}
        </CardContent>
      </Card>

      <div className="flex flex-col gap-2 rounded-[var(--radius-card)] border border-danger/30 bg-danger/5 dark:border-danger/50 dark:bg-danger/10 p-4">
        <p className="text-xs font-semibold tracking-wide text-danger uppercase">Danger zone</p>
        <p className="text-sm text-text-secondary">
          Deleting removes this resume and its original file. This cannot be undone.
        </p>
        <div>
          <DeleteDialog
            path={`/api/v1/resumes/${resume.id}`}
            title="Delete this resume?"
            triggerLabel="Delete this resume"
            confirmLabel="Delete resume"
            body="This deletes the resume and its file. This can't be undone."
            onDeleted={() => router.push("/resumes")}
          />
        </div>
      </div>
    </div>
  );
}

