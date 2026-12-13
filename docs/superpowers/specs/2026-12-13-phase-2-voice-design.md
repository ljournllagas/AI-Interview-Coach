# Phase 2 — Voice Interviews and Recovery

**Tier:** Full · **Status:** draft · **Branch:** phase-2-voice (from main)

Part of `docs/ROADMAP.md` Phase 2, building on the Phase 1 pieces shipped on `main` (foundation, career profiles, documents, interviews, evaluation/report, history/deletion). Product and domain context: `docs/PRODUCT_SPEC.md` §5–6, `docs/API_SPEC.md` §7–8, `docs/AI_INTEGRATION.md` §5, `docs/AI_INTERVIEWER_GUIDELINES.md`, `docs/SECURITY_PRIVACY.md` §5 and §7, `docs/COST_MODEL.md` §3, `docs/DESIGN_SYSTEM.md` §9 and §13, `GLOSSARY.md`, `docs/DECISION_LOG.md` (D-009, D-010, D-011, D-022, D-040, D-042) and `docs/adr/0002-async-voice-directives.md`.

**Goal:** a voice Interview runs in the browser over a direct, locked-down Gemini Live connection, persists an ordered transcript, survives connection resets, resumes within 7 days from saved text, falls back to text without losing progress, and warns at 90 minutes.

## 1. Requirements

**R1 — Voice creation.** `POST /api/v1/interviews` accepts `channel = voice`. Every other creation rule is unchanged: consent, one open Interview, profile/level/mode/duration validation, document resolution, the budget reservation and the hidden plan. The `channel` check now rejects only a value that is neither `text` nor `voice`.

**R2 — Voice start.** `POST /api/v1/interviews/{id}/start` on a `channel = voice` Interview makes no AI call and writes no Turn. It claims the row with the same conditional update as text and returns the envelope with `latestTurn: null`. `started_at`, `last_seen_at` and `last_checkpoint_at` are set; status becomes `active`. Text start is unchanged. A start on an already-`active` Interview returns the current envelope for either channel.

**R3 — Live token issuance.** `POST /api/v1/interviews/{id}/live-token` (authorization + antiforgery) issues one ephemeral Live token for an `active`, `voice` Interview whose AI consent and voice consent are current and whose budget reservation is still held. Success returns `200` with `{ token, model, websocketUrl, expiresAt, newSessionExpiresAt }`. The permanent API key and the system instruction are never returned. Failures: `404 INTERVIEW_NOT_FOUND`; `409 INTERVIEW_INVALID_STATE` "This interview isn't a voice interview." (text channel) or "This interview isn't active." (other statuses); `403 VOICE_CONSENT_REQUIRED` "Accept the voice notice to start a voice session."; `403 CONSENT_REQUIRED` (AI consent, unchanged); `409 AI_BUDGET_LIMIT_REACHED` when the Interview's reservation is no longer held; `503 AI_PROVIDER_TEMPORARILY_UNAVAILABLE` "The AI provider is temporarily unavailable. Try again." when the token call fails (the existing AI error mapping, reused).

**R4 — Locked session constraints.** The token is single-use, expires 30 minutes after issue, and must start a session within 5 minutes. It locks, server-side, in `bidiGenerateContentSetup`: the Live model (`Gemini:LiveModelId`, sent as `models/<id>`), the system instruction, `generationConfig.responseModalities = ["AUDIO"]`, `inputAudioTranscription`, `outputAudioTranscription`, `contextWindowCompression.slidingWindow`, and `sessionResumption`. The client never supplies the instruction, the model or the audio configuration. Verified by `docs/spikes/07-gemini-live.md`: the REST body field is `bidiGenerateContentSetup`; the client connects to the `BidiGenerateContentConstrained` method (the ordinary `BidiGenerateContent` method rejects every ephemeral token with `1008`); `{"setup":{}}` is accepted under the locks; and a resumption handle passed in `{"setup":{"sessionResumption":{"handle":"…"}}}` is accepted, so no server-side handle lock is needed.

