import type { InterviewHistoryItem, InterviewStatus } from "./types";

export type SessionTone = "primary" | "success" | "warning" | "danger" | "info" | "neutral";

export type SessionStatus = {
  label: string;
  tone: SessionTone;
};

const lifecycleLabels: Record<InterviewStatus, SessionStatus> = {
  ready: { label: "Ready to start", tone: "info" },
  active: { label: "In progress", tone: "primary" },
  paused: { label: "Paused", tone: "warning" },
  interrupted: { label: "Interrupted", tone: "neutral" },
  expired: { label: "Expired", tone: "neutral" },
  ended: { label: "Completed", tone: "neutral" },
  abandoned: { label: "Abandoned", tone: "neutral" },
};

/**
 * One user-facing status per row. A closed interview reports the state of its
 * report, because that is what the reader is waiting on.
 */
export function sessionStatus(
  interview: Pick<InterviewHistoryItem, "status" | "reportStatus">,
): SessionStatus {
  if (interview.status === "ended") {
    if (interview.reportStatus === "pending") return { label: "Report generating", tone: "warning" };
    if (interview.reportStatus === "failed") return { label: "Report failed", tone: "danger" };
    if (interview.reportStatus === "completed") return { label: "Report ready", tone: "success" };
  }

  return lifecycleLabels[interview.status];
}
