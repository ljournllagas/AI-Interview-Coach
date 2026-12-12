import Link from "next/link";

import { formatManilaDate } from "@/lib/dates";
import type { InterviewHistoryItem } from "@/lib/interviews/types";
import { cn } from "@/lib/utils";

export type HistoryStatusFilter = "all" | "ended" | "abandoned" | "expired";

export type CareerProfileFilterOption = { key: string; displayName: string };

const statusFilters: { value: HistoryStatusFilter; label: string }[] = [
  { value: "all", label: "All" },
  { value: "ended", label: "Ended" },
  { value: "abandoned", label: "Abandoned" },
  { value: "expired", label: "Expired" },
];

const levelLabels: Record<string, string> = {
  junior: "Junior",
  mid: "Mid-level",
  senior: "Senior",
  architect: "Architect",
  ai_assessed: "AI-assessed",
};

const modeLabels: Record<string, string> = { interview: "Interview", learning: "Learning" };

const statusLabels: Record<string, string> = {
  ready: "Ready",
  active: "Active",
  paused: "Paused",
  interrupted: "Interrupted",
  ended: "Ended",
  abandoned: "Abandoned",
  expired: "Expired",
};

const reportStatusLabels: Record<string, string> = {
  pending: "Pending",
  completed: "Completed",
  failed: "Failed",
};

export function toStatusFilter(value: string | string[] | undefined): HistoryStatusFilter {
  return value === "ended" || value === "abandoned" || value === "expired" ? value : "all";
}

function historyHref(status: HistoryStatusFilter, careerProfileKey: string | null): string {
  const query = new URLSearchParams();
  if (status !== "all") query.set("status", status);
  if (careerProfileKey !== null) query.set("careerProfileKey", careerProfileKey);

  const search = query.toString();
  return search === "" ? "/interviews" : `/interviews?${search}`;
}

/** R7: every Interview newest-first with the status and Career Profile filters. */
export function HistoryList({
  items,
  profiles,
  status,
  careerProfileKey,
}: {
  items: InterviewHistoryItem[];
  profiles: CareerProfileFilterOption[];
  status: HistoryStatusFilter;
  careerProfileKey: string | null;
}) {
  return (
    <div className="flex flex-col gap-4">
      <nav aria-label="Interview filters" className="flex flex-wrap items-center gap-2 text-sm">
        {statusFilters.map((filter) => (
          <Link
            key={filter.value}
            href={historyHref(filter.value, careerProfileKey)}
            aria-current={filter.value === status ? "page" : undefined}
            className={cn(
              "rounded-control border border-border px-2 py-1",
              filter.value === status
                ? "bg-primary-subtle text-text-primary"
                : "text-text-secondary hover:bg-primary-subtle hover:text-text-primary",
            )}
          >
            {filter.label}
          </Link>
        ))}

        {profiles.map((profile) => (
          <Link
            key={profile.key}
            href={historyHref(status, profile.key === careerProfileKey ? null : profile.key)}
            aria-current={profile.key === careerProfileKey ? "page" : undefined}
            className={cn(
              "rounded-control border border-border px-2 py-1",
              profile.key === careerProfileKey
                ? "bg-primary-subtle text-text-primary"
                : "text-text-secondary hover:bg-primary-subtle hover:text-text-primary",
            )}
          >
            {profile.displayName}
          </Link>
        ))}
      </nav>

      {items.length === 0 ? (
        <p className="text-text-secondary">No interviews match this filter.</p>
      ) : (
        <ul aria-label="Interview history" className="flex flex-col gap-2">
          {items.map((item) => (
            <li key={item.id}>
              <Link
                href={`/interviews/${item.id}`}
                className="flex flex-wrap items-center justify-between gap-3 rounded-card border border-border p-4 hover:bg-primary-subtle"
              >
                <span className="flex flex-col">
                  <span className="text-text-primary">{item.careerProfileDisplayName}</span>
                  <span className="text-sm text-text-secondary">
                    {levelLabels[item.targetLevel] ?? item.targetLevel} ·{" "}
                    {modeLabels[item.mode] ?? item.mode}
                  </span>
                </span>
                <span className="flex items-center gap-3 text-sm text-text-secondary">
                  <span>{statusLabels[item.status] ?? item.status}</span>
                  <span>Report: {item.reportStatus === null ? "—" : reportStatusLabels[item.reportStatus] ?? item.reportStatus}</span>
                  <time dateTime={item.closedAt ?? item.createdAt}>
                    {formatManilaDate(item.closedAt ?? item.createdAt)}
                  </time>
                </span>
              </Link>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
