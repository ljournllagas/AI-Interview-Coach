"use client";

import Link from "next/link";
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
import { apiFetch } from "@/lib/api/client";
import { ApiError, userMessage } from "@/lib/api/errors";

/** R8: a stale sign-in keeps the user on this page after signing in again. */
export function ReauthNotice() {
  const current = window.location.pathname + window.location.search;

  return (
    <p role="alert" className="text-sm text-danger">
      Sign in again to continue.{" "}
      <Link className="underline" href={`/signin?returnUrl=${encodeURIComponent(current)}`}>
        Sign in
      </Link>
    </p>
  );
}

export function isReauth(caught: unknown): boolean {
  return caught instanceof ApiError && caught.code === "REAUTH_REQUIRED";
}

/** A gateway failure says nothing about the row, so the copy has to say so. */
function deleteFailure(caught: unknown): string {
  if (caught instanceof ApiError && caught.status >= 502 && caught.status <= 504) {
    return "The deletion service didn't respond. Nothing was removed — reload to confirm.";
  }

  return userMessage(caught, "Couldn't delete. Try again.");
}

/** The shared confirmation for deleting one interview or document. */
export function DeleteDialog({
  path,
  title,
  body,
  triggerLabel = "Delete",
  confirmLabel = "Delete",
  onDeleted,
}: {
  path: string;
  title: string;
  body: string;
  triggerLabel?: string;
  confirmLabel?: string;
  onDeleted: () => void;
}) {
  const [open, setOpen] = useState(false);
  const [busy, setBusy] = useState(false);
  const [reauth, setReauth] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const remove = async () => {
    // The confirm button stays focusable while the request runs: a disabled button would
    // hand focus to <body>, and a failed delete leaves the dialog open.
    if (busy) return;

    setBusy(true);
    setError(null);
    setReauth(false);

    try {
      await apiFetch(path, { method: "DELETE" });
      setOpen(false);
      onDeleted();
    } catch (caught) {
      // A retried delete whose row is already gone is success.
      if (caught instanceof ApiError && caught.status === 404) {
        setOpen(false);
        onDeleted();
        return;
      }
      if (isReauth(caught)) {
        setReauth(true);
      } else {
        setError(deleteFailure(caught));
      }
    } finally {
      setBusy(false);
    }
  };

  return (
    <>
      <Button
        variant="ghost"
        className="justify-start text-danger hover:bg-danger/10"
        disabled={busy}
        onClick={() => {
          setError(null);
          setReauth(false);
          setOpen(true);
        }}
      >
        {triggerLabel}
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
            <DialogTitle className="text-lg font-semibold">{title}</DialogTitle>
          </DialogHeader>
          <DialogDescription className="text-text-secondary">{body}</DialogDescription>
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
              aria-disabled={busy}
              className={busy ? "pointer-events-none opacity-50" : undefined}
              onClick={() => void remove()}
            >
              {confirmLabel}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
}
