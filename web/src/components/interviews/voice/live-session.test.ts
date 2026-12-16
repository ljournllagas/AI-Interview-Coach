import { describe, expect, it, vi } from "vitest";

import {
  createLiveSession,
  isInterviewCompleteText,
  seedTurnIndex,
  type LiveSocket,
  type SegmentBatch,
} from "./live-session";

class FakeSocket implements LiveSocket {
  sent: string[] = [];
  closed = false;
  onopen: (() => void) | null = null;
  onmessage: ((event: { data: unknown }) => void) | null = null;
  onclose: ((event: { code: number; reason?: string }) => void) | null = null;

  send(data: string): void {
    this.sent.push(data);
  }

  close(): void {
    this.closed = true;
  }

  open(): void {
    this.onopen?.();
  }

  emit(payload: unknown): void {
    this.onmessage?.({ data: typeof payload === "string" ? payload : JSON.stringify(payload) });
  }

  emitClose(code: number): void {
    this.onclose?.({ code, reason: "" });
  }
}

interface Harness {
  session: ReturnType<typeof createLiveSession>;
  sockets: FakeSocket[];
  urls: string[];
  batches: SegmentBatch[];
  played: string[];
  stopped: number;
  states: string[];
  fetchToken: ReturnType<typeof vi.fn>;
  advance: (ms: number) => void;
  setNow: (ms: number) => void;
}

function flushMicrotasks(): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, 0));
}

function createHarness(options?: {
  initialTurnIndex?: number;
  postBatchImpl?: (batch: SegmentBatch) => Promise<void>;
  emit?: (event: string, fields?: Record<string, unknown>, level?: string) => void;
  newConnectionId?: () => string;
}): Harness {
  const sockets: FakeSocket[] = [];
  const urls: string[] = [];
  const batches: SegmentBatch[] = [];
  const played: string[] = [];
  const states: string[] = [];
  let nowMs = 1_000_000;
  let stopped = 0;
  let timers: { id: number; at: number; fn: () => void }[] = [];
  let nextTimer = 1;
  let tokenCount = 0;
  let segmentCount = 0;

  const fetchToken = vi.fn(async () => {
    tokenCount += 1;
    return {
      token: `tok-${tokenCount}`,
      websocketUrl: `wss://live.test/socket?access_token=tok-${tokenCount}`,
      expiresAt: nowMs + 30 * 60_000,
    };
  });

  const session = createLiveSession({
    createSocket: (url: string) => {
      urls.push(url);
      const socket = new FakeSocket();
      sockets.push(socket);
      return socket;
    },
    now: () => nowMs,
    fetchToken,
    postBatch: async (batch: SegmentBatch) => {
      batches.push(batch);
      if (options?.postBatchImpl) await options.postBatchImpl(batch);
    },
    playAudio: (base64: string) => played.push(base64),
    stopAudio: () => {
      stopped += 1;
    },
    schedule: (fn: () => void, ms: number) => {
      const id = nextTimer++;
      timers.push({ id, at: nowMs + ms, fn });
      return id;
    },
    unschedule: (handle: unknown) => {
      timers = timers.filter((timer) => timer.id !== handle);
    },
    idGen: () => `seg-${++segmentCount}`,
    newConnectionId: options?.newConnectionId,
    emit: options?.emit,
    initialTurnIndex: options?.initialTurnIndex,
  });
  session.onStateChange((state) => states.push(state.status));

  return {
    session,
    sockets,
    urls,
    batches,
    played,
    get stopped() {
      return stopped;
    },
    states,
    fetchToken,
    advance: (ms: number) => {
      nowMs += ms;
      const due = timers.filter((timer) => timer.at <= nowMs).sort((a, b) => a.at - b.at);
      timers = timers.filter((timer) => timer.at > nowMs);
      for (const timer of due) timer.fn();
    },
    setNow: (ms: number) => {
      nowMs = ms;
    },
  };
}

async function openSocket(harness: Harness, index = 0): Promise<FakeSocket> {
  await flushMicrotasks();
  const socket = harness.sockets[index];
  socket.open();
  socket.emit({ setupComplete: {} });
  return socket;
}

