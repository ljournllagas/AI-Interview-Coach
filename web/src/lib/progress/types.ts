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
