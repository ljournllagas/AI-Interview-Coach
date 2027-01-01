// @vitest-environment jsdom
import { readFileSync } from "node:fs";
import { join } from "node:path";
import { runInNewContext } from "node:vm";

import { act, cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch, getBootstrap, getCachedBootstrap } from "@/lib/api/client";
import type { InterviewEnvelope, TranscriptView } from "@/lib/interviews/types";

import type { LiveSessionOptions, LiveSessionSnapshot } from "./live-session";
import { MIC_GATE_HOLD_MS } from "./mic-gate";
import { VoiceRoom } from "./voice-room";

const harness = vi.hoisted(() => ({
  options: null as LiveSessionOptions | null,
  listener: null as ((state: LiveSessionSnapshot) => void) | null,
  order: [] as string[],
}));

const fakeSession = {
  start: vi.fn(async () => {
    harness.order.push("start");
  }),
  stop: vi.fn(() => {
    harness.order.push("stop");
  }),
  setMuted: vi.fn((muted: boolean) => {
    harness.order.push(`setMuted:${muted}`);
  }),
  sendSteeringNote: vi.fn(),
  finishAnswer: vi.fn(),
  flush: vi.fn(async () => {
    harness.order.push("flush");
  }),
  onStateChange: vi.fn((listener: (state: LiveSessionSnapshot) => void) => {
    harness.listener = listener;
  }),
  snapshot: vi.fn(),
};

vi.mock("./live-session", () => ({
  createLiveSession: vi.fn((options: LiveSessionOptions) => {
    harness.options = options;
    return fakeSession;
  }),
  seedTurnIndex: (turns: { sequence: number; answeredAt: string | null }[]) => {
    const newest = turns[turns.length - 1];
    if (!newest) return 1;
    return newest.answeredAt ? newest.sequence + 1 : newest.sequence;
  },
}));

vi.mock("@/lib/api/client", () => ({
  apiFetch: vi.fn(),
  getBootstrap: vi.fn(),
  invalidateBootstrap: vi.fn(),
  getCachedBootstrap: vi.fn(() => undefined),
}));

const apiFetchMock = vi.mocked(apiFetch);
const getBootstrapMock = vi.mocked(getBootstrap);
const getCachedBootstrapMock = vi.mocked(getCachedBootstrap);

function transcript(overrides: Partial<TranscriptView["interview"]> = {}): TranscriptView {
  return {
    interview: {
      id: "interview-1",
      status: "active",
      pausedReason: null,
      careerProfileKey: "dotnet-backend-engineer",
      profileVersionNumber: 1,
      rubricVersion: "r1",
      targetLevel: "mid",
      startingLevel: "mid",
      targetRoleTitle: "Engineer",
      mode: "interview",
      channel: "voice",
      durationLimitMinutes: 120,
      activeSeconds: 60,
      coverage: [],
      reservationPhp: 12.5,
      createdAt: "2026-12-13T00:00:00Z",
      startedAt: "2026-12-13T00:01:00Z",
      endedAt: null,
      abandonedAt: null,
      expiredAt: null,
      lastSeenAt: "2026-12-13T00:02:00Z",
      jobDescriptionVersionId: null,
      jobDescriptionId: null,
      jobDescriptionName: null,
      jobDescriptionVersionNumber: null,
      resumeVersionId: null,
      resumeId: null,
      resumeName: null,
      resumeVersionNumber: null,
      resumeExpiresAt: null,
      ...overrides,
    },
    turns: [
      {
        id: "turn-1",
        sequence: 1,
        question: "Tell me about caching.",
        answer: "Redis with TTL.",
        answerId: null,
        competencyKey: "caching",
        isFollowUp: false,
        questionType: "live_voice",
        createdAt: "2026-12-13T00:01:00Z",
        answeredAt: "2026-12-13T00:02:00Z",
        hints: [],
        isHinted: false,
      },
    ],
  };
}

function envelope(status = "active"): InterviewEnvelope {
  const view = transcript({ status: status as TranscriptView["interview"]["status"] });
  return { interview: view.interview, latestTurn: null, ended: false };
}

