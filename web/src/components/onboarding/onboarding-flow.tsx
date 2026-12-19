"use client";

import { useState } from "react";

import { GeminiTierDisclosure } from "@/components/ai/gemini-tier-disclosure";
import { keyUnavailableMessage } from "@/lib/ai/key-state";
import { stepLabels, stepOrder, type OnboardingStep, type OnboardingView } from "@/lib/onboarding/types";
import type { GeminiKeyMetadata } from "@/lib/onboarding/types";
import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { userMessage } from "@/lib/api/errors";
import { getNotice } from "@/lib/consent/notices";

type Profile = {
  displayName: string | null;
  currentRole: string | null;
  yearsExperience: number | null;
  defaultTargetLevel: string | null;
};

type Selection = {
  profileKey: string;
  displayName: string;
  description: string;
  isPrimary: boolean;
  selectedAt: string;
};

type CareerProfileOption = { key: string; displayName: string; description: string };

const levels = ["junior", "mid", "senior", "architect", "ai_assessed"];

export function OnboardingFlow({
  initialOnboarding,
  initialStep,
  editMode,
  returnUrl,
  profile,
  selections,
  careerProfiles,
  keyMetadata,
}: {
  initialOnboarding: OnboardingView;
  initialStep: OnboardingStep;
  editMode: boolean;
  returnUrl: string;
  profile: Profile;
  selections: Selection[];
  careerProfiles: CareerProfileOption[];
  keyMetadata: GeminiKeyMetadata;
}) {
  const [onboarding, setOnboarding] = useState(initialOnboarding);
  const [step, setStep] = useState<OnboardingStep>(initialStep);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [displayName, setDisplayName] = useState(profile.displayName ?? "");
  const [currentRole, setCurrentRole] = useState(profile.currentRole ?? "");
  const [years, setYears] = useState(profile.yearsExperience?.toString() ?? "");
  const [targetLevel, setTargetLevel] = useState(profile.defaultTargetLevel ?? "");
  const [selectedKeys, setSelectedKeys] = useState<string[]>(
    selections.length > 0 ? selections.map((row) => row.profileKey) : onboarding.steps.careerProfiles.selectedProfileKeys,
  );
  const [primaryKey, setPrimaryKey] = useState<string>(
    selections.find((row) => row.isPrimary)?.profileKey ?? onboarding.steps.careerProfiles.primaryProfileKey ?? "",
  );
  const [apiKey, setApiKey] = useState("");
  const [key, setKey] = useState(keyMetadata);
  const [ack, setAck] = useState(onboarding.steps.geminiKey.limitedModeAcknowledged);
  const notice = getNotice(onboarding.steps.consent.currentVersion);

  const stepComplete: Record<OnboardingStep, boolean> = {
    profile: onboarding.steps.profile.complete,
    "career-profiles": onboarding.steps.careerProfiles.complete,
    "gemini-key": onboarding.steps.geminiKey.complete,
    consent: onboarding.steps.consent.complete,
  };

  const refresh = async () => {
    invalidateBootstrap();
    const next = await apiFetch<OnboardingView>("/api/v1/onboarding");
    setOnboarding(next);
    if (!editMode && next.completedAt) {
      window.location.assign(returnUrl || "/");
      return next;
    }
    if (!editMode && next.currentStep) setStep(next.currentStep);
    return next;
  };

  const run = async (call: () => Promise<unknown>) => {
    setBusy(true);
    setError(null);
    try {
      await call();
      await refresh();
    } catch (caught) {
      setError(userMessage(caught, "Couldn't save. Try again."));
    } finally {
      setBusy(false);
    }
  };

  const saveProfile = () =>
    void run(async () => {
      await apiFetch("/api/v1/developer-profile", {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          displayName,
          currentRole,
          yearsExperience: years === "" ? null : Number(years),
          defaultTargetLevel: targetLevel === "" ? null : targetLevel,
        }),
      });
    });

  const saveSelections = () =>
    void run(async () => {
      await apiFetch("/api/v1/career-profile-selections", {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ profileKeys: selectedKeys, primaryProfileKey: primaryKey }),
      });
    });

  const saveKey = () =>
    void run(async () => {
      const saved = await apiFetch<GeminiKeyMetadata>("/api/v1/settings/gemini-key", {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ apiKey }),
      });
      setKey(saved);
      setApiKey("");
      setAck(false);
    });

  const continueLimited = () =>
    void run(async () => {
      const next = await apiFetch<OnboardingView>("/api/v1/onboarding/limited-mode", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ acknowledge: true }),
      });
      setAck(true);
      setOnboarding(next);
      if (!editMode && next.currentStep) setStep(next.currentStep);
    });

  const acceptConsent = () =>
    void run(async () => {
      await apiFetch("/api/v1/settings/consent", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ version: onboarding.steps.consent.currentVersion }),
      });
    });

  // eslint-disable-next-line @next/next/no-location-assign-relative-destination
  const finishEdit = () => window.location.assign("/settings");
  const canGoTo = (candidate: OnboardingStep) =>
    editMode || candidate === onboarding.currentStep || stepComplete[candidate];

  return (
    <main className="mx-auto flex min-h-screen w-full max-w-3xl flex-col gap-6 px-5 py-10 sm:px-8">
      <div className="flex flex-col gap-2">
        <p className="eyebrow text-text-muted">Onboarding</p>
        <h1 className="font-heading text-4xl font-semibold tracking-[-0.04em] text-text-primary">
          {editMode ? "Edit onboarding choices" : "Finish setting up your workspace"}
        </h1>
        <ol aria-label="Onboarding progress" className="mt-2 flex flex-wrap gap-2 text-sm">
          {stepOrder.map((item) => (
            <li key={item}>
              <button
                type="button"
                disabled={!canGoTo(item)}
                onClick={() => setStep(item)}
                aria-current={step === item ? "step" : undefined}
                className={`rounded-full border px-3 py-1 ${
                  step === item ? "border-primary bg-primary-subtle text-primary" : "border-border text-text-secondary"
                } disabled:opacity-50`}
              >
                {stepLabels[item]}
                {stepComplete[item] ? " ✓" : ""}
              </button>
            </li>
          ))}
        </ol>
      </div>

      <section className="flex flex-col gap-4 rounded-panel border border-border bg-surface p-5 shadow-[var(--shadow-low)] sm:p-7">
        {error && (
          <p role="alert" className="rounded-field border border-danger/30 bg-danger/5 px-3 py-2 text-sm text-danger">
            {error}
          </p>
        )}

        {step === "profile" && (
          <div className="flex flex-col gap-4">
            <h2 className="font-heading text-2xl font-semibold text-text-primary">Profile basics</h2>
            <label className="flex flex-col gap-1 text-sm font-medium text-text-primary">
              Display name
              <input className="field-input" value={displayName} maxLength={120} onChange={(event) => setDisplayName(event.target.value)} />
            </label>
            <label className="flex flex-col gap-1 text-sm font-medium text-text-primary">
              Current role
              <input className="field-input" value={currentRole} maxLength={160} onChange={(event) => setCurrentRole(event.target.value)} />
            </label>
            <label className="flex flex-col gap-1 text-sm font-medium text-text-primary">
              Years of experience (optional)
              <input className="field-input" type="number" min={0} max={60} step={0.1} value={years} onChange={(event) => setYears(event.target.value)} />
            </label>
            <label className="flex flex-col gap-1 text-sm font-medium text-text-primary">
              Default target level (optional)
              <select className="field-input" value={targetLevel} onChange={(event) => setTargetLevel(event.target.value)}>
                <option value="">No default</option>
                {levels.map((level) => (
                  <option key={level} value={level}>{level.replace("_", "-")}</option>
                ))}
              </select>
            </label>
            <div>
              <button type="button" className="rounded-field bg-primary px-4 py-2 text-sm font-medium text-primary-foreground disabled:opacity-50" disabled={busy || !displayName.trim() || !currentRole.trim()} onClick={saveProfile}>
                {busy ? "Saving." : "Save and continue"}
              </button>
            </div>
          </div>
        )}

        {step === "career-profiles" && (
          <div className="flex flex-col gap-4">
            <h2 className="font-heading text-2xl font-semibold text-text-primary">Choose your Career Profiles</h2>
            <p className="text-sm text-text-secondary">Select one or more profiles and choose the primary one for quick starts.</p>
            <ul className="flex flex-col gap-2">
              {careerProfiles.map((option) => {
                const checked = selectedKeys.includes(option.key);
                return (
                  <li key={option.key} className="rounded-field border border-border p-3">
                    <label className="flex items-start gap-2 text-sm">
                      <input
                        type="checkbox"
                        checked={checked}
                        onChange={(event) => {
                          if (event.target.checked) {
                            setSelectedKeys((current) => [...current, option.key]);
                            if (!primaryKey) setPrimaryKey(option.key);
                          } else {
                            const next = selectedKeys.filter((value) => value !== option.key);
                            setSelectedKeys(next);
                            if (primaryKey === option.key) setPrimaryKey(next[0] ?? "");
                          }
                        }}
                      />
                      <span>
                        <span className="font-medium text-text-primary">{option.displayName}</span>
                        <span className="block text-text-secondary">{option.description}</span>
                      </span>
                    </label>
                    {checked && (
                      <label className="mt-2 flex items-center gap-2 text-xs text-text-secondary">
                        <input type="radio" name="primary-profile" checked={primaryKey === option.key} onChange={() => setPrimaryKey(option.key)} />
                        Primary profile
                      </label>
                    )}
                  </li>
                );
              })}
            </ul>
            <div>
              <button type="button" className="rounded-field bg-primary px-4 py-2 text-sm font-medium text-primary-foreground disabled:opacity-50" disabled={busy || selectedKeys.length === 0 || !primaryKey} onClick={saveSelections}>
                {busy ? "Saving." : "Save and continue"}
              </button>
            </div>
          </div>
        )}

        {step === "gemini-key" && (
          <div className="flex flex-col gap-4">
            <h2 className="font-heading text-2xl font-semibold text-text-primary">Your Gemini API key</h2>
            <p className="text-sm text-text-secondary">
              AI features use your own Google Gemini Developer API key. The key is verified, encrypted at rest and never shown back.
            </p>
            {key.source === "app_managed" && key.state === "active" && (
              <p className="rounded-field border border-border bg-background px-3 py-2 text-sm text-text-secondary">
                This owner account uses the app-managed Gemini key. You can add your own key instead.
              </p>
            )}
            {key.maskedKey && (
              <p className="text-sm text-text-primary">Saved key: <span className="font-mono">{key.maskedKey}</span></p>
            )}
            {(key.state === "invalid" || key.state === "revoked") && (
              <p role="status" className="rounded-field border border-warning/30 bg-warning/5 px-3 py-2 text-sm text-text-secondary">
                {keyUnavailableMessage(key.state, false, key.source)}
              </p>
            )}
            <GeminiTierDisclosure tier={key.state === "active" ? key.tier : null} />
            <label className="flex flex-col gap-1 text-sm font-medium text-text-primary">
              Gemini API key
              <input
                className="field-input"
                type="password"
                autoComplete="off"
                value={apiKey}
                onChange={(event) => setApiKey(event.target.value)}
              />
            </label>
            <div className="flex flex-wrap items-center gap-2">
              <button type="button" className="rounded-field bg-primary px-4 py-2 text-sm font-medium text-primary-foreground disabled:opacity-50" disabled={busy || !apiKey.trim()} onClick={saveKey}>
                {busy ? "Verifying." : "Add & verify key"}
              </button>
              <label className="flex items-center gap-2 text-sm text-text-secondary">
                <input type="checkbox" checked={ack} onChange={(event) => setAck(event.target.checked)} />
                Continue without AI features (limited mode)
              </label>
              <button type="button" className="rounded-field border border-border px-4 py-2 text-sm font-medium text-text-primary disabled:opacity-50" disabled={busy || !ack} onClick={continueLimited}>
                Continue in limited mode
              </button>
            </div>
            <p className="text-xs text-text-muted">
              Limited mode keeps non-AI features available. You can add a key later in Settings; AI actions stay disabled until then.
            </p>
          </div>
        )}

        {step === "consent" && (
          <div className="flex flex-col gap-4">
            <h2 className="font-heading text-2xl font-semibold text-text-primary">{notice?.heading ?? "Privacy & AI consent"}</h2>
            <p className="text-sm text-text-secondary">Notice version {onboarding.steps.consent.currentVersion}</p>
            {(notice?.paragraphs ?? []).map((paragraph) => (
              <p key={paragraph} className="text-sm leading-relaxed text-text-secondary">{paragraph}</p>
            ))}
            <a href="/privacy" target="_blank" rel="noreferrer" className="tap-link text-sm font-medium text-primary hover:underline">
              Read the full privacy notice
            </a>
            <div className="flex flex-wrap gap-2">
              <button type="button" className="rounded-field bg-primary px-4 py-2 text-sm font-medium text-primary-foreground disabled:opacity-50" disabled={busy || !notice} onClick={acceptConsent}>
                {busy ? "Saving." : editMode ? "Save consent" : "Accept and finish"}
              </button>
              {editMode && (
                <button type="button" className="rounded-field border border-border px-4 py-2 text-sm font-medium text-text-primary" onClick={finishEdit}>
                  Back to Settings
                </button>
              )}
            </div>
          </div>
        )}

        {onboarding.completedAt && editMode && (
          <p role="status" className="text-sm text-success">All onboarding steps are complete.</p>
        )}
      </section>
    </main>
  );
}
