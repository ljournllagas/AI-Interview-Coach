# Voice Plain Language, Cost and Feature Enhancements Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first - it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Make interview questions and report narrative plain-language, trim repeated prompt context to cut token cost, and stop streaming silent/hidden-tab microphone audio to cut Live cost while adding candidate request controls.

**Architecture:** A shared `PlainLanguageRules` constant feeds the four existing prompt builders; stored prompt versions bump so traces stay accurate. `InterviewPrompts` caps historical transcript excerpts and the shared document-analysis budget before fencing. A pure `mic-gate` helper drives a silence/hidden-tab check in `VoiceRoom` before frames are sent on the Live socket. Documentation records the decisions.

**Tech Stack:** .NET 10, xUnit v3, Next.js 16 + React, Vitest + RTL, Web Audio API.

**Spec:** `docs/superpowers/specs/2026-12-16-voice-plain-language-cost-enhancements-design.md`

**Branch:** voice-interview-enhancements (from main) - final review MERGE_BASE: git merge-base main HEAD (if origin/main exists and main is behind it, use origin/main)

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says - append or strike, confirmed with the user - and commit as `spec(voice-plain-language): rulings reconciled - <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with the full "Rulings I made" list in the commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- **No contract change:** no API route/body, database schema, consent notice, budget reservation rule or turn materialization change; existing stored interviews and plans keep their stored versions.
- **Prompt versions:** `VoicePrompts.PromptVersion = "voice-live-2"`, `InterviewPlanner.PromptVersion = "interview-turn-3"`, `EvaluationPrompts.PromptVersion = "answer-eval-2"`, `ReportPrompts.PromptVersion = "report-2"`.
- **Plain-language constants:** `PlainLanguageRules.AskRules` and `PlainLanguageRules.FeedbackRules` must not contain the whole-word tokens `rubric`, `weight`, `score`, `plan`, or any directive note.
- **Voice rules ordering:** candidate-control and learning-hint lines go after the competency lines and before the summary fence; learning hint appears only when `input.Interview.Mode == InterviewModes.Learning`.
- **Trimming caps:** `InterviewPrompts.MaxTranscriptQuestionCharacters = 500`, `MaxTranscriptAnswerCharacters = 800`, `MaxAnalysisTotalCharacters = 2500`, `AnalysisCharacterLimit = 2000`, `TranscriptTurnLimit = 20`. Truncation of a value longer than `limit` returns `value[..(limit - 1)] + "…"` (U+2026), exactly `limit` characters. The `"Document analysis:"` header lines do not count toward the analysis budget. `NewAnswer` is included in full; the transcript copy of the newest turn is still capped. `ReportPrompts` stays untrimmed.
- **Mic gate:** `MIC_GATE_RMS_THRESHOLD = 0.012`, `MIC_GATE_HOLD_MS = 2000`; `lastVoiceAt` starts at `Number.NEGATIVE_INFINITY`; voice means `frameRms(samples) > threshold`; `reset()` restores `Number.NEGATIVE_INFINITY`. `VoiceRoom` feeds the downsampled `down` frame, resets the gate on capture start and stop, reuses `MIC_GATE_RMS_THRESHOLD` for the activity indicator, suppresses sends while `document.hidden`, and does not increment `audioFramesSent` for unsent frames.
- **Testing:** .NET unit tests run with `dotnet test tests/InterviewCoach.UnitTests/InterviewCoach.UnitTests.csproj`; web tests from `web/` with `npx vitest run <paths>`, then `npx tsc --noEmit` and `npx eslint src/components/interviews/voice`. Every code change ships with its tests in the same commit.

## Review Focus

Each line has a test in the task that owns it.

1. Voice instruction carries candidate-control rules, learning-only hint, and preserves the closing fence on truncation (Task 1, `VoicePromptsTests`).
2. Historical transcript answers/questions and document analyses are capped exactly and the newest answer stays full (Task 2, `InterviewPromptsTests`).
3. Silent frames are dropped and loud frames resume immediately across the 2000 ms hold window (Task 3, `mic-gate.test.ts`).
4. Hidden tab suppresses microphone sends without closing or reconnecting the socket (Task 3, `voice-room.test.tsx`).
5. Stored prompt versions match the new version constants (Task 1, `VoicePromptsTests`, `EvaluationPromptsTests`, `ReportPromptsTests`, `InterviewPlannerTests`), and docs carry no stale old version references (Task 4 Step 6 grep).

---

### Task 1: Plain-language rules, prompt versions and voice controls

**Covers:** R1, R2, R4 (prompt constants and assertions), R6 (plain-language/version tests)

**Files:**
- Create: `src/InterviewCoach.Infrastructure/Interviews/PlainLanguageRules.cs`
- Modify: `src/InterviewCoach.Infrastructure/Interviews/VoicePrompts.cs`
- Modify: `src/InterviewCoach.Infrastructure/Interviews/InterviewService.cs`
- Modify: `src/InterviewCoach.Infrastructure/Interviews/InterviewPrompts.cs`
- Modify: `src/InterviewCoach.Infrastructure/Interviews/EvaluationPrompts.cs`
- Modify: `src/InterviewCoach.Infrastructure/Interviews/ReportPrompts.cs`
- Modify: `src/InterviewCoach.Application/Interviews/InterviewPlanner.cs`
- Test: `tests/InterviewCoach.UnitTests/Interviews/PlainLanguageRulesTests.cs` (new)
- Test: `tests/InterviewCoach.UnitTests/Interviews/VoicePromptsTests.cs`
- Test: `tests/InterviewCoach.UnitTests/Interviews/InterviewPromptsTests.cs`
- Test: `tests/InterviewCoach.UnitTests/Interviews/EvaluationPromptsTests.cs`
- Test: `tests/InterviewCoach.UnitTests/Interviews/ReportPromptsTests.cs` (new)
- Test: `tests/InterviewCoach.UnitTests/Interviews/InterviewPlannerTests.cs` (literal at line 435)
- Test: `tests/InterviewCoach.IntegrationTests/Interviews/InterviewVoiceCreateTests.cs` (line 35)
- Test: `tests/InterviewCoach.IntegrationTests/Interviews/EvaluationTests.cs` (line 34)
- Test: `tests/InterviewCoach.IntegrationTests/Interviews/ReportTests.cs` (line 43)

**Interfaces:**
- `namespace InterviewCoach.Infrastructure.Interviews; public static class PlainLanguageRules` with `public const string AskRules` and `public const string FeedbackRules`.
- `VoicePrompts.PromptVersion = "voice-live-2"`; `InterviewPlanner.PromptVersion = "interview-turn-3"`; `EvaluationPrompts.PromptVersion = "answer-eval-2"`; `ReportPrompts.PromptVersion = "report-2"`.
- `VoicePrompts.SystemInstruction(VoicePromptInput input)` adds `PlainLanguageRules.AskRules` and the candidate-control rule before the fresh-session summary block; adds the learning-hint sentence only when `input.Interview.Mode == InterviewModes.Learning`.

**Global Constraints for this task:** plain-language constants and ordering rules from Global Constraints apply.

- [ ] **Step 1: Write failing unit tests.**

Create `tests/InterviewCoach.UnitTests/Interviews/PlainLanguageRulesTests.cs`:

```csharp
using System.Text.RegularExpressions;
using InterviewCoach.Infrastructure.Interviews;

