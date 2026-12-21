"use client";

import type { ReactNode } from "react";

import type { GlossaryEntryView } from "@/lib/glossary/types";

export function GlossaryTerm({
  entry,
  children,
}: {
  entry: GlossaryEntryView;
  children?: ReactNode;
}) {
  return (
    <button
      type="button"
      data-glossary-term={entry.id}
      className="inline rounded-sm font-inherit text-inherit underline decoration-dotted underline-offset-2 outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
    >
      {children ?? entry.term}
    </button>
  );
}
