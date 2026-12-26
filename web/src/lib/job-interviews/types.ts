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
};

export type PlanCompetency = { key: string; displayName: string; masteryScore: number | null };

export type PlanPractice = { durationMinutes: number; mode: string };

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
