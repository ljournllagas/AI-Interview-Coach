"use client";

import { useState } from "react";

import { Button } from "@/components/ui/button";
import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import { getNotice } from "@/lib/consent/notices";

/** The reusable AI Consent modal (R24): Accept records consent, Cancel leaves the action undone. */
export function ConsentModal({
  version,
  open,
  onResult,
}: {
  version: string;
  open: boolean;
  onResult: (accepted: boolean) => void;
}) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const notice = getNotice(version);

  if (!open) return null;

  const accept = async () => {
    setBusy(true);
    setError(null);

    try {
      await apiFetch("/api/v1/settings/consent", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ version }),
      });
      invalidateBootstrap();
      onResult(true);
    } catch (caught) {
      setError(
        caught instanceof ApiError && caught.status === 409
          ? "The privacy notice was updated. Reload to see the new version."
          : "Couldn't record consent. Try again.",
      );
      setBusy(false);
    }
  };

  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-labelledby="consent-title"
      className="fixed inset-0 z-50 flex items-center justify-center bg-black/10 p-4 supports-backdrop-filter:backdrop-blur-xs"
    >
      <div className="flex max-h-full w-full max-w-lg flex-col gap-4 overflow-y-auto rounded-dialog bg-card p-6 text-sm text-card-foreground shadow-overlay">
        <h2 id="consent-title" className="font-heading text-lg font-semibold text-text-primary">
          {notice?.heading ?? "AI Consent"}
        </h2>

        {notice ? (
          notice.paragraphs.map((paragraph) => (
            <p key={paragraph} className="text-text-secondary">
              {paragraph}
            </p>
          ))
        ) : (
          <p className="text-text-secondary">
            The privacy notice is being updated. AI features are unavailable until then.
          </p>
        )}

        {error && (
          <p role="alert" className="text-danger">
            {error}
          </p>
        )}

        <div className="flex justify-end gap-2">
          <Button variant="outline" disabled={busy} onClick={() => onResult(false)}>
            Cancel
          </Button>
          {notice && (
            <Button disabled={busy} onClick={accept}>
              {busy ? "Saving…" : "Accept"}
            </Button>
          )}
        </div>
      </div>
    </div>
  );
}
