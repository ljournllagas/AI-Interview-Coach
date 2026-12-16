# Voice Plain Language, Cost and Feature Enhancements

**Tier:** Full · **Status:** approved · **Branch:** voice-interview-enhancements (from main)

**Goal:** make interview questions and feedback easy to understand for any developer, reduce token and Live audio cost without losing interview quality, and add small candidate controls that make voice sessions more usable.

Product and domain context: `docs/AI_INTERVIEWER_GUIDELINES.md`, `docs/AI_INTEGRATION.md`, `docs/COST_MODEL.md`, `docs/API_SPEC.md` §8, `docs/DECISION_LOG.md` (D-042, D-055–D-061), `GLOSSARY.md`, and the Phase 2 voice design (`docs/superpowers/specs/2026-12-13-phase-2-voice-design.md`).

**Constraint:** this change does not alter the API contract, schema, consent rules, budget reservations, or turn materialization. Existing stored interviews and plans keep their original `voicePromptVersion`, `promptVersion` and `model_id`; only new calls use the new prompt versions.

## 1. Requirements

**R1 — Shared plain-language guidance.** Add `PlainLanguageRules` in `src/InterviewCoach.Infrastructure/Interviews/PlainLanguageRules.cs` with two public constants:
- `AskRules`: short active sentences (at most 20 words), one idea per sentence, common words, one term for one thing, define a technical term the first time it is used, no idioms/metaphors/cultural jokes, one question per turn that can be answered without reading other material.
- `FeedbackRules`: plain-language improved answers and report narrative using the same sentence/active-voice/common-word rules, concrete examples, and technical terms explained once.
The constants must not contain the words "rubric", "weight", "score", "plan" or any directive note as whole words (whole-word/token matching, so words like "plain" or "explained" are allowed). The text and Live interviewer prompts get `AskRules`: `InterviewPrompts.SystemInstruction` and `VoicePrompts.SystemInstruction` each include it. The evaluation prompt user content (`EvaluationPrompts.UserContent`) adds `FeedbackRules` for the improved answer, and the report prompt user content (`ReportPrompts.UserContent`) adds `FeedbackRules` for the report narrative (strengths, weaknesses, evidence and recommended practice). All existing untrusted-data fences and existing prompt content rules stay unchanged.

**R2 — Voice prompt version and candidate controls.** `VoicePrompts` exposes `public const string PromptVersion = "voice-live-2"`, and `InterviewService` stores that constant for new voice interviews (replacing the hard-coded `"voice-live-1"`). The Live system instruction adds a candidate-control rule: if the candidate asks to repeat, say it simpler, slow down, or skip the current question, do that in the next reply. In Learning mode only it also adds a short-hint rule: give a brief hint when the candidate asks for one or is clearly blocked. Interview mode instructions do not contain the hint rule. The new rules are inserted before any summary fence and before the existing 8,000-character truncation, so truncation still preserves the closing `EndMarker` when a summary is present. The existing confidentiality sentence (`VoicePrompts.SystemInstruction` line 54) stays unchanged; the new rule text must not add rubric weights, directive notes or numeric weight values, and the existing no-leak test criteria (`rubric`, `"competencies"`, the private directive note, `"0.6"`) keep passing. Update `docs/API_SPEC.md` §7 and §8 where they name `voice-live-1` or enumerate the instruction rules for new interviews.

**R3 — Text interview prompt trimming.** `InterviewPrompts` adds public constants `MaxTranscriptQuestionCharacters = 500`, `MaxTranscriptAnswerCharacters = 800`, and `MaxAnalysisTotalCharacters = 2500`; the existing `AnalysisCharacterLimit = 2000` and `TranscriptTurnLimit = 20` are unchanged. In `UserContent`:
- historical transcript questions are capped to at most `MaxTranscriptQuestionCharacters` characters and historical answers to at most `MaxTranscriptAnswerCharacters` characters; a longer value is cut to `limit - 1` characters and receives a trailing `…` (U+2026), so the result is exactly `limit` characters. The transcript list may include the just-answered turn; its answer is still capped in the transcript block, while `NewAnswer` is included in full and is the only exempt copy.
- document analyses share a total budget of `MaxAnalysisTotalCharacters` counting analysis text only, not the `"Document analysis:"` header lines. Each analysis is capped to `Math.Min(AnalysisCharacterLimit, remainingBudget)` using the same `limit - 1` + `…` truncation rule; the remaining budget decreases by the emitted analysis text length; analyses with zero remaining budget are omitted.
- every truncation happens before fencing so the existing fence-escape protection still wraps the truncated untrusted text.
The existing `Document_analyses_are_truncated_to_two_thousand_characters` test is updated to assert 1,999 `a` characters plus `…` (and no `TAIL-MARKER`); other existing prompt tests keep passing. New tests cover the per-field caps and the total analysis budget.

