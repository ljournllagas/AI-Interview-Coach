import { apiFetch } from "@/lib/api/client";

import { normalizeSearchView, type SearchFilters, type SearchView } from "./types";

export async function searchContent(
  filters: SearchFilters,
  signal?: AbortSignal,
): Promise<SearchView> {
  const q = filters.q.trim();
  if (!q) {
    throw new Error("Search query is required.");
  }

  const params = new URLSearchParams();
  params.set("q", q);
  if (filters.type !== "all") params.set("type", filters.type);
  if (filters.profile !== "all") params.set("profile", filters.profile);
  if (filters.level !== "all") params.set("level", filters.level);
  params.set("limit", String(filters.limit ?? 20));
  params.set("offset", String(filters.offset ?? 0));

  const payload = await apiFetch<unknown>(`/api/v1/search?${params.toString()}`, { signal });
  return normalizeSearchView(payload);
}
