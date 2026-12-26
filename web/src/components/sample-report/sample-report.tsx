"use client";

import { ReportRailNav } from "@/components/interviews/report-nav";
import { ReportView } from "@/components/interviews/report-view";
import { sampleInterview, sampleReport, sampleTurns } from "@/lib/sample-report/sample";

const noop = () => {};

/** The real report view over fixed data, laid out as the report page lays it out. */
export function SampleReport() {
  return (
    <div className="grid gap-5 xl:grid-cols-[minmax(0,1fr)_20rem]">
      <div className="flex min-w-0 max-w-[820px] flex-col gap-4">
        <ReportView
          sample
          interview={sampleInterview}
          turns={sampleTurns}
          report={sampleReport}
          profileName=".NET Backend Engineer"
          error={null}
          loadFailed={false}
          hasAnsweredTurn
          onRetry={noop}
          onReload={noop}
          onUpdated={noop}
        />
      </div>
      <aside
        aria-label="On this report"
        className="hidden flex-col gap-4 xl:sticky xl:top-20 xl:flex xl:self-start"
      >
        <ReportRailNav
          sample
          questions={sampleReport.evaluations.map((evaluation) => ({
            id: `review-${evaluation.turnId}`,
            label: `Question ${evaluation.sequence}`,
          }))}
        />
      </aside>
    </div>
  );
}
