"use client";

import { Check, ChevronRight, Search, SearchX, Sparkles } from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useMemo, useState } from "react";

import { Button } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import { StatusPill } from "@/components/ui/status-pill";
import { formatManilaDate } from "@/lib/dates";
import { scoreBand } from "@/lib/interviews/score-band";
import { sessionStatus } from "@/lib/interviews/status";
import { openInterviewStatuses, type InterviewHistoryItem } from "@/lib/interviews/types";
import { cn } from "@/lib/utils";

export type HistoryStatusFilter =
  | "all"
  | "open"
  | "ready"
  | "generating"
  | "failed"
  | "abandoned"
  | "expired";

export type CareerProfileFilterOption = { key: string; displayName: string };

const statusFilters: { value: HistoryStatusFilter; label: string }[] = [
  { value: "all", label: "All" },
  { value: "open", label: "Open" },
  { value: "ready", label: "Report ready" },
  { value: "generating", label: "Report generating" },
  { value: "failed", label: "Report failed" },
  { value: "abandoned", label: "Abandoned" },
  { value: "expired", label: "Expired" },
];

export function matchesStatus(interview: InterviewHistoryItem, status: HistoryStatusFilter): boolean {
  if (status === "all") return true;
  if (status === "open") return openInterviewStatuses.includes(interview.status);
  if (status === "abandoned") return interview.status === "abandoned";
  if (status === "expired") return interview.status === "expired";
  if (interview.status !== "ended") return false;
  if (status === "ready") return interview.reportStatus === "completed";
  if (status === "generating") return interview.reportStatus === "pending";

  return interview.reportStatus === "failed";
}

const levelLabels: Record<string, string> = {
  junior: "Junior",
  mid: "Mid-level",
  senior: "Senior",
  architect: "Architect",
  ai_assessed: "AI-assessed",
};

const modeLabels: Record<string, string> = { interview: "Interview", learning: "Learning" };

type HistorySort = "newest" | "oldest" | "score";

function historyHref(
  status: HistoryStatusFilter,
  careerProfileKey: string | null,
  search: string,
  sort: HistorySort,
): string {
  const query = new URLSearchParams();
  if (status !== "all") query.set("status", status);
  if (careerProfileKey !== null) query.set("careerProfileKey", careerProfileKey);
  if (search.trim() !== "") query.set("q", search.trim());
  if (sort !== "newest") query.set("sort", sort);

  const value = query.toString();
  return value === "" ? "/interviews" : `/interviews?${value}`;
}

function FilterLink({
  href,
  current,
  count,
  children,
}: {
  href: string;
  current: boolean;
  count?: number;
  children: string;
}) {
  if (count === 0 && !current) {
    return (
      <span
        aria-disabled="true"
        className="inline-flex min-h-11 shrink-0 cursor-not-allowed items-center gap-1.5 rounded-full border border-border bg-surface px-3.5 text-sm whitespace-nowrap text-text-muted opacity-60"
      >
        {children}
        <span aria-hidden className="text-xs tabular-nums">
          0
        </span>
      </span>
    );
  }

  return (
    <Link
      href={href}
      aria-current={current ? "page" : undefined}
      className={cn(
        "inline-flex min-h-11 shrink-0 items-center gap-1.5 rounded-full border px-3.5 text-sm whitespace-nowrap transition-colors",
        current
          ? "border-primary bg-primary-subtle font-medium text-primary"
          : "border-border bg-surface text-text-secondary hover:border-border-strong hover:text-text-primary",
      )}
    >
      {current && <Check aria-hidden className="size-3.5" />}
      {children}
      {count !== undefined && (
        <span className="text-xs text-text-muted tabular-nums">
          {count}
        </span>
      )}
    </Link>
  );
}

