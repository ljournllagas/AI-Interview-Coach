"use client";

import { ChevronRight } from "lucide-react";
import { useId, useState } from "react";

import { GroundedExplainer } from "@/components/explainer/grounded-explainer";
import { requestReportItemExplainer } from "@/lib/explainer/client";
import type { ReportExplainerItem } from "@/lib/explainer/types";

const toggleClass =
  "inline-flex min-h-11 w-fit cursor-pointer items-center gap-1.5 text-sm font-medium text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background";

export function ReportItemExplainer({
  interviewId,
  item,
  sourceLabel,
}: {
  interviewId: string;
  item: ReportExplainerItem;
  sourceLabel: string;
}) {
  const [open, setOpen] = useState(false);
  const panelId = useId();

  return (
    <div className="flex flex-col gap-2 print:hidden">
      <button
        type="button"
        className={toggleClass}
        aria-expanded={open}
        aria-controls={open ? panelId : undefined}
        onClick={() => setOpen((current) => !current)}
      >
        <ChevronRight
          aria-hidden
          className={`size-4 shrink-0 transition-transform ${open ? "rotate-90" : ""}`}
        />
        Explain this{" "}
        <span className="sr-only">({sourceLabel})</span>
      </button>
      {open && (
        <div id={panelId}>
          <GroundedExplainer
            sourceLabel={sourceLabel}
            request={({ mode }) => requestReportItemExplainer(interviewId, mode, item)}
          />
        </div>
      )}
    </div>
  );
}

export type ReportExplainerChoice = {
  /** Stable within the section. */
  key: string;
  /** What the select shows, such as "Improvement 2". */
  label: string;
  item: ReportExplainerItem;
  /** Names the item in the explainer's buttons, such as "question 1, improvement 2". */
  sourceLabel: string;
};

/**
 * One "Explain this" for a whole report section. With several items the learner picks which one
 * to explain, so the section shows one toggle instead of one per item. One item keeps the
 * per-item toggle and its name.
 */
export function ReportSectionExplainer({
  interviewId,
  sectionLabel,
  choices,
}: {
  interviewId: string;
  /** Names the section in the toggle's accessible name, such as "priority improvements". */
  sectionLabel: string;
  choices: readonly ReportExplainerChoice[];
}) {
  const [open, setOpen] = useState(false);
  const [selectedKey, setSelectedKey] = useState<string | null>(null);
  const panelId = useId();
  const selectId = useId();

  if (choices.length === 0) return null;
  if (choices.length === 1) {
    return (
      <ReportItemExplainer
        interviewId={interviewId}
        item={choices[0].item}
        sourceLabel={choices[0].sourceLabel}
      />
    );
  }

  const selected = choices.find((choice) => choice.key === selectedKey) ?? choices[0];

  return (
    <div className="flex flex-col gap-2 print:hidden">
      <button
        type="button"
        className={toggleClass}
        aria-expanded={open}
        aria-controls={open ? panelId : undefined}
        onClick={() => setOpen((current) => !current)}
      >
        <ChevronRight
          aria-hidden
          className={`size-4 shrink-0 transition-transform ${open ? "rotate-90" : ""}`}
        />
        Explain this{" "}
        <span className="sr-only">({sectionLabel})</span>
      </button>
      {open && (
        <div id={panelId} className="flex flex-col gap-2">
          <div className="flex flex-col gap-1.5">
            <label htmlFor={selectId} className="text-sm font-medium text-text-primary">
              What to explain
            </label>
            <select
              id={selectId}
              value={selected.key}
              onChange={(event) => setSelectedKey(event.target.value)}
              className="field-input min-h-11 text-sm sm:max-w-sm"
            >
              {choices.map((choice) => (
                <option key={choice.key} value={choice.key}>
                  {choice.label}
                </option>
              ))}
            </select>
          </div>
          {/* A new choice starts a fresh explainer, so no answer is shown for the wrong item. */}
          <GroundedExplainer
            key={selected.key}
            sourceLabel={selected.sourceLabel}
            request={({ mode }) => requestReportItemExplainer(interviewId, mode, selected.item)}
          />
        </div>
      )}
    </div>
  );
}
