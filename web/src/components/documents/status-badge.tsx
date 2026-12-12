import type { AnalysisStatus } from "@/lib/documents/types";
import { cn } from "@/lib/utils";

const labels: Record<AnalysisStatus, string> = {
  pending: "Pending",
  completed: "Analysed",
  failed: "Failed",
  consent_required: "Needs AI consent",
};

const tones: Record<AnalysisStatus, string> = {
  pending: "text-text-muted",
  completed: "text-success",
  failed: "text-danger",
  consent_required: "text-warning",
};

export function StatusBadge({ status }: { status: AnalysisStatus }) {
  return (
    <span
      className={cn(
        "rounded-full border border-border px-2 py-0.5 text-xs whitespace-nowrap",
        tones[status],
      )}
    >
      {labels[status]}
    </span>
  );
}
