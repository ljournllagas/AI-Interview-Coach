"use client";

import Link from "next/link";
import { useState } from "react";

import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type { AnalysisStatus } from "@/lib/documents/types";

type AnalysedVersion = {
  id: string;
  analysis: unknown;
  analysisStatus: AnalysisStatus;
  analysisEdited: boolean;
};

type DetailLike = { latestVersion: { analysis: unknown } };

const jsonHeaders = { "Content-Type": "application/json" };

/**
 * The analysis states of R23, shared by job descriptions and resumes. It only
 * knows the document's own path and version, so both detail pages use it as is.
 */
export function AnalysisPanel({
  documentPath,
  version,
  textAvailable,
  renderForm,
  onUpdated,
}: {
  documentPath: string;
  version: AnalysedVersion;
  textAvailable: boolean;
  renderForm: (analysis: unknown, onChange: (next: unknown) => void) => React.ReactNode;
  onUpdated: (detail: unknown) => void;
}) {
  const [draft, setDraft] = useState(version.analysis);
  const [busy, setBusy] = useState<"save" | "analyze" | null>(null);
  const [confirming, setConfirming] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const runAnalysis = async (force: boolean) => {
    setBusy("analyze");
    setError(null);

    try {
      const detail = await apiFetch<DetailLike>(`${documentPath}/analyze`, {
        method: "POST",
        headers: jsonHeaders,
        body: JSON.stringify({ force }),
      });
      setDraft(detail.latestVersion.analysis);
      onUpdated(detail);
    } catch {
      // A failed re-analysis leaves the existing analysis and its form in place.
      if (force) setError("Re-analysis failed. Your current analysis is unchanged.");
    } finally {
      setBusy(null);
    }
  };

  const save = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setBusy("save");
    setError(null);

    try {
      const detail = await apiFetch<DetailLike>(`${documentPath}/versions/${version.id}/analysis`, {
        method: "PUT",
        headers: jsonHeaders,
        body: JSON.stringify(draft),
      });
      setDraft(detail.latestVersion.analysis);
      onUpdated(detail);
    } catch (caught) {
      const fieldError =
        caught instanceof ApiError ? Object.values(caught.fieldErrors ?? {}).flat()[0] : undefined;
      setError(
        fieldError ? `Couldn't save the analysis. ${fieldError}` : "Couldn't save. Try again.",
      );
    } finally {
      setBusy(null);
    }
  };

  if (version.analysisStatus === "completed") {
    return (
      <>
        <form onSubmit={save} className="flex flex-col gap-4">
          {error && (
            <p role="alert" className="text-sm text-danger">
              {error}
            </p>
          )}

          {renderForm(draft, setDraft)}

          <div className="flex gap-2">
            <Button type="submit" disabled={busy !== null}>
              {busy === "save" ? "Saving…" : "Save"}
            </Button>
            <Button
              type="button"
              variant="outline"
              disabled={busy !== null}
              onClick={() => {
                if (version.analysisEdited) {
                  setConfirming(true);
                } else {
                  void runAnalysis(true);
                }
              }}
            >
              {busy === "analyze" ? "Analysing…" : "Re-analyse"}
            </Button>
          </div>
        </form>

        {version.analysisEdited && (
          <Dialog
            open={confirming}
            onOpenChange={(open) => {
              if (!open) setConfirming(false);
            }}
          >
            <DialogContent showCloseButton={false}>
              <DialogHeader>
                <DialogTitle>Re-analyse</DialogTitle>
              </DialogHeader>
              <p className="text-text-secondary">This replaces your edits.</p>
              <DialogFooter>
                <Button type="button" variant="outline" onClick={() => setConfirming(false)}>
                  Cancel
                </Button>
                <Button
                  type="button"
                  onClick={() => {
                    setConfirming(false);
                    void runAnalysis(true);
                  }}
                >
                  Re-analyse
                </Button>
              </DialogFooter>
            </DialogContent>
          </Dialog>
        )}
      </>
    );
  }

  const retryButton = (
    <div>
      <Button disabled={busy !== null} onClick={() => void runAnalysis(false)}>
        {busy !== null ? "Analysing…" : "Retry"}
      </Button>
    </div>
  );

  if (version.analysisStatus === "consent_required") {
    return (
      <div className="flex flex-col gap-3 text-sm text-text-secondary">
        <p>
          Turn on AI features in <Link href="/settings">Settings</Link> to analyse this document.
        </p>
        {retryButton}
      </div>
    );
  }

  const message =
    version.analysisStatus === "failed"
      ? "Analysis failed."
      : textAvailable
        ? "Analysis didn't finish."
        : null;

  if (!message) return null;

  return (
    <div className="flex flex-col gap-3 text-sm text-text-secondary">
      <p>{message}</p>
      {retryButton}
    </div>
  );
}
