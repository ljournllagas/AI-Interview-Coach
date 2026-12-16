# Voice Plain Language, Cost and Feature Enhancements

**Tier:** Full · **Status:** draft · **Branch:** voice-interview-enhancements (from main)

**Goal:** make interview questions and feedback easy to understand for any developer, reduce token and Live audio cost without losing interview quality, and add small candidate controls that make voice sessions more usable.

Product and domain context: `docs/AI_INTERVIEWER_GUIDELINES.md`, `docs/AI_INTEGRATION.md`, `docs/COST_MODEL.md`, `docs/API_SPEC.md` §8, `docs/DECISION_LOG.md` (D-042, D-055–D-061), `GLOSSARY.md`, and the Phase 2 voice design (`docs/superpowers/specs/2026-12-13-phase-2-voice-design.md`).

**Constraint:** this change does not alter the API contract, schema, consent rules, budget reservations, or turn materialization. Existing stored interviews keep their original `voicePromptVersion`, `promptVersion` and `model_id`; only new calls use the new prompt versions.

## 1. Requirements

**R1 — Shared plain-language guidance.** Add `PlainLanguageRules` in `src/InterviewCoach.Infrastructure/Interviews/PlainLanguageRules.cs` with two public constants:
- `AskRules`: short active sentences (at most 20 words), one idea per sentence, common words, one term for one thing, define a technical term the first time it is used, no idioms/metaphors/cultural jokes, one question per turn that can be answered without reading other material.
- `FeedbackRules`: plain-language improved answers and feedback using the same sentence/active-voice/common-word rules, concrete examples, and technical terms explained once.
The constants must not contain the words "rubric", "weight", "score", "plan" or any directive note. Both are added to the text interview prompt (`InterviewPrompts.SystemInstruction` gets `AskRules`), the Live voice system instruction (`VoicePrompts.SystemInstruction` gets `AskRules`), the evaluation prompt user content (`EvaluationPrompts.UserContent` adds `FeedbackRules` for the improved answer), and the report prompt user content (`ReportPrompts.UserContent` adds `FeedbackRules` for report feedback). All existing untrusted-data fences and existing prompt content rules stay unchanged.

**R2 — Voice prompt version and candidate controls.** `VoicePrompts` exposes `public const string PromptVersion = "voice-live-2"`, and `InterviewService` stores that constant for new voice interviews (replacing the hard-coded `"voice-live-1"`). The Live system instruction adds a candidate-control rule: if the candidate asks to repeat, say it simpler, slow down, or skip the current question, do that in the next reply. In Learning mode only it also adds a short-hint rule: give a brief hint when the candidate asks for one or is clearly blocked. Interview mode instructions do not contain the hint rule. The instruction remains at most 8,000 characters and still contains no rubric/score/weight/directive-note leakage (existing tests keep passing). Update `docs/API_SPEC.md` where it names `voice-live-1` for new interviews.

**R3 — Text interview prompt trimming.** `InterviewPrompts` adds public constants `MaxTranscriptQuestionCharacters = 500`, `MaxTranscriptAnswerCharacters = 800`, and `MaxAnalysisTotalCharacters = 2500`; the existing `AnalysisCharacterLimit = 2000` and `TranscriptTurnLimit = 20` are unchanged. In `UserContent`:
- historical transcript questions are truncated to `MaxTranscriptQuestionCharacters` and historical answers to `MaxTranscriptAnswerCharacters`, with an ellipsis marker when cut; the newest answer (`NewAnswer`) is still included in full;
- document analyses share a total budget of `MaxAnalysisTotalCharacters`: each analysis is truncated to the smaller of `AnalysisCharacterLimit` and the remaining total budget, and analyses after the budget is exhausted are omitted;
- every truncation happens before fencing so the existing fence-escape protection still wraps the truncated untrusted text.
Existing prompt tests keep passing; new tests cover the per-field caps and the total analysis budget.

**R4 — Evaluation and report prompt versions.** `EvaluationPrompts.PromptVersion` becomes `"answer-eval-2"` and `ReportPrompts.PromptVersion` becomes `"report-2"`. `AnswerEvaluationService` and `ReportService` already read those constants. The integration test that asserts the stored evaluation prompt version is updated to `answer-eval-2`; `docs/AI_INTEGRATION.md` updates `report-1` to `report-2` and mentions the evaluation version. No schema change or backfill is required.

**R5 — Microphone silence and hidden-tab gate.** Add `web/src/components/interviews/voice/mic-gate.ts` with pure exports: `MIC_GATE_RMS_THRESHOLD = 0.012`, `MIC_GATE_HOLD_MS = 600`, `frameRms(samples: Float32Array): number`, and `createMicGate(holdMs?, threshold?)` returning `{ shouldSend(samples, now): boolean; reset(): void }`. `shouldSend` returns `true` when the frame RMS is greater than the threshold (and records the time), returns `true` while `now - lastVoiceAt <= holdMs`, and otherwise returns `false`. In `VoiceRoom`, the microphone worklet handler stops sending frames to the Live socket while `document.hidden` is true, and sends a frame only when the gate allows it; the existing mic activity indicator still updates from incoming frames, and muting, pause/end/continue-in-text and token gates remain unchanged. Silent frames must not be counted in `audioFramesSent`. When the tab becomes visible again, sending resumes naturally on the next allowed frame; no reconnect is triggered. On a hidden tab the socket heartbeat/mute behavior is unchanged.

