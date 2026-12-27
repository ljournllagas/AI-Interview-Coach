import type { CareerProfileCompetencies } from "@/lib/career-profiles/types";
import type { LearningPlanView } from "@/lib/progress/types";

export type SuggestedStudyTopic = { competencyKey: string; displayName: string };

const topicLimit = 3;

function topicsFromPlan(plan: LearningPlanView | null | undefined): SuggestedStudyTopic[] {
  if (!Array.isArray(plan?.items)) return [];
  return plan.items
    .filter((item) => item.mastery !== "proficient")
    .slice(0, topicLimit)
    .map((item) => ({
      competencyKey: item.competencyKey,
      displayName: item.competencyDisplayName,
    }));
}

function topicsFromCompetencies(
  competencies: CareerProfileCompetencies | null | undefined,
): SuggestedStudyTopic[] {
  if (!Array.isArray(competencies?.competencies)) return [];
  return [...competencies.competencies]
    .sort((left, right) => right.coverageWeight - left.coverageWeight)
    .slice(0, topicLimit)
    .map((competency) => ({
      competencyKey: competency.key,
      displayName: competency.displayName,
    }));
}

/**
 * Up to three topics to study next: the Learning Plan's first topics that are not proficient yet, or
 * the Career Profile's heaviest competencies when the plan has none. The dashboard and Study use the
 * same list, so both name the same first topic.
 */
export function suggestedStudyTopics(
  plan: LearningPlanView | null | undefined,
  competencies: CareerProfileCompetencies | null | undefined,
): SuggestedStudyTopic[] {
  const planned = topicsFromPlan(plan);
  return planned.length > 0 ? planned : topicsFromCompetencies(competencies);
}
