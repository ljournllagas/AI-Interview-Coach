import type { APIRequestContext } from "@playwright/test";

/** Clears mutable server state so each test starts from a fresh account. */
export async function resetAppState(request: APIRequestContext): Promise<void> {
  const response = await request.post("/api/v1/test/reset");
  if (!response.ok()) {
    throw new Error(`Test reset failed with status ${response.status()}`);
  }
}
