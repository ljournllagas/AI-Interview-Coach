"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";

import { DeleteDialog } from "@/components/deletion/delete-dialog";
import { AnalysisPanel } from "@/components/documents/analysis-panel";
import { InlineName } from "@/components/documents/inline-name";
import { JobDescriptionAnalysisForm } from "@/components/documents/job-description-analysis-form";
import { StatusBadge } from "@/components/documents/status-badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type {
  CatalogueSkill,
  JobDescriptionAnalysis,
  JobDescriptionDetail as Detail,
} from "@/lib/documents/types";

const jsonHeaders = { "Content-Type": "application/json" };

function messageFor(caught: unknown): string {
  return caught instanceof ApiError && caught.fieldErrors
    ? (Object.values(caught.fieldErrors).flat()[0] ?? "Couldn't save. Try again.")
    : "Couldn't save. Try again.";
}

export function JobDescriptionDetail({
  initial,
  catalogue,
}: {
  initial: Detail;
  catalogue: CatalogueSkill[];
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
    <div className="flex flex-col gap-6">
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div className="flex flex-col gap-2">
          <InlineName
            value={job.title}
            placeholder="Untitled job description"
            onSave={saveTitle}
          />
          <div className="flex items-center gap-3 text-sm text-text-secondary">
            <StatusBadge status={job.latestVersion.analysisStatus} />
            <span>Version {job.latestVersion.versionNumber}</span>
          </div>
        </div>

        <div className="flex flex-wrap items-start gap-2">
          <Button variant="outline" disabled={busy !== null} onClick={() => void toggleStatus()}>
            {job.status === "archived" ? "Restore" : "Archive"}
          </Button>
          <DeleteDialog
            path={`/api/v1/job-descriptions/${job.id}`}
            title="Delete this job description?"
            body="This deletes the job description and its versions. This can't be undone."
            onDeleted={() => router.push("/job-descriptions")}
          />
        </div>
      </div>

      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}

      <Card>
        <CardHeader>
          <CardTitle>Text</CardTitle>
        </CardHeader>
        <CardContent>
          <form onSubmit={saveText} className="flex flex-col gap-3">
            <textarea
              aria-label="Job description text"
              value={text}
              maxLength={50_000}
              rows={12}
              onChange={(event) => setText(event.target.value)}
              className="rounded-control border border-border bg-background px-2 py-1 text-sm text-text-primary"
            />
            <div>
              <Button type="submit" disabled={busy !== null}>
                Save text
              </Button>
            </div>
          </form>
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>Analysis</CardTitle>
        </CardHeader>
        <CardContent>
          <AnalysisPanel
            key={job.latestVersion.updatedAt}
            documentPath={`/api/v1/job-descriptions/${job.id}`}
            version={job.latestVersion}
            textAvailable={job.latestVersion.text.trim().length > 0}
            onUpdated={(detail) => {
              const next = detail as Detail;
              setJob(next);
              setText(next.latestVersion.text);
            }}
            renderForm={(analysis, onChange) => (
              <JobDescriptionAnalysisForm
                analysis={analysis as JobDescriptionAnalysis}
                catalogue={catalogue}
                onChange={onChange as (next: JobDescriptionAnalysis) => void}
              />
            )}
          />
        </CardContent>
      </Card>
    </div>
  );
}