**R4 — Text, evaluation and report prompt versions.** `InterviewPlanner.PromptVersion` becomes `"interview-turn-3"` (stored in the plan JSON `promptVersion`), `EvaluationPrompts.PromptVersion` becomes `"answer-eval-2"`, and `ReportPrompts.PromptVersion` becomes `"report-2"`. `AnswerEvaluationService` and `ReportService` already read those constants. Update the three integration-test assertions that pin old stored versions: `tests/InterviewCoach.IntegrationTests/Interviews/InterviewVoiceCreateTests.cs` (`voice-live-2`), `EvaluationTests.cs` (`answer-eval-2`) and `ReportTests.cs` (`report-2`), plus `tests/InterviewCoach.UnitTests/Interviews/InterviewPlannerTests.cs` (`interview-turn-3`). Other integration fixtures that construct plans with `InterviewPlanner.PromptVersion` keep compiling. `docs/AI_INTEGRATION.md` updates `report-1` to `report-2` and names the turn and evaluation prompt versions. No schema change or backfill is required.

**R5 — Microphone silence and hidden-tab gate.** Add `web/src/components/interviews/voice/mic-gate.ts` with pure exports: `MIC_GATE_RMS_THRESHOLD = 0.012`, `MIC_GATE_HOLD_MS = 2000`, `frameRms(samples: Float32Array): number`, and `createMicGate(holdMs?, threshold?)` returning `{ shouldSend(samples, now): boolean; reset(): void }`; omitted `holdMs` and `threshold` default to `MIC_GATE_HOLD_MS` and `MIC_GATE_RMS_THRESHOLD`. `VoiceRoom` owns one gate instance created on mount (or at capture start), calls `reset()` when `startMicCapture` begins and when `stopMicCapture` ends, so stale `lastVoiceAt` never leaks across capture restarts. `lastVoiceAt` starts at `Number.NEGATIVE_INFINITY` (so a silent frame is never sent before any voice frame has been seen, regardless of the clock value) and `reset()` sets it back to `Number.NEGATIVE_INFINITY`. `shouldSend` computes `frameRms(samples)`; when RMS is greater than the threshold it records `now` as `lastVoiceAt` and returns `true`; otherwise it returns `true` only when `now - lastVoiceAt <= holdMs`, else `false`. In `VoiceRoom`, the microphone worklet handler feeds the downsampled 16 kHz `down` frame (the same frame used by the existing activity indicator) to the gate and stops sending frames to the Live socket while `document.hidden` is true; a frame is sent only when both checks allow it. The existing mic activity indicator still updates from incoming frames and reuses `MIC_GATE_RMS_THRESHOLD` instead of keeping a second hard-coded `0.012`, and muting, pause/end/continue-in-text and token gates remain unchanged. Silent, hidden-tab and gated frames must not increment `audioFramesSent`. When the tab becomes visible again, sending resumes naturally on the next allowed frame; no reconnect is triggered. Hidden-tab heartbeat/mute behavior is unchanged.

**R6 — Tests.** .NET unit tests cover R1 (plain-language constants and their presence in all four prompts, no forbidden terms), R2 (prompt version, candidate controls, learning-only hint, 8,000-character cap and existing no-leak criteria), R3 (question/answer caps including the exact `limit` length and `…`, newest answer intact, shared analysis budget excluding headers, fences, updated analysis-truncation expectation), and R4 (prompt versions and plain-language instruction in evaluation/report prompts; planner version literal). Web unit tests cover R5 (`mic-gate.test.ts` for silent frames, voice frames, hold window, resume after silence, reset, defaults; `voice-room.test.tsx` proving silent frames are not sent while loud frames are, hidden-tab suppression, and gate reset on capture stop/start). All existing tests stay green.

**R7 — Documentation.** Update `docs/AI_INTERVIEWER_GUIDELINES.md` (add plain-language section and candidate voice controls), `docs/COST_MODEL.md` §6 (prompt trimming caps and mic gating), `docs/AI_INTEGRATION.md` (prompt versions and plain-language guidance), `docs/API_SPEC.md` (§7 voice creation and prompt versions, §8 instruction rules and evaluation/report prompt versions where named), and append `docs/DECISION_LOG.md` decisions D-062 (plain-language prompts), D-063 (prompt context caps), D-064 (client microphone silence/hidden-tab gate). `GLOSSARY.md` is unchanged because no new domain term is introduced; wording avoids glossary avoid-terms ("Feedback" for Report).

