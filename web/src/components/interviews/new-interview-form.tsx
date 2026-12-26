"use client";

import {
  ArrowRight,
  BookOpen,
  Check,
  Code2,
  Dumbbell,
  ExternalLink,
  FileText,
  GraduationCap,
  Layers,
  Loader2,
  Mic,
  ShieldCheck,
  Type,
  Wallet,
} from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useMemo, useRef, useState } from "react";

import { AiUnavailableNotice } from "@/components/ai/ai-unavailable-notice";
import { useAiAccess } from "@/components/ai/ai-access-provider";
import { ConsentModal } from "@/components/consent/consent-modal";
import { SampleReportLink } from "@/components/sample-report/sample-report-link";
import { interviewDurations } from "@/components/settings/budget-form";
import { Button, LinkButton } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { EmptyState } from "@/components/ui/empty-state";
import { SignalOrb } from "@/components/ui/signal-orb";
import { addKeyHref, aiAccessBlockers, GEMINI_KEY_URL } from "@/lib/ai/key-state";
import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { aiErrorAction } from "@/lib/api/ai-errors";
import { ApiError } from "@/lib/api/errors";
import { profilePresentation } from "@/lib/career-profiles/presentation";
import { isLearningLevel } from "@/lib/career-profiles/types";
import type { JobDescriptionSummary, ResumeSummary } from "@/lib/documents/types";
import type {
  DesignAvailability,
  InterviewEnvelope,
  InterviewHistoryItem,
} from "@/lib/interviews/types";
import { openInterviewStatuses } from "@/lib/interviews/types";
import { clearDraft, readDraft, writeDraft } from "@/lib/unsaved-drafts";
import { useUnsavedChanges } from "@/lib/use-unsaved-changes";
import { cn } from "@/lib/utils";

import { useConsentGate } from "./consent-gate";

const targetLevels = [
  { value: "junior", label: "Junior", hint: "Foundations and fundamentals" },
  { value: "mid", label: "Mid-level", hint: "Independent delivery" },
  { value: "senior", label: "Senior", hint: "Design and trade-offs" },
  { value: "architect", label: "Architect", hint: "Systems and direction" },
  { value: "ai_assessed", label: "AI-assessed", hint: "Level inferred from answers" },
];

const modes: { value: string; label: string; hint: string; disabled?: boolean }[] = [
  {
    value: "interview",
    label: "Interview",
    hint: "Scores stay hidden until the report. Closest to the real thing.",
  },
  {
    value: "learning",
    label: "Learning",
    hint: "A more explanatory pace. Feedback still arrives with the report.",
  },
];

const channels = [
  { value: "text", label: "Text", hint: "Type your answers." },
  { value: "voice", label: "Voice", hint: "Speak with the interviewer. Text stays available either way." },
];

const formats = [
  { value: "standard", label: "Standard", hint: "Questions across the competencies of the profile." },
  { value: "design_round", label: "Design round", hint: "One system design problem, worked in stages. Text only." },
];
const designDurations = [30, 45, 60];
const designUnavailable = "A design round is not available for this Career Profile and level.";

const levelLabels = Object.fromEntries(targetLevels.map((level) => [level.value, level.label]));

export type InterviewSetupDraft = {
  careerProfileKey: string;
  targetLevel: string;
  durationMinutes: number;
  mode: string;
  channel: string;
  targetRoleTitle: string;
  jobDescriptionId: string;
  resumeId: string;
  format: string;
};

/** The values a link gave when the draft was written, so a link with other values beats the draft. */
type LinkValues = Partial<
  Pick<InterviewSetupDraft, "careerProfileKey" | "targetLevel" | "durationMinutes" | "mode" | "format">
>;
type StoredDraft = InterviewSetupDraft & { link?: LinkValues };

type DocumentDetail = { latestVersion: { id: string } };

const durationChoices: readonly number[] = interviewDurations;
const modeValues = modes.map((option) => option.value);
const channelValues = channels.map((option) => option.value);

