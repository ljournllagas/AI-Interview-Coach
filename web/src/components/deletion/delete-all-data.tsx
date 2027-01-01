"use client";

import { AlertTriangle } from "lucide-react";
import { useState } from "react";

import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { userMessage } from "@/lib/api/errors";
import { clearAllGuidedPathChecks } from "@/lib/career-profiles/guided-path-progress";
import type { CertificateListView } from "@/lib/certificates/types";
import { clearAllDrillProgress } from "@/lib/drills/progress";
import { clearBoardDrafts } from "@/lib/interviews/design-board";
import { discardDrafts } from "@/lib/unsaved-drafts";

import { isReauth, ReauthNotice } from "./delete-dialog";

const body =
  "This deletes every interview and its transcript and report, every job description, resume, Prep Brief, Practice Drill, Coding Lab attempt and certificate, every Knowledge Check attempt, all skill evidence, assessments and recommendations, and your Developer Profile and settings. Backups age out within 30 days, and deletion tombstones stop a restored backup from bringing deleted records back. It also deletes your Signal Points, the kudos you sent, your follows, your blocks and your Rival Challenges. The app keeps your leaderboard visibility choices, any blocked names, and the list of challenges whose reference solution you have seen.";

/** R8: Settings' destructive action; success reloads the app so the reset theme and consent apply. */
export function DeleteAllData({ email }: { email: string }) {
  const [open, setOpen] = useState(false);
  const [confirm, setConfirm] = useState("");
  const [busy, setBusy] = useState(false);
  const [reauth, setReauth] = useState(false);
  const [error, setError] = useState<string | null>(null);
  // null while the certificate check runs; "" when there is nothing to add.
  const [certificateLine, setCertificateLine] = useState<string | null>(null);
  const waiting = busy || certificateLine === null;

  // A track that can no longer give a certificate is said before the learner confirms.
  const checkCertificates = () => {
    setCertificateLine(null);
    apiFetch<CertificateListView>("/api/v1/certificates", {
      signal: AbortSignal.timeout(10_000),
    })
      .then(({ closedByDataDeletion: names }) =>
        setCertificateLine(
          names.length > 0
            ? `After this, you cannot get a certificate for these tracks: ${names.join(", ")}.`
            : "",
        ),
      )
      // Also catches an answer with no readable body.
      .catch(() =>
        setCertificateLine(
          "After this, a track with 3 or more passed challenges cannot give a certificate.",
        ),
      );
  };

  const remove = async () => {
    if (confirm !== "DELETE" || waiting) return;

    setBusy(true);
    setError(null);
    setReauth(false);

    try {
      await apiFetch("/api/v1/data", {
        method: "DELETE",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ confirm: "DELETE" }),
      });
      invalidateBootstrap();
      discardDrafts();
      clearAllDrillProgress();
      clearBoardDrafts();
      clearAllGuidedPathChecks();
      // eslint-disable-next-line @next/next/no-location-assign-relative-destination
      window.location.assign("/");
    } catch (caught) {
      if (isReauth(caught)) {
        setReauth(true);
      } else {
        setError(
          userMessage(caught, "Couldn't delete your data. Try again."),
        );
      }
    } finally {
      setBusy(false);
    }
  };

  return (
    <>
      <Button
        variant="destructiveOutline"
        onClick={() => {
          setConfirm("");
          setError(null);
          setReauth(false);
          setOpen(true);
          checkCertificates();
        }}
      >
        Delete all data
      </Button>

      <Dialog
        open={open}
        onOpenChange={(next) => {
          if (!next) setOpen(false);
        }}
      >
        <DialogContent showCloseButton={false}>
          <DialogHeader>
            <AlertTriangle aria-hidden className="size-5 text-danger" />
            <DialogTitle className="text-lg font-semibold">Delete all data?</DialogTitle>
          </DialogHeader>
          <DialogDescription id="delete-all-consequence" className="text-text-secondary">
            {body}
          </DialogDescription>
          {certificateLine && (
            <p role="status" className="text-sm font-medium text-text-primary">
              {certificateLine}
            </p>
          )}
          <p className="min-w-0 text-sm wrap-anywhere text-text-secondary">
            Signed in as <span className="font-medium text-text-primary">{email}</span>
          </p>
          <div className="flex flex-col gap-1.5">
            <label htmlFor="delete-confirm" className="text-sm font-medium text-text-primary">
              Type DELETE to confirm
            </label>
            <input
              id="delete-confirm"
              placeholder="DELETE"
              autoComplete="off"
              aria-describedby="delete-all-consequence"
              value={confirm}
              onChange={(event) => setConfirm(event.target.value)}
              className="field-input"
            />
          </div>
          {reauth && <ReauthNotice />}
          {error && (
            <p role="alert" className="text-sm text-danger">
              {error}
            </p>
          )}
          <DialogFooter>
            <Button type="button" variant="outline" onClick={() => setOpen(false)}>
              Cancel
            </Button>
            <Button
              type="button"
              variant="destructive"
              disabled={confirm !== "DELETE"}
              aria-disabled={waiting}
              className={waiting ? "pointer-events-none opacity-50" : undefined}
              onClick={() => void remove()}
            >
              Delete all data
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
}
