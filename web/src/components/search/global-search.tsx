"use client";

import { Search } from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
  type KeyboardEvent as ReactKeyboardEvent,
} from "react";

import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { getBootstrap } from "@/lib/api/client";
import { renderInlineCode } from "@/lib/glossary/inline-code";
import { searchContent } from "@/lib/search/client";
import { notifySearchNavigation } from "@/lib/search/navigation";
import {
  searchTypeLabels,
  searchTypeOrder,
  type SearchDifficulty,
  type SearchFilterType,
  type SearchItem,
  type SearchItemType,
  type SearchLanguage,
  type SearchLevel,
  type SearchProfileOption,
  type SearchView,
} from "@/lib/search/types";
import { cn } from "@/lib/utils";

type SearchStatus = "idle" | "loading" | "ready" | "error";

const levelLabels: Record<SearchLevel, string> = {
  junior: "Junior",
  mid: "Mid-level",
  senior: "Senior",
  architect: "Architect",
};

const difficultyLabels: Record<SearchDifficulty, string> = {
  easy: "Easy",
  medium: "Medium",
  hard: "Hard",
};

const languageLabels: Record<SearchLanguage, string> = {
  csharp: "C#",
  python: "Python",
};

const levelOptions: readonly { value: "all" | SearchLevel; label: string }[] = [
  { value: "all", label: "All levels" },
  { value: "junior", label: "Junior" },
  { value: "mid", label: "Mid-level" },
  { value: "senior", label: "Senior" },
  { value: "architect", label: "Architect" },
];

function OptionBadges({ item }: { item: SearchItem }) {
  const badges: string[] = [];
  if (item.profileDisplayName) badges.push(item.profileDisplayName);
  if (item.competencyDisplayName && item.competencyDisplayName !== item.title) {
    badges.push(item.competencyDisplayName);
  }
  if (item.level) badges.push(levelLabels[item.level]);
  if (item.difficulty) badges.push(difficultyLabels[item.difficulty]);
  if (item.language) badges.push(languageLabels[item.language]);
  if (badges.length === 0) return null;

  return (
    <span className="flex flex-wrap gap-1.5">
      {badges.map((badge, index) => (
        <span
          key={`${badge}-${index}`}
          className="rounded-field border border-border bg-popover px-2 py-0.5 text-xs text-text-secondary"
        >
          {badge}
        </span>
      ))}
    </span>
  );
}

