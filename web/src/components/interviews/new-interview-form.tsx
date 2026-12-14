"use client";

import { ArrowRight, Check, FileText, Layers, Loader2, Wallet } from "lucide-react";
import { useRouter } from "next/navigation";
import { useEffect, useMemo, useRef, useState } from "react";

import { ConsentModal } from "@/components/consent/consent-modal";
import { interviewDurations } from "@/components/settings/budget-form";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { EmptyState } from "@/components/ui/empty-state";
import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type { JobDescriptionSummary, ResumeSummary } from "@/lib/documents/types";
import type { InterviewEnvelope, InterviewHistoryItem } from "@/lib/interviews/types";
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
  { value: "ai_assessed", label: "AI assessed", hint: "Level inferred from answers" },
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

const levelLabels = Object.fromEntries(targetLevels.map((level) => [level.value, level.label]));

const profileHints: Record<string, string> = {
  "dotnet-backend": "C#, ASP.NET Core, EF Core, testing and system design.",
  "dotnet-backend-engineer": "C#, ASP.NET Core, EF Core, testing and system design.",
  "ai-engineer": "LLM integration, RAG, evaluation and prompt design.",
};

const profileCoverage: Record<string, string[]> = {
  "dotnet-backend": ["C# and .NET", "ASP.NET Core", "EF Core", "Testing", "System design"],
  "dotnet-backend-engineer": ["C# and .NET", "ASP.NET Core", "EF Core", "Testing", "System design"],
  "ai-engineer": ["LLM integration", "RAG", "Evaluation", "Prompt design", "System design"],
};

export type InterviewSetupDraft = {
  careerProfileKey: string;
  targetLevel: string;
  durationMinutes: number;
  mode: string;
  channel: string;
  targetRoleTitle: string;
  jobDescriptionId: string;
  resumeId: string;
};

const draftKey = "new-interview";

type DocumentDetail = { latestVersion: { id: string } };

const durationChoices: readonly number[] = interviewDurations;
const modeValues = modes.map((option) => option.value);
const channelValues = channels.map((option) => option.value);

