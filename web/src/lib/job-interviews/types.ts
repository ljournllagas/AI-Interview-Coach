export type JobInterviewStatus = "planned" | "done" | "cancelled";

export type JobInterview = {
  id: string;
  jobDescriptionId: string | null;
  /** Null for a row without a job, and for a job without a title. */
  jobTitle: string | null;
  jobArchived: boolean;
  careerProfileKey: string;
  careerProfileName: string;
  targetLevel: "junior" | "mid" | "senior" | "architect";
  label: string;
  roundType: string;
  /** "yyyy-MM-dd", a Manila date. */
  interviewDate: string;
  hoursPerWeek: number;
  status: JobInterviewStatus;
  createdAt: string;
  updatedAt: string;
  /** Null until the learner saves a record. */
  recordedAt: string | null;
};

export type InterviewResult = "waiting" | "next_round" | "offer" | "rejected" | "withdrew";

export type RecordQuestion = {
  id: string;
  question: string;
  myAnswer: string | null;
  selfRating: "went_well" | "went_badly" | null;
  competencyKey: string | null;
  questionType: "technical" | "design" | "behavioral" | "coding";
  hasPracticeDrill: boolean;
};

export type InterviewRecord = {
  id: string;
  jobDescriptionId: string | null;
  label: string;
  careerProfileKey: string;
  targetLevel: JobInterview["targetLevel"];
  interviewDate: string;
  status: JobInterviewStatus;
  result: InterviewResult | null;
  notes: string | null;
  recordedAt: string | null;
  questions: RecordQuestion[];
};

export type PlanCompetency = { key: string; displayName: string; masteryScore: number | null };

export type PlanPractice = { durationMinutes: number; mode: string; format?: string | null };

export type PlanWeek = {
  weekStart: string;
  review: boolean;
  competencies: PlanCompetency[];
  practice: PlanPractice[];
};

export type PlanDay = {
  date: string;
  kind: "study" | "review" | "interview";
  prepBrief: boolean;
  competencies: PlanCompetency[];
  practice: PlanPractice[];
};

export type JobInterviewPlan = {
  interview: JobInterview;
  today: string;
  profileActive: boolean;
  profileSelected: boolean;
  plan: {
    state: "long" | "short" | "passed" | "closed" | "profileUnavailable";
    daysUntil: number;
    weeks: PlanWeek[];
    hiddenWeeks: number;
    days: PlanDay[];
  };
  pastWeeks: { weekStart: string; activityTotal: number; interviewsEnded: number }[];
};