namespace InterviewCoach.UnitTests.Interviews;

public sealed class PlainLanguageRulesTests
{
    [Theory]
    [InlineData("rubric")]
    [InlineData("weight")]
    [InlineData("score")]
    [InlineData("plan")]
    public void Rules_do_not_contain_forbidden_whole_words(string word)
    {
        var pattern = new Regex($@"\b{Regex.Escape(word)}\b", RegexOptions.IgnoreCase);
        Assert.DoesNotMatch(pattern, PlainLanguageRules.AskRules);
        Assert.DoesNotMatch(pattern, PlainLanguageRules.FeedbackRules);
    }

    [Fact]
    public void Rules_state_short_sentences_active_voice_and_common_words()
    {
        Assert.Contains("20 words", PlainLanguageRules.AskRules);
        Assert.Contains("active voice", PlainLanguageRules.AskRules);
        Assert.Contains("one question", PlainLanguageRules.AskRules);
        Assert.Contains("20 words", PlainLanguageRules.FeedbackRules);
        Assert.Contains("active voice", PlainLanguageRules.FeedbackRules);
    }
}
```

Add to `VoicePromptsTests`:

```csharp
[Fact]
public void Instruction_uses_plain_language_and_candidate_controls()
{
    var instruction = VoicePrompts.SystemInstruction(Input());

    Assert.Contains(PlainLanguageRules.AskRules, instruction);
    Assert.Contains("repeat", instruction);
    Assert.Contains("simpler", instruction);
    Assert.Contains("slow down", instruction);
    Assert.Contains("skip", instruction);
    Assert.Equal("voice-live-2", VoicePrompts.PromptVersion);
}