export function NewInterviewForm({
  profiles,
  developerProfile,
  defaultDurationMinutes,
  jobDescriptions,
  resumes,
  initial,
}: {
  profiles: { key: string; displayName: string }[];
  developerProfile: {
    defaultCareerProfileKey: string | null;
    defaultTargetLevel: string | null;
  };
  defaultDurationMinutes: number;
  jobDescriptions: JobDescriptionSummary[];
  resumes: ResumeSummary[];
  initial?: Partial<InterviewSetupDraft>;
}) {
  const router = useRouter();
  const { run, consent } = useConsentGate();
  const initialProfileKey = initial?.careerProfileKey
    && profiles.some((profile) => profile.key === initial.careerProfileKey)
    ? initial.careerProfileKey
    : developerProfile.defaultCareerProfileKey
        && profiles.some((profile) => profile.key === developerProfile.defaultCareerProfileKey)
      ? developerProfile.defaultCareerProfileKey
      : profiles[0]?.key ?? "";
  const [careerProfileKey, setCareerProfileKey] = useState(initialProfileKey);
  const [targetLevel, setTargetLevel] = useState(
    initial?.targetLevel && targetLevels.some((level) => level.value === initial.targetLevel)
      ? initial.targetLevel
      : developerProfile.defaultTargetLevel ?? "",
  );
  const [duration, setDuration] = useState(
    initial?.durationMinutes !== undefined && durationChoices.includes(initial.durationMinutes)
      ? initial.durationMinutes
      : defaultDurationMinutes,
  );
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
    }),
    [careerProfileKey, targetLevel, duration, mode, channel, targetRoleTitle, jobDescriptionId, resumeId],
  );
  // The defaults the server rendered, before any draft is restored, are the clean baseline.
  const initialSetup = useRef(setup);
  const [baseline, setBaseline] = useState<InterviewSetupDraft | null>(null);

  // History navigation skips the leave guard, so the setup survives in a draft.
  useEffect(() => {
    const draft = readDraft<InterviewSetupDraft>(draftKey);
    if (!draft) {
      setBaseline(initialSetup.current);
      return;
    }

    const profileKey = profiles.some((option) => option.key === draft.careerProfileKey)
      ? draft.careerProfileKey
      : initialSetup.current.careerProfileKey;
    const level = targetLevels.some((option) => option.value === draft.targetLevel)
      ? draft.targetLevel
      : initialSetup.current.targetLevel;
    const minutes = durationChoices.includes(draft.durationMinutes)
      ? draft.durationMinutes
      : initialSetup.current.durationMinutes;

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
    });
    setRestored(true);
  }, [profiles]);

  const dirty = baseline !== null && JSON.stringify(setup) !== JSON.stringify(baseline);
  useUnsavedChanges(dirty);

  useEffect(() => {
    if (baseline === null) return;
    if (!dirty) {
      clearDraft(draftKey);
      return;
    }

    writeDraft(draftKey, setup);
    // The fields above are the whole setup; comparing their JSON covers every control.
  }, [baseline, dirty, setup]);

  const latestVersionId = async (kind: "job-descriptions" | "resumes", id: string) => {
    if (!id) return null;

    const detail = await apiFetch<DocumentDetail>(`/api/v1/${kind}/${id}`);
    return detail.latestVersion.id;
  };

  const submit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setBusy(true);
    setError(null);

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
            channel,
            durationLimitMinutes: duration,
            jobDescriptionVersionId,
            resumeVersionId,
            targetRoleTitle: targetRoleTitle.trim() || null,
          }),
        }),
      );

      if (!envelope) return;

      clearDraft(draftKey);
      invalidateBootstrap();
      // The review carries the chosen documents so reopening the setup does not lose them.
      const documents = new URLSearchParams();
      if (jobDescriptionId) documents.set("jd", jobDescriptionId);
      if (resumeId) documents.set("resume", resumeId);
      const suffix = documents.toString() ? `?${documents.toString()}` : "";
      router.push(`/interviews/${envelope.interview.id}${suffix}`);
    } catch (caught) {
      if (caught instanceof ApiError && caught.code === "INTERVIEW_ALREADY_ACTIVE") {
        try {
          const open = (await apiFetch<InterviewHistoryItem[]>("/api/v1/interviews")).find((row) =>
            openInterviewStatuses.includes(row.status),
          );
          if (open) {
            router.push(`/interviews/${open.id}`);
            return;
          }
        } catch {
          // Fall through to the message when the recovery read fails.
        }
      }

      const fieldMessage =
        caught instanceof ApiError && caught.fieldErrors
          ? Object.values(caught.fieldErrors)[0]?.[0]
          : undefined;
      setError(
        fieldMessage ??
          (caught instanceof ApiError ? caught.message : "Couldn't create the interview. Try again."),
      );
    } finally {
      setBusy(false);
    }
  };

  const selectedProfile = profiles.find((profile) => profile.key === careerProfileKey);
  const missing = [
    careerProfileKey === "" && "a Career Profile",
    targetLevel === "" && "a target level",
  ].filter((choice): choice is string => Boolean(choice));
  const disabled = busy || missing.length > 0;

  if (profiles.length === 0) {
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
          <p className="text-xs text-text-muted">
            Operator action: run{" "}
            <code className="rounded bg-surface px-1 py-0.5 font-mono text-[11px] break-all text-text-secondary">
              dotnet run --project src/InterviewCoach.Api -- publish-career-profiles --content
              content/career-profiles
            </code>{" "}
            against this environment, then check again.
          </p>
        </CardContent>
      </Card>
    );
  }

  return (
    <form id="new-interview-form" onSubmit={submit} className="grid gap-5 pb-32 sm:pb-0 lg:grid-cols-[minmax(0,1fr)_20rem] lg:pb-0">
      <div className="flex flex-col gap-5">
        <Card>
          <CardHeader>
            <CardTitle>Career Profile</CardTitle>
          </CardHeader>
          <CardContent>
            <fieldset>
              <legend className="sr-only">Career Profile</legend>
              <div className="grid gap-3 sm:grid-cols-2">
                {profiles.map((profile) => {
                  const selected = profile.key === careerProfileKey;

                  return (
                    <label
                      key={profile.key}
                      className={cn(
                        "flex cursor-pointer items-start gap-3 rounded-[var(--radius-card)] border p-4 transition-colors",
                        selected
                          ? "border-primary bg-primary-subtle"
                          : "border-border bg-surface hover:border-border-strong",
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
                      <span className="flex flex-col gap-0.5">
                        <span className="font-medium text-text-primary">{profile.displayName}</span>
                        <span className="text-xs text-text-secondary">
                          {profileHints[profile.key] ??
                            "Competencies and scoring are shaped for this track."}
                        </span>
                      </span>
                    </label>
                  );
                })}
              </div>
            </fieldset>
          </CardContent>
        </Card>

        <Card>
          <CardHeader>
            <CardTitle>Target level</CardTitle>
          </CardHeader>
          <CardContent>
            <fieldset>
              <legend className="sr-only">Target Level</legend>
              <div className="grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
                {targetLevels.map((level) => {
                  const selected = level.value === targetLevel;

                  return (
                    <label
                      key={level.value}
                      className={cn(
                        "flex cursor-pointer items-start gap-2.5 rounded-[var(--radius-control)] border px-3 py-2.5 transition-colors",
                        selected
                          ? "border-primary bg-primary-subtle"
                          : "border-border bg-surface hover:border-border-strong",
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
                        <span className="text-xs text-text-secondary">{level.hint}</span>
                      </span>
                    </label>
                  );
                })}
              </div>
            </fieldset>
          </CardContent>
        </Card>

        <Card>
          <CardHeader>
            <CardTitle>Session format</CardTitle>
          </CardHeader>
          <CardContent className="flex flex-col gap-5">
            <fieldset>
              <legend className="mb-2 text-sm font-medium text-text-primary">Duration</legend>
              <div className="flex flex-wrap gap-2">
                {interviewDurations.map((minutes) => {
                  const selected = duration === minutes;

                  return (
                    <label
                      key={minutes}
                      className={cn(
                        "inline-flex min-h-11 cursor-pointer items-center gap-1.5 rounded-[var(--radius-pill)] border px-3 text-sm transition-colors has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-[var(--color-focus-ring)]",
                        selected
                          ? "border-primary bg-primary-subtle font-medium text-primary"
                          : "border-border bg-surface text-text-secondary hover:border-border-strong hover:text-text-primary",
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
              <legend className="mb-2 text-sm font-medium text-text-primary">Mode</legend>
              <div className="grid gap-3 sm:grid-cols-2">
                {modes.map((option) => {
                  const selected = mode === option.value;

                  return (
                    <label
                      key={option.value}
                      className={cn(
                        "flex items-start gap-2.5 rounded-[var(--radius-control)] border px-3 py-3 transition-colors",
                        option.disabled
                          ? "cursor-not-allowed border-border bg-surface opacity-60"
                          : "cursor-pointer",
                        !option.disabled && selected
                          ? "border-primary bg-primary-subtle"
                          : !option.disabled && "border-border bg-surface hover:border-border-strong",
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
                      <span className="flex flex-col">
                        <span className="flex items-center gap-2 text-sm font-medium text-text-primary">
                          {option.label}
                          {option.disabled && (
                            <span className="rounded-[var(--radius-pill)] bg-surface px-2 py-0.5 text-xs font-normal text-text-muted ring-1 ring-border">
                              Not in this release
                            </span>
                          )}
                        </span>
                        <span className="text-xs text-text-secondary">{option.hint}</span>
                      </span>
                    </label>
                  );
                })}
              </div>
            </fieldset>
            <fieldset>
              <legend className="mb-2 text-sm font-medium text-text-primary">Channel</legend>
              <div className="grid gap-3 sm:grid-cols-2">
                {channels.map((option) => {
                  const selected = channel === option.value;

                  return (
                    <label
                      key={option.value}
                      className={cn(
                        "flex cursor-pointer items-start gap-2.5 rounded-[var(--radius-control)] border px-3 py-3 transition-colors",
                        selected
                          ? "border-primary bg-primary-subtle"
                          : "border-border bg-surface hover:border-border-strong",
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
                      <span className="flex flex-col">
                        <span className="text-sm font-medium text-text-primary">{option.label}</span>
                        <span className="text-xs text-text-secondary">{option.hint}</span>
                      </span>
                    </label>
                  );
                })}
              </div>
            </fieldset>

            <p className="text-xs text-text-muted">
              Coding exercises and a code editor are not in this release. You can type or speak
              your answers.
            </p>
          </CardContent>
        </Card>

        <Card>
          <CardHeader>
            <CardTitle>Context (optional)</CardTitle>
          </CardHeader>
          <CardContent className="grid gap-4 sm:grid-cols-2">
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
          </CardContent>
        </Card>
      </div>

      <aside className="flex flex-col gap-4 lg:sticky lg:top-20 lg:self-start">
        <Card className="border-primary/25 bg-primary-subtle">
          <CardHeader>
            <CardTitle>Your session</CardTitle>
          </CardHeader>
          <CardContent className="flex flex-col gap-2 text-sm text-text-secondary">
            <p className="font-medium text-text-primary">
              {selectedProfile?.displayName ?? "Choose a Career Profile"}
            </p>
            <p>{targetLevel ? (levelLabels[targetLevel] ?? targetLevel) : "Choose a target level"}</p>
            <p>{duration} minutes</p>
            <p>{channel === "voice" ? "Voice" : "Text"}</p>
            <p>{mode === "learning" ? "Learning Mode" : "Interview Mode"}</p>
            <p className="flex items-start gap-2 text-xs">
              <FileText aria-hidden className="mt-0.5 size-3.5 shrink-0" />
              {jobDescriptionId || resumeId
                ? "Your selected context sharpens the competencies covered."
                : "Add a job description or resume to tailor the coverage."}
            </p>
            <p className="flex items-start gap-2 text-xs">
              <Wallet aria-hidden className="mt-0.5 size-3.5 shrink-0" />
              The exact AI budget reservation is shown on the review screen before you start, so
              nothing is spent until you confirm.
            </p>

            {careerProfileKey !== "" && (
              <div className="mt-1 flex flex-col gap-1.5 border-t border-primary/20 pt-3">
                <p className="text-xs font-medium tracking-[0.12em] text-text-muted uppercase">
                  Typical coverage
                </p>
                <ul className="flex flex-wrap gap-1.5">
                  {(profileCoverage[careerProfileKey] ?? []).map((item) => (
                    <li
                      key={item}
                      className="rounded-[var(--radius-pill)] bg-surface px-2 py-0.5 text-xs text-text-secondary ring-1 ring-border"
                    >
                      {item}
                    </li>
                  ))}
                </ul>
              </div>
            )}
          </CardContent>
        </Card>

        <p className="text-xs text-text-secondary">
          The plan is adaptive: question count is not fixed. In Interview Mode you will not see
          scores until the session ends.
        </p>

        {restored && (
          <p role="status" className="text-xs text-text-muted">
            Restored your unsaved setup.
          </p>
        )}

        {error && (
          <p
            role="alert"
            className="rounded-[var(--radius-control)] border border-danger/30 bg-danger/5 dark:border-danger/50 dark:bg-danger/10 px-3 py-2 text-sm text-danger"
          >
            {error}
          </p>
        )}

        {disabled && !busy && missing.length > 0 && (
          <p className="text-xs text-text-secondary">
            Choose {missing.join(" and ")} to continue.
          </p>
        )}
        <Button type="submit" size="lg" disabled={disabled} className={cn("hidden w-full lg:inline-flex", busy && "disabled:!bg-primary disabled:!text-primary-foreground")}>
          {busy && <Loader2 aria-hidden className="animate-spin" />}
          {busy ? "Preparing…" : "Review & start"}
          {!busy && <ArrowRight aria-hidden />}
        </Button>
      </aside>

      <div className="hidden justify-end sm:flex lg:hidden">
        <Button
          type="submit"
          size="lg"
          disabled={disabled}
          className={cn("min-w-56", busy && "disabled:!bg-primary disabled:!text-primary-foreground")}
        >
          {busy && <Loader2 aria-hidden className="animate-spin" />}
          {busy ? "Preparing…" : "Review & start"}
          {!busy && <ArrowRight aria-hidden />}
        </Button>
      </div>

      <div
        data-mobile-action
        className="fixed inset-x-0 bottom-0 z-20 border-t border-border bg-background/95 p-3 pb-[max(0.75rem,env(safe-area-inset-bottom))] backdrop-blur sm:hidden"
      >
        <p className="mb-2 text-center text-xs text-text-secondary">
          {selectedProfile?.displayName ?? "Choose a profile"} ·{" "}
          {targetLevel ? (levelLabels[targetLevel] ?? targetLevel) : "Choose a level"} · {duration} min
          · {channel === "voice" ? "Voice" : "Text"} ·{" "}
          {mode === "learning" ? "Learning" : "Interview"}
        </p>
        <Button type="submit" size="lg" disabled={disabled} className={cn("w-full", busy && "disabled:!bg-primary disabled:!text-primary-foreground")}>
          {busy && <Loader2 aria-hidden className="animate-spin" />}
          {busy ? "Preparing…" : "Review & start"}
          {!busy && <ArrowRight aria-hidden />}
        </Button>
      </div>

      <ConsentModal version={consent.version} open={consent.open} onResult={consent.onResult} />
    </form>
  );
}
