"use client";

import { createContext, useContext, type ReactNode } from "react";

import type { GlossaryEntryView } from "@/lib/glossary/types";

const GlossaryContext = createContext<GlossaryEntryView[]>([]);

export function GlossaryProvider({
  entries,
  children,
}: {
  entries: GlossaryEntryView[];
  children: ReactNode;
}) {
  return <GlossaryContext.Provider value={entries}>{children}</GlossaryContext.Provider>;
}

export function useGlossaryEntries(): GlossaryEntryView[] {
  return useContext(GlossaryContext);
}
