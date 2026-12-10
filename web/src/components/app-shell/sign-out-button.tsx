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
      variant="outline"
      size="sm"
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
      Sign out
    </Button>
  );
}
