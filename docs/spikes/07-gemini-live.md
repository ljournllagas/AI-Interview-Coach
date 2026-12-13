# Spike 07 — Gemini Live (ephemeral token, locked constraints, resumption)

**Requirement:** R4, R10 (Phase 2 voice)

## Pass criteria

> Spike: Gemini Live. Using the paid key, the API mints an ephemeral token whose locked
> constraints include the model, the system instruction, audio output, input/output
> transcription, context-window compression and session resumption. A plain WebSocket client
> connects with that token and `setup: {}`, receives `setupComplete`, a
> `sessionResumptionUpdate`, a spoken turn with incremental output transcription, and
> `usageMetadata`. A reconnect with the captured resumption handle succeeds under a locked
> token. The chosen model id is recorded and the rate card is checked.

## Result: PARTIAL — automated path PASS (2026-12-13); browser microphone, `goAway` and the 120-minute soak remain manual

## Measured

- **Token creation:** `POST https://generativelanguage.googleapis.com/v1beta/auth_tokens` with
  `x-goog-api-key`. Body: `uses`, `expireTime`, `newSessionExpireTime`,
  `bidiGenerateContentSetup`. The response contains only `name` (an `auth_tokens/…` id); the
  expiry stamps are not echoed, so the server computes them from its own issue time.
  `liveConnectConstraints` is **not** accepted by the REST endpoint; `bidiGenerateContentSetup`
  is.
- **Locked fields accepted:** `model`, `systemInstruction`, `generationConfig.responseModalities
  = ["AUDIO"]`, `inputAudioTranscription`, `outputAudioTranscription`,
  `contextWindowCompression.slidingWindow`, `sessionResumption`.
- **Connect method:** `wss://generativelanguage.googleapis.com/ws/google.ai.generativelanguage.v1beta.GenerativeService.BidiGenerateContentConstrained?access_token=<token>`.
  The sibling `BidiGenerateContent` method rejects every ephemeral token with close code `1008
  "Permission denied on the service."`, even though a raw API key connects to it successfully.
  This is the one non-obvious fact the implementation depends on.
- **Locked setup:** with a locked token, `{"setup":{}}` is accepted and `setupComplete` arrives;
  `{"setup":{"model":"models/gemini-4-live"}}` is also accepted. The locked instruction stays
  server-side either way.
- **Resumption:** the first `sessionResumptionUpdate` (`{newHandle, resumable:true}`) arrives
  immediately after `setupComplete`, before any turn. Reconnecting with a fresh locked token and
  `{"setup":{"sessionResumption":{"handle":"<handle>"}}}` reaches `setupComplete`. A handle also
  works with an unlocked token.
- **Turn:** `clientContent` produced audio parts and incremental `serverContent.outputTranscription.text`
  chunks, then `generationComplete` and `turnComplete`. Empty `{}` messages are interleaved and
  must be ignored.
- **Usage:** `usageMetadata` per generation carries `promptTokenCount`, `responseTokenCount`,
  `thoughtsTokenCount`, `totalTokenCount` and modality details (`responseTokensDetails:
  [{modality:"AUDIO", tokenCount}]`). Deltas are reportable.
- **Background steering:** a `clientContent` turn with `turnComplete: false` produced no model
  event for 12 seconds (no audio, no turn), and the following `clientContent` with
  `turnComplete: true` produced the next question. This is the mechanism the per-turn steering
  note uses (R5): it appends context without triggering a turn or replacing the locked preamble.
- **Model:** `models/gemini-4-live` is listed with `supportedGenerationMethods: ["bidiGenerateContent"]`.
  Token creation does **not** validate the model — a bogus model id returned `200` — so the model
  must be verified at connect time.

## Choices

- `Gemini__LiveModelId`: `gemini-4-live`
- `Gemini__ApiVersion`: `v1beta` (token creation and the constrained socket both work on it)
- Rate card for `gemini-4-live` (paid Standard, 2026-12-13): audio input $3.00 / 1M tokens
  ($0.005/min), audio output $12.00 / 1M tokens ($0.018/min). The existing rate card is
  token-based with one input and one output rate, so it uses the audio rates; text prompt tokens
  ($0.75 / 1M) are therefore priced conservatively high.
- WebSocket method: `BidiGenerateContentConstrained`
- Client setup under locked constraints: `{ "setup": {} }`
- Token lifetime: 30 minutes (`expireTime`), new-session window 5 minutes
  (`newSessionExpireTime`), `uses: 1`
- Resumption handle: passed by the client in `setup.sessionResumption.handle` under locked
  constraints; no server-side handle lock is needed

## Notes

Remaining manual verification (release gates, `docs/setup/voice-verification.md`): a real
microphone round trip, a live `goAway` before the ~10-minute connection reset, compression over a
>15-minute session, and the 120-minute soak. The scripted evidence used the paid key from user
secrets and no microphone.
