export type ProjectLink = { title: string; url: string };

export type ProjectReading = { competencyKey: string; questionId: string };

export type ProjectStep = {
  id: string;
  title: string;
  build: string;
  safety?: string | null;
  checks: { id: string; text: string }[];
  hint: string;
  links?: ProjectLink[] | null;
  readFirst: ProjectReading[];
  readAfter?: ProjectReading | null;
};

export type ProjectQuestion = { id: string; stepId?: string | null; text: string; points: string[] };

export type Project = {
  profileKey: string;
  projectKey: string;
  version: number;
  reviewStatus: string;
  title: string;
  cvLine: string;
  story: string;
  rules: string[];
  tools: string;
  aiNote: string;
  steps: ProjectStep[];
  questionsOpenAfter: string;
  questions: ProjectQuestion[];
};

export type ProjectProgress = { project: Project; doneIds: string[]; answers: Record<string, string> };

export type ProjectSummary = { profileKey: string; projectKey: string };