/** R7: every Interview newest-first with the status and Career Profile filters. */
export function HistoryList({
  items,
  profiles,
  status,
  careerProfileKey,
  scores = {},
  rubrics = {},
  titles = {},
  counts,
  initialSearch = "",
  initialSort = "newest",
}: {
  items: InterviewHistoryItem[];
  profiles: CareerProfileFilterOption[];
  status: HistoryStatusFilter;
  careerProfileKey: string | null;
  scores?: Record<string, number>;
  rubrics?: Record<string, string>;
  titles?: Record<string, string>;
  counts?: Record<HistoryStatusFilter, number>;
  initialSearch?: string;
  initialSort?: HistorySort;
}) {
  const router = useRouter();
  const [search, setSearch] = useState(initialSearch);
  const [sort, setSort] = useState<HistorySort>(initialSort);

  const visible = useMemo(() => {
    const query = search.trim().toLowerCase().replace(/[^a-z0-9]/g, "");
    const filtered = items.filter((item) => {
      if (query === "") return true;

      // Match what the row actually shows, so typing "dotnet" finds ".NET" rows.
      const text = [
        titles[item.id] ?? item.careerProfileDisplayName,
        item.careerProfileDisplayName,
        levelLabels[item.targetLevel] ?? item.targetLevel,
        modeLabels[item.mode] ?? item.mode,
        sessionStatus(item).label,
        scores[item.id]?.toFixed(1) ?? "",
        formatManilaDate(item.closedAt ?? item.createdAt),
        item.jobDescriptionName
          ? `${item.jobDescriptionName} version ${item.jobDescriptionVersionNumber ?? ""}`
          : "",
        item.resumeName ? `${item.resumeName} version ${item.resumeVersionNumber ?? ""}` : "",
        item.resumeExpiresAt ? formatManilaDate(item.resumeExpiresAt) : "",
      ].join(" ");
      const row =
        text.toLowerCase().replace(/[^a-z0-9]/g, "") +
        (text.toLowerCase().includes(".net") ? "dotnet" : "");

      return row.includes(query);
    });

    return [...filtered].sort((a, b) => {
      if (sort === "score") return (scores[b.id] ?? -1) - (scores[a.id] ?? -1);
      const aDate = Date.parse(a.closedAt ?? a.createdAt);
      const bDate = Date.parse(b.closedAt ?? b.createdAt);

      return sort === "oldest" ? aDate - bDate : bDate - aDate;
    });
  }, [items, search, sort, scores, titles]);

  const hasAnyInterviews = (counts?.all ?? items.length) > 0;
  const showToolbar =
    hasAnyInterviews || status !== "all" || careerProfileKey !== null || search.trim() !== "";

  return (
    <div className="flex flex-col gap-4">
      {showToolbar && (
      <div className="flex flex-col gap-3">
        <div className="xl:hidden">
          <label htmlFor="history-status" className="sr-only">
            Status filter
          </label>
          <select
            id="history-status"
            className="field-input"
            value={status}
            onChange={(event) => {
              router.push(
                historyHref(event.target.value as HistoryStatusFilter, careerProfileKey, search, sort),
              );
            }}
          >
            {statusFilters.map((filter) => (
              <option key={filter.value} value={filter.value}>
                {filter.label}
                {counts?.[filter.value] !== undefined ? ` (${counts[filter.value]})` : ""}
              </option>
            ))}
          </select>
        </div>
        <nav
          aria-label="Interview filters"
          className="hidden flex-wrap items-center gap-2 pb-1 text-sm xl:flex"
        >
          {statusFilters.map((filter) => (
            <FilterLink
              key={filter.value}
              href={historyHref(filter.value, careerProfileKey, search, sort)}
              current={filter.value === status}
              count={counts?.[filter.value]}
            >
              {filter.label}
            </FilterLink>
          ))}
        </nav>

        {profiles.length > 0 && (
          <nav
            aria-label="Career Profile filters"
            className="flex flex-wrap items-center gap-2 pb-1 text-sm sm:flex-nowrap sm:overflow-x-auto sm:[mask-image:linear-gradient(to_right,black_92%,transparent)] sm:[scrollbar-width:none]"
          >
            <span className="hidden text-xs font-medium text-text-muted sm:inline">Career Profile</span>
            <span className="text-xs font-medium text-text-muted sm:hidden">Profile</span>
            {profiles.map((profile) => (
              <FilterLink
                key={profile.key}
                href={historyHref(status, profile.key === careerProfileKey ? null : profile.key, search, sort)}
                current={profile.key === careerProfileKey}
              >
                {profile.displayName}
              </FilterLink>
            ))}
          </nav>
        )}

        <div className="flex flex-col gap-2 sm:flex-row sm:items-center">
          <label className="relative flex max-w-sm flex-1 items-center">
            <Search aria-hidden className="pointer-events-none absolute left-3 size-4 text-text-muted" />
            <span className="sr-only">Search interviews</span>
            <input
              type="search"
              value={search}
              onChange={(event) => setSearch(event.target.value)}
              placeholder="Search interviews"
              className="field-input pl-9"
            />
          </label>
          <p role="status" className="sr-only">
            {search.trim() === ""
              ? ""
              : `${visible.length} ${visible.length === 1 ? "interview matches" : "interviews match"} your search.`}
          </p>

          <label className="flex items-center gap-2 text-sm text-text-secondary">
            <span className="hidden whitespace-nowrap sm:inline">Sort</span>
            <select
              aria-label="Sort interviews"
              value={sort}
              onChange={(event) => setSort(event.target.value as typeof sort)}
              className="field-input w-auto"
            >
              <option value="newest">Newest first</option>
              <option value="oldest">Oldest first</option>
              <option value="score">Highest score</option>
            </select>
          </label>
        </div>
      </div>
      )}

      {visible.length > 0 && (status !== "all" || careerProfileKey !== null || search.trim() !== "") && (
        <div className="flex flex-wrap items-center gap-2 text-sm text-text-secondary">
          <span>Filtered by</span>
          {status !== "all" && (
            <StatusPill tone="primary">
              {statusFilters.find((filter) => filter.value === status)?.label ?? status}
            </StatusPill>
          )}
          {careerProfileKey !== null && (
            <StatusPill tone="primary">
              {profiles.find((profile) => profile.key === careerProfileKey)?.displayName ??
                careerProfileKey}
            </StatusPill>
          )}
          {search.trim() !== "" && <StatusPill tone="primary">{search.trim()}</StatusPill>}
          <button
            type="button"
            className="tap-link inline-flex min-h-11 items-center text-sm font-medium text-primary hover:underline"
            onClick={() => {
              setSearch("");
              router.push("/interviews");
            }}
          >
            Clear filters
          </button>
        </div>
      )}

      {visible.length === 0 ? (
        <EmptyState
          icon={search.trim() !== "" ? SearchX : Sparkles}
          title={
            search.trim() !== ""
              ? "No matching interviews"
              : items.length === 0 && status === "all" && careerProfileKey === null
                ? "No interviews yet"
                : "No interviews in this view"
          }
          description={
            search.trim() !== ""
              ? `No interviews match “${search.trim()}”.`
              : items.length === 0 && status === "all" && careerProfileKey === null
                ? "Start an interview and it will appear here with its transcript and report."
                : status === "all"
                  ? "No interviews in this profile."
                  : `No ${(
                      statusFilters.find((filter) => filter.value === status)?.label ?? "matching"
                    ).toLowerCase()} interviews.`
          }
          action={
            search.trim() !== "" || status !== "all" || careerProfileKey !== null ? (
              <Button
                variant="outline"
                onClick={() => {
                  setSearch("");
                  router.push("/interviews");
                }}
              >
                Clear filters
              </Button>
            ) : undefined
          }
        />
      ) : (
        <>
          <div className="hidden items-center gap-x-4 px-4 text-xs font-medium tracking-wide text-text-muted uppercase xl:grid xl:grid-cols-[minmax(0,1fr)_auto_11rem_8rem_2rem]">
            <span>Interview</span>
            <span className="text-right">Score</span>
            <span>Status</span>
            <span>Date</span>
            <span />
          </div>
          <ul aria-label="Interview history" className="flex flex-col border-y border-border">
          {visible.map((item) => {
            const score = scores[item.id];
            const display = sessionStatus(item);

            return (
              <li key={item.id}>
                <Link
                  href={`/interviews/${item.id}?from=${encodeURIComponent(historyHref(status, careerProfileKey, search, sort))}`}
                  className="group grid grid-cols-[1fr_auto] items-center gap-x-4 gap-y-2 border-t border-border px-4 py-3 transition-colors outline-none first:border-t-0 hover:bg-primary-subtle hover:shadow-[inset_3px_0_0_var(--color-primary)] focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-inset xl:grid-cols-[minmax(0,1fr)_auto_11rem_8rem_2rem]"
                >
                  <span className="flex min-w-0 flex-col">
                    <span className="line-clamp-2 font-medium text-text-primary">
                      {titles[item.id] ??
                        `${levelLabels[item.targetLevel] ?? item.targetLevel} interview · ${formatManilaDate(item.closedAt ?? item.createdAt)}`}
                    </span>
                    <span className="line-clamp-2 text-xs text-text-secondary">
                      {item.careerProfileDisplayName}
                      {item.format === "design_round" && " · Design round"} ·{" "}
                      {levelLabels[item.targetLevel] ?? item.targetLevel} ·{" "}
                      {modeLabels[item.mode] ?? item.mode} · {item.durationLimitMinutes} min
                      {rubrics[item.id] && (
                        <span className="hidden sm:inline" title={`Rubric ${rubrics[item.id]}`}> · rubric {rubrics[item.id]}</span>
                      )}
                    </span>
                    {(item.jobDescriptionName || item.resumeName) && (
                      <span className="line-clamp-2 text-xs text-text-muted">
                        {[
                          item.jobDescriptionName &&
                            `Job description: ${item.jobDescriptionName} · version ${item.jobDescriptionVersionNumber ?? 1}`,
                          item.resumeName &&
                            `Resume: ${item.resumeName} · version ${item.resumeVersionNumber ?? 1}`,
                        ]
                          .filter(Boolean)
                          .join(" · ")}
                      </span>
                    )}
                    {openInterviewStatuses.includes(item.status) && (
                      <span className="text-xs font-medium text-primary">
                        {item.resumeExpiresAt
                          ? `Resume available until ${formatManilaDate(item.resumeExpiresAt)}`
                          : "Resume available"}
                      </span>
                    )}
                    {item.status === "expired" && (
                      <span className="text-xs font-medium text-text-muted">
                        Resume window ended
                      </span>
                    )}
                  </span>

                  <span className="hidden text-right xl:block">
                    <span className="block text-base font-semibold text-text-primary tabular-nums">
                      {score === undefined ? "—" : score.toFixed(1)}
                    </span>
                    {score !== undefined && (
                      <span className="block text-xs leading-tight font-normal whitespace-nowrap text-text-muted">
                        {scoreBand(score).label}
                      </span>
                    )}
                  </span>

                  <span className="hidden xl:block">
                    <StatusPill tone={display.tone}>{display.label}</StatusPill>
                  </span>

                  <time
                    dateTime={item.closedAt ?? item.createdAt}
                    className="hidden text-xs text-text-muted xl:block"
                  >
                    {formatManilaDate(item.closedAt ?? item.createdAt)}
                  </time>

                  <span className="hidden text-text-muted xl:block" aria-hidden>
                    <ChevronRight className="size-4 transition-colors group-hover:text-primary" />
                  </span>

                  <span className="col-span-2 flex flex-col gap-1 xl:hidden">
                    <time dateTime={item.closedAt ?? item.createdAt} className="text-xs text-text-muted">
                      {formatManilaDate(item.closedAt ?? item.createdAt)}
                    </time>
                    <span className="flex flex-wrap items-center gap-x-2 gap-y-1">
                      {score !== undefined && (
                        <span className="flex items-baseline gap-1">
                          <span className="text-xs font-medium text-text-secondary tabular-nums">
                            {score.toFixed(1)}
                          </span>
                          <span className="text-xs whitespace-nowrap text-text-muted">
                            {scoreBand(score).label}
                          </span>
                        </span>
                      )}
                      <StatusPill tone={display.tone}>{display.label}</StatusPill>
                      <ChevronRight aria-hidden className="ml-auto hidden size-4 text-text-muted sm:block" />
                    </span>
                  </span>
                </Link>
              </li>
            );
          })}
          </ul>
        </>
      )}
    </div>
  );
}


