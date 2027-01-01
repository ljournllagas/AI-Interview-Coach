"use client";

import { BookMarked, Search } from "lucide-react";
import { useEffect, useMemo, useRef, useState } from "react";

import { Button, LinkButton } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { EmptyState } from "@/components/ui/empty-state";
import { loadAnswerLibrary } from "@/lib/answer-library/client";
import {
  answerLibraryCompetencyAll,
  answerLibraryCompetencyOptions,
  buildAnswerLibraryEntries,
  filterAnswerLibraryEntries,
  type AnswerLibraryEntry,
} from "@/lib/answer-library/filter";
import {
  answerLibraryDrillStatusLabel,
  answerLibraryKindLabel,
  answerLibraryRatingLabel,
  answerLibraryTabItems,
  type AnswerLibraryData,
  type AnswerLibrarySource,
} from "@/lib/answer-library/types";
import { codingStatusSummary } from "@/lib/coding/status";
import { formatManilaDate } from "@/lib/dates";
import {
  inlineCodeHeadingClassName,
  renderInlineCode,
  stripInlineCodeDelimiters,
} from "@/lib/glossary/inline-code";
import { cn } from "@/lib/utils";

type LoadState = "ready" | "loading" | "error";

const drillSourceLabels = {
  interview: "Open report",
  prep_brief: "Open Prep Brief",
  job_interview: "Open record",
};

const actionLinkClass = "min-h-11 w-full justify-center sm:w-auto";

function entryDateLabel(entry: AnswerLibraryEntry): string {
  switch (entry.source) {
    case "prep_bank":
    case "practice_drill":
      return `Updated ${formatManilaDate(entry.item.updatedAt)}`;
    case "interview":
      return `Answered ${formatManilaDate(entry.item.answeredAt)}`;
    case "coding_attempt":
      return `Attempted ${formatManilaDate(entry.item.createdAt)}`;
    case "answer_coach":
      return `Evaluated ${formatManilaDate(entry.item.evaluatedAt)}`;
  }
}