export function GlobalSearch({ profiles = [] }: { profiles?: readonly SearchProfileOption[] }) {
  const router = useRouter();
  const [open, setOpen] = useState(false);
  const [query, setQuery] = useState("");
  const [type, setType] = useState<SearchFilterType>("all");
  const [profile, setProfile] = useState("all");
  const [level, setLevel] = useState<"all" | SearchLevel>("all");
  const [status, setStatus] = useState<SearchStatus>("idle");
  const [view, setView] = useState<SearchView | null>(null);
  const [activeIndex, setActiveIndex] = useState(-1);
  const [myProfileKeys, setMyProfileKeys] = useState<readonly string[]>([]);
  const triggerRef = useRef<HTMLButtonElement>(null);
  const inputRef = useRef<HTMLInputElement>(null);
  const setInputNode = useCallback((node: HTMLInputElement | null) => {
    inputRef.current = node;
    if (node) node.focus();
  }, []);
  const openRef = useRef(false);
  const restoreFocusRef = useRef(false);
  const retryFocusRef = useRef(false);
  const epochRef = useRef(0);
  const abortRef = useRef<AbortController | null>(null);
  const debounceRef = useRef<ReturnType<typeof setTimeout> | null>(null);

  const clearPending = useCallback(() => {
    if (debounceRef.current !== null) {
      clearTimeout(debounceRef.current);
      debounceRef.current = null;
    }
    abortRef.current?.abort();
    abortRef.current = null;
  }, []);

  const resetState = useCallback(() => {
    setQuery("");
    setType("all");
    setProfile("all");
    setLevel("all");
    setStatus("idle");
    setView(null);
    setActiveIndex(-1);
  }, []);

  const openPalette = useCallback(() => {
    clearPending();
    epochRef.current += 1;
    openRef.current = true;
    restoreFocusRef.current = false;
    setOpen(true);
    resetState();
  }, [clearPending, resetState]);

  const closePalette = useCallback(
    (restoreFocus: boolean) => {
      if (!openRef.current) return;
      clearPending();
      epochRef.current += 1;
      openRef.current = false;
      restoreFocusRef.current = restoreFocus;
      retryFocusRef.current = false;
      setOpen(false);
      resetState();
    },
    [clearPending, resetState],
  );

  const runSearch = useCallback(
    (
      rawQuery: string,
      filters: { type: SearchFilterType; profile: string; level: "all" | SearchLevel },
    ) => {
      if (debounceRef.current !== null) {
        clearTimeout(debounceRef.current);
        debounceRef.current = null;
      }
      abortRef.current?.abort();
      abortRef.current = null;
      epochRef.current += 1;
      const epoch = epochRef.current;
      const trimmed = rawQuery.trim();
      if (!trimmed || !openRef.current) {
        setView(null);
        setStatus("idle");
        setActiveIndex(-1);
        return;
      }

      const controller = new AbortController();
      abortRef.current = controller;
      setView(null);
      setStatus("loading");
      setActiveIndex(-1);
      searchContent({ q: trimmed, ...filters }, controller.signal)
        .then((result) => {
          if (epochRef.current !== epoch || controller.signal.aborted || !openRef.current) return;
          setView(result);
          setStatus("ready");
          setActiveIndex(result.items.length > 0 ? 0 : -1);
        })
        .catch(() => {
          if (epochRef.current !== epoch || controller.signal.aborted || !openRef.current) return;
          setView(null);
          setStatus("error");
          setActiveIndex(-1);
        });
    },
    [],
  );

  const scheduleTypingSearch = useCallback(
    (
      rawQuery: string,
      filters: { type: SearchFilterType; profile: string; level: "all" | SearchLevel },
    ) => {
      if (debounceRef.current !== null) {
        clearTimeout(debounceRef.current);
        debounceRef.current = null;
      }
      abortRef.current?.abort();
      abortRef.current = null;
      epochRef.current += 1;
      if (!rawQuery.trim()) {
        setView(null);
        setStatus("idle");
        setActiveIndex(-1);
        return;
      }

      setView(null);
      setStatus("loading");
      setActiveIndex(-1);
      debounceRef.current = setTimeout(() => {
        debounceRef.current = null;
        runSearch(rawQuery, filters);
      }, 250);
    },
    [runSearch],
  );

  useEffect(() => {
    const onKeyDown = (event: KeyboardEvent) => {
      if (!(event.metaKey || event.ctrlKey) || event.altKey || event.shiftKey) return;
      if (event.key.toLowerCase() !== "k") return;
      if (event.defaultPrevented || event.repeat) return;
      if (openRef.current) {
        event.preventDefault();
        inputRef.current?.focus();
        return;
      }
      if (document.querySelector('[aria-modal="true"]')) return;
      event.preventDefault();
      openPalette();
    };
    window.addEventListener("keydown", onKeyDown);
    return () => window.removeEventListener("keydown", onKeyDown);
  }, [openPalette]);

  useEffect(() => {
    if (open) {
      inputRef.current?.focus();
      return;
    }
    if (restoreFocusRef.current) {
      restoreFocusRef.current = false;
      triggerRef.current?.focus();
    }
  }, [open]);

  useEffect(() => {
    if (!open) return;
    getBootstrap()
      .then((bootstrap) => setMyProfileKeys(bootstrap.selectedCareerProfileKeys ?? []))
      // Without the learner's Career Profiles the results stand on their own.
      .catch(() => {});
  }, [open]);

  useEffect(() => {
    if (status === "loading" && retryFocusRef.current) {
      retryFocusRef.current = false;
      inputRef.current?.focus();
    }
  }, [status]);

  useEffect(
    () => () => {
      if (debounceRef.current !== null) clearTimeout(debounceRef.current);
      abortRef.current?.abort();
    },
    [],
  );

  const orderedGroups = useMemo(() => {
    if (!view || view.items.length === 0) return [];
    const groupCounts = new Map(view.groups.map((group) => [group.type, group.count]));
    const groups: {
      type: SearchItemType;
      count: number;
      options: { item: SearchItem; index: number }[];
    }[] = [];
    let index = 0;
    // Groups follow the server's ranking: the learner's Career Profile results come first.
    for (const groupType of new Set(view.items.map((item) => item.type))) {
      const matching = view.items.filter((item) => item.type === groupType);
      const options = matching.map((item) => ({ item, index: index++ }));
      groups.push({ type: groupType, count: groupCounts.get(groupType) ?? matching.length, options });
    }
    return groups;
  }, [view]);

  const orderedOptions = useMemo(() => orderedGroups.flatMap((group) => group.options), [orderedGroups]);
  const listboxVisible = status === "ready" && orderedOptions.length > 0;
  // The server ranks the learner's profiles before the limit, so a group with none shown has none.
  const otherProfilesOnly = (options: readonly { item: SearchItem }[]) =>
    profile === "all" &&
    myProfileKeys.length > 0 &&
    options.every(({ item }) => item.profileKey && !myProfileKeys.includes(item.profileKey));
  const noneForMyProfile = orderedGroups.every((group) => otherProfilesOnly(group.options));
  const results = status === "ready" ? view : null;
  const truncated = results !== null && results.totalCount > results.items.length;
  const profileNotice = listboxVisible && noneForMyProfile;
  const noMatch = results !== null && results.items.length === 0;
  // Groups with none of the learner's own carry a visible note inside the listbox, which is not live.
  const otherOnlyTypes =
    listboxVisible && !noneForMyProfile
      ? orderedGroups
          .filter((group) => otherProfilesOnly(group.options))
          .map((group) => searchTypeLabels[group.type])
      : [];
  const statusShown = status === "loading" || noMatch || truncated || profileNotice;
  const activeOptionId =
    listboxVisible && activeIndex >= 0 && activeIndex < orderedOptions.length
      ? `search-option-${activeIndex}`
      : undefined;

  const selectItem = (item: SearchItem) => {
    notifySearchNavigation(item.deepLink);
    closePalette(false);
    router.push(item.deepLink);
  };

  const onQueryChange = (value: string) => {
    setQuery(value);
    scheduleTypingSearch(value, { type, profile, level });
  };

  const applyFilters = (next: {
    type: SearchFilterType;
    profile: string;
    level: "all" | SearchLevel;
  }) => {
    setType(next.type);
    setProfile(next.profile);
    setLevel(next.level);
    runSearch(query, next);
  };

  const retry = () => {
    retryFocusRef.current = true;
    runSearch(query, { type, profile, level });
  };

  const onInputKeyDown = (event: ReactKeyboardEvent<HTMLInputElement>) => {
    if (event.key === "Escape") {
      event.preventDefault();
      closePalette(true);
      return;
    }
    if (!listboxVisible || orderedOptions.length === 0) return;
    if (event.key === "ArrowDown") {
      event.preventDefault();
      setActiveIndex((current) =>
        current < 0 || current >= orderedOptions.length - 1 ? 0 : current + 1,
      );
    } else if (event.key === "ArrowUp") {
      event.preventDefault();
      setActiveIndex((current) => (current <= 0 ? orderedOptions.length - 1 : current - 1));
    } else if (event.key === "Home") {
      event.preventDefault();
      setActiveIndex(0);
    } else if (event.key === "End") {
      event.preventDefault();
      setActiveIndex(orderedOptions.length - 1);
    } else if (event.key === "Enter") {
      const active = orderedOptions[activeIndex];
      if (!active) return;
      event.preventDefault();
      selectItem(active.item);
    }
  };

  return (
    <>
      <Button
        ref={triggerRef}
        type="button"
        variant="ghost"
        size="icon-lg"
        aria-label="Search"
        title="Search (Ctrl/Cmd+K)"
        aria-haspopup="dialog"
        aria-keyshortcuts="Control+K Meta+K"
        onClick={openPalette}
        className="rounded-full border border-border bg-surface/80 text-text-secondary hover:border-border-strong hover:bg-primary-subtle"
      >
        <Search aria-hidden />
      </Button>

      <Dialog
        open={open}
        onOpenChange={(next: boolean) => {
          if (next) openPalette();
          else closePalette(true);
        }}
      >
        <DialogContent
          initialFocus={inputRef}
          finalFocus={false}
          className="grid-rows-[auto_minmax(0,1fr)] gap-0 max-h-[calc(100dvh-2rem)] overflow-hidden p-0 sm:max-w-xl"
        >
          <DialogHeader className="min-h-14 border-b border-border px-4 py-3 pr-14">
            <DialogTitle>Search</DialogTitle>
            <DialogDescription className="sr-only">
              Search Prep Bank questions, drills, coding challenges, competencies, glossary terms,
              study content and reports.
            </DialogDescription>
          </DialogHeader>

          <div className="flex min-h-0 flex-col gap-3 p-4">
            <div className="flex flex-col gap-2">
              <input
                ref={setInputNode}
                type="search"
                role="combobox"
                aria-label="Search content"
                aria-autocomplete="list"
                aria-expanded={listboxVisible}
                aria-controls={listboxVisible ? "search-results" : undefined}
                aria-activedescendant={activeOptionId}
                placeholder="Search Prep Bank, drills, coding, glossary, study and reports"
                maxLength={100}
                autoComplete="off"
                value={query}
                onChange={(event) => onQueryChange(event.target.value)}
                onKeyDown={onInputKeyDown}
                className="field-input min-h-11 w-full pr-10"
              />
              <div className="grid gap-2 sm:grid-cols-3">
                <label
                  htmlFor="search-type"
                  className="flex flex-col gap-1 text-xs font-medium text-text-secondary"
                >
                  Content type
                  <select
                    id="search-type"
                    value={type}
                    onChange={(event) =>
                      applyFilters({
                        type: event.target.value as SearchFilterType,
                        profile,
                        level,
                      })
                    }
                    className="field-input min-h-11"
                  >
                    <option value="all">All types</option>
                    {searchTypeOrder.map((itemType) => (
                      <option key={itemType} value={itemType}>
                        {searchTypeLabels[itemType]}
                      </option>
                    ))}
                  </select>
                </label>
                <label
                  htmlFor="search-profile"
                  className="flex flex-col gap-1 text-xs font-medium text-text-secondary"
                >
                  Career Profile
                  <select
                    id="search-profile"
                    value={profile}
                    onChange={(event) =>
                      applyFilters({ type, profile: event.target.value, level })
                    }
                    className="field-input min-h-11"
                  >
                    <option value="all">All profiles</option>
                    {profiles.map((option) => (
                      <option key={option.key} value={option.key}>
                        {option.displayName}
                      </option>
                    ))}
                  </select>
                </label>
                <label
                  htmlFor="search-level"
                  className="flex flex-col gap-1 text-xs font-medium text-text-secondary"
                >
                  Level
                  <select
                    id="search-level"
                    value={level}
                    onChange={(event) =>
                      applyFilters({
                        type,
                        profile,
                        level: event.target.value as "all" | SearchLevel,
                      })
                    }
                    className="field-input min-h-11"
                  >
                    {levelOptions.map((option) => (
                      <option key={option.value} value={option.value}>
                        {option.label}
                      </option>
                    ))}
                  </select>
                </label>
              </div>
            </div>

            <div className="min-h-0 flex-1 overflow-y-auto">
              {status === "idle" && (
                <p className="text-sm text-text-secondary">
                  Search Prep Bank questions, drills, coding challenges, glossary terms, study content
                  and reports.
                </p>
              )}
              {/* Always mounted, so that screen readers announce what arrives in it. */}
              <div
                role="status"
                className={
                  statusShown ? "mb-3 flex flex-col gap-3" : "sr-only"
                }
              >
                {status === "loading" && <p className="text-sm text-text-secondary">Searching…</p>}
                {noMatch && (
                  <p className="text-sm text-text-secondary">No matching content. Try a different search or filter.</p>
                )}
                {results && !noMatch && (
                  <p className={truncated ? "text-sm text-text-secondary" : "sr-only"}>
                    {truncated
                      ? `Showing ${results.items.length} of ${results.totalCount} results. Refine your search to see more.`
                      : `${results.totalCount} ${results.totalCount === 1 ? "result" : "results"}.`}
                  </p>
                )}
                {profileNotice && (
                  <p id="search-other-profiles" className="text-sm text-text-secondary">
                    Nothing for your Career Profile; showing other profiles.
                  </p>
                )}
                {otherOnlyTypes.length > 0 && (
                  <p className="sr-only">
                    {`Nothing for your Career Profile in ${otherOnlyTypes.join(", ")}; showing other profiles.`}
                  </p>
                )}
              </div>
              {status === "error" && (
                <div role="alert" className="flex flex-col items-start gap-2">
                  <p className="text-sm text-text-secondary">
                    Couldn&apos;t search right now. Try again.
                  </p>
                  <Button type="button" variant="outline" className="min-h-11" onClick={retry}>
                    Retry
                  </Button>
                </div>
              )}
              {status === "ready" && view && view.items.length > 0 && (
                <div className="flex flex-col gap-3">
                  <div
                    id="search-results"
                    role="listbox"
                    aria-label="Search results"
                    aria-describedby={noneForMyProfile ? "search-other-profiles" : undefined}
                    className="flex flex-col gap-3"
                  >
                    {orderedGroups.map((group) => (
                      <div
                        key={group.type}
                        role="group"
                        aria-labelledby={`search-group-${group.type}`}
                        aria-describedby={
                          !noneForMyProfile && otherProfilesOnly(group.options)
                            ? `search-group-${group.type}-others`
                            : undefined
                        }
                        className="flex flex-col gap-1"
                      >
                        <p
                          id={`search-group-${group.type}`}
                          className="px-1 text-xs font-semibold tracking-[0.12em] text-text-muted uppercase"
                        >
                          {`${searchTypeLabels[group.type]} (${group.count})`}
                        </p>
                        {!noneForMyProfile && otherProfilesOnly(group.options) && (
                          <p
                            id={`search-group-${group.type}-others`}
                            className="px-1 text-sm text-text-secondary"
                          >
                            Nothing for your Career Profile here; showing other profiles.
                          </p>
                        )}
                        {group.options.map((option) => (
                          <Link
                            key={option.item.id}
                            href={option.item.deepLink}
                            role="option"
                            id={`search-option-${option.index}`}
                            aria-selected={option.index === activeIndex}
                            tabIndex={-1}
                            onClick={() => {
                              notifySearchNavigation(option.item.deepLink);
                              closePalette(false);
                            }}
                            className={cn(
                              "flex min-h-11 flex-col gap-1 rounded-field border border-border bg-surface px-3 py-2 text-left text-sm outline-none transition-colors focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background",
                              option.index === activeIndex
                                ? "border-primary bg-primary-subtle"
                                : "hover:bg-primary-subtle",
                            )}
                          >
                            <span className="font-medium break-words text-text-primary">
                              {renderInlineCode(option.item.title)}
                            </span>
                            {option.item.snippet && option.item.snippet !== option.item.title && (
                              <span className="text-sm break-words text-text-secondary">
                                {renderInlineCode(option.item.snippet)}
                              </span>
                            )}
                            <OptionBadges item={option.item} />
                          </Link>
                        ))}
                      </div>
                    ))}
                  </div>
                </div>
              )}
            </div>
          </div>
        </DialogContent>
      </Dialog>
    </>
  );
}
