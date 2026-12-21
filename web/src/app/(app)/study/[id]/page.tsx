import { headers } from "next/headers";
import { notFound, redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { StudyWorkspace, type StudyWorkspaceFocus } from "@/components/study/study-workspace";
import { PageHeader } from "@/components/ui/page-header";
import type { Bootstrap } from "@/lib/api/client";
import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { StudyWorkspaceView } from "@/lib/study/types";

function firstFocusValue(value?: string | string[]): string | undefined {
  const raw = Array.isArray(value) ? value[0] : value;
  const trimmed = raw?.trim();
  return trimmed ? trimmed : undefined;
}

export default async function StudyWorkspacePage({
  params,
  searchParams,
}: {
  params: Promise<{ id: string }>;
  searchParams?: Promise<{
    resource?: string | string[];
    record?: string | string[];
    reference?: string | string[];
  }>;
}) {
  const path = (await headers()).get("x-pathname") ?? "/study";
  const { id } = await params;
  const search = (await searchParams) ?? {};
  const initialFocus: StudyWorkspaceFocus = {};
  const resourceId = firstFocusValue(search.resource);
  const referenceId = firstFocusValue(search.reference);
  const recordId = firstFocusValue(search.record);
  if (resourceId) initialFocus.resourceId = resourceId;
  if (referenceId) initialFocus.referenceId = referenceId;
  if (recordId) initialFocus.recordId = recordId;
  let workspace: StudyWorkspaceView;
  let bootstrap: Bootstrap;

  try {
    [workspace, bootstrap] = await Promise.all([
      serverApiJson<StudyWorkspaceView>(
        `/api/v1/study-workspaces/${encodeURIComponent(id)}`,
      ),
      serverApiJson<Bootstrap>("/api/v1/bootstrap"),
    ]);
  } catch (error) {
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;
    if (error instanceof ApiError && error.status === 404) notFound();

    throw error;
  }

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title={workspace.topic}
        description="Your lessons, sources and notes stay in one workspace."
      />
      <StudyWorkspace
        initial={workspace}
        aiConsentState={bootstrap.aiConsentState}
        budgetExhausted={bootstrap.budget.remainingPhp <= 0}
        initialFocus={initialFocus}
      />
    </div>
  );
}
