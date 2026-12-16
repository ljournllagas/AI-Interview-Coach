import { NewJobDescriptionForm } from "@/components/documents/new-job-description-form";
import { PageHeader } from "@/components/ui/page-header";
import { serverApiJson } from "@/lib/api/server-fetch";

type ConsentView = { aiConsentState: "never" | "current" | "outdated" | "withdrawn" };

export default async function NewJobDescriptionPage() {
  // A failed read keeps the form usable; the detail page still offers the consent step.
  const bootstrap = await serverApiJson<ConsentView>("/api/v1/bootstrap").catch(() => null);

  return (
    <div className="mx-auto flex w-full max-w-4xl flex-col gap-6">
      <PageHeader
        title="New job description"
        description="Paste a role you want to practise for. You can reuse its immutable versions across interviews."
      />
      <NewJobDescriptionForm
        aiConsentCurrent={bootstrap === null || bootstrap.aiConsentState === "current"}
      />
    </div>
  );
}
