"use client";

import { useState } from "react";

import { Button } from "@/components/ui/button";
import { userMessage } from "@/lib/api/errors";
import { saveLeaderboardMe } from "@/lib/leaderboards/api";

/** R43: shown while `nameResetPending` is set. */
export function NameResetNotice() {
  const [busy, setBusy] = useState(false);
  const [dismissed, setDismissed] = useState(false);
  const [error, setError] = useState<string | null>(null);
  if (dismissed) return null;

  const dismiss = async () => {
    setBusy(true);
    setError(null);
    try {
      await saveLeaderboardMe({ dismissNameReset: true });
      setDismissed(true);
    } catch (caught) {
      setError(userMessage(caught, "Couldn't save. Try again."));
    } finally {
      setBusy(false);
    }
  };

  return (
    <div
      role="status"
      className="flex flex-col items-start gap-2 rounded-field border border-warning/30 bg-warning/5 p-3 text-sm text-text-secondary sm:flex-row sm:items-center sm:justify-between"
    >
      <p>Your Leaderboard Name was reset because other users reported it.</p>
      <Button type="button" variant="outline" size="sm" disabled={busy} onClick={() => void dismiss()}>
        Dismiss
      </Button>
      {error && (
        <p role="alert" className="text-danger">
          {error}
        </p>
      )}
    </div>
  );
}
