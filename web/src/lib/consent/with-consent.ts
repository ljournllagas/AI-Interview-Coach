import { ApiError } from "@/lib/api/errors";

/**
 * Runs an AI call and, when the API says consent is missing, lets the user accept the notice
 * and retries the call exactly once. Cancel resolves `undefined`; a second refusal propagates.
 */
export async function withConsent<T>(
  call: () => Promise<T>,
  openModal: () => Promise<boolean>,
): Promise<T | undefined> {
  try {
    return await call();
  } catch (error) {
    if (!(error instanceof ApiError) || error.code !== "CONSENT_REQUIRED") throw error;

    if (!(await openModal())) return undefined;

    return await call();
  }
}
