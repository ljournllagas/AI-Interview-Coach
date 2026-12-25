"use client";

import { useGlossaryEntries } from "@/components/glossary/glossary-provider";
import { GlossaryTerm } from "@/components/glossary/glossary-term";
import { segmentGlossaryText } from "@/lib/glossary/match";

/** A prompt as inline text: backtick spans as code, glossary terms open their definition in place. */
export function GlossaryText({ text, codeClassName }: { text: string; codeClassName: string }) {
  const entries = useGlossaryEntries();
  const seen = new Set<string>();
  return text.split("`").map((part, index) =>
    index % 2 === 1 && part.length > 0 ? (
      <code key={index} className={codeClassName}>
        {part}
      </code>
    ) : (
      segmentGlossaryText(part, entries, seen, text).map((segment, position) => {
        const entry = entries.find((candidate) => candidate.id === segment.entryId);
        return entry ? (
          <GlossaryTerm key={`${index}-${position}`} entry={entry}>
            {segment.text}
          </GlossaryTerm>
        ) : (
          segment.text
        );
      })
    ),
  );
}