function snapshot(overrides: Partial<LiveSessionSnapshot> = {}): LiveSessionSnapshot {
  return {
    speaking: false,
    questionText: "",
    answerText: "",
    handle: null,
    goAwayMs: null,
    pendingUsage: { inputTokens: 0, outputTokens: 0 },
    turnIndex: 2,
    questionPosted: false,
    status: "live",
    muted: false,
    awaitingResponse: false,
    interviewComplete: false,
    ...overrides,
  };
}

function drive(state: LiveSessionSnapshot) {
  act(() => harness.listener?.(state));
}

let trackStop: ReturnType<typeof vi.fn> = vi.fn();
const addWorkletModule = vi.fn<(url: string) => Promise<void>>(async () => undefined);

class MockWorkletNode {
  static current: MockWorkletNode | null = null;
  port = { onmessage: null as ((event: { data: Float32Array }) => void) | null, postMessage: vi.fn() };
  connect = vi.fn();
  disconnect = vi.fn();

  constructor() {
    MockWorkletNode.current = this;
  }
}

class FakeLiveSocket {
  static OPEN = 1;
  static instances: FakeLiveSocket[] = [];
  binaryType = "blob";
  readyState = 1;
  send = vi.fn();
  close = vi.fn();
  onopen: (() => void) | null = null;
  onmessage: ((event: { data: unknown }) => void) | null = null;
  onclose: ((event: { code: number; reason?: string }) => void) | null = null;

  constructor(public url: string) {
    FakeLiveSocket.instances.push(this);
  }
}

class MockAudioContext {
  sampleRate = 48000;
  destination = {};
  currentTime = 0;
  resume = vi.fn(async () => undefined);
  close = vi.fn(async () => undefined);
  createMediaStreamSource() {
    return { connect: vi.fn() };
  }
  createScriptProcessor() {
    return { connect: vi.fn(), disconnect: vi.fn(), onaudioprocess: null as null | (() => void) };
  }
  audioWorklet = { addModule: addWorkletModule };
  createGain() {
    return { gain: { value: 1 }, connect: vi.fn(), disconnect: vi.fn() };
  }
  createBuffer(_channels: number, length: number) {
    return { getChannelData: () => new Float32Array(length) };
  }
  createBufferSource() {
    return { connect: vi.fn(), start: vi.fn(), stop: vi.fn() };
  }
}

beforeEach(() => {
  vi.clearAllMocks();
  harness.options = null;
  harness.listener = null;
  harness.order = [];
  getBootstrapMock.mockResolvedValue({
    appVersion: "build-1",
    csrfToken: "csrf-1",
    voiceConsentState: "current",
    voiceConsentVersion: "2026-12-13",
  } as never);
  getCachedBootstrapMock.mockReturnValue(undefined);
  apiFetchMock.mockImplementation(async (path: string) => {
    harness.order.push(`api:${path}`);
    if (path.endsWith("/pause")) return envelope("paused") as never;
    if (path.endsWith("/resume")) return envelope("active") as never;
    if (path.endsWith("/continue-in-text")) {
      return {
        interview: { ...transcript().interview, channel: "text" },
        latestTurn: null,
        ended: false,
      } as never;
    }
    if (path.endsWith("/complete")) return envelope("ended") as never;
    if (path.endsWith("/voice-consent")) return undefined as never;
    return {} as never;
  });
  trackStop = vi.fn();
  Object.assign(navigator, {
    mediaDevices: {
      getUserMedia: vi.fn(async () => ({ getTracks: () => [{ stop: trackStop }] })),
    },
  });
  (window as unknown as { AudioContext: unknown }).AudioContext = MockAudioContext;
  (window as unknown as { AudioWorkletNode: unknown }).AudioWorkletNode = MockWorkletNode;
});

afterEach(cleanup);

