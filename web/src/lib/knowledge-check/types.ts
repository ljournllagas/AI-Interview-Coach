/** The JSON of the Knowledge Check API (KnowledgeCheckContracts.cs). */
export type KnowledgeCheckState = "not_started" | "in_progress" | "waiting" | "passed" | "created";

export type KnowledgeCheckStatusView = {
  offered: boolean;
  state: KnowledgeCheckState;
  openAttempt: { id: string; answered: number } | null;
  lastAttempt: { id: string; correctCount: number; passed: boolean; submittedAt: string } | null;
  nextAttemptAt: string | null;
};

export type KnowledgeCheckQuestionView = {
  id: string;
  competencyName: string;
  text: string;
  options: string[];
};

export type CompetencyResultView = {
  key: string;
  name: string;
  correct: number;
  total: number;
  inLatestProfile: boolean;
};

export type WrongAnswer = {
  questionId: string;
  competencyKey: string;
  competencyName: string;
  text: string;
  options: string[];
  chosen: number;
  correct: number;
  explanation: string;
  source: { title: string; publisher: string; url: string };
};

export type KnowledgeCheckResultView = {
  correctCount: number;
  questionCount: number;
  passed: boolean;
  competencies: CompetencyResultView[];
  wrong: WrongAnswer[];
};

export type KnowledgeCheckAttemptView = {
  id: string;
  careerProfileKey: string;
  profileName: string;
  offered: boolean;
  submittedAt: string | null;
  questions: KnowledgeCheckQuestionView[];
  answers: Record<string, number>;
  result: KnowledgeCheckResultView | null;
};
