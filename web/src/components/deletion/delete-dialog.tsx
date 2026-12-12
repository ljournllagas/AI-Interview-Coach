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

/** The shared confirmation for deleting one interview or document. */
export function DeleteDialog({
  path,
  title,
  body,
  onDeleted,
}: {
  path: string;
  title: string;
  body: string;
  onDeleted: () => void;
}) {
  const [open, setOpen] = useState(false);
  const [busy, setBusy] = useState(false);
  const [reauth, setReauth] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const remove = async () => {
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
        setError(caught instanceof ApiError ? caught.message : "Couldn't delete. Try again.");
      }
    } finally {
      setBusy(false);
    }
  };

  return (
    <>
      <Button
        variant="outline"
        disabled={busy}
        onClick={() => {
          setError(null);
          setReauth(false);
          setOpen(true);
        }}
      >
        Delete
      </Button>

      <Dialog
        open={open}
        onOpenChange={(next) => {
          if (!next) setOpen(false);
        }}
      >
        <DialogContent showCloseButton={false}>
          <DialogHeader>
            <DialogTitle>{title}</DialogTitle>
          </DialogHeader>
          <p className="text-text-secondary">{body}</p>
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
            <Button type="button" disabled={busy} onClick={() => void remove()}>
              Delete
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
}
