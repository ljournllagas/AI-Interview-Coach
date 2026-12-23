"use client";

import { useEffect, useState } from "react";

const POLL_INTERVAL_MS = 2000;
const GIVE_UP_AFTER_MS = 60_000;

/**
 * Waits for a not-ready API. Polls readiness and reloads the page once the service answers,
 * so the Server Component that rendered this can fetch its data. Gives up after a minute.
 */
export function ConnectingShell() {
  const [attempt, setAttempt] = useState(0);
  const [gaveUp, setGaveUp] = useState(false);

  useEffect(() => {
    let stopped = false;

    const poll = async () => {
      if (stopped) return;

      try {
        const response = await fetch("/health/ready", { cache: "no-store" });
        if (stopped) return;
        if (response.ok) {
          stopped = true;
          window.location.reload();
          return;
        }
      } catch {
        // Keep polling: a network error while the API starts is expected.
      }

      if (!stopped) timer = setTimeout(poll, POLL_INTERVAL_MS);
    };

    let timer = setTimeout(poll, POLL_INTERVAL_MS);
    const deadline = setTimeout(() => {
      stopped = true;
      setGaveUp(true);
    }, GIVE_UP_AFTER_MS);

    return () => {
      stopped = true;
      clearTimeout(timer);
      clearTimeout(deadline);
    };
  }, [attempt]);

  if (gaveUp) {
    return (
      <main data-app-state="connecting" className="flex min-h-screen flex-col items-center justify-center gap-4 p-6 text-center">
        <span
          aria-hidden
          className="grid size-10 place-items-center rounded-field bg-primary text-sm font-bold text-primary-foreground"
        >
          IC
        </span>
        <p className="text-lg font-semibold text-text-primary">The service isn&apos;t responding</p>
        <p className="text-sm text-text-secondary">Check your connection, then try again.</p>
        <button
          type="button"
          className="h-11 rounded-field bg-primary px-4 text-sm font-medium text-primary-foreground hover:bg-primary-hover"
          onClick={() => {
            setGaveUp(false);
            setAttempt((count) => count + 1);
          }}
        >
          Retry
        </button>
      </main>
    );
  }

  return (
    <main
      role="status"
      data-app-state="connecting"
      className="flex min-h-screen flex-col items-center justify-center gap-2 p-6 text-center"
    >
      <span
        aria-hidden
        className="mb-1 grid size-10 place-items-center rounded-field bg-primary text-sm font-bold text-primary-foreground"
      >
        IC
      </span>
      <p className="text-lg font-semibold text-text-primary">Connecting</p>
      <p className="text-sm text-text-secondary">The service is starting. This page refreshes itself.</p>
    </main>
  );
}

