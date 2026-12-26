// The /api/v1/progress and /api/v1/learning-recommendations shapes, matching camelCase JSON.

export type CareerProfileSummary = {
  key: string;
  displayName: string;
  description: string;
  currentVersion: number;
};

export type ProgressReportDimension = {
  key: string;
  displayName: string;
  score: number | null;
  assessed: boolean;
  weight: number;
  evidence: string;
};

export type RecentReportView = {
  interviewId: string;
  endedAt: string;
  targetLevel: string;
  rubricVersion: string;
  mode: string;
  overall: number;
  comparable: boolean;
  format?: string;
};

export type ComparableReportView = {
  interviewId: string;
  endedAt: string;
  targetLevel: string;
  rubricVersion: string;
  overall: number;
  dimensions: ProgressReportDimension[];
};

export type ProgressDimensionView = {
  key: string;
  displayName: string;
  score: number;
  assessedCount: number;
  latestInterviewId: string;
};

export type RecurringGapView = {
  label: string;
  count: number;
  latestInterviewId: string;
};

export type ProgressOverviewView = {
  careerProfileKey: string;
  displayName: string;
  profileVersionNumber: number;
  rubricVersion: string;
  completedReportCount: number;
  recentReports: RecentReportView[];
  comparable: ComparableReportView[];
  latest: ComparableReportView | null;
  previous: ComparableReportView | null;
  delta: number | null;
  dimensions: ProgressDimensionView[];
  recurringGaps: RecurringGapView[];
};

export type SkillCompetencyView = {
  key: string;
  displayName: string;
};

export type SkillHistoryView = {
  id: string;
  source: string;
  proficiency: string;
  confidence: string | null;
  evidence: string | null;
  explanation: string | null;
  assessedAt: string;
  interviewId: string | null;
  turnId: string | null;
  competencyKey: string | null;
};

export type SkillProgressView = {
  id: string;
  skillKey: string;
  displayName: string;
  category: string;
  competencies: SkillCompetencyView[];
  proficiency: string | null;
  source: string | null;
  confidence: string | null;
  evidenceCount: number;
  qualifyingCount: number;
  lastAssessedAt: string | null;
  manualExplanation: string | null;
  history: SkillHistoryView[];
};

export type SkillsProgressView = {
  careerProfileKey: string;
  displayName: string;
  profileVersionNumber: number;
  rubricVersion: string;
  skills: SkillProgressView[];
};

export type LearningRecommendationView = {
  id: string;
  careerProfileKey: string;
  competencyKey: string;
  competencyDisplayName: string;
  skillId: string | null;
  skillKey: string | null;
  skillDisplayName: string | null;
  title: string;
  activity: string;
  rationale: string;
  recurrenceCount: number;
  status: string;
  sourceInterviewId: string | null;
  createdAt: string;
  updatedAt: string;
  completedAt: string | null;
};

export type LearningPlanItemView = {
  id: string;
  competencyKey: string;
  competencyDisplayName: string;
  category: string;
  coverageWeight: number;
  mastery: "not_started" | "developing" | "proficient" | string;
  masteryScore: number | null;
  evidenceCount: number;
  interviewEvidenceCount: number;
  drillEvidenceCount: number;
  codingEvidenceCount: number;
  lastPracticedAt: string | null;
  nextReviewAt: string | null;
  reviewDue: boolean;
  createdAt: string;
  updatedAt: string;
};

export type LearningPlanSuggestionView = {
  competencyKey: string;
  competencyDisplayName: string;
  category: string;
  coverageWeight: number;
  priority: number;
  assessedSkillCount: number;
  skillCount: number;
};

export type LearningPlanView = {
  careerProfileKey: string;
  displayName: string;
  profileVersionNumber: number;
  completedCount: number;
  items: LearningPlanItemView[];
  suggested: LearningPlanSuggestionView[];
};

export type ProgressActivityType =
  | "review_completed"
  | "lesson_completed"
  | "quiz_attempt"
  | "drill_rated"
  | "prep_bank_rated"
  | "glossary_rated"
  | "coding_attempt"
  | "practice_drill_started"
  | "interview_ended";

export type ProgressActivityCounts = {
  reviews: number;
  lessons: number;
  quizAttempts: number;
  quizMisses: number;
  drillRatings: number;
  prepBankRatings: number;
  glossaryRatings: number;
  practiceDrills: number;
  codingAttempts: number;
  interviews: number;
  total: number;
};

export type ProgressActivityEvent = {
  id: string;
  type: ProgressActivityType;
  occurredAt: string;
  href: string;
};

export type ProgressActivityView = {
  weekStart: string;
  weekEnd: string;
  counts: ProgressActivityCounts;
  timeline: ProgressActivityEvent[];
};

// GET /api/v1/progress/readiness
export type ReadinessAction = {
  type:
    | "interview"
    | "practice_dimension"
    | "competency_evidence"
    | "competency_practice"
    | "behavioral_interview";
  competencyKey: string | null;
  competencyName: string | null;
  dimensionKey: string | null;
  dimensionName: string | null;
  interviewId: string | null;
};

export type ReadinessRequirement = {
  key: "interviews" | "score" | "coverage" | "weak_skills" | "behavioral";
  state: "met" | "not_met" | "no_data";
  current: number | null;
  target: number;
  clearParts: number | null;
  action: ReadinessAction | null;
};

export type ReadinessView = {
  careerProfileKey: string;
  targetLevel: string;
  rubricVersion: string;
  state: "not_enough_evidence" | "all_met" | "some_open";
  met: number;
  total: number;
  requirements: ReadinessRequirement[];
  windowDays: number;
  computedAt: string;
  rubricChanged: boolean;
};
