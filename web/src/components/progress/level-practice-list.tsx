import { ChevronRight } from "lucide-react";
import type { ReactNode } from "react";

import { levelName, otherLevelsText } from "@/components/drills/level-gap";
import { LinkButton } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { StatusPill } from "@/components/ui/status-pill";
import type { LearningLevel } from "@/lib/career-profiles/types";
import type { LevelPracticeRow } from "@/lib/progress/level-practice";

const shown = 5;

const levelNames: Record<LearningLevel, string> = {
  junior: "Junior-level",
  mid: "Mid-level",
  senior: "Senior-level",
  architect: "Architect-level",
};

const headings: Record<LearningLevel, string> = {
  junior: "Practice for Junior level",
  mid: "Practice for Mid-level",
  senior: "Practice for Senior level",
  architect: "Practice for Architect level",
};

const weakSourceNames = { coding: "in Coding Lab", glossary: "in the Glossary" } as const;

const statuses = {
  "needs-practice": { label: "Needs practice", tone: "warning" },
  "not-practiced": { label: "Not practiced at this level", tone: "neutral" },
  solid: { label: "Solid so far", tone: "success" },
} as const;

/** The ranked, self-rated practice list for one learning level. */
export function LevelPracticeList({
  level,
  rows,
  primary,
  rowAction,
  children,
}: {
  level: LearningLevel;
  rows: LevelPracticeRow[];
  /** True when "Practice next" is the page's solid primary. */
  primary: boolean;
  /** An extra action on every row. */
  rowAction?: (row: LevelPracticeRow) => ReactNode;
  /** Shown under the list. */
  children?: ReactNode;
}) {
  const next = rows.find((row) => row.href !== null);
  const hidden = rows.length - shown;

  const item = (row: LevelPracticeRow) => {
    const nothing = row.total === 0 && row.status !== "needs-practice";
    // Every count is at this level; weakness from elsewhere is named, not counted.
    const details = [
      row.total === 0
        ? "No key-free practice at this level"
        : `${row.rated} of ${row.total} ${levelNames[level]} ${row.total === 1 ? "item" : "items"} practiced`,
      row.needsPractice > 0
        ? `${row.needsPractice} ${row.needsPractice === 1 ? "needs" : "need"} practice`
        : row.status === "needs-practice" &&
          (row.weakOnlyIn.length > 0
            ? `Needs practice ${row.weakOnlyIn.map((source) => weakSourceNames[source]).join(" and ")}`
            : "Rated “Needs practice” at another level"),
    ];

    // The weak drill of a row can be written for other levels.
    const writtenFor = otherLevelsText(row.drillId ?? "", level);

    return (
      <li
        key={row.competencyKey}
        className="flex flex-col gap-2 border-t border-border py-3 sm:flex-row sm:items-center sm:justify-between sm:gap-3"
      >
        <div className="flex min-w-0 flex-col gap-1">
          <div className="flex flex-wrap items-center gap-2">
            <span className="font-medium text-text-primary">{row.displayName}</span>
            {!nothing && (
              <StatusPill tone={statuses[row.status].tone}>{statuses[row.status].label}</StatusPill>
            )}
          </div>
          <p className="text-sm text-text-secondary">{details.filter(Boolean).join(" · ")}</p>
          {writtenFor && (
            <p className="text-sm text-text-secondary">
              {`The linked drill has no ${levelName(level)} version. It is written for ${writtenFor}.`}
            </p>
          )}
        </div>
        <div className="flex shrink-0 flex-wrap items-center gap-2 sm:justify-end">
          {row.href !== null && (
            <LinkButton
              href={row.href}
              variant={row !== next ? "link" : primary ? "default" : "outline"}
              size="sm"
            >
              {row === next ? "Practice next" : "Practice"}
              <span className="sr-only">: {row.displayName}</span>
            </LinkButton>
          )}
          {row.drillHref && (
            <LinkButton href={row.drillHref} variant="link" size="sm">
              Open the drill
              <span className="sr-only">: {row.displayName}</span>
            </LinkButton>
          )}
          {row.levelQuestionHref && (
            <LinkButton href={row.levelQuestionHref} variant="link" size="sm">
              {`${levelName(level)} question`}
              <span className="sr-only">: {row.displayName}</span>
            </LinkButton>
          )}
          {rowAction?.(row)}
        </div>
      </li>
    );
  };

  return (
    <Card>
      <CardHeader>
        <CardTitle>{headings[level]}</CardTitle>
        <p className="max-w-prose text-sm leading-relaxed text-text-secondary">
          From your ratings and code runs. Not an assessment, and it does not change mastery or scores.
        </p>
      </CardHeader>
      <CardContent>
        <ol className="flex flex-col">{rows.slice(0, shown).map(item)}</ol>
        {hidden > 0 && (
          <details className="group/more border-t border-border">
            <summary className="inline-flex min-h-11 cursor-pointer list-none items-center gap-1.5 rounded-field text-sm font-medium text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]">
              <ChevronRight
                aria-hidden
                className="size-4 shrink-0 transition-transform group-open/more:rotate-90"
              />
              {`${hidden} more ${hidden === 1 ? "competency" : "competencies"}`}
            </summary>
            <ol start={shown + 1} className="flex flex-col">
              {rows.slice(shown).map(item)}
            </ol>
          </details>
        )}
        {children}
      </CardContent>
    </Card>
  );
}
