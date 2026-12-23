"use client";

import { useId, useState } from "react";

import { GroundedExplainer } from "@/components/explainer/grounded-explainer";
import { Button } from "@/components/ui/button";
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
      <Button
        type="button"
        variant="outline"
        size="sm"
        className="min-h-11 w-fit"
        aria-expanded={open}
        aria-controls={open ? panelId : undefined}
        onClick={() => setOpen((current) => !current)}
      >
        Explain this{" "}
        <span className="sr-only">({sourceLabel})</span>
      </Button>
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
