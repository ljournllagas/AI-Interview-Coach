import { headers } from "next/headers";
import { notFound, redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { PracticeDrillRoom } from "@/components/practice/practice-drill-room";
import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { PracticeDrillView } from "@/lib/practice/types";

export default async function PracticeDrillPage({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  const { id } = await params;
  const path = (await headers()).get("x-pathname") ?? `/practice/${id}`;
  let drill: PracticeDrillView;

  try {
    drill = await serverApiJson<PracticeDrillView>(`/api/v1/practice-drills/${id}`);
  } catch (error) {
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;
    if (error instanceof ApiError && error.status === 404) notFound();

    throw error;
  }

  return <PracticeDrillRoom key={drill.id} initialDrill={drill} />;
}
