/** Builds the Competency Learning Hub path for a Career Profile competency. */
export function competencyHubHref(profileKey: string, competencyKey: string): string {
  return `/career-profiles/${encodeURIComponent(profileKey)}/competencies/${encodeURIComponent(competencyKey)}`;
}
