import { serverApiJson } from "@/lib/api/server-fetch";

import type { InterviewHistoryItem, InterviewReportView } from "./types";

/**
 * Completed reports for the newest closed interviews, newest first. A missing or
 * failed report is skipped rather than breaking the page that asked for it.
 */
export async function loadCompletedReports(
  interviews: InterviewHistoryItem[],
  limit = 5,
): Promise<InterviewReportView[]> {
  const candidates = interviews
    .filter((interview) => interview.status === "ended" && interview.reportStatus === "completed")
    .slice(0, limit);

  const reports = await Promise.all(
    candidates.map((interview) =>
      serverApiJson<InterviewReportView>(`/api/v1/interviews/${interview.id}/report`).catch(
        () => null,
      ),
    ),
  );

  return reports.filter(
    (report): report is InterviewReportView =>
      report !== null && typeof report.report === "object" && report.report !== null,
  );
}

export function average(values: number[]): number | null {
  if (values.length === 0) return null;

  return values.reduce((sum, value) => sum + value, 0) / values.length;
}
