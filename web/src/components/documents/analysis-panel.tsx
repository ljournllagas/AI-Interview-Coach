"use client";

import { useEffect, useState } from "react";
import Link from "next/link";

import { AiTierNotice, AiUnavailableNotice } from "@/components/ai/ai-unavailable-notice";
import { useAiAccess } from "@/components/ai/ai-access-provider";
import { Button, LinkButton } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { aiErrorMessage, aiErrorAction, isKeyStateError } from "@/lib/api/ai-errors";
import { apiFetch, getBootstrap } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type { AnalysisStatus } from "@/lib/documents/types";
import { useUnsavedChanges } from "@/lib/use-unsaved-changes";

type AnalysedVersion = {
  id: string;
  analysis: unknown;
  analysisStatus: AnalysisStatus;
  analysisEdited: boolean;
};

type DetailLike = {
  latestVersion: { analysis: unknown; analysisStatus: AnalysisStatus };
};

const jsonHeaders = { "Content-Type": "application/json" };

/**
 * The analysis states of R23, shared by job descriptions and resumes. It only
 * knows the document's own path and version, so both detail pages use it as is.
 */
export function AnalysisPanel({
  documentPath,
  version,
  textAvailable,
  consentCurrent,
  renderForm,
  onUpdated,
}: {
  documentPath: string;
  version: AnalysedVersion;
  textAvailable: boolean;
  consentCurrent: boolean;
  renderForm: (analysis: unknown, onChange: (next: unknown) => void) => React.ReactNode;
  onUpdated: (detail: unknown) => void;
}) {
  const [draft, setDraft] = useState(version.analysis);
  const [saved, setSaved] = useState(version.analysis);
  const [busy, setBusy] = useState<"save" | "analyze" | null>(null);
  const [confirming, setConfirming] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const { aiAccess, refreshAiAccess } = useAiAccess();
  const aiBlocked = !aiAccess.aiAvailable;
  const dirty = JSON.stringify(draft) !== JSON.stringify(saved);

  useUnsavedChanges(dirty);

  const runAnalysis = async (force: boolean) => {
    if (aiBlocked) return;
    setBusy("analyze");
    setError(null);

    try {
      const detail = await apiFetch<DetailLike>(`${documentPath}/analyze`, {
        method: "POST",
        headers: jsonHeaders,
        body: JSON.stringify({ force }),
      });
      setDraft(detail.latestVersion.analysis);
      setSaved(detail.latestVersion.analysis);
      onUpdated(detail);

      // The API records a provider failure as a failed analysis, not an HTTP error.
      if (detail.latestVersion.analysisStatus === "failed") {
        setError("Analysis still failed. Your text is saved; try again later.");
      } else if (detail.latestVersion.analysisStatus === "consent_required") {
        setError("Turn on AI features in Settings, then try again.");
      }
    } catch (caught) {
      const action = aiErrorAction(caught);
      if (isKeyStateError(caught)) void refreshAiAccess();
      // A failed re-analysis leaves the existing analysis and its form in place.
      if (force && !action) {
        setError("Re-analysis failed. Your current analysis is unchanged.");
      } else {
        setError(
          aiErrorMessage(
            caught,
            version.analysisStatus === "consent_required" && !consentCurrent
              ? "Turn on AI features in Settings, then try again."
              : "Analysis failed. Try again.",
          ),
        );
      }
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
      setSaved(detail.latestVersion.analysis);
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
          {aiBlocked && <AiUnavailableNotice feature="analysis" compact />}
          {!aiBlocked && <AiTierNotice />}
          {error && (
            <p role="alert" className="text-sm text-danger">
              {error}
            </p>
          )}

          {renderForm(draft, setDraft)}

          <div className="flex flex-wrap items-center gap-3">
            <Button type="submit" disabled={busy !== null || !dirty}>
              {busy === "save" ? "Saving…" : "Save analysis"}
            </Button>
            <Button
              type="button"
              variant="outline"
              disabled={busy !== null || aiBlocked}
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
            {dirty && (
              <span className="text-xs font-medium text-warning">Unsaved changes</span>
            )}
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
              <DialogDescription className="text-text-secondary">This replaces your edits and uses AI budget. Re-analysis is not instant.</DialogDescription>
              <DialogFooter>
                <Button type="button" variant="outline" onClick={() => setConfirming(false)}>
                  Cancel
                </Button>
                <Button
                  type="button"
                  disabled={aiBlocked}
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

  const errorNotice = error && (
    <p role="alert" className="text-sm text-danger">
      {error}
    </p>
  );

  const retryButton = (
    <div>
      <Button disabled={busy !== null || aiBlocked} onClick={() => void runAnalysis(false)}>
        {busy !== null ? "Analysing…" : "Retry"}
      </Button>
    </div>
  );

  if (version.analysisStatus === "consent_required" && consentCurrent) {
    // The stored status is a snapshot; consent was granted after it was written.
    return (
      <div className="flex flex-col gap-3 text-sm text-text-secondary">
        {aiBlocked && <AiUnavailableNotice feature="analysis" compact />}
        {!aiBlocked && <AiTierNotice />}
        {errorNotice}
        <p>Analysis hasn&apos;t run yet. AI features are on, so you can analyse this text now.</p>
        <p className="text-sm text-text-muted">
          Analysis sends this text to Google Gemini and uses your AI budget.
        </p>
        <div>
          <Button disabled={busy !== null || aiBlocked} onClick={() => void runAnalysis(false)}>
            {busy !== null ? "Analysing…" : "Analyse now"}
          </Button>
        </div>
      </div>
    );
  }

  if (version.analysisStatus === "consent_required") {
    return (
      <div className="flex flex-col gap-3 text-sm text-text-secondary">
        {aiBlocked && <AiUnavailableNotice feature="analysis" compact />}
        {errorNotice}
        {!aiBlocked && (
          <p>
            Analysis sends this text to Google Gemini. It stays off until you turn on AI features.
          </p>
        )}
        <div className="flex flex-wrap items-center gap-2">
          {!aiBlocked && <LinkButton href="/settings#privacy">Open Settings to turn on AI</LinkButton>}
          <Button
            variant="outline"
            disabled={busy !== null || aiBlocked}
            onClick={() => void runAnalysis(false)}
          >
            {busy !== null ? "Analysing…" : "Retry"}
          </Button>
        </div>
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

  if (version.analysisStatus === "failed") {
    return (
      <div className="flex flex-col gap-3 text-sm text-text-secondary">
        {aiBlocked && <AiUnavailableNotice feature="analysis" compact />}
        {errorNotice}
        {!error && <p className="font-medium text-text-primary">Analysis failed.</p>}
        <FailureReason consentCurrent={consentCurrent} aiBlocked={aiBlocked} />
        <p>Your text is saved; only the analysis is missing.</p>
        {retryButton}
      </div>
    );
  }

  return (
    <div className="flex flex-col gap-3 text-sm text-text-secondary">
      {aiBlocked && <AiUnavailableNotice feature="analysis" compact />}
      {errorNotice}
      <p>{message}</p>
      {retryButton}
    </div>
  );
}

/** The likely cause of a stored failure, from the state the app already knows. */
function FailureReason({ consentCurrent, aiBlocked }: { consentCurrent: boolean; aiBlocked: boolean }) {
  const [budgetLeft, setBudgetLeft] = useState<number | null>(null);

  useEffect(() => {
    getBootstrap()
      .then((bootstrap) => setBudgetLeft(bootstrap.budget.remainingPhp))
      .catch(() => setBudgetLeft(null));
  }, []);

  const spent = budgetLeft !== null && budgetLeft <= 0;

  return (
    <div className="flex flex-col gap-1">
      <p>
        {!consentCurrent
          ? "AI features are off, so analysis can't run. Turn them on and retry."
          : aiBlocked
            ? "Analysis can't run without a working Gemini API key. Add one, then retry."
            : spent
              ? "This month's AI budget is used up. Analysis resumes when the budget resets, or raise it."
              : "The AI service didn't return an analysis. That is usually temporary."}
      </p>
      {(!consentCurrent || (spent && !aiBlocked)) && (
        <p>
          <Link
            href={consentCurrent ? "/settings#ai-budget" : "/settings#privacy"}
            className="tap-link font-medium text-primary hover:underline"
          >
            {consentCurrent ? "Open AI budget settings" : "Open AI consent settings"}
          </Link>
        </p>
      )}
    </div>
  );
}