## 2. Design

### 2.1 Plain language across prompts

`PlainLanguageRules` is a single static class with two short constants. Reusing one source keeps the voice, text, evaluation and report prompts consistent and stops rules drifting between channels. `AskRules` is appended to the system instructions for interviewer prompts, and `FeedbackRules` is added as an output requirement in the evaluation/report user content, so the model applies them to generated questions and report narrative/improved answers without changing the JSON schemas, validation rules or stored evidence.

### 2.2 Voice prompt (R2)

The voice instruction keeps its existing role, timing, wrap-up, untrusted-summary, difficulty and confidentiality rules. It adds the candidate-control rule for both modes and the hint rule only when `input.Interview.Mode == InterviewModes.Learning`. `VoicePrompts.PromptVersion` becomes the single source for the stored `voice_prompt_version` value.

### 2.3 Prompt trimming (R3/R4)

`InterviewPrompts` trims historical context in place before fencing. Text interview prompts previously sent up to 20 full turns (answers can be 20,000 characters each) and up to 2,000 characters per document analysis every turn; the caps bound per-turn prompt size while keeping recent questions, the newest answer and document titles/signals. All three prompt versions bump (`interview-turn-3` on the plan, `answer-eval-2`, `report-2`) so stored plans, evaluations and reports remain traceable to the wording that produced them. No existing prompt content is removed: only large untrusted excerpts are shortened.

### 2.4 Microphone gate (R5)

The gate is a pure helper so its behavior is unit-testable without browser audio. `VoiceRoom` keeps computing the existing 250 ms activity indicator from downsampled frames; after that it checks `document.hidden` and the gate before calling `socket.send`. The 2000 ms hold covers the 1,800 ms server end-of-speech silence window (`silenceDurationMs = 1800`), so automatic activity detection still finalizes the turn when speaking stops, while longer thinking silence and hidden tabs stop consuming Live audio input tokens. Starting speech again sends the first loud frame immediately. This is client-side only; no server flag or API change.

## 3. Decisions

- Use ASD-STE100 principles (short sentences, active voice, common words, one idea per sentence) as prompt guidance, not a certified STE implementation or a new output validator. (user)
- Apply the same plain-language guidance to interviewer questions, evaluation improved answers and report narrative, not only voice. (user)
- Prefer bounded prompt trimming and client-side silence gating over new infrastructure or model changes. (user)
- Keep the existing prompt schemas, rubric scoring, untrusted-data fences and evidence requirements unchanged. (default)
- Cap historical answers at 800 characters and questions at 500 characters while keeping the newest answer in full. (default)
- Share a 2,500-character total document-analysis budget rather than raising per-analysis limits. (default)
- Use a 2000 ms hold window at the existing `0.012` activity RMS threshold, covering the 1,800 ms server end-of-speech silence window, for the microphone gate. (default)
- Suppress microphone sending while the tab is hidden with no reconnect or server call. (default)
- Bump prompt versions (`voice-live-2`, `interview-turn-3`, `answer-eval-2`, `report-2`) without backfilling stored interviews or plans. (default)

## 4. Out of scope

- Verbatim ASD-STE100 dictionary compliance, readability scoring, or automated replacement of technical terms.
- New AI calls, model changes, live session protocol changes, or server-side audio storage.
- Trimming the report prompt (`ReportPrompts.UserContent` keeps the full transcript and every stored Evaluation untrimmed).
- Backfilling old interviews' prompt versions or re-evaluating existing answers.
- Changing the API contract, database schema, consent notices, budget rules or report schema.
- Real-browser microphone verification; automated fake-worklet tests cover the gate logic and the existing manual checklist remains for real devices.

## 5. Implementation notes

Order: Task 1 plain language and prompt versions; Task 2 prompt trimming; Task 3 microphone gate and room wiring; Task 4 docs. Unit tests run with `dotnet test tests/InterviewCoach.UnitTests/InterviewCoach.UnitTests.csproj`; web tests run from `web/` with `npx vitest run <paths>`, then `npx tsc --noEmit` and `npx eslint <paths>`. Integration test change for the stored evaluation prompt version is updated in Task 1 and verified where the integration suite's database is available.
