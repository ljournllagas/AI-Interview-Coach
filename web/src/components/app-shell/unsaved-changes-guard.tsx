"use client";

import { AlertTriangle } from "lucide-react";
import { useRouter } from "next/navigation";
import { useEffect, useState, useSyncExternalStore } from "react";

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
  hasUnsavedChanges,
  isConfirmationOpen,
  setConfirmationOpen,
  subscribeToUnsavedChanges,
} from "@/lib/use-unsaved-changes";

/** Holds an in-app link until the reader confirms losing their unsaved edits. */
export function UnsavedChangesGuard() {
  const router = useRouter();
  const dirty = useSyncExternalStore(subscribeToUnsavedChanges, hasUnsavedChanges, () => false);
  const [pendingHref, setPendingHref] = useState<string | null>(null);

  useEffect(() => () => setConfirmationOpen(false), []);

  useEffect(() => {
    if (!dirty) return;

    const intercept = (event: MouseEvent) => {
      if (event.defaultPrevented || event.button !== 0) return;
      if (event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
      // One destination at a time: a second link cannot replace the pending one.
      if (isConfirmationOpen()) return;

      const anchor = (event.target as Element | null)?.closest?.("a[href]");
      if (!(anchor instanceof HTMLAnchorElement)) return;
      if (anchor.target === "_blank" || anchor.hasAttribute("download")) return;

      const next = new URL(anchor.href, window.location.href);
      if (next.origin !== window.location.origin) return;
      // A link to another spot on this page keeps the edits.
      if (next.pathname === window.location.pathname && next.search === window.location.search) {
        return;
      }

      event.preventDefault();
      setConfirmationOpen(true);
      setPendingHref(`${next.pathname}${next.search}${next.hash}`);
    };

    document.addEventListener("click", intercept, true);

    return () => document.removeEventListener("click", intercept, true);
  }, [dirty]);

  const close = () => {
    setConfirmationOpen(false);
    setPendingHref(null);
  };

  return (
    <Dialog
      open={pendingHref !== null}
      onOpenChange={(open) => {
        if (!open) close();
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
          <Button type="button" variant="outline" onClick={close}>
            Stay
          </Button>
          <Button
            type="button"
            variant="destructive"
            onClick={() => {
              const href = pendingHref;
              close();
              discardDrafts();
              if (href) router.push(href);
            }}
          >
            Discard and leave
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
