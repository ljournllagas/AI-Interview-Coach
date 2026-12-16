# Voice troubleshooting runbook

Voice diagnostics are structured, flat JSON events written to the API's stdout so Cloud Logging
indexes them as `jsonPayload`. Browser events are batched and sent to
`POST /api/v1/voice-diagnostics/events` (authenticated and antiforgery-protected), then normalized
and written with `source: "client"`; API events use `source: "api"`.

## Privacy and limits

- No audio, transcript text, prompts, tokens, or user email are logged in voice events.
  `interviewId` is the correlation key; the database maps it to the owner.
- Browser messages/exception messages are truncated and token-like query values are redacted.
- Envelope: `schemaVersion` (1), `appVersion`, `ts`, `level`, `source`, `event`, `interviewId`,
  optional `connectionId`, `attempt`, `turnIndex`, `segmentId`, `usageId`, error fields, and flat
  metric fields. Server errors also include `exceptionType`, `exceptionMessage`, `stackTrace`.
- Client ingest caps: 100 events and 64 KB per request, 600 events per minute per interview and per
  user. Overflow returns `204` and emits one aggregate `voice.api.client_events.dropped` warning
  (throttled to once per minute per key). Invalid events produce one aggregate
  `voice.api.client_events.rejected` warning.
- Retry policy: browser batches every 2 seconds or 20 events (pagehide/visibility flush with
  `keepalive`), retry once on transport/5xx failure, drop on 401/403, bounded at 200 queued events.
  Diagnostics never block or fail the voice session.
- Cloud Logging default retention applies; there is no separate database table or export.

## Correlation

- `interviewId`: the interview GUID from the page URL.
- `connectionId`: browser-generated UUID per socket/token attempt. The browser sends it on
  `POST /api/v1/interviews/{id}/live-token` as `X-Voice-Connection-Id` and in every client event.
- `attempt`: starts at 1 and increments for every new connection attempt (including reconnects).
- `turnIndex`, `segmentId`, `usageId`: link client transcript posts to API segment batches,
  materialized turns, evaluations and live usage rows.

## Event catalog

### Browser (`voice.client.*`)

Lifecycle: `connect.requested`, `consent.required`, `mic.requested`, `mic.granted`, `mic.denied`,
`mic.capture.started`, `mic.capture.failed`, `token.requested`, `token.received`, `token.failed`,
`socket.opening`, `socket.opened`, `setup.sent`, `setup.completed`, `setup.failed`,
`kickoff.sent`, `resumption.updated`, `go_away`, `socket.closed`, `reconnect.scheduled`,
`session.failed`.

Data/control: `answer.submitted`, `transcript.posting`, `transcript.posted`,
`transcript.post_failed`, `steering.received`, `steering.sent`, `audio.playback_failed`,
`mute.changed`, `pause.requested`, `pause.succeeded`, `pause.failed`, `continue_in_text.requested`,
`continue_in_text.succeeded`, `continue_in_text.failed`, `end.requested`, `end.succeeded`,
`end.failed`.

Health: `session.health` every 60 seconds while the room is mounted; `session.summary` on unmount.
Fields include `audioFramesSent`, `audioFramesReceived`, `audioChunksPlayed`, `reconnectCount`,
`socketState`, `queuedEvents`, `droppedEvents`.

### API (`voice.api.*`)

`token.issued`, `token.rejected`, `token.failed`, `segment_batch.accepted`,
`segment_batch.rejected`, `turn.materialized`, `evaluation.completed`, `evaluation.failed`,
`steering.queued`, `usage.recorded`, `usage.overrun`, `continue_in_text.succeeded`,
`continue_in_text.failed`, `client_events.rejected`, `client_events.dropped`.

## Standard queries

Set the project first (or pass `--project interviewcoach-prod-jzle`):

```powershell
$project = "interviewcoach-prod-jzle"
$interviewId = "0f410b78-1e15-460c-9154-8a69e6733edd"
$cutoff = (Get-Date).AddHours(-2).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ")
```

All voice events for one interview, oldest first:

