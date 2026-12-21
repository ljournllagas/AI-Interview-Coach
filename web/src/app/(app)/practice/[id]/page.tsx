import { headers } from "next/headers";
import { notFound, redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { PracticeDrillRoom } from "@/components/practice/practice-drill-room";
import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { CareerProfileRubricStudy } from "@/lib/career-profiles/types";
import type { PracticeDrillView } from "@/lib/practice/types";

export default async function PracticeDrillPage({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  const { id } = await params;
  const path = (await headers()).get("x-pathname") ?? `/practice/${id}`;
  let drill: PracticeDrillView;
  let rubric: CareerProfileRubricStudy | null = null;

  try {
    drill = await serverApiJson<PracticeDrillView>(`/api/v1/practice-drills/${id}`);
    rubric = await serverApiJson<CareerProfileRubricStudy>(
      `/api/v1/career-profiles/${encodeURIComponent(drill.careerProfileKey)}/rubric?version=${drill.profileVersionNumber}`,
    ).catch(() => null);
  } catch (error) {
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;
    if (error instanceof ApiError && error.status === 404) notFound();

    throw error;
  }

  return <PracticeDrillRoom key={drill.id} initialDrill={drill} rubric={rubric} />;
}
