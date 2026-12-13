"use client";

import { useState } from "react";

import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import { getVoiceNotice } from "@/lib/consent/notices";

/** Voice consent modal: Accept records consent, Cancel leaves the action undone. */
export function VoiceConsentModal({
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
  const notice = getVoiceNotice(version);

  const accept = async () => {
    setBusy(true);
    setError(null);

    try {
      await apiFetch("/api/v1/settings/voice-consent", {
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
    <Dialog
      open={open}
      onOpenChange={(next) => {
        if (next) return;

        setBusy(false);
        setError(null);
        onResult(false);
      }}
    >
      <DialogContent showCloseButton={false} className="max-w-lg">
        <DialogHeader>
          <DialogTitle className="text-lg text-text-primary">
            {notice?.heading ?? "Voice sessions"}
          </DialogTitle>
          {!notice && (
            <DialogDescription>
              The privacy notice is being updated. Voice sessions are unavailable until then.
            </DialogDescription>
          )}
        </DialogHeader>

        {notice && (
          <div className="flex flex-col gap-2 text-text-secondary">
            {notice.paragraphs.map((paragraph) => (
              <p key={paragraph}>{paragraph}</p>
            ))}
          </div>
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
      </DialogContent>
    </Dialog>
  );
}
