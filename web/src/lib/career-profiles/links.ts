/** Builds the Competency Learning Hub path for a Career Profile competency. */
export function competencyHubHref(profileKey: string, competencyKey: string): string {
  return `/career-profiles/${encodeURIComponent(profileKey)}/competencies/${encodeURIComponent(competencyKey)}`;
}

/** Builds the Prep Bank link filtered to a competency, optionally targeting one question. */
export function prepBankQuestionHref(
  profileKey: string,
  competencyKey: string,
  questionId?: string | null,
): string {
  const question = questionId ? `&question=${encodeURIComponent(questionId)}` : "";
  return `/drills?profile=${encodeURIComponent(profileKey)}&competency=${encodeURIComponent(competencyKey)}${question}#prep-bank`;
}

/** Builds the Interview Drill link filtered to a profile. */
export function interviewDrillHref(profileKey: string, drillId: string): string {
  return `/drills?profile=${encodeURIComponent(profileKey)}&drill=${encodeURIComponent(drillId)}`;
}

/** Builds the Coding Lab link for a challenge and its in-page anchor. */
export function codingChallengeHref(challengeKey: string): string {
  return `/coding?challenge=${encodeURIComponent(challengeKey)}#challenge-${challengeKey}`;
}

/** Builds the glossary link prefilled to a profile competency. */
export function glossaryCompetencyHref(profileKey: string, competencyKey: string): string {
  return `/glossary?profile=${encodeURIComponent(profileKey)}&competency=${encodeURIComponent(competencyKey)}`;
}

/** Builds the learning interview link for a profile competency at a level. */
export function learningInterviewHref(
  profileKey: string,
  learningLevel: string,
  competencyKey: string,
): string {
  return `/interviews/new?profile=${encodeURIComponent(profileKey)}&level=${learningLevel}&mode=learning&competency=${encodeURIComponent(competencyKey)}`;
}

/** Builds the prefilled study workspace form link for a profile competency. */
export function studyWorkspaceFormHref(profileKey: string, competencyKey: string): string {
  return `/study?profile=${encodeURIComponent(profileKey)}&competency=${encodeURIComponent(competencyKey)}`;
}

/** Builds the guided project path of a Career Profile. */
export function projectHref(profileKey: string): string {
  return `/career-profiles/${encodeURIComponent(profileKey)}/project`;
}