describe("live session reconnect policy", () => {
  it("emits_connection_correlated_events_for_the_socket_lifecycle", async () => {
    const events: { event: string; fields?: Record<string, unknown>; level?: string }[] = [];
    let connection = 0;
    const harness = createHarness({
      emit: (event, fields, level) => events.push({ event, fields, level }),
      newConnectionId: () => `conn-${++connection}`,
    });
    void harness.session.start();
    await flushMicrotasks();

    const first = harness.sockets[0];
    first.open();
    first.emit({ setupComplete: {} });
    first.emit({ sessionResumptionUpdate: { newHandle: "handle-1", resumable: true } });
    first.emit({ goAway: { timeLeft: "1s" } });
    await flushMicrotasks();
    expect(harness.sockets).toHaveLength(2);
    harness.sockets[1].open();
    harness.sockets[1].emit({ setupComplete: {} });
    harness.sockets[1].emitClose(1006);
    await flushMicrotasks();

    const names = events.map((entry) => entry.event);
    expect(names).toContain("voice.client.token.requested");
    expect(names).toContain("voice.client.token.received");
    expect(names).toContain("voice.client.socket.opened");
    expect(names).toContain("voice.client.setup.sent");
    expect(names).toContain("voice.client.setup.completed");
    expect(names).toContain("voice.client.resumption.updated");
    expect(names).toContain("voice.client.go_away");
    expect(names).toContain("voice.client.socket.closed");
    expect(names).toContain("voice.client.reconnect.scheduled");
    expect(events.find((entry) => entry.event === "voice.client.socket.opening")?.fields).toMatchObject({
      connectionId: "conn-1",
      attempt: 1,
    });
    expect(
      events.find((entry) => entry.event === "voice.client.reconnect.scheduled")?.level,
    ).toBe("warning");

    // The second socket attempt has a new connection id and a higher attempt number.
    expect(
      events.filter((entry) => entry.event === "voice.client.socket.opening")[1]?.fields,
    ).toMatchObject({ connectionId: "conn-2", attempt: 2 });
    harness.session.stop();
  });

  it("sends_a_kickoff_turn_after_fresh_setup_and_not_when_resuming_a_handle", async () => {
    const events: { event: string; fields?: Record<string, unknown> }[] = [];
    const harness = createHarness({
      emit: (event, fields) => events.push({ event, fields }),
    });
    void harness.session.start();
    await flushMicrotasks();

    const first = harness.sockets[0];
    first.open();
    first.emit({ setupComplete: {} });
    await flushMicrotasks();

    const kickoff = first.sent.map((line) => JSON.parse(line) as Record<string, unknown>).find(
      (message) => {
        const content = message.clientContent as { turnComplete?: boolean } | undefined;
        return content?.turnComplete === true;
      },
    );
    expect(kickoff).toEqual({
      clientContent: {
        turns: [
          { role: "user", parts: [{ text: "Begin the interview now and ask your first question." }] },
        ],
        turnComplete: true,
      },
    });
    expect(events.find((entry) => entry.event === "voice.client.kickoff.sent")?.fields).toMatchObject({
      attempt: 1,
      turnIndex: 1,
    });

    first.emit({ sessionResumptionUpdate: { newHandle: "handle-1", resumable: true } });
    first.emit({ goAway: { timeLeft: "1s" } });
    await flushMicrotasks();
    const second = harness.sockets[1];
    second.open();
    second.emit({ setupComplete: {} });
    await flushMicrotasks();
    const secondKickoff = second.sent
      .map((line) => JSON.parse(line) as { clientContent?: { turnComplete?: boolean } })
      .find((message) => message.clientContent?.turnComplete === true);
    expect(secondKickoff).toBeUndefined();
    harness.session.stop();
  });

  it("uses_a_continue_kickoff_when_the_interview_already_has_turns", async () => {
    const harness = createHarness({ initialTurnIndex: 3 });
    void harness.session.start();
    const socket = await openSocket(harness, 0);

    expect(socket.sent).toContain(
      JSON.stringify({
        clientContent: {
          turns: [
            {
              role: "user",
              parts: [{ text: "Continue the interview now and ask your next question." }],
            },
          ],
          turnComplete: true,
        },
      }),
    );
    harness.session.stop();
  });

  it("marks_the_interview_complete_when_the_closing_sentence_arrives_in_output_chunks", async () => {
    const harness = createHarness();
    void harness.session.start();
    const socket = await openSocket(harness, 0);
    expect(harness.session.snapshot().interviewComplete).toBe(false);

    socket.emit({ serverContent: { outputTranscription: { text: "Is the interview complete yet?" } } });
    socket.emit({ serverContent: { turnComplete: true } });
    await flushMicrotasks();
    expect(harness.session.snapshot().interviewComplete).toBe(false);

    socket.emit({
      serverContent: { outputTranscription: { text: "We've covered all our topics for today. Our " } },
    });
    socket.emit({
      serverContent: { outputTranscription: { text: "interview is complete. Thank you for your time." } },
    });
    socket.emit({ serverContent: { turnComplete: true } });
    await flushMicrotasks();

    expect(harness.session.snapshot().interviewComplete).toBe(true);
    expect(
      harness.batches.some((batch) =>
        batch.segments.some(
          (segment) => segment.direction === "output" && segment.text.includes("interview is complete"),
        ),
      ),
    ).toBe(true);
    expect(isInterviewCompleteText("Our interview is complete.")).toBe(true);
    expect(isInterviewCompleteText("Our interview is not complete yet.")).toBe(false);
    expect(isInterviewCompleteText("Tell me about caching.")).toBe(false);
    harness.session.stop();
  });

  it("finish_answer_signals_audio_stream_end_and_waits_for_response", async () => {
    const events: { event: string; fields?: Record<string, unknown> }[] = [];
    const harness = createHarness({
      emit: (event, fields) => events.push({ event, fields }),
    });
    void harness.session.start();
    const socket = await openSocket(harness, 0);
    expect(harness.session.snapshot().awaitingResponse).toBe(false);

    harness.session.finishAnswer();
    harness.session.finishAnswer();

    expect(socket.sent).toContain(JSON.stringify({ realtimeInput: { audioStreamEnd: true } }));
    expect(harness.session.snapshot().awaitingResponse).toBe(true);
    expect(events.filter((entry) => entry.event === "voice.client.answer.submitted")).toHaveLength(1);

    socket.emit({ serverContent: { outputTranscription: { text: "Got it." } } });
    await flushMicrotasks();
    expect(harness.session.snapshot().awaitingResponse).toBe(false);
    expect(harness.session.snapshot().speaking).toBe(true);
    harness.session.stop();
  });

  it("plays_audio_while_a_transcript_post_is_still_pending", async () => {
    let release: () => void = () => undefined;
    const harness = createHarness({
      postBatchImpl: () =>
        new Promise<void>((resolve) => {
          release = resolve;
        }),
    });
    void harness.session.start();
    const socket = await openSocket(harness, 0);

    socket.emit({
      serverContent: {
        outputTranscription: { text: "Q1?" },
        modelTurn: { parts: [{ inlineData: { data: "first-chunk" } }] },
      },
    });
    socket.emit({ serverContent: { turnComplete: true } });
    await flushMicrotasks();
    // The Q1 transcript POST is now blocked, but the next audio frame must still play immediately.
    socket.emit({
      serverContent: { modelTurn: { parts: [{ inlineData: { data: "second-chunk" } }] } },
    });
    await flushMicrotasks();
    expect(harness.played).toEqual(["first-chunk", "second-chunk"]);

    release();
    await flushMicrotasks();
    harness.session.stop();
  });

  it("combined_input_and_output_content_finalizes_the_answer_before_the_next_question", async () => {
    const harness = createHarness();
    void harness.session.start();
    const socket = await openSocket(harness, 0);

    socket.emit({ serverContent: { outputTranscription: { text: "Q1?" } } });
    socket.emit({ serverContent: { turnComplete: true } });
    await flushMicrotasks();

    socket.emit({
      serverContent: {
        inputTranscription: { text: "A1." },
        outputTranscription: { text: "Q2?" },
      },
    });
    socket.emit({ serverContent: { turnComplete: true } });
    await flushMicrotasks();

    expect(harness.batches.map((batch) => batch.segments)).toMatchObject([
      [{ turnIndex: 1, direction: "output", text: "Q1?", final: true }],
      [{ turnIndex: 1, direction: "input", text: "A1.", final: true }],
      [{ turnIndex: 2, direction: "output", text: "Q2?", final: true }],
    ]);
    harness.session.stop();
  });

  it("accepts_binary_arraybuffer_frames_for_setup_and_stops_the_setup_watchdog", async () => {
    const harness = createHarness();
    void harness.session.start();
    await flushMicrotasks();
    const socket = harness.sockets[0];
    socket.open();

    const frame = new TextEncoder().encode(JSON.stringify({ setupComplete: {} })).buffer;
    socket.onmessage?.({ data: frame });
    await flushMicrotasks();

    expect(harness.session.snapshot().status).toBe("live");
    harness.advance(20_000);
    await flushMicrotasks();
    expect(harness.sockets).toHaveLength(1);
    harness.session.stop();
  });

  it("reconnects_when_a_socket_never_completes_setup", async () => {
    const harness = createHarness();
    void harness.session.start();
    await flushMicrotasks();
    const first = harness.sockets[0];
    first.open();

    harness.advance(14_999);
    await flushMicrotasks();
    expect(first.closed).toBe(false);

    harness.advance(1);
    await flushMicrotasks();
    expect(first.closed).toBe(true);

    harness.advance(1_000);
    await flushMicrotasks();
    expect(harness.sockets).toHaveLength(2);
    harness.session.stop();
  });

  it("Reconnect_policy", async () => {
    const harness = createHarness();
    const { session } = harness;

    void session.start();
    const first = await openSocket(harness, 0);
    expect(first.sent).toContain(JSON.stringify({ setup: {} }));

    first.emit({ sessionResumptionUpdate: { newHandle: "handle-1", resumable: true } });
    first.emit({ goAway: { timeLeft: "1s" } });
    await flushMicrotasks();

    // goAway reconnects immediately with the handle, reusing the token.
    expect(harness.sockets).toHaveLength(2);
    expect(harness.fetchToken).toHaveBeenCalledTimes(1);
    const second = harness.sockets[1];
    second.open();
    expect(second.sent).toContain(
      JSON.stringify({ setup: { sessionResumption: { handle: "handle-1" } } }),
    );
    second.emit({ setupComplete: {} });
    second.emit({ sessionResumptionUpdate: { newHandle: "handle-2", resumable: true } });

    // 1008 while muted waits; unmuting reconnects.
    session.setMuted(true);
    second.emitClose(1008);
    harness.advance(10_000);
    await flushMicrotasks();
    expect(harness.sockets).toHaveLength(2);

    session.setMuted(false);
    await flushMicrotasks();
    expect(harness.sockets).toHaveLength(3);
    const third = harness.sockets[2];
    third.open();
    expect(third.sent).toContain(
      JSON.stringify({ setup: { sessionResumption: { handle: "handle-2" } } }),
    );

    session.stop();
  });

  it("muting_closes_the_socket_and_unmuting_reconnects", async () => {
    const harness = createHarness();
    void harness.session.start();
    const first = await openSocket(harness, 0);
    first.emit({ sessionResumptionUpdate: { newHandle: "handle-1", resumable: true } });

    harness.session.setMuted(true);
    expect(first.closed).toBe(true);
    expect(harness.session.snapshot().status).toBe("muted-wait");
    harness.advance(30_000);
    await flushMicrotasks();
    expect(harness.sockets).toHaveLength(1);

    harness.session.setMuted(false);
    await flushMicrotasks();
    expect(harness.sockets).toHaveLength(2);
    harness.sockets[1].open();
    expect(harness.sockets[1].sent).toContain(
      JSON.stringify({ setup: { sessionResumption: { handle: "handle-1" } } }),
    );
    harness.session.stop();
  });

  it("muting_while_a_reconnect_is_armed_opens_no_socket", async () => {
    const harness = createHarness();
    void harness.session.start();
    const first = await openSocket(harness, 0);

    first.emitClose(1006);
    await flushMicrotasks();
    expect(harness.sockets).toHaveLength(1);

    harness.session.setMuted(true);
    harness.advance(10_000);
    await flushMicrotasks();

    expect(harness.sockets).toHaveLength(1);
    expect(harness.session.snapshot().status).toBe("muted-wait");
    harness.session.stop();
  });

  it("muting_during_a_token_fetch_never_connects", async () => {
    const harness = createHarness();
    let release: ((token: { token: string; websocketUrl: string; expiresAt: number }) => void) | null = null;
    harness.fetchToken.mockImplementation(
      () =>
        new Promise((resolve) => {
          release = resolve;
        }),
    );

    void harness.session.start();
    await flushMicrotasks();
    harness.session.setMuted(true);

    release!({
      token: "tok-1",
      websocketUrl: "wss://live.test/socket?access_token=tok-1",
      expiresAt: 1_000_000 + 60_000,
    });
    await flushMicrotasks();

    expect(harness.sockets).toHaveLength(0);
    expect(harness.session.snapshot().status).toBe("muted-wait");
    expect(harness.session.snapshot().muted).toBe(true);

    // Restarting a muted session parks again instead of connecting.
    await harness.session.start();
    expect(harness.sockets).toHaveLength(0);
    expect(harness.session.snapshot().status).toBe("muted-wait");
    harness.session.stop();
  });

  it("mute_then_unmute_during_a_connect_keeps_one_socket", async () => {
    const harness = createHarness();
    const pending: ((token: { token: string; websocketUrl: string; expiresAt: number }) => void)[] = [];
    harness.fetchToken.mockImplementation(
      () =>
        new Promise((resolve) => {
          pending.push(resolve);
        }),
    );

    void harness.session.start();
    await flushMicrotasks();
    expect(pending).toHaveLength(1);

    harness.session.setMuted(true);
    harness.session.setMuted(false);
    await flushMicrotasks();
    expect(pending).toHaveLength(2);

    // The unmute attempt resolves first; the superseded one must still not open a socket.
    pending[1]({
      token: "tok-2",
      websocketUrl: "wss://live.test/socket?access_token=tok-2",
      expiresAt: 1_000_000 + 60_000,
    });
    await flushMicrotasks();
    expect(harness.sockets).toHaveLength(1);

    pending[0]({
      token: "tok-1",
      websocketUrl: "wss://live.test/socket?access_token=tok-1",
      expiresAt: 1_000_000 + 60_000,
    });
    await flushMicrotasks();
    expect(harness.sockets).toHaveLength(1);

    const socket = harness.sockets[0];
    expect(socket.closed).toBe(false);
    socket.open();
    socket.emit({ setupComplete: {} });
    expect(harness.session.snapshot().status).toBe("live");
    harness.session.stop();
  });

  it("three_failed_reconnects_mark_the_session_failed", async () => {
    const harness = createHarness();
    void harness.session.start();
    await flushMicrotasks();

    harness.sockets[0].open();
    harness.sockets[0].emitClose(1006);
    harness.advance(1000);
    await flushMicrotasks();
    harness.sockets[1].open();
    harness.sockets[1].emitClose(1006);
    harness.advance(2000);
    await flushMicrotasks();
    harness.sockets[2].open();
    harness.sockets[2].emitClose(1006);
    harness.advance(4000);
    await flushMicrotasks();
    expect(harness.sockets).toHaveLength(4);

    harness.sockets[3].open();
    harness.sockets[3].emitClose(1006);
    harness.advance(30_000);
    await flushMicrotasks();

    expect(harness.sockets).toHaveLength(4);
    expect(harness.states).toContain("failed");
    harness.session.stop();
  });

  it("start_after_failed_retries_the_full_backoff_again", async () => {
    const harness = createHarness();
    void harness.session.start();
    await flushMicrotasks();
    for (let round = 0; round < 4; round += 1) {
      harness.sockets[round].open();
      harness.sockets[round].emitClose(1006);
      harness.advance([1000, 2000, 4000, 0][round]);
      await flushMicrotasks();
    }
    expect(harness.states).toContain("failed");
    expect(harness.sockets).toHaveLength(4);

    void harness.session.start();
    await flushMicrotasks();
    expect(harness.sockets).toHaveLength(5);

    harness.sockets[4].open();
    harness.sockets[4].emitClose(1006);
    harness.advance(999);
    await flushMicrotasks();
    expect(harness.sockets).toHaveLength(5);
    harness.advance(1);
    await flushMicrotasks();
    expect(harness.sockets).toHaveLength(6);

    harness.sockets[5].open();
    harness.sockets[5].emitClose(1006);
    harness.advance(2000);
    await flushMicrotasks();
    expect(harness.sockets).toHaveLength(7);

    harness.sockets[6].open();
    harness.sockets[6].emitClose(1006);
    harness.advance(4000);
    await flushMicrotasks();
    expect(harness.sockets).toHaveLength(8);
    harness.session.stop();
  });

  it("start_after_stop_fetches_a_new_token_and_sends_empty_setup", async () => {
    const harness = createHarness();
    void harness.session.start();
    const first = await openSocket(harness, 0);
    first.emit({ sessionResumptionUpdate: { newHandle: "handle-1", resumable: true } });

    harness.session.stop();
    void harness.session.start();
    await flushMicrotasks();

    expect(harness.fetchToken).toHaveBeenCalledTimes(2);
    const second = harness.sockets[1];
    second.open();
    expect(second.sent).toContain(JSON.stringify({ setup: {} }));
    harness.session.stop();
  });

  it("rejected_handle_fetches_new_token_and_sends_empty_setup", async () => {
    const harness = createHarness();
    void harness.session.start();
    const first = await openSocket(harness, 0);
    first.emit({ sessionResumptionUpdate: { newHandle: "handle-1", resumable: true } });
    first.emit({ goAway: { timeLeft: "1s" } });
    await flushMicrotasks();
    const second = harness.sockets[1];
    second.open();
    expect(second.sent).toContain(
      JSON.stringify({ setup: { sessionResumption: { handle: "handle-1" } } }),
    );

    second.emitClose(1008);
    harness.advance(1000);
    await flushMicrotasks();

    expect(harness.fetchToken).toHaveBeenCalledTimes(2);
    const third = harness.sockets[2];
    third.open();
    expect(third.sent).toContain(JSON.stringify({ setup: {} }));
    harness.session.stop();
  });

  it("expired_token_on_handle_reconnect_sends_no_handle", async () => {
    const harness = createHarness();
    void harness.session.start();
    const first = await openSocket(harness, 0);
    first.emit({ sessionResumptionUpdate: { newHandle: "handle-1", resumable: true } });

    harness.setNow(1_000_000 + 31 * 60_000);
    first.emit({ goAway: { timeLeft: "1s" } });
    await flushMicrotasks();

    expect(harness.fetchToken).toHaveBeenCalledTimes(2);
    const second = harness.sockets[1];
    second.open();
    expect(second.sent).toContain(JSON.stringify({ setup: {} }));
    harness.session.stop();
  });

  it("expiry_triggers_a_fresh_token_on_reconnect", async () => {
    const harness = createHarness();
    void harness.session.start();
    const first = await openSocket(harness, 0);
    first.emit({ sessionResumptionUpdate: { newHandle: "handle-1", resumable: true } });

    harness.setNow(1_000_000 + 31 * 60_000);
    first.emit({ goAway: { timeLeft: "1s" } });
    await flushMicrotasks();

    expect(harness.fetchToken).toHaveBeenCalledTimes(2);
    harness.session.stop();
  });
});

