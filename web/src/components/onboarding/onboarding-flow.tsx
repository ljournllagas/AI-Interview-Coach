"use client";

import { Check, ChevronRight, ExternalLink } from "lucide-react";
import { useEffect, useRef, useState } from "react";

import { GeminiTierDisclosure } from "@/components/ai/gemini-tier-disclosure";
import { BrandLockup } from "@/components/app-shell/brand-mark";
import { ThemeToggle } from "@/components/app-shell/header";
import { choiceFrom, nameUpdate } from "@/components/leaderboards/name-fields";
import { LeaderboardChoice, leaderboardNotice } from "@/components/leaderboards/notice-dialog";
import { SampleReportLink } from "@/components/sample-report/sample-report-link";
import { Button, LinkButton } from "@/components/ui/button";
import { SignalWave } from "@/components/ui/signal-wave";
import { GEMINI_KEY_URL, keyUnavailableMessage } from "@/lib/ai/key-state";
import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { userMessage } from "@/lib/api/errors";
import { profilePresentation } from "@/lib/career-profiles/presentation";
import { getNotice, noticeUpdatedLabel } from "@/lib/consent/notices";
import { saveLeaderboardMe } from "@/lib/leaderboards/api";
import type { LeaderboardMe } from "@/lib/leaderboards/types";
import { inferTargetLevel } from "@/lib/onboarding/infer-level";
import { suggestedProfileKeys } from "@/lib/onboarding/profile-suggestions";
import {
  stepLabels,
  stepOrder,
  type GeminiKeyMetadata,
  type OnboardingStep,
  type OnboardingView,
} from "@/lib/onboarding/types";
import { cn } from "@/lib/utils";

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

type KeyChoice = "key" | "limited";

// The labels used across the app; AI-assessed says in plain words what it does.
const levels = [
  { value: "junior", label: "Junior" },
  { value: "mid", label: "Mid-level" },
  { value: "senior", label: "Senior" },
  { value: "architect", label: "Architect" },
  { value: "ai_assessed", label: "AI-assessed (level set from your answers)" },
];

/** One line per onboarding step, so the left panel lists the same steps the stepper counts. */
const stageExpectations: Record<OnboardingStep, string> = {
  profile: "Tell us your name, role and target level",
  "career-profiles": "Pick your Career Profiles and a primary one",
  "gemini-key": "Add a Gemini API key, or continue in limited mode",
  consent: "Review what is sent to Gemini and accept the notice",
};

function consentHighlights(version: string, paragraphs: string[]) {
  if (version === "2026-12-24-leaderboards") {
    return [
      {
        lead: "What is sent",
        text: "Your Developer Profile, documents, interview plan, answers, transcripts, submitted code and Guided Study content, including any requested lesson focus or style, and the lesson section, reference document or Prep Bank content, or the interview report item, you choose to explain with its explanation type, go to Google Gemini using your own API key (the workspace owner may use the app-managed key).",
      },
      {
        lead: "How Google uses it",
        text: "Free-tier Gemini content may be used by Google to improve its products; paid-tier content is not. We tell you in the app if your key's tier cannot be confirmed.",
      },
      {
        lead: "Your controls",
        text: "Your content stays private to your account. If you show yourself on leaderboards, other signed-in users see your leaderboard name and results. Your key is stored encrypted at rest and never shown back.",
      },
      {
        lead: "Withdrawing or deleting",
        text: "Withdrawing consent keeps your saved history available and stops AI features. Deleting your data or account removes your stored key.",
      },
    ];
  }

  if (version === "2026-12-23-report-explainer") {
    return [
      {
        lead: "What is sent",
        text: "Your Developer Profile, documents, interview plan, answers, transcripts, submitted code and Guided Study content, including any requested lesson focus or style, and the lesson section, reference document or Prep Bank content, or the interview report item, you choose to explain with its explanation type, go to Google Gemini using your own API key (the workspace owner may use the app-managed key).",
      },
      {
        lead: "How Google uses it",
        text: "Free-tier Gemini content may be used by Google to improve its products; paid-tier content is not. We tell you in the app if your key's tier cannot be confirmed.",
      },
      {
        lead: "Your controls",
        text: "Each account is isolated, and your key is stored encrypted at rest and never shown back.",
      },
      {
        lead: "Withdrawing or deleting",
        text: "Withdrawing consent keeps your saved history available and stops AI features. Deleting your data or account removes your stored key.",
      },
    ];
  }

  if (version === "2026-12-22-grounded-explainer") {
    return [
      {
        lead: "What is sent",
        text: "Your Developer Profile, documents, interview plan, answers, transcripts, submitted code and Guided Study content, including any requested lesson focus or style, and the lesson section, reference document or Prep Bank content you choose to explain with its explanation type, go to Google Gemini using your own API key (the workspace owner may use the app-managed key).",
      },
      {
        lead: "How Google uses it",
        text: "Free-tier Gemini content may be used by Google to improve its products; paid-tier content is not. We tell you in the app if your key's tier cannot be confirmed.",
      },
      {
        lead: "Your controls",
        text: "Each account is isolated, and your key is stored encrypted at rest and never shown back.",
      },
      {
        lead: "Withdrawing or deleting",
        text: "Withdrawing consent keeps your saved history available and stops AI features. Deleting your data or account removes your stored key.",
      },
    ];
  }

  if (version === "2026-12-21-study-focus") {
    return [
      {
        lead: "What is sent",
        text: "Your Developer Profile, documents, interview plan, answers, transcripts, submitted code and Guided Study content, including any requested lesson focus or style, go to Google Gemini using your own API key (the workspace owner may use the app-managed key).",
      },
      {
        lead: "How Google uses it",
        text: "Free-tier Gemini content may be used by Google to improve its products; paid-tier content is not. We tell you in the app if your key's tier cannot be confirmed.",
      },
      {
        lead: "Your controls",
        text: "Each account is isolated, and your key is stored encrypted at rest and never shown back.",
      },
      {
        lead: "Withdrawing or deleting",
        text: "Withdrawing consent keeps your saved history available and stops AI features. Deleting your data or account removes your stored key.",
      },
    ];
  }

  if (version === "2026-12-19-user-keys") {
    return [
      {
        lead: "What is sent",
        text: "Your Developer Profile, documents, interview plan, answers, transcripts, submitted code and Guided Study content go to Google Gemini using your own API key (the workspace owner may use the app-managed key).",
      },
      {
        lead: "How Google uses it",
        text: "Free-tier Gemini content may be used by Google to improve its products; paid-tier content is not. We tell you in the app if your key's tier cannot be confirmed.",
      },
      {
        lead: "Your controls",
        text: "Each account is isolated, and your key is stored encrypted at rest and never shown back.",
      },
      {
        lead: "Withdrawing or deleting",
        text: "Withdrawing consent keeps your saved history available and stops AI features. Deleting your data or account removes your stored key.",
      },
    ];
  }

  const leads = ["What is sent", "How Google uses it", "Your controls", "Withdrawing or deleting"];
  return paragraphs.map((paragraph, index) => ({
    lead: leads[index] ?? "Also",
    text: paragraph,
  }));
}

