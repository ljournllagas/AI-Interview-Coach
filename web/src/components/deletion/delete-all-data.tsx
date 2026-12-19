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
import { discardDrafts } from "@/lib/unsaved-drafts";

import { isReauth, ReauthNotice } from "./delete-dialog";

const body =
  "This deletes every interview and its transcript and report, every job description, resume, Prep Brief, Practice Drill and Coding Lab attempt, all skill evidence, assessments and recommendations, and your Developer Profile and settings. Backups age out within 30 days, and deletion tombstones stop a restored backup from bringing deleted records back.";

/** R8: Settings' destructive action; success reloads the app so the reset theme and consent apply. */
export function DeleteAllData() {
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
      await apiFetch("/api/v1/data", {
        method: "DELETE",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ confirm: "DELETE" }),
      });
      invalidateBootstrap();
      discardDrafts();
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
        variant="outline"
        className="border-danger/40 text-danger hover:border-danger/60 hover:bg-danger/5 hover:text-danger"
        onClick={() => {
          setConfirm("");
          setError(null);
          setReauth(false);
          setOpen(true);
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
              aria-disabled={busy}
              className={busy ? "pointer-events-none opacity-50" : undefined}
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
