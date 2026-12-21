"use client";

import Link from "next/link";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";

import { Button } from "@/components/ui/button";
import { loadGlossary } from "@/lib/glossary/client";
import {
  filterGlossaryEntries,
  glossaryAllOption,
  glossaryCompetencyOptions,
  glossaryLetterGroups,
  glossaryLevelLabel,
  glossaryProfileOptions,
  stripInlineCodeDelimiters,
} from "@/lib/glossary/filter";
import type { GlossaryEntryView } from "@/lib/glossary/types";

type LoadState = "ready" | "loading" | "error";

function hashEntryId(): string {
  const raw = window.location.hash.startsWith("#") ? window.location.hash.slice(1) : "";
  if (!raw) return "";
  try {
    return decodeURIComponent(raw);
  } catch {
    return raw;
  }
}

export function GlossaryBrowser({
  initialEntries,
  loadFailed,
  initialQuery,
  initialProfileKey,
  initialCompetencyKey,
}: {
  initialEntries: GlossaryEntryView[];
  loadFailed: boolean;
  initialQuery: string;
  initialProfileKey?: string;
  /** Composite `${profileKey}:${competencyKey}` select value, or `all`. */
  initialCompetencyKey?: string;
}) {
  const [entries, setEntries] = useState<GlossaryEntryView[]>(initialEntries);
  const [loadState, setLoadState] = useState<LoadState>(loadFailed ? "error" : "ready");
  const [query, setQuery] = useState(initialQuery);
  const [profileKey, setProfileKey] = useState(initialProfileKey ?? glossaryAllOption);
  const [competencyKey, setCompetencyKey] = useState(initialCompetencyKey ?? glossaryAllOption);
  const [pendingTarget, setPendingTarget] = useState<string | null>(null);
  const mountedRef = useRef(true);
  const requestIdRef = useRef(0);
  const initialHashHandledRef = useRef(false);

  useEffect(() => {
    mountedRef.current = true;
    return () => {
      mountedRef.current = false;
      requestIdRef.current += 1;
    };
  }, []);

  const byId = useMemo(() => new Map(entries.map((entry) => [entry.id, entry])), [entries]);
  const profileOptions = useMemo(() => glossaryProfileOptions(entries), [entries]);
  const competencyOptions = useMemo(
    () => glossaryCompetencyOptions(entries, profileKey),
    [entries, profileKey],
  );
  const visibleEntries = useMemo(
    () => filterGlossaryEntries(entries, { query, profileKey, competencyKey }),
    [entries, query, profileKey, competencyKey],
  );
  const visibleIds = useMemo(() => new Set(visibleEntries.map((entry) => entry.id)), [visibleEntries]);
  const groups = useMemo(() => glossaryLetterGroups(visibleEntries), [visibleEntries]);
  const filtersActive = query.trim().length > 0 || profileKey !== glossaryAllOption || competencyKey !== glossaryAllOption;

  const clearFilters = () => {
    setQuery("");
    setProfileKey(glossaryAllOption);
    setCompetencyKey(glossaryAllOption);
  };

  const retry = async () => {
    const requestId = ++requestIdRef.current;
    setLoadState("loading");
    try {
      const loaded = await loadGlossary();
      if (!mountedRef.current || requestId !== requestIdRef.current) return;
      setEntries(loaded);
      setLoadState("ready");
    } catch {
      if (!mountedRef.current || requestId !== requestIdRef.current) return;
      setLoadState("error");
    }
  };

  const activateTarget = useCallback(
    (id: string) => {
      if (!byId.has(id)) return;
      if (!visibleIds.has(id)) {
        setQuery("");
        setProfileKey(glossaryAllOption);
        setCompetencyKey(glossaryAllOption);
        window.history.replaceState(null, "", `/glossary#${id}`);
      }
      setPendingTarget(id);
    },
    [byId, visibleIds],
  );

  useEffect(() => {
    if (loadState !== "ready" || initialHashHandledRef.current) return;
    initialHashHandledRef.current = true;
    const id = hashEntryId();
    if (id && byId.has(id)) {
      // Browser hash targeting is an external event that drives filter state.
      // eslint-disable-next-line react-hooks/set-state-in-effect
      activateTarget(id);
    }
  }, [loadState, byId, activateTarget]);

  useEffect(() => {
    const handleHashChange = () => {
      const id = hashEntryId();
      if (id && byId.has(id)) {
        activateTarget(id);
      }
    };
    window.addEventListener("hashchange", handleHashChange);
    return () => window.removeEventListener("hashchange", handleHashChange);
  }, [byId, activateTarget]);

  useEffect(() => {
    if (!pendingTarget || !visibleIds.has(pendingTarget)) return;
    const element = document.getElementById(pendingTarget);
    if (!element) return;
    element.scrollIntoView?.({ block: "start" });
    element.focus({ preventScroll: true });
    // Clear the pending target after scrolling and focusing it once.
    // eslint-disable-next-line react-hooks/set-state-in-effect
    setPendingTarget(null);
  }, [pendingTarget, visibleIds]);

  const handleRelatedTermClick = (event: React.MouseEvent<HTMLAnchorElement>, id: string) => {
    if (event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) {
      return;
    }
    event.preventDefault();
    activateTarget(id);
  };

  if (loadState === "loading") {
    return (
      <p role="status" className="text-sm text-text-secondary">
        Loading glossary…
      </p>
    );
  }

  if (loadState === "error") {
    return (
      <div
        role="alert"
        className="flex flex-col items-start gap-3 rounded-panel border border-danger/30 bg-surface p-4 text-sm text-text-primary"
      >
        <p>Couldn&apos;t load the glossary. Try again.</p>
        <Button type="button" variant="outline" className="min-h-11" onClick={retry}>
          Retry
        </Button>
      </div>
    );
  }

  return (
    <div className="flex flex-col gap-6">
      <div className="grid gap-3 rounded-panel border border-border bg-surface p-4 sm:grid-cols-2 lg:grid-cols-4">
        <div className="flex min-w-0 flex-col gap-1.5">
          <label htmlFor="glossary-search" className="text-sm font-medium text-text-primary">
            Search glossary
          </label>
          <input
            id="glossary-search"
            type="search"
            maxLength={100}
            value={query}
            onChange={(event) => setQuery(event.target.value)}
            placeholder="Search terms, aliases and definitions"
            className="min-h-11 w-full min-w-0 rounded-field border border-border-control bg-background px-3 py-2 text-sm text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
          />
        </div>
        <div className="flex min-w-0 flex-col gap-1.5">
          <label htmlFor="glossary-profile" className="text-sm font-medium text-text-primary">
            Career Profile
          </label>
          <select
            id="glossary-profile"
            value={profileKey}
            onChange={(event) => {
              const nextProfile = event.target.value;
              setProfileKey(nextProfile);
              const stillOffered = glossaryCompetencyOptions(entries, nextProfile).some(
                (option) => option.value === competencyKey,
              );
              if (!stillOffered) {
                setCompetencyKey(glossaryAllOption);
              }
            }}
            className="min-h-11 w-full min-w-0 rounded-field border border-border-control bg-background px-3 py-2 text-sm text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
          >
            <option value={glossaryAllOption}>All profiles</option>
            {profileOptions.map((option) => (
              <option key={option.profileKey} value={option.profileKey}>
                {option.profileDisplayName}
              </option>
            ))}
          </select>
        </div>
        <div className="flex min-w-0 flex-col gap-1.5">
          <label htmlFor="glossary-competency" className="text-sm font-medium text-text-primary">
            Competency
          </label>
          <select
            id="glossary-competency"
            value={competencyKey}
            onChange={(event) => setCompetencyKey(event.target.value)}
            className="min-h-11 w-full min-w-0 rounded-field border border-border-control bg-background px-3 py-2 text-sm text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
          >
            <option value={glossaryAllOption}>All competencies</option>
            {competencyOptions.map((option) => (
              <option key={option.value} value={option.value}>
                {option.label}
              </option>
            ))}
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
        Showing {visibleEntries.length} of {entries.length} terms.
      </p>

      {entries.length === 0 ? (
        <p className="rounded-panel border border-border bg-surface p-4 text-sm text-text-secondary">
          No glossary terms are available yet.
        </p>
      ) : visibleEntries.length === 0 ? (
        <p className="rounded-panel border border-border bg-surface p-4 text-sm text-text-secondary">
          No terms match your search and filters. Try another term or clear the filters.
        </p>
      ) : (
        groups.map((group) => (
          <section
            key={group.letter}
            aria-labelledby={`glossary-letter-${group.letter}`}
            className="flex flex-col gap-3"
          >
            <h2
              id={`glossary-letter-${group.letter}`}
              className="font-heading text-xl font-semibold tracking-[-0.02em] text-text-primary"
            >
              {group.letter}
            </h2>
            {group.entries.map((entry) => {
              const relatedTerms = entry.relatedTermIds
                .map((id) => byId.get(id))
                .filter((item): item is GlossaryEntryView => Boolean(item));
              return (
                <article
                  key={entry.id}
                  id={entry.id}
                  aria-labelledby={`glossary-term-${entry.id}`}
                  tabIndex={-1}
                  className="scroll-mt-36 max-w-[68ch] rounded-panel border border-border bg-surface p-4 outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background sm:p-5"
                >
                  <div className="flex flex-col gap-2.5">
                    <h3
                      id={`glossary-term-${entry.id}`}
                      className="font-heading text-lg font-semibold text-text-primary"
                    >
                      {entry.term}
                    </h3>
                    <p className="text-sm leading-relaxed text-text-secondary">{entry.definition}</p>
                    {entry.aliases.length > 0 && (
                      <p className="text-xs text-text-muted">
                        Also called: {entry.aliases.join(", ")}
                      </p>
                    )}
                    {entry.example && (
                      <div className="flex flex-col gap-1 rounded-field border border-border bg-background p-3">
                        <p className="text-xs font-semibold tracking-wide text-text-muted uppercase">
                          Example
                        </p>
                        <p className="text-sm leading-relaxed text-text-secondary">{entry.example}</p>
                      </div>
                    )}
                    {relatedTerms.length > 0 && (
                      <div className="flex flex-col gap-1">
                        <h4 className="text-sm font-semibold text-text-primary">Related terms</h4>
                        <ul className="flex flex-wrap gap-x-4 gap-y-1">
                          {relatedTerms.map((related) => (
                            <li key={related.id}>
                              <Link
                                href={`/glossary#${related.id}`}
                                onClick={(event) => handleRelatedTermClick(event, related.id)}
                                className="inline-flex min-h-11 items-center text-sm font-medium text-primary underline underline-offset-2 hover:text-primary-hover"
                              >
                                {related.term}
                              </Link>
                            </li>
                          ))}
                        </ul>
                      </div>
                    )}
                    {entry.relatedCompetencies.length > 0 && (
                      <div className="flex flex-col gap-1">
                        <h4 className="text-sm font-semibold text-text-primary">Related competencies</h4>
                        <ul className="flex flex-col gap-1">
                          {entry.relatedCompetencies.map((related) => (
                            <li key={`${related.profileKey}:${related.competencyKey}`}>
                              <Link
                                href={related.deepLink}
                                className="inline-flex min-h-11 flex-wrap items-center gap-x-1.5 text-sm font-medium text-primary underline underline-offset-2 hover:text-primary-hover"
                              >
                                {related.competencyDisplayName} — {related.profileDisplayName}
                              </Link>
                            </li>
                          ))}
                        </ul>
                      </div>
                    )}
                    {entry.relatedQuestions.length > 0 && (
                      <div className="flex flex-col gap-1">
                        <h4 className="text-sm font-semibold text-text-primary">
                          Related prep questions
                        </h4>
                        <ul className="flex flex-col gap-1.5">
                          {entry.relatedQuestions.map((related) => (
                            <li
                              key={related.id}
                              className="flex flex-wrap items-baseline gap-x-2 gap-y-1 text-sm"
                            >
                              <span className="rounded-field border border-border bg-background px-2 py-0.5 text-xs font-semibold text-text-secondary">
                                {glossaryLevelLabel(related.level)}
                              </span>
                              <Link
                                href={related.deepLink}
                                className="inline-flex min-h-11 items-center text-sm font-medium text-primary underline underline-offset-2 hover:text-primary-hover"
                              >
                                {stripInlineCodeDelimiters(related.question)}
                              </Link>
                            </li>
                          ))}
                        </ul>
                      </div>
                    )}
                  </div>
                </article>
              );
            })}
          </section>
        ))
      )}
    </div>
  );
}
