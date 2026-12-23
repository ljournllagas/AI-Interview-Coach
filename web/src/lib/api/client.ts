import type { BudgetStatus } from "@/lib/interviews/types";

import { apiErrorFrom, isNotReady, NotReadyError, readJson, UnauthorizedError } from "./errors";

export type OnboardingStep = "profile" | "career-profiles" | "gemini-key" | "consent";

export type AiAccess = {
  keyState: "missing" | "active" | "invalid" | "revoked";
  keySource: "personal" | "app_managed" | "none";
  maskedKey: string | null;
  tier: "free" | "paid" | "unknown" | null;
  limitedMode: boolean;
  aiAvailable: boolean;
};

export type Bootstrap = {
  appVersion: string;
  profileComplete: boolean;
  aiConsentState: "never" | "current" | "outdated" | "withdrawn";
  consentVersion: string;
  voiceConsentState: "never" | "current" | "outdated" | "withdrawn";
  voiceConsentVersion: string;
  csrfToken: string;
  budget: BudgetStatus;
  onboarding: { complete: boolean; currentStep: OnboardingStep | null };
  primaryCareerProfileKey: string | null;
  selectedCareerProfileKeys: string[];
  aiAccess: AiAccess;
  // An older API does not send these.
  tourSeen?: boolean;
  whatsNewSeenId?: string | null;
  accountCreatedAt?: string;
};

let bootstrapRequest: Promise<Bootstrap> | undefined;
let bootstrapValue: Bootstrap | undefined;

/** The bootstrap payload, fetched once per page load. */
export function getBootstrap(): Promise<Bootstrap> {
  bootstrapRequest ??= apiFetch<Bootstrap>("/api/v1/bootstrap")
    .then((bootstrap) => {
      bootstrapValue = bootstrap;
      return bootstrap;
    })
    .catch((error: unknown) => {
      bootstrapRequest = undefined;
      throw error;
    });

  return bootstrapRequest;
}

export function getCachedBootstrap(): Bootstrap | undefined {
  return bootstrapValue;
}

export function invalidateBootstrap(): void {
  bootstrapRequest = undefined;
  bootstrapValue = undefined;
}

/** Calls the API from the browser. Non-GET requests carry the antiforgery token. */
export async function apiFetch<T>(path: string, init?: RequestInit): Promise<T> {
  const headers = new Headers(init?.headers);
  if ((init?.method ?? "GET").toUpperCase() !== "GET") {
    headers.set("X-CSRF-TOKEN", (await getBootstrap()).csrfToken);
  }

  let response: Response;
  try {
    response = await fetch(path, { ...init, headers });
  } catch {
    throw new NotReadyError();
  }

  const body = await readJson(response);

  if (response.status === 401) {
    const returnUrl = window.location.pathname + window.location.search;
    // The API client is not a component, so there is no router to call here.
    // eslint-disable-next-line @next/next/no-location-assign-relative-destination
    window.location.href = `/signin?returnUrl=${encodeURIComponent(returnUrl)}`;
    throw new UnauthorizedError();
  }

  if (response.ok) return body as T;
  if (isNotReady(response.status, body)) throw new NotReadyError();

  throw apiErrorFrom(response.status, body);
}

