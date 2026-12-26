import type { JobInterview, JobInterviewPlan } from "./types";

export function jobInterview(overrides: Partial<JobInterview> = {}): JobInterview {
  return {
    id: "row-1",
    jobDescriptionId: "jd-1",
    jobTitle: "Senior Engineer",
    jobArchived: false,
    careerProfileKey: "dotnet-backend-engineer",
    careerProfileName: "Dotnet Backend Engineer",
    targetLevel: "senior",
    label: "Acme technical round",
    roundType: "technical",
    interviewDate: "2027-01-12",
    hoursPerWeek: 5,
    status: "planned",
    createdAt: "2026-12-20T00:00:00Z",
    updatedAt: "2026-12-20T00:00:00Z",
    ...overrides,
  };
}

export function jobInterviewPlan(
  overrides: Omit<Partial<JobInterviewPlan>, "plan"> & {
    plan?: Partial<JobInterviewPlan["plan"]>;
  } = {},
): JobInterviewPlan {
  const { plan, ...rest } = overrides;
  return {
    interview: jobInterview(),
    today: "2026-12-26",
    profileActive: true,
    profileSelected: true,
    plan: { state: "long", daysUntil: 17, weeks: [], hiddenWeeks: 0, days: [], ...plan },
    pastWeeks: [],
    ...rest,
  };
}
