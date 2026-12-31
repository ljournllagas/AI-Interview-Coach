import { languageLabel } from "@/lib/career-profiles/presentation";
import { formatManilaDate } from "@/lib/dates";

import type { CertificateView, CodingCertificateFacts } from "./types";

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
export function copyLine({ facts, issuedAt }: CertificateView): string {
  return `Certificate of practice, Coding Lab, ${facts.trackName} track (${languagesText(facts.languages)}), AI Interview Coach, ${manilaMonth.format(new Date(issuedAt))}`;
}

export function certificateTitle(certificate: CertificateView): string {
  return `Certificate of practice, ${certificate.facts.trackName} track, ${formatManilaDate(certificate.issuedAt)}`;
}

export function challengeHref(challengeKey: string | null): string {
  return challengeKey ? `/coding?challenge=${encodeURIComponent(challengeKey)}` : "/coding";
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