[Fact]
public void Learning_mode_adds_a_hint_rule_and_interview_mode_does_not()
{
    var learning = VoicePrompts.SystemInstruction(Input(mode: InterviewModes.Learning));
    var interview = VoicePrompts.SystemInstruction(Input(mode: InterviewModes.Interview));

    Assert.Contains("short hint", learning);
    Assert.DoesNotContain("short hint", interview);
    Assert.Contains("repeat", interview);
}
```

Extend the `Input` helper in `VoicePromptsTests` with `string mode = InterviewModes.Learning` and set `Mode = mode` on the interview.

Add to `InterviewPromptsTests`:

```csharp
[Fact]
public void System_instruction_includes_plain_language_rules()
{
    Assert.Contains(PlainLanguageRules.AskRules, InterviewPrompts.SystemInstruction);
}
```

Add to `EvaluationPromptsTests`:

```csharp
[Fact]
public void Prompt_requires_plain_language_feedback_and_uses_the_new_version()
{
    var content = EvaluationPrompts.UserContent(Input());

    Assert.Contains(PlainLanguageRules.FeedbackRules, content);
    Assert.Equal("answer-eval-2", EvaluationPrompts.PromptVersion);
}
```

Create `tests/InterviewCoach.UnitTests/Interviews/ReportPromptsTests.cs`:

```csharp
using InterviewCoach.Application.Interviews;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.Interviews;

namespace InterviewCoach.UnitTests.Interviews;

public sealed class ReportPromptsTests
{
    [Fact]
    public void Prompt_requires_plain_language_narrative_and_uses_the_new_version()
    {
        var content = ReportPrompts.UserContent(new ReportPromptInput(
            Plan(),
            "mid",
            "mid",
            "interview",
            new RubricSnapshot(
                "r1",
                [
                    new RubricDimension(
                        "technical_accuracy",
                        "Technical Accuracy",
                        0.5m,
                        "A checkable technical claim.",
                        new Dictionary<string, string> { ["1-2"] = "Wrong." }),
                ],
                new HashSet<string>(["c0"], StringComparer.Ordinal)),
            [new ReportPromptTurn(1, "Question?", "Answer.", "c0", "concept")],
            []));

        Assert.Contains(PlainLanguageRules.FeedbackRules, content);
        Assert.Equal("report-2", ReportPrompts.PromptVersion);
    }

    private static InterviewPlan Plan() => new(
        "dotnet-backend-engineer",
        1,
        "r1",
        "mid",
        "mid",
        27,
        3,
        2,
        InterviewPlanner.PromptVersion,
        "test-reasoning",
        new Dictionary<string, decimal>(StringComparer.Ordinal) { ["concept"] = 0.5m },
        new PlanDifficulty("junior", "senior"),
        new AdaptationRules(3, 2),
        [
            new PlanCompetency("c0", "C Zero", 0.6m, 13, 4, "mid", "objective text", ["seed one"]),
        ]);
}
```

Update the literal assertions: `InterviewPlannerTests.cs` line 435 expects `"interview-turn-3"`; `InterviewVoiceCreateTests.cs` line 35 expects `"voice-live-2"`; `EvaluationTests.cs` line 34 expects `"answer-eval-2"`; `ReportTests.cs` line 43 expects `"report-2"`.

- [ ] **Step 2: Run tests to confirm red.**

Run: `dotnet test tests/InterviewCoach.UnitTests/InterviewCoach.UnitTests.csproj --filter "FullyQualifiedName~PlainLanguageRulesTests|FullyQualifiedName~VoicePromptsTests|FullyQualifiedName~InterviewPromptsTests|FullyQualifiedName~EvaluationPromptsTests|FullyQualifiedName~ReportPromptsTests|FullyQualifiedName~InterviewPlannerTests"`
Expected: FAIL on missing `PlainLanguageRules`, versions and assertions.

- [ ] **Step 3: Implement.**

Create `PlainLanguageRules.cs` with concise constants meeting the tests and Global Constraints, for example:

```csharp
namespace InterviewCoach.Infrastructure.Interviews;