**R6 — Tests.** .NET unit tests cover R1 (plain-language constants and their presence in all four prompts, no forbidden terms), R2 (prompt version, candidate controls, learning-only hint, 8,000-character cap and existing no-leak tests), R3 (question/answer caps, newest answer intact, shared analysis budget, fences), and R4 (prompt versions and plain-language instruction in evaluation/report prompts). Web unit tests cover R5 (`mic-gate.test.ts` for silent frames, voice frames, hold window, resume after silence, reset; `voice-room.test.tsx` proving silent frames are not sent while loud frames are, and hidden-tab suppression). All existing tests stay green.

**R7 — Documentation.** Update `docs/AI_INTERVIEWER_GUIDELINES.md` (add plain-language section and candidate voice controls), `docs/COST_MODEL.md` §6 (prompt trimming caps and mic gating), `docs/AI_INTEGRATION.md` (prompt versions and plain-language guidance), `docs/API_SPEC.md` (new voice prompt version and evaluation/report prompt versions where named), and append `docs/DECISION_LOG.md` decisions D-062 (plain-language prompts), D-063 (prompt context caps), D-064 (client microphone silence/hidden-tab gate). `GLOSSARY.md` is unchanged because no new domain term is introduced.

## 2. Design

### 2.1 Plain language across prompts

`PlainLanguageRules` is a single static class with two short constants. Reusing one source keeps the voice, text, evaluation and report prompts consistent and stops rules drifting between channels. The rules are appended to the system instructions for interviewer prompts and as an output requirement in the evaluation/report user content so the model applies them to generated questions and feedback without changing the JSON schemas, validation rules or stored evidence.

### 2.2 Voice prompt (R2)

The voice instruction keeps its existing role, timing, wrap-up, untrusted-summary, difficulty and confidentiality rules. It adds the candidate-control rule for both modes and the hint rule only when `input.Interview.Mode == InterviewModes.Learning`. `VoicePrompts.PromptVersion` becomes the single source for the stored `voice_prompt_version` value.

### 2.3 Prompt trimming (R3/R4)

`InterviewPrompts` trims historical context in place before fencing. Text interview prompts previously sent up to 20 full turns (answers can be 20,000 characters each) and up to 2,000 characters per document analysis every turn; the caps bound per-turn prompt size while keeping recent questions, the newest answer and document titles/signals. Evaluation and report prompt versions bump so stored rows remain traceable to the wording that produced them. No existing prompt content is removed: only large untrusted excerpts are shortened.

### 2.4 Microphone gate (R5)

The gate is a pure helper so its behavior is unit-testable without browser audio. `VoiceRoom` keeps computing the existing 250 ms activity indicator from downsampled frames; after that it checks `document.hidden` and the gate before calling `socket.send`. The 600 ms hold keeps short pauses inside a sentence sent so automatic activity detection still hears natural speech, while long silence and hidden tabs stop consuming Live audio input tokens. Starting speech again sends the first loud frame immediately. This is client-side only; no server flag or API change.

## 3. Decisions

- Use ASD-STE100 principles (short sentences, active voice, common words, one idea per sentence) as prompt guidance, not a certified STE implementation or a new output validator. (user)
- Apply the same plain-language guidance to interviewer questions and evaluation/report feedback, not only voice. (user)
- Prefer bounded prompt trimming and client-side silence gating over new infrastructure or model changes. (user)
- Keep the existing prompt schemas, rubric scoring, untrusted-data fences and evidence requirements unchanged. (default)
- Cap historical answers at 800 characters and questions at 500 characters while keeping the newest answer in full. (default)
- Share a 2,500-character total document-analysis budget rather than raising per-analysis limits. (default)
- Use a 600 ms hold window at the existing `0.012` activity RMS threshold for the microphone gate. (default)
- Suppress microphone sending while the tab is hidden with no reconnect or server call. (default)
- Bump prompt versions (`voice-live-2`, `answer-eval-2`, `report-2`) without backfilling stored interviews. (default)

## 4. Out of scope

- Verbatim ASD-STE100 dictionary compliance, readability scoring, or automated replacement of technical terms.
- New AI calls, model changes, live session protocol changes, or server-side audio storage.
- Backfilling old interviews' prompt versions or re-evaluating existing answers.
- Changing the API contract, database schema, consent notices, budget rules or report schema.
- Real-browser microphone verification; automated fake-worklet tests cover the gate logic and the existing manual checklist remains for real devices.

## 5. Implementation notes

Order: Task 1 plain language and prompt versions; Task 2 prompt trimming; Task 3 microphone gate and room wiring; Task 4 docs. Unit tests run with `dotnet test tests/InterviewCoach.UnitTests/InterviewCoach.UnitTests.csproj`; web tests run from `web/` with `npx vitest run <paths>`, then `npx tsc --noEmit` and `npx eslint <paths>`. Integration test change for the stored evaluation prompt version is updated in Task 1 and verified where the integration suite's database is available.
