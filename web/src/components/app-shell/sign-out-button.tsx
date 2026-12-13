"use client";

import { LogOut } from "lucide-react";
import { useRouter } from "next/navigation";

import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/api/client";

/** Clears the session through the API, whose response already points at the sign-in page. */
export function SignOutButton() {
  const router = useRouter();

  return (
    <Button
      variant="ghost"
      size="icon-lg"
      className="sm:w-auto sm:px-3"
      aria-label="Sign out"
      onClick={async () => {
        try {
          await apiFetch("/auth/logout", { method: "POST" });
        } catch {
          // An expired session is still a sign-out: leave the page either way.
        }

        router.push("/signin");
        router.refresh();
      }}
    >
      <LogOut aria-hidden />
      <span className="hidden sm:inline">Sign out</span>
    </Button>
  );
}
