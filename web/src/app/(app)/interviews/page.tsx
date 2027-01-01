import { ArrowRight, Plus } from "lucide-react";
import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import {
  HistoryList,
  type CareerProfileFilterOption,
  type HistoryStatusFilter,
} from "@/components/interviews/history-list";
import { LinkButton } from "@/components/ui/button";
import { PageHeader } from "@/components/ui/page-header";
import { aiAccessBlockers } from "@/lib/ai/key-state";
import type { Bootstrap } from "@/lib/api/client";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import { loadCompletedReports } from "@/lib/interviews/reports";
import {
  openInterviewStatuses,
  type InterviewDetail,
  type InterviewHistoryItem,
} from "@/lib/interviews/types";

function matchesStatus(item: InterviewHistoryItem, status: HistoryStatusFilter): boolean {
  if (status === "all") return true;
  if (status === "open") return ["ready", "active", "paused", "interrupted"].includes(item.status);
  if (status === "abandoned") return item.status === "abandoned";
  if (status === "expired") return item.status === "expired";
  if (item.status !== "ended") return false;
  if (status === "ready") return item.reportStatus === "completed";
  if (status === "generating") return item.reportStatus === "pending";

  return item.reportStatus === "failed";
}

const statusValues: HistoryStatusFilter[] = [
  "open",
  "ready",
  "generating",
  "failed",
  "abandoned",
  "expired",
];

function toStatusFilter(value: string | string[] | undefined): HistoryStatusFilter {
  return typeof value === "string" && statusValues.includes(value as HistoryStatusFilter)
    ? (value as HistoryStatusFilter)
    : "all";
}

export default async function InterviewsPage({
  searchParams,
}: {
  searchParams: Promise<{
    status?: string | string[];
    careerProfileKey?: string | string[];
    q?: string | string[];
    sort?: string | string[];
  }>;
}) {
  const path = (await headers()).get("x-pathname") ?? "/interviews";
  const params = await searchParams;
  const status = toStatusFilter(params?.status);
  const careerProfileKey =
    typeof params?.careerProfileKey === "string" && params.careerProfileKey !== ""
      ? params.careerProfileKey
      : null;
  const search = typeof params?.q === "string" ? params.q : "";
  const sort =
    params?.sort === "oldest" || params?.sort === "score" ? params.sort : "newest";

  // Without it the button stays "Start interview".
  const bootstrapPromise = serverApiJson<Bootstrap>("/api/v1/bootstrap").catch(() => null);

  let all: InterviewHistoryItem[];
  let rows: InterviewHistoryItem[];
  try {
    // The options come from the unfiltered set so a filter never hides a profile (R6).
    all = await serverApiJson<InterviewHistoryItem[]>("/api/v1/interviews");
    const effectiveKey =
      careerProfileKey !== null &&
      all.some((item) => item.careerProfileKey === careerProfileKey)
        ? careerProfileKey
        : null;
    rows = all.filter(
      (item) =>
        matchesStatus(item, status) &&
        (effectiveKey === null || item.careerProfileKey === effectiveKey),
    );
  } catch (error) {
    // Pages and layouts render concurrently, so this page needs the same two guards.
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;

    throw error;
  }

  const bootstrap = await bootstrapPromise;
  const needsKey =
    bootstrap?.aiAccess !== undefined &&
    aiAccessBlockers(bootstrap.aiAccess, bootstrap.aiConsentState).needsKey;
  const aiBlocked = bootstrap?.aiAccess?.aiAvailable === false;
  const openInterview = all.find((item) => openInterviewStatuses.includes(item.status));

  // Newest-first, so the first name seen per key is the newest snapshotted one.
  const profiles: CareerProfileFilterOption[] = [
    ...new Map(
      all.map((item) => [
        item.careerProfileKey,
        { key: item.careerProfileKey, displayName: item.careerProfileDisplayName },
      ]),
    ).values(),
  ];

  const reports = await loadCompletedReports(all, 20);
  const scores = Object.fromEntries(
    reports.flatMap((report) =>
      typeof report.report?.overall === "number"
        ? [[report.interviewId, report.report.overall] as const]
        : [],
    ),
  );
  const detailRows = await Promise.all(
    all
      .slice(0, 20)
      .map((item) =>
        serverApiJson<InterviewDetail>(`/api/v1/interviews/${item.id}`).catch(() => null),
      ),
  );
  const rubrics = Object.fromEntries(
    detailRows.flatMap((detail) => (detail ? [[detail.id, detail.rubricVersion] as const] : [])),
  );
  const titles = Object.fromEntries(
    detailRows.flatMap((detail) =>
      detail?.targetRoleTitle ? [[detail.id, detail.targetRoleTitle] as const] : [],
    ),
  );
  const counts = {
    all: all.length,
    open: all.filter((item) => matchesStatus(item, "open")).length,
    ready: all.filter((item) => matchesStatus(item, "ready")).length,
    generating: all.filter((item) => matchesStatus(item, "generating")).length,
    failed: all.filter((item) => matchesStatus(item, "failed")).length,
    abandoned: all.filter((item) => matchesStatus(item, "abandoned")).length,
    expired: all.filter((item) => matchesStatus(item, "expired")).length,
  };

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Interview History"
        description="Every completed, interrupted and abandoned session. Open any row to read the transcript and report."
        actions={
          aiBlocked && !openInterview ? (
            <LinkButton
              href={needsKey ? "/settings#gemini-key" : "/settings#privacy"}
              variant="outline"
            >
              {needsKey ? "Add Gemini API key" : "Review AI consent"}
            </LinkButton>
          ) : (
            <LinkButton
              href={openInterview ? `/interviews/${openInterview.id}` : "/interviews/new"}
            >
              {openInterview ? (
                <ArrowRight aria-hidden className="size-4" />
              ) : (
                <Plus aria-hidden className="size-4" />
              )}
              {openInterview ? "Resume interview" : "Start interview"}
            </LinkButton>
          )
        }
      />

      <HistoryList
        items={rows}
        profiles={profiles}
        status={status}
        careerProfileKey={careerProfileKey}
        scores={scores}
        rubrics={rubrics}
        titles={titles}
        counts={counts}
        initialSearch={search}
        initialSort={sort}
      />
    </div>
  );
}

