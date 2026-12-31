import { formatManilaDate } from "@/lib/dates";

import type { CertificateView } from "./types";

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
