"use client";

import { apiFetch } from "@/lib/api/client";
import type { InterviewEnvelope } from "@/lib/interviews/types";

export const heartbeatIntervalMs = 20_000;

/**
 * Heartbeats an active Interview every 20 seconds and whenever the tab's visibility
 * changes. A 204 is silent; a 200 body means the hard limit ended the Interview.
 * A missed heartbeat becomes Interrupted on the server sweep, so failures are ignored.
 */
export function startHeartbeat(
  interviewId: string,
  onEnded: (envelope: InterviewEnvelope) => void,
): () => void {
  const beat = async () => {
    try {
      const envelope = await apiFetch<InterviewEnvelope | undefined>(
        `/api/v1/interviews/${interviewId}/heartbeat`,
        { method: "POST" },
      );

      if (envelope) onEnded(envelope);
    } catch {
      // Best effort: the transcript poll picks up the status the sweep decides.
    }
  };

  const timer = setInterval(() => void beat(), heartbeatIntervalMs);
  const onVisibilityChange = () => void beat();
  document.addEventListener("visibilitychange", onVisibilityChange);

  return () => {
    clearInterval(timer);
    document.removeEventListener("visibilitychange", onVisibilityChange);
  };
}