public static class PlainLanguageRules
{
    public const string AskRules =
        "Use plain language: one idea per sentence, sentences of 20 words or fewer, active voice, present tense and common words. "
        + "No idioms, metaphors or cultural jokes. Use one word for one thing, and explain a technical term the first time you use it. "
        + "Ask one question per turn that the candidate can answer without reading other material.";

    public const string FeedbackRules =
        "Write in plain language: one idea per sentence, sentences of 20 words or fewer, active voice, present tense and common words. "
        + "Use concrete examples. Explain a technical term once the first time you use it. No idioms or metaphors.";
}
```

In `VoicePrompts.cs`:
- add `public const string PromptVersion = "voice-live-2";`
- after the competency loop and `Start with ...` line, append `PlainLanguageRules.AskRules`, then `"If the candidate asks you to repeat, say it simpler, slow down, or skip the current question, do that in the next reply."`, and when `input.Interview.Mode == InterviewModes.Learning` append `"In this learning interview, give a short hint when the candidate asks for one or is clearly blocked."`; keep the summary block last.
- In `InterviewService.cs` line 153 replace `"voice-live-1"` with `VoicePrompts.PromptVersion`.
- In `InterviewPrompts.cs` append `" " + PlainLanguageRules.AskRules` to `SystemInstruction`.
- In `EvaluationPrompts.cs` change `PromptVersion` to `"answer-eval-2"` and add a line in `UserContent` before `"Return only..."`: `builder.AppendLine(PlainLanguageRules.FeedbackRules + " Apply these rules to the improved answer.");`.
- In `ReportPrompts.cs` change `PromptVersion` to `"report-2"` and add before `"Return only..."`: `builder.AppendLine(PlainLanguageRules.FeedbackRules + " Apply these rules to the report narrative.");`.
- In `InterviewPlanner.cs` line 8 change `PromptVersion` to `"interview-turn-3"`.

- [ ] **Step 4: Run tests.**

Run Step 2 command, then `dotnet test tests/InterviewCoach.UnitTests/InterviewCoach.UnitTests.csproj`.
Expected: PASS (existing tests included).

If Docker is available, run `dotnet test tests/InterviewCoach.IntegrationTests/InterviewCoach.IntegrationTests.csproj --filter "FullyQualifiedName~InterviewVoiceCreateTests|FullyQualifiedName~EvaluationTests|FullyQualifiedName~ReportTests"` and expect PASS; if the database harness cannot start, state that barrier and keep the unit result.

- [ ] **Step 5: Commit:** `feat(voice): add plain-language prompt rules and bump prompt versions (R1, R2, R4)`

---

### Task 2: Text interview prompt trimming

**Covers:** R3, R6 (trimming tests)

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Interviews/InterviewPrompts.cs`
- Test: `tests/InterviewCoach.UnitTests/Interviews/InterviewPromptsTests.cs`

**Interfaces:**
- Adds constants `MaxTranscriptQuestionCharacters = 500`, `MaxTranscriptAnswerCharacters = 800`, `MaxAnalysisTotalCharacters = 2500`.
- `InterviewPrompts.UserContent(TurnPromptInput input)` truncates each transcript question/answer and applies the shared analysis budget as fixed in Global Constraints.

**Global Constraints for this task:** trimming caps and truncation rule from Global Constraints apply; fences and `NewAnswer` behavior unchanged.

- [ ] **Step 1: Write failing tests.**

In `InterviewPromptsTests.cs`, replace `Document_analyses_are_truncated_to_two_thousand_characters` with:

