"use client";

import { LogOut } from "lucide-react";
import { useRouter } from "next/navigation";

import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/api/client";
import { clearAllDrillProgress } from "@/lib/drills/progress";
import { discardDrafts } from "@/lib/unsaved-drafts";
import { hasUnsavedChanges, requestLeave } from "@/lib/use-unsaved-changes";

/** Clears the session through the API, whose response already points at the sign-in page. */
export function SignOutButton({ showLabel = false }: { showLabel?: boolean }) {
  const router = useRouter();

  const signOut = async () => {
    try {
      await apiFetch("/auth/logout", { method: "POST" });
    } catch {
      // An expired session is still a sign-out: leave the page either way.
    }

    discardDrafts();
    clearAllDrillProgress();
    router.push("/signin");
    router.refresh();
  };

  return (
    <Button
      variant="ghost"
      size={showLabel ? "default" : "icon-lg"}
      className={showLabel ? undefined : "sm:w-auto sm:px-3"}
      aria-label="Sign out"
      onClick={() => {
        if (hasUnsavedChanges()) {
          requestLeave(() => void signOut());
          return;
        }

        void signOut();
      }}
    >
      <LogOut aria-hidden />
      <span className={showLabel ? undefined : "hidden sm:inline"}>Sign out</span>
    </Button>
  );
}
