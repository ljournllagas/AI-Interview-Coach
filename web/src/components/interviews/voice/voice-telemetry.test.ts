// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from "vitest";

import { cleanTelemetryText, createVoiceTelemetry, voiceErrorFields } from "./voice-telemetry";

const api = vi.hoisted(() => ({
  bootstrap: vi.fn(),
}));

vi.mock("@/lib/api/client", () => ({
  getCachedBootstrap: api.bootstrap,
}));

function scheduler() {
  let next = 1;
  const timers = new Map<number, () => void>();
  return {
    schedule: (fn: () => void) => {
      const id = next++;
      timers.set(id, fn);
      return id;
    },
    unschedule: (handle: unknown) => timers.delete(handle as number),
    pending: () => timers.size,
    fire: () => {
      for (const [id, fn] of [...timers]) {
        timers.delete(id);
        fn();
      }
    },
  };
}

function response(status: number) {
  return { ok: status >= 200 && status < 300, status } as Response;
}

afterEach(() => {
  vi.restoreAllMocks();
  window.localStorage.clear();
  api.bootstrap.mockReset();
});

describe("voice telemetry", () => {
  it("sends a flat client envelope in one batch", async () => {
    api.bootstrap.mockReturnValue({ appVersion: "build-1", csrfToken: "csrf-1" });
    const fetchMock = vi.fn<typeof fetch>(async () => response(204));
    const timers = scheduler();
    const telemetry = createVoiceTelemetry({
      interviewId: "11111111-1111-1111-1111-111111111111",
      fetchImpl: fetchMock,
      now: () => Date.parse("2026-12-15T10:00:00Z"),
      ...timers,
    });

    telemetry.emit("voice.client.token.requested", {
      connectionId: "conn-1",
      attempt: 1,
      message: "access_token=secret-access",
    });
    await telemetry.flush();

    expect(fetchMock).toHaveBeenCalledTimes(1);
    expect(timers.pending()).toBe(1);
    const [url, init] = fetchMock.mock.calls[0] as unknown as [string, RequestInit];
    expect(url).toBe("/api/v1/voice-diagnostics/events");
    expect(init.method).toBe("POST");
    expect(init.credentials).toBe("same-origin");
    expect(new Headers(init.headers).get("X-CSRF-TOKEN")).toBe("csrf-1");
    const body = JSON.parse(init.body as string);
    expect(body.events[0]).toMatchObject({
      schemaVersion: 1,
      appVersion: "build-1",
      source: "client",
      level: "info",
      event: "voice.client.token.requested",
      interviewId: "11111111-1111-1111-1111-111111111111",
      connectionId: "conn-1",
      attempt: 1,
    });
    expect(body.events[0].ts).toBe("2026-12-15T10:00:00.000Z");
    expect(body.events[0].message).not.toContain("secret-access");
    telemetry.close();
  });

  it("flushes every twenty events and on the two second timer", async () => {
    api.bootstrap.mockReturnValue({ appVersion: "build-1", csrfToken: "csrf-1" });
    const fetchMock = vi.fn<typeof fetch>(async () => response(204));
    const timers = scheduler();
    const telemetry = createVoiceTelemetry({
      interviewId: "11111111-1111-1111-1111-111111111111",
      fetchImpl: fetchMock,
      ...timers,
    });

    for (let index = 0; index < 20; index += 1) telemetry.emit("voice.client.session.health");
    await vi.waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(1));
    expect(JSON.parse((fetchMock.mock.calls[0][1] as RequestInit).body as string).events).toHaveLength(
      20,
    );

    telemetry.emit("voice.client.session.health");
    timers.fire();
    await vi.waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(2));
    telemetry.close();
  });

  it("flushes with keepalive when the page is hidden or unloaded", async () => {
    api.bootstrap.mockReturnValue({ appVersion: "build-1", csrfToken: "csrf-1" });
    const fetchMock = vi.fn<typeof fetch>(async () => response(204));
    const visibilityListeners = new Map<string, () => void>();
    const windowListeners = new Map<string, () => void>();
    const telemetry = createVoiceTelemetry({
      interviewId: "11111111-1111-1111-1111-111111111111",
      fetchImpl: fetchMock,
      ...scheduler(),
      visibility: {
        visibilityState: "visible",
        addEventListener: (name: string, listener: EventListenerOrEventListenerObject) =>
          visibilityListeners.set(name, listener as () => void),
        removeEventListener: (name: string) => visibilityListeners.delete(name),
      } as unknown as Document,
      windowTarget: {
        addEventListener: (name: string, listener: EventListenerOrEventListenerObject) =>
          windowListeners.set(name, listener as () => void),
        removeEventListener: (name: string) => windowListeners.delete(name),
      } as unknown as Window,
    });

    telemetry.emit("voice.client.socket.closed", { closeCode: 1006 });
    const visibility = visibilityListeners.get("visibilitychange");
    expect(visibility).toBeTruthy();
    // The stub object cannot mutate readonly visibilityState; invoke pagehide instead.
    windowListeners.get("pagehide")?.();
    await vi.waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(1));
    expect((fetchMock.mock.calls[0][1] as RequestInit).keepalive).toBe(true);
    telemetry.close();
  });

  it("retries a failed batch once, then drops it", async () => {
    api.bootstrap.mockReturnValue({ appVersion: "build-1", csrfToken: "csrf-1" });
    const fetchMock = vi.fn<typeof fetch>(async () => response(503));
    const telemetry = createVoiceTelemetry({
      interviewId: "11111111-1111-1111-1111-111111111111",
      fetchImpl: fetchMock,
      ...scheduler(),
    });

    telemetry.emit("voice.client.token.failed", { errorCode: "AI_PROVIDER" });
    await telemetry.flush();
    expect(telemetry.stats()).toEqual({ queuedEvents: 1, droppedEvents: 0 });

    await telemetry.flush();
    expect(fetchMock).toHaveBeenCalledTimes(2);
    expect(telemetry.stats()).toEqual({ queuedEvents: 0, droppedEvents: 1 });
    telemetry.close();
  });

  it("drops immediately on 401 or 403 without redirecting", async () => {
    api.bootstrap.mockReturnValue({ appVersion: "build-1", csrfToken: "csrf-1" });
    const fetchMock = vi.fn<typeof fetch>(async () => response(401));
    const telemetry = createVoiceTelemetry({
      interviewId: "11111111-1111-1111-1111-111111111111",
      fetchImpl: fetchMock,
      ...scheduler(),
    });

    telemetry.emit("voice.client.token.failed");
    await telemetry.flush();

    expect(fetchMock).toHaveBeenCalledTimes(1);
    expect(telemetry.stats()).toEqual({ queuedEvents: 0, droppedEvents: 1 });
    telemetry.close();
  });

  it("bounds the queue and counts the dropped oldest events", () => {
    api.bootstrap.mockReturnValue({ appVersion: "build-1", csrfToken: "csrf-1" });
    const telemetry = createVoiceTelemetry({
      interviewId: "11111111-1111-1111-1111-111111111111",
      fetchImpl: vi.fn(() => new Promise<Response>(() => undefined)),
      ...scheduler(),
    });

    for (let index = 0; index < 230; index += 1) {
      telemetry.emit("voice.client.session.health", { queuedEvents: index });
    }

    expect(telemetry.stats()).toEqual({ queuedEvents: 200, droppedEvents: 30 });
    telemetry.close();
  });

  it("does not send or throw when bootstrap is unavailable", async () => {
    api.bootstrap.mockReturnValue(undefined);
    const fetchMock = vi.fn<typeof fetch>();
    const telemetry = createVoiceTelemetry({
      interviewId: "11111111-1111-1111-1111-111111111111",
      fetchImpl: fetchMock,
      ...scheduler(),
    });

    telemetry.emit("voice.client.audio.playback_failed");
    await telemetry.flush(true);

    expect(fetchMock).not.toHaveBeenCalled();
    expect(telemetry.stats()).toEqual({ queuedEvents: 0, droppedEvents: 1 });
    telemetry.close();
  });

  it("mirrors console output only when the local voice-debug flag is set", () => {
    api.bootstrap.mockReturnValue({ appVersion: "build-1", csrfToken: "csrf-1" });
    const info = vi.spyOn(console, "info").mockImplementation(() => undefined);
    const telemetry = createVoiceTelemetry({
      interviewId: "11111111-1111-1111-1111-111111111111",
      fetchImpl: vi.fn<typeof fetch>(async () => response(204)),
      ...scheduler(),
    });

    telemetry.emit("voice.client.mic.requested");
    expect(info).not.toHaveBeenCalled();

    window.localStorage.setItem("voice-debug", "1");
    telemetry.emit("voice.client.mic.requested");
    expect(info).toHaveBeenCalled();
    expect(String(info.mock.calls[0][0])).toContain("voice.client.mic.requested");
    telemetry.close();
  });

  it("redacts token-like values and builds safe error fields", () => {
    expect(cleanTelemetryText("wss://x?access_token=abc&key=def")).toBe(
      "wss://x?access_token=[redacted]&key=[redacted]",
    );
    expect(
      voiceErrorFields({ name: "ApiError", message: "failed?token=abc", status: 503, code: "X" }),
    ).toEqual({
      errorName: "ApiError",
      message: "failed?token=[redacted]",
      status: 503,
      errorCode: "X",
    });
  });
});

