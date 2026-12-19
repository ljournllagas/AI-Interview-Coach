import { headers } from "next/headers";
import { notFound, redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { StudyWorkspace } from "@/components/study/study-workspace";
import { PageHeader } from "@/components/ui/page-header";
import type { Bootstrap } from "@/lib/api/client";
import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { StudyWorkspaceView } from "@/lib/study/types";

export default async function StudyWorkspacePage({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  const path = (await headers()).get("x-pathname") ?? "/study";
  const { id } = await params;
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
        description="Mission, resources, lessons, reference, learning records and notes stay in one place."
      />
      <StudyWorkspace
        initial={workspace}
        aiConsentState={bootstrap.aiConsentState}
        budgetExhausted={bootstrap.budget.remainingPhp <= 0}
      />
    </div>
  );
}
