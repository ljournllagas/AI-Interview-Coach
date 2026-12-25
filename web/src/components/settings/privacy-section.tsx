"use client";

import { CheckCircle2 } from "lucide-react";
import Link from "next/link";
import { useState } from "react";

import { VoiceConsentModal } from "@/components/consent/voice-consent-modal";
import { Button } from "@/components/ui/button";
import { StatusPill } from "@/components/ui/status-pill";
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

const defaultVoiceConsent: AiConsent = {
  state: "never",
  acceptedVersion: null,
  acceptedAt: null,
  withdrawnAt: null,
  currentVersion: "",
};

function VoiceConsentRow({ voiceConsent }: { voiceConsent: AiConsent }) {
  const [state, setState] = useState(voiceConsent.state);
  const [busy, setBusy] = useState(false);
  const [saved, setSaved] = useState(false);
  const [modalOpen, setModalOpen] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const withdraw = async () => {
    setBusy(true);
    setSaved(false);
    setError(null);
    try {
      await apiFetch("/api/v1/settings/voice-consent", { method: "DELETE" });
      setState("withdrawn");
      invalidateBootstrap();
    } catch {
      setError("Couldn't save. Try again.");
    } finally {
      setBusy(false);
    }
  };

  const consentResult = (accepted: boolean) => {
    setModalOpen(false);
    if (accepted) {
      setState("current");
      setSaved(true);
    }
  };

  return (
    <div className="flex flex-col gap-2 border-t border-border pt-4">
      <div className="flex flex-wrap items-center gap-2">
        <p className="text-sm font-medium text-text-primary">Voice consent</p>
        <StatusPill
          tone={
            state === "current"
              ? "success"
              : state === "outdated"
                ? "warning"
                : state === "withdrawn"
                  ? "danger"
                  : "neutral"
          }
        >
          {stateLabels[state]}
        </StatusPill>
      </div>
      <p className="max-w-lg text-sm text-text-secondary">
        Voice interviews use your microphone and send audio to Google Gemini Live. Only the text
        transcript is stored, and Google may temporarily keep Live session context while session
        resumption is enabled.
      </p>
      {saved && (
        <p role="status" className="flex items-center gap-1.5 text-sm text-success">
          <CheckCircle2 aria-hidden className="size-4" />
          Saved
        </p>
      )}
      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}
      <div className="flex flex-wrap items-center gap-2">
        {state !== "current" && (
          <Button variant="outline" disabled={busy} onClick={() => setModalOpen(true)}>
            Accept voice consent
          </Button>
        )}
        {(state === "current" || state === "outdated") && (
          <Button variant="outline" disabled={busy} onClick={withdraw}>
            Withdraw voice consent
          </Button>
        )}
        <Link
          href="/privacy#voice"
          className="tap-link inline-flex min-h-11 items-center text-sm font-medium text-primary hover:underline"
        >
          Read voice notice
        </Link>
      </div>
      <VoiceConsentModal
        version={voiceConsent.currentVersion}
        open={modalOpen}
        onResult={consentResult}
      />
    </div>
  );
}

export function PrivacySection({
  aiConsent,
  voiceConsent = defaultVoiceConsent,
}: {
  aiConsent: AiConsent;
  voiceConsent?: AiConsent;
}) {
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
      <div className="flex flex-wrap items-center gap-2">
        <StatusPill
          tone={
            state === "current"
              ? "success"
              : state === "outdated"
                ? "warning"
                : state === "withdrawn"
                  ? "danger"
                  : "neutral"
          }
        >
          {stateLabels[state]}
        </StatusPill>
        <p className="text-sm text-text-secondary">
          {state === "current"
            ? "You accepted the current AI notice."
            : state === "outdated"
              ? "The AI notice changed. Review and accept the current version."
              : state === "withdrawn"
                ? "AI features are off until you accept the notice again."
                : "Review what is sent to Google Gemini before using AI features."}
        </p>
      </div>

      {notice ? (
        <ul className="flex max-w-lg list-disc flex-col gap-1.5 pl-5 text-sm leading-relaxed text-text-secondary">
          {notice.paragraphs.map((paragraph) => (
            <li key={paragraph}>{paragraph}</li>
          ))}
        </ul>
      ) : (
        <div className="flex flex-col gap-2 rounded-field border border-warning/30 bg-warning/5 p-3">
          <p className="text-sm text-text-secondary">
            The privacy notice for this version isn&apos;t available yet. AI features stay off
            until it is.
          </p>
          <div>
            <Button variant="outline" onClick={() => window.location.reload()}>
              Reload
            </Button>
          </div>
        </div>
      )}

      {saved && (
        <p role="status" className="flex items-center gap-1.5 text-sm text-success">
          <CheckCircle2 aria-hidden className="size-4" />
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

      <VoiceConsentRow voiceConsent={voiceConsent} />
    </div>
  );
}
