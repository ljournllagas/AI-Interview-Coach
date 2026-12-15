import { StatusPill, type Tone } from "@/components/ui/status-pill";
import type { AnalysisStatus } from "@/lib/documents/types";

const labels: Record<AnalysisStatus, string> = {
  pending: "Pending",
  completed: "Analysed",
  failed: "Analysis failed",
  consent_required: "Needs AI consent",
};

const tones: Record<AnalysisStatus, Tone> = {
  pending: "neutral",
  completed: "success",
  failed: "danger",
  consent_required: "warning",
};

export function StatusBadge({ status }: { status: AnalysisStatus }) {
  return <StatusPill tone={tones[status]}>{labels[status]}</StatusPill>;
}

/**
 * The stored status is a snapshot taken when analysis was requested, so a
 * document queued before consent was granted still reads "Needs AI consent".
 * Consent is the live input; every surface derives the label from it.
 */
export function analysisStatusWithConsent(
  status: AnalysisStatus,
  consentCurrent: boolean,
): AnalysisStatus {
  return status === "consent_required" && consentCurrent ? "pending" : status;
}
