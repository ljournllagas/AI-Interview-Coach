import { headers } from "next/headers";
import Link from "next/link";
import { notFound, redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { AttemptForm } from "@/components/knowledge-check/attempt-form";
import { AttemptResult } from "@/components/knowledge-check/attempt-result";
import { PageHeader } from "@/components/ui/page-header";
import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { KnowledgeCheckAttemptView } from "@/lib/knowledge-check/types";

export const metadata = { title: "Knowledge Check - AI Interview Coach" };

export default async function AttemptPage({ params }: { params: Promise<{ id: string }> }) {
  const path = (await headers()).get("x-pathname") ?? "/certificates";
  const { id } = await params;
  let attempt: KnowledgeCheckAttemptView;

  try {
    attempt = await serverApiJson<KnowledgeCheckAttemptView>(
      `/api/v1/knowledge-check-attempts/${encodeURIComponent(id)}`,
    );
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
    <div className="flex w-full max-w-3xl flex-col gap-6">
      <PageHeader title={`${attempt.profileName} Knowledge Check`} />
      <Link
        href={`/certificates?profile=${encodeURIComponent(attempt.careerProfileKey)}`}
        className="inline-flex min-h-11 items-center self-start text-sm font-medium text-primary hover:underline"
      >
        Back to Certificates
      </Link>
      {attempt.result ? (
        <AttemptResult attempt={attempt} />
      ) : attempt.offered ? (
        <AttemptForm key={attempt.id} attempt={attempt} />
      ) : (
        <p className="text-text-secondary">
          The Knowledge Check is not available right now. Answers that were saved stay.
        </p>
      )}
    </div>
  );
}
