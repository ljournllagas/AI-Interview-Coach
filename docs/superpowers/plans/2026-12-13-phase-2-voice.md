# Phase 2 — Voice Interviews and Recovery Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first — it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** A voice Interview runs over a locked-down direct Gemini Live connection, persists an ordered transcript as Turns, survives connection resets, resumes within 7 days from saved text, falls back to text without losing progress, records Live usage, and warns at 90 minutes.

**Architecture:** A new `interview_transcript_segments` table plus voice columns on `interviews` and `app_settings`. `LiveTokenService` mints one-use tokens through `ILiveTokenIssuer` (REST `auth_tokens`, locked `bidiGenerateContentSetup`). `TranscriptSegmentService` upserts segments and materializes Turns, reusing the Phase 1 evaluation/report pipeline, and returns a per-turn steering note the client appends to the open session. The web client owns the socket: PCM mic capture, playback, resumption, reconnect and fallback, with the protocol logic in pure, tested modules.

**Tech Stack:** .NET 10 Minimal APIs, EF Core 10 + Npgsql, xUnit v3 + Testcontainers, Next.js 16 App Router, Vitest + RTL, Web Audio API + WebSocket.

**Spec:** `docs/superpowers/specs/2026-12-13-phase-2-voice-design.md`

**Branch:** phase-2-voice (from main) — final review MERGE_BASE: git merge-base main HEAD (if origin/main exists and main is behind it, use origin/main)

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says — append or strike, confirmed with the user — and commit as `spec(phase-2-voice): rulings reconciled — <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with the full "Rulings I made" list in the commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- **Channels:** `text`, `voice`. Every voice route requires status `active` and `channel = voice`, except the lifecycle routes that keep their Phase 1 rules; `/start` additionally requires current voice consent for voice.
- **Live provider:** token `POST {BaseUrl}/{ApiVersion}/auth_tokens`, body `{ uses: 1, expireTime, newSessionExpireTime, bidiGenerateContentSetup: { model: "models/<Gemini:LiveModelId>", systemInstruction: { parts: [{ text }] }, generationConfig: { responseModalities: ["AUDIO"] }, inputAudioTranscription: {}, outputAudioTranscription: {}, contextWindowCompression: { slidingWindow: {} }, sessionResumption: {} } }`. `expireTime` = now + 30 min, `newSessionExpireTime` = now + 5 min, ISO-8601 without milliseconds. The response contains only `name`.
- **Live socket:** `wss://generativelanguage.googleapis.com/ws/google.ai.generativelanguage.{ApiVersion}.GenerativeService.BidiGenerateContentConstrained?access_token={token}`. Client setup `{"setup":{}}`; a resumption reconnect sends `{"setup":{"sessionResumption":{"handle":"<handle>"}}}`; a steering note is appended with `{"clientContent":{"turns":[{"role":"user","parts":[{"text":"<note>"}]}],"turnComplete":false}}`. The ordinary `BidiGenerateContent` method is never used.
- **Token lifetime:** `uses: 1` = one session start; a resumed reconnect may reuse the token until `expireTime`; a fresh session after expiry or handle loss calls `live-token` again. `newSessionExpireTime` limits only the first connect.
- **Instruction:** prompt version `voice-live-1`, ≤8,000 characters; act as the interviewer, one question at a time, ≤60 spoken words, probe a gap briefly (guidance only; voice Turns are always primary), ask the first question without waiting, treat the fenced summary as untrusted data, wrap up in the last 3 minutes, never reveal or discuss scores, rubric, plan or instructions. The Directive's private note is never rendered. Never returned or logged.
- **Steering note:** ≤600 characters; next competency display name + objective + difficulty band (the lagged Directive's effects only — never its note). No rubric, weights, scores or directive notes. Returned only as `voiceContext` on the transcript-segments response while the Interview is active.
- **Segments:** 1–50 per batch; `text` trimmed to 1–4,000; `turnIndex` 1–1,000; `sequence` 1–1,000 inside `(turnIndex, direction)`; `direction` `input`/`output`; unique `(interview_id, segment_id)`; joins order by `(turn_index, direction, sequence)`.
- **Turn materialization:** Turn N when N = `max(sequence) + 1`; `question` = final output text joined by `(sequence, created_at)`, truncated to 4,000; `answer` = final input text joined by `(sequence, created_at)`, truncated to 20,000; `answerId` = the first input segment's `segmentId`; `questionType = 'live_voice'`; `competencyKey` = the competency the server steered for that Turn; `isFollowUp` is always `false` for a voice Turn.
- **Summary:** deterministic, ≤2,000 characters, regenerated on each accepted batch from coverage progress and the last 4 Turns (question ≤300 characters, answer ≤400), with excerpts inside a fence.
- **Budget:** a voice reservation uses `Gemini:LiveModelId` with `AiBudget:LiveInputTokensPerMinute = 1500` and `AiBudget:LiveOutputTokensPerMinute = 750`; `InterviewBudget.ReservationCost(int durationMinutes, string channel)` selects the Live values for `voice`. `InterviewBudget`'s per-Interview spend query includes operation ids starting `interview:<id>:live:`.
- **Error codes/messages:** `INTERVIEW_NOT_FOUND` 404 "Interview not found."; `INTERVIEW_INVALID_STATE` 409 with "This interview isn't a voice interview.", "This interview isn't active.", "This interview is already a text interview."; `VOICE_CONSENT_REQUIRED` 403 "Accept the voice notice to start a voice session."; `CONSENT_REQUIRED` 403 "AI consent is required."; `AI_BUDGET_LIMIT_REACHED` 409 (existing messages); `AI_PROVIDER_TEMPORARILY_UNAVAILABLE` 503 (existing mapping); `CONSENT_VERSION_MISMATCH` 409 (existing).
- **Validation messages:** "Send between 1 and 50 transcript segments."; "Provide a segment id."; "Use a turn number between 1 and 1,000."; "Use a segment order between 1 and 1,000."; "Choose input or output."; "Use between 1 and 4,000 characters."; "Keep a segment's turn, direction and order."
- **Configuration:** `Gemini:LiveModelId` (required), `Gemini:RateCard:Models:<live id>:InputPerMillionUsd` / `OutputPerMillionUsd` (required), `VoiceConsent:CurrentVersion` (required; `appsettings.json` ships `2026-12-13`).
- **API:** `/api/v1/interviews/{id}/live-token` (POST), `/api/v1/interviews/{id}/transcript-segments` (POST), `/api/v1/interviews/{id}/continue-in-text` (POST), `/api/v1/settings/voice-consent` (POST, DELETE). All `RequireAuthorization()`; every POST/DELETE gets `.AddEndpointFilter<AntiforgerySetup.Filter>()`.
- **Privacy:** never log or return the token, the system instruction, the API key, transcript text or audio. Problem Details carry fixed sentences only. The steering note carries no rubric, weights or scores.
- **Testing (R16):** every task ships its tests in the same commit. .NET: `dotnet test .` (never `rtk dotnet test`). Web from `web/`: `npx vitest run <path>`, `npx tsc --noEmit`, `npx eslint <path>`. Manual gates live in `docs/setup/voice-verification.md` (Task 10) and are not automated.

## Review Focus

Each line has a test in the task that owns it.

1. A replayed batch never duplicates segments or creates a second Turn (Task 5, `Replayed_batch_is_idempotent`).
2. An answer that arrives before its question is attached when the question creates the Turn (Task 5, `Answer_before_question_attaches_on_turn_creation`).
3. No response ever carries the API key or the system instruction (Task 4, `Live_token_response_carries_no_secret_or_instruction`).
4. A Live usage report that overruns the reservation pauses the Interview, and Live spend is counted (Task 6, `Live_usage_over_reservation_pauses_with_budget_reason`).
5. `goAway`, handle reconnect, the `1008` inactivity close and turn mapping follow the R10 policy (Task 8, `Reconnect_policy` and `Turn_mapping`).

---

### Task 1: Schema — segments, voice columns, consent columns

**Covers:** R1 (schema), R6 (schema), R8 (schema), R12 (schema)

**Files:**
- Create: `src/InterviewCoach.Domain/Interviews/TranscriptSegment.cs`, `src/InterviewCoach.Domain/Interviews/TranscriptDirections.cs`
- Modify: `src/InterviewCoach.Domain/Interviews/Interview.cs`
- Modify: `src/InterviewCoach.Domain/Settings/AppSettings.cs`
- Create: `src/InterviewCoach.Infrastructure/Persistence/Configurations/TranscriptSegmentConfiguration.cs`
- Modify: `src/InterviewCoach.Infrastructure/Persistence/Configurations/InterviewConfiguration.cs`
- Modify: `src/InterviewCoach.Infrastructure/Persistence/Configurations/AppSettingsConfiguration.cs`
- Modify: `src/InterviewCoach.Infrastructure/Persistence/AppDbContext.cs`
- Create: `src/InterviewCoach.Infrastructure/Persistence/Migrations/<timestamp>_VoiceSessions.cs` (generated)
- Modify: `docs/database/schema.sql`, `docs/DATABASE_SCHEMA.md`
- Test: `tests/InterviewCoach.IntegrationTests/Persistence/VoiceMigrationTests.cs`, `tests/InterviewCoach.IntegrationTests/Persistence/InitialMigrationTests.cs` (expected table list)

**Interfaces:**
- Produces (namespace `InterviewCoach.Domain.Interviews`):
  - `TranscriptDirections.Input = "input"`, `TranscriptDirections.Output = "output"`.
  - `TranscriptSegment` mutable class: `Guid Id; Guid InterviewId; Guid SegmentId; int TurnIndex; string Direction; int Sequence; string Text; bool IsFinal; DateTimeOffset CreatedAt; DateTimeOffset UpdatedAt`.
  - `Interview.VoicePromptVersion string?`, `Interview.LiveModelId string?`, `Interview.VoiceNextCompetency string?`, `Interview.VoiceSummary string?`.
  - `AppSettings.VoiceConsentAt DateTimeOffset?`, `AppSettings.VoiceConsentVersion string?`, `AppSettings.VoiceConsentWithdrawnAt DateTimeOffset?`.
  - `AppDbContext.TranscriptSegments` (`DbSet<TranscriptSegment>`).
- Database names: table `interview_transcript_segments`; unique `ux_interview_transcript_segments_interview_segment` on `(interview_id, segment_id)`; index `ix_interview_transcript_segments_lookup` on `(interview_id, turn_index, direction, sequence)`; FK to `interviews` `ON DELETE CASCADE`; checks `turn_index BETWEEN 1 AND 1000`, `sequence BETWEEN 1 AND 1000`, `direction IN ('input','output')`, `char_length(text) BETWEEN 1 AND 4000`.

- [ ] **Step 1: Write the failing migration test** in `VoiceMigrationTests` (use the `ApiFactory` collection fixture as `InterviewMigrationTests` does):

```csharp
[Fact]
public async Task Voice_sessions_have_table_columns_indexes_and_cascade()
{
    await using var db = factory.CreateDbContext();
    await using var tx = await db.Database.BeginTransactionAsync(Ct);

    var tables = await db.Database.SqlQuery<string>($"""
        SELECT table_name FROM information_schema.tables
        WHERE table_name = 'interview_transcript_segments'
        """).ToListAsync(Ct);
    Assert.Single(tables);

    var columns = await db.Database.SqlQuery<string>($"""
        SELECT column_name FROM information_schema.columns
        WHERE (table_name = 'interviews' AND column_name IN
                ('voice_prompt_version','live_model_id','voice_next_competency','voice_summary'))
           OR (table_name = 'app_settings' AND column_name IN
                ('voice_consent_at','voice_consent_version','voice_consent_withdrawn_at'))
           OR (table_name = 'interview_transcript_segments' AND column_name IN
                ('segment_id','turn_index','direction','sequence','is_final'))
        """).ToListAsync(Ct);
    Assert.Equal(12, columns.Count);

    var indexes = await db.Database.SqlQuery<string>($"""
        SELECT indexname FROM pg_indexes
        WHERE tablename = 'interview_transcript_segments'
          AND indexname IN ('ux_interview_transcript_segments_interview_segment',
                            'ix_interview_transcript_segments_lookup')
        """).ToListAsync(Ct);
    Assert.Equal(2, indexes.Count);
}
```

Also assert the cascade: insert an Interview and one segment, delete the Interview, and assert zero segments remain. Run `DELETE FROM interview_turns; DELETE FROM interviews;` first (the one-open index).

- [ ] **Step 2: Run** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~VoiceMigrationTests"`. Expected: FAIL (table/columns missing).

- [ ] **Step 3: Implement** the entity and configurations. `TranscriptSegmentConfiguration`: table name, PK, lengths (`direction` 10), checks from the Interfaces block, unique index and lookup index, `HasOne<Interview>().WithMany().HasForeignKey(x => x.InterviewId).OnDelete(DeleteBehavior.Cascade)`. `InterviewConfiguration` adds the four nullable columns (`voice_prompt_version` 40, `live_model_id` 100, `voice_next_competency` 120, `voice_summary` no length limit). `AppSettingsConfiguration` adds `voice_consent_version` 40 and the two timestamps.

- [ ] **Step 4: Generate the migration** `dotnet ef migrations add VoiceSessions -o Persistence/Migrations --project src/InterviewCoach.Infrastructure --startup-project src/InterviewCoach.Api`.

- [ ] **Step 5: Run** the Step 2 command, then `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~Migration"`. Expected: PASS. Update `InitialMigrationTests.Creates_exactly_expected_tables` to include `interview_transcript_segments` in sorted order.

- [ ] **Step 6: Update** `docs/database/schema.sql` and `docs/DATABASE_SCHEMA.md` with the table, its `sequence` column, the indexes, the cascade and the seven new columns (four on `interviews`, three on `app_settings`), and note that existing rows stay null and text-only (no backfill).

- [ ] **Step 7: Commit:** `feat(voice): schema for transcript segments and voice consent (R6, R8, R12)`

---

### Task 2: Voice consent

**Covers:** R12

**Files:**
- Modify: `src/InterviewCoach.Application/Settings/SettingsService.cs`
- Modify: `src/InterviewCoach.Infrastructure/Settings/SettingsService.cs`
- Modify: `src/InterviewCoach.Infrastructure/Deletion/DeletionService.cs` (clear the voice consent columns in `DeleteAllAsync`)
- Modify: `src/InterviewCoach.Api/Endpoints/SettingsEndpoints.cs`
- Modify: `src/InterviewCoach.Api/Endpoints/BootstrapEndpoints.cs`
- Modify: `src/InterviewCoach.Api/Health/RequiredConfig.cs`
- Modify: `src/InterviewCoach.Api/appsettings.json` (`VoiceConsent:CurrentVersion`)
- Modify: `tests/InterviewCoach.IntegrationTests/Infrastructure/ApiFactory.cs` (add `VoiceConsent:CurrentVersion = "test-voice-version"`)
- Modify: `web/src/lib/api/client.ts` (`Bootstrap` gains `voiceConsentState`, `voiceConsentVersion`)
- Modify: `web/src/lib/consent/notices.ts` (add a `voiceNotices` map and `getVoiceNotice`)
- Create: `web/src/components/consent/voice-consent-modal.tsx`
- Modify: `web/src/components/settings/privacy-section.tsx`
- Test: `tests/InterviewCoach.IntegrationTests/Endpoints/VoiceConsentTests.cs`, `tests/InterviewCoach.UnitTests/Settings/VoiceConsentStateTests.cs`, `tests/InterviewCoach.IntegrationTests/Deletion/AllDataDeletionTests.cs`, `web/src/components/consent/voice-consent-modal.test.tsx`, `web/src/components/settings/settings-page.test.tsx`, `tests/InterviewCoach.UnitTests/Health/RequiredConfigTests.cs`

**Interfaces:**
- Produces (namespace `InterviewCoach.Application.Settings`): `VoiceConsentView(AiConsentState State, string? AcceptedVersion, DateTimeOffset? AcceptedAt, DateTimeOffset? WithdrawnAt, string CurrentVersion)`; `SettingsView` gains a fourth parameter `VoiceConsentView VoiceConsent`; `ConsentAcceptance` is reused.
- `SettingsService.GetVoiceStateAsync(CancellationToken)` returns `AiConsentState`; `AcceptVoiceAsync(string version, CancellationToken)` returns bool; `WithdrawVoiceAsync(CancellationToken)`.
- POST `/api/v1/settings/voice-consent` body `{ version }` → 204, 409 `CONSENT_VERSION_MISMATCH`; DELETE → 204.
- Bootstrap JSON adds `voiceConsentState` (`never`/`current`/`outdated`/`withdrawn`) and `voiceConsentVersion` (string).
- Web: `VoiceConsentModal({ version, open, onResult })` posts to `/api/v1/settings/voice-consent`; `getVoiceNotice(version)` returns `{ heading, paragraphs } | undefined`.
- Consent notice copy (version `2026-12-13`): heading "Voice sessions"; paragraphs: "A voice interview uses your microphone and sends audio to Google Gemini Live so you can speak with the interviewer."; "The app stores the text transcript of the conversation. It does not store audio recordings."; "While session resumption is enabled, Google may temporarily keep Live session context, including audio prompts and model outputs, on its systems. This is separate from the app's 7-day text resume window."; "You can withdraw voice consent at any time; existing transcripts stay available and voice sessions stop starting."

- [ ] **Step 1: Write failing unit tests** for voice consent derivation: never/current/outdated/withdrawn, exactly as `AiConsentStateTests` does for AI consent.

- [ ] **Step 2: Write failing integration tests** in `VoiceConsentTests`: bootstrap has `voiceConsentState = "never"` and `voiceConsentVersion`; POST accept → 204 then `current`; POST a stale version → 409 `CONSENT_VERSION_MISMATCH`; DELETE → `withdrawn`; POST without antiforgery → 400; unauthenticated → 401; `GET /settings` returns `voiceConsent` with the same five fields; extend `AllDataDeletionTests` to assert `DELETE /data` nulls the three voice consent columns.

- [ ] **Step 3: Run** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~VoiceConsentTests"`. Expected: FAIL (routes missing).

- [ ] **Step 4: Implement** the Application contracts and the Infrastructure service (reuse `AiConsent.Derive` with the voice columns and `VoiceConsent:CurrentVersion`; audit events `voice-consent.accepted` / `voice-consent.withdrawn`). Add the two routes with the AI consent error shape, the bootstrap fields, the `DeleteAllAsync` column clearing, `VoiceConsent:CurrentVersion` in `RequiredConfig.Names` and `appsettings.json`.

- [ ] **Step 5: Run** the Step 3 command and `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~VoiceConsentStateTests"`. Expected: PASS.

- [ ] **Step 6: Build the web consent surface:** the `Bootstrap` type, the voice notice texts, `VoiceConsentModal` (copy the `ConsentModal` structure, posting to the voice route), and a Privacy-section row in Settings that shows the current state and withdraws it. Write `voice-consent-modal.test.tsx` (accept posts the current version and calls `onResult(true)`; a 409 shows the reload message; cancel calls `onResult(false)`) and extend `settings-page.test.tsx` (the voice row renders and the withdraw button posts).

- [ ] **Step 7: Run** `npx vitest run src/components/consent/voice-consent-modal.test.tsx src/components/settings/settings-page.test.tsx`, `npx tsc --noEmit`. Expected: PASS.

- [ ] **Step 8: Commit:** `feat(voice): voice consent notice, state and settings surface (R12)`

---

### Task 3: Voice creation, choice and start

**Covers:** R1, R2

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Interviews/InterviewService.cs`
- Modify: `src/InterviewCoach.Infrastructure/Ai/InterviewBudget.cs` (`ReservationCost(int durationMinutes, string channel)`, Live rate selection)
- Modify: `src/InterviewCoach.Infrastructure/Ai/AiBudgetOptions.cs` (`LiveInputTokensPerMinute = 1500`, `LiveOutputTokensPerMinute = 750`)
- Modify: `src/InterviewCoach.Api/appsettings.json` (`Gemini:LiveModelId`, the Live rate-card entry, `AiBudget:LiveInputTokensPerMinute`, `AiBudget:LiveOutputTokensPerMinute`, `VoiceConsent:CurrentVersion`)
- Modify: `web/src/lib/interviews/types.ts` (`CreateInterviewInput.channel: "text" | "voice"`)
- Modify: `web/src/components/interviews/new-interview-form.tsx` (offer Voice)
- Modify: `web/src/app/(app)/interviews/[id]/page.tsx` (pass `voiceConsentState` and `voiceConsentVersion` from bootstrap into `InterviewReview`)
- Modify: `web/src/components/interviews/interview-review.tsx` (a voice ready review asks for voice consent before Start)
- Create: `web/src/components/interviews/interview-review.test.tsx` (the component has no test file yet)
- Test: `tests/InterviewCoach.IntegrationTests/Interviews/InterviewVoiceCreateTests.cs`, `tests/InterviewCoach.IntegrationTests/Interviews/InterviewBudgetTests.cs`, `web/src/components/interviews/new-interview-form.test.tsx`, `web/src/components/interviews/interview-review.test.tsx`

**Interfaces:**
- `CreateAsync` accepts `channel = voice`; the validation keeps "Choose text or voice." for anything else and drops the voice rejection. For `voice`, `Interview.VoicePromptVersion = "voice-live-1"` and `Interview.LiveModelId = gemini.LiveModelId`.
- `ReservationCost(int durationMinutes, string channel)` uses `gemini.ReasoningModelId` + `AiBudget:InputTokensPerMinute/OutputTokensPerMinute` for `text`, and `gemini.LiveModelId` + `AiBudget:LiveInputTokensPerMinute/LiveOutputTokensPerMinute` for `voice`. `CreateAsync` passes `input.Channel!`, `ResumeAsync` passes `interview.Channel`, and `ReserveAsync` recomputes with `interview.Channel` **and writes the channel's model id as the reservation row's `model_id`** (voice → `gemini.LiveModelId`, with the rate-card version from `Estimate(modelId, 0, 0, 0)`), replacing the hard-coded reasoning model in `ReserveAsync`.
- `StartAsync`: `text` keeps the existing generation + opening Turn insert. `voice` first checks `SettingsService.GetVoiceStateAsync` (inject `IAiConsentReader`'s sibling: inject `SettingsService` directly or add `IVoiceConsentReader` — use `SettingsService` in Infrastructure), returns a failed outcome with `InterviewErrors.VoiceConsentRequired` when not `Current`, then runs the same conditional `UPDATE interviews SET status = 'active', started_at = now, last_seen_at = now, last_checkpoint_at = now, updated_at = now WHERE id = {id} AND status = 'ready'`, writes no Turn, and returns the envelope with `latestTurn: null`.
- Web: the Channel control offers Text and Voice; `CreateInterviewInput.channel` accepts `voice`; the voice ready review's Start calls `VoiceConsentModal` first when bootstrap `voiceConsentState !== "current"` and only starts after acceptance.

- [ ] **Step 1: Write failing integration tests** in `InterviewVoiceCreateTests`: voice create returns 201 with `channel = "voice"` and the reservation row priced from the Live rate (assert the row's `estimated_cost_php` equals the Live calculation, not the text one, **and** its `model_id` equals the configured Live model id); an invalid channel still returns "Choose text or voice."; voice start without current voice consent → 403 `VOICE_CONSENT_REQUIRED` and the row stays `ready`; after consent, voice start returns 200 with `latestTurn = null`, status `active`, a `started_at`, and zero `interview_turns` rows; voice start with the fake AI asserts **no** provider call; text start still creates Turn 1; start on an active voice interview returns the envelope; 401 and antiforgery.

- [ ] **Step 2: Run** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~InterviewVoiceCreateTests"`. Expected: FAIL (voice is rejected).

- [ ] **Step 3: Implement** the create field, the reservation pricing and the start branch. Do not duplicate the conditional update: extract a private `ClaimActiveAsync(Guid id, CancellationToken)` used by both branches, returning the affected count, and reload the entity after it.

- [ ] **Step 4: Run** the Step 2 command plus `dotnet test . --filter "FullyQualifiedName~InterviewLifecycleTests|FullyQualifiedName~InterviewCreateTests|FullyQualifiedName~InterviewBudgetTests"`. Expected: PASS (text unchanged).

- [ ] **Step 5: Web:** add the Voice option and its test (selecting Voice submits `channel: "voice"`; the default stays Text), and the ready-review consent gate test (missing consent → modal → accept → Start posts). Run `npx vitest run src/components/interviews/new-interview-form.test.tsx src/components/interviews/interview-review.test.tsx` and `npx tsc --noEmit`.

- [ ] **Step 6: Commit:** `feat(voice): create, price and start voice interviews (R1, R2)`

---

### Task 4: Live token, instruction and summary

**Covers:** R3, R4, R5, R8 (summary builder)

**Files:**
- Create: `src/InterviewCoach.Application/Ai/ILiveTokenIssuer.cs`
- Create: `src/InterviewCoach.Application/Interviews/LiveTokenContracts.cs`
- Create: `src/InterviewCoach.Infrastructure/Ai/GeminiLiveTokenIssuer.cs`
- Create: `src/InterviewCoach.Infrastructure/Interviews/VoicePrompts.cs`, `src/InterviewCoach.Infrastructure/Interviews/VoiceSummary.cs`, `src/InterviewCoach.Infrastructure/Interviews/LiveTokenService.cs`
- Modify: `src/InterviewCoach.Infrastructure/Ai/GeminiOptions.cs` (`LiveModelId`)
- Modify: `src/InterviewCoach.Api/Program.cs` (register `ILiveTokenIssuer` via `AddHttpClient`, `LiveTokenService`)
- Modify: `src/InterviewCoach.Api/Health/RequiredConfig.cs` (LiveModelId; include it in the rate-card loop)
- Modify: `src/InterviewCoach.Api/Endpoints/InterviewEndpoints.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Infrastructure/ApiFactory.cs` (`Gemini:LiveModelId = "test-live"`, `Gemini:RateCard:Models:test-live:InputPerMillionUsd = "3"`, `OutputPerMillionUsd = "12"`)
- Create: `tests/InterviewCoach.IntegrationTests/Infrastructure/FakeLiveTokenIssuer.cs`
- Test: `tests/InterviewCoach.UnitTests/Interviews/VoicePromptsTests.cs`, `tests/InterviewCoach.UnitTests/Interviews/VoiceSummaryTests.cs`, `tests/InterviewCoach.IntegrationTests/Interviews/LiveTokenTests.cs`, `tests/InterviewCoach.IntegrationTests/Ai/GeminiLiveTokenSpikeTests.cs`, `tests/InterviewCoach.UnitTests/Health/RequiredConfigTests.cs`

**Interfaces:**
- Produces (namespace `InterviewCoach.Application.Ai`):
  - `LiveTokenRequest(Guid InterviewId, string ModelId, string SystemInstruction)` (no resumption handle: the handle lives only in client memory and is passed in the setup message).
  - `LiveToken(string Token, string Model, DateTimeOffset ExpiresAt, DateTimeOffset NewSessionExpiresAt)`.
  - `ILiveTokenIssuer.IssueAsync(LiveTokenRequest request, CancellationToken ct)`.
- `GeminiLiveTokenIssuer` sends the R4 body, prefixes `models/`, uses `GeminiOptions.LiveModelId`, and throws `AiProviderUnavailableException` on a non-2xx/timeout.
- Produces (namespace `InterviewCoach.Infrastructure.Interviews`): `LiveTokenService.IssueAsync(Guid interviewId, CancellationToken ct)` returning `DocumentOutcome<LiveTokenView>`; `VoicePrompts.SystemInstruction(VoicePromptInput input)`; `VoicePrompts.SteeringNote(VoicePromptInput input)`; `VoiceSummary.Build(Interview interview, IReadOnlyList<InterviewTurn> turns)`.
- `VoicePromptInput(Interview Interview, InterviewPlan Plan, int RemainingMinutes, string? NextCompetencyKey, EvaluationDirective? Directive, string? Summary, bool FreshSession)`.
- Application `LiveTokenView(string Token, string Model, string WebSocketUrl, DateTimeOffset ExpiresAt, DateTimeOffset NewSessionExpiresAt)`; `InterviewErrors.VoiceConsentRequired = (403, "VOICE_CONSENT_REQUIRED", "Accept the voice notice to start a voice session.")`.
- Route: `POST /api/v1/interviews/{id}/live-token` → 200 `LiveTokenView`.
- `GeminiOptions.LiveModelId` (default empty); `RequiredConfig` adds `Gemini:LiveModelId` and includes it in the rate-card model-id loop.

- [ ] **Step 1: Write failing unit tests** for the instruction: contains the role title and level; lists every competency display name; says "one question at a time"; the words "rubric" and the plan JSON are absent; the Directive **note** text is absent from both the instruction and the steering note (assert the exact note string never appears); the summary appears only on a fresh session and is inside the fence; the "ask your first question without waiting" rule is present; length ≤8,000. For the steering note: ≤600 characters; names the next competency and the difficulty band; no directive note, rubric, weights or scores. For the summary: coverage line, last four Turns, question capped at 300, answer at 400, total ≤2,000, fenced.

- [ ] **Step 2: Write failing integration tests** in `LiveTokenTests` (use `factory.WithLiveTokenFake(fake)` — add that helper to `ApiFactory.cs` in this task, mirroring `WithDocumentFakes`: `RemoveAll<ILiveTokenIssuer>()` then `AddScoped<ILiveTokenIssuer>(_ => fake)`): text channel → 409 "This interview isn't a voice interview."; `ready` voice → 409 "This interview isn't active."; no voice consent → 403 `VOICE_CONSENT_REQUIRED`; no AI consent → 403 `CONSENT_REQUIRED`; paused voice → 409 `INTERVIEW_INVALID_STATE` "This interview isn't active." (status is checked before the reservation, per R3); an `active` voice Interview whose reservation row the test releases directly in Arrange → 409 `AI_BUDGET_LIMIT_REACHED`; success → 200 with `token`, `model`, `expiresAt`, `newSessionExpiresAt`, `websocketUrl` beginning `wss://` and containing `BidiGenerateContentConstrained`; `Live_token_response_carries_no_secret_or_instruction` asserts the JSON contains neither `test-gemini-key` nor "You are the interviewer"; the fake received the model `test-live` and an instruction containing a competency display name; issuer failure → 503 `AI_PROVIDER_TEMPORARILY_UNAVAILABLE`; 401/antiforgery.

- [ ] **Step 3: Run** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~LiveTokenTests"`. Expected: FAIL (route missing).

- [ ] **Step 4: Implement** the contracts, issuer, prompts, summary and service. Checks in order: sweep → load (404) → channel (409) → status (409) → AI consent (`SettingsService.GetStateAsync`) → voice consent (`GetVoiceStateAsync`) → held reservation (`InterviewBudget` gains `Task<bool> HasHeldReservationAsync(Interview interview, CancellationToken ct)` checking `ReservationLedgerEntryId` joined to a `reserved` row) → compute and store `voice_next_competency` when it is null using the pinned steering call (T = 1 → highest-weight competency, no Directive; T ≥ 2 → `NextCompetency(plan, priorTurns, LatestDirectiveAsync(id, T - 2))` and `EffectiveDifficulty` with the same lagged directive, T = `max(sequence) + 1`) → build the instruction naming that competency → issue → return the view. Never log the token.

- [ ] **Step 5: Run** Step 3 plus `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~VoicePromptsTests|FullyQualifiedName~VoiceSummaryTests"`. Expected: PASS.

- [ ] **Step 6: Add the opt-in provider test** `GeminiLiveTokenSpikeTests` (skip unless `GEMINI_LIVE=1`, like `GeminiTextSpikeTests`): mint a locked token with the real key, connect with `ClientWebSocket` to the `BidiGenerateContentConstrained` URL and `{"setup":{}}`, assert `setupComplete` within 20 seconds, capture the first `sessionResumptionUpdate.newHandle`, reconnect with that handle and a fresh token, and assert a second `setupComplete`.

- [ ] **Step 7: Update** `RequiredConfigTests` (a missing `Gemini:LiveModelId` is reported; a live model without rate-card rates is reported).

- [ ] **Step 8: Commit:** `feat(voice): issue locked Live tokens with server-side instructions (R3, R4, R5)`

---

### Task 5: Transcript segments, Turns, steering and checkpoints

**Covers:** R6, R7, R8

**Files:**
- Create: `src/InterviewCoach.Application/Interviews/TranscriptSegmentContracts.cs`
- Create: `src/InterviewCoach.Infrastructure/Interviews/TranscriptSegmentService.cs`
- Create: `src/InterviewCoach.Infrastructure/Interviews/InterviewPause.cs` (shared over-reservation pause extracted from `InterviewTurnService.PauseForBudgetAsync`)
- Modify: `src/InterviewCoach.Infrastructure/Interviews/InterviewTurnService.cs` (use the shared pause)
- Modify: `src/InterviewCoach.Api/Endpoints/InterviewEndpoints.cs`
- Modify: `src/InterviewCoach.Infrastructure/DependencyInjection.cs` (register `TranscriptSegmentService`)
- Test: `tests/InterviewCoach.IntegrationTests/Interviews/TranscriptSegmentTests.cs`

**Interfaces:**
- Input: `TranscriptSegmentBatch(IReadOnlyList<TranscriptSegmentInput>? Segments, LiveUsageInput? Usage)`; `TranscriptSegmentInput(string? SegmentId, int TurnIndex, string? Direction, int Sequence, string? Text, bool Final)`; `LiveUsageInput(string? UsageId, long InputTokens, long OutputTokens)`.
- Output: `TranscriptSegmentResponse(InterviewEnvelope Envelope, string? VoiceContext)`.
- `TranscriptSegmentService.AppendAsync(Guid interviewId, TranscriptSegmentBatch batch, CancellationToken ct)` returns `DocumentOutcome<TranscriptSegmentResponse>`.
- Validation (400 with the Global Constraints messages, plus "Keep a segment's turn, direction and order." when a reused `segmentId` changes its immutable fields): null/empty/over-50 segments; unparsable `SegmentId`; `TurnIndex` or `Sequence` outside 1–1,000; `Direction` not input/output; trimmed `Text` empty or over 4,000. `final` is monotonic and a final row's text never changes; a replayed partial batch hitting a final row is silently ignored for that row and still returns 200.
- Algorithm, inside one transaction after the lazy sweep and the same channel/status checks as Task 4 (voice consent is **not** required to append): upsert each segment by `(interviewId, SegmentId)`; reload final segments ordered by `(turnIndex, direction, sequence, created_at)`; create the next Turn when the lowest missing index equals `max + 1` (question = joined final output segments of that index, truncated to 4,000; competency = `interview.VoiceNextCompetency`, falling back to the pinned steering call for Turn T = that index — T = 1 → highest-weight competency with no Directive, T ≥ 2 → `NextCompetency(plan, priorTurns, LatestDirectiveAsync(id, T - 2))` — then cleared; `isFollowUp` always `false`); attach the answer from final input segments of that index when the Turn exists and is unanswered (joined, truncated to 20,000); **loop** while the next index has final output segments so a backlog fully materializes in this transaction; set `last_checkpoint_at` and `voice_summary`; commit; then, for each answer attached in this batch (in Turn sequence order), await `AnswerEvaluationService.EvaluateAsync` (failures swallowed, as the text path does); store the next competency computed with `LatestDirectiveAsync(id, lastAnswered.Sequence - 1)` (the lagged directive — never the fresh Directive produced by evaluating `lastAnswered`) in `voice_next_competency`, build the next `voiceContext` from it (suppressed to `null` when the over-reservation pause fires), and apply the shared over-reservation pause.
- `questionType = 'live_voice'`; `isFollowUp` is always `false` for a voice Turn.
- No change to `last_seen_at` or `active_seconds`.

- [ ] **Step 1: Write failing tests** in `TranscriptSegmentTests`: happy path creates Turn 1 with the joined question and `live_voice`, and `isFollowUp = false` even for the second Turn on the same competency; a second batch attaches the answer and marks `answered_at`; an answer joined over 20,000 characters is truncated, not rejected; `Replayed_batch_is_idempotent` (same batch twice → 1 Turn, 1 segment row per id, no 409); a replayed partial batch after the row is final does not downgrade `is_final` or change its text; a reused `segmentId` with a different `turnIndex` → 400 "Keep a segment's turn, direction and order."; `Answer_before_question_attaches_on_turn_creation`; out-of-order turn 3 before 2 stores segments and creates nothing, then turn 2 arrives and both materialize in order; segments joined by `sequence` not arrival order (two segments in one batch deliberately reversed in the array); text channel → 409 voice message; non-active → 409; empty/oversized/invalid direction/invalid sequence → 400 with the exact messages; 51 segments → 400; `last_checkpoint_at` advances and `voice_summary` contains the competency display name and the last question; evaluation row is written for an attached answer; the response `voiceContext` names the next competency, contains no directive note, and is null once the interview is not active; the steering note never uses the fresh Directive from the just-answered Turn (seed that Turn's evaluation with a directive targeting a different competency and assert `voiceContext` still names the lagged choice); a segment id reused on another Interview inserts a new row there.

- [ ] **Step 2: Run** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~TranscriptSegmentTests"`. Expected: FAIL (route missing).

- [ ] **Step 3: Implement** the contracts, service and route (`POST /{id:guid}/transcript-segments`, antiforgery). Reuse `InterviewPlanner`, `AnswerEvaluationService`, `VoiceSummary` and the shared pause helper; do not duplicate evaluation or report logic.

- [ ] **Step 4: Run** Step 2 plus `dotnet test . --filter "FullyQualifiedName~InterviewTurnTests"`. Expected: PASS (text loop unchanged).

- [ ] **Step 5: Commit:** `feat(voice): persist transcript segments and materialize turns (R6, R7, R8)`

---

### Task 6: Live usage ledger and voice budget

**Covers:** R13

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Interviews/TranscriptSegmentService.cs`
- Create: `src/InterviewCoach.Infrastructure/Interviews/LiveUsageRecorder.cs`
- Modify: `src/InterviewCoach.Infrastructure/Ai/InterviewBudget.cs` (`TurnSpendAsync` includes `prefix + "live:"`)
- Modify: `src/InterviewCoach.Infrastructure/DependencyInjection.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Interviews/LiveUsageTests.cs`, `tests/InterviewCoach.IntegrationTests/Interviews/InterviewBudgetTests.cs`

**Interfaces:**
- `LiveUsageRecorder.RecordAsync(Interview interview, LiveUsageInput usage, CancellationToken ct)`: no-op when both counts are ≤0 or `usageId` is unparsable/absent; clamp negative deltas to zero; operation id `interview:<id>:live:<usageId>`; task alias `gemini.live.voice`; model id `interview.LiveModelId ?? gemini.LiveModelId`; `UsageMetadataJson` = `{"source":"live"}`; one row per usage id (`ON CONFLICT (operation_id) DO NOTHING`); returns whether a row was written.
- After a write, if `await budget.IsOverReservedAsync(interview, ct)`, pause with `paused_reason = 'budget'` through the shared helper.

- [ ] **Step 1: Write failing tests** in `LiveUsageTests`: a batch with usage writes one ledger row with the exact operation id, alias, model id and cost > 0; replaying the same `usageId` writes nothing new; zero counts and a negative delta write nothing (the negative clamps, not a negative cost); two different usage ids write two rows; `Live_usage_over_reservation_pauses_with_budget_reason` (seed a large prior spend so the reservation is overrun, post usage, assert status `paused` and `pausedReason = "budget"`); the row counts in the bootstrap `spentPhp`. Extend `InterviewBudgetTests` so a `live:` operation id counts in `IsOverReservedAsync` and in the reconciled actual cost.

- [ ] **Step 2: Run** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~LiveUsageTests|FullyQualifiedName~InterviewBudgetTests"`. Expected: FAIL.

- [ ] **Step 3: Implement** the recorder, the spend-query prefix and the call from `AppendAsync` before the budget check.

- [ ] **Step 4: Run** Step 2. Expected: PASS.

- [ ] **Step 5: Commit:** `feat(voice): record Live usage and price voice reservations from Live rates (R13)`

---

### Task 7: Continue in text

**Covers:** R9

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Interviews/InterviewService.cs`
- Modify: `src/InterviewCoach.Infrastructure/Interviews/InterviewTurnService.cs` (expose the generation path and reuse `GenerateOpeningAsync`)
- Modify: `src/InterviewCoach.Api/Endpoints/InterviewEndpoints.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Interviews/ContinueInTextTests.cs`

**Interfaces:**
- `InterviewService.ContinueInTextAsync(Guid id, CancellationToken ct)` → `DocumentOutcome<InterviewEnvelope>`.
- Route `POST /api/v1/interviews/{id}/continue-in-text` (antiforgery).
- Rules: text channel → 409 "This interview is already a text interview."; not active → 409 "This interview isn't active."; active voice → generate first, flip after: if no Turn exists, generate the opening Turn draft via `GenerateOpeningAsync`; if the newest Turn is answered, generate the next Turn draft through the same text generation path; if the newest Turn is unanswered, generate nothing. Then one transaction conditionally flips (`UPDATE interviews SET channel = 'text' WHERE id = {id} AND status = 'active' AND channel = 'voice'`) and only the winner writes the Turn (when any) in that transaction; a lost race reloads and returns the matching 409, writing nothing. After commit, run the existing over-reservation rule (a budget pause shows in the envelope). An AI failure returns the existing AI error (502/503) with the channel still `voice` and no Turn written, so the client can retry. Return the envelope.

- [ ] **Step 1: Write failing tests** in `ContinueInTextTests`: no Turn yet → channel becomes `text`, the opening Turn is generated and persisted (fake AI called once); answered newest Turn → a new Turn is generated and persisted; unanswered newest Turn → channel `text`, no AI call, no new Turn; AI failure on the generation → 502/503, channel still `voice`, no Turn written, and a retry succeeds; text channel → 409 message; paused → 409 message (and the client is expected to `/resume` first); 401/antiforgery; the transcript still returns the earlier voice Turns.

- [ ] **Step 2: Run** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~ContinueInTextTests"`. Expected: FAIL.

- [ ] **Step 3: Implement** by refactoring `GenerateNextAsync` so the generation half (prompt + validate + insert) is callable for the newest answered Turn, and by reusing `GenerateOpeningAsync` for the no-Turn branch, without changing the answer path's behaviour.

- [ ] **Step 4: Run** Step 2 plus `dotnet test . --filter "FullyQualifiedName~InterviewTurnTests"`. Expected: PASS.

- [ ] **Step 5: Commit:** `feat(voice): continue a voice interview in text (R9)`

---

### Task 8: Web transport — PCM, protocol, turn mapping, reconnect

**Covers:** R10

**Files:**
- Create: `web/src/components/interviews/voice/pcm.ts`
- Create: `web/src/components/interviews/voice/protocol.ts`
- Create: `web/src/components/interviews/voice/live-session.ts`
- Test: `web/src/components/interviews/voice/pcm.test.ts`, `web/src/components/interviews/voice/protocol.test.ts`, `web/src/components/interviews/voice/live-session.test.ts`

**Interfaces:**
- `pcm.ts`: `floatToPcm16(samples: Float32Array): Int16Array`, `pcm16ToBase64(pcm: Int16Array): string`, `downsample(samples: Float32Array, fromRate: number, toRate: number): Float32Array`, `base64Pcm16ToFloat(base64: string): Float32Array`. Pure; no Web Audio imports.
- `protocol.ts`: `LiveEvent` union (`setup`, `server-content` with `{ audioBase64?, inputText?, outputText?, turnComplete?, interrupted?, generationComplete? }`, `resumption` with `{ handle }`, `goAway` with `{ timeLeftMs }`, `usage` with `{ inputTokens, outputTokens }`, `closed` with `{ code, reason }`, `unknown`), `parseLiveMessage(raw: string | ArrayBuffer): LiveEvent`, and `reduceLive(state: LiveState, event: LiveEvent): LiveState` where `LiveState = { speaking: boolean; questionText: string; answerText: string; handle: string | null; goAwayMs: number | null; pendingUsage: { inputTokens: number; outputTokens: number } }`. Empty `{}` messages reduce to the same state. The reducer includes the turn-mapping counters `{ turnIndex, questionPosted }`.
- `live-session.ts`: `createLiveSession(options)` with injected `createSocket(url)`, `now()`, `fetchToken()`, `postBatch()`, `playAudio(base64)`, `stopAudio()`; exposes `start()`, `stop()`, `setMuted(boolean)`, `sendSteeringNote(text)`, `flush(): Promise<void>` (posts every queued batch in order and resolves when each is accepted or discarded per R10), and `onStateChange`. Policy: connect once with `{"setup":{}}`; store the handle from `resumption`; on `goAway` reconnect immediately with the handle; on close `1008` while muted do nothing until unmuted, otherwise reconnect; on any other close reconnect with 1s/2s/4s backoff, three attempts, then `failed`; reuse the token until `expiresAt`, then call `fetchToken()`; a fresh session (no handle or rejected) sends `{"setup":{}}`.
- Queue: post the output batch at the model's `turnComplete`, the input batch at the input `turnComplete` with text, then increment `turnIndex`; partials every 15 seconds reuse the utterance's `segmentId` and `sequence`; `flush()` runs before pause/end/continue-in-text and discards a batch the server rejects with 409 while not active. On mount/reload/resume, seed `turnIndex` from the loaded transcript: no Turns → 1; newest unanswered → its `sequence`; newest answered → its `sequence + 1`; `sequence` counters restart at 1.

- [ ] **Step 1: Write failing tests** for `pcm.ts`: a 48 kHz sine downsampled to 16 kHz halves the length and stays in [-1,1]; PCM16 round-trips within one LSB; base64 output decodes to the same bytes. For `protocol.ts`: an output chunk appends text; `turnComplete` clears `speaking`; `interrupted` stops playback and finalises nothing; `goAway` stores `timeLeftMs`; `resumption` replaces the handle; `usage` accumulates; `{}` leaves the state unchanged. For `live-session.ts` with a fake socket/clock: `Reconnect_policy` (goAway → handle reconnect; 1008 muted → no reconnect, unmute → reconnect; three failures → `failed`; expiry → `fetchToken`); `Turn_mapping` (two model turns before the answer merge into one question; the answer posts output-then-input and increments; a second candidate utterance before the model replies stays one answer); `Turn_index_seeds_from_transcript` (no turns → 1; newest unanswered seq 3 → 3; newest answered seq 3 → 4); `Queue_flush_before_transition` and `409_batch_discarded_when_inactive`; an accepted batch is not re-sent.

- [ ] **Step 2: Run** `npx vitest run src/components/interviews/voice`. Expected: FAIL (modules missing).

- [ ] **Step 3: Implement** the three modules. `live-session.ts` must not import React or touch `window` at module scope; the socket factory and audio callbacks are injected so tests need neither.

- [ ] **Step 4: Run** the Step 2 command and `npx tsc --noEmit`. Expected: PASS.

- [ ] **Step 5: Commit:** `feat(voice): pcm, protocol, turn mapping and reconnect policy with tests (R10)`

---

### Task 9: Voice room UI

**Covers:** R11, R14 (and the R12 client wiring)

**Files:**
- Create: `web/src/components/interviews/voice/voice-room.tsx`
- Modify: `web/src/components/interviews/interview-room.tsx` (render `VoiceRoom` when `interview.channel === "voice"` and status is `active`, `paused` or `interrupted`, replacing the text answering UI (`AnswerForm`, the Continue/Retry buttons and the header text Pause/End controls) for those states; `ready` still renders `InterviewReview` from the page, and `ended`/`abandoned`/`expired` keep the transcript and report surfaces)
- Modify: `web/src/components/interviews/interview-room.test.tsx`, `web/src/app/(app)/interviews/interviews-pages.test.tsx`
- Test: `web/src/components/interviews/voice/voice-room.test.tsx`

**Interfaces:**
- `VoiceRoom({ transcript, onEnvelope })` uses `createLiveSession` and `VoiceConsentModal`; renders, with text for each state: requesting permission, connecting, live (`AI speaking` / `Listening`), muted, reconnecting, paused, interrupted, ended, failed. Ownership: `VoiceRoom` owns its own End confirm dialog and calls `apiFetch` itself for pause/end/continue; `InterviewRoom` keeps its header Resume and Abandon buttons for voice states (Resume is the paused/interrupted path) and hides only its header Pause/End buttons and the text `AnswerForm`/Continue/Retry controls while `VoiceRoom` is mounted.
- Controls: Mute/Unmute, Pause (`flush()` first, then `POST /pause`, then close the socket), End (`flush()` first, then its own confirm dialog + `POST /complete`), Reconnect, Continue in text (`flush()` first, then `POST /continue-in-text` after `/resume` when paused or interrupted, then `onEnvelope` so the room re-renders as text).
- Microphone denied → "Microphone access is blocked. Allow it in your browser, or continue in text." with both actions.
- Shows the current question (`questionText`), the last three exchanges from `transcript.turns`, and the live answer text while speaking.
- The 90-minute warning renders at `activeSeconds >= 5_400` with the existing copy ("You are past the 90-minute mark. The session ends at 120 minutes.").
- Uses one `SignalOrb` and `SignalWave` while live; `prefers-reduced-motion` is already handled by those components.
- Heartbeat continues (the existing `startHeartbeat`); when it reports `ended`, close the session and let the room show the report.
- Consent: if bootstrap `voiceConsentState !== "current"`, the Connect step opens `VoiceConsentModal` before fetching a token; after an accepted steering note from the response, call `sendSteeringNote`.

- [ ] **Step 1: Write failing tests** in `voice-room.test.tsx` with a mocked `live-session`: consent missing → the modal appears before any token call; accept → connect; states render as text (connecting, live, reconnecting, failed); Mute toggles the label and calls `setMuted`; Pause calls `flush()` before posting `/pause`; Continue in text posts `/resume` then `/continue-in-text` and calls `onEnvelope`; the 90-minute warning appears at exactly 5,400 seconds; microphone denial shows the fallback action; End opens the confirm dialog. Extend `interview-room.test.tsx` so a voice transcript renders `VoiceRoom` and a text transcript does not.

- [ ] **Step 2: Run** `npx vitest run src/components/interviews/voice/voice-room.test.tsx src/components/interviews/interview-room.test.tsx`. Expected: FAIL.

- [ ] **Step 3: Implement** `VoiceRoom` against `createLiveSession`; keep all network calls through `apiFetch`; do not duplicate the report or transcript rendering that `InterviewRoom` already owns. Wire the real socket factory and Web Audio only in the component.

- [ ] **Step 4: Run** Step 2 plus `npx vitest run src/app/(app)/interviews src/components/interviews`, `npx tsc --noEmit`, `npx eslint src/components/interviews`. Expected: PASS.

- [ ] **Step 5: Commit:** `feat(voice): voice room with reconnect, fallback and the 90-minute warning (R11, R14)`

---

### Task 10: Docs, manual checklist and final reconciliation

**Covers:** R15 (docs)

**Files:**
- Modify: `docs/API_SPEC.md` (§7 routes and bodies; §8 Live section; §11 codes)
- Modify: `docs/SECURITY_PRIVACY.md` (§5 voice notice and token handling; §7 no-audio retention)
- Modify: `docs/DECISION_LOG.md` (D-055…D-061)
- Modify: `GLOSSARY.md` (Transcript Segment, Voice Consent, Steering Note, sharpen Live Session)
- Modify: `docs/ROADMAP.md`, `docs/IMPLEMENTATION_CHECKLIST.md`
- Modify: `docs/setup/foundation-setup.md` (Live model id, rate card, budget values, voice consent version)
- Create: `docs/setup/voice-verification.md`

**Interfaces:** none (documentation only).

- [ ] **Step 1: Write** the API reconciliation: voice creation and start (including the consent gate), the three voice routes with bodies/limits/errors, `voiceContext`, the voice-consent routes, bootstrap `voiceConsentState`/`voiceConsentVersion`, settings `voiceConsent`, and the codes from the Global Constraints. State that `GET /transcript` still returns Turns only.

- [ ] **Step 2: Write** the security/privacy update: the notice paragraphs (verbatim from Task 2), the token rules (never logged or stored, 30-minute TTL, one session start, resumed reconnects), the constrained socket method, and the no-audio retention statement. Add the D-055…D-061 rows and the glossary terms.

- [ ] **Step 3: Write** `docs/setup/voice-verification.md` with the five manual gates from the spec §8, each with setup, steps, expected observations and where to record the result. Include the config values (`Gemini__LiveModelId=gemini-4-live`, the rate card, the Live budget values, `VoiceConsent__CurrentVersion`).

- [ ] **Step 4: Update** the roadmap and checklist to mark the six Phase 2 items that ship and leave "120-minute soak" and "real microphone" unchecked until the manual gates pass.

- [ ] **Step 5: Run** the full suite: `dotnet test .`; from `web/`: `npx vitest run`, `npx tsc --noEmit`, `npx eslint src`. Expected: PASS; record the counts.

- [ ] **Step 6: Commit:** `docs(voice): reconcile API, security, decisions and the manual gate checklist (R15)`
