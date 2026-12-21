import { getCloudflareContext } from "@opennextjs/cloudflare";
import { headers } from "next/headers";

import { ApiError, apiErrorFrom, isNotReady, NotReadyError, readJson, UnauthorizedError } from "./errors";

const devApiOrigin = "http://localhost:5080";

type CloudflareEnv = { API_ORIGIN?: string; ORIGIN_SECRET?: string };

/**
 * Calls the API from a Server Component or route handler, forwarding the browser's cookie.
 * On Cloudflare the request goes to the API on Cloud Run with the origin secret; in
 * development (or with an empty API_ORIGIN) it goes to the local API port.
 */
export async function serverApiFetch(path: string, init?: RequestInit): Promise<Response> {
  const incoming = await headers();
  const forwarded = new Headers(init?.headers);

  const cookie = incoming.get("cookie");
  if (cookie) forwarded.set("cookie", cookie);

  let env: CloudflareEnv | undefined;
  try {
    env = getCloudflareContext().env as CloudflareEnv;
  } catch {
    // No Cloudflare context: `next dev` on Node.
  }

  if (env?.API_ORIGIN) {
    forwarded.set("x-origin-auth", env.ORIGIN_SECRET ?? "");
    return fetch(`${env.API_ORIGIN}${path}`, { ...init, headers: forwarded });
  }

  return fetch(`${devApiOrigin}${path}`, { ...init, headers: forwarded });
}

/**
 * Same call as `serverApiFetch`, for Server Components: returns the JSON body, and
 * translates a network failure, a not-ready API, a dead session and a coded error.
 */
export async function serverApiJson<T>(path: string, init?: RequestInit): Promise<T> {
  let response: Response;
  try {
    response = await serverApiFetch(path, init);
  } catch {
    throw new NotReadyError();
  }

  const body = await readJson(response);

  if (response.ok) return body as T;
  if (response.status === 401) throw new UnauthorizedError();
  if (isNotReady(response.status, body)) throw new NotReadyError();

  throw apiErrorFrom(response.status, body);
}

/**
 * Best-effort `serverApiJson`: a dead session or not-ready API still redirects or shows
 * the connecting shell, while other API failures resolve to null so the caller can degrade.
 */
export async function serverApiJsonOrNull<T>(path: string): Promise<T | null> {
  try {
    return await serverApiJson<T>(path);
  } catch (error) {
    if (error instanceof UnauthorizedError || error instanceof NotReadyError) throw error;
    if (error instanceof ApiError) return null;
    throw error;
  }
}
