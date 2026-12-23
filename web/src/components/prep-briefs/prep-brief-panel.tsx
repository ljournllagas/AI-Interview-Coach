"use client";

import { Loader2 } from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useRef, useState } from "react";

import { useAiAccess } from "@/components/ai/ai-access-provider";
import { AiTierNotice, AiUnavailableNotice } from "@/components/ai/ai-unavailable-notice";
import { Button, LinkButton } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import type { AnalysisStatus } from "@/lib/documents/types";
import { aiErrorMessage, isKeyStateError } from "@/lib/api/ai-errors";
import { apiFetch, type Bootstrap } from "@/lib/api/client";
import { ApiError, userMessage } from "@/lib/api/errors";
import {
  competencyHubHref,
  glossaryCompetencyHref,
  prepBankQuestionHref,
} from "@/lib/career-profiles/links";
import { codingStatusSummary } from "@/lib/coding/status";
import { formatManilaDate } from "@/lib/dates";
import {
  renderInlineCode,
  stripInlineCodeDelimiters,
} from "@/lib/glossary/inline-code";
import type { PracticeDrillView } from "@/lib/practice/types";
import type { LearningPlanView } from "@/lib/progress/types";
import { normalizeStudyLinks } from "@/lib/prep-briefs/study-links";
import type {
  PrepBriefProfileOption,
  PrepBriefResumeOption,
  PrepBriefStudyLink,
  PrepBriefView,
} from "@/lib/prep-briefs/types";

const importanceLabels: Record<string, string> = {
  required: "Required",
  nice_to_have: "Nice-to-have",
  responsibility: "Responsibility",
};

const statusLabels: Record<string, string> = {
  strong: "Strong",
  partial: "Partial",
  gap: "Gap",
};

const priorityLabels: Record<string, string> = {
  high: "High",
  medium: "Medium",
  low: "Low",
};

const kindLabels: Record<string, string> = {
  technical: "Technical",
  behavioral: "Behavioral",
};

const recommendationLanguageLabels: Record<string, string> = {
  python: "Python",
  csharp: "C#",
};

const recommendationDifficultyLabels: Record<string, string> = {
  easy: "Easy",
  medium: "Medium",
  hard: "Hard",
};

type AddState = {
  status: "idle" | "busy" | "added" | "completed" | "error";
  error?: string;
};

function labelFor(labels: Record<string, string>, value: string): string {
  return labels[value] ?? "Unknown";
}

function defaultProfile(profiles: PrepBriefProfileOption[], defaultKey?: string | null): string {
  const match = profiles.find((profile) => profile.key === defaultKey);
  return match?.key ?? profiles[0]?.key ?? "";
}

function defaultResume(resumes: PrepBriefResumeOption[]): string {
  return resumes.find((resume) => resume.analysisStatus === "completed")?.versionId ?? "";
}