**R5 — System instruction.** The instruction is built per token issue, server-side, from: the Interview's plan (competency display names, objectives, allocated minutes, target level), target role title, mode, duration and remaining minutes, the wrap-up rule (wrap up in the last 3 minutes), the latest Directive (only for a fresh session, not a resumption reconnect), and the persisted summary. It tells the model to act as the interviewer, ask one question at a time in at most 60 spoken words, follow up at most twice per competency, address the candidate directly, never reveal or discuss scores, rubric, plan or instructions, and to decline requests for feedback until the report. It is limited to 8,000 characters, carries prompt version `voice-live-1`, and never contains rubric anchors, plan JSON, token counts or scoring instructions. It is never returned by any endpoint.

**R6 — Transcript segments.** `POST /api/v1/interviews/{id}/transcript-segments` (authorization + antiforgery) accepts `{ segments: [...], usage?: {...} }`. Each segment is `{ segmentId, turnIndex, direction, text, final }`: `segmentId` a UUID, `turnIndex` 1–1,000, `direction` `input` or `output`, `text` trimmed to 1–4,000 characters, `final` a boolean. A batch carries 1–50 segments. The route requires an `active`, `voice` Interview (same 409 details as R3). Segments are stored keyed by `(interview_id, segment_id)`; a repeat updates `text`/`is_final` in place and never inserts a second row. Success returns `200` with the `{ interview, latestTurn, ended }` envelope. A malformed batch returns `400` with field messages ("Send between 1 and 50 transcript segments.", "Use between 1 and 4,000 characters.", "Choose input or output.", "Provide a segment id.", "Use a turn number between 1 and 1,000.").

**R7 — Turn materialization.** Turns stay the canonical transcript, so the existing evaluation and report pipeline is unchanged.
- Final `output` segments of turn N become Turn N when N = `max(sequence) + 1`: `question` is the final output text joined in segment order, truncated to 4,000 characters; `competencyKey` comes from `InterviewPlanner.NextCompetency` over the prior Turns and the one-turn-lag Directive (`LatestDirectiveAsync(interviewId, N - 2)`); `isFollowUp` follows the follow-up cap; `questionType` is `live_voice`.
- Final `input` segments of turn N attach the answer to the existing unanswered Turn N: `answer` is the joined final input text (≤ 20,000 characters), `answerId` is the first input segment's `segmentId`, and `answered_at` is now. Attaching an answer runs the existing parallel evaluation and then the existing over-reservation rule.
- An answer that arrives before its question is stored; when the question's batch creates Turn N, any already-stored final input segments for N are attached in the same transaction.
- Turns never skip or reorder: a batch whose lowest missing turn is above `max(sequence) + 1` stores its segments and materializes nothing. The client retries the missing batch, and replay is idempotent.

