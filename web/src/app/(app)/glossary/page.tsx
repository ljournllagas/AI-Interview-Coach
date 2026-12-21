import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { GlossaryBrowser } from "@/components/glossary/glossary-browser";
import { PageHeader } from "@/components/ui/page-header";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import { normalizeGlossaryEntries, type GlossaryEntryView } from "@/lib/glossary/types";

export default async function GlossaryPage({
  searchParams,
}: {
  searchParams?: Promise<{ q?: string | string[] }>;
}) {
  const path = (await headers()).get("x-pathname") ?? "/glossary";
  const params = (searchParams ? await searchParams : undefined) ?? {};
  const rawQuery = Array.isArray(params.q) ? params.q[0] : params.q;
  const initialQuery =
    typeof rawQuery === "string" ? rawQuery.trim().slice(0, 100) : "";

  let entries: GlossaryEntryView[] = [];
  let loadFailed = false;
  try {
    const payload = await serverApiJson<unknown>("/api/v1/glossary");
    entries = normalizeGlossaryEntries(payload);
  } catch (error) {
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;
    loadFailed = true;
  }

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Glossary"
        description="Plain-language definitions for technical terms in lessons, Prep Bank answers and drills. No Gemini API key needed."
      />
      <GlossaryBrowser
        initialEntries={entries}
        loadFailed={loadFailed}
        initialQuery={initialQuery}
      />
    </div>
  );
}