describe("VoiceRoom", () => {
  it("asks_for_voice_consent_before_connecting_then_connects_on_accept", async () => {
    getBootstrapMock.mockResolvedValue({
      voiceConsentState: "never",
      voiceConsentVersion: "2026-12-13",
    } as never);
    const onEnvelope = vi.fn();

    render(<VoiceRoom transcript={transcript()} onEnvelope={onEnvelope} />);

    expect(await screen.findByText("Voice sessions")).toBeTruthy();
    expect(fakeSession.start).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole("button", { name: "Accept" }));

    await waitFor(() => expect(fakeSession.start).toHaveBeenCalled());
  });

  it("renders_live_states_as_text", async () => {
    render(<VoiceRoom transcript={transcript()} onEnvelope={vi.fn()} />);
    await waitFor(() => expect(fakeSession.start).toHaveBeenCalled());

    drive(snapshot({ status: "connecting" }));
    expect(screen.getByText("Connecting…")).toBeTruthy();

    drive(snapshot({ status: "live", speaking: true, questionText: "What is caching?" }));
    expect(screen.getByText("AI speaking")).toBeTruthy();
    expect(screen.getByText("What is caching?")).toBeTruthy();

    drive(snapshot({ status: "live", speaking: false, answerText: "Redis with TTL" }));
    expect(screen.getByText("Listening")).toBeTruthy();

    drive(snapshot({ status: "reconnecting" }));
    expect(screen.getByText("Reconnecting…")).toBeTruthy();

    drive(snapshot({ status: "muted-wait" }));
    expect(screen.getByText("Muted — reconnect to resume")).toBeTruthy();

    drive(snapshot({ status: "failed" }));
    expect(screen.getByText("Connection failed")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Reconnect" })).toBeTruthy();
  });

  it("done_answering_finishes_the_turn_and_shows_the_processing_flow", async () => {
    render(<VoiceRoom transcript={transcript()} onEnvelope={vi.fn()} />);
    await waitFor(() => expect(fakeSession.start).toHaveBeenCalled());
    drive(snapshot({ status: "live" }));

    expect(screen.getByText("Speak your answer, then pause or select Done answering.")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Done answering" }));
    expect(fakeSession.finishAnswer).toHaveBeenCalledTimes(1);

    drive(snapshot({ status: "live", awaitingResponse: true, answerText: "My answer." }));
    expect(screen.getByText("Processing your answer.")).toBeTruthy();
    expect(screen.getByText("You: My answer.")).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Done answering" })).toBeNull();

    drive(snapshot({ status: "live", speaking: true }));
    expect(screen.getByText("AI speaking")).toBeTruthy();

    drive(snapshot({ status: "live" }));
    expect(screen.getByText("Listening")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Done answering" })).toBeTruthy();
  });

  it("mute_toggles_label_and_calls_set_muted", async () => {
    render(<VoiceRoom transcript={transcript()} onEnvelope={vi.fn()} />);
    await waitFor(() => expect(fakeSession.start).toHaveBeenCalled());
    drive(snapshot({ status: "live" }));

    fireEvent.click(screen.getByRole("button", { name: "Mute" }));
    expect(fakeSession.setMuted).toHaveBeenCalledWith(true);
    expect(screen.getByRole("button", { name: "Unmute" })).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Unmute" }));
    expect(fakeSession.setMuted).toHaveBeenCalledWith(false);
  });

  it("pause_flushes_before_posting_pause", async () => {
    const onEnvelope = vi.fn();
    render(<VoiceRoom transcript={transcript()} onEnvelope={onEnvelope} />);
    await waitFor(() => expect(fakeSession.start).toHaveBeenCalled());
    drive(snapshot({ status: "live" }));

    fireEvent.click(screen.getByRole("button", { name: "Pause" }));

    await waitFor(() => expect(onEnvelope).toHaveBeenCalled());
    const flushAt = harness.order.indexOf("flush");
    const pauseAt = harness.order.findIndex((entry) => entry.endsWith("/pause"));
    expect(flushAt).toBeGreaterThanOrEqual(0);
    expect(pauseAt).toBeGreaterThan(flushAt);
  });

  it("continue_in_text_resumes_first_when_paused_then_posts_and_notifies", async () => {
    const onEnvelope = vi.fn();
    render(
      <VoiceRoom
        transcript={transcript({ status: "paused" })}
        onEnvelope={onEnvelope}
      />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Continue in text" }));

    await waitFor(() => expect(onEnvelope).toHaveBeenCalled());
    const resumeAt = harness.order.findIndex((entry) => entry.endsWith("/resume"));
    const flushAt = harness.order.indexOf("flush");
    const continueAt = harness.order.findIndex((entry) => entry.endsWith("/continue-in-text"));
    expect(resumeAt).toBeGreaterThanOrEqual(0);
    expect(flushAt).toBeGreaterThan(resumeAt);
    expect(continueAt).toBeGreaterThan(flushAt);
  });

  it("a_failed_flush_keeps_the_interview_and_shows_an_error", async () => {
    fakeSession.flush.mockRejectedValueOnce(new Error("offline"));
    const onEnvelope = vi.fn();
    render(<VoiceRoom transcript={transcript()} onEnvelope={onEnvelope} />);
    await waitFor(() => expect(fakeSession.start).toHaveBeenCalled());
    drive(snapshot({ status: "live" }));

    fireEvent.click(screen.getByRole("button", { name: "Pause" }));

    expect(
      await screen.findByText("Couldn't send your last answer. Check your connection and try again."),
    ).toBeTruthy();
    expect(harness.order.some((entry) => entry.endsWith("/pause"))).toBe(false);
    expect(fakeSession.stop).not.toHaveBeenCalled();
    expect(onEnvelope).not.toHaveBeenCalled();

    // Retrying after the connection recovers transitions.
    await waitFor(() => expect(screen.getByRole("button", { name: "Pause" })).toBeTruthy());
    fireEvent.click(screen.getByRole("button", { name: "Pause" }));
    await waitFor(() => expect(onEnvelope).toHaveBeenCalled());
    expect(harness.order.some((entry) => entry.endsWith("/pause"))).toBe(true);
  });

  it("shows_the_ninety_minute_warning_at_exactly_5400_seconds", async () => {
    render(
      <VoiceRoom
        transcript={transcript({ activeSeconds: 5400 })}
        onEnvelope={vi.fn()}
      />,
    );

    expect(
      await screen.findByText("You are past the 90-minute mark. The session ends at 120 minutes."),
    ).toBeTruthy();
  });

  it("shows_requesting_microphone_permission_while_access_is_pending", async () => {
    (navigator.mediaDevices.getUserMedia as ReturnType<typeof vi.fn>).mockImplementation(
      () => new Promise(() => undefined),
    );

    render(<VoiceRoom transcript={transcript()} onEnvelope={vi.fn()} />);

    expect(await screen.findByText(/requesting microphone permission/i)).toBeTruthy();
  });

  it("emits_connect_and_microphone_events_for_a_denied_microphone", async () => {
    getCachedBootstrapMock.mockReturnValue({
      appVersion: "build-1",
      csrfToken: "csrf-1",
    } as never);
    (navigator.mediaDevices.getUserMedia as ReturnType<typeof vi.fn>).mockRejectedValue(
      new Error("denied"),
    );
    const fetchMock = vi.fn<typeof fetch>(async () => ({ ok: true, status: 204 }) as Response);
    vi.stubGlobal("fetch", fetchMock);
    try {
      const { unmount } = render(<VoiceRoom transcript={transcript()} onEnvelope={vi.fn()} />);
      expect(
        await screen.findByText(
          "Microphone access is blocked. Allow it in your browser, or continue in text.",
        ),
      ).toBeTruthy();

      unmount();
      await waitFor(() => expect(fetchMock).toHaveBeenCalled());
      const body = JSON.parse((fetchMock.mock.calls[0][1] as RequestInit).body as string);
      const events = body.events.map((entry: { event: string }) => entry.event);
      expect(events).toContain("voice.client.connect.requested");
      expect(events).toContain("voice.client.mic.requested");
      expect(events).toContain("voice.client.mic.denied");
      expect(events).toContain("voice.client.session.summary");
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it("microphone_denial_shows_the_fallback_action", async () => {
    (navigator.mediaDevices.getUserMedia as ReturnType<typeof vi.fn>).mockRejectedValue(
      new Error("denied"),
    );

    render(<VoiceRoom transcript={transcript()} onEnvelope={vi.fn()} />);

    expect(
      await screen.findByText(
        "Microphone access is blocked. Allow it in your browser, or continue in text.",
      ),
    ).toBeTruthy();
    expect(screen.getByRole("button", { name: "Continue in text" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Retry microphone" })).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Mute" })).toBeNull();
  });

  it("retrying_the_microphone_connects_once_permission_is_granted", async () => {
    const getUserMedia = navigator.mediaDevices.getUserMedia as ReturnType<typeof vi.fn>;
    getUserMedia
      .mockRejectedValueOnce(new Error("denied"))
      .mockResolvedValueOnce({ getTracks: () => [{ stop: trackStop }] });

    render(<VoiceRoom transcript={transcript()} onEnvelope={vi.fn()} />);

    const retry = await screen.findByRole("button", { name: "Retry microphone" });
    fireEvent.click(retry);

    await waitFor(() => expect(fakeSession.start).toHaveBeenCalled());
    expect(screen.queryByRole("button", { name: "Retry microphone" })).toBeNull();
  });

  it("capture_start_failure_reports_text_fallback", async () => {
    const addModule = vi.fn(async () => {
      throw new Error("worklet unavailable");
    });
    (window as unknown as { AudioContext: unknown }).AudioContext = class {
      audioWorklet = { addModule };
      resume = vi.fn(async () => undefined);
      close = vi.fn(async () => undefined);
    };

    render(<VoiceRoom transcript={transcript()} onEnvelope={vi.fn()} />);

    expect(
      await screen.findByText(
        "Microphone audio couldn't start. Allow it in your browser, or continue in text.",
      ),
    ).toBeTruthy();
    expect(screen.queryByText("Listening")).toBeNull();
    expect(screen.getByRole("button", { name: "Continue in text" })).toBeTruthy();
    expect(fakeSession.start).not.toHaveBeenCalled();
  });

  // The production script-src allows 'self' and refuses blob: and data: worklets.
  it("the_capture_worklet_is_a_file_on_the_app_origin", async () => {
    render(<VoiceRoom transcript={transcript()} onEnvelope={vi.fn()} />);
    await waitFor(() => expect(fakeSession.start).toHaveBeenCalled());

    expect(addWorkletModule).toHaveBeenCalledTimes(1);
    const url = addWorkletModule.mock.calls[0][0];
    expect(url).toMatch(/^\/[\w-]+\.js$/);

    const postMessage = vi.fn();
    const registered: Record<string, new () => { process(inputs: Float32Array[][]): boolean }> = {};
    runInNewContext(readFileSync(join(process.cwd(), "public", url), "utf8"), {
      sampleRate: 48000,
      Float32Array,
      AudioWorkletProcessor: class {
        port = { postMessage };
      },
      registerProcessor: (name: string, processor: (typeof registered)[string]) => {
        registered[name] = processor;
      },
    });
    const processor = new registered["pcm-capture"]();
    // 20 ms at 48 kHz is 960 samples, rounded up to eight 128-sample frames.
    const frames = Array.from({ length: 16 }, (_, index) => new Float32Array(128).fill(index / 100));

    expect(processor.process([[]])).toBe(true);
    for (const frame of frames.slice(0, 7)) expect(processor.process([[frame]])).toBe(true);
    expect(postMessage).not.toHaveBeenCalled();
    for (const frame of frames.slice(7)) expect(processor.process([[frame]])).toBe(true);

    expect(postMessage).toHaveBeenCalledTimes(2);
    for (const [block, first] of [[postMessage.mock.calls[0][0], 0], [postMessage.mock.calls[1][0], 8]] as const) {
      expect(block).toHaveLength(1024);
      expect(Array.from(block as Float32Array)).toEqual(
        frames.slice(first, first + 8).flatMap((frame) => Array.from(frame)),
      );
    }
  });

  it("missing_audio_context_reports_text_fallback", async () => {
    delete (window as unknown as { AudioContext?: unknown }).AudioContext;

    render(<VoiceRoom transcript={transcript()} onEnvelope={vi.fn()} />);

    expect(
      await screen.findByText(
        "Microphone audio couldn't start. Allow it in your browser, or continue in text.",
      ),
    ).toBeTruthy();
    expect(screen.queryByText("Listening")).toBeNull();
    expect(screen.getByRole("button", { name: "Continue in text" })).toBeTruthy();
    expect(fakeSession.start).not.toHaveBeenCalled();
  });

  it("microphone_uses_constrained_audio_and_pausing_stops_the_tracks", async () => {
    render(<VoiceRoom transcript={transcript()} onEnvelope={vi.fn()} />);
    await waitFor(() => expect(fakeSession.start).toHaveBeenCalled());

    expect(navigator.mediaDevices.getUserMedia).toHaveBeenCalledWith({
      audio: {
        channelCount: 1,
        echoCancellation: true,
        noiseSuppression: true,
        autoGainControl: true,
      },
    });

    fireEvent.click(screen.getByRole("button", { name: "Pause" }));
    await waitFor(() => expect(trackStop).toHaveBeenCalled());
  });

  it("reconnects_when_paused_interview_becomes_active_without_double_connecting", async () => {
    const onEnvelope = vi.fn();
    const { rerender } = render(
      <VoiceRoom transcript={transcript({ status: "paused" })} onEnvelope={onEnvelope} />,
    );
    expect(fakeSession.start).not.toHaveBeenCalled();

    rerender(<VoiceRoom transcript={transcript({ status: "active" })} onEnvelope={onEnvelope} />);
    await waitFor(() => expect(fakeSession.start).toHaveBeenCalledTimes(1));

    drive(snapshot({ status: "live" }));
    rerender(<VoiceRoom transcript={transcript()} onEnvelope={onEnvelope} />);
    await act(async () => undefined);
    expect(fakeSession.start).toHaveBeenCalledTimes(1);
  });

  it("configures_the_live_socket_for_binary_arraybuffer_frames", async () => {
    const instances: FakeWebSocket[] = [];
    class FakeWebSocket {
      static OPEN = 1;
      binaryType = "blob";
      readyState = 1;
      send = vi.fn();
      close = vi.fn();
      onopen: (() => void) | null = null;
      onmessage: ((event: { data: unknown }) => void) | null = null;
      onclose: ((event: { code: number; reason?: string }) => void) | null = null;

      constructor(public url: string) {
        instances.push(this);
      }
    }

    vi.stubGlobal("WebSocket", FakeWebSocket);
    try {
      render(<VoiceRoom transcript={transcript()} onEnvelope={vi.fn()} />);
      await waitFor(() => expect(fakeSession.start).toHaveBeenCalled());

      const adapter = harness.options!.createSocket("wss://live.test/socket");
      expect(instances).toHaveLength(1);
      expect(instances[0].url).toBe("wss://live.test/socket");
      expect(instances[0].binaryType).toBe("arraybuffer");

      const received: unknown[] = [];
      adapter.onmessage = (event) => received.push(event.data);
      const frame = new ArrayBuffer(4);
      instances[0].onmessage?.({ data: frame });
      expect(received).toEqual([frame]);

      adapter.close();
      expect(instances[0].close).toHaveBeenCalledTimes(1);
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it("end_opens_its_own_confirm_dialog", async () => {
    render(<VoiceRoom transcript={transcript()} onEnvelope={vi.fn()} />);
    await waitFor(() => expect(fakeSession.start).toHaveBeenCalled());
    drive(snapshot({ status: "live" }));

    fireEvent.click(screen.getByRole("button", { name: "End" }));

    expect(await screen.findByText("End this interview?")).toBeTruthy();
    expect(screen.getByText(/You still get your report\./)).toBeTruthy();
  });

  it("R24_tells_the_room_that_the_learner_ended_the_session", async () => {
    const onEnvelope = vi.fn();
    render(<VoiceRoom transcript={transcript()} onEnvelope={onEnvelope} />);
    await waitFor(() => expect(fakeSession.start).toHaveBeenCalled());
    drive(snapshot({ status: "live" }));

    fireEvent.click(screen.getByRole("button", { name: "End" }));
    fireEvent.click(await screen.findByRole("button", { name: "End interview" }));

    await waitFor(() => expect(onEnvelope).toHaveBeenCalledWith(expect.anything(), true));
  });

  it("R24_does_not_report_an_automatic_end_as_the_learners", async () => {
    const onEnvelope = vi.fn();
    render(<VoiceRoom transcript={transcript()} onEnvelope={onEnvelope} />);
    await waitFor(() => expect(fakeSession.start).toHaveBeenCalled());
    drive(snapshot({ status: "live", interviewComplete: true, speaking: false }));

    await waitFor(() => expect(onEnvelope).toHaveBeenCalled());
    expect(onEnvelope.mock.calls.some(([, endedByLearner]) => endedByLearner)).toBe(false);
  });

  it("end_dialog_promises_no_report_before_the_first_answer", async () => {
    const unanswered = transcript();
    unanswered.turns[0] = { ...unanswered.turns[0], answer: null, answeredAt: null };
    render(<VoiceRoom transcript={unanswered} onEnvelope={vi.fn()} />);
    await waitFor(() => expect(fakeSession.start).toHaveBeenCalled());
    drive(snapshot({ status: "live" }));

    fireEvent.click(screen.getByRole("button", { name: "End" }));

    expect(await screen.findByText("End this interview?")).toBeTruthy();
    expect(screen.queryByText(/You still get your report\./)).toBeNull();
  });

  it("auto_ends_without_confirmation_after_the_interviewer_completion_signal", async () => {
    const onEnvelope = vi.fn();
    render(<VoiceRoom transcript={transcript()} onEnvelope={onEnvelope} />);
    await waitFor(() => expect(fakeSession.start).toHaveBeenCalled());
    drive(snapshot({ status: "live" }));

    drive(snapshot({ status: "live", interviewComplete: true, speaking: true }));
    expect(
      apiFetchMock.mock.calls.some(([path]) => String(path).endsWith("/complete")),
    ).toBe(false);

    drive(snapshot({ status: "live", interviewComplete: true, speaking: false }));

    await waitFor(() => expect(onEnvelope).toHaveBeenCalled());
    expect(
      apiFetchMock.mock.calls.some(([path]) => String(path).endsWith("/complete")),
    ).toBe(true);
    expect(screen.queryByText("End this interview?")).toBeNull();
    expect(fakeSession.stop).toHaveBeenCalled();
    expect(screen.getByText("Interview complete.")).toBeTruthy();
    const flushAt = harness.order.indexOf("flush");
    const stopAt = harness.order.indexOf("stop");
    const completeAt = harness.order.findIndex((entry) => entry.endsWith("/complete"));
    expect(flushAt).toBeGreaterThanOrEqual(0);
    expect(stopAt).toBeGreaterThan(flushAt);
    expect(completeAt).toBeGreaterThan(stopAt);
  });

  it("silent_frames_are_not_sent_and_loud_frames_are", async () => {
    vi.stubGlobal("WebSocket", FakeLiveSocket);
    FakeLiveSocket.instances = [];
    try {
      render(<VoiceRoom transcript={transcript()} onEnvelope={vi.fn()} />);
      await waitFor(() => expect(fakeSession.start).toHaveBeenCalled());
      drive(snapshot({ status: "live" }));
      harness.options!.createSocket("wss://live.test/socket");
      const socket = FakeLiveSocket.instances[0];

      MockWorkletNode.current!.port.onmessage?.({ data: new Float32Array(256) });
      expect(socket.send).not.toHaveBeenCalled();

      MockWorkletNode.current!.port.onmessage?.({ data: Float32Array.from({ length: 256 }, () => 0.5) });
      expect(socket.send).toHaveBeenCalledTimes(1);
      expect(String(socket.send.mock.calls[0][0])).toContain("realtimeInput");
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it("hold_window_keeps_short_pauses_then_drops_silence", async () => {
    vi.stubGlobal("WebSocket", FakeLiveSocket);
    FakeLiveSocket.instances = [];
    const nowSpy = vi.spyOn(Date, "now").mockReturnValue(1000);
    try {
      render(<VoiceRoom transcript={transcript()} onEnvelope={vi.fn()} />);
      await waitFor(() => expect(fakeSession.start).toHaveBeenCalled());
      drive(snapshot({ status: "live" }));
      harness.options!.createSocket("wss://live.test/socket");
      const socket = FakeLiveSocket.instances[0];

      MockWorkletNode.current!.port.onmessage?.({ data: Float32Array.from({ length: 256 }, () => 0.5) });
      expect(socket.send).toHaveBeenCalledTimes(1);

      MockWorkletNode.current!.port.onmessage?.({ data: new Float32Array(256) });
      expect(socket.send).toHaveBeenCalledTimes(2);

      nowSpy.mockReturnValue(1000 + MIC_GATE_HOLD_MS + 1);
      MockWorkletNode.current!.port.onmessage?.({ data: new Float32Array(256) });
      expect(socket.send).toHaveBeenCalledTimes(2);

      nowSpy.mockReturnValue(3000);
      MockWorkletNode.current!.port.onmessage?.({ data: Float32Array.from({ length: 256 }, () => 0.5) });
      expect(socket.send).toHaveBeenCalledTimes(3);
    } finally {
      nowSpy.mockRestore();
      vi.unstubAllGlobals();
    }
  });

  it("hidden_tab_stops_microphone_sends", async () => {
    vi.stubGlobal("WebSocket", FakeLiveSocket);
    FakeLiveSocket.instances = [];
    const hiddenSpy = vi.spyOn(document, "hidden", "get").mockReturnValue(true);
    try {
      render(<VoiceRoom transcript={transcript()} onEnvelope={vi.fn()} />);
      await waitFor(() => expect(fakeSession.start).toHaveBeenCalled());
      drive(snapshot({ status: "live" }));
      harness.options!.createSocket("wss://live.test/socket");
      const socket = FakeLiveSocket.instances[0];

      MockWorkletNode.current!.port.onmessage?.({ data: Float32Array.from({ length: 256 }, () => 0.5) });
      expect(socket.send).not.toHaveBeenCalled();

      hiddenSpy.mockReturnValue(false);
      MockWorkletNode.current!.port.onmessage?.({ data: Float32Array.from({ length: 256 }, () => 0.5) });
      expect(socket.send).toHaveBeenCalledTimes(1);
      expect(socket.close).not.toHaveBeenCalled();
    } finally {
      hiddenSpy.mockRestore();
      vi.unstubAllGlobals();
    }
  });

  it("capture_restart_resets_the_gate", async () => {
    vi.stubGlobal("WebSocket", FakeLiveSocket);
    FakeLiveSocket.instances = [];
    try {
      const { rerender } = render(<VoiceRoom transcript={transcript()} onEnvelope={vi.fn()} />);
      await waitFor(() => expect(fakeSession.start).toHaveBeenCalled());
      drive(snapshot({ status: "live" }));
      harness.options!.createSocket("wss://live.test/socket");
      const socket = FakeLiveSocket.instances[0];

      const voiceAt = Date.now();
      MockWorkletNode.current!.port.onmessage?.({ data: Float32Array.from({ length: 256 }, () => 0.5) });
      expect(socket.send).toHaveBeenCalledTimes(1);

      fireEvent.click(screen.getByRole("button", { name: "Pause" }));
      await waitFor(() => expect(trackStop).toHaveBeenCalled());

      rerender(<VoiceRoom transcript={transcript({ status: "paused" })} onEnvelope={vi.fn()} />);
      rerender(<VoiceRoom transcript={transcript()} onEnvelope={vi.fn()} />);
      await waitFor(() => expect(navigator.mediaDevices.getUserMedia).toHaveBeenCalledTimes(2));
      drive(snapshot({ status: "live" }));

      const nowSpy = vi.spyOn(Date, "now").mockReturnValue(voiceAt + 100);
      try {
        MockWorkletNode.current!.port.onmessage?.({ data: new Float32Array(256) });
        expect(socket.send).toHaveBeenCalledTimes(1);
      } finally {
        nowSpy.mockRestore();
      }
    } finally {
      vi.unstubAllGlobals();
    }
  });
});
