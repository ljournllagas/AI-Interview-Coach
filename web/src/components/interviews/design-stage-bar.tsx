"use client";

import { useState } from "react";

import type { DesignStageView } from "@/lib/interviews/types";

const stageNames: Record<string, string> = {
  requirements: "Requirements",
  high_level: "High-level design",
  deep_dive: "Deep dive",
  failure: "Failure and scale",
  summary: "Summary",
};

export function designStageName(key: string): string {
  return stageNames[key] ?? key;
}

function formatLeft(seconds: number): string {
  const left = Math.max(0, seconds);

  return `${Math.floor(left / 60)}:${String(left % 60).padStart(2, "0")} left`;
}

/** The stages of a design round, with the time left of the current one. */
export function DesignStageBar({
  stages,
  current,
  activeSeconds,
  durationMinutes,
}: {
  stages: DesignStageView[];
  current: string | null;
  activeSeconds: number;
  durationMinutes: number;
}) {
  // Adjusted during render: only a change is announced, never the stage the page opened on.
  const [stage, setStage] = useState(current);
  const [announcement, setAnnouncement] = useState("");
  if (current !== stage) {
    setStage(current);
    setAnnouncement(current === null || stage === null ? "" : `Stage: ${designStageName(current)}`);
  }

  return (
    <>
      <ol aria-label="Design stages" className="flex flex-col gap-1.5">
        {stages.map((row) => {
          const isCurrent = row.key === current;

          return (
            <li
              key={row.key}
              aria-current={isCurrent ? "step" : undefined}
              className="flex flex-wrap items-center justify-between gap-x-2 gap-y-1"
            >
              <span
                data-stage-name
                className={isCurrent ? "font-semibold text-text-primary" : "text-text-secondary"}
              >
                {designStageName(row.key)}
              </span>
              {isCurrent && (
                <span className="flex items-center gap-2 text-xs text-text-secondary">
                  <span className="rounded-full border border-border-strong px-2 py-0.5 font-medium text-text-primary">
                    Current
                  </span>
                  <span className="tabular-nums">
                    {formatLeft((row.endsAtSecond ?? durationMinutes * 60) - activeSeconds)}
                  </span>
                </span>
              )}
            </li>
          );
        })}
      </ol>
      <p role="status" aria-live="polite" className="sr-only">
        {announcement}
      </p>
    </>
  );
}
