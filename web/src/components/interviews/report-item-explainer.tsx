"use client";

import { ChevronRight } from "lucide-react";
import { useId, useState } from "react";

import { GroundedExplainer } from "@/components/explainer/grounded-explainer";
import { requestReportItemExplainer } from "@/lib/explainer/client";
import type { ReportExplainerItem } from "@/lib/explainer/types";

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
        className="inline-flex min-h-11 w-fit cursor-pointer items-center gap-1.5 text-sm font-medium text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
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
