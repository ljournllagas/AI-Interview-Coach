"use client";

import { ChevronRight } from "lucide-react";
import Link from "next/link";
import { useCallback, useEffect, useLayoutEffect, useMemo, useRef, useState } from "react";

import {
  checklistSuggestion,
  KeyPointsChecklist,
  toggleChecklist,
  type ChecklistState,
} from "@/components/drills/key-points-checklist";
import { ReportProblem } from "@/components/content/report-problem";
import { MissNote, missNoteText } from "@/components/drills/miss-note";
import { Button, LinkButton } from "@/components/ui/button";
import { StatusPill } from "@/components/ui/status-pill";
import { formatManilaDate } from "@/lib/dates";
import { loadGlossary } from "@/lib/glossary/client";
import {
  filterGlossaryEntries,
  glossaryAllOption,
  glossaryCompetencyOptions,
  glossaryLetterGroups,
  glossaryLevelLabel,
  glossaryProfileOptions,
} from "@/lib/glossary/filter";
import { renderInlineCode } from "@/lib/glossary/inline-code";
import { buildGlossaryPracticeSession } from "@/lib/glossary/practice";
import { loadGlossaryProgress, saveGlossaryProgress } from "@/lib/glossary/progress";
import {
  glossaryProgressLabel,
  type GlossaryEntryView,
  type GlossaryProgress,
  type GlossaryProgressRating,
} from "@/lib/glossary/types";
import { SEARCH_NAVIGATE_EVENT } from "@/lib/search/navigation";

import { glossaryRecallLegend, glossaryRecallPoints } from "./glossary-recall-points";

type LoadState = "ready" | "loading" | "error";
type ProgressState = "ready" | "loading" | "error";

type PracticeState = {
  session: GlossaryEntryView[];
  index: number;
  revealed: boolean;
  pending: boolean;
  error: string | null;
  /** True once the learner rated the current term in this session. */
  rated?: boolean;
  /** Confirmation of that rating, with the day the term comes back. */
  savedLine?: string;
  /** "I recalled this" ticks for the current term. */
  checklist?: ChecklistState;
  /** Ratings saved in this session, for the end card. */
  ratings?: Record<string, GlossaryProgressRating>;
  /** True after the last term: the end card shows. */
  done?: boolean;
};

const glossaryRatingLabels = ["Needs practice", "Got it"] as const;
const glossaryRatingValues: readonly GlossaryProgressRating[] = ["needs-practice", "got-it"];
const ratingPressedClass =
  "min-h-11 aria-pressed:border-primary aria-pressed:bg-primary-subtle aria-pressed:text-primary";

function ratingSavedLine(nextReviewAt: string | undefined): string {
  if (!nextReviewAt) return "Saved.";
  if (Date.parse(nextReviewAt) <= Date.now()) return "Saved. It's in Today's review now.";
  return `Saved. Back in Today's review on ${formatManilaDate(nextReviewAt)}.`;
}

const isModifiedClick = (event: React.MouseEvent) =>
  event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey;

