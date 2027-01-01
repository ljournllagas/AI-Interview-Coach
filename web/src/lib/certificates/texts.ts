import { languageLabel } from "@/lib/career-profiles/presentation";
import { formatManilaDate } from "@/lib/dates";

import type { CertificateView, CodingCertificateFacts, CodingTrackView } from "./types";

const manilaMonth = new Intl.DateTimeFormat("en-US", {
  month: "long",
  year: "numeric",
  timeZone: "Asia/Manila",
});

export function languagesText(languages: string[]): string {
  return languages.map(languageLabel).join(" and ");
}

export function datesText(facts: CodingCertificateFacts): string {
  const first = formatManilaDate(facts.firstPassAt);
  const last = formatManilaDate(facts.lastPassAt);

  return first === last ? `On ${first}.` : `Between ${first} and ${last}.`;
}

/** The line that the learner copies into a CV. */
export function copyLine({ kind, facts, issuedAt }: CertificateView): string {
  const subject =
    kind === "knowledge_check"
      ? `Knowledge Check, ${facts.profileName}`
      : `Coding Lab, ${facts.trackName} track (${languagesText(facts.languages)})`;

  return `Certificate of practice, ${subject}, AI Interview Coach, ${manilaMonth.format(new Date(issuedAt))}`;
}

export function certificateTitle({ kind, facts, issuedAt }: CertificateView): string {
  const subject =
    kind === "knowledge_check" ? `${facts.profileName} Knowledge Check` : `${facts.trackName} track`;

  return `Certificate of practice, ${subject}, ${formatManilaDate(issuedAt)}`;
}

export function challengeHref(challengeKey: string | null): string {
  return challengeKey ? `/coding?challenge=${encodeURIComponent(challengeKey)}` : "/coding";
}

/** The line on the confirm step of a reference solution; null = no line. */
export function solutionWarning(
  track: CodingTrackView,
  challengeKey: string,
  opened: boolean,
): string | null {
  const { state, total, ownNeeded, passedKeys, openedBeforePass } = track;
  if (state === "created" || state === "not_possible" || opened) return null;
  if (passedKeys.includes(challengeKey) || openedBeforePass.includes(challengeKey)) return null;

  const left = total - ownNeeded - openedBeforePass.length - 1;
  if (left < 0) return "If you open it now, you can no longer earn the certificate for this track.";
  if (left === 0) {
    return "This is the last one that you can open and still earn the certificate for this track.";
  }
  return `If you open it now, this challenge no longer counts as solved on your own. You can open ${left} more and still earn the certificate for this track.`;
}

/** A certificate must not claim more than practice. Only the fixed box may use these. */
export const BANNED_WORDS: readonly string[] = [
  "certified",
  "certification",
  "qualified",
  "accredited",
  "verified skills",
  "expert",
  "passed the interview",
  "ready to be hired",
  "job-ready",
  "hired",
  "guaranteed",
  "official",
];