describe("live session turn mapping", () => {
  it("Turn_mapping", async () => {
    const harness = createHarness();
    void harness.session.start();
    const socket = await openSocket(harness, 0);

    // Two model turns before the answer merge into one question.
    socket.emit({ serverContent: { outputTranscription: { text: "First part. " } } });
    socket.emit({ serverContent: { turnComplete: true } });
    socket.emit({ serverContent: { outputTranscription: { text: "Second part." } } });
    socket.emit({ serverContent: { turnComplete: true } });
    await flushMicrotasks();

    expect(harness.batches).toHaveLength(2);
    expect(harness.batches[0].segments).toMatchObject([
      { turnIndex: 1, direction: "output", sequence: 1, text: "First part. ", final: true },
    ]);
    expect(harness.batches[1].segments).toMatchObject([
      { turnIndex: 1, direction: "output", sequence: 2, text: "Second part.", final: true },
    ]);

    // Two candidate bursts before the model replies stay one answer.
    socket.emit({ serverContent: { inputTranscription: { text: "First burst. " } } });
    socket.emit({ serverContent: { inputTranscription: { text: "Second burst." } } });
    socket.emit({ serverContent: { outputTranscription: { text: "Next question?" } } });
    await flushMicrotasks();

    const answerBatch = harness.batches[2];
    expect(answerBatch.segments).toMatchObject([
      { turnIndex: 1, direction: "input", sequence: 1, text: "First burst. Second burst.", final: true },
    ]);

    // The next turn starts at index 2.
    socket.emit({ serverContent: { turnComplete: true } });
    await flushMicrotasks();
    expect(harness.batches[3].segments).toMatchObject([
      { turnIndex: 2, direction: "output", sequence: 1, text: "Next question?", final: true },
    ]);

    harness.session.stop();
  });

  it("Turn_index_seeds_from_transcript", () => {
    expect(seedTurnIndex([])).toBe(1);
    expect(seedTurnIndex([{ sequence: 3, answeredAt: null }])).toBe(3);
    expect(seedTurnIndex([{ sequence: 3, answeredAt: "2026-12-13T00:00:00Z" }])).toBe(4);
  });

  it("Queue_flush_before_transition", async () => {
    const harness = createHarness({ initialTurnIndex: 2 });
    void harness.session.start();
    const socket = await openSocket(harness, 0);

    socket.emit({ serverContent: { inputTranscription: { text: "Pending answer." } } });
    await harness.session.flush();

    expect(harness.batches).toHaveLength(1);
    expect(harness.batches[0].segments).toMatchObject([
      { turnIndex: 2, direction: "input", sequence: 1, text: "Pending answer.", final: true },
    ]);

    // An accepted batch is not re-sent.
    await harness.session.flush();
    expect(harness.batches).toHaveLength(1);
    harness.session.stop();
  });

  it("failed_post_keeps_segment_for_flush_and_delivers_it_once", async () => {
    const delivered: string[] = [];
    let attempts = 0;
    const harness = createHarness({
      postBatchImpl: async (batch) => {
        attempts += 1;
        if (attempts === 1) throw Object.assign(new Error("boom"), { status: 500 });
        for (const segment of batch.segments) delivered.push(segment.segmentId);
      },
    });
    void harness.session.start();
    const socket = await openSocket(harness, 0);

    socket.emit({ serverContent: { outputTranscription: { text: "Question?" } } });
    socket.emit({ serverContent: { turnComplete: true } });
    await flushMicrotasks();
    expect(attempts).toBe(1);

    await harness.session.flush();
    await flushMicrotasks();

    expect(delivered).toHaveLength(1);
    expect(delivered[0]).toBe(harness.batches[0].segments[0].segmentId);
    harness.session.stop();
  });

  it("failed_post_keeps_usage_counts_until_a_post_succeeds", async () => {
    const recorded: { inputTokens: number; outputTokens: number }[] = [];
    let attempts = 0;
    const harness = createHarness({
      postBatchImpl: async (batch) => {
        attempts += 1;
        if (attempts === 1) throw Object.assign(new Error("boom"), { status: 500 });
        if (batch.usage) recorded.push({ inputTokens: batch.usage.inputTokens, outputTokens: batch.usage.outputTokens });
      },
    });
    void harness.session.start();
    const socket = await openSocket(harness, 0);

    socket.emit({ usageMetadata: { promptTokenCount: 10, responseTokenCount: 4 } });
    socket.emit({ serverContent: { outputTranscription: { text: "Question?" } } });
    socket.emit({ serverContent: { turnComplete: true } });
    await flushMicrotasks();

    expect(harness.session.snapshot().pendingUsage).toEqual({ inputTokens: 10, outputTokens: 4 });

    await harness.session.flush();
    await harness.session.flush();

    expect(recorded).toEqual([{ inputTokens: 10, outputTokens: 4 }]);
    expect(harness.session.snapshot().pendingUsage).toEqual({ inputTokens: 0, outputTokens: 0 });
    harness.session.stop();
  });

  it("held_reply_lands_in_next_turn_after_failed_finalize_retries", async () => {
    let attempts = 0;
    const harness = createHarness({
      postBatchImpl: async () => {
        attempts += 1;
        if (attempts === 2) throw Object.assign(new Error("boom"), { status: 500 });
      },
    });
    void harness.session.start();
    const socket = await openSocket(harness, 0);

    socket.emit({ serverContent: { outputTranscription: { text: "Question one?" } } });
    socket.emit({ serverContent: { turnComplete: true } });
    await flushMicrotasks();
    socket.emit({ serverContent: { inputTranscription: { text: "My answer." } } });
    socket.emit({ serverContent: { outputTranscription: { text: "Next question head" } } });
    await flushMicrotasks();

    // The reply was held, not merged into the first question.
    const firstQuestionBatches = harness.batches.filter((batch) =>
      batch.segments.some((segment) => segment.direction === "output" && segment.turnIndex === 1),
    );
    expect(firstQuestionBatches.every((batch) =>
      batch.segments.every((segment) => !segment.text.includes("Next question head")),
    )).toBe(true);

    await harness.session.flush();
    socket.emit({ serverContent: { turnComplete: true } });
    await flushMicrotasks();

    const answerBatch = harness.batches.find((batch) =>
      batch.segments.some((segment) => segment.direction === "input"),
    );
    expect(answerBatch?.segments).toMatchObject([
      { turnIndex: 1, direction: "input", text: "My answer.", final: true },
    ]);
    const nextQuestionBatch = harness.batches.find((batch) =>
      batch.segments.some((segment) => segment.direction === "output" && segment.turnIndex === 2),
    );
    expect(nextQuestionBatch?.segments).toMatchObject([
      { turnIndex: 2, direction: "output", text: "Next question head", final: true },
    ]);
    harness.session.stop();
  });

  it("409_batch_discarded_when_inactive", async () => {
    const harness = createHarness({
      postBatchImpl: async () => {
        throw Object.assign(new Error("conflict"), { status: 409 });
      },
    });
    void harness.session.start();
    const socket = await openSocket(harness, 0);

    socket.emit({ serverContent: { outputTranscription: { text: "Question?" } } });
    socket.emit({ serverContent: { turnComplete: true } });
    await flushMicrotasks();
    expect(harness.batches).toHaveLength(1);

    await harness.session.flush();
    expect(harness.batches).toHaveLength(1);
    harness.session.stop();
  });

  it("flush_rejects_on_a_non_conflict_failure_and_keeps_the_batch", async () => {
    const delivered: string[] = [];
    let attempts = 0;
    const harness = createHarness({
      postBatchImpl: async (batch) => {
        attempts += 1;
        if (attempts === 1) throw Object.assign(new Error("boom"), { status: 500 });
        for (const segment of batch.segments) delivered.push(segment.text);
      },
    });
    void harness.session.start();
    const socket = await openSocket(harness, 0);

    socket.emit({ serverContent: { inputTranscription: { text: "Last answer." } } });
    await flushMicrotasks();

    await expect(harness.session.flush()).rejects.toThrow("boom");
    expect(delivered).toEqual([]);

    // The failed batch stays queued, so a later flush delivers it exactly once.
    await harness.session.flush();
    expect(delivered).toEqual(["Last answer."]);
    harness.session.stop();
  });
});

