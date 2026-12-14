import { describe, expect, it } from "vitest";

import {
  initialLiveState,
  parseLiveMessage,
  parseLiveMessages,
  reduceLive,
  type LiveState,
} from "./protocol";

function apply(state: LiveState, raw: string): LiveState {
  return reduceLive(state, parseLiveMessage(raw));
}

describe("protocol", () => {
  it("output_chunk_appends_text_and_turn_complete_clears_speaking", () => {
    let state = initialLiveState();
    state = apply(state, JSON.stringify({ serverContent: { outputTranscription: { text: "Hello " } } }));
    state = apply(state, JSON.stringify({ serverContent: { outputTranscription: { text: "there" } } }));

    expect(state.questionText).toBe("Hello there");
    expect(state.speaking).toBe(true);

    state = apply(state, JSON.stringify({ serverContent: { turnComplete: true } }));

    expect(state.speaking).toBe(false);
    expect(state.questionPosted).toBe(true);
  });

  it("input_chunk_appends_answer_text", () => {
    let state = initialLiveState();
    state = apply(state, JSON.stringify({ serverContent: { inputTranscription: { text: "My answer" } } }));

    expect(state.answerText).toBe("My answer");
  });

  it("interrupted_stops_speaking_and_finalises_nothing", () => {
    let state = initialLiveState();
    state = apply(state, JSON.stringify({ serverContent: { outputTranscription: { text: "Hi" } } }));
    state = apply(state, JSON.stringify({ serverContent: { interrupted: true } }));

    expect(state.speaking).toBe(false);
    expect(state.questionText).toBe("Hi");
    expect(state.questionPosted).toBe(false);
  });

  it("bare_turn_complete_with_only_a_pending_answer_keeps_the_answer", () => {
    let state = initialLiveState();
    state = apply(state, JSON.stringify({ serverContent: { inputTranscription: { text: "First burst. " } } }));
    state = apply(state, JSON.stringify({ serverContent: { turnComplete: true } }));

    expect(state.answerText).toBe("First burst. ");
    expect(state.turnIndex).toBe(1);

    state = apply(state, JSON.stringify({ serverContent: { inputTranscription: { text: "Second burst." } } }));
    expect(state.answerText).toBe("First burst. Second burst.");

    state = apply(state, JSON.stringify({ serverContent: { outputTranscription: { text: "Next question?" } } }));
    state = apply(state, JSON.stringify({ serverContent: { turnComplete: true } }));

    expect(state.answerText).toBe("");
    expect(state.questionText).toBe("");
    expect(state.turnIndex).toBe(2);
  });

  it("go_away_stores_time_left", () => {
    const state = apply(initialLiveState(), JSON.stringify({ goAway: { timeLeft: "12.5s" } }));

    expect(state.goAwayMs).toBe(12500);
  });

  it("a_message_with_only_go_away_yields_one_go_away_event", () => {
    const events = parseLiveMessages(JSON.stringify({ goAway: { timeLeft: "1s" } }));

    expect(events).toEqual([{ type: "goAway", timeLeftMs: 1000 }]);
  });

  it("combined_content_and_go_away_yield_both_events_once", () => {
    const events = parseLiveMessages(
      JSON.stringify({
        serverContent: { inputTranscription: { text: "Answer" } },
        goAway: { timeLeft: "2s" },
      }),
    );

    expect(events.map((event) => event.type)).toEqual(["server-content", "goAway"]);
    expect(events.filter((event) => event.type === "goAway")).toHaveLength(1);
  });

  it("resumption_replaces_handle_and_setup_is_an_event", () => {
    const setup = parseLiveMessage(JSON.stringify({ setupComplete: {} }));
    expect(setup.type).toBe("setup");

    let state = initialLiveState();
    state = apply(state, JSON.stringify({ sessionResumptionUpdate: { newHandle: "h1", resumable: true } }));
    state = apply(state, JSON.stringify({ sessionResumptionUpdate: { newHandle: "h2", resumable: true } }));

    expect(state.handle).toBe("h2");
  });

  it("usage_accumulates", () => {
    let state = initialLiveState();
    state = apply(state, JSON.stringify({ usageMetadata: { promptTokenCount: 10, responseTokenCount: 4 } }));
    state = apply(state, JSON.stringify({ usageMetadata: { promptTokenCount: 5, responseTokenCount: 6 } }));

    expect(state.pendingUsage).toEqual({ inputTokens: 15, outputTokens: 10 });
  });

  it("combined_content_and_usage_yield_both_events", () => {
    const events = parseLiveMessages(
      JSON.stringify({
        serverContent: { outputTranscription: { text: "Hi" } },
        usageMetadata: { promptTokenCount: 3, responseTokenCount: 2 },
      }),
    );

    expect(events.map((event) => event.type)).toEqual(["server-content", "usage"]);
    expect(events[0]).toMatchObject({ type: "server-content", outputText: "Hi" });
    expect(events[1]).toMatchObject({ type: "usage", inputTokens: 3, outputTokens: 2 });
  });

  it("combined_resumption_and_content_yield_both_events", () => {
    const events = parseLiveMessages(
      JSON.stringify({
        sessionResumptionUpdate: { newHandle: "h9", resumable: true },
        serverContent: { inputTranscription: { text: "Answer" } },
      }),
    );

    expect(events.map((event) => event.type)).toEqual(["server-content", "resumption"]);
  });

  it("combined_go_away_and_usage_yield_both_events", () => {
    const events = parseLiveMessages(
      JSON.stringify({
        goAway: { timeLeft: "5s" },
        usageMetadata: { promptTokenCount: 7, responseTokenCount: 1 },
      }),
    );

    expect(events.map((event) => event.type)).toEqual(["usage", "goAway"]);
  });

  it("empty_message_leaves_state_unchanged", () => {
    const before = apply(
      initialLiveState(),
      JSON.stringify({ serverContent: { outputTranscription: { text: "Hi" } } }),
    );
    const after = apply(before, "{}");

    expect(after).toEqual(before);
  });
});
