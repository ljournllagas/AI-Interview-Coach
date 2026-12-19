"use client";

import { useState } from "react";

import { GeminiTierDisclosure } from "@/components/ai/gemini-tier-disclosure";
import { Button } from "@/components/ui/button";
import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { aiErrorAction } from "@/lib/api/ai-errors";
import { userMessage } from "@/lib/api/errors";
import type { GeminiKeyMetadata } from "@/lib/onboarding/types";

export function GeminiKeySection({
  initialMetadata,
  isOwner,
  limitedModeAcknowledged,
}: {
  initialMetadata: GeminiKeyMetadata;
  isOwner: boolean;
  limitedModeAcknowledged: boolean;
}) {
  const [metadata, setMetadata] = useState(initialMetadata);
  const [apiKey, setApiKey] = useState("");
  const [busy, setBusy] = useState(false);
  const [status, setStatus] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const fail = (caught: unknown, fallback: string) => {
    const action = aiErrorAction(caught);
    setError(action?.message ?? userMessage(caught, fallback));
  };

  const run = async (call: () => Promise<GeminiKeyMetadata>, success: string) => {
    setBusy(true);
    setStatus(null);
    setError(null);
    try {
      const next = await call();
      setMetadata(next);
      invalidateBootstrap();
      setStatus(success);
    } catch (caught) {
      fail(caught, "Couldn't update the Gemini API key. Try again.");
    } finally {
      setBusy(false);
    }
  };

  const save = () =>
    void run(
      () =>
        apiFetch<GeminiKeyMetadata>("/api/v1/settings/gemini-key", {
          method: "PUT",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ apiKey }),
        }),
      "API key saved and verified",
    );

  const revoke = () =>
    void run(
      async () => {
        await apiFetch("/api/v1/settings/gemini-key", { method: "DELETE" });
        return apiFetch<GeminiKeyMetadata>("/api/v1/settings/gemini-key");
      },
      "API key revoked",
    );

  const toggleOwnerKey = (enabled: boolean) =>
    void run(
      () =>
        apiFetch<GeminiKeyMetadata>("/api/v1/settings/gemini-key/app-managed", {
          method: "PUT",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ enabled }),
        }),
      enabled ? "App-managed key enabled" : "App-managed key disabled",
    );

  return (
    <div className="flex flex-col gap-3">
      <div className="flex flex-wrap items-center gap-2 text-sm text-text-secondary">
        <span>
          {metadata.state === "active"
            ? metadata.source === "app_managed"
              ? "App-managed Gemini key (owner)"
              : `Saved key: ${metadata.maskedKey}`
            : metadata.state === "invalid"
              ? "Your Gemini API key was rejected by Google."
              : metadata.state === "revoked"
                ? "Your Gemini API key was revoked."
                : "No Gemini API key added."}
        </span>
        {limitedModeAcknowledged && metadata.state !== "active" && (
          <span className="rounded-full bg-warning/10 px-2 py-0.5 text-xs text-warning">Limited mode</span>
        )}
      </div>
      {metadata.state === "active" && <GeminiTierDisclosure tier={metadata.tier} />}
      {metadata.state !== "active" && (
        <div className="flex flex-col gap-1 rounded-field border border-warning/30 bg-warning/5 px-3 py-2 text-sm text-text-secondary">
          <p>AI features require your own Gemini API key. Add one below; everything else stays usable.</p>
          <a href="#gemini-key" className="w-fit font-medium text-primary underline-offset-2 hover:underline">Add API key</a>
        </div>
      )}
      <label className="flex flex-col gap-1 text-sm font-medium text-text-primary">
        {metadata.state === "active" && metadata.source === "personal" ? "Replace Gemini API key" : "Gemini API key"}
        <input
          className="field-input"
          type="password"
          autoComplete="off"
          value={apiKey}
          onChange={(event) => setApiKey(event.target.value)}
        />
      </label>
      <div className="flex flex-wrap gap-2">
        <Button disabled={busy || apiKey.trim() === ""} onClick={save}>
          {busy ? "Saving." : metadata.state === "active" && metadata.source === "personal" ? "Replace key" : "Add API key"}
        </Button>
        {metadata.state === "active" && metadata.source === "personal" && (
          <Button variant="outline" disabled={busy} onClick={revoke}>Revoke key</Button>
        )}
      </div>
      {isOwner && (
        <label className="flex items-center gap-2 text-sm text-text-secondary">
          <input
            type="checkbox"
            checked={metadata.appManagedKeyEnabled === true}
            disabled={busy}
            onChange={(event) => toggleOwnerKey(event.target.checked)}
          />
          Use the app-managed Gemini key for this owner account
        </label>
      )}
      {status && <p role="status" className="text-sm text-success">{status}</p>}
      {error && <p role="alert" className="text-sm text-danger">{error}</p>}
    </div>
  );
}