function EntryCard({ entry }: { entry: AnswerLibraryEntry }) {
  const kind = answerLibraryKindLabel(
    entry.source,
    entry.source === "answer_coach" ? entry.item.source : undefined,
  );
  const titleText = stripInlineCodeDelimiters(entry.title);
  const metaParts = [
    kind,
    entry.profileDisplayName,
    entry.competencyDisplayName,
    entryDateLabel(entry),
  ].filter((part): part is string => part !== null && part.length > 0);

  return (
    <Card className="min-w-0">
      <CardContent className="flex min-w-0 flex-col gap-3">
        <p className="text-xs text-text-muted">{metaParts.join(" · ")}</p>
        <p className="break-words text-base font-semibold text-text-primary">
          {renderInlineCode(entry.title, inlineCodeHeadingClassName)}
        </p>

        {entry.source === "prep_bank" && (
          <>
            {entry.item.answerDraft.length > 0 && (
              <p className="whitespace-pre-wrap break-words text-sm text-text-secondary">
                {`Your draft: ${entry.item.answerDraft}`}
              </p>
            )}
            {entry.item.rating !== null && (
              <p className="text-sm text-text-secondary">
                {`Rating: ${answerLibraryRatingLabel(entry.item.rating)}`}
              </p>
            )}
            {entry.item.saved && <p className="text-sm text-text-secondary">Bookmarked</p>}
            <div className="flex flex-wrap gap-2">
              <LinkButton
                href={entry.item.deepLink}
                variant="outline"
                size="sm"
                className={actionLinkClass}
                aria-label={`Open question: ${titleText}`}
              >
                Open question
              </LinkButton>
            </div>
          </>
        )}

        {entry.source === "practice_drill" && (
          <>
            <p className="text-sm text-text-secondary">
              {`Status: ${answerLibraryDrillStatusLabel(entry.item.status)}`}
            </p>
            <p className="whitespace-pre-wrap break-words text-sm text-text-secondary">
              {`Your answer: ${entry.item.answer}`}
            </p>
            {entry.item.originalAnswer !== null && (
              <p className="whitespace-pre-wrap break-words text-sm text-text-secondary">
                {`Before: ${entry.item.originalAnswer}`}
              </p>
            )}
            {entry.item.improvedAnswer !== null && (
              <p className="whitespace-pre-wrap break-words text-sm text-text-secondary">
                {`Stronger answer: ${entry.item.improvedAnswer}`}
              </p>
            )}
            <div className="flex flex-wrap gap-2">
              <LinkButton
                href={entry.item.deepLink}
                variant="outline"
                size="sm"
                className={actionLinkClass}
                aria-label={`Open drill: ${titleText}`}
              >
                Open drill
              </LinkButton>
              {entry.item.sourceDeepLink !== null && (
                <LinkButton
                  href={entry.item.sourceDeepLink}
                  variant="outline"
                  size="sm"
                  className={actionLinkClass}
                  aria-label={`${drillSourceLabels[entry.item.sourceKind]}: ${titleText}`}
                >
                  {drillSourceLabels[entry.item.sourceKind]}
                </LinkButton>
              )}
            </div>
          </>
        )}

        {entry.source === "interview" && (
          <>
            <p className="whitespace-pre-wrap break-words text-sm text-text-secondary">
              {`Your answer: ${entry.item.answer}`}
            </p>
            <div className="flex flex-wrap gap-2">
              <LinkButton
                href={entry.item.deepLink}
                variant="outline"
                size="sm"
                className={actionLinkClass}
                aria-label={
                  entry.item.interviewStatus === "ended"
                    ? `Open report: ${titleText}`
                    : `Open interview: ${titleText}`
                }
              >
                {entry.item.interviewStatus === "ended" ? "Open report" : "Open interview"}
              </LinkButton>
            </div>
          </>
        )}

        {entry.source === "coding_attempt" && (
          <>
            <p className="break-words text-sm text-text-secondary">
              {codingStatusSummary(
                entry.item.status,
                entry.item.passedTests,
                entry.item.totalTests,
              )}
            </p>
            <div className="flex flex-wrap gap-2">
              <LinkButton
                href={entry.item.deepLink}
                variant="outline"
                size="sm"
                className={actionLinkClass}
                aria-label={`Open in Coding Lab: ${titleText}`}
              >
                Open in Coding Lab
              </LinkButton>
            </div>
          </>
        )}

        {entry.source === "answer_coach" && (
          <>
            <p className="whitespace-pre-wrap break-words text-sm text-text-secondary">
              {`Your answer: ${entry.item.answer}`}
            </p>
            {entry.item.improvedAnswer.length > 0 && (
              <p className="whitespace-pre-wrap break-words text-sm text-text-secondary">
                {`Stronger answer: ${entry.item.improvedAnswer}`}
              </p>
            )}
            <div className="flex flex-wrap gap-2">
              <LinkButton
                href={entry.item.deepLink}
                variant="outline"
                size="sm"
                className={actionLinkClass}
                aria-label={`Open AI feedback: ${titleText}`}
              >
                Open AI feedback
              </LinkButton>
            </div>
          </>
        )}
      </CardContent>
    </Card>
  );
}