```csharp
[Fact]
public void Document_analyses_are_truncated_to_two_thousand_characters()
{
    var analysis = new string('a', InterviewPrompts.AnalysisCharacterLimit) + "TAIL-MARKER";

    var content = InterviewPrompts.UserContent(Input(analyses: [analysis]));

    Assert.Contains(new string('a', InterviewPrompts.AnalysisCharacterLimit - 1) + "…", content);
    Assert.DoesNotContain("TAIL-MARKER", content);
}
```

Add:

```csharp
[Fact]
public void Transcript_questions_and_answers_are_capped_but_new_answer_stays_full()
{
    var longQuestion = new string('q', 900);
    var longAnswer = new string('a', 1500);
    var newAnswer = new string('n', 1500);
    var content = InterviewPrompts.UserContent(Input(
        turns: [new TurnPromptTurn(1, longQuestion, longAnswer)],
        newAnswer: newAnswer));

    Assert.Contains(new string('q', InterviewPrompts.MaxTranscriptQuestionCharacters - 1) + "…", content);
    Assert.Contains(new string('a', InterviewPrompts.MaxTranscriptAnswerCharacters - 1) + "…", content);
    Assert.DoesNotContain(new string('q', InterviewPrompts.MaxTranscriptQuestionCharacters), content);
    Assert.DoesNotContain(new string('a', InterviewPrompts.MaxTranscriptAnswerCharacters), content);
    Assert.Contains("New answer: " + newAnswer, content);
}

[Fact]
public void Document_analyses_share_a_total_budget_and_headers_are_not_counted()
{
    var first = new string('a', 2500);
    var second = new string('b', 2000);
    var content = InterviewPrompts.UserContent(Input(analyses: [first, second]));

    Assert.Contains(new string('a', InterviewPrompts.AnalysisCharacterLimit - 1) + "…", content);
    Assert.Contains(new string('b', InterviewPrompts.MaxAnalysisTotalCharacters - InterviewPrompts.AnalysisCharacterLimit - 1) + "…", content);
    Assert.Equal(2, Count(content, "Document analysis:"));
    Assert.DoesNotContain(new string('b', InterviewPrompts.MaxAnalysisTotalCharacters - InterviewPrompts.AnalysisCharacterLimit), content);
}

[Fact]
public void Analyses_after_the_total_budget_are_omitted()
{
    var first = new string('a', 2500);
    var second = new string('b', 2500);
    var content = InterviewPrompts.UserContent(Input(analyses: [first, second, "THIRD-ANALYSIS-MARKER"]));

    Assert.DoesNotContain("THIRD-ANALYSIS-MARKER", content);
}
```

Extend the `Input` helper with `string? newAnswer = null` and pass `newAnswer ?? "The newest answer."`.

- [ ] **Step 2: Run tests to confirm red.**

Run: `dotnet test tests/InterviewCoach.UnitTests/InterviewCoach.UnitTests.csproj --filter "FullyQualifiedName~InterviewPromptsTests"`
Expected: FAIL on caps and shared budget.

- [ ] **Step 3: Implement.**

In `InterviewPrompts.cs`:
- add the three constants;
- add `private static string Truncate(string value, int limit) => value.Length <= limit ? value : value[..(limit - 1)] + "…";`
- in the transcript loop use `Safe(Truncate(turn.Question, MaxTranscriptQuestionCharacters))` and `Safe(Truncate(turn.Answer, MaxTranscriptAnswerCharacters))` so truncation stays before fencing;
- replace per-analysis truncation with a running `remaining = MaxAnalysisTotalCharacters`: for each analysis, if `remaining <= 0` stop; `var capped = Truncate(analysis, Math.Min(AnalysisCharacterLimit, remaining)); remaining -= capped.Length;` and append the header + `Safe(capped)` so truncation happens before fencing. `NewAnswer` stays `Safe(input.NewAnswer)`.

- [ ] **Step 4: Run tests.**

Run Step 2 command, then `dotnet test tests/InterviewCoach.UnitTests/InterviewCoach.UnitTests.csproj`. Expected: PASS.

- [ ] **Step 5: Commit:** `feat(voice): cap text turn transcript and document analysis prompt context (R3)`

---

### Task 3: Microphone silence and hidden-tab gate

