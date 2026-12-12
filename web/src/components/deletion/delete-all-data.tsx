"use client";

import { useState } from "react";

import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";

import { isReauth, ReauthNotice } from "./delete-dialog";

const body =
  "This deletes every interview, job description, resume and profile setting. Type DELETE to confirm.";

/** R8: Settings' destructive action; success reloads the app so the reset theme and consent apply. */
export function DeleteAllData() {
  const [open, setOpen] = useState(false);
  const [confirm, setConfirm] = useState("");
  const [busy, setBusy] = useState(false);
  const [reauth, setReauth] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const remove = async () => {
    if (confirm !== "DELETE") return;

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
      // eslint-disable-next-line @next/next/no-location-assign-relative-destination
      window.location.assign("/");
    } catch (caught) {
      if (isReauth(caught)) {
        setReauth(true);
      } else {
        setError(
          caught instanceof ApiError ? caught.message : "Couldn't delete your data. Try again.",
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
            <DialogTitle>Delete all data?</DialogTitle>
          </DialogHeader>
          <p className="text-text-secondary">{body}</p>
          <input
            aria-label="Type DELETE to confirm"
            value={confirm}
            onChange={(event) => setConfirm(event.target.value)}
            className="rounded-control border border-border bg-background px-2 py-1 text-sm text-text-primary"
          />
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
            <Button type="button" disabled={confirm !== "DELETE" || busy} onClick={() => void remove()}>
              Delete
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
}
