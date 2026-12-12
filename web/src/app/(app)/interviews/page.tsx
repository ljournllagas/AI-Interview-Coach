import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import {
  HistoryList,
  toStatusFilter,
  type CareerProfileFilterOption,
} from "@/components/interviews/history-list";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { InterviewHistoryItem } from "@/lib/interviews/types";

export default async function InterviewsPage({
  searchParams,
}: {
  searchParams: Promise<{ status?: string | string[]; careerProfileKey?: string | string[] }>;
}) {
  const path = (await headers()).get("x-pathname") ?? "/interviews";
  const params = await searchParams;
  const status = toStatusFilter(params?.status);
  const careerProfileKey =
    typeof params?.careerProfileKey === "string" && params.careerProfileKey !== ""
      ? params.careerProfileKey
      : null;

  const query = new URLSearchParams();
  if (status !== "all") query.set("status", status);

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
    if (effectiveKey !== null) query.set("careerProfileKey", effectiveKey);
    const filteredPath =
      query.size === 0 ? "/api/v1/interviews" : `/api/v1/interviews?${query.toString()}`;
    rows = filteredPath === "/api/v1/interviews" ? all : await serverApiJson<InterviewHistoryItem[]>(filteredPath);
  } catch (error) {
    // Pages and layouts render concurrently, so this page needs the same two guards.
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;

    throw error;
  }

  // Newest-first, so the first name seen per key is the newest snapshotted one.
  const profiles: CareerProfileFilterOption[] = [
    ...new Map(
      all.map((item) => [
        item.careerProfileKey,
        { key: item.careerProfileKey, displayName: item.careerProfileDisplayName },
      ]),
    ).values(),
  ];

  return (
    <div className="flex flex-col gap-6">
      <h1 className="font-heading text-2xl font-semibold text-text-primary">Interviews</h1>
      <HistoryList
        items={rows}
        profiles={profiles}
        status={status}
        careerProfileKey={careerProfileKey}
      />
    </div>
  );
}