export function AnswerLibraryBrowser({
  initialLibrary,
  loadFailed,
}: {
  initialLibrary: AnswerLibraryData;
  loadFailed: boolean;
}) {
  const [library, setLibrary] = useState<AnswerLibraryData>(initialLibrary);
  const [state, setState] = useState<LoadState>(loadFailed ? "error" : "ready");
  const [source, setSource] = useState<"all" | AnswerLibrarySource>("all");
  const [competency, setCompetency] = useState(answerLibraryCompetencyAll);
  const [query, setQuery] = useState("");
  const [sort, setSort] = useState<"recent" | "oldest">("recent");
  const mountedRef = useRef(true);
  const requestIdRef = useRef(0);

  useEffect(() => {
    mountedRef.current = true;
    return () => {
      mountedRef.current = false;
      requestIdRef.current += 1;
    };
  }, []);

  const entries = useMemo(() => buildAnswerLibraryEntries(library), [library]);
  const competencyOptions = useMemo(() => answerLibraryCompetencyOptions(entries), [entries]);
  const visible = useMemo(
    () => filterAnswerLibraryEntries(entries, { source, competency, query, sort }),
    [entries, source, competency, query, sort],
  );
  const filtersActive =
    query.trim().length > 0 ||
    competency !== answerLibraryCompetencyAll ||
    source !== "all" ||
    sort !== "recent";
  const showCapNote =
    library.counts.prepBank > 20 ||
    library.counts.practiceDrill > 20 ||
    library.counts.interview > 20 ||
    library.counts.codingAttempt > 20 ||
    library.counts.answerCoach > 20;

  const handleRetry = async () => {
    const requestId = ++requestIdRef.current;
    setState("loading");
    try {
      const data = await loadAnswerLibrary();
      if (!mountedRef.current || requestId !== requestIdRef.current) return;
      setLibrary(data);
      setState("ready");
    } catch {
      if (!mountedRef.current || requestId !== requestIdRef.current) return;
      setState("error");
    }
  };

  const clearFilters = () => {
    setQuery("");
    setCompetency(answerLibraryCompetencyAll);
    setSource("all");
    setSort("recent");
  };

  if (state === "loading") {
    return (
      <p role="status" className="text-sm text-text-secondary">
        Loading your answers.
      </p>
    );
  }

  if (state === "error") {
    return (
      <div
        role="alert"
        className="flex flex-col items-start gap-3 rounded-panel border border-danger/30 bg-surface p-4 text-sm text-text-primary"
      >
        <p>Couldn&apos;t load your answers. Try again.</p>
        <Button type="button" variant="outline" className="min-h-11" onClick={handleRetry}>
          Retry
        </Button>
      </div>
    );
  }

  if (entries.length === 0) {
    return (
      <EmptyState
        icon={BookMarked}
        title="No answers yet"
        description="Save a Prep Bank draft, answer an interview question, run a practice drill or try a Coding Lab challenge; your answers and attempts will show up here."
      />
    );
  }

  return (
    <div className="flex min-w-0 flex-col gap-5">
      <div role="group" aria-label="Answer sources" className="flex flex-wrap gap-2">
        {answerLibraryTabItems(library.counts).map((item) => (
          <Button
            key={item.value}
            type="button"
            size="sm"
            variant="outline"
            aria-pressed={source === item.value}
            className={cn(
              "min-h-11",
              source === item.value &&
                "border-primary bg-primary-subtle text-primary hover:text-primary",
            )}
            onClick={() => setSource(item.value)}
          >
            {item.label}
          </Button>
        ))}
      </div>

      <div className="grid gap-3 rounded-panel border border-border bg-surface p-4 sm:grid-cols-2 lg:grid-cols-4">
        <div className="flex min-w-0 flex-col gap-1.5 sm:col-span-2">
          <label htmlFor="answer-library-search" className="text-sm font-medium text-text-primary">
            Search answers
          </label>
          <input
            id="answer-library-search"
            type="search"
            maxLength={100}
            value={query}
            onChange={(event) => setQuery(event.target.value)}
            placeholder="Search answers"
            className="field-input min-h-11"
          />
        </div>
        <div className="flex min-w-0 flex-col gap-1.5">
          <label htmlFor="answer-library-competency" className="text-sm font-medium text-text-primary">
            Competency
          </label>
          <select
            id="answer-library-competency"
            value={competency}
            onChange={(event) => setCompetency(event.target.value)}
            className="field-input min-h-11"
          >
            <option value={answerLibraryCompetencyAll}>All competencies</option>
            {competencyOptions.map((option) => (
              <option key={option.value} value={option.value}>
                {option.label}
              </option>
            ))}
          </select>
        </div>
        <div className="flex min-w-0 flex-col gap-1.5">
          <label htmlFor="answer-library-sort" className="text-sm font-medium text-text-primary">
            Sort
          </label>
          <select
            id="answer-library-sort"
            value={sort}
            onChange={(event) => setSort(event.target.value as "recent" | "oldest")}
            className="field-input min-h-11"
          >
            <option value="recent">Recently updated first</option>
            <option value="oldest">Oldest first</option>
          </select>
        </div>
        {filtersActive && (
          <div className="flex min-w-0 items-end">
            <Button
              type="button"
              variant="outline"
              className="min-h-11"
              onClick={clearFilters}
            >
              Clear filters
            </Button>
          </div>
        )}
      </div>

      <p role="status" className="text-sm text-text-secondary">
        {`Showing ${visible.length} of ${entries.length} answers.`}
      </p>
      {showCapNote && (
        <p className="text-sm text-text-muted">
          Only the latest 20 items per source are shown here.
        </p>
      )}

      {visible.length === 0 ? (
        <EmptyState
          icon={Search}
          title="No answers match these filters."
          description="Try a different search, source or competency."
        />
      ) : (
        <ul aria-label="My answers" className="flex flex-col gap-4">
          {visible.map((entry) => (
            <li key={entry.key} className="min-w-0">
              <EntryCard entry={entry} />
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