**Covers:** R5, R6 (mic gate tests)

**Files:**
- Create: `web/src/components/interviews/voice/mic-gate.ts`
- Test: `web/src/components/interviews/voice/mic-gate.test.ts` (new)
- Modify: `web/src/components/interviews/voice/voice-room.tsx`
- Test: `web/src/components/interviews/voice/voice-room.test.tsx`

**Interfaces:**
- `mic-gate.ts` exports `MIC_GATE_RMS_THRESHOLD = 0.012`, `MIC_GATE_HOLD_MS = 2000`, `frameRms(samples: Float32Array): number`, `createMicGate(holdMs?: number, threshold?: number): { shouldSend(samples: Float32Array, now: number): boolean; reset(): void }`.
- `VoiceRoom` imports `createMicGate` and `MIC_GATE_RMS_THRESHOLD`; gate lifecycle and send checks follow Global Constraints.

**Global Constraints for this task:** mic gate semantics, lifecycle and telemetry rules from Global Constraints apply.

- [ ] **Step 1: Write failing tests.**

Create `web/src/components/interviews/voice/mic-gate.test.ts`:

```ts
import { describe, expect, it } from "vitest";

import { MIC_GATE_HOLD_MS, MIC_GATE_RMS_THRESHOLD, createMicGate, frameRms } from "./mic-gate";

function frame(amplitude: number): Float32Array {
  return Float32Array.from({ length: 256 }, () => amplitude);
}

describe("mic gate", () => {
  it("drops silent frames before any voice frame is seen even with a tiny clock", () => {
    const gate = createMicGate();
    expect(MIC_GATE_RMS_THRESHOLD).toBe(0.012);
    expect(MIC_GATE_HOLD_MS).toBe(2000);
    expect(gate.shouldSend(frame(0), 0)).toBe(false);
    expect(gate.shouldSend(frame(0.01), 100)).toBe(false);
  });

  it("uses custom hold and threshold arguments when provided", () => {
    const gate = createMicGate(100, 0.2);
    expect(gate.shouldSend(frame(0.1), 1000)).toBe(false);
    expect(gate.shouldSend(frame(0.5), 1000)).toBe(true);
    expect(gate.shouldSend(frame(0), 1100)).toBe(true);
    expect(gate.shouldSend(frame(0), 1101)).toBe(false);
  });

  it("sends a loud frame and holds sending for the window", () => {
    const gate = createMicGate();
    expect(gate.shouldSend(frame(0.1), 1000)).toBe(true);
    expect(gate.shouldSend(frame(0), 1000 + MIC_GATE_HOLD_MS)).toBe(true);
    expect(gate.shouldSend(frame(0), 1000 + MIC_GATE_HOLD_MS + 1)).toBe(false);
  });

  it("resumes immediately on the next loud frame and reset clears the hold", () => {
    const gate = createMicGate();
    expect(gate.shouldSend(frame(0.1), 1000)).toBe(true);
    expect(gate.shouldSend(frame(0), 5000)).toBe(false);
    expect(gate.shouldSend(frame(0.1), 5001)).toBe(true);
    expect(gate.shouldSend(frame(0), 5001 + MIC_GATE_HOLD_MS)).toBe(true);
    gate.reset();
    expect(gate.shouldSend(frame(0), 5001 + MIC_GATE_HOLD_MS + 1)).toBe(false);
  });

  it("computes root mean square amplitude", () => {
    expect(frameRms(frame(0.5))).toBeCloseTo(0.5, 5);
    expect(frameRms(frame(0))).toBe(0);
  });
});
```

Update `voice-room.test.tsx`:
- add module-level `let workletNode: MockWorkletNode | null = null;` and a constructor `constructor() { workletNode = this; }` to `MockWorkletNode`;
- add a module-level WebSocket fake (reuse the shape from the existing `configures_the_live_socket_for_binary_arraybuffer_frames` test):

```ts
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
```

