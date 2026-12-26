import { useRouter } from "next/navigation";
import { useRef, useState } from "react";

import { getCachedBootstrap, invalidateBootstrap } from "@/lib/api/client";
import { clearAllDrillProgress } from "@/lib/drills/progress";
import { clearBoardDrafts } from "@/lib/interviews/design-board";
import { discardDrafts } from "@/lib/unsaved-drafts";

export const signOutError = "Couldn't sign you out. Check your connection and try again.";

/** A new antiforgery token, or null when the session has already ended. */
async function fetchToken(): Promise<string | null> {
  const response = await fetch("/api/v1/bootstrap", { cache: "no-store" });
  if (response.status === 401) return null;
  if (!response.ok) throw new Error("bootstrap failed");

  return ((await response.json()) as { csrfToken: string }).csrfToken;
}

// "manual" keeps a failed load of the sign-in page from looking like a failed sign-out.
function postLogout(token: string): Promise<Response> {
  return fetch("/auth/logout", {
    method: "POST",
    redirect: "manual",
    headers: { "X-CSRF-TOKEN": token },
  });
}

function hasEnded(response: Response): boolean {
  return response.type === "opaqueredirect" || response.ok || response.status === 401;
}

/**
 * Ends the session; true means signed out. It uses plain `fetch`, because the 401 redirect in
 * `apiFetch` would open the sign-in page with a `returnUrl`.
 */
export async function endSession(): Promise<boolean> {
  try {
    const token = getCachedBootstrap()?.csrfToken ?? (await fetchToken());
    if (token === null) return true;

    const response = await postLogout(token);
    if (response.status !== 400) return hasEnded(response);

    // 400 means that the antiforgery token is out of date.
    const freshToken = await fetchToken();
    return freshToken === null || hasEnded(await postLogout(freshToken));
  } catch {
    return false;
  }
}

export type SignOutStatus = "idle" | "pending" | "failed";

/** Signs out, and clears local data only after the session has ended. */
export function useSignOut() {
  const router = useRouter();
  const [status, setStatus] = useState<SignOutStatus>("idle");
  const pending = useRef(false);

  const signOut = async () => {
    if (pending.current) return;

    pending.current = true;
    setStatus("pending");

    if (!(await endSession())) {
      pending.current = false;
      setStatus("failed");
      return;
    }

    discardDrafts();
    clearAllDrillProgress();
    clearBoardDrafts();
    invalidateBootstrap();
    router.push("/signin");
    router.refresh();
  };

  return { status, signOut, reset: () => setStatus("idle") };
}
