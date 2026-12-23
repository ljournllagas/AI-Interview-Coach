"use client";

import { Loader2, LogOut } from "lucide-react";

import { Button } from "@/components/ui/button";
import { signOutError, useSignOut } from "@/lib/sign-out";
import { hasUnsavedChanges, requestLeave } from "@/lib/use-unsaved-changes";

/** Ends the session and opens the sign-in page, or stays here and says that it failed. */
export function SignOutButton({ showLabel = false }: { showLabel?: boolean }) {
  const { status, signOut } = useSignOut();
  const pending = status === "pending";
  const label = pending ? "Signing out…" : "Sign out";

  return (
    <div className="flex flex-col items-start gap-2">
      <Button
        variant="ghost"
        size={showLabel ? "default" : "icon-lg"}
        className={showLabel ? undefined : "sm:w-auto sm:px-3"}
        aria-label={label}
        aria-disabled={pending}
        onClick={() => {
          if (pending) return;
          if (hasUnsavedChanges()) {
            requestLeave(() => void signOut(), { keepDrafts: true });
            return;
          }

          void signOut();
        }}
      >
        {pending ? <Loader2 aria-hidden className="animate-spin" /> : <LogOut aria-hidden />}
        <span className={showLabel ? undefined : "hidden sm:inline"}>{label}</span>
      </Button>
      {status === "failed" && (
        <p role="alert" className="text-sm text-danger">
          {signOutError}
        </p>
      )}
    </div>
  );
}