export function OnboardingFlow({
  initialOnboarding,
  initialStep,
  editMode,
  returnUrl,
  profile,
  selections,
  careerProfiles,
  keyMetadata,
  leaderboard,
}: {
  initialOnboarding: OnboardingView;
  initialStep: OnboardingStep;
  editMode: boolean;
  returnUrl: string;
  profile: Profile;
  selections: Selection[];
  careerProfiles: CareerProfileOption[];
  keyMetadata: GeminiKeyMetadata;
  /** Null when the API has no leaderboard route. */
  leaderboard: LeaderboardMe | null;
}) {
  const [onboarding, setOnboarding] = useState(initialOnboarding);
  const [step, setStep] = useState<OnboardingStep>(initialStep);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [displayName, setDisplayName] = useState(profile.displayName ?? "");
  const [currentRole, setCurrentRole] = useState(profile.currentRole ?? "");
  const [years, setYears] = useState(profile.yearsExperience?.toString() ?? "");
  // A saved level always wins. Without one, the level the role names is pre-selected, and it
  // follows the role until the learner picks a level themselves.
  const [levelChosen, setLevelChosen] = useState(profile.defaultTargetLevel !== null);
  const [targetLevel, setTargetLevel] = useState(
    profile.defaultTargetLevel ?? inferTargetLevel(profile.currentRole) ?? "",
  );
  const levelSuggested = !levelChosen && targetLevel !== "";
  const [selectedKeys, setSelectedKeys] = useState<string[]>(
    selections.length > 0
      ? selections.map((row) => row.profileKey)
      : onboarding.steps.careerProfiles.selectedProfileKeys,
  );
  const [primaryKey, setPrimaryKey] = useState<string>(
    selections.find((row) => row.isPrimary)?.profileKey ??
      onboarding.steps.careerProfiles.primaryProfileKey ??
      "",
  );
  const [apiKey, setApiKey] = useState("");
  const [key, setKey] = useState(keyMetadata);
  const [keyChoice, setKeyChoice] = useState<KeyChoice>(
    onboarding.steps.geminiKey.limitedModeAcknowledged ? "limited" : "key",
  );
  const notice = getNotice(onboarding.steps.consent.currentVersion);
  const [leaderboardValue, setLeaderboardValue] = useState(() => (leaderboard ? choiceFrom(leaderboard) : null));
  const [namePending, setNamePending] = useState(false);
  // A step change removes the control that had focus. First load is left alone.
  const shownStepRef = useRef(initialStep);
  useEffect(() => {
    if (shownStepRef.current === step) return;
    shownStepRef.current = step;
    document.getElementById("onboarding-step-title")?.focus();
  }, [step]);

  const stepComplete: Record<OnboardingStep, boolean> = {
    profile: onboarding.steps.profile.complete,
    "career-profiles": onboarding.steps.careerProfiles.complete,
    "gemini-key": onboarding.steps.geminiKey.complete,
    consent: onboarding.steps.consent.complete,
  };
  const stepIndex = stepOrder.indexOf(step);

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

  const run = async (call: () => Promise<unknown>): Promise<boolean> => {
    setBusy(true);
    setError(null);
    try {
      await call();
      await refresh();
      return true;
    } catch (caught) {
      setError(userMessage(caught, "Couldn't save. Try again."));
      return false;
    } finally {
      setBusy(false);
    }
  };

  const advanceAfterSave = () => {
    if (!editMode) return;
    const next = stepOrder[stepOrder.indexOf(step) + 1];
    if (next) setStep(next);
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
    }).then((ok) => {
      if (ok) advanceAfterSave();
    });

  const saveSelections = () =>
    void run(async () => {
      await apiFetch("/api/v1/career-profile-selections", {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ profileKeys: selectedKeys, primaryProfileKey: primaryKey }),
      });
    }).then((ok) => {
      if (ok) advanceAfterSave();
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
    });

  const continueLimited = () =>
    void run(async () => {
      const next = await apiFetch<OnboardingView>("/api/v1/onboarding/limited-mode", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ acknowledge: true }),
      });
      setOnboarding(next);
    }).then((ok) => {
      if (ok && editMode) setStep("consent");
    });

  // eslint-disable-next-line @next/next/no-location-assign-relative-destination
  const finishEdit = () => window.location.assign("/settings");

  const acceptConsent = () =>
    void run(async () => {
      // Leaderboard choice first: if it fails, the user is not through onboarding yet and can correct it.
      if (leaderboardValue) await saveLeaderboardMe(nameUpdate(leaderboardValue));
      await apiFetch("/api/v1/settings/consent", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ version: onboarding.steps.consent.currentVersion }),
      });
    }).then((ok) => {
      if (ok && editMode) finishEdit();
    });

  const canGoTo = (candidate: OnboardingStep) =>
    editMode || candidate === onboarding.currentStep || stepComplete[candidate];

  const suggestedKeys = suggestedProfileKeys(
    currentRole,
    careerProfiles.map((option) => option.key),
  );
  const orderedProfiles = [...careerProfiles].sort((left, right) => {
    const leftIndex = suggestedKeys.indexOf(left.key);
    const rightIndex = suggestedKeys.indexOf(right.key);
    if (leftIndex === -1 && rightIndex === -1) return 0;
    if (leftIndex === -1) return 1;
    if (rightIndex === -1) return -1;
    return leftIndex - rightIndex;
  });

  const profileSaveBlocked = !displayName.trim() || !currentRole.trim();
  const selectionBlocked = selectedKeys.length === 0 || !primaryKey;
  const primaryProfileName =
    careerProfiles.find((option) => option.key === primaryKey)?.displayName ?? primaryKey;
  const highlights = notice ? consentHighlights(onboarding.steps.consent.currentVersion, notice.paragraphs) : [];
  const selectedProfiles = orderedProfiles.filter((option) => selectedKeys.includes(option.key));

  const keyForm = (
    <div className="flex flex-col gap-3">
      <div className="flex flex-col gap-1.5">
        <label htmlFor="onboarding-gemini-key" className="field-label">
          Gemini API key
        </label>
        <input
          id="onboarding-gemini-key"
          className="field-input"
          type="password"
          autoComplete="off"
          placeholder="AIza…"
          value={apiKey}
          onChange={(event) => setApiKey(event.target.value)}
        />
      </div>
      <div className="flex flex-col gap-1.5">
        <p className="text-sm leading-relaxed text-text-secondary">
          Your key is verified with Google, stored encrypted at rest and never shown back.
        </p>
        <a
          href={GEMINI_KEY_URL}
          target="_blank"
          rel="noreferrer noopener"
          className="tap-link inline-flex min-h-11 w-fit items-center gap-1 text-sm font-medium text-primary underline-offset-2 hover:underline focus-visible:rounded focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--color-focus-ring)]"
        >
          Get a Gemini API key
          <ExternalLink aria-hidden className="size-3.5" />
        </a>
      </div>
      <div>
        <Button type="button" disabled={busy || !apiKey.trim()} onClick={() => void saveKey()}>
          {busy ? "Verifying…" : "Add & verify key"}
        </Button>
      </div>
    </div>
  );

  const limitedPanel = (
    <div className="flex flex-col gap-3 rounded-tile border border-border bg-background/50 p-4">
      <p className="text-sm leading-relaxed text-text-secondary">
        Key-free Interview Drills, Study workspaces and Career Profiles stay usable now. You can
        add a key later in Settings; AI actions stay off until you do.
      </p>
      <div>
        <Button type="button" disabled={busy} onClick={() => void continueLimited()}>
          {busy ? "Saving…" : "Continue in limited mode"}
        </Button>
      </div>
    </div>
  );

  return (
    <main className="relative min-h-screen overflow-hidden bg-background">
      <div aria-hidden className="studio-page-glow pointer-events-none absolute inset-0" />
      <div
        aria-hidden
        className="paper-dots pointer-events-none absolute inset-0 opacity-25 [mask-image:radial-gradient(70%_60%_at_50%_20%,black,transparent)]"
      />
      <div className="absolute top-4 right-4 z-30 sm:top-5 sm:right-5">
        <ThemeToggle />
      </div>

      <div className="relative mx-auto grid min-h-screen w-full max-w-[1180px] grid-cols-[minmax(0,1fr)] gap-5 px-4 py-5 sm:px-6 sm:py-7 lg:grid-cols-[minmax(19rem,0.82fr)_minmax(0,1.18fr)] lg:items-start lg:gap-6 lg:px-8 lg:py-8 xl:gap-8">
        <aside className="stage-panel flex min-w-0 flex-col gap-4 p-5 sm:gap-5 sm:p-7 lg:sticky lg:top-8 lg:min-h-[calc(100vh-4rem)] lg:justify-between lg:p-8">
          <div className="flex flex-col gap-4 sm:gap-5">
            <div className="pr-14">
              <BrandLockup onDark />
            </div>
            <div className="flex flex-col gap-2 sm:gap-2.5">
              <h1 className="font-heading text-3xl leading-[1.02] font-semibold tracking-[-0.04em] text-balance text-stage-text lg:text-4xl">
                {editMode ? "Edit your setup" : "Set up your rehearsal room"}
              </h1>
              <p className="max-w-md text-sm leading-relaxed text-stage-secondary sm:text-base">
                {editMode
                  ? "Update any part of your setup. Each step saves to your account, and your progress stays as it is."
                  : "Four short steps before your first rehearsal. You can change any of this later in Settings."}
              </p>
            </div>
            <div aria-hidden className="h-8 w-full max-w-xs sm:h-10">
              <SignalWave count={32} seed={23} />
            </div>
            <ol className="hidden flex-col gap-3 text-sm text-stage-secondary lg:flex">
              {stepOrder.map((stepKey, index) => (
                <li key={stepKey} className="flex items-start gap-2.5">
                  <span
                    aria-hidden
                    className="metric mt-0.5 grid size-5 shrink-0 place-items-center rounded-full border border-white/15 bg-white/[0.06] text-xs font-semibold text-stage-mint"
                  >
                    {index + 1}
                  </span>
                  <span>{stageExpectations[stepKey]}</span>
                </li>
              ))}
            </ol>
          </div>
          <p className="hidden border-t border-white/10 pt-4 text-sm leading-relaxed text-stage-muted lg:block">
            AI features use your own Gemini API key. Limited mode keeps Study workspaces, Career
            Profiles, available Coding Lab challenges and key-free Interview Drills usable.
          </p>
        </aside>

        <section className="flex min-w-0 flex-col gap-4">
          {editMode && (
            <div className="sticky top-2 z-20 flex flex-wrap items-center justify-between gap-3 rounded-tile border border-border bg-background/95 px-3.5 py-2 shadow-[var(--shadow-low)] backdrop-blur">
              <p className="text-sm text-text-secondary">
                Editing your setup — your saved progress is kept.
              </p>
              <LinkButton href="/settings" variant="outline" size="sm">
                Back to Settings
              </LinkButton>
            </div>
          )}

          <nav aria-label="Onboarding progress" className="flex flex-col gap-2">
            <p className="text-xs font-medium text-text-muted">
              Step {stepIndex + 1} of {stepOrder.length} · {stepLabels[step]}
            </p>
            <ol className="grid grid-cols-2 gap-2 sm:grid-cols-4">
              {stepOrder.map((item, index) => {
                const current = step === item;
                const complete = stepComplete[item];
                const showCheck = complete && !editMode;
                const clickable = !current && canGoTo(item);
                const label = (
                  <>
                    <span
                      aria-hidden
                      className={cn(
                        "metric grid size-6 shrink-0 place-items-center rounded-full border text-xs font-semibold",
                        current
                          ? "border-primary bg-primary text-primary-foreground"
                          : showCheck
                            ? "border-primary/40 bg-primary-subtle text-primary"
                            : "border-border bg-background text-text-muted",
                      )}
                    >
                      {showCheck ? <Check className="size-3.5" /> : index + 1}
                    </span>
                    <span className="min-w-0 leading-tight whitespace-normal">
                      {stepLabels[item]}
                    </span>
                  </>
                );

                return (
                  <li key={item} className="min-w-0">
                    {clickable ? (
                      <button
                        type="button"
                        onClick={() => setStep(item)}
                        aria-label={`Step ${index + 1} of ${stepOrder.length}: ${stepLabels[item]}${
                          showCheck ? " (complete)" : ""
                        }`}
                        className={cn(
                          "inline-flex min-h-11 w-full items-center gap-2 rounded-field border px-2.5 text-left text-sm transition-colors outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background",
                          showCheck
                            ? "border-border bg-surface text-text-primary hover:border-primary/50 hover:bg-primary-subtle/50"
                            : "border-border bg-background/40 text-text-secondary hover:border-border-strong hover:text-text-primary",
                        )}
                      >
                        {label}
                      </button>
                    ) : (
                      <div
                        aria-current={current ? "step" : undefined}
                        className={cn(
                          "inline-flex min-h-11 w-full items-center gap-2 rounded-field border px-2.5 text-sm",
                          current
                            ? "border-primary bg-primary-subtle font-medium text-primary shadow-[inset_0_0_0_1px_var(--color-primary)]"
                            : showCheck
                              ? "border-border bg-surface text-text-primary"
                              : "border-border bg-background/40 text-text-secondary",
                        )}
                      >
                        {label}
                      </div>
                    )}
                  </li>
                );
              })}
            </ol>
          </nav>

          <section
            aria-labelledby="onboarding-step-title"
            className="flex min-w-0 flex-col gap-5 rounded-panel border border-border bg-surface p-5 shadow-[var(--shadow-low)] sm:p-7"
          >
            {error && (
              <p
                role="alert"
                className="rounded-field border border-danger/30 bg-danger/5 px-3 py-2 text-sm text-danger"
              >
                {error}
              </p>
            )}

            {step === "profile" && (
              <div className="flex flex-col gap-4">
                <div className="flex flex-col gap-1">
                  <h2
                    id="onboarding-step-title"
                    tabIndex={-1}
                    className="font-heading text-2xl font-semibold tracking-[-0.03em] text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-surface"
                  >
                    Profile basics
                  </h2>
                  <p className="text-sm leading-relaxed text-text-secondary">
                    Used to prefill new interviews and tailor your learning track.
                  </p>
                </div>
                <div className="flex flex-col gap-1.5">
                  <label htmlFor="onboarding-display-name" className="field-label">
                    Display name
                  </label>
                  <input
                    id="onboarding-display-name"
                    className="field-input"
                    value={displayName}
                    maxLength={120}
                    autoComplete="name"
                    onChange={(event) => setDisplayName(event.target.value)}
                  />
                </div>
                <div className="flex flex-col gap-1.5">
                  <label htmlFor="onboarding-current-role" className="field-label">
                    Current role
                  </label>
                  <input
                    id="onboarding-current-role"
                    className="field-input"
                    value={currentRole}
                    maxLength={160}
                    autoComplete="organization-title"
                    onChange={(event) => {
                      const nextRole = event.target.value;
                      setCurrentRole(nextRole);
                      if (!levelChosen) setTargetLevel(inferTargetLevel(nextRole) ?? "");
                    }}
                  />
                  <p className="text-sm text-text-secondary">
                    We suggest matching Career Profiles from this in the next step.
                  </p>
                </div>
                <div className="grid gap-4 sm:grid-cols-2">
                  <div className="flex flex-col gap-1.5">
                    <label htmlFor="onboarding-years" className="field-label">
                      Years of experience (optional)
                    </label>
                    <input
                      id="onboarding-years"
                      className="field-input"
                      type="number"
                      inputMode="decimal"
                      min={0}
                      max={60}
                      step={0.1}
                      value={years}
                      onChange={(event) => setYears(event.target.value)}
                    />
                  </div>
                  <div className="flex flex-col gap-1.5">
                    <label htmlFor="onboarding-level" className="field-label">
                      Default target level (optional)
                    </label>
                    <select
                      id="onboarding-level"
                      className="field-input"
                      value={targetLevel}
                      aria-describedby={levelSuggested ? "onboarding-level-hint" : undefined}
                      onChange={(event) => {
                        setLevelChosen(true);
                        setTargetLevel(event.target.value);
                      }}
                    >
                      <option value="">No default</option>
                      {levels.map(({ value, label }) => (
                        <option key={value} value={value}>
                          {label}
                        </option>
                      ))}
                    </select>
                    {levelSuggested && (
                      <p id="onboarding-level-hint" className="text-sm text-text-secondary">
                        Suggested from your role. Change it if it doesn&apos;t fit.
                      </p>
                    )}
                  </div>
                </div>
                <div className="flex flex-col gap-2 border-t border-border pt-4 sm:flex-row sm:items-center sm:justify-between">
                  <p id="profile-required-hint" className="text-sm text-text-secondary">
                    {profileSaveBlocked
                      ? "Display name and Current role are required."
                      : "Changes save to your profile."}
                  </p>
                  <Button
                    type="button"
                    className="w-full sm:w-auto"
                    disabled={busy || profileSaveBlocked}
                    aria-describedby={profileSaveBlocked ? "profile-required-hint" : undefined}
                    onClick={() => void saveProfile()}
                  >
                    {busy ? "Saving…" : "Save and continue"}
                  </Button>
                </div>
              </div>
            )}

            {step === "career-profiles" && (
              <div className="flex flex-col gap-4">
                <div className="flex flex-col gap-1">
                  <h2
                    id="onboarding-step-title"
                    tabIndex={-1}
                    className="font-heading text-2xl font-semibold tracking-[-0.03em] text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-surface"
                  >
                    Choose your Career Profiles
                  </h2>
                  <p className="text-sm leading-relaxed text-text-secondary">
                    Select one or more profiles and pick one primary. Your primary profile powers
                    your dashboard quick start, Coding Lab default and Progress view; change it
                    later in Settings.
                  </p>
                </div>

                <div className="flex flex-wrap items-center justify-between gap-2 text-sm">
                  <p role="status" className="text-text-secondary">
                    {selectedKeys.length === 0
                      ? "Select at least one profile"
                      : primaryKey
                        ? `${selectedKeys.length} selected · Primary: ${primaryProfileName}`
                        : `${selectedKeys.length} selected · Choose a primary profile`}
                  </p>
                  {suggestedKeys.length > 0 && (
                    <p className="text-text-muted">
                      Suggested for you from your current role — all profiles stay available.
                    </p>
                  )}
                </div>

                <ul className="grid items-start gap-2.5 sm:grid-cols-2 sm:gap-3">
                  {orderedProfiles.map((option) => {
                    const checked = selectedKeys.includes(option.key);
                    const suggested = suggestedKeys.includes(option.key);
                    const presentation = profilePresentation(option.key);
                    const Icon = presentation.icon;
                    const optionId = `onboarding-profile-${option.key}`;

                    return (
                      <li
                        key={option.key}
                        data-profile-accent={presentation.accent}
                        className={cn(
                          "flex min-w-0 flex-col rounded-tile border transition-colors",
                          checked
                            ? "border-primary bg-primary-subtle shadow-[inset_0_0_0_1px_var(--color-primary)]"
                            : "border-border bg-background/40 hover:border-border-strong hover:bg-background",
                        )}
                      >
                        <label className="relative flex min-h-11 cursor-pointer items-start gap-3 rounded-tile p-3 has-[:focus-visible]:ring-2 has-[:focus-visible]:ring-[var(--color-focus-ring)] has-[:focus-visible]:ring-offset-2 has-[:focus-visible]:ring-offset-surface sm:p-3.5">
                          <input
                            type="checkbox"
                            className="peer absolute inset-0 z-10 size-full cursor-pointer opacity-0"
                            aria-labelledby={`${optionId}-name`}
                            aria-describedby={
                              suggested
                                ? `${optionId}-suggested ${optionId}-hook ${optionId}-desc`
                                : `${optionId}-hook ${optionId}-desc`
                            }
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
                          <span
                            aria-hidden
                            className={cn(
                              "pointer-events-none mt-0.5 grid size-6 shrink-0 place-items-center rounded-md border transition-colors",
                              checked
                                ? "border-primary bg-primary text-primary-foreground"
                                : "border-border-control bg-surface text-transparent",
                            )}
                          >
                            <Check className="size-3.5" />
                          </span>
                          <span className="pointer-events-none flex min-w-0 flex-1 flex-col gap-1.5">
                            <span className="flex items-center gap-2">
                              <span className="profile-icon grid size-8 shrink-0 place-items-center rounded-field">
                                <Icon aria-hidden className="size-4" />
                              </span>
                              <span
                                id={`${optionId}-name`}
                                className="line-clamp-2 min-h-10 text-sm leading-snug font-medium text-text-primary"
                              >
                                {option.displayName}
                              </span>
                            </span>
                            <span
                              id={`${optionId}-hook`}
                              className="line-clamp-2 min-h-10 text-sm leading-snug text-text-secondary"
                            >
                              {presentation.hook}
                            </span>
                            <span
                              id={`${optionId}-desc`}
                              className="line-clamp-2 min-h-10 text-sm leading-relaxed text-text-secondary"
                            >
                              {option.description}
                            </span>
                            <span className="flex min-h-5 items-center">
                              {suggested ? (
                                <span
                                  id={`${optionId}-suggested`}
                                  className="rounded-full bg-primary-subtle px-2 py-0.5 text-xs font-medium text-primary"
                                >
                                  Suggested for you
                                </span>
                              ) : (
                                <span aria-hidden className="block h-5" />
                              )}
                            </span>
                          </span>
                        </label>
                      </li>
                    );
                  })}
                </ul>

                <fieldset className="flex flex-col gap-2 rounded-tile border border-border bg-background/40 p-3 sm:p-3.5">
                  <legend className="field-label px-1">Primary profile</legend>
                  <p className="text-sm leading-relaxed text-text-secondary">
                    Choose the main profile for your dashboard quick start, Coding Lab default and
                    Progress view.
                  </p>
                  {selectedProfiles.length === 0 ? (
                    <p className="text-sm text-text-secondary">
                      Select at least one profile above to choose a primary.
                    </p>
                  ) : (
                    <div className="flex flex-col gap-2">
                      {selectedProfiles.map((option) => {
                        const primary = primaryKey === option.key;

                        return (
                          <label
                            key={option.key}
                            className={cn(
                              "flex min-h-11 cursor-pointer items-center gap-2.5 rounded-field border px-3 text-sm text-text-primary transition-colors has-[:focus-visible]:ring-2 has-[:focus-visible]:ring-[var(--color-focus-ring)] has-[:focus-visible]:ring-offset-2 has-[:focus-visible]:ring-offset-surface",
                              primary
                                ? "border-primary bg-primary-subtle shadow-[inset_0_0_0_1px_var(--color-primary)]"
                                : "border-border bg-surface hover:border-border-strong",
                            )}
                          >
                            <input
                              type="radio"
                              name="primary-profile"
                              aria-label={`Primary profile: ${option.displayName}`}
                              className="radio"
                              checked={primary}
                              onChange={() => setPrimaryKey(option.key)}
                            />
                            <span className="min-w-0 flex-1 font-medium">{option.displayName}</span>
                            {primary && (
                              <span aria-hidden className="shrink-0 text-xs font-medium text-primary">
                                Selected
                              </span>
                            )}
                          </label>
                        );
                      })}
                    </div>
                  )}
                </fieldset>

                <div className="flex flex-col gap-2 border-t border-border pt-4 sm:flex-row sm:items-center sm:justify-between">
                  <p id="career-profile-hint" className="text-sm text-text-secondary">
                    {selectedKeys.length === 0
                      ? "Select at least one Career Profile to continue."
                      : !primaryKey
                        ? "Choose a primary profile to continue."
                        : "Your selections save to your account."}
                  </p>
                  <Button
                    type="button"
                    className="w-full sm:w-auto"
                    disabled={busy || selectionBlocked}
                    aria-describedby={selectionBlocked ? "career-profile-hint" : undefined}
                    onClick={() => void saveSelections()}
                  >
                    {busy ? "Saving…" : "Save and continue"}
                  </Button>
                </div>
              </div>
            )}

            {step === "gemini-key" && (
              <div className="flex flex-col gap-4">
                <div className="flex flex-col gap-1">
                  <h2
                    id="onboarding-step-title"
                    tabIndex={-1}
                    className="font-heading text-2xl font-semibold tracking-[-0.03em] text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-surface"
                  >
                    Your Gemini API key
                  </h2>
                  <p className="text-sm leading-relaxed text-text-secondary">
                    AI features use your own Google Gemini Developer API key. The key is verified,
                    encrypted at rest and never shown back.
                  </p>
                  <SampleReportLink
                    href={
                      key.state === "active"
                        ? "/sample-report"
                        : editMode
                          ? "/sample-report?from=key"
                          : "/sample-report?from=key&step=onboarding"
                    }
                    target="_blank"
                    rel="noreferrer noopener"
                  />
                </div>
                {key.source === "app_managed" && key.state === "active" && (
                  <p className="rounded-field border border-border bg-background px-3 py-2 text-sm text-text-secondary">
                    This owner account uses the app-managed Gemini key. You can add your own key
                    instead.
                  </p>
                )}
                {key.maskedKey && (
                  <p className="text-sm text-text-primary">
                    Saved key: <span className="font-mono">{key.maskedKey}</span>
                  </p>
                )}
                {(key.state === "invalid" || key.state === "revoked") && (
                  <p
                    role="status"
                    className="rounded-field border border-warning/30 bg-warning/5 px-3 py-2 text-sm text-text-secondary"
                  >
                    {keyUnavailableMessage(key.state, false, key.source)}
                  </p>
                )}
                <GeminiTierDisclosure tier={key.state === "active" ? key.tier : null} />
                {key.state === "active" ? (
                  keyForm
                ) : (
                  <>
                    <fieldset className="flex flex-col gap-2">
                      <legend className="field-label mb-1">How do you want to continue?</legend>
                      <div className="grid gap-3 sm:grid-cols-2">
                        <label
                          className={cn(
                            "flex cursor-pointer items-start gap-3 rounded-tile border p-3.5 text-sm transition-colors has-[:focus-visible]:ring-2 has-[:focus-visible]:ring-[var(--color-focus-ring)] has-[:focus-visible]:ring-offset-2 has-[:focus-visible]:ring-offset-surface",
                            keyChoice === "key"
                              ? "border-primary bg-primary-subtle shadow-[inset_0_0_0_1px_var(--color-primary)]"
                              : "border-border bg-background/40 hover:border-border-strong hover:bg-background",
                          )}
                        >
                          <input
                            type="radio"
                            name="key-choice"
                            className="radio mt-0.5"
                            checked={keyChoice === "key"}
                            onChange={() => setKeyChoice("key")}
                          />
                          <span className="flex min-w-0 flex-col gap-1">
                            <span className="font-medium text-text-primary">
                              Use my Gemini API key
                            </span>
                            <span className="leading-relaxed text-text-secondary">
                              Turn on AI interviews, lesson generation and reports with your own
                              key.
                            </span>
                          </span>
                        </label>
                        <label
                          className={cn(
                            "flex cursor-pointer items-start gap-3 rounded-tile border p-3.5 text-sm transition-colors has-[:focus-visible]:ring-2 has-[:focus-visible]:ring-[var(--color-focus-ring)] has-[:focus-visible]:ring-offset-2 has-[:focus-visible]:ring-offset-surface",
                            keyChoice === "limited"
                              ? "border-primary bg-primary-subtle shadow-[inset_0_0_0_1px_var(--color-primary)]"
                              : "border-border bg-background/40 hover:border-border-strong hover:bg-background",
                          )}
                        >
                          <input
                            type="radio"
                            name="key-choice"
                            className="radio mt-0.5"
                            checked={keyChoice === "limited"}
                            onChange={() => setKeyChoice("limited")}
                          />
                          <span className="flex min-w-0 flex-col gap-1">
                            <span className="font-medium text-text-primary">
                              Continue in limited mode
                            </span>
                            <span className="leading-relaxed text-text-secondary">
                              Study workspaces, Career Profiles, available Coding Lab challenges
                              and key-free Interview Drills stay available. AI interviews and AI
                              generation need a key.
                            </span>
                          </span>
                        </label>
                      </div>
                    </fieldset>
                    {keyChoice === "key" ? keyForm : limitedPanel}
                  </>
                )}
              </div>
            )}

            {step === "consent" && (
              <div className="flex flex-col gap-4">
                <div className="flex flex-col gap-1">
                  <h2
                    id="onboarding-step-title"
                    tabIndex={-1}
                    className="font-heading text-2xl font-semibold tracking-[-0.03em] text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-surface"
                  >
                    What is sent to Gemini and what stays private
                  </h2>
                  <p className="text-sm text-text-secondary">
                    Updated {noticeUpdatedLabel(onboarding.steps.consent.currentVersion)}
                  </p>
                </div>
                {notice ? (
                  <>
                    <ul className="flex flex-col gap-2.5">
                      {highlights.map((row) => (
                        <li key={row.lead} className="text-sm leading-relaxed text-text-secondary">
                          <span className="font-semibold text-text-primary">{row.lead}: </span>
                          {row.text}
                        </li>
                      ))}
                    </ul>
                    <details className="group rounded-tile border border-border bg-background/50 p-3.5">
                      <summary className="inline-flex min-h-11 cursor-pointer list-none items-center gap-2 text-sm font-medium text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-surface">
                        <ChevronRight
                          aria-hidden
                          className="size-4 transition-transform group-open:rotate-90"
                        />
                        Show full notice text
                      </summary>
                      <div className="mt-2 flex flex-col gap-2 text-sm leading-relaxed text-text-secondary">
                        {notice.paragraphs.map((paragraph) => (
                          <p key={paragraph}>{paragraph}</p>
                        ))}
                        <p className="text-text-muted">
                          Notice updated{" "}
                          {noticeUpdatedLabel(onboarding.steps.consent.currentVersion)}
                        </p>
                      </div>
                    </details>
                  </>
                ) : (
                  <p className="rounded-field border border-warning/30 bg-warning/5 px-3 py-2 text-sm text-text-secondary">
                    The privacy notice for this version isn&apos;t available yet. Reload to review
                    and accept it.
                  </p>
                )}
                <a
                  href="/privacy"
                  target="_blank"
                  rel="noreferrer"
                  className="tap-link inline-flex min-h-11 w-fit items-center gap-1.5 text-sm font-medium text-primary-hover hover:underline"
                >
                  Open the privacy page (new tab)
                  <ExternalLink aria-hidden className="size-3.5" />
                </a>
                {leaderboard && leaderboardValue && (
                  <div className="flex flex-col gap-3 rounded-tile border border-border bg-background/40 p-3.5">
                    <p className="text-sm leading-relaxed text-text-secondary">{leaderboardNotice}</p>
                    <LeaderboardChoice
                      me={leaderboard}
                      value={leaderboardValue}
                      onChange={setLeaderboardValue}
                      onPendingChange={setNamePending}
                    />
                  </div>
                )}
                <div className="flex flex-col gap-2 border-t border-border pt-4 sm:flex-row sm:items-center sm:justify-between">
                  <p className="text-sm leading-relaxed text-text-secondary">
                    {editMode
                      ? "Save your consent choice, or use Back to Settings above to leave without saving."
                      : "Accepting lets AI features use your Gemini key under this notice. You can withdraw consent later in Settings."}
                  </p>
                  <Button
                    type="button"
                    className="w-full sm:w-auto"
                    disabled={busy || !notice || namePending}
                    onClick={() => void acceptConsent()}
                  >
                    {busy ? "Saving…" : editMode ? "Save consent" : "Accept and finish"}
                  </Button>
                </div>
              </div>
            )}
          </section>
        </section>
      </div>
    </main>
  );
}
