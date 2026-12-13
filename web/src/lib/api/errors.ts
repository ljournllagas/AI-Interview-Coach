/** A failure the API reported itself: Problem Details with a status, and optionally a code. */
export class ApiError extends Error {
  readonly status: number;
  readonly code?: string;
  readonly fieldErrors?: Record<string, string[]>;

  constructor(status: number, message: string, code?: string, fieldErrors?: Record<string, string[]>) {
    super(message);
    this.name = "ApiError";
    this.status = status;
    this.code = code;
    this.fieldErrors = fieldErrors;
  }
}

/** The API is unreachable or not ready yet; the UI shows the Connecting state. */
export class NotReadyError extends Error {
  constructor() {
    super("The service is not ready");
    this.name = "NotReadyError";
  }
}

/** The session is gone; the caller sends the user to sign in. */
export class UnauthorizedError extends Error {
  constructor() {
    super("Not signed in");
    this.name = "UnauthorizedError";
  }
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null;
}

/** A coded API message is safe to show; an uncoded status dump is not. */
export function userMessage(caught: unknown, fallback: string): string {
  if (
    caught instanceof ApiError &&
    caught.code &&
    !/^Request failed with status/.test(caught.message)
  ) {
    return caught.message;
  }

  return fallback;
}

/**
 * True for a gateway/liveness failure that carries no coded error, which is what a
 * container starting up (or a deploy) looks like. A coded 503 is a real API answer.
 */
export function isNotReady(status: number, body: unknown): boolean {
  if (status !== 502 && status !== 503 && status !== 504) return false;

  return !(isRecord(body) && typeof body.code === "string");
}

/** Reads a response body as JSON, tolerating an empty or non-JSON body. */
export async function readJson(response: Response): Promise<unknown> {
  const text = await response.text();
  if (!text) return undefined;

  try {
    return JSON.parse(text);
  } catch {
    return undefined;
  }
}

/** Maps a non-2xx Problem Details body onto an ApiError. */
export function apiErrorFrom(status: number, body: unknown): ApiError {
  const problem = isRecord(body) ? body : {};
  const message =
    typeof problem.detail === "string"
      ? problem.detail
      : typeof problem.title === "string"
        ? problem.title
        : `Request failed with status ${status}`;
  const code = typeof problem.code === "string" ? problem.code : undefined;
  const fieldErrors = isRecord(problem.errors)
    ? (problem.errors as Record<string, string[]>)
    : undefined;

  return new ApiError(status, message, code, fieldErrors);
}
