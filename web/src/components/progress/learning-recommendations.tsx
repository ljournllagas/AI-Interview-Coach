"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";

import { Button, LinkButton } from "@/components/ui/button";
import { apiFetch } from "@/lib/api/client";
import { userMessage } from "@/lib/api/errors";
import { competencyHubHref } from "@/lib/career-profiles/links";
import type { LearningRecommendationView } from "@/lib/progress/types";

/** Active learning recommendations with the profile-scoped complete action. */
export function LearningRecommendations({
  careerProfileKey,
  recommendations,
  hasCompletedReports = false,
  validCompetencyKeys,
}: {
  careerProfileKey: string;
  recommendations: LearningRecommendationView[];
  hasCompletedReports?: boolean;
  validCompetencyKeys?: readonly string[] | null;
}) {
  const router = useRouter();
  const [completingId, setCompletingId] = useState<string | null>(null);
  const [completedIds, setCompletedIds] = useState<Set<string>>(() => new Set());
  const [error, setError] = useState<string | null>(null);
  const validKeys = validCompetencyKeys ? new Set(validCompetencyKeys) : null;

  const active = recommendations.filter((recommendation) => !completedIds.has(recommendation.id));

  const complete = async (id: string) => {
    setError(null);
    setCompletingId(id);
    try {
      await apiFetch<LearningRecommendationView>(
        `/api/v1/learning-recommendations/${id}/complete?careerProfileKey=${encodeURIComponent(careerProfileKey)}`,
        { method: "POST" },
      );
      setCompletedIds((current) => new Set(current).add(id));
      router.refresh();
    } catch (caught) {
      setError(userMessage(caught, "Couldn't mark the recommendation complete. Try again."));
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
      {active.length === 0 ? (
        <p className="max-w-lg text-sm text-text-secondary">
          {hasCompletedReports
            ? "No activities generated from your reports yet. Reports with suggested activities will add them here."
            : "No active learning recommendations yet. Complete a report to generate activities from its gaps."}
        </p>
      ) : (
        <ul className="flex flex-col gap-3">
          {active.map((recommendation) => (
            <li
              key={recommendation.id}
              className="flex flex-col gap-2 rounded-field border border-border-control p-3"
            >
              <div className="flex flex-wrap items-start justify-between gap-x-3 gap-y-1">
                <div className="flex min-w-0 flex-col gap-1">
                  <h3 className="text-sm font-medium text-text-primary">
                    {recommendation.title}
                  </h3>
                  <span className="flex flex-wrap items-center gap-1.5 text-xs">
                    <span className="rounded-full bg-primary-subtle px-2 py-0.5 font-medium text-primary">
                      {recommendation.competencyDisplayName}
                    </span>
                    {recommendation.skillDisplayName && (
                      <span className="rounded-full border border-border bg-surface px-2 py-0.5 text-text-secondary">
                        {recommendation.skillDisplayName}
                      </span>
                    )}
                  </span>
                </div>
                <span className="shrink-0 text-xs text-text-muted">
                  {recommendation.recurrenceCount > 1
                    ? `Repeated ${recommendation.recurrenceCount} times`
                    : "Seen in 1 report"}
                </span>
              </div>
              <div className="flex flex-col gap-0.5 text-xs">
                <span className="font-medium tracking-[0.12em] text-text-muted uppercase">
                  What to do
                </span>
                <p className="text-sm text-text-secondary">{recommendation.activity}</p>
              </div>
              <div className="flex flex-col gap-0.5 text-xs">
                <span className="font-medium tracking-[0.12em] text-text-muted uppercase">
                  Why it helps
                </span>
                <p className="text-sm text-text-secondary">{recommendation.rationale}</p>
              </div>
              <div className="flex flex-wrap items-center gap-2">
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  disabled={completingId === recommendation.id}
                  onClick={() => void complete(recommendation.id)}
                >
                  {completingId === recommendation.id ? "Completing…" : "Mark complete"}
                </Button>
                {validKeys?.has(recommendation.competencyKey) && (
                  <LinkButton
                    href={competencyHubHref(careerProfileKey, recommendation.competencyKey)}
                    aria-label={`Study this gap: ${recommendation.title}`}
                    variant="outline"
                    size="sm"
                  >
                    Study this gap
                  </LinkButton>
                )}
              </div>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
