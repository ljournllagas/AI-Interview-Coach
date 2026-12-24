"use client";

import { Loader2, LogOut, Route, Settings, Sparkles } from "lucide-react";
import Link from "next/link";
import { usePathname } from "next/navigation";
import { useRef, useState } from "react";

import { tourError, useTour } from "@/components/tour/tour-provider";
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

/**
 * Two letters for the avatar: first and last word of the Developer Profile display name,
 * else the email's local part. The avatar's accessible name starts with them (WCAG 2.5.3).
 */
export function accountInitials(email: string, displayName?: string | null): string {
  const words = (displayName ?? "").trim().split(/\s+/).filter(Boolean);
  if (words.length > 0) {
    const first = Array.from(words[0]);
    const last = Array.from(words[words.length - 1]);
    const letters = words.length > 1 ? first[0] + last[0] : first.slice(0, 2).join("");
    return letters.toUpperCase();
  }

  const local = email.split("@")[0] ?? email;
  const parts = local.split(/[._-]+/).filter(Boolean);
  const letters = parts.length > 1 ? parts[0][0] + parts[1][0] : local.slice(0, 2);

  return letters.toUpperCase();
}

export function AccountMenu({ email, displayName }: { email: string; displayName?: string | null }) {
  const avatarInitials = accountInitials(email, displayName);
  const [open, setOpen] = useState(false);
  const { status, signOut, reset } = useSignOut();
  const { unread } = useWhatsNew();
  const { startTour } = useTour();
  const [tourStatus, setTourStatus] = useState<"idle" | "loading" | "failed">("idle");
  const tourLoad = useRef<AbortController | null>(null);
  // A running Interview has a clock, so its page does not offer the tour.
  const onInterview = /^\/interviews\/(?!new$)./.test(usePathname());
  const signingOut = status === "pending";

  const cancelTour = () => {
    tourLoad.current?.abort();
    setTourStatus("idle");
  };

  const close = () => {
    setOpen(false);
    reset();
    cancelTour();
  };

  const openLink = (event: React.MouseEvent) => {
    // The menu must stay open until the sign-out ends, so its result is never hidden.
    if (signingOut) event.preventDefault();
    else close();
  };

  const takeTour = async () => {
    const load = new AbortController();
    tourLoad.current = load;
    setTourStatus("loading");
    const result = await startTour(load.signal);
    if (load.signal.aborted) return;
    if (result === "failed") setTourStatus("failed");
    else close();
  };

  /** Runs an action from this menu, after the reader agrees to lose unsaved edits. */
  const runFromMenu = (action: () => void, options?: { keepDrafts: boolean }) => {
    if (!hasUnsavedChanges()) {
      action();
      return;
    }

    close();
    requestLeave(() => {
      // The confirmation closes first, so its own focus and press handling cannot close the menu.
      setTimeout(() => {
        setOpen(true);
        action();
      }, 0);
    }, options);
  };

  return (
    <Popover
      open={open}
      onOpenChange={(next, { reason }) => {
        if (signingOut) return;
        // The closing confirmation moves the focus, and that must not cancel the tour.
        if (tourStatus === "loading" && reason === "focus-out") return;
        if (next) setOpen(true);
        else close();
      }}
    >
      <PopoverTrigger
        type="button"
        data-tour="account-menu"
        aria-label={`${avatarInitials}, ${unread ? "Account menu, new updates" : "Account menu"}`}
        className="group relative grid size-11 shrink-0 place-items-center rounded-full outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]"
      >
        <span
          aria-hidden
          className="grid size-9 place-items-center rounded-full border border-primary/25 bg-primary-subtle text-xs font-semibold text-primary group-hover:border-primary/60 group-data-[popup-open]:border-primary"
        >
          {avatarInitials}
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
              <Link
                href="/whats-new"
                className={itemClass}
                aria-disabled={signingOut}
                onClick={openLink}
              >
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
              {!onInterview && (
                <button
                  type="button"
                  className={itemClass}
                  aria-disabled={tourStatus === "loading" || signingOut}
                  onClick={() => {
                    if (tourStatus !== "loading" && !signingOut) runFromMenu(() => void takeTour());
                  }}
                >
                  {tourStatus === "loading" ? (
                    <Loader2 aria-hidden className="animate-spin" />
                  ) : (
                    <Route aria-hidden />
                  )}
                  Take the tour
                </button>
              )}
              {tourStatus === "failed" && (
                <p role="alert" className="px-3 py-2 text-sm text-danger">
                  {tourError}
                </p>
              )}
              <Link
                href="/settings"
                className={itemClass}
                aria-disabled={signingOut}
                onClick={openLink}
              >
                <Settings aria-hidden />
                Settings
              </Link>
              <button
                type="button"
                className={itemClass}
                aria-disabled={signingOut}
                onClick={() => {
                  if (signingOut) return;
                  cancelTour();
                  runFromMenu(() => void signOut(), { keepDrafts: true });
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
