export type AnalysisStatus = "pending" | "completed" | "failed" | "consent_required";

export type Skill = { name: string; skillKey: string | null };

export type CatalogueSkill = { key: string; displayName: string };

export type JobDescriptionAnalysis = {
  title: string;
  company: string | null;
  summary: string;
  seniority: string;
  requiredSkills: Skill[];
  niceToHaveSkills: Skill[];
  responsibilities: string[];
};

export type ResumeRole = {
  title: string;
  company: string;
  startDate: string | null;
  endDate: string | null;
  highlights: string[];
};

export type ResumeAnalysis = {
  summary: string;
  senioritySignal: string;
  yearsOfExperience: number | null;
  skills: Skill[];
  roles: ResumeRole[];
};

export type JobDescriptionSummary = {
  id: string;
  title: string | null;
  company: string | null;
  status: string;
  latestVersionNumber: number;
  analysisStatus: AnalysisStatus;
  updatedAt: string;
};

export type JobDescriptionVersionView = {
  id: string;
  versionNumber: number;
  text: string;
  analysis: JobDescriptionAnalysis | null;
  analysisStatus: AnalysisStatus;
  analysisEdited: boolean;
  used: boolean;
  updatedAt: string;
};

export type JobDescriptionDetail = {
  id: string;
  title: string | null;
  company: string | null;
  status: string;
  latestVersion: JobDescriptionVersionView;
};

export type ResumeSummary = {
  id: string;
  displayName: string;
  status: string;
  latestVersionNumber: number;
  extractionStatus: string;
  analysisStatus: AnalysisStatus;
  updatedAt: string;
};

export type ResumeVersionView = {
  id: string;
  versionNumber: number;
  originalFileName: string;
  contentType: string;
  fileSizeBytes: number;
  extractionStatus: string;
  extractionError: string | null;
  extractedText: string | null;
  analysis: ResumeAnalysis | null;
  analysisStatus: AnalysisStatus;
  analysisEdited: boolean;
  used: boolean;
  updatedAt: string;
};

export type ResumeDetail = {
  id: string;
  displayName: string;
  status: string;
  latestVersion: ResumeVersionView;
};

/** A document attached to an interview, as named on the review and the session. */
export type ChosenDocument = { name: string; version: number };
