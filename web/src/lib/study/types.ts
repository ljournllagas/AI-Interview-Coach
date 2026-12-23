// Shapes for /api/v1/study-* endpoints, matching camelCase JSON.

export type StudyResourceKind = "knowledge" | "community";

export type StudyCitation = {
  kind: "resource" | "app_evidence" | string;
  sourceId: string;
  label: string;
};

export type StudyResourceView = {
  id: string;
  kind: StudyResourceKind | string;
  title: string;
  url: string | null;
  notes: string;
  createdAt: string;
  updatedAt: string;
};

export type StudyQuizQuestionView = {
  id: string;
  prompt: string;
  options: string[];
};

export type StudyExplainBackPromptView = {
  id: string;
  prompt: string;
  keyPoints: string[];
  modelAnswer: string;
  citations: StudyCitation[];
};

export type StudyExplainBackAttemptView = {
  id: string;
  promptId: string;
  explanation: string;
  checkedKeyPointIndexes: number[];
  checkedCount: number;
  keyPointCount: number;
  createdAt: string;
};

export type StudyAttemptSummaryView = {
  id: string;
  correctCount: number;
  totalCount: number;
  createdAt: string;
  missedQuestionIds: string[];
};

export type StudyLessonStyle = "simpler" | "deeper" | "more-examples" | "shorter";

export type StudyLessonView = {
  id: string;
  studyWorkspaceId: string;
  lessonNumber: number;
  title: string;
  missionTie: string;
  oneWin: string;
  bodyMarkdown: string;
  primaryResourceId: string | null;
  primaryResourceTitle: string | null;
  citations: StudyCitation[];
  followUpReminder: string;
  quiz: StudyQuizQuestionView[];
  explainBack?: StudyExplainBackPromptView[];
  completedAt: string | null;
  attemptCount: number;
  latestAttempt: StudyAttemptSummaryView | null;
  promptVersion: string;
  modelId: string;
  createdAt: string;
  updatedAt: string;
};

export type StudyReferenceDocView = {
  id: string;
  studyWorkspaceId: string;
  title: string;
  bodyMarkdown: string;
  citations: StudyCitation[];
  promptVersion: string;
  modelId: string;
  createdAt: string;
  updatedAt: string;
};

export type StudyLearningRecordView = {
  id: string;
  studyWorkspaceId: string;
  title: string;
  bodyMarkdown: string;
  createdAt: string;
  updatedAt: string;
};

export type StudyWorkspaceView = {
  id: string;
  topic: string;
  missionMarkdown: string;
  notesMarkdown: string;
  careerProfileKey: string | null;
  careerProfileDisplayName: string | null;
  competencyKey: string | null;
  competencyDisplayName: string | null;
  resources: StudyResourceView[];
  lessons: StudyLessonView[];
  referenceDocs: StudyReferenceDocView[];
  learningRecords: StudyLearningRecordView[];
  createdAt: string;
  updatedAt: string;
};

export type StudyWorkspaceSummary = {
  id: string;
  topic: string;
  careerProfileKey: string | null;
  careerProfileDisplayName: string | null;
  competencyKey: string | null;
  resourceCount: number;
  lessonCount: number;
  referenceDocCount: number;
  learningRecordCount: number;
  createdAt: string;
  updatedAt: string;
};

export type StudyQuizAnswerResultView = {
  questionId: string;
  selectedOptionIndex: number;
  correctOptionIndex: number;
  correct: boolean;
  explanation: string;
  selectedOptionExplanation?: string | null;
  correctOptionExplanation?: string | null;
};

export type StudyQuizAttemptView = {
  id: string;
  studyLessonId: string;
  correctCount: number;
  totalCount: number;
  results: StudyQuizAnswerResultView[];
  missedQuestionIds: string[];
  createdAt: string;
};

export type StudyCompetencyOption = {
  key: string;
  displayName: string;
};

export type StudyProfileOption = {
  key: string;
  displayName: string;
};
