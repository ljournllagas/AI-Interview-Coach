"use client";

import { useState } from "react";

import { Button } from "@/components/ui/button";
import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import { getNotice } from "@/lib/consent/notices";

export type AiConsentState = "never" | "current" | "outdated" | "withdrawn";

export type AiConsent = {
  state: AiConsentState;
  acceptedVersion: string | null;
  acceptedAt: string | null;
  withdrawnAt: string | null;
  currentVersion: string;
};

const stateLabels: Record<AiConsentState, string> = {
  never: "Never given",
  current: "Current",
  outdated: "Outdated",
  withdrawn: "Withdrawn",
};

export function PrivacySection({ aiConsent }: { aiConsent: AiConsent }) {
  const [state, setState] = useState(aiConsent.state);
  const [busy, setBusy] = useState(false);
  const [saved, setSaved] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const notice = getNotice(aiConsent.currentVersion);

  const save = async (request: () => Promise<unknown>, nextState: AiConsentState) => {
    setBusy(true);
    setSaved(false);
    setError(null);

    try {
      await request();
      setState(nextState);
      setSaved(true);
      invalidateBootstrap();
    } catch (caught) {
      setError(
        caught instanceof ApiError && caught.status === 409
          ? "The privacy notice was updated. Reload to see the new version."
          : "Couldn't save. Your changes are still here; try again.",
      );
    } finally {
      setBusy(false);
    }
  };

  const accept = () =>
    save(
      () =>
        apiFetch("/api/v1/settings/consent", {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ version: aiConsent.currentVersion }),
        }),
      "current",
    );

  const withdraw = () =>
    save(() => apiFetch("/api/v1/settings/consent", { method: "DELETE" }), "withdrawn");

  return (
    <div className="flex flex-col gap-4">
      <p className="text-sm text-text-secondary">
        AI Consent: <span className="font-medium text-text-primary">{stateLabels[state]}</span>
      </p>

      {notice ? (
        <div className="flex flex-col gap-2 text-sm text-text-secondary">
          {notice.paragraphs.map((paragraph) => (
            <p key={paragraph}>{paragraph}</p>
          ))}
        </div>
      ) : (
        <p className="text-sm text-text-secondary">
          The privacy notice is being updated. AI features are unavailable until then.
        </p>
      )}

      {saved && (
        <p role="status" className="text-sm text-success">
          Saved
        </p>
      )}
      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}

      <div className="flex gap-2">
        {notice && state !== "current" && (
          <Button disabled={busy} onClick={accept}>
            Accept
          </Button>
        )}
        {notice && (state === "current" || state === "outdated") && (
          <Button variant="outline" disabled={busy} onClick={withdraw}>
            Withdraw
          </Button>
        )}
      </div>
    </div>
  );
}
