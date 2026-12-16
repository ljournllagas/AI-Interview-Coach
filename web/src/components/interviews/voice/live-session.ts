import {
  initialLiveState,
  parseLiveMessage,
  parseLiveMessages,
  reduceLive,
  type LiveState,
} from "./protocol";
import {
  voiceErrorFields,
  type VoiceEventFields,
  type VoiceEventLevel,
} from "./voice-telemetry";

/** The socket surface the session needs; the voice room adapts a real WebSocket to it. */
export interface LiveSocket {
  send(data: string): void;
  close(): void;
  onopen: (() => void) | null;
  onmessage: ((event: { data: unknown }) => void) | null;
  onclose: ((event: { code: number; reason?: string }) => void) | null;
}

export interface LiveTokenLike {
  token: string;
  websocketUrl: string;
  expiresAt: number;
}

export interface SegmentBatchItem {
  segmentId: string;
  turnIndex: number;
  direction: "input" | "output";
  sequence: number;
  text: string;
  final: boolean;
}

export interface SegmentBatch {
  segments: SegmentBatchItem[];
  usage?: { usageId: string; inputTokens: number; outputTokens: number };
}

export type LiveSessionStatus =
  | "idle"
  | "connecting"
  | "live"
  | "reconnecting"
  | "muted-wait"
  | "failed"
  | "stopped";

export interface LiveSessionSnapshot extends LiveState {
  status: LiveSessionStatus;
  muted: boolean;
  awaitingResponse: boolean;
  interviewComplete: boolean;
}

export interface LiveSessionOptions {
  createSocket: (url: string) => LiveSocket;
  now: () => number;
  fetchToken: (connectionId: string, attempt: number) => Promise<LiveTokenLike>;
  postBatch: (batch: SegmentBatch) => Promise<void>;
  playAudio: (base64: string) => void;
  stopAudio: () => void;
  schedule?: (fn: () => void, ms: number) => unknown;
  unschedule?: (handle: unknown) => void;
  idGen?: () => string;
  newConnectionId?: () => string;
  initialTurnIndex?: number;
  emit?: (event: string, fields?: VoiceEventFields, level?: VoiceEventLevel) => void;
}

export interface LiveSession {
  start(): Promise<void>;
  stop(): void;
  setMuted(muted: boolean): void;
  finishAnswer(): void;
  sendSteeringNote(text: string): void;
  flush(): Promise<void>;
  onStateChange(listener: (state: LiveSessionSnapshot) => void): void;
  snapshot(): LiveSessionSnapshot;
}

/** Reload/resume seeding: where the next spoken turn belongs in the saved transcript. */
export function seedTurnIndex(turns: { sequence: number; answeredAt: string | null }[]): number {
  const newest = turns[turns.length - 1];
  if (!newest) return 1;
  return newest.answeredAt ? newest.sequence + 1 : newest.sequence;
}