function StudyLinkGroup({
  profileKey,
  link,
  addState,
  onAdd,
}: {
  profileKey: string;
  link: PrepBriefStudyLink;
  addState?: AddState;
  onAdd: () => void;
}) {
  const name = link.competencyDisplayName;
  const busy = addState?.status === "busy";
  return (
    <div role="group" aria-label="Study this gap" className="flex flex-col gap-1.5">
      <p className="text-sm font-medium text-text-primary">Study this gap</p>
      <p className="text-sm text-text-secondary">{`Linked competency: ${name}`}</p>
      <div className="flex flex-wrap items-center gap-x-4 gap-y-1">
        <Link
          href={competencyHubHref(profileKey, link.competencyKey)}
          aria-label={`Open competency hub for ${name}`}
          className="tap-link inline-flex min-h-11 items-center font-medium text-primary hover:underline"
        >
          Open competency hub
        </Link>
        <Link
          href={prepBankQuestionHref(profileKey, link.competencyKey)}
          aria-label={`Practice Prep Bank questions for ${name}`}
          className="tap-link inline-flex min-h-11 items-center font-medium text-primary hover:underline"
        >
          Practice Prep Bank questions
        </Link>
        <Link
          href={glossaryCompetencyHref(profileKey, link.competencyKey)}
          aria-label={`Browse glossary terms for ${name}`}
          className="tap-link inline-flex min-h-11 items-center font-medium text-primary hover:underline"
        >
          Browse glossary terms
        </Link>
      </div>
      <Button
        type="button"
        variant="outline"
        size="sm"
        className="min-h-11 w-fit"
        disabled={busy}
        onClick={onAdd}
      >
        {busy ? "Adding…" : "Add to learning plan"}{" "}
        <span className="sr-only">{`(${name})`}</span>
      </Button>
      {addState?.status === "added" && (
        <p role="status" className="text-sm text-success">
          Added to your learning plan.
        </p>
      )}
      {addState?.status === "completed" && (
        <p role="status" className="text-sm text-text-secondary">
          This competency is already completed in your learning plan.
        </p>
      )}
      {addState?.status === "error" && (
        <p role="alert" className="text-sm text-danger">
          {addState.error ?? "Couldn't add to the learning plan. Try again."}
        </p>
      )}
      {(addState?.status === "added" || addState?.status === "completed") && (
        <Link
          href={`/progress?profile=${encodeURIComponent(profileKey)}`}
          className="tap-link inline-flex min-h-11 items-center font-medium text-primary hover:underline"
        >
          Open learning plan
        </Link>
      )}
    </div>
  );
}

