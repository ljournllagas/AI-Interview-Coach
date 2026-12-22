import { apiFetch } from "@/lib/api/client";

import { normalizeAnswerLibrary, type AnswerLibraryData } from "./types";

export async function loadAnswerLibrary(): Promise<AnswerLibraryData> {
  const payload = await apiFetch<unknown>("/api/v1/answer-library");
  const data = normalizeAnswerLibrary(payload);
  if (!data) {
    throw new Error("Invalid answer library response.");
  }
  return data;
}