- add tests, each stubbing `WebSocket` with `vi.stubGlobal("WebSocket", FakeLiveSocket)` and `FakeLiveSocket.instances = []` inside `try { ... } finally { vi.unstubAllGlobals(); }`:
  - `silent_frames_are_not_sent_and_loud_frames_are`: render, await `fakeSession.start` called, `drive(snapshot({ status: "live" }))`, call `harness.options!.createSocket("wss://live.test/socket")`, send a silent frame `new Float32Array(256)` through `workletNode!.port.onmessage?.({ data: frame })`, assert zero `FakeLiveSocket.instances[0].send` calls; send a loud frame (`Float32Array.from({ length: 256 }, () => 0.5)`), assert `FakeLiveSocket.instances[0].send` was called once with a string containing `"realtimeInput"`;
  - `hold_window_keeps_short_pauses_then_drops_silence`: wrap the test in `try { ... } finally { nowSpy.mockRestore(); }`; create `const nowSpy = vi.spyOn(Date, "now").mockReturnValue(1000)`; send a loud frame (one send); send silence at the same time (second send, inside hold); call `nowSpy.mockReturnValue(1000 + 2000 + 1)` and send silence (no third send); call `nowSpy.mockReturnValue(3000)` and send a loud frame (third send, resumes immediately);
  - `hidden_tab_stops_microphone_sends`: create `const hiddenSpy = vi.spyOn(document, "hidden", "get").mockReturnValue(true)` and restore it in `finally`; send a loud frame, assert zero sends; call `hiddenSpy.mockReturnValue(false)`, send a loud frame, assert one send, and assert `FakeLiveSocket.instances[0].close` was not called;
  - `capture_restart_resets_the_gate`: render, await `fakeSession.start` called, `drive(snapshot({ status: "live" }))`, call `harness.options!.createSocket("wss://live.test/socket")`, `nowSpy = vi.spyOn(Date, "now").mockReturnValue(1000)` (restored in `finally`); send a loud frame (one send); click `Pause` and await `trackStop` called (capture stops and resets the gate); rerender into paused then active (`transcript({ status: "paused" })` then `transcript()`), await `getUserMedia` called twice, `drive(snapshot({ status: "live" }))`; send a silent frame and assert the send count is still one.
- add `import { MIC_GATE_HOLD_MS } from "./mic-gate";` for the hold constant used in the second test.

- [ ] **Step 2: Run tests to confirm red.**

From `web/`: `npx vitest run src/components/interviews/voice/mic-gate.test.ts src/components/interviews/voice/voice-room.test.tsx`
Expected: FAIL (module missing, sends not gated).

- [ ] **Step 3: Implement.**

Create `mic-gate.ts`:

```ts
export const MIC_GATE_RMS_THRESHOLD = 0.012;
export const MIC_GATE_HOLD_MS = 2000;

export function frameRms(samples: Float32Array): number {
  let sum = 0;
  for (let index = 0; index < samples.length; index += 1) {
    sum += samples[index] * samples[index];
  }
  return Math.sqrt(sum / Math.max(1, samples.length));
}

export interface MicGate {
  shouldSend(samples: Float32Array, now: number): boolean;
  reset(): void;
}

export function createMicGate(
  holdMs: number = MIC_GATE_HOLD_MS,
  threshold: number = MIC_GATE_RMS_THRESHOLD,
): MicGate {
  let lastVoiceAt = Number.NEGATIVE_INFINITY;
  return {
    shouldSend(samples, now) {
      if (frameRms(samples) > threshold) {
        lastVoiceAt = now;
        return true;
      }
      return now - lastVoiceAt <= holdMs;
    },
    reset() {
      lastVoiceAt = Number.NEGATIVE_INFINITY;
    },
  };
}
```

In `voice-room.tsx`:
- import `createMicGate, frameRms, MIC_GATE_RMS_THRESHOLD` from `./mic-gate`;
- add `const micGateRef = useRef(createMicGate());`;
- in `startMicCapture`, call `micGateRef.current.reset();` at the start of the function; in `stopMicCapture`, call `micGateRef.current.reset();` before returning;
- in the worklet handler keep the exact existing order: `if (mutedRef.current) return;`, downsample `const down = ...`, `if (!socketRef.current || pauseMicSendingRef.current) return;`, `const now = Date.now();`, then the 250 ms activity indicator block using `const active = frameRms(down) > MIC_GATE_RMS_THRESHOLD;` (remove the duplicated RMS loop). Immediately after that activity block and immediately before `socketRef.current.send(...)`, add `if (document.hidden) return;` and `if (!micGateRef.current.shouldSend(down, now)) return;`. Keep `socketRef.current.send(...)` and increment `audioFramesSent` only after it.