/** Detects the interviewer's closing sentence so the client can complete the interview. */
export function isInterviewCompleteText(text: string): boolean {
  const normalized = text
    .toLowerCase()
    .replace(/['\u2019]/g, "")
    .replace(/[^a-z0-9]+/g, " ")
    .trim();
  return (
    /\bour interview is (?:now )?complete\b/.test(normalized) ||
    /\bthe interview is (?:now )?complete\b/.test(normalized) ||
    /\b(?:this|that) concludes (?:our|the) interview\b/.test(normalized) ||
    /\b(?:we have|weve) covered all (?:of )?(?:our|the) topics\b/.test(normalized) ||
    /\b(?:we are|were) done with (?:our|the) interview\b/.test(normalized)
  );
}

const BACKOFF_MS = [1000, 2000, 4000];
const PARTIAL_INTERVAL_MS = 15_000;
const SETUP_TIMEOUT_MS = 15_000;

interface Utterance {
  segmentId: string;
  sequence: number;
  text: string;
}

export function createLiveSession(options: LiveSessionOptions): LiveSession {
  const schedule = options.schedule ?? ((fn: () => void, ms: number) => setTimeout(fn, ms));
  const unschedule = options.unschedule ?? ((handle: unknown) => clearTimeout(handle as ReturnType<typeof setTimeout>));
  const idGen = options.idGen ?? (() => crypto.randomUUID());
  const newConnectionId = options.newConnectionId ?? (() => crypto.randomUUID());
  const report = (event: string, fields: VoiceEventFields = {}, level: VoiceEventLevel = "info") => {
    options.emit?.(event, fields, level);
  };

  let state: LiveState = initialLiveState(options.initialTurnIndex ?? 1);
  // The session owns its turn counter; the reducer's counters are display state only.
  let turnIndex = options.initialTurnIndex ?? 1;
  let status: LiveSessionStatus = "idle";
  let muted = false;
  let awaitingResponse = false;
  let interviewComplete = false;
  let outputTurnText = "";
  let stopped = false;
  let socket: LiveSocket | null = null;
  let token: LiveTokenLike | null = null;
  let tokenSessionStarted = false;
  let setupComplete = false;
  let usedHandleOnConnect = false;
  let failures = 0;
  let retryHandle: unknown = null;
  let setupTimer: unknown = null;
  let connectEpoch = 0;
  let connectionId: string | null = null;
  let connectionAttempt = 0;
  let setupStartedAt: number | null = null;
  const listeners: ((state: LiveSessionSnapshot) => void)[] = [];

  let outputUtterance: Utterance | null = null;
  let inputUtterance: Utterance | null = null;
  let outputSequence = 0;
  let inputSequence = 0;
  let outputPostedThisTurn = false;
  let lastPartialAt: number | null = null;
  const pendingSteeringNotes: string[] = [];
  let heldOutputText = "";
  let contentQueue: Promise<void> = Promise.resolve();

  function snapshot(): LiveSessionSnapshot {
    return {
      ...state,
      turnIndex,
      pendingUsage: { ...state.pendingUsage },
      status,
      muted,
      awaitingResponse,
      interviewComplete,
    };
  }

  function emit() {
    const snap = snapshot();
    for (const listener of listeners) listener(snap);
  }

  function setStatus(next: LiveSessionStatus) {
    status = next;
    emit();
  }

  function ensureUtterance(
    kind: "input" | "output",
  ): Utterance {
    if (kind === "output") {
      outputUtterance ??= { segmentId: idGen(), sequence: ++outputSequence, text: "" };
      return outputUtterance;
    }
    inputUtterance ??= { segmentId: idGen(), sequence: ++inputSequence, text: "" };
    return inputUtterance;
  }

  function segmentFor(utterance: Utterance, direction: "input" | "output", final: boolean): SegmentBatchItem {
    return {
      segmentId: utterance.segmentId,
      turnIndex,
      direction,
      sequence: utterance.sequence,
      text: utterance.text,
      final,
    };
  }

  let pendingUsageId: string | null = null;

  function usagePayload(): SegmentBatch["usage"] {
    if (state.pendingUsage.inputTokens === 0 && state.pendingUsage.outputTokens === 0) return undefined;
    pendingUsageId ??= idGen();
    return {
      usageId: pendingUsageId,
      inputTokens: state.pendingUsage.inputTokens,
      outputTokens: state.pendingUsage.outputTokens,
    };
  }

  function clearUsage(): void {
    pendingUsageId = null;
    state = { ...state, pendingUsage: { inputTokens: 0, outputTokens: 0 } };
  }

  async function post(segments: SegmentBatchItem[]): Promise<void> {
    if (segments.length === 0) return;
    const usage = usagePayload();
    const startedAt = options.now();
    const batchFields: VoiceEventFields = {
      connectionId: connectionId ?? undefined,
      attempt: connectionAttempt,
      turnIndex: segments[0]?.turnIndex,
      segmentId: segments[0]?.segmentId,
      usageId: usage?.usageId,
      segmentCount: segments.length,
      finalCount: segments.filter((segment) => segment.final).length,
    };
    report("voice.client.transcript.posting", batchFields);
    try {
      await options.postBatch({ segments, ...(usage ? { usage } : {}) });
      report("voice.client.transcript.posted", {
        ...batchFields,
        latencyMs: options.now() - startedAt,
      });
    } catch (caught) {
      const statusCode = (caught as { status?: unknown } | null)?.status;
      if (statusCode === 409) {
        // The interview is no longer active; the batch is discarded for good.
        report(
          "voice.client.transcript.post_failed",
          { ...batchFields, status: 409, reason: "inactive" },
          "warning",
        );
        clearUsage();
        return;
      }
      report(
        "voice.client.transcript.post_failed",
        {
          ...batchFields,
          latencyMs: options.now() - startedAt,
          ...voiceErrorFields(caught),
        },
        "warning",
      );
      // Other failures keep the utterance and usage for the next flush/retry.
      throw caught;
    }
    clearUsage();
  }

  function maybePostPartial(now: number) {
    if (lastPartialAt === null) {
      lastPartialAt = now;
      return;
    }
    if (now - lastPartialAt < PARTIAL_INTERVAL_MS) return;
    const pending: SegmentBatchItem[] = [];
    if (outputUtterance && outputUtterance.text) pending.push(segmentFor(outputUtterance, "output", false));
    if (inputUtterance && inputUtterance.text) pending.push(segmentFor(inputUtterance, "input", false));
    if (pending.length === 0) return;
    lastPartialAt = now;
    void post(pending).catch(() => undefined);
  }

  // A throwing call surfaces the delivery failure; callers mid-conversation keep the batch instead.
  async function finalizeOutput(rethrow = false): Promise<void> {
    if (!outputUtterance || !outputUtterance.text) return;
    const segment = segmentFor(outputUtterance, "output", true);
    try {
      await post([segment]);
    } catch (caught) {
      if (rethrow) throw caught;
      return;
    }
    outputUtterance = null;
    outputPostedThisTurn = true;
  }

  async function finalizeInput(rethrow = false): Promise<boolean> {
    if (!inputUtterance || !inputUtterance.text) return true;
    const segments: SegmentBatchItem[] = [];
    if (outputUtterance && outputUtterance.text) {
      segments.push(segmentFor(outputUtterance, "output", true));
    }
    segments.push(segmentFor(inputUtterance, "input", true));
    try {
      await post(segments);
    } catch (caught) {
      if (rethrow) throw caught;
      return false;
    }
    outputUtterance = null;
    inputUtterance = null;
    turnIndex += 1;
    outputSequence = 0;
    inputSequence = 0;
    outputPostedThisTurn = false;
    emit();
    return true;
  }

  function drainHeldOutput(): void {
    if (!heldOutputText) return;
    ensureUtterance("output").text += heldOutputText;
    heldOutputText = "";
  }

  async function handleServerContent(event: Extract<ReturnType<typeof parseLiveMessage>, { type: "server-content" }>) {
    const now = options.now();

    if (event.outputText) {
      outputTurnText += event.outputText;
      if (!interviewComplete && isInterviewCompleteText(outputTurnText)) {
        interviewComplete = true;
        emit();
      }
    }
    if (event.inputText) {
      ensureUtterance("input").text += event.inputText;
    }
    if (event.outputText) {
      if (heldOutputText || (inputUtterance?.text && outputPostedThisTurn)) {
        // The model replied: the candidate's answer is complete. Until that post lands,
        // the reply is held so it cannot merge into the current turn's question.
        if (await finalizeInput()) {
          drainHeldOutput();
          ensureUtterance("output").text += event.outputText;
        } else {
          heldOutputText += event.outputText;
        }
      } else {
        ensureUtterance("output").text += event.outputText;
      }
    }

    if (event.turnComplete) {
      if (inputUtterance?.text && !outputUtterance?.text && outputPostedThisTurn) {
        // A bare turnComplete with only a pending answer is not the model reply yet.
      } else if (inputUtterance?.text) {
        if (await finalizeInput()) drainHeldOutput();
        if (outputUtterance?.text) await finalizeOutput();
      } else if (outputUtterance?.text) {
        await finalizeOutput();
      }
      outputTurnText = "";
    }

    maybePostPartial(now);
  }

  function sendSteeringNoteNow(text: string) {
    if (!socket) return;
    socket.send(
      JSON.stringify({
        clientContent: {
          turns: [{ role: "user", parts: [{ text }] }],
          turnComplete: false,
        },
      }),
    );
    report("voice.client.steering.sent", {
      connectionId: connectionId ?? undefined,
      attempt: connectionAttempt,
      steeringLength: text.length,
    });
  }

  function flushSteeringNotes() {
    while (pendingSteeringNotes.length > 0) {
      const note = pendingSteeringNotes.shift();
      if (note) sendSteeringNoteNow(note);
    }
  }

  function sendKickoff(): void {
    if (!socket || !setupComplete) return;
    const kickoff =
      (options.initialTurnIndex ?? 1) > 1
        ? "Continue the interview now and ask your next question."
        : "Begin the interview now and ask your first question.";
    socket.send(
      JSON.stringify({
        clientContent: {
          turns: [{ role: "user", parts: [{ text: kickoff }] }],
          turnComplete: true,
        },
      }),
    );
    report("voice.client.kickoff.sent", {
      connectionId: connectionId ?? undefined,
      attempt: connectionAttempt,
      turnIndex: options.initialTurnIndex ?? 1,
    });
  }

  async function ensureToken(
    allowReuse: boolean,
    epoch: number,
    attemptConnectionId: string,
    attempt: number,
  ): Promise<boolean> {
    if (allowReuse && token && options.now() < token.expiresAt) return true;
    const startedAt = options.now();
    report("voice.client.token.requested", { connectionId: attemptConnectionId, attempt });
    let fetched: LiveTokenLike;
    try {
      fetched = await options.fetchToken(attemptConnectionId, attempt);
    } catch (caught) {
      report(
        "voice.client.token.failed",
        {
          connectionId: attemptConnectionId,
          attempt,
          latencyMs: options.now() - startedAt,
          ...voiceErrorFields(caught),
        },
        "warning",
      );
      return false;
    }
    report("voice.client.token.received", {
      connectionId: attemptConnectionId,
      attempt,
      latencyMs: options.now() - startedAt,
    });
    // A mute, stop or newer connect superseded this attempt while the token was in flight.
    if (!isCurrentAttempt(epoch)) return false;
    token = fetched;
    tokenSessionStarted = false;
    return true;
  }

  function isCurrentAttempt(epoch: number): boolean {
    return epoch === connectEpoch && !stopped && !muted;
  }

  function cancelReconnect() {
    if (retryHandle !== null) {
      unschedule(retryHandle);
      retryHandle = null;
    }
  }

  function clearSetupTimer() {
    if (setupTimer !== null) {
      unschedule(setupTimer);
      setupTimer = null;
    }
  }

  async function connect(viaHandle: boolean): Promise<void> {
    if (stopped || muted) return;
    const epoch = ++connectEpoch;
    connectionAttempt += 1;
    const attempt = connectionAttempt;
    const attemptConnectionId = newConnectionId();
    connectionId = attemptConnectionId;
    // Only a handle-resumed reconnect may reuse a token that already started a session.
    const canReuseToken =
      viaHandle &&
      tokenSessionStarted &&
      token !== null &&
      options.now() < token.expiresAt &&
      state.handle !== null;
    usedHandleOnConnect = canReuseToken;
    if (!(await ensureToken(canReuseToken, epoch, attemptConnectionId, attempt))) {
      if (isCurrentAttempt(epoch)) scheduleReconnect();
      return;
    }
    if (!isCurrentAttempt(epoch)) return;
    if (!usedHandleOnConnect && state.handle !== null) {
      state = { ...state, handle: null };
    }
    tokenSessionStarted = true;

    setupComplete = false;
    report("voice.client.socket.opening", {
      connectionId: attemptConnectionId,
      attempt,
      resumed: usedHandleOnConnect && !!state.handle,
    });
    const current = options.createSocket(token!.websocketUrl);
    socket = current;

    current.onopen = () => {
      if (socket !== current || stopped) return;
      const resumed = usedHandleOnConnect && !!state.handle;
      report("voice.client.socket.opened", {
        connectionId: attemptConnectionId,
        attempt,
        resumed,
      });
      current.send(
        JSON.stringify(
          resumed && state.handle
            ? { setup: { sessionResumption: { handle: state.handle } } }
            : { setup: {} },
        ),
      );
      setupStartedAt = options.now();
      report("voice.client.setup.sent", {
        connectionId: attemptConnectionId,
        attempt,
        resumed,
      });
      clearSetupTimer();
      setupTimer = schedule(() => {
        setupTimer = null;
        if (socket !== current || stopped || setupComplete) return;
        report(
          "voice.client.setup.failed",
          {
            connectionId: attemptConnectionId,
            attempt,
            reason: "timeout",
            latencyMs: setupStartedAt === null ? undefined : options.now() - setupStartedAt,
          },
          "warning",
        );
        socket = null;
        current.close();
        handleClose();
      }, SETUP_TIMEOUT_MS);
    };
    current.onmessage = (message) => {
      if (socket !== current || stopped) return;
      void handleMessage(message.data);
    };
    current.onclose = (close) => {
      if (socket !== current || stopped) return;
      socket = null;
      report(
        "voice.client.socket.closed",
        {
          connectionId: attemptConnectionId,
          attempt,
          closeCode: close.code,
          reason: close.reason || undefined,
          setupComplete,
        },
        close.code === 1000 ? "info" : "warning",
      );
      clearSetupTimer();
      handleClose();
    };
  }

  async function handleMessage(data: unknown) {
    const raw =
      typeof data === "string"
        ? data
        : data instanceof ArrayBuffer
          ? new TextDecoder().decode(data)
          : typeof Blob !== "undefined" && data instanceof Blob
            ? await data.text()
            : String(data ?? "");
    for (const event of parseLiveMessages(raw)) {
      const before = state;
      state = reduceLive(state, event);
      let changed = state !== before;
      if (
        awaitingResponse &&
        event.type === "server-content" &&
        (event.outputText || event.audioBase64 || event.turnComplete || event.interrupted)
      ) {
        awaitingResponse = false;
        changed = true;
      }
      if (changed) emit();

      if (event.type === "setup") {
        setupComplete = true;
        failures = 0;
        clearSetupTimer();
        report("voice.client.setup.completed", {
          connectionId: connectionId ?? undefined,
          attempt: connectionAttempt,
          setupComplete: true,
          latencyMs: setupStartedAt === null ? undefined : options.now() - setupStartedAt,
        });
        setStatus("live");
        flushSteeringNotes();
        // A locked Live session stays silent until the client sends a turn; resumptions continue on their own.
        if (!usedHandleOnConnect) sendKickoff();
      } else if (event.type === "resumption") {
        report("voice.client.resumption.updated", {
          connectionId: connectionId ?? undefined,
          attempt: connectionAttempt,
          hasHandle: true,
        });
      } else if (event.type === "goAway") {
        report("voice.client.go_away", {
          connectionId: connectionId ?? undefined,
          attempt: connectionAttempt,
          timeLeftMs: event.timeLeftMs ?? undefined,
        });
        reconnectNow();
      } else if (event.type === "server-content") {
        // Playback must never wait behind a transcript POST; persistence handling stays ordered.
        if (event.audioBase64) options.playAudio(event.audioBase64);
        if (event.interrupted) options.stopAudio();
        contentQueue = contentQueue.then(() => handleServerContent(event));
        await contentQueue;
      }
    }
  }

  function reconnectNow() {
    const current = socket;
    socket = null;
    current?.close();
    clearSetupTimer();
    cancelReconnect();
    failures = 0;
    setStatus("reconnecting");
    void connect(true);
  }

  function scheduleReconnect() {
    if (stopped) return;
    if (failures >= BACKOFF_MS.length) {
      report(
        "voice.client.session.failed",
        {
          connectionId: connectionId ?? undefined,
          attempt: connectionAttempt,
          failures,
        },
        "error",
      );
      setStatus("failed");
      return;
    }
    const delay = BACKOFF_MS[failures];
    failures += 1;
    report(
      "voice.client.reconnect.scheduled",
      {
        connectionId: connectionId ?? undefined,
        attempt: connectionAttempt,
        delayMs: delay,
        failures,
      },
      "warning",
    );
    setStatus("reconnecting");
    retryHandle = schedule(() => {
      retryHandle = null;
      void connect(true);
    }, delay);
  }

  function handleClose() {
    if (usedHandleOnConnect && !setupComplete) {
      // The handle was rejected; the next attempt starts a fresh session.
      state = { ...state, handle: null };
    }
    if (muted) {
      setStatus("muted-wait");
      return;
    }
    scheduleReconnect();
  }

  async function flush(): Promise<void> {
    await finalizeOutput(true);
    await finalizeInput(true);
    drainHeldOutput();
  }

  return {
    async start() {
      stopped = false;
      failures = 0;
      awaitingResponse = false;
      interviewComplete = false;
      outputTurnText = "";
      connectionAttempt = 0;
      connectionId = null;
      setupStartedAt = null;
      if (muted) {
        setStatus("muted-wait");
        return;
      }
      setStatus("connecting");
      await connect(false);
    },
    stop() {
      stopped = true;
      connectEpoch += 1;
      token = null;
      tokenSessionStarted = false;
      awaitingResponse = false;
      outputTurnText = "";
      state = { ...state, handle: null };
      clearSetupTimer();
      cancelReconnect();
      socket?.close();
      socket = null;
      setStatus("stopped");
    },
    setMuted(next: boolean) {
      muted = next;
      emit();
      if (next) {
        // A pending token fetch or armed retry must not connect a muted session.
        connectEpoch += 1;
        clearSetupTimer();
        cancelReconnect();
        const current = socket;
        socket = null;
        current?.close();
        if (status === "live" || status === "connecting" || status === "reconnecting") {
          setStatus("muted-wait");
        }
        return;
      }
      if (!next && status === "muted-wait" && !stopped) {
        failures = 0;
        setStatus("reconnecting");
        void connect(true);
      }
    },
    finishAnswer() {
      if (stopped || muted || !socket || !setupComplete || awaitingResponse || state.speaking) {
        return;
      }

      awaitingResponse = true;
      socket.send(JSON.stringify({ realtimeInput: { audioStreamEnd: true } }));
      report("voice.client.answer.submitted", {
        connectionId: connectionId ?? undefined,
        attempt: connectionAttempt,
        turnIndex,
      });
      emit();
    },
    sendSteeringNote(text: string) {
      if (socket && setupComplete) {
        sendSteeringNoteNow(text);
      } else {
        pendingSteeringNotes.push(text);
      }
    },
    flush,
    onStateChange(listener) {
      listeners.push(listener);
    },
    snapshot,
  };
}
