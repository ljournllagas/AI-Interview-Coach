"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";

import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/api/client";
import { userMessage } from "@/lib/api/errors";
import type { LearningLevel } from "@/lib/career-profiles/types";
import { formatManilaDate } from "@/lib/dates";
import type { LearningPlanItemView, LearningPlanView } from "@/lib/progress/types";

function formatCoverage(weight: number): string {
  const percent = Math.round(weight * 1000) / 10;
  return Number.isInteger(percent) ? `${percent}%` : `${percent.toFixed(1)}%`;
}

function masteryLabel(value: string): string {
  if (value === "not_started") return "Not started";
  if (value === "proficient") return "Proficient";
  return "Developing";
}

function nextActionCopy(item: LearningPlanItemView): string {
  if (item.reviewDue) return "Review due — practise this competency again.";
  if (item.mastery === "not_started") return "Start with a targeted learning interview.";
  if (item.mastery === "proficient") return "Maintain mastery with a spaced review.";
  return "Keep practising to build mastery evidence.";
}

/** Saved learning-plan items, mastery evidence, spaced review and the ranked next best action. */
export function LearningPlanPanel({
  careerProfileKey,
  level,
  plan,
}: {
  careerProfileKey: string;
  level: LearningLevel;
  plan: LearningPlanView;
}) {
  const router = useRouter();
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
            {plan.completedCount === 0 ? "No saved plan items yet." : "No active plan items."}
          </p>
          {suggested.length > 0 ? (
            <>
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
                <p className="text-sm text-text-secondary">{nextActionCopy(item)}</p>
              )}
              {item.masteryScore !== null && (
                <p className="text-xs text-text-secondary">Mastery score {item.masteryScore}/100</p>
              )}
              <p className="text-xs text-text-muted">
                {`Evidence: ${item.evidenceCount} (interviews ${item.interviewEvidenceCount}, drills ${item.drillEvidenceCount}, Coding Lab ${item.codingEvidenceCount})`}
              </p>
              <div className="flex flex-wrap items-center gap-x-3 gap-y-1 text-xs text-text-muted">
                {item.lastPracticedAt && (
                  <span>Last practised {formatManilaDate(item.lastPracticedAt)}</span>
                )}
                {item.reviewDue ? (
                  <span>Review due</span>
                ) : (
                  item.nextReviewAt && <span>Next review {formatManilaDate(item.nextReviewAt)}</span>
                )}
              </div>
              <div className="flex flex-wrap items-center gap-2">
                <Link
                  href={practiceHref(item.competencyKey)}
                  aria-label={`Practice ${item.competencyDisplayName} with a learning interview`}
                  className="tap-link inline-flex min-h-11 items-center text-sm font-medium text-primary hover:underline"
                >
                  Practice
                </Link>
                <Link
                  href={`/study?profile=${encodeURIComponent(careerProfileKey)}&competency=${encodeURIComponent(item.competencyKey)}`}
                  aria-label={`Open study workspace for ${item.competencyDisplayName}`}
                  className="tap-link inline-flex min-h-11 items-center text-sm font-medium text-primary hover:underline"
                >
                  Study
                </Link>
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  disabled={completingId === item.id}
                  onClick={() => void complete(item.id)}
                >
                  {completingId === item.id ? "Completing…" : "Mark complete"}
                </Button>
              </div>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
