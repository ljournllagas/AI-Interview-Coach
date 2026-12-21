import { apiFetch } from "@/lib/api/client";

import { normalizeGlossaryEntries, type GlossaryEntryView } from "./types";

export async function loadGlossary(signal?: AbortSignal): Promise<GlossaryEntryView[]> {
  const payload = await apiFetch<unknown>("/api/v1/glossary", { signal });
  return normalizeGlossaryEntries(payload);
}