```powershell
$filter = "resource.type=`"cloud_run_revision`" AND resource.labels.service_name=`"interviewcoach-api`" AND timestamp>=`"$cutoff`" AND jsonPayload.interviewId=`"$interviewId`""
gcloud logging read $filter --project $project --order=asc --limit=500 --format="table(timestamp,jsonPayload.level,jsonPayload.source,jsonPayload.event,jsonPayload.connectionId,jsonPayload.attempt,jsonPayload.closeCode,jsonPayload.reason)"
```

Warnings and errors only:

```powershell
$filter = "resource.type=`"cloud_run_revision`" AND resource.labels.service_name=`"interviewcoach-api`" AND timestamp>=`"$cutoff`" AND jsonPayload.interviewId=`"$interviewId`" AND (jsonPayload.level=`"warning`" OR jsonPayload.level=`"error`")"
gcloud logging read $filter --project $project --order=asc --limit=200 --format=json
```

Client ingest health (drops/rejections) across all interviews:

```powershell
$filter = "resource.type=`"cloud_run_revision`" AND resource.labels.service_name=`"interviewcoach-api`" AND timestamp>=`"$cutoff`" AND (jsonPayload.event=`"voice.api.client_events.dropped`" OR jsonPayload.event=`"voice.api.client_events.rejected`")"
gcloud logging read $filter --project $project --order=desc --limit=100 --format="table(timestamp,jsonPayload.event,jsonPayload.reason,jsonPayload.droppedCount,jsonPayload.rejected,jsonPayload.interviewId)"
```

## First checks for common symptoms

- **Stuck on “Connecting…”**: check `token.issued`, then `socket.opening`, `socket.opened`,
  `setup.sent`, `setup.completed`, `kickoff.sent`. A socket that opens but never sends
  `setup.completed` triggers `setup.failed` with `reason: "timeout"`, followed by
  `reconnect.scheduled`. Repeated binary-frame parsing failures were caused by browsers receiving
  `Blob` frames; the client now requests `arraybuffer` and decodes both.
- **Connected and “Listening” but no question arrives**: confirm `kickoff.sent` appears after
  `setup.completed`. Gemini Live stays silent on a fresh constrained socket until the client sends a
  `clientContent` kickoff turn; resumptions with a handle continue without one. Check the next
  `session.health` shows `audioFramesReceived` and `audioChunksPlayed` increasing after kickoff.
- **Answer cut off on pauses / no clear end of answer**: the locked Live token sets
  `realtimeInputConfig.automaticActivityDetection` to `silenceDurationMs: 1800`,
  `endOfSpeechSensitivity: "END_SENSITIVITY_LOW"`, `prefixPaddingMs: 300`. Gemini input
  transcription is emitted when the user turn ends; the room shows local “Hearing you...” from mic
  level while speaking, then `answer.submitted` when the user selects **Done answering** (which
  sends `realtimeInput.audioStreamEnd` and pauses mic frames until the model finishes its turn).
  Gemini audio playback is dispatched immediately and never waits behind transcript POSTs.
- **Interview does not end after the closing message**: the Live instruction requires Gemini to
  include `Our interview is complete.` in its final message and to ask no question after it. The
  client detects that closing sentence from output transcription, waits for `turnComplete` and
  audio playback to finish, flushes, then posts `/complete` with `end.requested` and
  `reason: "model_completed"`. Closing output is not materialized as a new unanswered Turn. Check
  `end.requested` / `end.succeeded` / `end.failed` and the `/complete` status if automatic ending
  fails.
- **Slow transcript persistence**: answer evaluation runs in the background, so
  `segment_batch.accepted` latency should stay low while `voice.api.evaluation.completed` or
  `.failed` appears later for the same `turnId`. A long `segment_batch.accepted` latency points to
  the database or AI call blocking again.
- **Reconnect loop**: inspect `socket.closed` (`closeCode`, `reason`, `setupComplete`),
  `session.failed` and `reconnect.scheduled` (`delayMs`, `failures`).
- **No questions/answers persisted**: compare `transcript.posting` / `transcript.posted` /
  `transcript.post_failed` on the client with `segment_batch.accepted` / `segment_batch.rejected`,
  `turn.materialized`, `evaluation.completed` / `evaluation.failed`, and `usage.recorded`.
- **Budget pause**: look for `usage.overrun` and `segment_batch.accepted` with `paused: true`.
- **Fallback problems**: `continue_in_text.requested/failed` client events and
  `voice.api.continue_in_text.failed` (`reason`) identify provider vs state conflicts.

## Local debugging

Set the browser flag to mirror events to the console; remove it to keep production quiet:

```js
localStorage.setItem("voice-debug", "1");
// ... reproduce, then:
localStorage.removeItem("voice-debug");
```

In non-production, the API writes JSON lines to stdout; in Cloud Run use the queries above.
