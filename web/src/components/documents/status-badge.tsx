import { StatusPill, type Tone } from "@/components/ui/status-pill";
import type { AnalysisStatus } from "@/lib/documents/types";

const labels: Record<AnalysisStatus, string> = {
  pending: "Pending",
  completed: "Analysed",
  failed: "Failed",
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
