"use client";

import { CheckCircle2 } from "lucide-react";
import { useEffect, useState } from "react";

import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import { clearDraft, readDraft, writeDraft } from "@/lib/unsaved-drafts";
import { useUnsavedChanges } from "@/lib/use-unsaved-changes";

export type DeveloperProfile = {
  displayName: string | null;
  currentRole: string | null;
  yearsExperience: number | null;
  defaultCareerProfileKey: string | null;
  defaultTargetLevel: string | null;
};

export type CareerProfileOption = { key: string; displayName: string };

const targetLevels = [
  { value: "junior", label: "Junior" },
  { value: "mid", label: "Mid" },
  { value: "senior", label: "Senior" },
  { value: "architect", label: "Architect" },
  { value: "ai_assessed", label: "AI-assessed" },
];

const fieldClass = "field-input";

function yearsValidationError(value: string): string | null {
  const trimmed = value.trim();
  if (trimmed === "") return null;

  const years = Number(trimmed);
  if (
    !Number.isFinite(years) ||
    years < 0 ||
    years > 60 ||
    Math.abs(years * 10 - Math.round(years * 10)) > 1e-9
  ) {
    return "Years of experience must be between 0 and 60 with at most one decimal place.";
  }

  return null;
}

type ProfileDraft = {
  displayName: string;
  currentRole: string;
  yearsExperience: string;
  careerProfileKey: string;
  defaultTargetLevel: string;
};

