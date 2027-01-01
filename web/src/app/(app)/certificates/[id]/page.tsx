import { headers } from "next/headers";
import { notFound, redirect } from "next/navigation";

import { CertificateActions } from "@/components/certificates/certificate-actions";
import { CertificateSheet } from "@/components/certificates/certificate-sheet";
import { HowEarned } from "@/components/certificates/how-earned";
import { ConnectingShell } from "@/components/connecting-shell";
import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { CertificateView } from "@/lib/certificates/types";

export const metadata = { title: "Certificate of practice - AI Interview Coach" };

export default async function CertificatePage({ params }: { params: Promise<{ id: string }> }) {
  const path = (await headers()).get("x-pathname") ?? "/progress";
  const { id } = await params;
  let certificate: CertificateView;

  try {
    certificate = await serverApiJson<CertificateView>(
      `/api/v1/certificates/${encodeURIComponent(id)}`,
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
    <div className="flex flex-col items-center gap-6">
      {/* Rendered here, so the browser drops the rule when this page closes. */}
      <style>{"@page { size: landscape; }"}</style>
      <CertificateSheet certificate={certificate} />
      <div className="flex w-full max-w-4xl flex-col items-start gap-3 print:hidden">
        <p className="text-sm text-text-secondary">Only you can see this.</p>
        <CertificateActions certificate={certificate} />
        <HowEarned kind={certificate.kind} />
      </div>
    </div>
  );
}
