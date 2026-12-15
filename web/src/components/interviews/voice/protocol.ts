/** Gemini Live message parsing and the pure session-state reducer. */

export type LiveEvent =
  | { type: "setup" }
  | {
      type: "server-content";
      audioBase64?: string;
      inputText?: string;
      outputText?: string;
      turnComplete?: boolean;
      interrupted?: boolean;
      generationComplete?: boolean;
    }
  | { type: "resumption"; handle: string }
  | { type: "goAway"; timeLeftMs: number | null }
  | { type: "usage"; inputTokens: number; outputTokens: number }
  | { type: "closed"; code: number; reason: string }
  | { type: "unknown" };

export interface LiveState {
  speaking: boolean;
  questionText: string;
  answerText: string;
  handle: string | null;
  goAwayMs: number | null;
  pendingUsage: { inputTokens: number; outputTokens: number };
  turnIndex: number;
  questionPosted: boolean;
}

export function initialLiveState(turnIndex = 1): LiveState {
  return {
    speaking: false,
    questionText: "",
    answerText: "",
    handle: null,
    goAwayMs: null,
    pendingUsage: { inputTokens: 0, outputTokens: 0 },
    turnIndex,
    questionPosted: false,
  };
}

type JsonRecord = Record<string, unknown>;

function record(value: unknown): JsonRecord {
  return value !== null && typeof value === "object" ? (value as JsonRecord) : {};
}

function parseGoAwayMs(value: unknown): number | null {
  if (typeof value === "number") return value;
  if (typeof value !== "string") return null;
  const seconds = Number.parseFloat(value);
  return Number.isNaN(seconds) ? null : Math.round(seconds * 1000);
}

export function parseLiveMessages(raw: string | ArrayBuffer): LiveEvent[] {
  const text = typeof raw === "string" ? raw : new TextDecoder().decode(raw);
  if (text.trim() === "{}" || text.trim() === "") return [{ type: "unknown" }];

  let root: JsonRecord;
  try {
    root = record(JSON.parse(text) as unknown);
  } catch {
    return [{ type: "unknown" }];
  }

  const events: LiveEvent[] = [];
  if ("setupComplete" in root) events.push({ type: "setup" });

  const content = record(root.serverContent);
  if (Object.keys(content).length > 0) {
    const input = record(content.inputTranscription);
    const output = record(content.outputTranscription);
    const modelTurn = record(content.modelTurn);
    const parts = Array.isArray(modelTurn.parts) ? modelTurn.parts : [];
    let audioBase64: string | undefined;
    for (const part of parts) {
      const data = record(record(part).inlineData).data;
      if (typeof data === "string") audioBase64 = data;
    }

    events.push({
      type: "server-content",
      audioBase64,
      inputText: typeof input.text === "string" ? input.text : undefined,
      outputText: typeof output.text === "string" ? output.text : undefined,
      turnComplete: content.turnComplete === true ? true : undefined,
      interrupted: content.interrupted === true ? true : undefined,
      generationComplete: content.generationComplete === true ? true : undefined,
    });
  }

  const resumption = record(root.sessionResumptionUpdate);
  if (typeof resumption.newHandle === "string") {
    events.push({ type: "resumption", handle: resumption.newHandle });
  }

  const usage = record(root.usageMetadata);
  if (Object.keys(usage).length > 0) {
    events.push({
      type: "usage",
      inputTokens: typeof usage.promptTokenCount === "number" ? usage.promptTokenCount : 0,
      outputTokens: typeof usage.responseTokenCount === "number" ? usage.responseTokenCount : 0,
    });
  }

  // goAway sits at the top level of the server message, next to serverContent.
  if ("goAway" in root) {
    events.push({ type: "goAway", timeLeftMs: parseGoAwayMs(record(root.goAway).timeLeft) });
  }

  return events.length > 0 ? events : [{ type: "unknown" }];
}

export function parseLiveMessage(raw: string | ArrayBuffer): LiveEvent {
  return parseLiveMessages(raw)[0] ?? { type: "unknown" };
}

export function reduceLive(state: LiveState, event: LiveEvent): LiveState {
  switch (event.type) {
    case "server-content": {
      let next: LiveState = {
        ...state,
        questionText: state.questionText + (event.outputText ?? ""),
        answerText: state.answerText + (event.inputText ?? ""),
      };
      if (event.outputText || event.audioBase64) next = { ...next, speaking: true };
      if (event.interrupted) next = { ...next, speaking: false };
      if (event.turnComplete) {
        if (next.questionText && next.answerText) {
          next = {
            ...next,
            speaking: false,
            questionText: "",
            answerText: "",
            turnIndex: next.turnIndex + 1,
            questionPosted: false,
          };
        } else if (next.questionText) {
          next = { ...next, speaking: false, questionText: "", questionPosted: true };
        } else {
          // A bare turnComplete carrying only a pending answer ends the candidate's burst; it finalizes nothing.
          next = { ...next, speaking: false };
        }
      }
      return next;
    }
    case "resumption":
      return { ...state, handle: event.handle };
    case "goAway":
      return { ...state, goAwayMs: event.timeLeftMs };
    case "usage":
      return {
        ...state,
        pendingUsage: {
          inputTokens: state.pendingUsage.inputTokens + event.inputTokens,
          outputTokens: state.pendingUsage.outputTokens + event.outputTokens,
        },
      };
    default:
      return state;
  }
}
