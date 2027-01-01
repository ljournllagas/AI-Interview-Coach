export type CodingLanguage = "csharp" | "python";

export type CodingJobContext = {
  prepBriefId: string;
  jobDescriptionTitle: string;
};

export type CodingExample = {
  input: string;
  output: string;
  explanation: string;
};

export type CodingChallenge = {
  key: string;
  title: string;
  language: CodingLanguage;
  careerProfileKey: string;
  careerProfileDisplayName: string;
  description: string;
  starterCode: string;
  difficulty: "easy" | "medium" | "hard";
  competencyKeys: string[];
  examples: CodingExample[];
  hints: string[];
};

export type CodingSolutionView = {
  challengeKey: string;
  language: CodingLanguage;
  referenceSolution: string;
  explanation: string;
  timeComplexity: string;
  spaceComplexity: string;
};

export type CodeTestResult = {
  name: string;
  passed: boolean;
  message: string;
};

export type CodeExampleResult = {
  input: string;
  expected: string;
  actual: string;
  passed: boolean;
};

export type CodingAttemptPrevious = {
  id: string;
  status: string;
  passedTests: number;
  totalTests: number;
  createdAt: string;
};

export type CodingFeedbackView = {
  summary: string;
  rootCause: string;
  suggestions: string[];
  nextSteps: string[];
  promptVersion: string;
  modelId: string;
  createdAt: string;
};

export type CodingRating = "needs-practice" | "got-it";

export type CodingRatingView = {
  id: string;
  rating: CodingRating;
  ratedAt: string;
  nextReviewAt: string;
};

export type CodingAttemptView = {
  id: string;
  challengeKey: string;
  challengeTitle: string;
  language: CodingLanguage;
  careerProfileKey: string;
  status: string;
  passedTests: number;
  totalTests: number;
  tests: CodeTestResult[];
  /** The public examples, run after a failure. Empty for other results and for old attempts. */
  examples?: CodeExampleResult[];
  compileError: string | null;
  runtimeError: string | null;
  timedOut: boolean;
  createdAt: string;
  previousAttempt: CodingAttemptPrevious | null;
  feedback: CodingFeedbackView | null;
  rating?: CodingRating | null;
  ratedAt?: string | null;
  /** On the response to a run only. */
  signalPoints?: {
    earned: number;
    reason?: "solution_opened" | "already_earned" | null;
    newTier?: string | null;
  } | null;
};

export type CodingAttemptHistoryView = CodingAttemptView & {
  code: string;
};