export function DeveloperProfileForm({
  initialProfile,
  careerProfiles,
  account,
}: {
  initialProfile: DeveloperProfile;
  careerProfiles: CareerProfileOption[] | null;
  account: string;
}) {
  // Scoped per account so a draft is never restored into another session on this browser.
  const draftKey = `settings-profile:${account}`;
  const [displayName, setDisplayName] = useState(initialProfile.displayName ?? "");
  const [currentRole, setCurrentRole] = useState(initialProfile.currentRole ?? "");
  const [yearsExperience, setYearsExperience] = useState(
    initialProfile.yearsExperience?.toString() ?? "",
  );
  const [careerProfileKey, setCareerProfileKey] = useState(
    initialProfile.defaultCareerProfileKey ?? "",
  );
  const [defaultTargetLevel, setDefaultTargetLevel] = useState(
    initialProfile.defaultTargetLevel ?? "",
  );
  const [saving, setSaving] = useState(false);
  const [saved, setSaved] = useState(false);
  const [restored, setRestored] = useState(false);
  // The fields stay hidden until the draft read settles, so the server value never flashes.
  const [ready, setReady] = useState(false);
  const [baseline, setBaseline] = useState(initialProfile);
  const [error, setError] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({});

  const dirty =
    displayName !== (baseline.displayName ?? "") ||
    currentRole !== (baseline.currentRole ?? "") ||
    yearsExperience !== (baseline.yearsExperience?.toString() ?? "") ||
    careerProfileKey !== (baseline.defaultCareerProfileKey ?? "") ||
    defaultTargetLevel !== (baseline.defaultTargetLevel ?? "");

  // History navigation skips the leave guard, so the edits survive in a draft.
  // The draft is only readable on the client, after hydration.
  /* eslint-disable react-hooks/set-state-in-effect -- one-time restore of a saved draft */
  useEffect(() => {
    const draft = readDraft<ProfileDraft>(draftKey);
    if (draft) {
      setDisplayName(draft.displayName);
      setCurrentRole(draft.currentRole);
      setYearsExperience(draft.yearsExperience);
      setCareerProfileKey(draft.careerProfileKey);
      setDefaultTargetLevel(draft.defaultTargetLevel);
      setRestored(true);
    }

    setReady(true);
  }, [draftKey]);
  /* eslint-enable react-hooks/set-state-in-effect */

  useEffect(() => {
    if (!dirty) {
      clearDraft(draftKey);
      return;
    }

    writeDraft(draftKey, {
      displayName,
      currentRole,
      yearsExperience,
      careerProfileKey,
      defaultTargetLevel,
    });
  }, [draftKey, dirty, displayName, currentRole, yearsExperience, careerProfileKey, defaultTargetLevel]);

  useUnsavedChanges(dirty);

  const submit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const yearsError = yearsValidationError(yearsExperience);
    if (yearsError) {
      setSaved(false);
      setError(null);
      setFieldErrors({ yearsExperience: [yearsError] });
      document.getElementById("years-experience")?.focus();
      return;
    }

    setSaving(true);
    setSaved(false);
    setError(null);
    setFieldErrors({});

    const next = {
      displayName: displayName.trim() || null,
      currentRole: currentRole.trim() || null,
      yearsExperience: yearsExperience === "" ? null : Number(yearsExperience),
      defaultCareerProfileKey:
        careerProfiles === null
          ? initialProfile.defaultCareerProfileKey
          : careerProfileKey || null,
      defaultTargetLevel: defaultTargetLevel || null,
    };

    try {
      await apiFetch("/api/v1/developer-profile", {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(next),
      });
      setBaseline(next);
      setDisplayName(next.displayName ?? "");
      setCurrentRole(next.currentRole ?? "");
      setYearsExperience(next.yearsExperience === null ? "" : String(next.yearsExperience));
      setSaved(true);
      setRestored(false);
    } catch (caught) {
      if (caught instanceof ApiError && caught.fieldErrors) {
        setFieldErrors(caught.fieldErrors);
      } else {
        setError("Couldn't save. Your changes are still here; try again.");
      }
    } finally {
      setSaving(false);
    }
  };

  const messages = (field: string) =>
    fieldErrors[field]?.length ? (
      <div id={`${field}-error`} role="alert" className="flex flex-col gap-1">
        {fieldErrors[field].map((message) => (
          <p key={message} className="text-sm text-danger">
            {message}
          </p>
        ))}
      </div>
    ) : null;

  if (!ready) {
    return (
      <div className="flex flex-col gap-4" aria-hidden>
        {[0, 1, 2, 3, 4].map((row) => (
          <div key={row} className="flex flex-col gap-2">
            <div className="h-3 w-24 animate-pulse rounded-full bg-text-muted/25" />
            <div className="h-11 animate-pulse rounded-[var(--radius-control)] bg-text-muted/25" />
          </div>
        ))}
      </div>
    );
  }

  return (
    <form onSubmit={submit} noValidate className="flex flex-col gap-4">
      <div className="flex flex-col gap-2">
        <label htmlFor="display-name" className="text-sm font-medium text-text-primary">
          Display name
        </label>
        <input
          id="display-name"
          value={displayName}
          maxLength={120}
          aria-invalid={fieldErrors.displayName ? true : undefined}
          aria-describedby={fieldErrors.displayName ? "displayName-error" : undefined}
          onChange={(event) => setDisplayName(event.target.value)}
          className={fieldClass}
        />
        {messages("displayName")}
      </div>

      <div className="flex flex-col gap-2">
        <label htmlFor="current-role" className="text-sm font-medium text-text-primary">
          Current role
        </label>
        <input
          id="current-role"
          value={currentRole}
          maxLength={160}
          aria-invalid={fieldErrors.currentRole ? true : undefined}
          aria-describedby={fieldErrors.currentRole ? "currentRole-error" : undefined}
          onChange={(event) => setCurrentRole(event.target.value)}
          className={fieldClass}
        />
        {messages("currentRole")}
      </div>

      <div className="flex flex-col gap-2">
        <label htmlFor="years-experience" className="text-sm font-medium text-text-primary">
          Years of experience
        </label>
        <input
          id="years-experience"
          type="number"
          min={0}
          max={60}
          step={0.1}
          value={yearsExperience}
          aria-invalid={fieldErrors.yearsExperience ? true : undefined}
          aria-describedby={fieldErrors.yearsExperience ? "yearsExperience-error" : undefined}
          onChange={(event) => {
            setYearsExperience(event.target.value);
            if (fieldErrors.yearsExperience) {
              setFieldErrors((current) => {
                const next = { ...current };
                delete next.yearsExperience;
                return next;
              });
            }
          }}
          className={fieldClass}
        />
        {messages("yearsExperience")}
      </div>

      <div className="flex flex-col gap-2">
        <label htmlFor="career-profile" className="text-sm font-medium text-text-primary">
          Default Career Profile
        </label>
        <select
          id="career-profile"
          disabled={careerProfiles === null}
          value={careerProfileKey}
          onChange={(event) => setCareerProfileKey(event.target.value)}
          aria-describedby={careerProfiles === null ? "career-profile-help" : undefined}
          className={fieldClass}
        >
          {careerProfiles === null ? (
            <option value={careerProfileKey}>{careerProfileKey || "None"}</option>
          ) : (
            <>
              <option value="">None</option>
              {careerProfiles.map(({ key, displayName }) => (
                <option key={key} value={key}>
                  {displayName}
                </option>
              ))}
              {careerProfileKey && !careerProfiles.some(({ key }) => key === careerProfileKey) && (
                <option value={careerProfileKey}>No longer available</option>
              )}
            </>
          )}
        </select>
        {careerProfiles === null && (
          <p id="career-profile-help" className="text-sm text-text-muted">
            Career Profiles couldn&apos;t be loaded.
          </p>
        )}
        {messages("defaultCareerProfileKey")}
      </div>

      <div className="flex flex-col gap-2">
        <label htmlFor="target-level" className="text-sm font-medium text-text-primary">
          Default Target Level
        </label>
        <select
          id="target-level"
          value={defaultTargetLevel}
          onChange={(event) => setDefaultTargetLevel(event.target.value)}
          className={fieldClass}
        >
          <option value="">No default</option>
          {targetLevels.map(({ value, label }) => (
            <option key={value} value={value}>
              {label}
            </option>
          ))}
        </select>
        {messages("defaultTargetLevel")}
      </div>

      {saved && (
        <p role="status" className="flex items-center gap-1.5 text-sm text-success">
          <CheckCircle2 aria-hidden className="size-4" />
          Saved
        </p>
      )}
      {restored && (
        <p role="status" className="text-sm text-text-secondary">
          Restored your unsaved changes
        </p>
      )}
      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}

      <div className="flex flex-wrap items-center gap-3">
        <Button type="submit" variant="outline" disabled={saving || !dirty}>
          {saving ? "Saving…" : "Save profile"}
        </Button>
        {dirty && !saving && (
          <span className="text-xs font-medium text-warning">Unsaved changes</span>
        )}
        {!dirty && !saving && (
          <span className="text-xs text-text-muted">Nothing to save yet</span>
        )}
      </div>
    </form>
  );
}