export function NewInterviewForm({
  account,
  profiles,
  developerProfile,
  defaultDurationMinutes,
  jobDescriptions,
  resumes,
  initial,
  codingProfileKeys,
  designAvailability = [],
  fromPlan = false,
}: {
  account: string;
  profiles: { key: string; displayName: string; description: string }[];
  developerProfile: {
    primaryCareerProfileKey: string | null;
    selectedCareerProfileKeys?: string[];
    defaultTargetLevel: string | null;
  };
  defaultDurationMinutes: number;
  jobDescriptions: JobDescriptionSummary[];
  resumes: ResumeSummary[];
  initial?: Partial<InterviewSetupDraft> & { competencyKey?: string };
  codingProfileKeys?: string[] | null;
  /** The profiles and levels with a design round; empty hides the "Format" choice. */
  designAvailability?: DesignAvailability[];
  /** The setup came from an interview date plan link. */
  fromPlan?: boolean;
}) {
  // The draft names its account, so another account in the same tab never sees it.
  const draftKey = `new-interview:${account}`;
  const router = useRouter();
  const { run, consent } = useConsentGate();
  const { aiAccess, aiConsentState, refreshAiAccess } = useAiAccess();
  const aiBlocked = !aiAccess.aiAvailable;
  const blockers = aiAccessBlockers(aiAccess, aiConsentState);
  const selectedKeySignature = (developerProfile.selectedCareerProfileKeys ?? []).join("|");
  const linkedProfileKey = initial?.careerProfileKey;
  const selectableProfiles = useMemo(() => {
    const keys = selectedKeySignature === "" ? [] : selectedKeySignature.split("|");
    const selected = profiles.filter((profile) => keys.includes(profile.key));
    // A link may name a published profile that the learner has not selected.
    return selected.length > 0
      ? profiles.filter((profile) => selected.includes(profile) || profile.key === linkedProfileKey)
      : profiles;
  }, [profiles, selectedKeySignature, linkedProfileKey]);
  const initialProfileKey = initial?.careerProfileKey
    && selectableProfiles.some((profile) => profile.key === initial.careerProfileKey)
    ? initial.careerProfileKey
    : developerProfile.primaryCareerProfileKey
        && selectableProfiles.some((profile) => profile.key === developerProfile.primaryCareerProfileKey)
      ? developerProfile.primaryCareerProfileKey
      : selectableProfiles[0]?.key ?? "";
  const [careerProfileKey, setCareerProfileKey] = useState(initialProfileKey);
  const [targetLevel, setTargetLevel] = useState(
    initial?.targetLevel && targetLevels.some((level) => level.value === initial.targetLevel)
      ? initial.targetLevel
      : developerProfile.defaultTargetLevel ?? "",
  );
  const hasDesignRounds = designAvailability.length > 0;
  const [format, setFormat] = useState(
    hasDesignRounds && initial?.format === "design_round" ? "design_round" : "standard",
  );
  const designRound = format === "design_round";
  const [duration, setDuration] = useState(() => {
    const linked = initial?.durationMinutes;
    if (designRound) return linked !== undefined && designDurations.includes(linked) ? linked : 45;

    return linked !== undefined && durationChoices.includes(linked) ? linked : defaultDurationMinutes;
  });
  const [mode, setMode] = useState(
    initial?.mode && modeValues.includes(initial.mode) ? initial.mode : "interview",
  );
  const [channel, setChannel] = useState(
    initial?.channel && channelValues.includes(initial.channel) ? initial.channel : "text",
  );
  const [jobDescriptionId, setJobDescriptionId] = useState(
    initial?.jobDescriptionId && jobDescriptions.some((document) => document.id === initial.jobDescriptionId)
      ? initial.jobDescriptionId
      : "",
  );
  const [resumeId, setResumeId] = useState(
    initial?.resumeId && resumes.some((document) => document.id === initial.resumeId)
      ? initial.resumeId
      : "",
  );
  const [targetRoleTitle, setTargetRoleTitle] = useState(initial?.targetRoleTitle ?? "");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [restored, setRestored] = useState(false);
  const desktopSubmitRef = useRef<HTMLButtonElement>(null);
  const mobileSubmitRef = useRef<HTMLButtonElement>(null);
  const submitterRef = useRef<HTMLButtonElement | null>(null);
  const [focusAfterSubmit, setFocusAfterSubmit] = useState(0);

  const setup = useMemo<InterviewSetupDraft>(
    () => ({
      careerProfileKey,
      targetLevel,
      durationMinutes: duration,
      mode,
      channel,
      targetRoleTitle,
      jobDescriptionId,
      resumeId,
      format,
    }),
    [careerProfileKey, targetLevel, duration, mode, channel, targetRoleTitle, jobDescriptionId, resumeId, format],
  );
  // The defaults the server rendered, before any draft is restored, are the clean baseline.
  const initialSetup = useRef(setup);
  // Only the values the link gave and the form accepted; the rest of `setup` holds defaults.
  const accepted = Object.fromEntries(
    (["careerProfileKey", "targetLevel", "durationMinutes", "mode"] as const)
      .filter((key) => initial?.[key] === setup[key])
      .map((key) => [key, setup[key]]),
  );
  const link = useRef<LinkValues>(initial?.format === format ? { ...accepted, format } : accepted);
  const [baseline, setBaseline] = useState<InterviewSetupDraft | null>(null);

  // A plan link fills the form, so a saved draft is neither restored nor removed until a field changes.
  const keepDraft = useRef(fromPlan);

  // History navigation skips the leave guard, so the setup survives in a draft.
  useEffect(() => {
    const stored = keepDraft.current ? null : readDraft<StoredDraft>(draftKey);
    if (!stored) {
      setBaseline(initialSetup.current);
      return;
    }

    // A link that asks for something the draft has not seen beats the draft.
    const linkChanged = Object.entries(link.current).some(
      ([key, value]) => stored.link?.[key as keyof LinkValues] !== value,
    );
    // A link that gives setup values and no format asks for Standard.
    const draft = linkChanged ? { ...stored, format: "standard", ...link.current } : stored;

    const profileKey = selectableProfiles.some((option) => option.key === draft.careerProfileKey)
      ? draft.careerProfileKey
      : initialSetup.current.careerProfileKey;
    const level = targetLevels.some((option) => option.value === draft.targetLevel)
      ? draft.targetLevel
      : initialSetup.current.targetLevel;
    const draftFormat = hasDesignRounds && draft.format === "design_round" ? "design_round" : "standard";
    const minutes =
      draftFormat === "design_round" && !designDurations.includes(draft.durationMinutes)
        ? 45
        : durationChoices.includes(draft.durationMinutes)
          ? draft.durationMinutes
          : initialSetup.current.durationMinutes;

    setFormat(draftFormat);

    setCareerProfileKey(profileKey);
    setTargetLevel(level);
    setDuration(minutes);
    setMode(modeValues.includes(draft.mode) ? draft.mode : initialSetup.current.mode);
    setChannel(channelValues.includes(draft.channel) ? draft.channel : initialSetup.current.channel);
    setTargetRoleTitle(draft.targetRoleTitle);
    setJobDescriptionId(draft.jobDescriptionId);
    setResumeId(draft.resumeId);
    setBaseline({
      careerProfileKey: profileKey,
      targetLevel: level,
      durationMinutes: minutes,
      mode: modeValues.includes(draft.mode) ? draft.mode : initialSetup.current.mode,
      channel: channelValues.includes(draft.channel) ? draft.channel : initialSetup.current.channel,
      targetRoleTitle: draft.targetRoleTitle,
      jobDescriptionId: draft.jobDescriptionId,
      resumeId: draft.resumeId,
      format: draftFormat,
    });
    setRestored(true);
  }, [draftKey, selectableProfiles, hasDesignRounds]);

  const dirty = baseline !== null && JSON.stringify(setup) !== JSON.stringify(baseline);
  useUnsavedChanges(dirty);

  useEffect(() => {
    if (baseline === null) return;
    if (!dirty) {
      if (!keepDraft.current) clearDraft(draftKey);
      return;
    }

    keepDraft.current = false;
    writeDraft(draftKey, { ...setup, link: link.current });
    // The fields above are the whole setup; comparing their JSON covers every control.
  }, [draftKey, baseline, dirty, setup]);

  const latestVersionId = async (kind: "job-descriptions" | "resumes", id: string) => {
    if (!id) return null;

    const detail = await apiFetch<DocumentDetail>(`/api/v1/${kind}/${id}`);
    return detail.latestVersion.id;
  };

  useEffect(() => {
    if (focusAfterSubmit === 0 || busy) return;

    submitterRef.current?.focus();
  }, [focusAfterSubmit, busy]);

  const submit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (aiBlocked) return;
    const submitter = (event.nativeEvent as SubmitEvent).submitter;
    submitterRef.current =
      submitter instanceof HTMLButtonElement
        ? submitter
        : (desktopSubmitRef.current ?? mobileSubmitRef.current);
    setBusy(true);
    setError(null);
    let leaving = false;

    try {
      const [jobDescriptionVersionId, resumeVersionId] = await Promise.all([
        latestVersionId("job-descriptions", jobDescriptionId),
        latestVersionId("resumes", resumeId),
      ]);

      const envelope = await run(() =>
        apiFetch<InterviewEnvelope>("/api/v1/interviews", {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({
            careerProfileKey,
            targetLevel,
            mode,
            channel: effectiveChannel,
            durationLimitMinutes: duration,
            ...(designRound ? { format } : {}),
            jobDescriptionVersionId,
            resumeVersionId,
            targetRoleTitle: targetRoleTitle.trim() || null,
            ...(initial?.competencyKey?.trim()
              ? { targetCompetencyKey: initial.competencyKey.trim().slice(0, 120) }
              : {}),
          }),
        }),
      );

      if (!envelope) return;

      if (!keepDraft.current) clearDraft(draftKey);
      invalidateBootstrap();
      // The review carries the chosen documents so reopening the setup does not lose them.
      const documents = new URLSearchParams();
      if (jobDescriptionId) documents.set("jd", jobDescriptionId);
      if (resumeId) documents.set("resume", resumeId);
      const suffix = documents.toString() ? `?${documents.toString()}` : "";
      leaving = true;
      router.push(`/interviews/${envelope.interview.id}${suffix}`);
    } catch (caught) {
      if (caught instanceof ApiError && caught.code === "INTERVIEW_ALREADY_ACTIVE") {
        try {
          const open = (await apiFetch<InterviewHistoryItem[]>("/api/v1/interviews")).find((row) =>
            openInterviewStatuses.includes(row.status),
          );
          if (open) {
            leaving = true;
            router.push(`/interviews/${open.id}`);
            return;
          }
        } catch {
          // Fall through to the message when the recovery read fails.
        }
      }

      const action = aiErrorAction(caught);
      if (caught instanceof ApiError && caught.code?.startsWith("GEMINI_KEY_")) {
        void refreshAiAccess();
      }
      const fieldMessage =
        caught instanceof ApiError && caught.fieldErrors
          ? Object.values(caught.fieldErrors)[0]?.[0]
          : undefined;
      setError(
        fieldMessage ??
          action?.message ??
          (caught instanceof ApiError ? caught.message : "Couldn't create the interview. Try again."),
      );
    } finally {
      setBusy(false);
      if (!leaving) setFocusAfterSubmit((count) => count + 1);
    }
  };

  const selectedProfile = selectableProfiles.find((profile) => profile.key === careerProfileKey);
  const missing = [
    careerProfileKey === "" && "a Career Profile",
    targetLevel === "" && "a target level",
  ].filter((choice): choice is string => Boolean(choice));
  const effectiveChannel = designRound ? "text" : channel;
  const availableLevels = designAvailability.find((row) => row.careerProfileKey === careerProfileKey)?.levels;
  const designBlocked =
    designRound && (!availableLevels || (targetLevel !== "" && !availableLevels.includes(targetLevel)));
  const disabled = busy || missing.length > 0 || aiBlocked || designBlocked;
  const describedBy = designBlocked ? "new-interview-design-unavailable" : undefined;
  const selectedProfileDescription =
    selectableProfiles.find((profile) => profile.key === careerProfileKey)?.description ?? "";
  // While the consent dialog is open, nothing is being submitted yet.
  const submitting = busy && !consent.open;

  if (selectableProfiles.length === 0) {
    return (
      <Card>
        <CardHeader>
          <CardTitle>Career Profile</CardTitle>
        </CardHeader>
        <CardContent>
          <EmptyState
            icon={Layers}
            title="No Career Profiles are published"
            description="This workspace can't start an interview until the published Career Profiles are loaded."
            className="border-0 bg-transparent px-0 pt-2 pb-4"
            action={
              <Button type="button" variant="outline" onClick={() => window.location.reload()}>
                Check again
              </Button>
            }
          />
          <p className="text-sm text-text-muted">
            Operator action: run{" "}
            <code className="rounded bg-surface px-1 py-0.5 font-mono text-xs break-all text-text-secondary">
              dotnet run --project src/InterviewCoach.Api -- publish-career-profiles --content
              content/career-profiles
            </code>{" "}
            against this environment, then check again.
          </p>
        </CardContent>
      </Card>
    );
  }

  if (aiBlocked) {
    const needsConsentOnly = blockers.needsConsent && !blockers.needsKey;
    const limitedOnly = blockers.needsKey && !blockers.needsConsent && aiAccess.limitedMode;
    const gateProfileKey = initial?.careerProfileKey ?? developerProfile.primaryCareerProfileKey;
    const canUseCodingLab =
      codingProfileKeys == null
        ? true
        : gateProfileKey !== null && codingProfileKeys.includes(gateProfileKey);
    const keepLearningPaths = canUseCodingLab ? "Study and Coding Lab" : "Study and Career Profiles";
    const badge = blockers.needsKey
      ? aiAccess.limitedMode
        ? "Limited mode"
        : "Gemini API key needed"
      : "AI consent needed";
    const heading = blockers.needsKey
      ? "Unlock AI interviews with a Gemini API key"
      : "Accept the AI privacy notice to start an interview";
    const keepPaths = canUseCodingLab ? "Coding Lab" : "Career Profiles";
    const description = needsConsentOnly
      ? `AI interviews need a current AI privacy consent. Review and accept the notice, or keep learning with key-free interview drills, ${keepLearningPaths} in the meantime.`
      : blockers.needsConsent
        ? `AI interviews need your own Gemini API key and a current AI privacy consent. Get both set up below, or keep learning with key-free interview drills, ${keepLearningPaths} in the meantime.`
        : aiAccess.limitedMode
          ? `You're in limited mode, so AI interviews are off. Add your own Gemini API key to start AI interviews; key-free interview drills, Study workspaces and ${keepPaths} stay available without one.`
          : `AI interviews need an active Gemini API key. Add a verified key below to start practicing; key-free interview drills, Study workspaces and ${keepPaths} stay available without one.`;

    return (
      <section
        id="new-interview-ai-gate"
        aria-labelledby="new-interview-ai-gate-title"
        className="flex flex-col gap-4 rounded-panel border border-border bg-surface p-5 shadow-[var(--shadow-low)] sm:p-7"
      >
        <div className="flex flex-col gap-1.5">
          <span className="inline-flex w-fit items-center gap-1.5 rounded-full border border-warning/30 bg-warning/10 px-2.5 py-1 text-xs font-medium text-warning">
            {badge}
          </span>
          <h2
            id="new-interview-ai-gate-title"
            className="font-heading text-2xl leading-snug font-semibold tracking-[-0.03em] text-text-primary"
          >
            {heading}
          </h2>
          <p className="max-w-lg text-sm leading-relaxed text-text-secondary">{description}</p>
        </div>
        {limitedOnly ? (
          // The description already says limited mode once, so only the key actions follow.
          <div data-feature="interview" className="flex flex-wrap items-center gap-2.5">
            <LinkButton href={addKeyHref()}>Add Gemini API key</LinkButton>
            <a
              href={GEMINI_KEY_URL}
              target="_blank"
              rel="noreferrer noopener"
              className="tap-link inline-flex min-h-11 items-center gap-1 text-sm font-medium text-primary-hover underline-offset-2 hover:underline focus-visible:rounded focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--color-focus-ring)]"
            >
              Get a Gemini API key
              <ExternalLink aria-hidden className="size-3.5" />
            </a>
            <SampleReportLink href="/sample-report?from=key" className="text-primary-hover" />
          </div>
        ) : (
          <AiUnavailableNotice feature="interview" />
        )}
        <div className="flex flex-wrap items-center gap-2.5 border-t border-border pt-4">
          <span className="text-sm font-medium text-text-primary">Keep learning without AI</span>
          <LinkButton
            href={
              gateProfileKey
                ? `/drills?profile=${encodeURIComponent(gateProfileKey)}`
                : "/drills"
            }
            variant="outline"
          >
            <Dumbbell aria-hidden />
            Open Interview Drills
          </LinkButton>
          <LinkButton href="/study" variant="outline">
            <BookOpen aria-hidden />
            Open Study
          </LinkButton>
          {canUseCodingLab ? (
            <LinkButton href="/coding" variant="outline">
              <Code2 aria-hidden />
              Open Coding Lab
            </LinkButton>
          ) : (
            <LinkButton
              href={
                gateProfileKey
                  ? `/career-profiles?profile=${encodeURIComponent(gateProfileKey)}`
                  : "/career-profiles"
              }
              variant="outline"
            >
              <Layers aria-hidden />
              Explore Career Profile
            </LinkButton>
          )}
        </div>
      </section>
    );
  }

  return (
    <form
      id="new-interview-form"
      onSubmit={submit}
      className="grid gap-5 pb-32 xl:grid-cols-[minmax(0,1fr)_21rem] xl:items-start xl:gap-6 xl:pb-0"
    >
      <div className="overflow-hidden rounded-panel border border-border bg-surface shadow-[var(--shadow-low)]">
        <ol
          aria-label="Setup steps"
          className="flex flex-wrap items-start gap-x-4 gap-y-1 border-b border-border px-5 py-2 text-xs sm:px-7"
        >
          {(
            [
              ["1", "Career Profile", selectedProfile?.displayName ?? "Required"],
              ["2", "Target level", targetLevel ? levelLabels[targetLevel] ?? targetLevel : "Required"],
              [
                "3",
                "Session format",
                `${designRound ? "Design round · " : ""}${duration} min · ${effectiveChannel === "voice" ? "Voice" : "Text"} · ${
                  mode === "learning" ? "Learning" : "Interview"
                }`,
              ],
              [
                "4",
                "Context",
                targetRoleTitle.trim() || jobDescriptionId || resumeId ? "Added" : "Optional",
              ],
            ] as const
          ).map(([number, label, value]) => (
            <li key={number}>
              <a
                href={`#setup-step-${number}`}
                className="inline-flex min-h-11 items-center gap-2 py-1 text-text-secondary hover:text-text-primary focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-surface"
              >
                <span className="metric grid size-6 shrink-0 place-items-center rounded-full border border-border bg-background text-xs font-semibold text-text-muted">
                  {number}
                </span>
                <span className="flex min-w-0 flex-col">
                  <span>{label}</span>
                  <span className="max-w-40 truncate text-xs text-text-muted">{value}</span>
                </span>
              </a>
            </li>
          ))}
        </ol>
        <section id="setup-step-1" className="scroll-mt-4 p-5 sm:p-7">
          <div className="mb-5 flex items-start justify-between gap-4">
            <div className="flex items-start gap-3.5">
              <span
                aria-hidden
                className="metric pt-1 text-xs font-semibold tracking-[0.08em] text-primary"
              >
                01
              </span>
              <div className="flex flex-col gap-1">
                <h2 className="font-heading text-xl font-semibold tracking-[-0.03em] text-text-primary">
                  Career Profile
                </h2>
                <p className="text-sm leading-relaxed text-text-muted">
                  The track shapes the competencies, scenarios and scoring.
                </p>
              </div>
            </div>
            <span className="shrink-0 rounded-full border border-border bg-background px-2.5 py-1 text-xs font-medium text-text-secondary">
              Required
            </span>
          </div>
          <fieldset>
            <legend className="sr-only">Career Profile</legend>
            <div className="grid gap-2.5 sm:grid-cols-2">
              {[...selectableProfiles]
                .sort(
                  (left, right) =>
                    Number(right.key === initialProfileKey) -
                    Number(left.key === initialProfileKey),
                )
                .map((profile) => {
                const selected = profile.key === careerProfileKey;
                const presentation = profilePresentation(profile.key);
                const Icon = presentation.icon;

                return (
                  <label
                    key={profile.key}
                    data-profile-accent={presentation.accent}
                    className={cn(
                      "flex cursor-pointer items-start gap-3 rounded-tile border p-3 transition-colors has-[:focus-visible]:ring-2 has-[:focus-visible]:ring-[var(--color-focus-ring)] has-[:focus-visible]:ring-offset-2 has-[:focus-visible]:ring-offset-surface sm:p-3.5",
                      selected
                        ? "border-primary bg-primary-subtle shadow-[inset_0_0_0_1px_var(--color-primary)]"
                        : "border-border bg-background/40 hover:border-border-strong hover:bg-background",
                    )}
                  >
                    <input
                      type="radio"
                      name="career-profile"
                      value={profile.key}
                      checked={selected}
                      onChange={() => setCareerProfileKey(profile.key)}
                      className="radio mt-0.5"
                    />
                    <span className="profile-icon mt-0.5 grid size-8 shrink-0 place-items-center rounded-field">
                      <Icon aria-hidden className="size-4" />
                    </span>
                    <span className="flex min-w-0 flex-1 flex-col gap-0.5">
                      <span className="text-sm leading-snug font-medium text-text-primary">
                        {profile.displayName}
                      </span>
                      <span className="text-xs leading-snug text-text-secondary">
                        {presentation.hook}
                      </span>
                      {/* Read with the tile; the selected one is also shown below the grid, so tiles keep one height. */}
                      <span className="sr-only">{profile.description}</span>
                    </span>
                  </label>
                );
              })}
            </div>
            {selectedProfileDescription && (
              <p
                aria-hidden
                data-selected-profile-description
                className="mt-3 max-w-2xl text-sm leading-relaxed text-text-secondary"
              >
                {selectedProfileDescription}
              </p>
            )}
          </fieldset>
        </section>

        <section id="setup-step-2" className="scroll-mt-4 border-t border-border p-5 sm:p-7">
          <div className="mb-5 flex items-start justify-between gap-4">
            <div className="flex items-start gap-3.5">
              <span
                aria-hidden
                className="metric pt-1 text-xs font-semibold tracking-[0.08em] text-primary"
              >
                02
              </span>
              <div className="flex flex-col gap-1">
                <h2 className="font-heading text-xl font-semibold tracking-[-0.03em] text-text-primary">
                  Target level
                </h2>
                <p className="text-sm leading-relaxed text-text-muted">
                  How much depth and trade-off reasoning the interviewer expects.
                </p>
              </div>
            </div>
            <span className="shrink-0 rounded-full border border-border bg-background px-2.5 py-1 text-xs font-medium text-text-secondary">
              Required
            </span>
          </div>
          <fieldset>
            <legend className="sr-only">Target Level</legend>
            <div className="target-level-grid">
              {targetLevels.map((level) => {
                const selected = level.value === targetLevel;

                return (
                  <label
                    key={level.value}
                    className={cn(
                      "flex cursor-pointer items-start gap-2.5 rounded-tile border px-3.5 py-3 transition-colors has-[:focus-visible]:ring-2 has-[:focus-visible]:ring-[var(--color-focus-ring)] has-[:focus-visible]:ring-offset-2 has-[:focus-visible]:ring-offset-surface",
                      selected
                        ? "border-primary bg-primary-subtle shadow-[inset_0_0_0_1px_var(--color-primary)]"
                        : "border-border bg-background/40 hover:border-border-strong hover:bg-background",
                    )}
                  >
                    <input
                      type="radio"
                      name="target-level"
                      value={level.value}
                      checked={selected}
                      onChange={() => setTargetLevel(level.value)}
                      className="radio mt-0.5"
                    />
                    <span className="flex flex-col">
                      <span className="text-sm font-medium text-text-primary">{level.label}</span>
                      <span className="text-xs leading-relaxed text-text-secondary">{level.hint}</span>
                    </span>
                  </label>
                );
              })}
            </div>
          </fieldset>
        </section>

        <section id="setup-step-3" className="scroll-mt-4 border-t border-border p-5 sm:p-7">
          <div className="mb-5 flex items-start gap-3.5">
            <span
              aria-hidden
              className="metric pt-1 text-xs font-semibold tracking-[0.08em] text-primary"
            >
              03
            </span>
            <div className="flex flex-col gap-1">
              <h2 className="font-heading text-xl font-semibold tracking-[-0.03em] text-text-primary">
                Session format
              </h2>
              <p className="text-sm leading-relaxed text-text-muted">
                Choose the length, the pacing and how you want to answer.
              </p>
            </div>
          </div>

          <div className="flex flex-col gap-6">
            {hasDesignRounds && (
              <fieldset>
                <legend className="mb-2.5 text-sm font-medium text-text-primary">Format</legend>
                <div className="grid gap-3 sm:grid-cols-2">
                  {formats.map((option) => {
                    const selected = format === option.value;

                    return (
                      <label
                        key={option.value}
                        className={cn(
                          "flex cursor-pointer items-start gap-3 rounded-tile border px-3.5 py-3.5 transition-colors has-[:focus-visible]:ring-2 has-[:focus-visible]:ring-[var(--color-focus-ring)] has-[:focus-visible]:ring-offset-2 has-[:focus-visible]:ring-offset-surface",
                          selected
                            ? "border-primary bg-primary-subtle shadow-[inset_0_0_0_1px_var(--color-primary)]"
                            : "border-border bg-background/40 hover:border-border-strong hover:bg-background",
                        )}
                      >
                        <input
                          type="radio"
                          name="format"
                          value={option.value}
                          checked={selected}
                          onChange={() => {
                            setFormat(option.value);
                            if (option.value === "design_round") setDuration(45);
                          }}
                          className="radio mt-0.5"
                        />
                        <span className="flex min-w-0 flex-1 flex-col gap-1">
                          <span className="text-sm font-medium text-text-primary">{option.label}</span>
                          <span className="text-sm leading-relaxed text-text-secondary">{option.hint}</span>
                        </span>
                      </label>
                    );
                  })}
                </div>
                {designBlocked && (
                  <p id="new-interview-design-unavailable" role="status" className="mt-2.5 text-sm text-warning">
                    {designUnavailable}
                  </p>
                )}
              </fieldset>
            )}

            <fieldset>
              <legend className="mb-2.5 text-sm font-medium text-text-primary">Duration</legend>
              <div className="flex flex-wrap gap-2">
                {(designRound ? designDurations : durationChoices).map((minutes) => {
                  const selected = duration === minutes;

                  return (
                    <label
                      key={minutes}
                      className={cn(
                        "inline-flex min-h-11 cursor-pointer items-center gap-1.5 rounded-full border px-3.5 text-sm transition-colors has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-[var(--color-focus-ring)]",
                        selected
                          ? "border-primary bg-primary-subtle font-medium text-primary shadow-[inset_0_0_0_1px_var(--color-primary)]"
                          : "border-border bg-background/40 text-text-secondary hover:border-border-strong hover:bg-background hover:text-text-primary",
                      )}
                    >
                      <input
                        type="radio"
                        name="duration"
                        value={minutes}
                        checked={selected}
                        onChange={() => setDuration(minutes)}
                        className="sr-only"
                      />
                      {selected && <Check aria-hidden className="size-3.5" />}
                      {minutes} minutes
                    </label>
                  );
                })}
              </div>
            </fieldset>

            <fieldset>
              <legend className="mb-2.5 text-sm font-medium text-text-primary">Mode</legend>
              <div className="grid gap-3 sm:grid-cols-2">
                {modes.map((option) => {
                  const selected = mode === option.value;
                  const ModeIcon = option.value === "learning" ? GraduationCap : ShieldCheck;

                  return (
                    <label
                      key={option.value}
                      className={cn(
                        "flex items-start gap-3 rounded-tile border px-3.5 py-3.5 transition-colors has-[:focus-visible]:ring-2 has-[:focus-visible]:ring-[var(--color-focus-ring)] has-[:focus-visible]:ring-offset-2 has-[:focus-visible]:ring-offset-surface",
                        option.disabled
                          ? "cursor-not-allowed border-border bg-background/40 opacity-60"
                          : "cursor-pointer",
                        !option.disabled && selected
                          ? "border-primary bg-primary-subtle shadow-[inset_0_0_0_1px_var(--color-primary)]"
                          : !option.disabled &&
                              "border-border bg-background/40 hover:border-border-strong hover:bg-background",
                      )}
                    >
                      <input
                        type="radio"
                        name="mode"
                        value={option.value}
                        checked={selected}
                        disabled={option.disabled}
                        onChange={() => setMode(option.value)}
                        className="radio mt-0.5"
                      />
                      <span className="flex min-w-0 flex-1 flex-col gap-1">
                        <span className="flex items-center gap-2 text-sm font-medium text-text-primary">
                          <ModeIcon aria-hidden className="size-4 text-primary" />
                          {option.label}
                          {option.disabled && (
                            <span className="rounded-full bg-background px-2 py-0.5 text-xs font-normal text-text-muted ring-1 ring-border">
                              Not in this release
                            </span>
                          )}
                        </span>
                        <span className="text-sm leading-relaxed text-text-secondary">
                          {option.hint}
                        </span>
                      </span>
                    </label>
                  );
                })}
              </div>
            </fieldset>

            <fieldset>
              <legend className="mb-2.5 text-sm font-medium text-text-primary">Channel</legend>
              <div className="grid gap-3 sm:grid-cols-2">
                {channels.filter((option) => !designRound || option.value === "text").map((option) => {
                  const selected = effectiveChannel === option.value;
                  const ChannelIcon = option.value === "voice" ? Mic : Type;

                  return (
                    <label
                      key={option.value}
                      className={cn(
                        "flex cursor-pointer items-start gap-3 rounded-tile border px-3.5 py-3.5 transition-colors has-[:focus-visible]:ring-2 has-[:focus-visible]:ring-[var(--color-focus-ring)] has-[:focus-visible]:ring-offset-2 has-[:focus-visible]:ring-offset-surface",
                        selected
                          ? "border-primary bg-primary-subtle shadow-[inset_0_0_0_1px_var(--color-primary)]"
                          : "border-border bg-background/40 hover:border-border-strong hover:bg-background",
                      )}
                    >
                      <input
                        type="radio"
                        name="channel"
                        value={option.value}
                        checked={selected}
                        onChange={() => setChannel(option.value)}
                        className="radio mt-0.5"
                      />
                      <span className="flex min-w-0 flex-1 flex-col gap-1">
                        <span className="flex items-center gap-2 text-sm font-medium text-text-primary">
                          <ChannelIcon aria-hidden className="size-4 text-primary" />
                          {option.label}
                        </span>
                        <span className="text-sm leading-relaxed text-text-secondary">
                          {option.hint}
                        </span>
                      </span>
                    </label>
                  );
                })}
              </div>
            </fieldset>

            <p className="rounded-field border border-border bg-background/50 px-3.5 py-3 text-sm leading-relaxed text-text-muted">
              Text interviews can include a code exercise with static review only where the Career
              Profile declares a coding capability. Voice interviews stay conversation-only.
            </p>
          </div>
        </section>

        <section id="setup-step-4" className="scroll-mt-4 border-t border-border p-5 sm:p-7">
          <div className="mb-5 flex items-start justify-between gap-4">
            <div className="flex items-start gap-3.5">
              <span
                aria-hidden
                className="metric pt-1 text-xs font-semibold tracking-[0.08em] text-primary"
              >
                04
              </span>
              <div className="flex flex-col gap-1">
                <h2 className="font-heading text-xl font-semibold tracking-[-0.03em] text-text-primary">
                  Context (optional)
                </h2>
                <p className="text-sm leading-relaxed text-text-muted">
                  Add a real role, job description or resume to sharpen the coverage.
                </p>
              </div>
            </div>
            <span className="shrink-0 rounded-full border border-border bg-background px-2.5 py-1 text-xs font-medium text-text-secondary">
              Optional
            </span>
          </div>
          <div className="grid gap-4 sm:grid-cols-2">
            <div className="flex flex-col gap-1.5">
              <label htmlFor="target-role-title" className="field-label">
                Target role title
              </label>
              <input
                id="target-role-title"
                type="text"
                maxLength={200}
                value={targetRoleTitle}
                placeholder="e.g. Senior .NET Engineer"
                onChange={(event) => setTargetRoleTitle(event.target.value)}
                className="field-input"
              />
            </div>

            <div className="flex flex-col gap-1.5">
              <label htmlFor="job-description" className="field-label">
                Job description
              </label>
              <select
                id="job-description"
                value={jobDescriptionId}
                onChange={(event) => setJobDescriptionId(event.target.value)}
                className="field-input"
              >
                <option value="">None</option>
                {jobDescriptions.map((jobDescription) => (
                  <option key={jobDescription.id} value={jobDescription.id}>
                    {jobDescription.title ?? "Untitled"}
                  </option>
                ))}
              </select>
            </div>

            <div className="flex flex-col gap-1.5 sm:col-span-2">
              <label htmlFor="resume" className="field-label">
                Resume
              </label>
              <select
                id="resume"
                value={resumeId}
                onChange={(event) => setResumeId(event.target.value)}
                className="field-input"
              >
                <option value="">None</option>
                {resumes.map((resume) => (
                  <option key={resume.id} value={resume.id}>
                    {resume.displayName}
                  </option>
                ))}
              </select>
            </div>
          </div>
        </section>
      </div>

      <aside
        aria-label="Session summary"
        className="flex flex-col gap-4 xl:sticky xl:top-24 xl:self-start"
      >
        <div className="stage-panel flex flex-col gap-4 p-5 sm:p-6">
          <div className="flex items-start justify-between gap-3">
            <div className="flex flex-col gap-1">
              <h2 className="font-heading text-xl font-semibold tracking-[-0.03em] text-white">
                Your session
              </h2>
              <p className="text-sm text-stage-muted">
                A quick read of the room before you review the plan.
              </p>
            </div>
            <SignalOrb live={false} className="w-16 shrink-0" />
          </div>

          <p className="font-heading text-2xl leading-[1.08] font-semibold tracking-[-0.035em] text-stage-mint">
            {selectedProfile?.displayName ?? "Choose a Career Profile"}
          </p>

          <dl className="grid grid-cols-2 gap-x-4 gap-y-3.5 border-y border-white/10 py-4 text-sm">
            <div className="flex flex-col gap-0.5">
              <dt className="text-xs font-semibold tracking-[0.12em] text-stage-muted uppercase">
                Target level
              </dt>
              <dd className="font-medium text-stage-text">
                {targetLevel ? (levelLabels[targetLevel] ?? targetLevel) : "Choose a level"}
              </dd>
            </div>
            <div className="flex flex-col gap-0.5">
              <dt className="text-xs font-semibold tracking-[0.12em] text-stage-muted uppercase">
                Duration
              </dt>
              <dd className="font-medium text-stage-text">{duration} minutes</dd>
            </div>
            <div className="flex flex-col gap-0.5">
              <dt className="text-xs font-semibold tracking-[0.12em] text-stage-muted uppercase">
                Channel
              </dt>
              <dd className="font-medium text-stage-text">
                {effectiveChannel === "voice" ? "Voice" : "Text"}
              </dd>
            </div>
            <div className="flex flex-col gap-0.5">
              <dt className="text-xs font-semibold tracking-[0.12em] text-stage-muted uppercase">
                Mode
              </dt>
              <dd className="font-medium text-stage-text">
                {mode === "learning" ? "Learning Mode" : "Interview Mode"}
              </dd>
            </div>
          </dl>

          <div className="flex flex-col gap-2.5 text-sm leading-relaxed text-stage-secondary">
            <p className="flex items-start gap-2">
              <FileText aria-hidden className="mt-0.5 size-3.5 shrink-0 text-stage-mint" />
              {jobDescriptionId || resumeId
                ? "Your selected context sharpens the competencies covered."
                : "Add a job description or resume to tailor the coverage."}
            </p>
            <p className="flex items-start gap-2">
              <Wallet aria-hidden className="mt-0.5 size-3.5 shrink-0 text-stage-mint" />
              The exact AI budget reservation is shown on the review screen before you start, so
              nothing is spent until you confirm.
            </p>
          </div>

          {restored && (
            <p role="status" className="text-sm text-stage-muted">
              Restored your unsaved setup.
            </p>
          )}

          {error && (
            <p role="alert" className="stage-alert">
              {error}
            </p>
          )}

          {disabled && !busy && missing.length > 0 && (
            <p id="new-interview-missing" className="text-sm leading-relaxed text-stage-secondary">
              Choose {missing.join(" and ")} to continue.
            </p>
          )}
          <Button
            ref={desktopSubmitRef}
            type="submit"
            size="lg"
            variant="stage"
            disabled={disabled}
            aria-busy={submitting}
            aria-describedby={
              disabled && missing.length > 0 ? "new-interview-missing" : describedBy
            }
            className="hidden w-full xl:inline-flex"
          >
            {submitting && <Loader2 aria-hidden className="animate-spin" />}
            {submitting ? "Preparing…" : "Review session plan"}
            {!submitting && <ArrowRight aria-hidden />}
          </Button>
          {careerProfileKey !== "" && (
            <div className="flex flex-col gap-2 border-t border-white/10 pt-3">
              <Link
                href={`/career-profiles?profile=${encodeURIComponent(careerProfileKey)}${
                  isLearningLevel(targetLevel) ? `&level=${encodeURIComponent(targetLevel)}` : ""
                }`}
                className="inline-flex min-h-11 w-fit items-center gap-1 text-sm font-medium text-stage-mint underline-offset-4 hover:underline focus-visible:rounded focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-stage-mint-strong"
              >
                Explore this Career Profile
                <ArrowRight aria-hidden className="size-4" />
              </Link>
            </div>
          )}
        </div>

        <p className="px-1 text-sm leading-relaxed text-text-secondary">
          The plan is adaptive: question count is not fixed. In Interview Mode you will not see
          scores until the session ends.
        </p>
      </aside>

      <div
        data-mobile-action
        className="fixed inset-x-0 bottom-0 z-20 border-t border-border bg-background/95 p-3 pb-[max(0.75rem,env(safe-area-inset-bottom))] backdrop-blur xl:hidden"
      >
        <p className="mb-2 text-center text-xs text-text-secondary">
          {selectedProfile?.displayName ?? "Choose a profile"} ·{" "}
          {targetLevel ? (levelLabels[targetLevel] ?? targetLevel) : "Choose a level"} · {duration} min
          · {effectiveChannel === "voice" ? "Voice" : "Text"} ·{" "}
          {mode === "learning" ? "Learning" : "Interview"}
        </p>
        {disabled && !busy && missing.length > 0 && (
          <span id="new-interview-missing-bar" className="sr-only">
            Complete the required fields in the form.
          </span>
        )}
        <Button
          ref={mobileSubmitRef}
          type="submit"
          size="lg"
          variant="stage"
          disabled={disabled}
          aria-busy={submitting}
          aria-describedby={
            disabled && missing.length > 0 ? "new-interview-missing-bar" : describedBy
          }
          className="w-full"
        >
          {submitting && <Loader2 aria-hidden className="animate-spin" />}
          {submitting ? "Preparing…" : "Review session plan"}
          {!submitting && <ArrowRight aria-hidden />}
        </Button>
      </div>

      <ConsentModal version={consent.version} open={consent.open} onResult={consent.onResult} />
    </form>
  );
}
