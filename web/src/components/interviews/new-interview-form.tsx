"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";

import { ConsentModal } from "@/components/consent/consent-modal";
import { interviewDurations } from "@/components/settings/budget-form";
import { Button } from "@/components/ui/button";
import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type { JobDescriptionSummary, ResumeSummary } from "@/lib/documents/types";
import type { InterviewEnvelope, InterviewHistoryItem } from "@/lib/interviews/types";
import { openInterviewStatuses } from "@/lib/interviews/types";

import { useConsentGate } from "./consent-gate";

const targetLevels = [
  { value: "junior", label: "Junior" },
  { value: "mid", label: "Mid" },
  { value: "senior", label: "Senior" },
  { value: "architect", label: "Architect" },
  { value: "ai_assessed", label: "AI assessed" },
];

const fieldClass =
  "h-10 rounded-control border border-border bg-background px-2 text-sm text-text-primary";

type DocumentDetail = { latestVersion: { id: string } };

export function NewInterviewForm({
  profiles,
  developerProfile,
  defaultDurationMinutes,
  jobDescriptions,
  resumes,
}: {
  profiles: { key: string; displayName: string }[];
  developerProfile: {
    defaultCareerProfileKey: string | null;
    defaultTargetLevel: string | null;
  };
  defaultDurationMinutes: number;
  jobDescriptions: JobDescriptionSummary[];
  resumes: ResumeSummary[];
}) {
  const router = useRouter();
  const { run, consent } = useConsentGate();
  const initialProfileKey = developerProfile.defaultCareerProfileKey
    && profiles.some((profile) => profile.key === developerProfile.defaultCareerProfileKey)
    ? developerProfile.defaultCareerProfileKey
    : "";
  const [careerProfileKey, setCareerProfileKey] = useState(initialProfileKey);
  const [targetLevel, setTargetLevel] = useState(developerProfile.defaultTargetLevel ?? "");
  const [duration, setDuration] = useState(defaultDurationMinutes);
  const [mode, setMode] = useState("interview");
  const [jobDescriptionId, setJobDescriptionId] = useState("");
  const [resumeId, setResumeId] = useState("");
  const [targetRoleTitle, setTargetRoleTitle] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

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
            channel: "text",
            durationLimitMinutes: duration,
            jobDescriptionVersionId,
            resumeVersionId,
            targetRoleTitle: targetRoleTitle.trim() || null,
          }),
        }),
      );

      if (!envelope) return;

      invalidateBootstrap();
      router.push(`/interviews/${envelope.interview.id}`);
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

  return (
    <form onSubmit={submit} className="flex max-w-xl flex-col gap-4">
      <label className="flex flex-col gap-1">
        <span className="text-sm font-medium text-text-primary">Career Profile</span>
        <select
          value={careerProfileKey}
          onChange={(event) => setCareerProfileKey(event.target.value)}
          className={fieldClass}
        >
          <option value="">Choose a career profile.</option>
          {profiles.map((profile) => (
            <option key={profile.key} value={profile.key}>
              {profile.displayName}
            </option>
          ))}
        </select>
      </label>

      <label className="flex flex-col gap-1">
        <span className="text-sm font-medium text-text-primary">Target Level</span>
        <select
          value={targetLevel}
          onChange={(event) => setTargetLevel(event.target.value)}
          className={fieldClass}
        >
          <option value="">Choose a target level.</option>
          {targetLevels.map((level) => (
            <option key={level.value} value={level.value}>
              {level.label}
            </option>
          ))}
        </select>
      </label>

      <label className="flex flex-col gap-1">
        <span className="text-sm font-medium text-text-primary">Duration</span>
        <select
          value={duration}
          onChange={(event) => setDuration(Number(event.target.value))}
          className={fieldClass}
        >
          {interviewDurations.map((minutes) => (
            <option key={minutes} value={minutes}>
              {minutes} minutes
            </option>
          ))}
        </select>
      </label>

      <label className="flex flex-col gap-1">
        <span className="text-sm font-medium text-text-primary">Mode</span>
        <select
          value={mode}
          onChange={(event) => setMode(event.target.value)}
          className={fieldClass}
        >
          <option value="interview">Interview</option>
          <option value="learning">Learning</option>
        </select>
      </label>

      <div className="flex flex-col gap-1">
        <span className="text-sm font-medium text-text-primary">Channel</span>
        <span className="text-sm text-text-secondary">Text</span>
      </div>

      <label className="flex flex-col gap-1">
        <span className="text-sm font-medium text-text-primary">Job description</span>
        <select
          value={jobDescriptionId}
          onChange={(event) => setJobDescriptionId(event.target.value)}
          className={fieldClass}
        >
          <option value="">None</option>
          {jobDescriptions.map((jobDescription) => (
            <option key={jobDescription.id} value={jobDescription.id}>
              {jobDescription.title ?? "Untitled"}
            </option>
          ))}
        </select>
      </label>

      <label className="flex flex-col gap-1">
        <span className="text-sm font-medium text-text-primary">Resume</span>
        <select
          value={resumeId}
          onChange={(event) => setResumeId(event.target.value)}
          className={fieldClass}
        >
          <option value="">None</option>
          {resumes.map((resume) => (
            <option key={resume.id} value={resume.id}>
              {resume.displayName}
            </option>
          ))}
        </select>
      </label>

      <label className="flex flex-col gap-1">
        <span className="text-sm font-medium text-text-primary">Target role title</span>
        <input
          type="text"
          maxLength={200}
          value={targetRoleTitle}
          onChange={(event) => setTargetRoleTitle(event.target.value)}
          className={fieldClass}
        />
      </label>

      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}

      <div>
        <Button type="submit" disabled={busy}>
          {busy ? "Creating…" : "Create interview"}
        </Button>
      </div>

      <ConsentModal version={consent.version} open={consent.open} onResult={consent.onResult} />
    </form>
  );
}
