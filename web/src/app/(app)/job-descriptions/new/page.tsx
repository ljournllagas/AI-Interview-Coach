import { redirect } from "next/navigation";

import { NewJobDescriptionForm } from "@/components/documents/new-job-description-form";
import { ConnectingShell } from "@/components/connecting-shell";
import { PageHeader } from "@/components/ui/page-header";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";

type ConsentView = { aiConsentState: "never" | "current" | "outdated" | "withdrawn" };

export default async function NewJobDescriptionPage() {
  // A failed read keeps the form usable; the detail page still offers the consent step.
  const bootstrapRequest = serverApiJson<ConsentView>("/api/v1/bootstrap").catch(() => null);
  let account: { email: string };

  try {
    account = await serverApiJson<{ email: string }>("/auth/me");
  } catch (error) {
    // Pages and layouts render concurrently, so this page needs the same two guards.
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent("/job-descriptions/new")}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;

    throw error;
  }

  const bootstrap = await bootstrapRequest;

  return (
    <div className="mx-auto flex w-full max-w-4xl flex-col gap-6">
      <PageHeader
        title="New job description"
        description="Paste a role you want to practice for. You can reuse its versions across interviews."
      />
      <NewJobDescriptionForm
        account={account.email}
        aiConsentCurrent={bootstrap === null || bootstrap.aiConsentState === "current"}
      />
    </div>
  );
}