describe("live session steering and audio", () => {
  it("sends_the_steering_note_as_background_context", async () => {
    const harness = createHarness();
    void harness.session.start();
    const socket = await openSocket(harness, 0);

    harness.session.sendSteeringNote("Next topic: Caching.");
    await flushMicrotasks();

    const sent = socket.sent.map((line) => JSON.parse(line) as Record<string, unknown>);
    expect(sent).toContainEqual({
      clientContent: {
        turns: [{ role: "user", parts: [{ text: "Next topic: Caching." }] }],
        turnComplete: false,
      },
    });
    harness.session.stop();
  });

  it("combined_content_and_usage_message_dispatches_both", async () => {
    const harness = createHarness();
    void harness.session.start();
    const socket = await openSocket(harness, 0);

    socket.emit({
      serverContent: { outputTranscription: { text: "Question?" } },
      usageMetadata: { promptTokenCount: 9, responseTokenCount: 3 },
    });
    socket.emit({ serverContent: { turnComplete: true } });
    await flushMicrotasks();

    expect(harness.batches[0].segments).toMatchObject([
      { turnIndex: 1, direction: "output", text: "Question?", final: true },
    ]);
    expect(harness.batches[0].usage).toMatchObject({ inputTokens: 9, outputTokens: 3 });
    harness.session.stop();
  });

  it("interrupted_keeps_the_partial_question_buffer", async () => {
    const harness = createHarness();
    void harness.session.start();
    const socket = await openSocket(harness, 0);

    socket.emit({ serverContent: { outputTranscription: { text: "Tell me about " } } });
    socket.emit({ serverContent: { interrupted: true } });
    await flushMicrotasks();
    expect(harness.stopped).toBe(1);

    socket.emit({ serverContent: { outputTranscription: { text: "caching." } } });
    socket.emit({ serverContent: { turnComplete: true } });
    await flushMicrotasks();

    expect(harness.batches).toHaveLength(1);
    expect(harness.batches[0].segments).toMatchObject([
      { turnIndex: 1, direction: "output", sequence: 1, text: "Tell me about caching.", final: true },
    ]);
    harness.session.stop();
  });

  it("plays_audio_and_stops_on_interrupted", async () => {
    const harness = createHarness();
    void harness.session.start();
    const socket = await openSocket(harness, 0);

    socket.emit({ serverContent: { modelTurn: { parts: [{ inlineData: { data: "AAAA" } }] } } });
    await flushMicrotasks();
    expect(harness.played).toEqual(["AAAA"]);

    socket.emit({ serverContent: { interrupted: true } });
    await flushMicrotasks();
    expect(harness.stopped).toBe(1);
    harness.session.stop();
  });
});
