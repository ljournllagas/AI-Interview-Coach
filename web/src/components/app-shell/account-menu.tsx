"use client";

import { Loader2, LogOut, Settings, Sparkles } from "lucide-react";
import Link from "next/link";
import { useState } from "react";

import {
  Popover,
  PopoverPopup,
  PopoverPortal,
  PopoverPositioner,
  PopoverTrigger,
} from "@/components/ui/popover";
import { useWhatsNew } from "@/components/whats-new/whats-new-provider";
import { signOutError, useSignOut } from "@/lib/sign-out";
import { hasUnsavedChanges, requestLeave } from "@/lib/use-unsaved-changes";

const itemClass =
  "flex min-h-11 w-full items-center gap-3 rounded-field px-3 text-left text-sm font-medium text-text-primary outline-none hover:bg-primary-subtle focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] aria-disabled:cursor-default aria-disabled:text-text-muted aria-disabled:hover:bg-transparent [&_svg]:size-4 [&_svg]:shrink-0 [&_svg]:text-text-secondary";

function initials(email: string): string {
  const local = email.split("@")[0] ?? email;
  const parts = local.split(/[._-]+/).filter(Boolean);
  const letters = parts.length > 1 ? parts[0][0] + parts[1][0] : local.slice(0, 2);

  return letters.toUpperCase();
}

export function AccountMenu({ email }: { email: string }) {
  const [open, setOpen] = useState(false);
  const { status, signOut, reset } = useSignOut();
  const { unread } = useWhatsNew();
  const signingOut = status === "pending";

  const close = () => {
    setOpen(false);
    reset();
  };

  /** Runs an action from this menu, after the reader agrees to lose unsaved edits. */
  const runFromMenu = (action: () => void) => {
    if (!hasUnsavedChanges()) {
      action();
      return;
    }

    close();
    requestLeave(
      () => {
        // The confirmation closes first, so its own focus and press handling cannot close the menu.
        setTimeout(() => {
          setOpen(true);
          action();
        }, 0);
      },
      { keepDrafts: true },
    );
  };

  return (
    <Popover
      open={open}
      onOpenChange={(next) => {
        if (signingOut) return;
        if (next) setOpen(true);
        else close();
      }}
    >
      <PopoverTrigger
        type="button"
        data-tour="account-menu"
        aria-label={unread ? "Account menu, new updates" : "Account menu"}
        className="group relative grid size-11 shrink-0 place-items-center rounded-full outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]"
      >
        <span
          aria-hidden
          className="grid size-9 place-items-center rounded-full border border-primary/25 bg-primary-subtle text-xs font-semibold text-primary group-hover:border-primary/60 group-data-[popup-open]:border-primary"
        >
          {initials(email)}
        </span>
        {unread && (
          <span
            aria-hidden
            data-unread-dot
            className="absolute top-0.5 right-0.5 size-3 rounded-full border-2 border-background bg-primary"
          />
        )}
      </PopoverTrigger>
      <PopoverPortal>
        <PopoverPositioner side="bottom" align="end" sideOffset={6} collisionPadding={12}>
          <PopoverPopup aria-label="Account" className="w-72 p-2">
            <p className="truncate px-3 py-2 text-sm text-text-secondary" title={email}>
              {email}
            </p>
            <div className="border-t border-border pt-2">
              <Link href="/whats-new" className={itemClass} onClick={close}>
                <Sparkles aria-hidden />
                What&apos;s new
                {unread && (
                  <span
                    aria-hidden
                    data-unread-dot
                    className="ml-auto size-2 rounded-full bg-primary"
                  />
                )}
              </Link>
              <Link href="/settings" className={itemClass} onClick={close}>
                <Settings aria-hidden />
                Settings
              </Link>
              <button
                type="button"
                className={itemClass}
                aria-disabled={signingOut}
                onClick={() => {
                  if (!signingOut) runFromMenu(() => void signOut());
                }}
              >
                {signingOut ? <Loader2 aria-hidden className="animate-spin" /> : <LogOut aria-hidden />}
                {signingOut ? "Signing out…" : "Sign out"}
              </button>
              {status === "failed" && (
                <p role="alert" className="px-3 py-2 text-sm text-danger">
                  {signOutError}
                </p>
              )}
            </div>
          </PopoverPopup>
        </PopoverPositioner>
      </PopoverPortal>
    </Popover>
  );
}
