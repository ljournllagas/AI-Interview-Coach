import {
  initialLiveState,
  parseLiveMessage,
  parseLiveMessages,
  reduceLive,
  type LiveState,
} from "./protocol";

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
}

export interface LiveSessionOptions {
  createSocket: (url: string) => LiveSocket;
  now: () => number;
  fetchToken: () => Promise<LiveTokenLike>;
  postBatch: (batch: SegmentBatch) => Promise<void>;
  playAudio: (base64: string) => void;
  stopAudio: () => void;
  schedule?: (fn: () => void, ms: number) => unknown;
  unschedule?: (handle: unknown) => void;
  idGen?: () => string;
  initialTurnIndex?: number;
}

export interface LiveSession {
  start(): Promise<void>;
  stop(): void;
  setMuted(muted: boolean): void;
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

  let state: LiveState = initialLiveState(options.initialTurnIndex ?? 1);
  // The session owns its turn counter; the reducer's counters are display state only.
  let turnIndex = options.initialTurnIndex ?? 1;
  let status: LiveSessionStatus = "idle";
  let muted = false;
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
    return { ...state, turnIndex, pendingUsage: { ...state.pendingUsage }, status, muted };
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
    try {
      await options.postBatch({ segments, ...(usage ? { usage } : {}) });
    } catch (caught) {
      const statusCode = (caught as { status?: unknown } | null)?.status;
      if (statusCode === 409) {
        // The interview is no longer active; the batch is discarded for good.
        clearUsage();
        return;
      }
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

    if (event.audioBase64) options.playAudio(event.audioBase64);
    if (event.interrupted) {
      // Interrupted only stops playback; the partial question stays buffered.
      options.stopAudio();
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
    if (event.inputText) {
      ensureUtterance("input").text += event.inputText;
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
    }

    maybePostPartial(now);
  }

  function sendSteeringNoteNow(text: string) {
    socket?.send(
      JSON.stringify({
        clientContent: {
          turns: [{ role: "user", parts: [{ text }] }],
          turnComplete: false,
        },
      }),
    );
  }

  function flushSteeringNotes() {
    while (pendingSteeringNotes.length > 0) {
      const note = pendingSteeringNotes.shift();
      if (note) sendSteeringNoteNow(note);
    }
  }

  async function ensureToken(allowReuse: boolean, epoch: number): Promise<boolean> {
    if (allowReuse && token && options.now() < token.expiresAt) return true;
    let fetched: LiveTokenLike;
    try {
      fetched = await options.fetchToken();
    } catch {
      return false;
    }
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
    // Only a handle-resumed reconnect may reuse a token that already started a session.
    const canReuseToken =
      viaHandle &&
      tokenSessionStarted &&
      token !== null &&
      options.now() < token.expiresAt &&
      state.handle !== null;
    usedHandleOnConnect = canReuseToken;
    if (!(await ensureToken(canReuseToken, epoch))) {
      if (isCurrentAttempt(epoch)) scheduleReconnect();
      return;
    }
    if (!isCurrentAttempt(epoch)) return;
    if (!usedHandleOnConnect && state.handle !== null) {
      state = { ...state, handle: null };
    }
    tokenSessionStarted = true;

    setupComplete = false;
    const current = options.createSocket(token!.websocketUrl);
    socket = current;

    current.onopen = () => {
      if (socket !== current || stopped) return;
      current.send(
        JSON.stringify(
          usedHandleOnConnect && state.handle
            ? { setup: { sessionResumption: { handle: state.handle } } }
            : { setup: {} },
        ),
      );
      clearSetupTimer();
      setupTimer = schedule(() => {
        setupTimer = null;
        if (socket !== current || stopped || setupComplete) return;
        socket = null;
        current.close();
        handleClose();
      }, SETUP_TIMEOUT_MS);
    };
    current.onmessage = (message) => {
      if (socket !== current || stopped) return;
      void handleMessage(message.data);
    };
    current.onclose = () => {
      if (socket !== current || stopped) return;
      socket = null;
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
      if (state !== before) emit();

      if (event.type === "setup") {
        setupComplete = true;
        failures = 0;
        clearSetupTimer();
        setStatus("live");
        flushSteeringNotes();
      } else if (event.type === "goAway") {
        reconnectNow();
      } else if (event.type === "server-content") {
        // Serialize content handling so a burst still being posted cannot absorb the next chunk.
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
      setStatus("failed");
      return;
    }
    const delay = BACKOFF_MS[failures];
    failures += 1;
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
