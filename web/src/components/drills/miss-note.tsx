"use client";

import { useEffect, useRef } from "react";

import { renderInlineCode, stripInlineCodeDelimiters } from "@/lib/glossary/inline-code";

function guidance(points: readonly string[], checked: readonly boolean[] = []) {
  const missed = points.filter((_, index) => checked[index] !== true);
  if (points.length > 0 && missed.length === 0) {
    return {
      lead: "You ticked every point. Next time, say them all before you reveal the answer.",
      missed,
    };
  }
  if (points.length === 0) {
    return {
      lead: "Next time, say your answer out loud first, then tick what you covered.",
      missed,
    };
  }
  if (missed.length === points.length && points.length > 2) {
    return { lead: "Start with these, then add the rest next time:", missed: missed.slice(0, 2) };
  }
  return { lead: "Next time, add:", missed };
}

/** The note as plain text, for the live region each practice surface already has. */
export function missNoteText(points: readonly string[], checked?: readonly boolean[]): string {
  const { lead, missed } = guidance(points, checked);
  return stripInlineCodeDelimiters(missed.length > 0 ? `${lead} ${missed.join("; ")}` : lead);
}

/** What to do differently after a `Needs practice` rating, built from the unticked points. */
export function MissNote({
  points,
  checked,
}: {
  points: readonly string[];
  checked?: readonly boolean[];
}) {
  const { lead, missed } = guidance(points, checked);
  const ref = useRef<HTMLDivElement>(null);
  // A rating can leave the result below the fold, so bring the note into view once.
  useEffect(() => {
    ref.current?.scrollIntoView?.({ block: "nearest" });
  }, []);

  return (
    <div ref={ref} className="flex scroll-my-24 flex-col gap-1 text-sm leading-relaxed">
      <p className="font-medium text-text-primary">{lead}</p>
      {missed.length > 0 && (
        <ul className="list-disc pl-5 text-text-secondary">
          {missed.map((point) => (
            <li key={point}>{renderInlineCode(point)}</li>
          ))}
        </ul>
      )}
    </div>
  );
}
