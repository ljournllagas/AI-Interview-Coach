"use client";

import { Dumbbell, GraduationCap } from "lucide-react";
import { useRouter } from "next/navigation";
import { useState } from "react";

import { Button, LinkButton } from "@/components/ui/button";
import { useAiAccess } from "@/components/ai/ai-access-provider";
import { apiFetch } from "@/lib/api/client";
import { userMessage } from "@/lib/api/errors";
import { competencyHubHref } from "@/lib/career-profiles/links";
import type { LearningLevel } from "@/lib/career-profiles/types";
import { formatManilaDate } from "@/lib/dates";
import type { LearningPlanItemView, LearningPlanView } from "@/lib/progress/types";

function formatCoverage(weight: number): string {
  const percent = Math.round(weight * 1000) / 10;
  return Number.isInteger(percent) ? `${percent}%` : `${percent.toFixed(1)}%`;
}

function evidenceSummary(item: LearningPlanItemView): string {
  if (item.evidenceCount === 0) {
    return "No evidence yet — practice or study this topic to start.";
  }

  const parts = [
    item.interviewEvidenceCount > 0 &&
      `${item.interviewEvidenceCount} ${item.interviewEvidenceCount === 1 ? "interview" : "interviews"}`,
    item.drillEvidenceCount > 0 &&
      `${item.drillEvidenceCount} ${item.drillEvidenceCount === 1 ? "drill" : "drills"}`,
    item.codingEvidenceCount > 0 &&
      `${item.codingEvidenceCount} Coding Lab ${
        item.codingEvidenceCount === 1 ? "attempt" : "attempts"
      }`,
  ].filter((part): part is string => Boolean(part));

  return parts.length > 0
    ? `Evidence: ${item.evidenceCount} · ${parts.join(", ")}`
    : `Evidence: ${item.evidenceCount}`;
}

function masteryLabel(value: string): string {
  if (value === "not_started") return "Not started";
  if (value === "proficient") return "Proficient";
  return "Developing";
}

function nextActionCopy(item: LearningPlanItemView, aiBlocked: boolean): string {
  if (item.reviewDue) return "Review due — practice this competency again.";
  if (item.mastery === "not_started") {
    return aiBlocked
      ? "Start with Prep Bank practice questions."
      : "Start with a targeted learning interview.";
  }
  if (item.mastery === "proficient") return "Maintain mastery with a spaced review.";
  return "Keep practising to build mastery evidence.";
}

