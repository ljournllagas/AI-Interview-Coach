import { apiFetch } from "@/lib/api/client";
import { ApiError, userMessage } from "@/lib/api/errors";

/** Creates a row, or updates the row of `id`. */
export async function saveJobInterview(id: string | null, body: Record<string, unknown>) {
  await apiFetch(id ? `/api/v1/job-interviews/${id}` : "/api/v1/job-interviews", {
    method: id ? "PUT" : "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(body),
  });
}

/** Stores an empty record; with no `recordedAt` it cannot replace a saved one. */
export async function skipRecord(id: string): Promise<void> {
  await apiFetch(`/api/v1/job-interviews/${id}/record`, {
    method: "PUT",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ result: null, notes: null, recordedAt: null, questions: [] }),
  });
}

export function saveFailure(caught: unknown): string {
  const fieldError =
    caught instanceof ApiError ? Object.values(caught.fieldErrors ?? {})[0]?.[0] : undefined;
  return fieldError ?? userMessage(caught, "The change was not saved. Try again.");
}