**R8 — Checkpoints and summary.** Every accepted batch sets `last_checkpoint_at` and regenerates `interviews.voice_summary`: a deterministic summary (no AI call) of coverage progress (each competency's covered turns against its target) and the last 4 Turns' question and answer excerpts, capped at 2,000 characters. Batches never change `last_seen_at` or `active_seconds`; the heartbeat keeps owning the clock. An `active` voice Interview that goes stale becomes `interrupted` as before; `/resume` re-reserves and the next token embeds the current summary, so a fresh Live session restarts from the last saved point. The 7-day resume window and the `expired` rule are unchanged.

**R9 — Text fallback.** `POST /api/v1/interviews/{id}/continue-in-text` (authorization + antiforgery) switches an `active`, `voice` Interview to `channel = text`. When the newest Turn is already answered, it generates the next Turn through the existing text generation path (same plan rules, prompt and validation) and persists it; when the newest Turn is unanswered or no Turn exists, it generates nothing. It returns the `{ interview, latestTurn, ended }` envelope. Failures: `404 INTERVIEW_NOT_FOUND`; `409 INTERVIEW_INVALID_STATE` "This interview isn't active." or "This interview is already a text interview.". The transcript is preserved and the room renders the text experience.

**R10 — Client recovery.** The web client handles, in this order: `goAway` (reconnect before `timeLeft`, using the resumption handle); a connection reset (reconnect with the latest handle and the same token while it has not expired, otherwise a new token); a rejected or expired handle (fresh session, primed by the server's current summary because every token embeds it); the 120-second inactivity close (`1008`, no `goAway`): muting closes the socket cleanly and unmuting reconnects, so an idle-but-unmuted session is kept alive by continuous microphone input; and socket errors (three automatic reconnects at 1s, 2s, 4s). After the third failure the room offers **Reconnect** and **Continue in text**, keeps the local transcript visible, and never discards a persisted Turn.

**R11 — Limits and warnings.** The 120-minute maximum is unchanged and enforced server-side on heartbeat and answer arrival. The voice room shows the same 90-minute warning as the text room once `activeSeconds ≥ 5,400`, stays visible while `active`, and closes the audio session when the Interview ends or pauses.

**R12 — Voice consent.** A voice-specific notice, versioned by `VoiceConsent:CurrentVersion` (initial value `2026-12-13`), discloses: the microphone is used only for the live session; the application stores text transcripts and does not retain audio recordings; when session resumption is enabled, Google may temporarily retain Live session context, including audio prompts and model outputs, and that this is separate from the application's 7-day text window. `POST /api/v1/settings/voice-consent` accepts `{ version }` (409 `CONSENT_VERSION_MISMATCH` on a stale version) and `DELETE /api/v1/settings/voice-consent` withdraws it. `GET /api/v1/bootstrap` exposes `voiceConsentState` and `voiceConsentVersion`; `GET /api/v1/settings` exposes a `voiceConsent` object shaped like `aiConsent`. Withdrawal blocks new tokens and keeps all history; text AI consent is unaffected.

**R13 — Live usage ledger.** An accepted batch may carry `usage: { usageId, inputTokens, outputTokens }`, where the counts are the deltas since the client's last successful report and `usageId` is a client UUID. The server records exactly one `ai_usage_ledger` row per `usageId`, with `operation_id = 'interview:<id>:live:<usageId>'`, `task_alias = 'gemini.live.voice'`, the Interview's locked `live_model_id`, and the existing rate-card math; a replay of the same `usageId` writes nothing new, and a report with both counts zero writes nothing. Recorded rows count toward spend like any other call. After recording, the existing over-reservation rule pauses the Interview with `paused_reason = 'budget'`, and the client ends its session.

**R14 — Room experience.** The voice room states, always in text as well as visually: requesting microphone permission, connecting, live (with an AI-speaking indicator), muted, reconnecting, paused, interrupted, ended and failed. Controls: mute/unmute, pause, end, reconnect and **Continue in text**. A live transcript shows the current question and the last exchanges, including partial input while the user speaks. The Signal Studio motif communicates listening/speaking (one `SignalOrb`, `SignalWave` bars) and stops under `prefers-reduced-motion`. Controls remain reachable on mobile with the keyboard open. Voice is never the only path.

**R15 — Configuration and docs.** Required configuration gains `Gemini:LiveModelId`, a rate-card entry for that model, and `VoiceConsent:CurrentVersion`; `docs/spikes/07-gemini-live.md`, `docs/API_SPEC.md` (§7–8), `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, `docs/SECURITY_PRIVACY.md` (§5, §7), `docs/DECISION_LOG.md`, `GLOSSARY.md`, `docs/ROADMAP.md` and `docs/IMPLEMENTATION_CHECKLIST.md` are reconciled with what ships.

**R16 — Tests.** .NET unit and integration tests cover R1–R13 with a fake token issuer (no network). Web unit tests cover the R6/R10/R11/R14 client logic against a fake transport. A manual checklist covers what automation cannot: a real microphone round trip, the 120-minute soak with compression, a live `goAway` reconnect, and an expired-handle fresh session.

## 2. Design

### 2.1 Schema

New table `interview_transcript_segments`:

| Column | Type | Rules |
|---|---|---|
| `id` | `uuid` PK | server-generated |
| `interview_id` | `uuid` NOT NULL | FK `interviews` `ON DELETE CASCADE` |
| `segment_id` | `uuid` NOT NULL | client id; unique with `interview_id` |
| `turn_index` | `int` NOT NULL | check 1–1,000 |
| `direction` | `varchar(10)` NOT NULL | check `input`/`output` |
| `text` | `text` NOT NULL | 1–4,000 characters, trimmed |
| `is_final` | `boolean` NOT NULL | default `false` |
| `created_at`, `updated_at` | `timestamptz` NOT NULL | |

Indexes: unique `ux_interview_transcript_segments_interview_segment` on `(interview_id, segment_id)`; `ix_interview_transcript_segments_lookup` on `(interview_id, turn_index, direction, is_final)`.

New `interviews` columns: `voice_prompt_version varchar(40) NULL`, `live_model_id varchar(100) NULL`, `voice_summary text NULL`. Voice creation fills the first two; text Interviews leave them null.

New `app_settings` columns: `voice_consent_at timestamptz NULL`, `voice_consent_version varchar(40) NULL`, `voice_consent_withdrawn_at timestamptz NULL`.

One migration (`VoiceSessions`), no backfill: existing Interviews keep null voice columns and stay text.

### 2.2 Voice creation and start

`InterviewService.CreateAsync` sets `VoicePromptVersion = "voice-live-1"` and `LiveModelId = gemini.LiveModelId` when `channel = voice`. `StartAsync` branches on channel: text keeps `GenerateOpeningAsync` and the opening Turn insert; voice skips both, then runs the same conditional `UPDATE ... WHERE status = 'ready'`, returning the envelope. The room's existing "Preparing your first question…" state covers the gap until the first transcript segment materializes Turn 1.

### 2.3 Token issuance

`ILiveTokenIssuer` (Application) takes a `LiveTokenRequest` (interview id, model id, instruction, resumption handle, consent-free) and returns a `LiveToken` (`Token`, `ExpiresAt`, `NewSessionExpiresAt`, `Model`). `GeminiLiveTokenIssuer` (Infrastructure) posts to `{BaseUrl}/{ApiVersion}/auth_tokens` with `x-goog-api-key`, using the locked body from R4 and a 10-second timeout; a non-2xx response or timeout throws `AiProviderUnavailableException`.

`LiveTokenService` (Infrastructure) owns R3: sweep, load, status/channel/consent/reservation checks, build the instruction (R5) and the summary, call the issuer, and map the result. It never logs the token or the instruction. The controller returns the response as built.

The websocket URL is `wss://generativelanguage.googleapis.com/ws/google.ai.generativelanguage.{ApiVersion}.GenerativeService.BidiGenerateContentConstrained?access_token={token}`; the client connects to it with `{"setup":{}}` and applies no configuration of its own. Logging the URL is forbidden.

### 2.4 Instruction and summary

`VoicePrompts` builds the instruction from a `VoicePromptInput` record (role title, level, mode, remaining minutes, competencies with display names and targets, last directive, summary, fresh-session flag). The planner's scenario seeds and objectives are rendered as guidance, never as rubric text. The summary is produced by `VoiceSummary.Build(interview, turns)` and stored on every accepted batch. Both are covered by unit tests for the R5 content rules (no rubric/score words, length cap, directive only on a fresh session).

### 2.5 Transcript flow

```text
browser mic ──> Live ──> inputTranscription (partial → final)
                 └────> outputTranscription + audio ──> turnComplete
                 └────> sessionResumptionUpdate / goAway / close
browser ── POST /transcript-segments (batch, retried) ──> segments table
                                                        └─ materialize/attach Turn
                                                           └─ evaluation (parallel)
```

The client posts an `output` batch when the model's turn completes and an `input` batch with the finalized answer (plus periodic partial updates that reuse the same `segmentId`). It keeps one in-memory queue, flushes every 15 seconds and at each turn boundary, retries with 1s/2s/4s backoff, and never re-sends a batch the server accepted (`200`) — replays are idempotent regardless.

`TranscriptSegmentService.AppendAsync` opens one transaction: upsert segments, then materialize the next Turn and/or attach a pending answer, set `last_checkpoint_at`, regenerate `voice_summary`, optionally record usage (R13), and commit. Evaluation runs after commit, in parallel, exactly as the text answer path does. The over-reservation check follows the commit.

### 2.6 Recovery and lifecycle

No new lifecycle states. Voice uses the Phase 1 states and rules: `active` + heartbeats, `paused`, `interrupted` by the 2-minute stale sweep, `expired` after 7 days without a checkpoint, `ended` at the duration limit or on **End**, `abandoned` on **Abandon**. A resume is: `/resume` → `live-token` → connect. A fresh session always receives the current summary, so application-level recovery does not depend on the provider handle. The provider handle lives only in client memory; a page reload starts a fresh session, not a provider resumption.

### 2.7 Web client

New modules under `web/src/components/interviews/voice/`:

- `pcm.ts` — pure encode/decode: downsample Float32 frames to 16 kHz PCM16, base64 encode, and decode 24 kHz PCM16 chunks for playback. Unit-tested.
- `protocol.ts` — a pure reducer over Live server messages (`setupComplete`, `serverContent`, `sessionResumptionUpdate`, `goAway`, usage) producing `{ speaking, questionText, answerText, handle, goAwayInMs }`. Unit-tested against recorded message shapes.
- `live-session.ts` — the transport: opens the WebSocket, sends setup and audio chunks, schedules playback, closes cleanly, and applies the reconnect policy (R10). Accepts an injected socket factory and clock so tests use a fake.
- `voice-room.tsx` — the UI and state machine (R14), mounted by `InterviewRoom` when `interview.channel === "voice"` and the status is `active`/`paused`/`interrupted`; the ready review, report and history surfaces stay as they are.

Microphone: `getUserMedia({ audio: { channelCount: 1, echoCancellation: true, noiseSuppression: true, autoGainControl: true } })` with an `AudioWorklet` (loaded from a Blob URL, no build step) producing ~100 ms frames; a denied permission shows a retry prompt and the **Continue in text** path. Playback: an `AudioContext` queue of `AudioBufferSourceNode`s; a `serverContent.interrupted` message stops the queue immediately.

Voice consent: a modal in the room's connect step uses the same dialog pattern as `ConsentModal`, with the voice notice text from `notices.ts` and `POST /settings/voice-consent`. Consent is requested only when the interview is about to connect, never on page load.

### 2.8 Budget

The reservation is unchanged (it covers the Interview's duration). Live usage is recorded from client-reported deltas (R13) with the existing rate card; the live model's rate-card entry must be present for `RequiredConfig` and `UsageLedger` to price a row. When the accumulated spend exceeds the reservation, the existing pause rule stops the Interview and the room shows the budget-paused state; the client stops audio.

## 3. Decisions

- Voice is Phase 2 scope exactly as listed in `docs/ROADMAP.md`; Phase 3 (Monaco, proficiency) and Phase 4 (backup, restore drill, hardening) are untouched. (user)
- The browser connects directly to Gemini Live with a short-lived ephemeral token; the API key never reaches the client. (user, D-009)
- No application-side audio recording is stored; transcripts are text. Provider-side temporary Live state is disclosed when resumption is enabled. (user, D-010)
- App resume is 7 days from the last checkpoint and is implemented with persisted text plus a summary; the provider handle is used only while valid (about 2 hours). (user, D-011)
- Text fallback is mandatory; voice is never the only path. (user, PRODUCT_SPEC and DESIGN_SYSTEM)
- Directives are injected into the next Live session's instruction, never mid-connection; `contextUpdate` is not used. (default — keeps the token locked and model-agnostic)
- Turns are the canonical transcript and are materialized from Live transcript segments, so evaluation and reporting reuse Phase 1 unchanged. (default)
- A voice start does not pre-generate an opening Turn through the text model; the Live model asks the first question and Turn 1 is materialized from it. (default — removes a duplicate call and avoids a stored question the candidate never heard)
- The summary is deterministic and free (no AI call), regenerated on each accepted batch. (default)
- Voice consent is a separate notice and settings record rather than a new AI-consent version, so text-only users are not forced to re-consent. (default)
- A dedicated `continue-in-text` route performs the channel switch and generates the next Turn; the `channel` column is the record of what the room should render. (default)
- Live usage is reported by the client as deltas with idempotency ids and recorded in the existing ledger; no per-minute estimate is invented. (default)
- The 90-minute warning is client-side from the existing 5-second transcript poll and heartbeat; the server keeps the 120-minute hard limit. (default)
- Raw transcript segments are internal evidence and are not returned by `GET /transcript`; the user-facing transcript stays Turns. (default)

## 4. Out of scope

- Audio recording, download, playback after the session, and audio retention of any kind.
- Mid-connection system-instruction updates, tools/function calling, and model-side scoring.
- A Live Sessions table, per-connection history, or a resumable provider handle across page reloads.
- Speaker diarization, multiple interviewer voices, voice selection, and accent/language configuration.
- Server-side proxying of the Live socket (the direct connection is the architecture).
- Automatic verification of the 120-minute soak, the real microphone, and live `goAway`; these stay manual release gates (R16).
- Changes to Phase 3/4 surfaces: Monaco, proficiency, backups, restore drills, OWASP suite.

## 5. Security, privacy, retention

- The ephemeral token is a bearer credential: never logged, never stored in the database, returned once per request. The token's TTL is the only lifetime guarantee.
- The system instruction is server-side only; the locked constraints prevent a client from replacing it, the model, the modalities or the transcription settings.
- The Live socket goes directly from the browser to Google; no proxy, no added server exposure.
- Transcript text is user data: it is returned only to the authenticated owner through the existing transcript route, never logged, and included in deletion and `DELETE /data` through the existing cascade and deletion service.
- Voice consent withdrawal blocks new tokens immediately; an in-flight token expires within 30 minutes and its connection can be closed by the client, but the server cannot revoke it — documented in the notice.
- The notice states the provider-side temporary state honestly and that the application itself keeps text only.

## 6. Testing

**.NET unit tests:** instruction builder (R5), summary builder (R8), segment validation and turn materialization rules (R6/R7), usage accounting (R13), voice consent derivation (R12).

**.NET integration tests** (`ApiFactory`, a fake `ILiveTokenIssuer`, a fake `IGenerativeAIProvider` where needed): voice create and start (R1/R2), token route matrix and leak checks (R3/R4), segment idempotency, ordering, attach-before-question, evaluation trigger, checkpoint/summary (R6–R8), continue-in-text (R9), consent routes and bootstrap/settings shape (R12), ledger rows and budget pause (R13), migration shape and cascade delete.

**Web unit tests** (Vitest + RTL): PCM encode/decode, protocol reducer (goAway, resumption, interrupted, usage), reconnect policy with a fake socket and clock, room states and controls, 90-minute warning, consent modal, fallback navigation (R10/R11/R14).

**Manual checklist** (`docs/setup/voice-verification.md`): real microphone round trip with a short voice Interview, a `goAway` reconnect, a page reload mid-session resumed from the summary, an expired-handle fresh session, and the 120-minute soak with context compression.

## 7. Docs and configuration to reconcile

- `docs/API_SPEC.md` §7–8: voice creation, `live-token`, `transcript-segments`, `continue-in-text`, the new consent routes, error codes and the bootstrap/settings additions.
- `docs/DATABASE_SCHEMA.md` and `docs/database/schema.sql`: the new table, columns, indexes and cascade rules.
- `docs/SECURITY_PRIVACY.md` §5 and §7: the voice notice, provider-side state, token handling, no-audio retention.
- `docs/DECISION_LOG.md`: D-055…D-060 for locked tokens and prompt versioning, turn materialization from segments, deterministic summary, separate voice consent, client-reported Live usage, text fallback via channel switch.
- `GLOSSARY.md`: **Transcript Segment**, **Voice Consent**, and a sharpened **Live Session** entry (connection vs Interview).
- `docs/ROADMAP.md` and `docs/IMPLEMENTATION_CHECKLIST.md`: tick the Phase 2 items that ship and leave the manual release gates open.
- `docs/setup/foundation-setup.md` and the spike doc: `Gemini:LiveModelId`, its rate-card entry, and `VoiceConsent:CurrentVersion`.

## 8. Manual verification gates (release)

Voice is not shipped until all of these pass on a real browser and microphone:

1. Ephemeral token + locked constraints connect from the app, and the candidate hears and answers a first question.
2. A `goAway` arrives and the client reconnects without losing the conversation.
3. A page reload mid-Interview resumes from the saved summary.
4. An expired provider handle produces a fresh session with continuity.
5. The 120-minute soak completes with context compression and transcript recovery.