/** Saved learning-plan items, mastery evidence, spaced review and the ranked next best action. */
export function LearningPlanPanel({
  careerProfileKey,
  level,
  plan,
  showDrillsLink = true,
  demotePrimary = false,
}: {
  careerProfileKey: string;
  level: LearningLevel;
  plan: LearningPlanView;
  /** Avoid repeating the page-level Interview Drills link when an empty state already shows one. */
  showDrillsLink?: boolean;
  /** True when the page already has a solid primary above the plan. */
  demotePrimary?: boolean;
}) {
  const router = useRouter();
  const { aiAccess } = useAiAccess();
  const aiBlocked = !aiAccess.aiAvailable;
  const [saving, setSaving] = useState(false);
  const [completingId, setCompletingId] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const items = plan.items;
  const suggested = plan.suggested;

  const practiceHref = (competencyKey: string) => {
    const query = new URLSearchParams({
      profile: careerProfileKey,
      level,
      mode: "learning",
      competency: competencyKey,
    });
    return `/interviews/new?${query.toString()}`;
  };

  const practiceQuestionsHref = (competencyKey: string) => {
    const query = new URLSearchParams({
      view: "prep-bank",
      profile: careerProfileKey,
      competency: competencyKey,
    });
    return `/drills?${query.toString()}`;
  };

  const savePlan = async () => {
    setError(null);
    setSaving(true);
    try {
      await apiFetch<LearningPlanView>(
        `/api/v1/learning-plan/sync?careerProfileKey=${encodeURIComponent(careerProfileKey)}`,
        { method: "POST" },
      );
      router.refresh();
    } catch (caught) {
      setError(userMessage(caught, "Couldn't save the learning plan. Try again."));
    } finally {
      setSaving(false);
    }
  };

  const complete = async (id: string) => {
    setError(null);
    setCompletingId(id);
    try {
      await apiFetch<LearningPlanView>(
        `/api/v1/learning-plan/items/${id}/complete?careerProfileKey=${encodeURIComponent(careerProfileKey)}`,
        { method: "POST" },
      );
      router.refresh();
    } catch (caught) {
      setError(userMessage(caught, "Couldn't complete the plan item. Try again."));
    } finally {
      setCompletingId(null);
    }
  };

  return (
    <div className="flex flex-col gap-3">
      {aiBlocked && showDrillsLink && (
        <div>
          <LinkButton
            href={`/drills?profile=${encodeURIComponent(careerProfileKey)}`}
            variant="outline"
            size="sm"
          >
            <Dumbbell aria-hidden className="size-4" />
            Open Interview Drills
          </LinkButton>
        </div>
      )}
      {error && (
        <p
          role="alert"
          className="rounded-field border border-danger/30 bg-danger/5 px-3 py-2 text-sm text-danger"
        >
          {error}
        </p>
      )}
      {items.length === 0 ? (
        <div className="flex flex-col gap-3">
          <p className="text-sm text-text-secondary">
            {plan.completedCount === 0
              ? "No saved plan items yet. Save the assessed priorities to build your plan."
              : "No active plan items."}
          </p>
          {suggested.length > 0 ? (
            <>
              <h3 className="text-sm font-semibold text-text-primary">Assessed priorities</h3>
              <p className="max-w-prose text-sm text-text-secondary">
                Based on assessed evidence and exam weight, not your self-ratings.
              </p>
              <ul className="flex flex-col gap-2">
                {suggested.map((suggestion) => (
                  <li
                    key={suggestion.competencyKey}
                    className="flex flex-col gap-0.5 rounded-field border border-border bg-background/50 px-3 py-2 text-sm"
                  >
                    <span className="font-medium text-text-primary">
                      {suggestion.competencyDisplayName}
                    </span>
                    <span className="text-xs text-text-secondary">
                      {suggestion.category} · {formatCoverage(suggestion.coverageWeight)} coverage ·{" "}
                      {suggestion.assessedSkillCount} of {suggestion.skillCount} linked skills
                      assessed
                    </span>
                  </li>
                ))}
              </ul>
              <div>
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  disabled={saving}
                  onClick={() => void savePlan()}
                >
                  {saving ? "Saving…" : "Save suggested plan"}
                </Button>
              </div>
            </>
          ) : (
            <p className="text-sm text-text-secondary">
              No further learning priorities are suggested from the current skill profile.
            </p>
          )}
        </div>
      ) : (
        <ul className="flex flex-col gap-3">
          {items.map((item, index) => (
            <li
              key={item.id}
              className="flex flex-col gap-2 rounded-field border border-border-control p-3"
            >
              <div className="flex flex-wrap items-start justify-between gap-x-3 gap-y-1">
                <div className="flex min-w-0 flex-col gap-1">
                  {index === 0 && (
                    <span className="w-fit rounded-full bg-primary-subtle px-2 py-0.5 text-xs font-medium text-primary">
                      Next best action
                    </span>
                  )}
                  <h3 className="text-sm font-medium text-text-primary">
                    {item.competencyDisplayName}
                  </h3>
                  <span className="text-xs text-text-secondary">
                    {item.category} · {formatCoverage(item.coverageWeight)} coverage
                  </span>
                </div>
                <span className="shrink-0 rounded-full border border-border bg-surface px-2 py-0.5 text-xs text-text-secondary">
                  {masteryLabel(item.mastery)}
                </span>
              </div>
              {index === 0 && (
                <p className="text-sm text-text-secondary">{nextActionCopy(item, aiBlocked)}</p>
              )}
              <div className="flex flex-wrap items-baseline gap-x-3 gap-y-1 text-sm text-text-muted">
                {item.masteryScore !== null && <span>Mastery {item.masteryScore}/100</span>}
                <span className="max-w-prose">{evidenceSummary(item)}</span>
                {(item.lastPracticedAt || item.reviewDue || item.nextReviewAt) && (
                  <span className="flex flex-wrap items-center gap-x-3 gap-y-1">
                    {item.lastPracticedAt && (
                      <span>Last practiced {formatManilaDate(item.lastPracticedAt)}</span>
                    )}
                    {item.reviewDue ? (
                      <span>Review due</span>
                    ) : (
                      item.nextReviewAt && (
                        <span>Next review {formatManilaDate(item.nextReviewAt)}</span>
                      )
                    )}
                  </span>
                )}
              </div>
              <div className="flex flex-wrap items-center gap-2 pt-0.5">
                {aiBlocked ? (
                  <LinkButton
                    href={practiceQuestionsHref(item.competencyKey)}
                    variant={index === 0 && !demotePrimary ? "default" : "outline"}
                    size="sm"
                    className="w-full justify-center sm:w-auto"
                  >
                    Practice questions{" "}
                    <span className="sr-only">for {item.competencyDisplayName}</span>
                  </LinkButton>
                ) : (
                  <LinkButton
                    href={practiceHref(item.competencyKey)}
                    variant={index === 0 && !demotePrimary ? "default" : "outline"}
                    size="sm"
                    className="w-full justify-center sm:w-auto"
                    aria-label={`Practice ${item.competencyDisplayName} with a learning interview`}
                  >
                    <GraduationCap aria-hidden className="size-4" />
                    Practice
                  </LinkButton>
                )}
                <LinkButton
                  href={competencyHubHref(careerProfileKey, item.competencyKey)}
                  variant="outline"
                  size="sm"
                  className="w-full justify-center sm:w-auto"
                >
                  Open competency hub{" "}
                  <span className="sr-only">for {item.competencyDisplayName}</span>
                </LinkButton>
                <Button
                  type="button"
                  variant="ghost"
                  size="sm"
                  className="w-full justify-center sm:w-auto"
                  disabled={completingId === item.id}
                  onClick={() => void complete(item.id)}
                >
                  {completingId === item.id ? "Completing…" : "Mark complete"}{" "}
                  <span className="sr-only">for {item.competencyDisplayName}</span>
                </Button>
              </div>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