function withRating(
  ratings: PracticeState["ratings"],
  id: string,
  rating: GlossaryProgressRating | null,
): PracticeState["ratings"] {
  const next = { ...ratings };
  if (rating) next[id] = rating;
  else delete next[id];
  return next;
}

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
  initialProgress,
  initialPracticeTermId,
}: {
  initialEntries: GlossaryEntryView[];
  loadFailed: boolean;
  initialQuery: string;
  initialProfileKey?: string;
  /** Composite `${profileKey}:${competencyKey}` select value, or `all`. */
  initialCompetencyKey?: string;
  initialProgress?: GlossaryProgress | null;
  initialPracticeTermId?: string | null;
}) {
  const initialProgressValue = initialProgress === undefined ? {} : initialProgress;
  const initialProgressState: ProgressState = initialProgress === null ? "error" : "ready";
  const initialFocusId =
    typeof initialPracticeTermId === "string" && initialPracticeTermId.trim().length > 0
      ? initialPracticeTermId.trim().slice(0, 200)
      : null;
  const initialSessionFocus =
    initialFocusId && initialEntries.some((entry) => entry.id === initialFocusId)
      ? initialFocusId
      : null;

  const [entries, setEntries] = useState<GlossaryEntryView[]>(initialEntries);
  const [loadState, setLoadState] = useState<LoadState>(loadFailed ? "error" : "ready");
  const [query, setQuery] = useState(initialQuery);
  const [profileKey, setProfileKey] = useState(initialProfileKey ?? glossaryAllOption);
  const [competencyKey, setCompetencyKey] = useState(initialCompetencyKey ?? glossaryAllOption);
  const [progress, setProgress] = useState<GlossaryProgress | null>(initialProgressValue);
  const [progressState, setProgressState] = useState<ProgressState>(initialProgressState);
  const [savedOnly, setSavedOnly] = useState(false);
  const [pendingTermId, setPendingTermId] = useState<string | null>(null);
  const [articleErrors, setArticleErrors] = useState<Record<string, string>>({});
  const [practice, setPractice] = useState<PracticeState | null>(() => {
    if (initialProgressState !== "ready" || !initialSessionFocus) return null;
    const focusEntry = initialEntries.find((entry) => entry.id === initialSessionFocus);
    if (!focusEntry) return null;
    const initialVisible = filterGlossaryEntries(initialEntries, {
      query: initialQuery,
      profileKey: initialProfileKey ?? glossaryAllOption,
      competencyKey: initialCompetencyKey ?? glossaryAllOption,
    });
    const pool = [focusEntry, ...initialVisible.filter((entry) => entry.id !== focusEntry.id)];
    return {
      session: buildGlossaryPracticeSession(pool, initialProgressValue ?? {}, focusEntry.id),
      index: 0,
      revealed: false,
      pending: false,
      error: null,
    };
  });
  const [pendingTarget, setPendingTarget] = useState<string | null>(null);
  const practiceDefinitionRef = useRef<HTMLParagraphElement>(null);
  // A deep link straight into practice lands on the term heading, one Tab from Reveal definition.
  const practiceFocusTargetRef = useRef<
    "term" | "practice-button" | "next" | GlossaryProgressRating | null
  >(practice !== null ? "term" : null);
  const practiceNextRef = useRef<HTMLButtonElement>(null);
  const ratingGroupRef = useRef<HTMLDivElement>(null);
  const practiceTermHeadingRef = useRef<HTMLHeadingElement>(null);
  const practicePanelHeadingRef = useRef<HTMLHeadingElement>(null);
  const practiceTermsButtonRef = useRef<HTMLButtonElement>(null);
  const savedOnlyRef = useRef<HTMLButtonElement>(null);
  const mountedRef = useRef(true);
  const requestIdRef = useRef(0);
  const progressRequestRef = useRef(0);
  const articleActionRef = useRef(0);
  const practiceActionRef = useRef(0);
  const initialHashHandledRef = useRef(false);
  const pendingPracticeFocusRef = useRef<string | null>(
    initialProgressState === "ready" ? null : initialSessionFocus,
  );

  useEffect(() => {
    mountedRef.current = true;
    return () => {
      mountedRef.current = false;
      requestIdRef.current += 1;
      progressRequestRef.current += 1;
      articleActionRef.current += 1;
      practiceActionRef.current += 1;
    };
  }, []);

  useEffect(() => {
    if (practice?.revealed) practiceDefinitionRef.current?.focus();
  }, [practice?.revealed, practice?.index]);

  // A layout effect: a later effect could run after the next click and use up the target of that click.
  useLayoutEffect(() => {
    const target = practiceFocusTargetRef.current;
    if (!target) return;
    if (target === "term") {
      const heading = practiceTermHeadingRef.current ?? practicePanelHeadingRef.current;
      if (!heading) return;
      practiceFocusTargetRef.current = null;
      heading.focus();
    } else {
      // Rating disables the buttons while it saves, which drops focus, so put it back after.
      if (practice?.pending) return;
      const button =
        target === "practice-button"
          ? practiceTermsButtonRef.current
          : target === "next"
            ? practiceNextRef.current
            : ratingGroupRef.current?.querySelector<HTMLButtonElement>(`[data-rating="${target}"]`);
      if (!button) return;
      practiceFocusTargetRef.current = null;
      button.focus();
    }
  }, [practice]);

  const byId = useMemo(() => new Map(entries.map((entry) => [entry.id, entry])), [entries]);
  const profileOptions = useMemo(() => glossaryProfileOptions(entries), [entries]);
  const competencyOptions = useMemo(
    () => glossaryCompetencyOptions(entries, profileKey),
    [entries, profileKey],
  );
  const baseVisibleEntries = useMemo(
    () => filterGlossaryEntries(entries, { query, profileKey, competencyKey }),
    [entries, query, profileKey, competencyKey],
  );
  const visibleEntries = useMemo(
    () =>
      savedOnly
        ? baseVisibleEntries.filter((entry) => Boolean(progress?.[entry.id]?.saved))
        : baseVisibleEntries,
    [baseVisibleEntries, savedOnly, progress],
  );
  const visibleIds = useMemo(() => new Set(visibleEntries.map((entry) => entry.id)), [visibleEntries]);
  const groups = useMemo(() => glossaryLetterGroups(visibleEntries), [visibleEntries]);
  const filtersActive =
    query.trim().length > 0 ||
    profileKey !== glossaryAllOption ||
    competencyKey !== glossaryAllOption ||
    savedOnly;

  const clearFilters = () => {
    setQuery("");
    setProfileKey(glossaryAllOption);
    setCompetencyKey(glossaryAllOption);
    setSavedOnly(false);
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

  const startPracticeWith = (
    focusId: string | null,
    progressMap: GlossaryProgress,
    candidates: GlossaryEntryView[],
    focusTerm = false,
  ) => {
    const focusEntry = focusId ? entries.find((entry) => entry.id === focusId) : undefined;
    if (focusId && !focusEntry) return false;
    const pool = focusEntry
      ? [focusEntry, ...candidates.filter((entry) => entry.id !== focusEntry.id)]
      : candidates;
    const session = buildGlossaryPracticeSession(pool, progressMap, focusEntry?.id ?? null);
    practiceActionRef.current += 1;
    if (focusTerm) practiceFocusTargetRef.current = "term";
    setPractice({ session, index: 0, revealed: false, pending: false, error: null });
    return true;
  };

  const retryProgress = async () => {
    const requestId = ++progressRequestRef.current;
    setProgressState("loading");
    try {
      const loaded = await loadGlossaryProgress();
      if (!mountedRef.current || requestId !== progressRequestRef.current) return;
      setProgress(loaded);
      setProgressState("ready");
      const focusId = pendingPracticeFocusRef.current;
      if (focusId) {
        pendingPracticeFocusRef.current = null;
        startPracticeWith(focusId, loaded, visibleEntries, true);
      }
    } catch {
      if (!mountedRef.current || requestId !== progressRequestRef.current) return;
      setProgressState("error");
      setSavedOnly(false);
    }
  };

  const toggleArticleSaved = async (entry: GlossaryEntryView) => {
    if (progressState !== "ready" || pendingTermId !== null || practice?.pending === true) return;
    const current = progress?.[entry.id];
    const nextSaved = !(current?.saved ?? false);
    const epoch = ++articleActionRef.current;
    setPendingTermId(entry.id);
    setArticleErrors((previous) => {
      const next = { ...previous };
      delete next[entry.id];
      return next;
    });
    try {
      const updated = await saveGlossaryProgress(entry.id, {
        rating: current?.rating ?? null,
        saved: nextSaved,
      });
      if (!mountedRef.current || epoch !== articleActionRef.current) return;
      // Under Saved only the unsaved row leaves the list and takes its focus with it.
      if (savedOnly && !nextSaved) savedOnlyRef.current?.focus();
      setProgress((previous) => ({ ...(previous ?? {}), [entry.id]: updated }));
    } catch {
      if (!mountedRef.current || epoch !== articleActionRef.current) return;
      setArticleErrors((previous) => ({
        ...previous,
        [entry.id]: "Couldn't update saved terms. Try again.",
      }));
    } finally {
      if (mountedRef.current && epoch === articleActionRef.current) {
        setPendingTermId(null);
      }
    }
  };

  const ratePractice = async (value: GlossaryProgressRating) => {
    if (
      !practice ||
      !practice.revealed ||
      practice.pending ||
      pendingTermId !== null ||
      progressState !== "ready"
    ) {
      return;
    }
    const term = practice.session[practice.index];
    if (!term) return;
    const current = progress?.[term.id];
    // Clears only a rating given in this attempt; the same rating as last time is saved again.
    const nextRating = practice.rated && current?.rating === value ? null : value;
    const epoch = ++practiceActionRef.current;
    setPractice((previous) =>
      previous ? { ...previous, pending: true, error: null, savedLine: undefined } : previous,
    );
    try {
      const updated = await saveGlossaryProgress(term.id, {
        rating: nextRating,
        saved: current?.saved ?? false,
        rated: nextRating !== null,
      });
      if (!mountedRef.current || epoch !== practiceActionRef.current) return;
      setProgress((previous) => ({ ...(previous ?? {}), [term.id]: updated }));
      practiceFocusTargetRef.current = "next";
      setPractice((previous) =>
        previous
          ? {
              ...previous,
              rated: updated.rating !== null,
              ratings: withRating(previous.ratings, term.id, updated.rating),
              savedLine: ratingSavedLine(updated.nextReviewAt),
            }
          : previous,
      );
    } catch {
      if (!mountedRef.current || epoch !== practiceActionRef.current) return;
      practiceFocusTargetRef.current = value;
      setPractice((previous) =>
        previous
          ? { ...previous, error: "Couldn't save your rating. Try again." }
          : previous,
      );
    } finally {
      if (mountedRef.current && epoch === practiceActionRef.current) {
        setPractice((previous) =>
          previous ? { ...previous, pending: false } : previous,
        );
      }
    }
  };

  const togglePracticeSaved = async () => {
    if (!practice || practice.pending || pendingTermId !== null || progressState !== "ready") return;
    const term = practice.session[practice.index];
    if (!term) return;
    const current = progress?.[term.id];
    const nextSaved = !(current?.saved ?? false);
    const epoch = ++practiceActionRef.current;
    setPractice((previous) =>
      previous ? { ...previous, pending: true, error: null } : previous,
    );
    try {
      const updated = await saveGlossaryProgress(term.id, {
        rating: current?.rating ?? null,
        saved: nextSaved,
      });
      if (!mountedRef.current || epoch !== practiceActionRef.current) return;
      setProgress((previous) => ({ ...(previous ?? {}), [term.id]: updated }));
    } catch {
      if (!mountedRef.current || epoch !== practiceActionRef.current) return;
      setPractice((previous) =>
        previous
          ? { ...previous, error: "Couldn't update saved terms. Try again." }
          : previous,
      );
    } finally {
      if (mountedRef.current && epoch === practiceActionRef.current) {
        setPractice((previous) =>
          previous ? { ...previous, pending: false } : previous,
        );
      }
    }
  };

  const advancePractice = () => {
    practiceFocusTargetRef.current = "term";
    setPractice((current) => {
      if (!current) return current;
      if (current.index >= current.session.length - 1) return { ...current, done: true };
      return {
        ...current,
        index: current.index + 1,
        revealed: false,
        error: null,
        rated: false,
        savedLine: undefined,
        checklist: undefined,
      };
    });
  };

  const exitPractice = () => {
    practiceFocusTargetRef.current = "practice-button";
    setPractice(null);
  };

  const activateTarget = useCallback(
    (id: string) => {
      if (!byId.has(id)) return;
      if (!visibleIds.has(id)) {
        setQuery("");
        setProfileKey(glossaryAllOption);
        setCompetencyKey(glossaryAllOption);
        setSavedOnly(false);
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
    // Search navigates with the router, which fires no hashchange.
    const handleSearchNavigate = (event: Event) => {
      const url = new URL((event as CustomEvent<string>).detail, window.location.origin);
      const id = decodeURIComponent(url.hash.slice(1));
      if (url.pathname !== "/glossary" || !byId.has(id)) return;
      setPractice(null);
      activateTarget(id);
    };
    window.addEventListener(SEARCH_NAVIGATE_EVENT, handleSearchNavigate);
    return () => window.removeEventListener(SEARCH_NAVIGATE_EVENT, handleSearchNavigate);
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
    // The list renders only after practice closes.
  }, [pendingTarget, visibleIds, practice]);

  const handleRelatedTermClick = (event: React.MouseEvent<HTMLAnchorElement>, id: string) => {
    if (isModifiedClick(event)) return;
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

  const needsPracticeEntries = (practice?.session ?? []).filter(
    (entry) => practice?.ratings?.[entry.id] === "needs-practice",
  );
  const ratedCount = Object.keys(practice?.ratings ?? {}).length;
  const practiceTerm =
    practice && practice.session.length > 0 ? practice.session[practice.index] : null;
  const practiceEntryProgress = practiceTerm ? progress?.[practiceTerm.id] : undefined;
  const practiceBusy = practice !== null && (practice.pending || pendingTermId !== null);
  const practicePoints = practiceTerm ? glossaryRecallPoints(practiceTerm) : [];
  const practiceSuggestionIndex =
    practice && practiceTerm
      ? checklistSuggestion(practice.checklist, practicePoints.length, glossaryRatingValues.length)
      : null;
  const practiceSuggestion =
    practiceSuggestionIndex === null ? null : glossaryRatingValues[practiceSuggestionIndex];
  const practiceSuggestionId = practiceTerm ? `glossary-practice-suggested-${practiceTerm.id}` : undefined;
  // Only for a rating given to this term in this attempt; the next term clears it.
  const showMissNote =
    practice?.revealed === true &&
    practice.rated === true &&
    Boolean(practice.savedLine) &&
    practiceEntryProgress?.rating === "needs-practice";
  const articleBusy = pendingTermId !== null || practice?.pending === true;

  return (
    <div className="flex flex-col gap-6">
      {practice === null && (
        <>
          <div className="grid gap-3 rounded-panel border border-border bg-surface p-4 sm:grid-cols-2 lg:grid-cols-[minmax(0,1.4fr)_minmax(0,1fr)_minmax(0,1fr)_auto] lg:items-end">
            <div className="flex min-w-0 flex-col gap-1.5 sm:col-span-2 lg:col-span-1">
              <label htmlFor="glossary-search" className="text-sm font-medium text-text-primary">
                Search glossary
              </label>
              <input
                id="glossary-search"
                type="search"
                maxLength={100}
                value={query}
                onChange={(event) => setQuery(event.target.value)}
                placeholder="Search terms or definitions"
                className="field-input min-h-11 w-full min-w-0 text-sm"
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
                className="field-input min-h-11 w-full min-w-0 text-sm"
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
                className="field-input min-h-11 w-full min-w-0 text-sm"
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

          <div className="flex flex-wrap items-center gap-2">
            <Button
              ref={savedOnlyRef}
              type="button"
              variant="outline"
              className="min-h-11"
              aria-pressed={savedOnly}
              disabled={progressState !== "ready"}
              onClick={() => setSavedOnly((current) => !current)}
            >
              Saved only
            </Button>
            <Button
              ref={practiceTermsButtonRef}
              type="button"
              className="min-h-11"
              aria-label="Practice terms"
              disabled={progressState !== "ready" || practiceBusy || articleBusy}
              onClick={() => startPracticeWith(null, progress ?? {}, visibleEntries, true)}
            >
              Practice terms
            </Button>
          </div>

          {progressState === "loading" && (
            <p role="status" className="text-sm text-text-secondary">
              Loading glossary progress.
            </p>
          )}
          {progressState === "error" && (
            <div
              role="alert"
              className="flex flex-col items-start gap-3 rounded-panel border border-danger/30 bg-surface p-4 text-sm text-text-primary"
            >
              <p>Couldn&apos;t load glossary progress. Try again.</p>
              <Button
                type="button"
                variant="outline"
                className="min-h-11"
                aria-label="Retry glossary progress"
                onClick={() => {
                  void retryProgress();
                }}
              >
                Retry
              </Button>
            </div>
          )}
        </>
      )}

      {practice?.done && (
        <section
          aria-labelledby="glossary-practice-done"
          className="flex flex-col gap-4 rounded-panel border border-border bg-surface p-4"
        >
          <h2
            ref={practicePanelHeadingRef}
            id="glossary-practice-done"
            tabIndex={-1}
            className="font-heading text-xl font-semibold tracking-[-0.02em] text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-surface"
          >
            Practice done
          </h2>
          <ul className="flex flex-wrap gap-x-5 gap-y-1 text-sm text-text-secondary">
            <li>{`Got it: ${ratedCount - needsPracticeEntries.length}`}</li>
            <li>{`Needs practice: ${needsPracticeEntries.length}`}</li>
            <li>{`Not rated: ${practice.session.length - ratedCount}`}</li>
          </ul>
          {needsPracticeEntries.length > 0 && (
            <div>
              <h3 className="text-sm font-semibold text-text-primary">Terms that need practice</h3>
              <ul className="flex flex-wrap gap-x-4 gap-y-1">
                {needsPracticeEntries.map((entry) => (
                  <li key={entry.id}>
                    <Link
                      href={`/glossary#${entry.id}`}
                      onClick={(event) => {
                        if (isModifiedClick(event)) return;
                        event.preventDefault();
                        window.history.pushState(null, "", `/glossary#${entry.id}`);
                        setPractice(null);
                        activateTarget(entry.id);
                      }}
                      className="inline-flex min-h-11 min-w-11 items-center text-sm font-medium text-primary underline underline-offset-2 hover:text-primary-hover"
                    >
                      {entry.term}
                    </Link>
                  </li>
                ))}
              </ul>
            </div>
          )}
          <div className="flex flex-wrap items-center gap-2">
            {needsPracticeEntries.length > 0 ? (
              <Button
                type="button"
                className="min-h-11"
                onClick={() => startPracticeWith(null, progress ?? {}, needsPracticeEntries, true)}
              >
                Practice these again
              </Button>
            ) : (
              <LinkButton href="/drills" className="min-h-11">
                Open Interview Drills
              </LinkButton>
            )}
            <Button type="button" variant="outline" className="min-h-11" onClick={exitPractice}>
              Back to the glossary
            </Button>
          </div>
        </section>
      )}

      {practice !== null && !practice.done && (
        <section
          aria-label="Glossary practice"
          className="flex flex-col gap-4 rounded-panel border border-border bg-surface p-4"
        >
          <div className="flex flex-wrap items-center justify-between gap-2">
            <h2
              ref={practicePanelHeadingRef}
              tabIndex={-1}
              className="font-heading text-xl font-semibold tracking-[-0.02em] text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-surface"
            >
              Practice terms
            </h2>
            <Button
              type="button"
              variant="outline"
              size="sm"
              className="min-h-11"
              disabled={practiceBusy}
              onClick={exitPractice}
            >
              Exit practice
            </Button>
          </div>
          {practice.session.length === 0 ? (
            <p className="rounded-panel border border-border bg-background p-4 text-sm text-text-secondary">
              No terms match these practice filters.
            </p>
          ) : practiceTerm ? (
            <>
              <p className="text-xs font-medium text-text-muted">
                {`Term ${practice.index + 1} of ${practice.session.length}`}
              </p>
              <div className="flex flex-col gap-2">
                <h3
                  ref={practiceTermHeadingRef}
                  tabIndex={-1}
                  className="scroll-mt-4 font-heading text-lg font-semibold text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-surface"
                >
                  {practiceTerm.term}
                </h3>
                {practiceTerm.aliases.length > 0 && (
                  <p className="max-w-lg text-xs text-text-muted">
                    Also called: {practiceTerm.aliases.join(", ")}
                  </p>
                )}
              </div>
              <div className="flex flex-wrap items-center gap-2">
                <Button
                  type="button"
                  variant={practice.revealed ? "outline" : "default"}
                  size="sm"
                  className="min-h-11"
                  aria-expanded={practice.revealed}
                  aria-label={`${practice.revealed ? "Hide" : "Reveal"} definition for ${practiceTerm.term}`}
                  disabled={practiceBusy}
                  onClick={() =>
                    setPractice((current) =>
                      current ? { ...current, revealed: !current.revealed } : current,
                    )
                  }
                >
                  {practice.revealed ? "Hide definition" : "Reveal definition"}
                </Button>
              </div>
              {practice.revealed && (
                <>
                  <p
                    ref={practiceDefinitionRef}
                    tabIndex={-1}
                    className="max-w-lg text-sm leading-relaxed text-text-secondary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-surface"
                  >
                    {practiceTerm.definition}
                  </p>
                  {practiceTerm.example && (
                    <div className="flex flex-col gap-1 rounded-field border border-border bg-background p-3">
                      <p className="text-xs font-semibold tracking-wide text-text-muted uppercase">
                        Example
                      </p>
                      <p className="max-w-lg text-sm leading-relaxed text-text-secondary">
                        {practiceTerm.example}
                      </p>
                    </div>
                  )}
                  <KeyPointsChecklist
                    idPrefix={`glossary-practice-${practiceTerm.id}`}
                    legend={glossaryRecallLegend}
                    points={practicePoints}
                    checked={practice.checklist?.checked ?? []}
                    touched={practice.checklist?.touched ?? false}
                    ratingLabels={glossaryRatingLabels}
                    onCheckedChange={(index, value) =>
                      setPractice((current) =>
                        current
                          ? { ...current, checklist: toggleChecklist(current.checklist, index, value) }
                          : current,
                      )
                    }
                  />
                </>
              )}
              <div className="flex flex-wrap items-center gap-2">
                {practice.revealed && practiceSuggestion !== null && (
                  <p id={practiceSuggestionId} className="sr-only">
                    {`Suggested from your ticks: ${glossaryRatingLabels[glossaryRatingValues.indexOf(practiceSuggestion)]}.`}
                  </p>
                )}
                {practice.revealed && (
                  <div
                    ref={ratingGroupRef}
                    role="group"
                    aria-label="Rate this term"
                    className="flex flex-wrap items-center gap-2"
                  >
                    <Button
                      type="button"
                      variant="outline"
                      size="sm"
                      className={ratingPressedClass}
                      data-rating="needs-practice"
                      aria-pressed={
                        practice.rated === true && practiceEntryProgress?.rating === "needs-practice"
                      }
                      aria-label={`Needs practice for ${practiceTerm.term}`}
                      aria-describedby={
                        practiceSuggestion === "needs-practice" ? practiceSuggestionId : undefined
                      }
                      disabled={!practice.revealed || progressState !== "ready" || practiceBusy}
                      onClick={() => {
                        void ratePractice("needs-practice");
                      }}
                    >
                      Needs practice
                      {practiceSuggestion === "needs-practice" && (
                        <span aria-hidden>
                          <StatusPill tone="primary" className="ml-0.5">
                            Suggested
                          </StatusPill>
                        </span>
                      )}
                    </Button>
                    <Button
                      type="button"
                      variant="outline"
                      size="sm"
                      className={ratingPressedClass}
                      data-rating="got-it"
                      aria-pressed={
                        practice.rated === true && practiceEntryProgress?.rating === "got-it"
                      }
                      aria-label={`Got it for ${practiceTerm.term}`}
                      aria-describedby={
                        practiceSuggestion === "got-it" ? practiceSuggestionId : undefined
                      }
                      disabled={!practice.revealed || progressState !== "ready" || practiceBusy}
                      onClick={() => {
                        void ratePractice("got-it");
                      }}
                    >
                      Got it
                      {practiceSuggestion === "got-it" && (
                        <span aria-hidden>
                          <StatusPill tone="primary" className="ml-0.5">
                            Suggested
                          </StatusPill>
                        </span>
                      )}
                    </Button>
                  </div>
                )}
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  className="min-h-11 aria-disabled:cursor-not-allowed"
                  aria-pressed={practiceEntryProgress?.saved === true}
                  aria-label={`${practiceEntryProgress?.saved ? "Saved" : "Save term"} in practice for ${practiceTerm.term}`}
                  disabled={progressState !== "ready"}
                  aria-disabled={practiceBusy || undefined}
                  onClick={() => {
                    void togglePracticeSaved();
                  }}
                >
                  {practiceEntryProgress?.saved ? "Saved" : "Save term"}
                </Button>
                {!practice.revealed && (
                  // Before reveal the only forward action is Reveal definition; skipping stays
                  // possible but quiet so it doesn't invite skipping the recall.
                  <Button
                    type="button"
                    variant="ghost"
                    size="sm"
                    className="min-h-11"
                    disabled={practiceBusy}
                    onClick={advancePractice}
                  >
                    {practice.index >= practice.session.length - 1 ? "Skip and finish" : "Skip term"}
                  </Button>
                )}
              </div>
              <p role="status" className="text-sm text-text-secondary empty:sr-only">
                {practice.savedLine}
                {showMissNote && (
                  <span className="sr-only">
                    {` ${missNoteText(practicePoints, practice.checklist?.checked)}`}
                  </span>
                )}
              </p>
              {showMissNote && (
                <MissNote points={practicePoints} checked={practice.checklist?.checked} />
              )}
              {practice.error && (
                <p role="alert" className="text-sm text-danger">
                  {practice.error}
                </p>
              )}
              {practice.revealed && (
                <div>
                  <Button
                    ref={practiceNextRef}
                    type="button"
                    variant={practice.rated ? "default" : "outline"}
                    size="sm"
                    className="min-h-11"
                    disabled={practiceBusy}
                    onClick={advancePractice}
                  >
                    {practice.index >= practice.session.length - 1 ? "Finish practice" : "Next term"}
                  </Button>
                </div>
              )}
            </>
          ) : null}
        </section>
      )}

      {practice === null && (
        <>
          <p role="status" className="text-sm text-text-secondary">
            Showing {visibleEntries.length} of {entries.length} terms.
          </p>

          {groups.length > 1 && (
            <nav aria-label="Glossary letters" className="flex flex-wrap items-center gap-2">
              {groups.map((group) => (
                <a
                  key={group.letter}
                  href={`#glossary-letter-${group.letter}`}
                  aria-label={`Jump to ${group.letter}`}
                  className="inline-flex min-h-11 min-w-11 items-center justify-center rounded-field border border-border bg-surface px-3 text-sm font-medium text-text-primary outline-none transition-colors hover:border-border-strong hover:bg-background focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
                >
                  {group.letter}
                </a>
              ))}
            </nav>
          )}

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
                  className="scroll-mt-16 font-heading text-xl font-semibold tracking-[-0.02em] text-text-primary"
                >
                  {group.letter}
                </h2>
                {group.entries.map((entry) => {
                  const relatedTerms = entry.relatedTermIds
                    .map((id) => byId.get(id))
                    .filter((item): item is GlossaryEntryView => Boolean(item));
                  const entryProgress = progress?.[entry.id];
                  return (
                    <article
                      key={entry.id}
                      id={entry.id}
                      aria-labelledby={`glossary-term-${entry.id}`}
                      tabIndex={-1}
                      className="scroll-mt-16 max-w-[68ch] rounded-panel border border-border bg-surface p-4 outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background sm:p-5"
                    >
                      <div className="flex flex-col gap-2.5">
                        <h3
                          id={`glossary-term-${entry.id}`}
                          className="font-heading text-lg font-semibold text-text-primary"
                        >
                          {entry.term}
                        </h3>
                        <p className="max-w-lg text-sm leading-relaxed text-text-secondary">{entry.definition}</p>
                        {progressState === "ready" && (
                          <div className="flex flex-wrap items-center gap-2">
                            <p className="text-xs text-text-muted">
                              {`Progress: ${glossaryProgressLabel(entryProgress?.rating ?? null)}${
                                entryProgress?.saved ? " · Saved" : ""
                              }`}
                            </p>
                            <Button
                              type="button"
                              variant="outline"
                              size="sm"
                              className="min-h-11 aria-disabled:cursor-not-allowed"
                              aria-pressed={entryProgress?.saved === true}
                              aria-label={`${entryProgress?.saved ? "Saved" : "Save term"} ${entry.term}`}
                              aria-disabled={articleBusy || undefined}
                              onClick={() => {
                                void toggleArticleSaved(entry);
                              }}
                            >
                              {entryProgress?.saved ? "Saved" : "Save term"}
                            </Button>
                          </div>
                        )}
                        {articleErrors[entry.id] && (
                          <p role="alert" className="text-sm text-danger">
                            {articleErrors[entry.id]}
                          </p>
                        )}
                        {entry.aliases.length > 0 && (
                          <p className="max-w-lg text-xs text-text-muted">
                            Also called: {entry.aliases.join(", ")}
                          </p>
                        )}
                        {entry.example && (
                          <div className="flex flex-col gap-1 rounded-field border border-border bg-background p-3">
                            <p className="text-xs font-semibold tracking-wide text-text-muted uppercase">
                              Example
                            </p>
                            <p className="max-w-lg text-sm leading-relaxed text-text-secondary">{entry.example}</p>
                          </div>
                        )}
                        {(relatedTerms.length > 0 ||
                          entry.relatedCompetencies.length > 0 ||
                          entry.relatedQuestions.length > 0) && (
                          <details className="group rounded-field border border-border bg-background/50 px-3 py-0.5 text-sm text-text-secondary">
                            <summary className="inline-flex min-h-11 cursor-pointer list-none items-center gap-1.5 font-semibold text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background">
                              <ChevronRight
                                aria-hidden
                                className="size-4 transition-transform group-open:rotate-90"
                              />
                              Related learning
                            </summary>
                            <div className="flex flex-col gap-2.5 pb-2">
                              {relatedTerms.length > 0 && (
                                <div className="flex flex-col gap-1">
                                  <h4 className="text-sm font-semibold text-text-primary">
                                    Related terms
                                  </h4>
                                  <ul className="flex flex-wrap gap-x-4 gap-y-1">
                                    {relatedTerms.map((related) => (
                                      <li key={related.id}>
                                        <Link
                                          href={`/glossary#${related.id}`}
                                          onClick={(event) =>
                                            handleRelatedTermClick(event, related.id)
                                          }
                                          className="inline-flex min-h-11 min-w-11 items-center text-sm font-medium text-primary underline underline-offset-2 hover:text-primary-hover"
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
                                  <h4 className="text-sm font-semibold text-text-primary">
                                    Related competencies
                                  </h4>
                                  <ul className="flex flex-col gap-1">
                                    {entry.relatedCompetencies.map((related) => (
                                      <li key={`${related.profileKey}:${related.competencyKey}`}>
                                        <Link
                                          href={related.deepLink}
                                          className="inline-flex min-h-11 min-w-11 flex-wrap items-center gap-x-1.5 text-sm font-medium text-primary underline underline-offset-2 hover:text-primary-hover"
                                        >
                                          {related.competencyDisplayName} —{" "}
                                          {related.profileDisplayName}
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
                                  <ul className="flex max-w-lg flex-col gap-1.5">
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
                                          className="inline-flex min-h-11 min-w-11 items-center text-sm font-medium text-primary underline underline-offset-2 hover:text-primary-hover"
                                        >
                                          {renderInlineCode(related.question)}
                                        </Link>
                                      </li>
                                    ))}
                                  </ul>
                                </div>
                              )}
                            </div>
                          </details>
                        )}
                        <ReportProblem contentType="glossary_term" contentId={entry.id} />
                      </div>
                    </article>
                  );
                })}
              </section>
            ))
          )}
        </>
      )}
    </div>
  );
}