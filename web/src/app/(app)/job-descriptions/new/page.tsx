import { NewJobDescriptionForm } from "@/components/documents/new-job-description-form";
import { serverApiJson } from "@/lib/api/server-fetch";

type ConsentView = { aiConsentState: "never" | "current" | "outdated" | "withdrawn" };

export default async function NewJobDescriptionPage() {
  // A failed read keeps the form usable; the detail page still offers the consent step.
  const bootstrap = await serverApiJson<ConsentView>("/api/v1/bootstrap").catch(() => null);

  return (
    <div className="flex flex-col gap-6">
      <h1 className="font-heading text-3xl leading-tight font-semibold text-text-primary">
        New job description
      </h1>
      <NewJobDescriptionForm
        aiConsentCurrent={bootstrap === null || bootstrap.aiConsentState === "current"}
      />
    </div>
  );
}
