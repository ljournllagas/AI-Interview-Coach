"use client";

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
import { clearAllDrillProgress } from "@/lib/drills/progress";
import { clearBoardDrafts } from "@/lib/interviews/design-board";
import { discardDrafts } from "@/lib/unsaved-drafts";

import { isReauth, ReauthNotice } from "@/components/deletion/delete-dialog";

export function DeleteAccountDialog({ email }: { email: string }) {
  const [open, setOpen] = useState(false);
  const [confirm, setConfirm] = useState("");
  const [busy, setBusy] = useState(false);
  const [reauth, setReauth] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const remove = async () => {
    if (confirm !== "DELETE" || busy) return;
    setBusy(true);
    setError(null);
    setReauth(false);
    try {
      await apiFetch("/api/v1/account", {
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
      window.location.assign("/signin");
    } catch (caught) {
      if (isReauth(caught)) setReauth(true);
      else setError(userMessage(caught, "Couldn't delete your account. Try again."));
    } finally {
      setBusy(false);
    }
  };

  return (
    <>
      <Button
        variant="destructiveOutline"
        onClick={() => { setConfirm(""); setError(null); setOpen(true); }}
      >
        Delete account
      </Button>
      <Dialog open={open} onOpenChange={(next) => { if (!next) setOpen(false); }}>
        <DialogContent showCloseButton={false}>
          <DialogHeader>
            <DialogTitle className="text-lg font-semibold">Delete your account?</DialogTitle>
          </DialogHeader>
          <DialogDescription id="delete-account-consequence" className="text-text-secondary">
            This permanently deletes your account, all interviews, documents, progress, study data, Career Profile selections and your stored Gemini API key. Other accounts are not affected.
          </DialogDescription>
          <p className="min-w-0 text-sm wrap-anywhere text-text-secondary">
            Signed in as <span className="font-medium text-text-primary">{email}</span>
          </p>
          <div className="flex flex-col gap-1.5">
            <label htmlFor="delete-account-confirm" className="text-sm font-medium text-text-primary">Type DELETE to confirm</label>
            <input
              id="delete-account-confirm"
              placeholder="DELETE"
              autoComplete="off"
              aria-describedby="delete-account-consequence"
              value={confirm}
              onChange={(event) => setConfirm(event.target.value)}
              className="field-input"
            />
          </div>
          {reauth && <ReauthNotice />}
          {error && <p role="alert" className="text-sm text-danger">{error}</p>}
          <DialogFooter>
            <Button variant="outline" onClick={() => setOpen(false)}>Cancel</Button>
            <Button variant="destructive" disabled={confirm !== "DELETE" || busy} onClick={() => void remove()}>
              Delete account
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
}