export function PrepBriefPanel({
  jobDescriptionId,
  jobVersionId,
  jobAnalysisUpdatedAt,
  jobAnalysisStatus,
  jobTitle,
  jobCompany,
  textDirty,
  aiConsentState,
  profiles,
  resumes,
  primaryCareerProfileKey,
}: {
  jobDescriptionId: string;
  jobVersionId: string;
  jobAnalysisUpdatedAt: string;
  jobAnalysisStatus: AnalysisStatus;
  jobTitle: string;
  jobCompany: string;
  textDirty: boolean;
  aiConsentState: Bootstrap["aiConsentState"];
  profiles: PrepBriefProfileOption[];
  resumes: PrepBriefResumeOption[];
  primaryCareerProfileKey?: string | null;
}) {
  const [profileKey, setProfileKey] = useState(() =>
    defaultProfile(profiles, primaryCareerProfileKey),
  );
  const [resumeVersionId, setResumeVersionId] = useState(() => defaultResume(resumes));
  const [brief, setBrief] = useState<PrepBriefView | null>(null);
  const [loading, setLoading] = useState(false);
  const [generating, setGenerating] = useState(false);
  const [practicingIndex, setPracticingIndex] = useState<number | null>(null);
  const [adds, setAdds] = useState<{
    briefId: string | null;
    byKey: Record<string, AddState>;
  }>({ briefId: null, byKey: {} });
  const [error, setError] = useState<string | null>(null);
  const { aiAccess, refreshAiAccess } = useAiAccess();
  const aiBlocked = !aiAccess.aiAvailable;
  const router = useRouter();
  const requestToken = useRef(0);
  const jobInputKey = `${jobVersionId}|${jobAnalysisUpdatedAt}|${jobAnalysisStatus}|${jobTitle}|${jobCompany}`;
  const selectedResume = resumes.find((resume) => resume.versionId === resumeVersionId);
  const inputsRef = useRef({ profileKey, resumeVersionId, jobInputKey });

  useEffect(() => {
    inputsRef.current = { profileKey, resumeVersionId, jobInputKey };
  }, [profileKey, resumeVersionId, jobInputKey]);

  useEffect(() => {
    const token = ++requestToken.current;
    // eslint-disable-next-line react-hooks/set-state-in-effect
    setBrief(null);
    setAdds({ briefId: null, byKey: {} });
    setError(null);

    if (profiles.length === 0 || profileKey === "" || jobAnalysisStatus !== "completed") {
      setLoading(false);
      return;
    }
    if (resumeVersionId !== "" && selectedResume?.analysisStatus !== "completed") {
      setLoading(false);
      return;
    }

    setLoading(true);
    const query = new URLSearchParams({ careerProfileKey: profileKey });
    if (resumeVersionId !== "") query.set("resumeVersionId", resumeVersionId);
    query.set("optional", "true");
    apiFetch<PrepBriefView | null>(
      `/api/v1/job-descriptions/${jobDescriptionId}/prep-brief?${query.toString()}`,
    )
      .then((loaded) => {
        if (requestToken.current !== token) return;
        setBrief(loaded ?? null);
        setError(null);
      })
      .catch((caught: unknown) => {
        if (requestToken.current !== token) return;
        if (
          caught instanceof ApiError &&
          caught.status === 404 &&
          caught.code === "PREP_BRIEF_NOT_FOUND"
        ) {
          setBrief(null);
          return;
        }
        setError(userMessage(caught, "Couldn't load the prep brief. Try again."));
      })
      .finally(() => {
        if (requestToken.current === token) setLoading(false);
      });
  }, [
    jobDescriptionId,
    profileKey,
    resumeVersionId,
    jobInputKey,
    jobAnalysisStatus,
    selectedResume?.analysisStatus,
    profiles.length,
  ]);

  const baseDisabledReason =
    profiles.length === 0
      ? null
      : aiConsentState !== "current"
        ? "AI consent is not current. Review it in Settings before generating a prep brief."
        : jobAnalysisStatus !== "completed"
          ? "Analyse the job description first."
          : textDirty
            ? "Save or discard the job description text before generating a prep brief."
            : resumeVersionId !== "" && selectedResume?.analysisStatus !== "completed"
              ? "Analyse the selected resume first."
              : null;
  const disabledReason = aiBlocked ? null : baseDisabledReason;
  const consentBlocked = !aiBlocked && profiles.length > 0 && aiConsentState !== "current";

  const generate = async () => {
    if (generating || loading || aiBlocked || disabledReason !== null) return;
    const request = { profileKey, resumeVersionId, jobInputKey };
    setError(null);
    setGenerating(true);
    try {
      const created = await apiFetch<PrepBriefView>(
        `/api/v1/job-descriptions/${jobDescriptionId}/prep-briefs`,
        {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({
            careerProfileKey: request.profileKey,
            resumeVersionId: request.resumeVersionId === "" ? null : request.resumeVersionId,
          }),
        },
      );
      const current = inputsRef.current;
      if (
        current.profileKey === request.profileKey &&
        current.resumeVersionId === request.resumeVersionId &&
        current.jobInputKey === request.jobInputKey
      ) {
        setBrief(created);
        setLoading(false);
      }
    } catch (caught) {
      const current = inputsRef.current;
      if (
        current.profileKey === request.profileKey &&
        current.resumeVersionId === request.resumeVersionId &&
        current.jobInputKey === request.jobInputKey
      ) {
        if (isKeyStateError(caught)) void refreshAiAccess();
        setError(aiErrorMessage(caught, "Couldn't generate the prep brief. Try again."));
      }
    } finally {
      setGenerating(false);
    }
  };

  const practiceQuestion = async (index: number) => {
    if (!brief || practicingIndex !== null) return;
    setError(null);
    setPracticingIndex(index);
    try {
      const created = await apiFetch<PracticeDrillView>(
        `/api/v1/prep-briefs/${brief.id}/practice-drills`,
        {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ questionIndex: index }),
        },
      );
      router.push(`/practice/${created.id}`);
    } catch (caught) {
      if (isKeyStateError(caught)) void refreshAiAccess();
      setError(aiErrorMessage(caught, "Couldn't start a practice drill. Try again."));
    } finally {
      setPracticingIndex(null);
    }
  };

  const addToLearningPlan = async (competencyKey: string) => {
    if (!brief) return;
    const briefId = brief.id;
    setAdds((prev) => ({
      briefId,
      byKey: {
        ...(prev.briefId === briefId ? prev.byKey : {}),
        [competencyKey]: { status: "busy" },
      },
    }));
    try {
      const plan = await apiFetch<LearningPlanView>(
        `/api/v1/learning-plan/items?careerProfileKey=${encodeURIComponent(brief.careerProfileKey)}&competencyKey=${encodeURIComponent(competencyKey)}`,
        { method: "POST" },
      );
      const next: AddState = plan.items.some((item) => item.competencyKey === competencyKey)
        ? { status: "added" }
        : { status: "completed" };
      setAdds((prev) =>
        prev.briefId === briefId
          ? { ...prev, byKey: { ...prev.byKey, [competencyKey]: next } }
          : prev,
      );
    } catch (caught) {
      const error = userMessage(caught, "Couldn't add to the learning plan. Try again.");
      setAdds((prev) =>
        prev.briefId === briefId
          ? {
              ...prev,
              byKey: { ...prev.byKey, [competencyKey]: { status: "error", error } },
            }
          : prev,
      );
    }
  };

  const practiceQuery = brief
    ? new URLSearchParams({ profile: brief.careerProfileKey, jd: jobDescriptionId })
    : null;
  if (practiceQuery && brief?.resumeId) practiceQuery.set("resume", brief.resumeId);
  const practiceHref = practiceQuery ? `/interviews/new?${practiceQuery.toString()}` : "#";
  const studyLinks =
    brief === null ? new Map<string, PrepBriefStudyLink>() : normalizeStudyLinks(brief);
  const addStates = brief !== null && adds.briefId === brief.id ? adds.byKey : {};
  const codingRecommendations = brief?.recommendedCodingChallenges ?? [];
  const nextActionKey =
    codingRecommendations.find(
      (item) => item.latestAttempt === null || item.latestAttempt.status !== "passed",
    )?.challengeKey ?? null;

  return (
    <div id="prep-brief" className="scroll-mt-32 xl:scroll-mt-24">
      <Card>
      <CardHeader>
        <CardTitle>Prep brief</CardTitle>
      </CardHeader>
      <CardContent className="flex flex-col gap-4">
        {profiles.length === 0 ? (
          <p className="text-sm text-text-secondary">
            No active Career Profile is available to generate a prep brief.
          </p>
        ) : (
          <>
            <div className="grid gap-4 sm:grid-cols-2">
              <div className="flex flex-col gap-1.5">
                <label htmlFor="prep-brief-profile" className="text-sm font-medium text-text-primary">
                  Career Profile
                </label>
                <select
                  id="prep-brief-profile"
                  className="field-input"
                  value={profileKey}
                  disabled={generating}
                  onChange={(event) => setProfileKey(event.target.value)}
                >
                  {profiles.map((profile) => (
                    <option key={profile.key} value={profile.key}>
                      {profile.displayName}
                    </option>
                  ))}
                </select>
              </div>
              <div className="flex flex-col gap-1.5">
                <label htmlFor="prep-brief-resume" className="text-sm font-medium text-text-primary">
                  Resume
                </label>
                <select
                  id="prep-brief-resume"
                  className="field-input"
                  value={resumeVersionId}
                  disabled={generating}
                  onChange={(event) => setResumeVersionId(event.target.value)}
                >
                  <option value="">No resume</option>
                  {resumes.map((resume) => (
                    <option key={resume.versionId} value={resume.versionId}>
                      {`${resume.displayName} · version ${resume.versionNumber}`}
                    </option>
                  ))}
                </select>
              </div>
            </div>

            {aiBlocked && <AiUnavailableNotice feature="prep-brief" compact />}
            {!aiBlocked && <AiTierNotice />}

            {disabledReason && (
              <p className="rounded-field border border-warning/30 bg-warning/5 px-3 py-2 text-sm text-warning">
                {consentBlocked ? (
                  <>
                    {disabledReason}{" "}
                    <Link
                      href="/settings#privacy"
                      className="tap-link font-medium text-primary-hover hover:underline"
                    >
                      Open Privacy settings
                    </Link>
                  </>
                ) : (
                  disabledReason
                )}
              </p>
            )}

            <div className="flex flex-wrap items-center gap-3">
              <Button
                type="button"
                disabled={generating || loading || aiBlocked || disabledReason !== null}
                aria-busy={generating}
                onClick={() => void generate()}
              >
                {generating ? (
                  <>
                    <Loader2 aria-hidden className="animate-spin" />
                    Generating…
                  </>
                ) : brief ? (
                  "Regenerate prep brief"
                ) : (
                  "Generate prep brief"
                )}
              </Button>
            </div>

            {loading && (
              <p role="status" className="text-sm text-text-secondary">
                Loading prep brief…
              </p>
            )}
            {error && (
              <p
                role="alert"
                className="rounded-field border border-danger/30 bg-danger/5 px-3 py-2 text-sm text-danger dark:border-danger/50 dark:bg-danger/10"
              >
                {error}
              </p>
            )}

            {!loading && !brief && !aiBlocked && !disabledReason && !error && (
              <p className="text-sm text-text-secondary">
                No prep brief yet. Generate one for this job description.
              </p>
            )}

            {brief && (
              <div className="flex flex-col gap-4">
                <div className="flex flex-col gap-1">
                  <p className="text-sm text-text-secondary">
                    {`${brief.jobDescriptionTitle} · version ${brief.jobDescriptionVersionNumber}`}
                  </p>
                  <p className="text-sm text-text-secondary">
                    {brief.resumeName && brief.resumeVersionNumber
                      ? `${brief.careerProfileDisplayName} · ${brief.resumeName} · version ${brief.resumeVersionNumber}`
                      : `${brief.careerProfileDisplayName} · No resume selected`}
                  </p>
                  <p className="text-xs text-text-muted">
                    {`Generated ${formatManilaDate(brief.createdAt)}`}
                  </p>
                </div>
                <p className="text-pretty text-sm leading-relaxed text-text-primary">
                  {brief.content.summary}
                </p>

                <section className="flex flex-col gap-2">
                  <h3 className="font-heading text-base font-semibold text-text-primary">
                    Requirement match
                  </h3>
                  <ul className="flex flex-col gap-3">
                    {brief.content.requirements.map((requirement, index) => {
                      const studyLink = studyLinks.get(`requirement:${index}`);
                      return (
                        <li
                          key={`${requirement.requirement}-${index}`}
                          className="flex flex-col gap-2 rounded-tile border border-border p-3"
                        >
                          <div className="flex flex-wrap items-start justify-between gap-2">
                            <p className="min-w-0 font-medium text-text-primary">
                              {requirement.requirement}
                            </p>
                            <span className="flex flex-wrap items-center gap-1.5 text-xs">
                              <span className="rounded-full bg-primary-subtle px-2 py-0.5 font-medium text-primary">
                                {labelFor(importanceLabels, requirement.importance)}
                              </span>
                              <span
                                className={
                                  requirement.status === "strong"
                                    ? "rounded-full bg-success/10 px-2 py-0.5 font-medium text-success"
                                    : requirement.status === "partial"
                                      ? "rounded-full bg-warning/10 px-2 py-0.5 font-medium text-warning"
                                      : "rounded-full bg-danger/10 px-2 py-0.5 font-medium text-danger"
                                }
                              >
                                {labelFor(statusLabels, requirement.status)}
                              </span>
                            </span>
                          </div>
                          <p className="text-sm text-text-secondary">
                            <span className="font-medium text-text-primary">Resume evidence:</span>{" "}
                            {requirement.resumeEvidence}
                          </p>
                          <p className="text-sm text-text-secondary">
                            <span className="font-medium text-text-primary">
                              Interview evidence:
                            </span>{" "}
                            {requirement.interviewEvidence}
                          </p>
                          <p className="text-sm text-text-secondary">
                            <span className="font-medium text-text-primary">Action:</span>{" "}
                            {requirement.action}
                          </p>
                          {studyLink && (
                            <StudyLinkGroup
                              profileKey={brief.careerProfileKey}
                              link={studyLink}
                              addState={addStates[studyLink.competencyKey]}
                              onAdd={() => void addToLearningPlan(studyLink.competencyKey)}
                            />
                          )}
                        </li>
                      );
                    })}
                  </ul>
                </section>

                {brief.content.gaps.length > 0 && (
                  <section className="flex flex-col gap-2">
                    <h3 className="font-heading text-base font-semibold text-text-primary">
                      Priority gaps
                    </h3>
                    <ul className="flex flex-col gap-3">
                      {brief.content.gaps.map((gap, index) => {
                        const studyLink = studyLinks.get(`gap:${index}`);
                        return (
                          <li
                            key={`${gap.title}-${index}`}
                            className="flex flex-col gap-1.5 rounded-tile border border-border p-3"
                          >
                            <div className="flex flex-wrap items-center justify-between gap-2">
                              <p className="font-medium text-text-primary">{gap.title}</p>
                              <span className="rounded-full bg-warning/10 px-2 py-0.5 text-xs font-medium text-warning">
                                {`Priority: ${labelFor(priorityLabels, gap.priority)}`}
                              </span>
                            </div>
                            <p className="text-sm text-text-secondary">{gap.why}</p>
                            <p className="text-sm text-text-secondary">
                              <span className="font-medium text-text-primary">Action:</span>{" "}
                              {gap.action}
                            </p>
                            {studyLink && (
                              <StudyLinkGroup
                                profileKey={brief.careerProfileKey}
                                link={studyLink}
                                addState={addStates[studyLink.competencyKey]}
                                onAdd={() => void addToLearningPlan(studyLink.competencyKey)}
                              />
                            )}
                          </li>
                        );
                      })}
                    </ul>
                  </section>
                )}

                <section className="flex flex-col gap-2">
                  <h3 className="font-heading text-base font-semibold text-text-primary">
                    Likely interview questions
                  </h3>
                  <ul className="flex flex-col gap-2">
                    {brief.content.likelyQuestions.map((question, index) => (
                      <li
                        key={`${question.question}-${index}`}
                        className="flex flex-col gap-1 rounded-tile border border-border p-3"
                      >
                        <p className="text-sm font-medium text-text-primary">
                          {renderInlineCode(question.question)}
                        </p>
                        <p className="text-xs text-text-secondary">
                          <span>{`Kind: ${labelFor(kindLabels, question.kind)}`}</span>
                          <span className="sr-only">, </span>
                          <span aria-hidden> · </span>
                          <span>{`Focus: ${question.focus}`}</span>
                        </p>
                        <div>
                          <Button
                            type="button"
                            variant="outline"
                            size="sm"
                            disabled={practicingIndex !== null}
                            aria-busy={practicingIndex === index}
                            aria-label={`Practice this: ${stripInlineCodeDelimiters(question.question)}`}
                            onClick={() => void practiceQuestion(index)}
                          >
                            {practicingIndex === index ? "Starting." : "Practice this"}
                          </Button>
                        </div>
                      </li>
                    ))}
                  </ul>
                </section>

                <section className="flex flex-col gap-2">
                  <h3 className="font-heading text-base font-semibold text-text-primary">
                    Study actions
                  </h3>
                  <ul className="flex flex-col gap-1.5 text-sm text-text-secondary">
                    {brief.content.studyActions.map((action, index) => {
                      const studyLink = studyLinks.get(`study_action:${index}`);
                      return (
                        <li key={`${action}-${index}`} className="flex gap-2">
                          <span
                            aria-hidden
                            className="mt-1.5 size-1.5 shrink-0 rounded-full bg-primary"
                          />
                          {studyLink ? (
                            <div className="flex min-w-0 flex-col gap-2">
                              <span className="text-pretty">{action}</span>
                              <StudyLinkGroup
                                profileKey={brief.careerProfileKey}
                                link={studyLink}
                                addState={addStates[studyLink.competencyKey]}
                                onAdd={() => void addToLearningPlan(studyLink.competencyKey)}
                              />
                            </div>
                          ) : (
                            <span className="text-pretty">{action}</span>
                          )}
                        </li>
                      );
                    })}
                  </ul>
                </section>

                {brief.recommendedCodingChallenges.length > 0 && (
                  <section className="flex min-w-0 flex-wrap flex-col gap-2">
                    <h3 className="font-heading text-base font-semibold text-text-primary">
                      Targeted coding practice
                    </h3>
                    <ul
                      aria-label="Targeted coding practice"
                      className="flex min-w-0 flex-wrap flex-col gap-2"
                    >
                      {brief.recommendedCodingChallenges.map((item) => (
                        <li
                          key={`${item.challengeKey}-${item.gapTitle ?? "role"}`}
                          className="flex min-w-0 flex-wrap flex-col gap-2 rounded-tile border border-border p-3"
                        >
                          <div className="flex min-w-0 flex-wrap items-start justify-between gap-2">
                            <p className="min-w-0 font-medium text-text-primary">
                              {item.challengeTitle}
                            </p>
                            <div className="flex min-w-0 flex-wrap items-center gap-2 text-xs text-text-secondary">
                              <span>{labelFor(recommendationLanguageLabels, item.language)}</span>
                              <span aria-hidden>·</span>
                              <span>{labelFor(recommendationDifficultyLabels, item.difficulty)}</span>
                            </div>
                          </div>
                          {item.gapTitle && (
                            <p className="text-sm text-text-secondary">{`For gap: ${item.gapTitle}`}</p>
                          )}
                          <p className="text-sm text-text-secondary">{item.reason}</p>
                          <div className="flex min-w-0 flex-wrap items-center gap-2">
                            <p className="text-xs text-text-secondary">
                              {item.latestAttempt
                                ? `Latest attempt: ${codingStatusSummary(
                                    item.latestAttempt.status,
                                    item.latestAttempt.passedTests,
                                    item.latestAttempt.totalTests,
                                  )}`
                                : "Not attempted yet"}
                            </p>
                            {item.challengeKey === nextActionKey && (
                              <span className="rounded-full bg-warning/10 px-2 py-0.5 text-xs font-medium text-warning">
                                Next action
                              </span>
                            )}
                          </div>
                          <div className="flex min-w-0 flex-wrap items-center gap-2">
                            <Link
                              href={`/coding?challenge=${encodeURIComponent(item.challengeKey)}&prepBriefId=${encodeURIComponent(brief.id)}#challenge-${item.challengeKey}`}
                              aria-label={`Practice this challenge: ${item.challengeTitle}`}
                              className="tap-link inline-flex min-h-11 items-center text-sm font-medium text-primary hover:underline"
                            >
                              Practice this challenge
                            </Link>
                          </div>
                        </li>
                      ))}
                    </ul>
                  </section>
                )}

                <div className="flex min-w-0 flex-wrap items-center gap-2.5">
                  <LinkButton href={practiceHref} size="sm">
                    Start an interview for this role
                  </LinkButton>
                  {brief.recommendedCodingChallengeKey && (
                    <LinkButton
                      href={`/coding?challenge=${encodeURIComponent(brief.recommendedCodingChallengeKey)}&prepBriefId=${encodeURIComponent(brief.id)}#challenge-${brief.recommendedCodingChallengeKey}`}
                      variant="outline"
                      size="sm"
                    >
                      Practice coding for this role
                    </LinkButton>
                  )}
                </div>
              </div>
            )}
          </>
        )}
      </CardContent>
    </Card>
    </div>
  );
}
