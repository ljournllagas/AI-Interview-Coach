import { headers } from "next/headers";
import { notFound, redirect } from "next/navigation";

import { ResumeDetail } from "@/components/documents/resume-detail";
import { ConnectingShell } from "@/components/connecting-shell";
import type { Bootstrap } from "@/lib/api/client";
import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { CatalogueSkill, ResumeDetail as Detail } from "@/lib/documents/types";

export default async function ResumePage({ params }: { params: Promise<{ id: string }> }) {
  const path = (await headers()).get("x-pathname") ?? "/resumes";
  const { id } = await params;
  let resume: Detail;
  let catalogue: CatalogueSkill[];
  let bootstrap: Bootstrap;

  try {
    [resume, catalogue, bootstrap] = await Promise.all([
      serverApiJson<Detail>(`/api/v1/resumes/${id}`),
      serverApiJson<CatalogueSkill[]>("/api/v1/skills").catch(() => []),
      serverApiJson<Bootstrap>("/api/v1/bootstrap"),
    ]);
  } catch (error) {
    // Pages and layouts render concurrently, so this page needs the same two guards.
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;
    if (error instanceof ApiError && error.status === 404) notFound();

    throw error;
  }

  return (
    <ResumeDetail
      initial={resume}
      catalogue={catalogue}
      aiConsentState={bootstrap.aiConsentState}
    />
  );
}
