import { getCachedBootstrap } from "@/lib/api/client";

export type VoiceEventLevel = "info" | "warning" | "error";
export type VoiceEventValue = string | number | boolean | null | undefined;
export type VoiceEventFields = Record<string, VoiceEventValue>;

type QueuedEvent = {
  attempts: number;
  payload: Record<string, VoiceEventValue>;
};

export type VoiceTelemetry = {
  emit: (event: string, fields?: VoiceEventFields, level?: VoiceEventLevel) => void;
  flush: (keepalive?: boolean) => Promise<void>;
  close: () => void;
  stats: () => { queuedEvents: number; droppedEvents: number };
};

const FLUSH_INTERVAL_MS = 2_000;
const MAX_BATCH = 20;
const MAX_QUEUE = 200;

const SECRET_PATTERN = /\b(access_token|api_key|apikey|key|token|secret)=[^&\s"']+/gi;

export function cleanTelemetryText(value: string, maxLength = 300): string {
  return value
    .replace(SECRET_PATTERN, "$1=[redacted]")
    .replace(/[\r\n]+/g, " ")
    .trim()
    .slice(0, maxLength);
}

export function voiceErrorFields(caught: unknown): VoiceEventFields {
  if (caught && typeof caught === "object") {
    const error = caught as {
      name?: unknown;
      message?: unknown;
      status?: unknown;
      code?: unknown;
    };
    const fields: VoiceEventFields = {
      errorName: typeof error.name === "string" ? cleanTelemetryText(error.name, 100) : "Error",
      message:
        typeof error.message === "string" ? cleanTelemetryText(error.message, 300) : undefined,
    };
    if (typeof error.status === "number") fields.status = error.status;
    if (typeof error.code === "string") fields.errorCode = cleanTelemetryText(error.code, 100);
    return fields;
  }

  return {
    errorName: "Error",
    message: caught === undefined ? undefined : cleanTelemetryText(String(caught), 300),
  };
}

function context(): { csrfToken: string; appVersion: string } | undefined {
  const bootstrap = getCachedBootstrap();
  if (!bootstrap) return undefined;
  return { csrfToken: bootstrap.csrfToken, appVersion: bootstrap.appVersion || "unknown" };
}

function debugEnabled(): boolean {
  try {
    return typeof window !== "undefined" && window.localStorage?.getItem("voice-debug") === "1";
  } catch {
    return false;
  }
}

function cleanFields(fields: VoiceEventFields): VoiceEventFields {
  const clean: VoiceEventFields = {};
  for (const [key, value] of Object.entries(fields)) {
    if (value === undefined) continue;
    clean[key] = typeof value === "string" ? cleanTelemetryText(value, 300) : value;
  }
  return clean;
}

/** Browser voice diagnostics: batched, optional, and never allowed to disturb the interview. */
export function createVoiceTelemetry({
  interviewId,
  fetchImpl = (...args) => fetch(...args),
  now = () => Date.now(),
  schedule = (fn, ms) => setTimeout(fn, ms),
  unschedule = (handle) => clearTimeout(handle as ReturnType<typeof setTimeout>),
  visibility = typeof document !== "undefined" ? document : undefined,
  windowTarget = typeof window !== "undefined" ? window : undefined,
}: {
  interviewId: string;
  fetchImpl?: typeof fetch;
  now?: () => number;
  schedule?: (fn: () => void, ms: number) => unknown;
  unschedule?: (handle: unknown) => void;
  visibility?: Pick<Document, "visibilityState" | "addEventListener" | "removeEventListener">;
  windowTarget?: Pick<Window, "addEventListener" | "removeEventListener">;
} = { interviewId: "" }): VoiceTelemetry {
  const queue: QueuedEvent[] = [];
  let droppedEvents = 0;
  let flushing = false;
  let closed = false;
  let timer: unknown = null;

  const armTimer = () => {
    if (closed) return;
    timer = schedule(() => {
      timer = null;
      void flush(false).finally(armTimer);
    }, FLUSH_INTERVAL_MS);
  };

  const dropOldest = (count: number) => {
    if (count <= 0) return;
    queue.splice(0, count);
    droppedEvents += count;
  };

  function emit(event: string, fields: VoiceEventFields = {}, level: VoiceEventLevel = "info") {
    if (closed) return;
    try {
      const payload: Record<string, VoiceEventValue> = {
        schemaVersion: 1,
        ts: new Date(now()).toISOString(),
        level,
        source: "client",
        event,
        interviewId,
        ...cleanFields(fields),
      };
      if (debugEnabled()) {
        console.info(`[voice] ${event}`, payload);
      }
      queue.push({ attempts: 0, payload });
      if (queue.length > MAX_QUEUE) {
        dropOldest(queue.length - MAX_QUEUE);
      }
      if (queue.length >= MAX_BATCH && !flushing) {
        void flush(false);
      }
    } catch {
      // Diagnostics must never disturb the voice room.
    }
  }

  async function flush(keepalive = false): Promise<void> {
    if (flushing || queue.length === 0 || closed) return;
    const batch = queue.slice(0, MAX_BATCH);
    const ctx = context();
    if (!ctx) {
      if (keepalive) {
        dropOldest(batch.length);
      }
      return;
    }

    flushing = true;
    try {
      const body = JSON.stringify({
        events: batch.map((entry) => ({
          ...entry.payload,
          appVersion: ctx.appVersion,
        })),
      });
      const response = await fetchImpl("/api/v1/voice-diagnostics/events", {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          "X-CSRF-TOKEN": ctx.csrfToken,
        },
        credentials: "same-origin",
        body,
        keepalive: keepalive || undefined,
      });

      if (response.ok) {
        queue.splice(0, batch.length);
        return;
      }

      if ([400, 401, 403, 404].includes(response.status)) {
        dropOldest(batch.length);
        return;
      }

      retryOrDrop(batch);
    } catch {
      retryOrDrop(batch);
    } finally {
      flushing = false;
    }
  }

  function retryOrDrop(batch: QueuedEvent[]) {
    if (batch[0]?.attempts >= 1) {
      dropOldest(batch.length);
      return;
    }
    for (const entry of batch) entry.attempts += 1;
  }

  const onHidden = () => {
    if (visibility?.visibilityState === "hidden") void flush(true);
  };
  const onPageHide = () => {
    void flush(true);
  };

  visibility?.addEventListener("visibilitychange", onHidden);
  windowTarget?.addEventListener("pagehide", onPageHide);
  armTimer();

  return {
    emit,
    flush,
    close() {
      if (closed) return;
      void flush(true);
      closed = true;
      if (timer !== null) {
        unschedule(timer);
        timer = null;
      }
      visibility?.removeEventListener("visibilitychange", onHidden);
      windowTarget?.removeEventListener("pagehide", onPageHide);
    },
    stats() {
      return { queuedEvents: queue.length, droppedEvents };
    },
  };
}
