// The /api/v1/prep-briefs shapes, matching camelCase JSON.
import type { AnalysisStatus } from "@/lib/documents/types";

export type PrepBriefRequirement = {
  requirement: string;
  importance: "required" | "nice_to_have" | "responsibility";
  status: "strong" | "partial" | "gap";
  resumeEvidence: string;
  interviewEvidence: string;
  action: string;
};

export type PrepBriefGap = {
  title: string;
  priority: "high" | "medium" | "low";
  why: string;
  action: string;
};

export type PrepBriefQuestion = {
  question: string;
  kind: "technical" | "behavioral";
  focus: string;
};

export type PrepBriefContent = {
  summary: string;
  requirements: PrepBriefRequirement[];
  gaps: PrepBriefGap[];
  likelyQuestions: PrepBriefQuestion[];
  studyActions: string[];
};

export type PrepBriefCodingAttempt = {
  id: string;
  status: string;
  passedTests: number;
  totalTests: number;
  createdAt: string;
};

export type PrepBriefCodingRecommendation = {
  challengeKey: string;
  challengeTitle: string;
  language: string;
  difficulty: string;
  gapTitle: string | null;
  reason: string;
  latestAttempt: PrepBriefCodingAttempt | null;
};

export type PrepBriefStudyLink = {
  section: "gap" | "requirement" | "study_action";
  index: number;
  competencyKey: string;
  competencyDisplayName: string;
};

export type PrepBriefView = {
  id: string;
  jobDescriptionId: string;
  jobDescriptionVersionId: string;
  jobDescriptionTitle: string;
  jobDescriptionVersionNumber: number;
  resumeId: string | null;
  resumeVersionId: string | null;
  resumeName: string | null;
  resumeVersionNumber: number | null;
  careerProfileKey: string;
  careerProfileDisplayName: string;
  content: PrepBriefContent;
  createdAt: string;
  updatedAt: string;
  recommendedCodingChallengeKey: string | null;
  recommendedCodingChallenges: PrepBriefCodingRecommendation[];
  studyLinks?: PrepBriefStudyLink[];
};

export type PrepBriefProfileOption = {
  key: string;
  displayName: string;
};

export type PrepBriefResumeOption = {
  resumeId: string;
  displayName: string;
  versionId: string;
  versionNumber: number;
  analysisStatus: AnalysisStatus;
};
