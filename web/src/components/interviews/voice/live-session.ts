import {
  initialLiveState,
  parseLiveMessage,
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
  let setupComplete = false;
  let usedHandleOnConnect = false;
  let failures = 0;
  let retryHandle: unknown = null;
  const listeners: ((state: LiveSessionSnapshot) => void)[] = [];

  let outputUtterance: Utterance | null = null;
  let inputUtterance: Utterance | null = null;
  let outputSequence = 0;
  let inputSequence = 0;
  let outputPostedThisTurn = false;
  let lastPartialAt: number | null = null;
  const pendingSteeringNotes: string[] = [];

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

  function usagePayload(): SegmentBatch["usage"] {
    if (state.pendingUsage.inputTokens === 0 && state.pendingUsage.outputTokens === 0) return undefined;
    const usage = {
      usageId: idGen(),
      inputTokens: state.pendingUsage.inputTokens,
      outputTokens: state.pendingUsage.outputTokens,
    };
    state = { ...state, pendingUsage: { inputTokens: 0, outputTokens: 0 } };
    return usage;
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
        return;
      }
      // Other failures keep nothing queued: the caller (flush/pause) will retry via the next batch trigger.
      throw caught;
    }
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

  async function finalizeOutput(): Promise<void> {
    if (!outputUtterance || !outputUtterance.text) return;
    const segment = segmentFor(outputUtterance, "output", true);
    outputUtterance = null;
    outputPostedThisTurn = true;
    await post([segment]);
  }

  async function finalizeInput(): Promise<void> {
    if (!inputUtterance || !inputUtterance.text) return;
    const segments: SegmentBatchItem[] = [];
    if (outputUtterance && outputUtterance.text) {
      segments.push(segmentFor(outputUtterance, "output", true));
      outputUtterance = null;
      outputPostedThisTurn = true;
    }
    segments.push(segmentFor(inputUtterance, "input", true));
    inputUtterance = null;
    await post(segments);
    turnIndex += 1;
    outputSequence = 0;
    inputSequence = 0;
    outputPostedThisTurn = false;
    emit();
  }

  async function handleServerContent(event: Extract<ReturnType<typeof parseLiveMessage>, { type: "server-content" }>) {
    const now = options.now();

    if (event.audioBase64) options.playAudio(event.audioBase64);
    if (event.interrupted) {
      options.stopAudio();
      outputUtterance = null;
    }

    if (event.outputText) {
      if (inputUtterance?.text && outputPostedThisTurn) {
        // The model replied: the candidate's answer is complete.
        await finalizeInput();
      }
      ensureUtterance("output").text += event.outputText;
    }
    if (event.inputText) {
      ensureUtterance("input").text += event.inputText;
    }

    if (event.turnComplete) {
      if (inputUtterance?.text && !outputUtterance?.text && outputPostedThisTurn) {
        // A bare turnComplete with only a pending answer is not the model reply yet.
      } else if (inputUtterance?.text) {
        await finalizeInput();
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

  async function ensureToken(): Promise<boolean> {
    if (token && options.now() < token.expiresAt) return true;
    try {
      token = await options.fetchToken();
      return true;
    } catch {
      return false;
    }
  }

  async function connect(viaHandle: boolean): Promise<void> {
    if (stopped) return;
    if (!(await ensureToken())) {
      scheduleReconnect();
      return;
    }
    if (stopped) return;

    setupComplete = false;
    usedHandleOnConnect = viaHandle && state.handle !== null;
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
    };
    current.onmessage = (message) => {
      if (socket !== current || stopped) return;
      void handleMessage(message.data);
    };
    current.onclose = (event) => {
      if (socket !== current || stopped) return;
      socket = null;
      handleClose(event.code);
    };
  }

  async function handleMessage(data: unknown) {
    const raw = typeof data === "string" ? data : data instanceof ArrayBuffer ? data : String(data ?? "");
    const event = parseLiveMessage(raw);
    const before = state;
    state = reduceLive(state, event);
    if (state !== before) emit();

    if (event.type === "setup") {
      setupComplete = true;
      failures = 0;
      setStatus("live");
      flushSteeringNotes();
      return;
    }
    if (event.type === "goAway") {
      reconnectNow();
      return;
    }
    if (event.type === "server-content") {
      await handleServerContent(event);
    }
  }

  function reconnectNow() {
    const current = socket;
    socket = null;
    current?.close();
    if (retryHandle !== null) {
      unschedule(retryHandle);
      retryHandle = null;
    }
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

  function handleClose(code: number) {
    if (usedHandleOnConnect && !setupComplete) {
      // The handle was rejected; the next attempt starts a fresh session.
      state = { ...state, handle: null };
    }
    if (code === 1008 && muted) {
      setStatus("muted-wait");
      return;
    }
    scheduleReconnect();
  }

  async function flush(): Promise<void> {
    try {
      await finalizeOutput();
    } catch {
      // The batch stays unposted; the next flush trigger retries the utterance.
    }
    if (inputUtterance?.text) {
      const utterance = inputUtterance;
      inputUtterance = null;
      const segments = [segmentFor(utterance, "input", true)];
      try {
        await post(segments);
        turnIndex += 1;
        outputSequence = 0;
        inputSequence = 0;
        outputPostedThisTurn = false;
      } catch {
        inputUtterance = utterance;
      }
    }
  }

  return {
    async start() {
      stopped = false;
      setStatus("connecting");
      await connect(false);
    },
    stop() {
      stopped = true;
      if (retryHandle !== null) {
        unschedule(retryHandle);
        retryHandle = null;
      }
      socket?.close();
      socket = null;
      setStatus("stopped");
    },
    setMuted(next: boolean) {
      muted = next;
      emit();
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
