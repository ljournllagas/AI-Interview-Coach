"use client";

import { useEffect, useState } from "react";

import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/api/client";
import { formatManilaDate } from "@/lib/dates";
import type { InterviewDetail, InterviewReportView } from "@/lib/interviews/types";

const pollIntervalMs = 5_000;
const pendingRetryAfterMs = 2 * 60_000;

const levelLabels: Record<string, string> = {
  junior: "Junior",
  mid: "Mid-level",
  senior: "Senior",
  architect: "Architect",
};

function scoreLabel(score: number | null, assessed: boolean): string {
  return assessed && score !== null ? String(score) : "Not assessed";
}

/** The ended-room report (R10): scores, coverage, per-question evaluations, and the retry states. */
export function ReportView({
  interview,
  report: initialReport,
  error,
  loadFailed,
  hasAnsweredTurn,
  onRetry,
  onReload,
  onUpdated,
}: {
  interview: InterviewDetail;
  report: InterviewReportView | null | undefined;
  error: string | null;
  loadFailed: boolean;
  hasAnsweredTurn: boolean;
  onRetry: () => void;
  onReload: () => void;
  onUpdated: () => void;
}) {
  // A pending row polls itself; the room remounts this view when it hands over a newer row.
  const [live, setLive] = useState<InterviewReportView | undefined>(undefined);
  const [stalePending, setStalePending] = useState(false);
  const report = live ?? initialReport;
  const pending = report?.status === "pending";

  useEffect(() => {
    if (interview.status !== "ended" || !pending) return;

    const timer = setInterval(() => {
      if (document.visibilityState !== "visible") return;

      apiFetch<InterviewReportView>(`/api/v1/interviews/${interview.id}/report`)
        .then((loaded) => {
          setLive(loaded);
          onUpdated();
        })
        // Keep the pending row; the next poll tries again.
        .catch(() => undefined);
    }, pollIntervalMs);

    return () => clearInterval(timer);
  }, [interview.id, interview.status, pending, onUpdated]);

  // A pending row older than two minutes is retryable before the server notices (R10).
  useEffect(() => {
    if (report?.status !== "pending") return;

    const age = Date.now() - Date.parse(report.createdAt);
    const timer = setTimeout(() => setStalePending(true), Math.max(0, pendingRetryAfterMs - age));

    return () => clearTimeout(timer);
  }, [report?.createdAt, report?.status]);

  if (interview.status !== "ended") return null;

  const reportDocument = report?.report ?? null;
  const canRetry = hasAnsweredTurn && (report?.status === "failed" || (pending && stalePending));
  // R9: Learning Mode, AI-assessed and unfinished reports never show comparables.
  const comparables =
    report?.status === "completed" &&
    interview.mode !== "learning" &&
    interview.targetLevel !== "ai_assessed"
      ? report.comparable
      : [];

  return (
    <section aria-label="Interview report" className="flex flex-col gap-4">
      {error !== null && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}

      {report?.status === "failed" && (
        <p className="text-text-secondary">The report couldn&apos;t be generated.</p>
      )}
      {pending && (
        <p role="status" aria-live="polite" className="text-text-secondary">
          Generating the report.
        </p>
      )}
      {loadFailed && report === undefined && (
        <div>
          <Button variant="outline" onClick={onReload}>
            Try again
          </Button>
        </div>
      )}
      {report === null && <p className="text-text-secondary">No report is available.</p>}

      {canRetry && (
        <div>
          <Button variant="outline" onClick={onRetry}>
            Retry
          </Button>
        </div>
      )}

      {reportDocument !== null && (
        <>
          <p className="text-text-primary">Overall score: {reportDocument.overall.toFixed(1)}</p>

          {interview.targetLevel === "ai_assessed" && (
            <p className="text-text-secondary">
              Assessed level:{" "}
              {levelLabels[reportDocument.assessedLevel] ?? reportDocument.assessedLevel}
            </p>
          )}

          {report?.coveragePartial && (
            <p className="text-warning">
              Coverage was partial: some competencies weren&apos;t covered or some dimensions
              weren&apos;t assessed.
            </p>
          )}

          <table className="w-full text-left text-sm">
            <thead className="text-text-secondary">
              <tr>
                <th className="py-1 font-medium">Dimension</th>
                <th className="py-1 font-medium">Score</th>
                <th className="py-1 font-medium">Weight</th>
              </tr>
            </thead>
            <tbody>
              {reportDocument.dimensions.map((dimension) => (
                <tr key={dimension.key} className="border-t border-border">
                  <td className="py-1">{dimension.displayName}</td>
                  <td className="py-1">{scoreLabel(dimension.score, dimension.assessed)}</td>
                  <td className="py-1">{Math.round(dimension.weight * 100)}%</td>
                </tr>
              ))}
            </tbody>
          </table>

          <section>
            <h3 className="font-medium text-text-primary">Strengths</h3>
            <ul className="list-inside list-disc text-text-secondary">
              {reportDocument.strengths.map((strength) => (
                <li key={strength}>{strength}</li>
              ))}
            </ul>
          </section>

          <section>
            <h3 className="font-medium text-text-primary">Weaknesses</h3>
            <ul className="list-inside list-disc text-text-secondary">
              {reportDocument.weaknesses.map((weakness) => (
                <li key={weakness}>{weakness}</li>
              ))}
            </ul>
          </section>

          <section>
            <h3 className="font-medium text-text-primary">Improved answers</h3>
            <ul className="list-inside list-disc text-text-secondary">
              {reportDocument.improvedAnswers.map((answer) => (
                <li key={answer.turnId}>{answer.example}</li>
              ))}
            </ul>
          </section>

          <section>
            <h3 className="font-medium text-text-primary">Recommended practice</h3>
            <p className="text-text-secondary">{reportDocument.recommendedPractice}</p>
          </section>

          {report != null && report.evaluations.length > 0 && (
            <section>
              <h3 className="font-medium text-text-primary">Per-question evaluations</h3>
              <ul className="flex flex-col gap-3">
                {report.evaluations.map((evaluation) => (
                  <li key={evaluation.turnId} className="flex flex-col gap-1">
                    <p className="text-text-primary">{evaluation.question}</p>
                    <p className="text-sm text-text-secondary">{evaluation.competencyKey}</p>
                    <ul className="text-sm text-text-secondary">
                      {evaluation.dimensions.map((dimension) => (
                        <li key={dimension.key}>
                          {dimension.displayName}:{" "}
                          {scoreLabel(dimension.score, dimension.assessed)}
                          {dimension.evidence !== "" && <> — {dimension.evidence}</>}
                        </li>
                      ))}
                    </ul>
                  </li>
                ))}
              </ul>
            </section>
          )}
        </>
      )}

      {comparables.length > 0 && (
        <section>
          <h3 className="font-medium text-text-primary">Comparable interviews</h3>
          <p className="text-text-secondary">
            Compared with {comparables.length}{" "}
            {comparables.length === 1 ? "interview" : "interviews"} using the same Career Profile,
            Target Level and rubric version.
          </p>
          <ul className="text-text-secondary">
            {comparables.map((comparable) => (
              <li key={comparable.interviewId}>
                <time dateTime={comparable.endedAt}>{formatManilaDate(comparable.endedAt)}</time> ·{" "}
                {comparable.overall.toFixed(1)}
              </li>
            ))}
          </ul>
        </section>
      )}
    </section>
  );
}
