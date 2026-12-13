# Voice verification (manual release gates)

Voice is not shipped until every gate below passes on a real browser with a real
microphone and the paid Gemini key. Automated tests cover the token constraints,
segment persistence, turn mapping and reconnect policy; these gates cover the
parts only a human with audio hardware can observe. Record each result (date,
browser, model id, pass/fail and notes) in the table at the end — do not tick a
gate from scripted evidence alone.

## Configuration under test

- `Gemini__LiveModelId` = `gemini-4-live`
- `Gemini__RateCard__Models__gemini-4-live__InputPerMillionUsd` = 3
- `Gemini__RateCard__Models__gemini-4-live__OutputPerMillionUsd` = 12
- `AiBudget__LiveInputTokensPerMinute` = 1500
- `AiBudget__LiveOutputTokensPerMinute` = 750
- `VoiceConsent__CurrentVersion` = `2026-12-13`
- `Gemini__ApiKey` set (user-secrets locally; never committed)

Setup for every gate: sign in, accept AI consent and voice consent, create a
voice interview, and start it. Keep the browser tab audible and watch the
voice room state text.

## Gate 1 — First question round trip

Steps:

1. Start a voice interview and allow microphone access.
2. Listen for the interviewer's first question without speaking.
3. Answer aloud; confirm the room shows your answer text while you speak.

Expected observations:

- The session connects with the locked token (no console permission errors).
- You hear a spoken question; the room shows "AI speaking", then "Listening".
- Your spoken answer appears as text and is saved as the Turn's answer.

## Gate 2 — `goAway` reconnect without losing the conversation

Steps:

1. Stay in a voice interview long enough for the provider to send `goAway`
   (the ~10-minute connection reset), or disconnect/reconnect the network.
2. Keep speaking after the reset.

Expected observations:

- The room shows "Reconnecting…" and returns to "Listening"/"AI speaking".
- The conversation continues on the same question thread; no answer text is
  lost or duplicated in the transcript afterwards.

## Gate 3 — Page reload resumes from the saved summary

Steps:

1. Mid-interview (after at least one answered Turn), reload the page.
2. Reconnect and continue speaking.

Expected observations:

- The room reloads into the same interview at the correct Turn index.
- The interviewer continues coherently from the saved transcript/summary,
  without repeating completed questions.

## Gate 4 — Expired provider handle produces a fresh session with continuity

Steps:

1. Let the Live token expire (30 minutes) or the resumption handle lapse
   (provider handles live about two hours), then reconnect.

Expected observations:

- A fresh token is minted (`live-token` called again) and a fresh session
  starts with `{"setup":{}}`.
- The interviewer still has continuity from the persisted summary; earlier
  Turns remain in the transcript exactly once.

## Gate 5 — 120-minute soak with compression and recovery

Steps:

1. Run a full 120-minute voice interview (headphones, unattended audio is not
   sufficient — speak answers throughout).
2. At 90 minutes, note the warning; at 120 minutes, confirm the session ends.
3. Reload and open the transcript/report.

Expected observations:

- The 90-minute warning appears ("You are past the 90-minute mark. The session
  ends at 120 minutes.").
- Context compression keeps the session coherent past 15 minutes and beyond
  the provider's per-connection limits.
- The session ends at 120 minutes; the transcript contains every Turn once,
  and the report generates from the voice Turns.

## Results

| Gate | Date | Browser / OS | Model id | Result | Notes |
|---|---|---|---|---|---|
| 1. First question round trip | | | | | |
| 2. `goAway` reconnect | | | | | |
| 3. Reload resume | | | | | |
| 4. Expired handle fresh session | | | | | |
| 5. 120-minute soak | | | | | |