- [ ] **Step 4: Run tests and static checks.**

From `web/`: `npx vitest run src/components/interviews/voice/mic-gate.test.ts src/components/interviews/voice/voice-room.test.tsx`, then `npx vitest run src/components/interviews/voice`, `npx tsc --noEmit`, `npx eslint src/components/interviews/voice`. Expected: PASS.

- [ ] **Step 5: Commit:** `feat(voice): gate silent and hidden-tab microphone audio (R5)`

---

### Task 4: Documentation reconciliation

**Covers:** R7, R6 (version docs grep)

**Files:**
- Modify: `docs/AI_INTERVIEWER_GUIDELINES.md`
- Modify: `docs/COST_MODEL.md`
- Modify: `docs/AI_INTEGRATION.md`
- Modify: `docs/API_SPEC.md`
- Modify: `docs/DECISION_LOG.md`

**Interfaces:** documentation only.

- [ ] **Step 1: Update `docs/AI_INTERVIEWER_GUIDELINES.md`.**

Add a "Plain language" subsection: one idea per sentence, at most 20 words, active voice, present tense, common words, one word for one thing, explain a technical term the first time, no idioms or metaphors, one question per turn. Add voice controls: repeat, say it simpler, slow down, or skip on request; in Learning Mode give a short hint on request or when clearly blocked. Keep the existing wording rules.

- [ ] **Step 2: Update `docs/COST_MODEL.md` §6.**

Add items: text turn prompts cap historical questions at 500 characters and answers at 800 characters, share a 2,500-character document-analysis budget, keep the newest answer full; the voice client stops sending microphone frames during long silence (2000 ms hold) and while the browser tab is hidden, reducing Live audio input tokens; prompt versions are bumped with the wording changes.

- [ ] **Step 3: Update `docs/AI_INTEGRATION.md`.**

Replace `report-1` with `report-2`, name `answer-eval-2` and `interview-turn-3`, and state that the interviewer prompts, improved answers and report narrative use plain-language rules.

- [ ] **Step 4: Update `docs/API_SPEC.md`.**

At §7 line 124 and §8 line 178 replace `voice-live-1` with `voice-live-2`; in the §8 instruction rule list add the plain-language, candidate-control (repeat/simpler/slow down/skip) and Learning-Mode short-hint rules. State the evaluation prompt version `answer-eval-2` and report prompt version `report-2` where report generation is described if named.

- [ ] **Step 5: Update `docs/DECISION_LOG.md`.**

Append rows:
- `| D-062 | Plain-language prompts | Interview questions, improved answers and report narrative use shared plain-language rules: sentences of at most 20 words, one idea per sentence, active voice, common words, one question per turn, explained technical terms, no idioms. Prompt versions bump to voice-live-2, interview-turn-3, answer-eval-2 and report-2; stored interviews keep their original versions. |`
- `| D-063 | Prompt context caps | Text turn prompts cap historical questions at 500 and answers at 800 characters and share a 2,500-character document-analysis budget; the newest answer stays in full and the report prompt stays untrimmed. |`
- `| D-064 | Microphone gate | The voice client sends microphone frames only while RMS is above 0.012 or within a 2000 ms hold after speech, and stops sending while the tab is hidden; no reconnect or server change is involved. |`

- [ ] **Step 6: Verify and commit.**

Run: `Select-String -Path docs\API_SPEC.md,docs\AI_INTEGRATION.md -Pattern "voice-live-1|answer-eval-1|report-1|interview-turn-2"` and expect no matches (the historical Phase 2 design/plan files keep their original shipped prompt version text and are not rewritten); run `dotnet test tests/InterviewCoach.UnitTests/InterviewCoach.UnitTests.csproj` and from `web/`: `npx vitest run src/components/interviews/voice`, `npx tsc --noEmit`. Expected: PASS.

Commit: `docs(voice): document plain-language prompts, prompt caps and mic gate (R7)`
