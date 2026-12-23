"use client";

import { AlertTriangle } from "lucide-react";
import { useRouter } from "next/navigation";
import { useEffect, useSyncExternalStore } from "react";

import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { discardDrafts } from "@/lib/unsaved-drafts";
import {
  cancelLeave,
  hasUnsavedChanges,
  isConfirmationOpen,
  requestLeave,
  subscribeToUnsavedChanges,
  takeLeaveRequest,
} from "@/lib/use-unsaved-changes";

/** Holds an in-app link or a sign-out until the reader confirms losing their unsaved edits. */
export function UnsavedChangesGuard() {
  const router = useRouter();
  const dirty = useSyncExternalStore(subscribeToUnsavedChanges, hasUnsavedChanges, () => false);
  const confirmationOpen = useSyncExternalStore(
    subscribeToUnsavedChanges,
    isConfirmationOpen,
    () => false,
  );

  useEffect(() => () => cancelLeave(), []);

  useEffect(() => {
    if (!dirty) return;

    const intercept = (event: MouseEvent) => {
      if (event.defaultPrevented || event.button !== 0) return;
      if (event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
      // One destination at a time: a delivered activation cannot navigate behind the dialog.
      if (isConfirmationOpen()) {
        event.preventDefault();
        return;
      }

      const anchor = (event.target as Element | null)?.closest?.("a[href]");
      if (!(anchor instanceof HTMLAnchorElement)) return;
      if (anchor.target === "_blank" || anchor.hasAttribute("download")) return;
      // A disabled link goes nowhere, so there is nothing to confirm.
      if (anchor.getAttribute("aria-disabled") === "true") return;

      const next = new URL(anchor.href, window.location.href);
      if (next.origin !== window.location.origin) return;
      // A link to another spot on this page keeps the edits.
      if (next.pathname === window.location.pathname && next.search === window.location.search) {
        return;
      }

      event.preventDefault();
      requestLeave(() => router.push(`${next.pathname}${next.search}${next.hash}`));
    };

    document.addEventListener("click", intercept, true);

    return () => document.removeEventListener("click", intercept, true);
  }, [dirty, router]);

  return (
    <Dialog
      open={confirmationOpen}
      onOpenChange={(open) => {
        if (!open) cancelLeave();
      }}
    >
      <DialogContent showCloseButton={false}>
        <DialogHeader>
          <AlertTriangle aria-hidden className="size-5 text-warning" />
          <DialogTitle className="text-lg font-semibold">Leave without saving?</DialogTitle>
        </DialogHeader>
        <DialogDescription className="text-text-secondary">
          This page has changes that are not saved yet. Leaving now discards them.
        </DialogDescription>
        <DialogFooter>
          <Button type="button" variant="outline" onClick={cancelLeave}>
            Stay
          </Button>
          <Button
            type="button"
            variant="destructive"
            onClick={() => {
              const request = takeLeaveRequest();
              if (!request) return;

              if (!request.keepDrafts) discardDrafts();
              request.leave();
            }}
          >
            Discard and leave
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
