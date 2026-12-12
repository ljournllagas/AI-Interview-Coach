# Phase 1 · Piece 4 — Interview Setup and Text Turn Loop Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first — it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Interview creation with a deterministic hidden plan and budget reservation, the full text lifecycle (Ready/Active/Paused/Interrupted/Expired/Ended/Abandoned), and a one-call-per-turn text loop, exposed as API and web.

**Architecture:** New `interviews`/`interview_turns` tables and two `app_settings` fields. A pure `InterviewPlanner` derives the plan JSON; `InterviewService` owns creation, reservation and lazy lifecycle transitions; `InterviewTurnService` owns answer persistence, one reasoning call per turn and the hard-limit/budget outcomes. `AiBudgetGuard` enforces the monthly cap inside `GeminiProvider`. Web adds a setup page, a ready review and the text room against the existing server-page/client-mutation pattern.

**Tech Stack:** .NET 10 Minimal APIs, EF Core 10 + Npgsql, xUnit v3 + Testcontainers, Next.js 16 App Router, Vitest + RTL.

**Spec:** `docs/superpowers/specs/2026-12-12-phase-1-interviews-design.md`

**Branch:** phase-1-interviews (from main) — final review MERGE_BASE: git merge-base main HEAD (if origin/main exists and main is behind it, use origin/main)

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says — append or strike, confirmed with the user — and commit as `spec(phase-1-interviews): rulings reconciled — <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with the full "Rulings I made" list in the commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- **Statuses:** `ready`, `active`, `paused`, `interrupted`, `expired`, `ended`, `abandoned`. Open = `ready`, `active`, `paused`, `interrupted`.
- **Modes:** `interview`, `learning`. **Channels:** `text`, `voice`. **Target levels:** `junior`, `mid`, `senior`, `architect`, `ai_assessed`. **Durations:** 15, 30, 45, 60, 90, 120 minutes.
- **Limits:** answer text 1–20,000 characters after trimming; target role title ≤200; question 1–2,000 characters; transcript prompt window = most recent 20 Turns; document analyses truncated to 2,000 characters each.
- **Plan JSON:** `{ profileKey, profileVersion, rubricVersion, targetLevel, startingLevel, activeMinutes, wrapUpMinutes: 3, followUpCapPerCompetency: 2, promptVersion: "interview-turn-1", modelId, questionTypeMix, difficulty: { minLevel, maxLevel }, adaptationRules: { wrapUpMinutes: 3, followUpCapPerCompetency: 2 }, competencies: [{ key, displayName, weight, minutes, targetTurns, targetLevel, objective, scenarioSeeds }] }`, camelCase.
- **Plan math:** `activeMinutes = duration - 3` (min 1); `slots = max(1, floor(activeMinutes / 5))`; recency from closed Interviews (`ended`, `abandoned`, `expired`), newest `answered_at` per competency, never first; JD boost ×1.25 per distinct mapped required skill and ×1.10 per nice-to-have, max two of each, clamp 1.7×; a key present in both lists counts only as required; normalise; 1 minute each then largest remainder; `targetTurns = max(1, round(minutes / 3))`; question mix = `question_blueprint[startingLevel]` flattened (`mid` for `ai_assessed`); difficulty = one step down/up clamped, `ai_assessed` = `junior`..`architect`.
- **Budget:** `AiBudget:InputTokensPerMinute=1200`, `OutputTokensPerMinute=300`, existing `FxPhpPerUsd`; `reservationPhp = round(duration × (in × inRate + out × outRate) / 1,000,000 × fx, 2)`, min 0.01; month = `Asia/Manila` by ledger `created_at`; `spentPhp` excludes `task_alias='interview.reservation'`; `reservedPhp` = all outstanding `reserved` rows joining an Interview; `remainingPhp = max(0, cap - spent - reserved)`; warning at ≥80%.
- **Reservation row:** `operation_id = 'interview:<id>:reservation'`, `task_alias='interview.reservation'`, zero tokens, reasoning model id, `estimated_cost_php`, `estimated_cost_usd = php / fx` (or 0 when `fx <= 0`), `fx_php_per_usd`, `rate_card_version`, `reservation_status='reserved'`, `reconciled_at NULL`. One row per Interview, reused; release stamps `actual_cost_php` + `reconciled_at`.
- **Turn operation ids:** `interview:<id>:turn:<sequence>:gen:<hex8>` and `...:fix:<hex8>`; the provider appends `#<attempt>`.
- **Error codes/messages:** `INTERVIEW_NOT_FOUND` 404 "Interview not found."; `INTERVIEW_ALREADY_ACTIVE` 409 "Finish or abandon your open interview first."; `INTERVIEW_RESUME_EXPIRED` 409 "This interview can no longer be resumed."; `INTERVIEW_INVALID_STATE` 409 with the action-specific details in R5; `AI_BUDGET_LIMIT_REACHED` 409 "The monthly AI budget doesn't have room for this interview." (creation/resume) or "The monthly AI budget is used up. Try again next month." (guard); `CONSENT_REQUIRED` 403 "AI consent is required."; `AI_OUTPUT_INVALID` 502.
- **Validation messages:** career profile "Choose a career profile."; target level "Choose a target level."; mode "Choose interview or learning."; channel "Choose text or voice." / voice "Voice isn't available yet."; duration "Choose a duration."; role title "Use at most 200 characters."; answer id "Provide an answer id."; answer text "Write between 1 and 20,000 characters."; settings budget "Choose a budget between 500 and 1,000."; non-object settings body "Send a JSON object.".
- **Creation validation precedence:** careerProfileKey → level/mode/channel → duration → role title → document ids → consent → sweep/open → budget (R2).
- **API:** all under `/api/v1/interviews`, `.RequireAuthorization()`; every POST/PUT gets `.AddEndpointFilter<AntiforgerySetup.Filter>()`. Mutations return `{ interview, latestTurn, ended }` (201 create, else 200); heartbeat 204 unless it ends (200).
- **Privacy:** never log or return answer text, transcript, document text, plan JSON, target role title, file names or object keys in Problem Details; AI messages stay fixed.
- **Test commands:** `dotnet test .` (never `rtk dotnet test`); web from `web/`: `npx vitest run <path>`, `npx tsc --noEmit`, `npx eslint <path>`. Add `--filter "FullyQualifiedName~<name>"` for a single .NET test.

---

### Task 1: Schema — interviews, turns, settings columns

**Covers:** R1, R11 (schema part)

**Files:**
- Create: `src/InterviewCoach.Domain/Interviews/{Interview.cs, InterviewTurn.cs, InterviewStatuses.cs, InterviewModes.cs, InterviewChannels.cs, InterviewTargetLevels.cs, InterviewPausedReasons.cs}`
- Create: `src/InterviewCoach.Infrastructure/Persistence/Configurations/{InterviewConfiguration.cs, InterviewTurnConfiguration.cs}`
- Modify: `src/InterviewCoach.Infrastructure/Persistence/AppDbContext.cs`
- Modify: `src/InterviewCoach.Domain/Settings/AppSettings.cs`
- Modify: `src/InterviewCoach.Infrastructure/Persistence/Configurations/AppSettingsConfiguration.cs`
- Create: `src/InterviewCoach.Infrastructure/Persistence/Migrations/<timestamp>_Interviews.cs` (generated)
- Modify: `docs/database/schema.sql`, `docs/DATABASE_SCHEMA.md`
- Test: `tests/InterviewCoach.IntegrationTests/Persistence/InterviewMigrationTests.cs`, `tests/InterviewCoach.IntegrationTests/Persistence/InitialMigrationTests.cs` (update the expected table list)

**Interfaces:**
- Produces (namespace `InterviewCoach.Domain.Interviews`):
  - `InterviewStatuses` constants `Ready, Active, Paused, Interrupted, Expired, Ended, Abandoned`; same for `InterviewModes.{Interview, Learning}`, `InterviewChannels.{Text, Voice}`, `InterviewTargetLevels.{Junior, Mid, Senior, Architect, AiAssessed}`, `InterviewPausedReasons.Budget`.
  - `Interview` mutable class: `Guid Id; string Status = "ready"; string? PausedReason; string CareerProfileKey; Guid CareerProfileId; Guid CareerProfileVersionId; int ProfileVersionNumber; string RubricVersion; Guid? JobDescriptionVersionId; Guid? ResumeVersionId; string Mode; string Channel; string TargetLevel; string StartingLevel; string TargetRoleTitle; int DurationLimitMinutes; string Plan = "{}"; int ActiveSeconds; decimal ReservationSpendBaselinePhp; DateTimeOffset? LastSeenAt; DateTimeOffset LastCheckpointAt; Guid? ReservationLedgerEntryId; DateTimeOffset? StartedAt; DateTimeOffset? EndedAt; DateTimeOffset? AbandonedAt; DateTimeOffset? ExpiredAt; DateTimeOffset CreatedAt; DateTimeOffset UpdatedAt`.
  - `InterviewTurn` mutable class: `Guid Id; Guid InterviewId; int Sequence; string Question; string? Answer; string CompetencyKey; bool IsFollowUp; string QuestionType; Guid? AnswerId; DateTimeOffset CreatedAt; DateTimeOffset? AnsweredAt`.
  - `AppSettings.MonthlyBudgetPhp decimal = 1000m`, `AppSettings.DefaultDurationMinutes int = 30`.
  - `AppDbContext.Interviews`, `AppDbContext.InterviewTurns`.
- Database names: partial unique index `ux_interviews_one_open` on constant expression `WHERE status IN ('ready','active','paused','interrupted')`; `interview_turns` unique `(interview_id, sequence)` and `(interview_id, answer_id) WHERE answer_id IS NOT NULL`; composite FK `(career_profile_version_id, career_profile_id) → career_profile_versions(id, career_profile_id)`.

- [ ] **Step 1: Write the failing migration test** in `InterviewMigrationTests` (use the `ApiFactory` collection fixture exactly as `DocumentMigrationTests` does; query `information_schema`/`pg_indexes` inside a transaction):

```csharp
[Fact]
public async Task Interviews_have_columns_indexes_checks_and_settings_defaults()
{
    await using var db = factory.CreateDbContext();
    await using var tx = await db.Database.BeginTransactionAsync(Ct);

    var columns = await db.Database.SqlQuery<string>($"""
        SELECT column_name FROM information_schema.columns
        WHERE table_name = 'interviews' AND column_name IN
          ('status','paused_reason','career_profile_id','reservation_spend_baseline_php','last_seen_at','expired_at')
        """).ToListAsync(Ct);
    Assert.Equal(6, columns.Count);

    var indexes = await db.Database.SqlQuery<string>($"""
        SELECT indexname FROM pg_indexes
        WHERE tablename IN ('interviews','interview_turns')
          AND indexname IN ('ux_interviews_one_open','ix_interview_turns_interview_id_sequence','ix_interview_turns_interview_id_answer_id')
        """).ToListAsync(Ct);
    Assert.Equal(3, indexes.Count);

    var defaults = await db.Database.SqlQuery<string>($"""
        SELECT column_default FROM information_schema.columns
        WHERE table_name = 'app_settings' AND column_name IN ('monthly_budget_php','default_duration_minutes')
        """).ToListAsync(Ct);
    Assert.Contains(defaults, value => value.Contains("1000"));
    Assert.Contains(defaults, value => value.Contains("30"));
}
```

Also assert the composite FK rejects a mismatched pair with SQLSTATE `23503`:

```csharp
var exception = await Assert.ThrowsAsync<PostgresException>(() =>
    db.Database.ExecuteSqlRawAsync("""
        INSERT INTO interviews (id, career_profile_key, career_profile_id, career_profile_version_id,
            profile_version_number, rubric_version, mode, channel, target_level, starting_level,
            target_role_title, duration_limit_minutes, plan, last_checkpoint_at, created_at, updated_at)
        VALUES (gen_random_uuid(), 'dotnet-backend-engineer', {profile.Id}, {otherVersion.Id}, 1,
            'r1', 'interview', 'text', 'mid', 'mid', 'Engineer', 30, '{}', now(), now(), now())
        """, Ct));
Assert.Equal("23503", exception.SqlState);
```

Seed a real Career Profile and version, and a second profile's version, then insert the first profile id with the second profile's version id (`{profile.Id}` / `{otherVersion.Id}` above) to prove the pair is enforced (not just "some FK"). Run `DELETE FROM interview_turns; DELETE FROM interviews;` first, because the global `ux_interviews_one_open` index would otherwise report `23505` before the FK check.

- [ ] **Step 2: Run** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~InterviewMigrationTests"`. Expected: FAIL (relations/columns missing).

- [ ] **Step 3: Implement** the entities and configurations. Configuration details:
  - `InterviewConfiguration`: check constraints on `status`, `paused_reason IN ('budget')`, `mode`, `channel`, `target_level`, `starting_level`, `duration_limit_minutes IN (15,30,45,60,90,120)`, `active_seconds >= 0`; lengths `status 20`, `paused_reason 20`, `career_profile_key 100`, `rubric_version 40`, `mode 20`, `channel 20`, `target_level 20`, `starting_level 20`, `target_role_title 200`; database defaults `status 'ready'`, `active_seconds 0`, `reservation_spend_baseline_php 0` (`numeric(12,4)`); `Plan` as `jsonb`; FKs as in the spec; partial unique index via `migrationBuilder.Sql("CREATE UNIQUE INDEX ux_interviews_one_open ON interviews ((true)) WHERE status IN ('ready','active','paused','interrupted');")` in the generated migration (put it after `CreateTable`).
  - `InterviewTurnConfiguration`: `question`/`answer` as `text`, `competency_key 120`, `question_type 40`, `is_follow_up` default false, unique indexes, cascade FK.
  - Pin delete behaviour explicitly: `CareerProfileVersion`, `JobDescriptionVersion` and `ResumeVersion` FKs `Restrict`; `InterviewTurn.InterviewId` `Cascade`; `ReservationLedgerEntryId` `SetNull`.
  - `AppSettingsConfiguration`: `monthly_budget_php` precision `(10,2)` default 1000 with check 500–1000; `default_duration_minutes` default 30 with the six-value check. Existing seed row needs no backfill beyond defaults.
- [ ] **Step 4: Generate the migration** `dotnet ef migrations add Interviews -o Persistence/Migrations --project src/InterviewCoach.Infrastructure --startup-project src/InterviewCoach.Api`, then add the partial index SQL by hand to the migration and its `Down` (`DROP INDEX ux_interviews_one_open` before dropping tables).
- [ ] **Step 5: Run** the Step 2 command, then `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~Migration"`. Expected: PASS. Update `InitialMigrationTests.Creates_exactly_expected_tables` to include `interview_turns` and `interviews` in sorted order.
- [ ] **Step 6: Update** `docs/database/schema.sql` and `docs/DATABASE_SCHEMA.md`: replace `interview_sessions`, `interview_plans`, `interview_questions`, `interview_answers`, `session_reports`, `ai_budget_periods`, the planned `ai_budget_limit_php`/`default_interview_duration_minutes` columns and the `session_id` ledger link with the new model; also remove the dependent planned tables whose FKs target the dropped ones (`answer_evaluations`, `skill_assessments`, `learning_recommendations`) and note that pieces 5–6 re-introduce `answer_evaluations` and `session_reports` against `interview_turns`/`interviews`, while `skill_assessments` and `learning_recommendations` return with Phase 3; document the partial index, the `interview:<id>:` operation prefix and the reservation columns.
- [ ] **Step 7: Commit:** `feat(interviews): schema for interviews, turns and budget settings (R1)`

---

### Task 2: Deterministic plan builder

**Covers:** R3

**Files:**
- Create: `src/InterviewCoach.Application/Interviews/{InterviewPlanner.cs, InterviewPlan.cs, PlanInput.cs}`
- Test: `tests/InterviewCoach.UnitTests/Interviews/InterviewPlannerTests.cs`

**Interfaces:**
- Consumes: nothing (pure).
- Produces (namespace `InterviewCoach.Application.Interviews`):

```csharp
public sealed record PlanCompetencySource(string Key, string DisplayName, decimal CoverageWeight,
    IReadOnlyDictionary<string, string> LevelExpectations, IReadOnlyList<string> ScenarioSeeds,
    IReadOnlyList<string> SkillKeys, int SortOrder);
public sealed record PriorTurnEvidence(string CompetencyKey, DateTimeOffset AnsweredAt);
public sealed record JobDescriptionSignals(string? Title, IReadOnlyList<string> RequiredSkillKeys,
    IReadOnlyList<string> NiceToHaveSkillKeys);
public sealed record PlanInput(string ProfileKey, int ProfileVersion, string RubricVersion,
    string TargetLevel, IReadOnlyList<PlanCompetencySource> Competencies, JobDescriptionSignals? JobSignals,
    IReadOnlyList<PriorTurnEvidence> PriorTurns, int DurationLimitMinutes, string ReasoningModelId,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, decimal>> QuestionBlueprint);
public sealed record AdaptationRules(int WrapUpMinutes, int FollowUpCapPerCompetency);
public sealed record InterviewPlan(string ProfileKey, int ProfileVersion, string RubricVersion,
    string TargetLevel, string StartingLevel, int ActiveMinutes, int WrapUpMinutes, int FollowUpCapPerCompetency,
    string PromptVersion, string ModelId, IReadOnlyDictionary<string, decimal> QuestionTypeMix,
    PlanDifficulty Difficulty, AdaptationRules AdaptationRules, IReadOnlyList<PlanCompetency> Competencies);
public sealed record PlanDifficulty(string MinLevel, string MaxLevel);
public sealed record PlanCompetency(string Key, string DisplayName, decimal Weight, int Minutes,
    int TargetTurns, string TargetLevel, string Objective, IReadOnlyList<string> ScenarioSeeds);
public sealed record PlanTurnEvidence(string CompetencyKey, bool IsFollowUp);

public sealed class InterviewPlanner
{
    public const string PromptVersion = "interview-turn-1";
    public InterviewPlan Build(PlanInput input);          // throws ArgumentException on empty competencies
    public string Serialize(InterviewPlan plan);          // camelCase JSON, matches Global Constraints
    public InterviewPlan Parse(string planJson);          // round-trips Serialize; throws on invalid JSON
    public string NextCompetency(InterviewPlan plan, IReadOnlyList<PlanTurnEvidence> turns);
}
```

`NextCompetency` implements R3: largest `targetTurns - primaryAnsweredTurns`, ties weight desc then plan order; once every target is met, fewest primary Turns, ties weight desc then plan order. Follow-ups are not counted. `Parse(Serialize(plan))` is asserted by re-serialising the parsed value and comparing JSON strings (record equality compares collections by reference), plus spot checks of `startingLevel`, `competencies[0].key` and `adaptationRules`. `Parse` lets the turn loop recover the plan from `Interview.Plan`.


- [ ] **Step 1: Write the failing tests** covering: subset of 6 selects `slots=5` for a 30-minute Interview with least-recent-first order; never-answered before oldest; ties by weight then profile order; JD boost uses only non-null `skillKey` matches, distinct, max two each, clamps at 1.7×, and a key in both lists gets only the required 1.25×; normalised weights sum to 1 within `0.000001`; minutes sum to `activeMinutes` with 1-minute floor; `targetTurns = max(1, round(minutes / 3))`; `ai_assessed` starts `mid` with `junior..architect` difficulty; `senior` gets the `senior` blueprint entry and `ai_assessed` gets `mid`; `adaptationRules` is present in the serialised JSON; `Parse(Serialize(plan))` round-trips through re-serialised JSON equality (not record equality, which compares collections by reference); building the same input twice yields identical serialised JSON (determinism); `NextCompetency` picks largest remaining target turns, ignores follow-up Turns, breaks ties by weight then plan order, and switches to fewest-primary-Turns after targets are met; serialised keys are camelCase and `promptVersion`/`modelId` present.
- [ ] **Step 2: Run** `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~InterviewPlannerTests"`. Expected: FAIL (types missing).
- [ ] **Step 3: Implement** `InterviewPlanner` exactly per Global Constraints. Use `decimal` for weights, largest-remainder with profile-order tie-break, and `JsonSerializerOptions(JsonSerializerDefaults.Web)` for `Serialize`.
- [ ] **Step 4: Run** the Step 2 command. Expected: PASS.
- [ ] **Step 5: Commit:** `feat(interviews): deterministic interview planner (R3)`

---

### Task 3: Budget reservation, cap guard, settings and bootstrap

**Covers:** R4, R11 (settings/bootstrap docs)

**Files:**
- Create: `src/InterviewCoach.Application/Ai/IAiBudgetGuard.cs`
- Modify: `src/InterviewCoach.Application/Ai/IUsageLedger.cs`, `IGenerativeAIProvider.cs`
- Create: `src/InterviewCoach.Infrastructure/Ai/{AiBudgetOptions.cs, AiBudgetGuard.cs, InterviewBudget.cs}`
- Modify: `src/InterviewCoach.Infrastructure/Ai/{UsageLedger.cs, GeminiProvider.cs}`
- Modify: `src/InterviewCoach.Infrastructure/Settings/SettingsService.cs`
- Modify: `src/InterviewCoach.Infrastructure/Documents/DocumentAnalyzer.cs` (pass `InterviewId: null`)
- Modify: `src/InterviewCoach.Application/Settings/SettingsService.cs` contracts (in `Application/Settings`)
- Modify: `src/InterviewCoach.Api/Endpoints/{SettingsEndpoints.cs, BootstrapEndpoints.cs}`
- Modify: `src/InterviewCoach.Api/Errors/ProblemMapping.cs`
- Modify: `src/InterviewCoach.Api/Program.cs` (register `InterviewBudget`, `IAiBudgetGuard` here; sweep/snapshot/service land with their classes)
- Create: `tests/InterviewCoach.IntegrationTests/Interviews/InterviewTestBase.cs` (isolates the shared `api` database per test), `tests/InterviewCoach.IntegrationTests/Infrastructure/LedgerRecordingProvider.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Infrastructure/{ApiFactory.cs, FakeAiProvider.cs}` (register the recording provider and expose its call count) for ledger assertions
- Test: `tests/InterviewCoach.IntegrationTests/Interviews/{InterviewBudgetTests.cs, AiBudgetGuardTests.cs, SettingsBudgetTests.cs, BudgetGuardTests.cs}`, `tests/InterviewCoach.UnitTests/Ai/GeminiProviderTests.cs`, `tests/InterviewCoach.IntegrationTests/Ai/GeminiLiveSmokeTests.cs` (update `NullLedger`/provider constructor)
- Lifetimes: `AiBudgetOptions` bound from the `AiBudget` config section; `InterviewBudget` scoped; `IAiBudgetGuard` → `AiBudgetGuard` **scoped** (it consumes the scoped `InterviewBudget` and `AppDbContext`; `GeminiProvider` is registered transient by `AddHttpClient`, but resolves scoped services per request, so never register the guard as a singleton).
- Test isolation: `InterviewTestBase(ApiFactory factory) : IAsyncLifetime` runs before **every** test in these classes:
  `DELETE FROM interview_turns; DELETE FROM interviews; DELETE FROM ai_usage_ledger; UPDATE app_settings SET theme_preference = 'system', monthly_budget_php = 1000, default_duration_minutes = 30, ai_consent_at = now(), ai_consent_version = '2026-12-10', ai_consent_withdrawn_at = NULL;`
  The consent seed makes every happy path pass; the consent-403 test clears `ai_consent_at`/`ai_consent_version` first (pattern: `ConsentTests.SeedConsentAsync`).
  It also applies the base config the factory already needs (`UseEnvironment("Testing")` plus the existing Gemini rate-card and `AllowedGoogleEmail` settings are already on `ApiFactory`; no extra key is required beyond those). Every new integration class in Tasks 3–5 declares `[Collection("api")]` explicitly **and** inherits `InterviewTestBase`, so the tests are serial, the global one-open index and pre-existing `ai_usage_ledger` rows cannot leak, and no two classes delete each other's rows in parallel.

**Interfaces:**
- Consumes: `ai_usage_ledger`, `app_settings`, `GeminiOptions.RateCard`, `TaskAliases.TextReasoning`.
- Produces:

```csharp
public sealed record StructuredRequest(string OperationId, string TaskAlias, string SystemInstruction,
    string UserContent, string ResponseJsonSchema, Guid? InterviewId = null); // existing call sites still compile

public interface IAiBudgetGuard
{
    Task EnsureCanSpendAsync(Guid? interviewId, CancellationToken cancellationToken);
}

public sealed class AiBudgetOptions
{
    public int InputTokensPerMinute { get; set; } = 1200;
    public int OutputTokensPerMinute { get; set; } = 300;
    public decimal FxPhpPerUsd { get; set; }  // bound from AiBudget:FxPhpPerUsd
}

public interface IUsageLedger
{
    Task RecordAsync(UsageRecord record, CancellationToken cancellationToken);           // existing
    Task<Guid> ReserveAsync(ReservationWrite reservation, CancellationToken cancellationToken);  // returns the persisted row id (adopt it on ON CONFLICT)
    Task ReleaseAsync(Guid entryId, decimal actualPhp, CancellationToken cancellationToken);
    Task ReReserveAsync(ReservationWrite reservation, CancellationToken cancellationToken);
    Task ReconcileAsync(Guid entryId, decimal actualPhp, CancellationToken cancellationToken);
}
public sealed record ReservationWrite(Guid EntryId, string OperationId, string ModelId,
    decimal EstimatedPhp, decimal EstimatedUsd, decimal FxPhpPerUsd, string RateCardVersion,
    string UsageMetadataJson);

public sealed class AiBudgetLimitReachedException(string detail) : AiException(detail);

public sealed class InterviewBudget(AppDbContext db, IUsageLedger ledger, AiBudgetOptions options,
    GeminiOptions gemini, RateCard rateCard, TimeProvider clock)
{
    public Task<BudgetStatus> GetStatusAsync(CancellationToken ct);      // cap, spent, reserved, remaining, warning
    public decimal ReservationCost(int durationMinutes);                  // rateCard.Estimate(reasoningModelId, in/min, out/min, 0)
    public Task<bool> FitsAsync(decimal reservationPhp, CancellationToken ct);
    public Task ReserveAsync(Interview interview, int minutes, CancellationToken ct);   // insert or re-reserve, sets baseline
    public Task ReleaseAsync(Interview interview, CancellationToken ct);                // status released + actual cost
    public Task ReconcileAsync(Interview interview, CancellationToken ct);              // reserved→reconciled, actual cost
    public Task<bool> IsOverReservedAsync(Interview interview, CancellationToken ct);   // turn spend since baseline > held estimate
    public Task<bool> IsProtectedAsync(Guid interviewId, CancellationToken ct);         // ready/active + reservation reserved
    public Task<decimal> ReservationPhpAsync(Guid interviewId, CancellationToken ct);   // estimate while reserved, else 0
}

public sealed record BudgetStatus(decimal CapPhp, decimal SpentPhp, decimal ReservedPhp, decimal RemainingPhp, bool Warning);

// The PUT endpoint takes the raw JsonElement parameter directly (not a wrapper record) so an
// omitted field and an explicit null differ; `JsonElement.Undefined` means "field absent".
public sealed record SettingsView(string Theme, decimal MonthlyBudgetPhp, int DefaultDurationMinutes, AiConsentView AiConsent);
```

- [ ] **Step 1: Write failing budget tests** in `InterviewBudgetTests` (integration, database-backed): the formula (30 min at known rates → exact ₱), Manila month boundary, `remainingPhp` clamping at 0, 80% warning, a reserved row created last month still counted, and reservation reuse/release/reconcile. Assert the reserved row's full columns (amount, `estimated_cost_usd`, `fx_php_per_usd`, `rate_card_version`, `reservation_status='reserved'`, `reconciled_at IS NULL`) and that resume recomputes both amounts over the remaining minutes. In `AiBudgetGuardTests` (integration): a call with `InterviewId` whose reservation is `reserved` passes even when `spent ≥ cap`; a null id at the cap throws; a released reservation at the cap throws. In `GeminiProviderTests`, add `guard_is_checked_before_the_first_attempt` with a stub guard recording one call and a stub handler, asserting the guard ran first.
- [ ] **Step 2: Write failing settings/bootstrap tests** in `SettingsBudgetTests`: `GET /settings` returns theme + budget + duration + `aiConsent`; `PUT /settings` accepts partial updates, rejects `{"monthlyBudgetPhp":null}`, `{"theme":null}`, a non-object body (`[]`) with 400 "Send a JSON object.", 499 and 1001, and returns the full view; bootstrap returns `budget` with the right numbers. In `BudgetGuardTests`: `Document_analysis_at_cap_stores_failed` registers a `FakeAiProvider` whose `Respond` throws `AiBudgetLimitReachedException`, calls a document analyse endpoint and asserts 2xx with `analysisStatus = "failed"` (not 409) — proving the document catch path; the real guard refusal is covered by `AiBudgetGuardTests`.
- [ ] **Step 3: Run** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~InterviewBudgetTests|FullyQualifiedName~AiBudgetGuardTests|FullyQualifiedName~SettingsBudgetTests|FullyQualifiedName~BudgetGuardTests"`. Expected: FAIL.
- [ ] **Step 4: Implement.** `UsageLedger` implements the new `IUsageLedger` methods writing the full reservation row via SQL (do not reuse `RecordAsync`); aggregates exclude `task_alias='interview.reservation'` and join `reserved` rows through `interviews.reservation_ledger_entry_id`. `GeminiProvider` calls the guard before the first attempt; `StructuredRequest.InterviewId` is threaded from callers. `AiBudgetGuard` depends on `InterviewBudget` (not the reverse) and uses `IsProtectedAsync`. Per-minute USD comes from `rateCard.Estimate(reasoningModelId, InputTokensPerMinute, OutputTokensPerMinute, 0)`, which also supplies `rateCard_version`. Guard `fx <= 0` by writing `estimated_cost_usd = 0` instead of dividing (the shipped local `AiBudget:FxPhpPerUsd` is `0`; deploy sets it). Add a `LedgerRecordingProvider` (before delegating it records a reconciled row `"${request.OperationId}#1"` with **1,000,000 input and 1,000,000 output tokens**, zero thinking and `"{}"` metadata — at the factory rates that is ≈₱39.55, well above any test reservation) and an `ApiFactory.WithDocumentFakes(..., recordLedger: true)` path, so tests can assert ledger rows and over-reservation without the real provider. Add `AiBudgetLimitReachedException : AiException` and its `ProblemMapping` case. The settings endpoint takes `JsonElement body` directly and rejects an explicit `null` for any present field, a non-object body with 400 "Send a JSON object.", while an absent field stays unchanged; extend `SettingsService` with `UpdateAsync(JsonElement body, CancellationToken)`; extend `SettingsView` and bootstrap.
- [ ] **Step 5: Run** the Step 3 command, then `dotnet test .`. Expected: PASS.
- [ ] **Step 6: Commit:** `feat(interviews): budget reservation, cap guard and settings (R4)`

---

### Task 4: Creation and lifecycle (except start)

**Covers:** R2, R5 (pause/resume/complete/abandon), R6, R8, R9, R11 (error codes)

**Files:**
- Create: `src/InterviewCoach.Application/Interviews/{InterviewContracts.cs, InterviewViews.cs}`
- Create: `src/InterviewCoach.Infrastructure/Interviews/{InterviewService.cs, InterviewSweep.cs, InterviewProfileSnapshot.cs}`
- Create: `src/InterviewCoach.Api/Endpoints/InterviewEndpoints.cs`
- Modify: `src/InterviewCoach.Api/Program.cs`, `src/InterviewCoach.Infrastructure/DependencyInjection.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Interviews/{InterviewCreateTests.cs, InterviewLifecycleTests.cs, InterviewReadTests.cs}` (all inherit `InterviewTestBase`)

**Interfaces:**
- Consumes: `InterviewPlanner`, `InterviewBudget`, `IAiBudgetGuard` (guard not used directly here), `IAiConsentReader` (creation's 403), `GeminiOptions` (reasoning model id), `AppDbContext` (the snapshot loads the profile version through it; `CareerProfileQueries` exposes no version id).
- Produces:

```csharp
public sealed record CreateInterviewInput(string? CareerProfileKey, string? TargetLevel,
    Guid? JobDescriptionVersionId, Guid? ResumeVersionId, string? TargetRoleTitle,
    string? Mode, string? Channel, int? DurationLimitMinutes);

public sealed record InterviewCoverage(string CompetencyKey, string DisplayName, decimal Weight, int Minutes);
public sealed record InterviewDetail(Guid Id, string Status, string? PausedReason, string CareerProfileKey,
    int ProfileVersionNumber, string RubricVersion, string TargetLevel, string StartingLevel,
    string TargetRoleTitle, string Mode, string Channel, int DurationLimitMinutes, int ActiveSeconds,
    IReadOnlyList<InterviewCoverage> Coverage, decimal ReservationPhp, DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt, DateTimeOffset? EndedAt, DateTimeOffset? AbandonedAt,
    DateTimeOffset? ExpiredAt, DateTimeOffset? LastSeenAt);
public sealed record InterviewSummary(Guid Id, string Status, string CareerProfileKey, string TargetLevel,
    string Mode, string Channel, int DurationLimitMinutes, int ActiveSeconds,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record TurnView(Guid Id, int Sequence, string Question, string? Answer, Guid? AnswerId,
    string CompetencyKey, bool IsFollowUp, string QuestionType, DateTimeOffset CreatedAt,
    DateTimeOffset? AnsweredAt);
public sealed record InterviewEnvelope(InterviewDetail Interview, TurnView? LatestTurn, bool Ended);

public static class InterviewViews
{
    public static InterviewDetail Detail(Interview interview, decimal reservationPhp);   // parses plan coverage only
    public static TurnView Turn(InterviewTurn turn);
    public static InterviewEnvelope Envelope(Interview interview, InterviewTurn? latestTurn, decimal reservationPhp);
}

public sealed class InterviewSweep(AppDbContext db, InterviewBudget budget, TimeProvider clock)
{
    public Task RunAsync(CancellationToken ct);                                    // stale + 7-day expiry for the open Interview
    public Task<Interview?> RunStaleOnlyAsync(Guid interviewId, CancellationToken ct); // stale active→interrupted only
}

public sealed record HeartbeatResult(bool Ended, InterviewEnvelope? Envelope);
public sealed class InterviewService
{
    public Task<DocumentOutcome<InterviewEnvelope>> CreateAsync(CreateInterviewInput input, CancellationToken ct);
    public Task WriteSweepAsync(CancellationToken ct);                 // runs before list/get/every action/create
    public Task<DocumentOutcome<InterviewEnvelope>> PauseAsync(Guid id, CancellationToken ct);
    public Task<DocumentOutcome<InterviewEnvelope>> ResumeAsync(Guid id, CancellationToken ct);
    public Task<DocumentOutcome<InterviewEnvelope>> CompleteAsync(Guid id, CancellationToken ct);
    public Task<DocumentOutcome<InterviewEnvelope>> AbandonAsync(Guid id, CancellationToken ct);
    public Task<DocumentOutcome<HeartbeatResult>> HeartbeatAsync(Guid id, CancellationToken ct);  // no end → NoContent
    public Task<DocumentOutcome<InterviewDetail>> GetAsync(Guid id, CancellationToken ct);
    public Task<IReadOnlyList<InterviewSummary>> ListAsync(CancellationToken ct);
}
```

`StartAsync` is added in Task 5, once `InterviewTurnService` can generate the opening Turn. `InterviewViews` is the single detail mapper both services use, avoiding a cycle. `InterviewErrors` constants live in `Application/Interviews/InterviewContracts.cs` (like `DocumentErrors`), not in the endpoint file.

`DocumentOutcome`/`DocumentErrors`/`DocumentResults.ToHttp` are reused; `InterviewErrors` lives in `Application/Interviews/InterviewContracts.cs`.

- [ ] **Step 1: Write failing create tests:** 201 envelope; voice → validation; bad level/mode/duration; unknown profile → 404; wrong-kind version id → 404; consent → 403; reservation shortfall → 409; open Interview → 409; double create → one 201 one 409; reservation row exists with every column; selected versions get `used_at`; `targetRoleTitle` trims, rejects 201 characters, and defaults parent JD title → analysed title → profile displayName; no AI call.
- [ ] **Step 2: Write failing lifecycle tests:** pause adds gap/releases/clears reason; resume stale→interrupted first; `resume_after_long_pause_is_not_immediately_interrupted` (set `last_seen_at` 5 minutes back on a paused row, resume, assert the next read stays `active`); resume past window returns 409 **`INTERVIEW_RESUME_EXPIRED`** with its message and leaves the row `expired`, while a row already `expired` returns `INTERVIEW_INVALID_STATE`; `Resume_that_does_not_fit_the_budget_stays_paused` (409 `AI_BUDGET_LIMIT_REACHED`, status unchanged); stale sweep on read/list (transcript sweep is Task 5); `Create_sweeps_a_stale_active_interview_to_interrupted_then_expired` (an `active` row with a 5-minute-old `last_seen_at` becomes interrupted during create, so the new Interview is created); `complete_from_paused_or_interrupted_keeps_released`, `Complete_from_expired_stamps_the_actual_spend`; abandon; action-specific 409 details for pause/resume/complete/abandon/heartbeat; heartbeat 204 normally and 200 when it ends, `heartbeat_ends_at_duration_limit` with `last_checkpoint_at` advanced; complete's final gap applies only from `active`; `Resume_does_not_immediately_pause_for_lifetime_spend` (seed prior turn spend, resume succeeds with a remaining-minutes reservation instead of 409; the turn half is Task 5's `Over_reservation_pauses_with_the_budget_reason`); one-open; 401; antiforgery.
- [ ] **Step 3: Write failing read tests:** list shape and `createdAt` ordering; detail coverage only; `reservationPhp` is the row estimate while `reserved` and `0` once `released`/`reconciled`; 404 `INTERVIEW_NOT_FOUND` on get, pause, resume, complete, abandon and heartbeat for an unknown id, before any state check (start/answers/transcript 404s arrive with Task 5).
- [ ] **Step 4: Run** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~InterviewCreateTests|FullyQualifiedName~InterviewLifecycleTests|FullyQualifiedName~InterviewReadTests"`. Expected: FAIL.
- [ ] **Step 5: Implement** the service, sweep, snapshot mapping and endpoints. Creation is one transaction: insert the `ready` Interview, stamp `used_at` on the selected versions, reserve the budget row, commit — so a failed reservation or insert leaves no `used_at` change behind. A `DbUpdateException` whose constraint is `ux_interviews_one_open` rolls the transaction back and returns `INTERVIEW_ALREADY_ACTIVE` (two concurrent creates: one wins, the other gets 409). `WriteSweepAsync` runs `InterviewSweep.RunAsync` before `ListAsync`, `GetAsync`, `CreateAsync`, and before every action **except resume**. `ResumeAsync` uses `RunStaleOnlyAsync` (stale `active → interrupted` for that row only), then checks the 7-day window: past it, it applies the expiry transition, releases the reservation and returns 409 `INTERVIEW_RESUME_EXPIRED`; a row already `expired` returns 409 `INTERVIEW_INVALID_STATE`. Resume then calls `InterviewBudget.FitsAsync` for the remaining-minutes reservation and returns 409 `AI_BUDGET_LIMIT_REACHED` without changing status when it does not fit. The heartbeat endpoint maps `Ended == false` to 204 and `Ended == true` to 200 with `Envelope`. `InterviewProfileSnapshot` loads the published `CareerProfileVersion` and its competencies **via `AppDbContext`** (`CareerProfileVersions.Include(version => version.Competencies).ThenInclude(competency => competency.Competency).Include(version => version.Competencies).ThenInclude(competency => competency.Skills).ThenInclude(skill => skill.Skill)`) because the read views expose no version id, `scenario_seeds` or `question_blueprint`, and re-implements the "currently published, active version" lookup against `CareerProfile.LifecycleStatus`/`CurrentVersionNumber`; it builds `PlanInput` (prior turns from closed Interviews for the same `career_profile_key`, full per-level question blueprint parsed from `QuestionBlueprint`), calls `InterviewPlanner`, and supplies the JD signals from a completed analysis.
- [ ] **Step 6: Register** `InterviewSweep`, `InterviewProfileSnapshot` and `InterviewService` in `Program.cs` as their classes land; run Step 4, then `dotnet test .`. Expected: PASS.
- [ ] **Step 7: Update** `docs/API_SPEC.md` §7/§11 for these routes and codes.
- [ ] **Step 8: Commit:** `feat(interviews): creation and lifecycle (R2, R5, R6)`

---

### Task 5: Start and text turn loop

**Covers:** R7, R8 (transcript), R5 (start), R12, R11 (turn docs)

**Files:**
- Create: `src/InterviewCoach.Application/Interviews/InterviewTurnContracts.cs`
- Create: `src/InterviewCoach.Infrastructure/Interviews/{InterviewTurnService.cs, InterviewPrompts.cs, TurnValidation.cs, TurnModel.cs}`
- Create: `src/InterviewCoach.Infrastructure/Interviews/InterviewTurn.schema.json`
- Modify: `src/InterviewCoach.Infrastructure/InterviewCoach.Infrastructure.csproj` (embed `Interviews\*.schema.json`)
- Modify: `src/InterviewCoach.Infrastructure/Interviews/InterviewService.cs` (add `StartAsync`)
- Modify: `src/InterviewCoach.Api/Endpoints/InterviewEndpoints.cs`
- Modify: `src/InterviewCoach.Infrastructure/DependencyInjection.cs`
- Test: `tests/InterviewCoach.UnitTests/Interviews/{InterviewPromptsTests.cs, TurnValidationTests.cs}`, `tests/InterviewCoach.IntegrationTests/Interviews/InterviewTurnTests.cs` (inherits `InterviewTestBase`)

**Interfaces:**
- Consumes: `IGenerativeAIProvider`, `InterviewBudget`, `InterviewSweep`, `AppDbContext` (loads the JD parent title and builds the envelope with `InterviewViews`/`InterviewBudget`; it does not depend on `InterviewService`).
- Produces:

```csharp
public sealed record AnswerInput(string? AnswerId, string? Text);   // Application/Interviews/InterviewTurnContracts.cs
public sealed record TurnModel(string Question, bool IsFollowUp, string QuestionType);  // Infrastructure/Interviews/TurnModel.cs

public sealed record OpeningTurnDraft(string Question, string CompetencyKey, bool IsFollowUp, string QuestionType);

public sealed class InterviewTurnService
{
    public Task<OpeningTurnDraft> GenerateOpeningAsync(Interview interview, CancellationToken ct); // no persistence
    public Task<DocumentOutcome<InterviewEnvelope>> AnswerAsync(Guid interviewId, AnswerInput input, CancellationToken ct);
    public Task<DocumentOutcome<TranscriptView>> TranscriptAsync(Guid interviewId, CancellationToken ct);
}
public sealed record TranscriptView(InterviewDetail Interview, IReadOnlyList<TurnView> Turns); // same file; built with InterviewViews

public enum TurnDisposition { Accept, Correct, Fallback, Failed }
public sealed record TurnDecision(TurnDisposition Disposition, string Question, string CompetencyKey,
    bool IsFollowUp, string QuestionType);
public static class TurnValidation
{
    public const int MaxQuestionLength = 2000;
    public static TurnDecision Decide(TurnModel model, InterviewPlan plan, string requestedCompetency,
        string? answeredCompetency, int followUpsUsed, bool opening, bool corrected);
    // Accept: valid; Correct: fixable (bad type → Fallback to the alphabetically first mix key, or follow-up
    // not allowed → drop the follow-up flag) while a correction attempt remains; Fallback/Failed once `corrected`.
    // An empty or >2,000-character question is Correct on the first pass (the `:fix:` call runs) and
// Failed only once `corrected`: 502 AI_OUTPUT_INVALID and no Turn persisted.
}
public sealed record TurnPromptTurn(int Sequence, string Question, string? Answer);
public sealed record TurnPromptInput(InterviewPlan Plan, string RequestedCompetency,
    IReadOnlyList<TurnPromptTurn> Turns, string? NewAnswer, int RemainingActiveMinutes, string TargetRoleTitle,
    string? JobDescriptionTitle, IReadOnlyList<string> DocumentAnalyses, bool Opening, PlanDifficulty Difficulty);
// The text loop has no evaluation (piece 5), so `TurnPromptInput` has no directive parameter here;
// piece 5 appends an optional `EvaluationDirective? PreviousDirective = null`.
public static class InterviewPrompts
{
    public const int AnalysisCharacterLimit = 2000;
    public const int TranscriptTurnLimit = 20;
    public static string UserContent(TurnPromptInput input);
    public static string SchemaJson { get; }
}

// added to InterviewService in this task
public Task<DocumentOutcome<InterviewEnvelope>> StartAsync(Guid id, CancellationToken ct);
```

- [ ] **Step 1: Write failing unit tests:** prompt includes plan weights/minutes/target turns, the requested competency objective/seeds, question mix, difficulty, remaining minutes, role/JD titles, only last 20 turns and analyses cut at 2,000, and wraps untrusted text in clear delimiters; schema types `question`/`questionType` as strings; response validation rejects empty, >2,000, unknown type; follow-up keeps answered competency; cap violation falls back; alphabetically first type fallback.
- [ ] **Step 2: Write failing integration tests:** start→active with opening turn and it targets the highest-weight competency; `An_answer_fills_the_newest_unanswered_turn` (newest unanswered; none → 409); `Start_on_an_active_interview_makes_no_provider_call` (assert the fake's call count is unchanged and the newest turn is returned); with `recordLedger: true`, a failed start records an attempt and writes no Turn; two concurrent starts produce one `active` Interview with one opening Turn and both callers get the winner's detail; `opening_invalid_type_is_corrected_then_falls_back`; `opening_follow_up_is_persisted_as_primary`; answer saves before AI; `answer_on_stale_active_is_rejected` (5-minute gap → sweeping first marks interrupted, answer 409); `Heartbeat_and_answer_each_add_their_gap_once` (two heartbeats around an answer add each interval once); idempotent replay before/after end; replay ignores text; retry only when active+reserved+no later turn; `Replay_after_reload_generates_the_next_turn_once`; no generation when paused/expired/unreserved; wrong 409 details; hard-limit answer committed then Ended with no AI; wrap-up prompt at ≤3 min; `Over_reservation_pauses_with_the_budget_reason` (with `recordLedger: true`); unique ledger rows for gen/fix/retry (inspect via SQL); `Concurrent_replays_persist_one_turn`; two concurrent answers with different `answerId`s do not overwrite one Turn; `A_follow_up_keeps_the_answered_competency`; `empty_or_oversized_question_persists_no_turn`; `Scheduled_coverage_follows_the_planner`; 404 on `/start`, `/answers` and `/transcript`; `answerId` recovery; stale sweep on transcript; provider failure leaves answer saved; consent 403; 401/antiforgery.
- [ ] **Step 3: Run** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~InterviewTurnTests"` plus `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~InterviewPromptsTests|FullyQualifiedName~TurnValidationTests"`. Expected: FAIL.
- [ ] **Step 4: Implement.** The opening Turn targets the plan's **highest-weight competency, ties by plan order** (not `NextCompetency`); later primaries use `InterviewPlanner.NextCompetency(InterviewPlanner.Parse(interview.Plan), turns)` over primary turns only. `AnswerAsync` and `StartAsync` run `InterviewSweep.RunAsync` first. Register `InterviewTurnService` in `DependencyInjection.cs`. Generate `interview:<id>:turn:<n>:gen:<hex8>`, validate, correct once (`:fix:`), persist; `AnswerAsync` follows the R7 order and conditional writes, sets `last_checkpoint_at` on each persisted answer and `updated_at` on Turn writes, and applies the post-turn over-reservation outcome (finish the turn, release the reservation, `paused_reason='budget'`, status `paused`) **including the opening Turn after Start**; `TranscriptAsync` sweeps and returns the envelope. `InterviewPrompts` renders untrusted values inside the fence after scrubbing the fence markers, so no answer/analysis can close it from inside. `PlanInput.ReasoningModelId` is `GeminiOptions.ReasoningModelId`. `InterviewService.StartAsync` first returns the current detail without a provider call when the Interview is already `active`; otherwise it calls `GenerateOpeningAsync` (which returns a draft and persists nothing), then in **one transaction** sets `started_at`/`last_seen_at`/`last_checkpoint_at`, status `active`, and inserts the opening Turn; on a unique `(interview_id, sequence)` conflict from a concurrent start it returns the winner's detail. Use the reasoning alias and `StructuredRequest.InterviewId`.
- [ ] **Step 5: Run** the same filters, then `dotnet test .`. Expected: PASS.
- [ ] **Step 6: Update** `docs/API_SPEC.md` §7 for answers/heartbeat/transcript and the `answerId` note.
- [ ] **Step 7: Commit:** `feat(interviews): text turn loop with idempotent answers (R7)`

---

### Task 6: Web settings, bootstrap budget and navigation

**Covers:** R10 (settings/nav)

**Files:**
- Modify: `web/src/lib/api/client.ts` (`Bootstrap.budget`)
- Create: `web/src/lib/interviews/types.ts`
- Modify: `web/src/app/(app)/settings/page.tsx`, `web/src/components/settings/settings-page.test.tsx`
- Create: `web/src/components/settings/budget-form.tsx` (client component for the two new fields)
- Modify: `web/src/components/app-shell/sidebar.tsx`, `web/src/components/app-shell/app-shell.test.tsx`
- Modify: `web/src/app/(app)/dashboard.test.tsx` and `web/src/app/(app)/page.tsx` for the resume card CTA
- Test: `web/src/components/settings/settings-page.test.tsx`, `web/src/components/app-shell/app-shell.test.tsx`, `web/src/app/(app)/dashboard.test.tsx`

**Interfaces:**
- Produces: `web/src/lib/interviews/types.ts` with `InterviewStatus`, `InterviewDetail`, `TurnView`, `TranscriptView` (`{ interview, turns }`), `InterviewEnvelope`, `CreateInterviewInput`, `AnswerInput` (`{ answerId, text? }`), `BudgetStatus` matching the API camelCase; bootstrap `budget: BudgetStatus`; sidebar item `{ href, label, icon }` using `MessagesSquare` from `lucide-react` between Resumes and Settings.

- [ ] **Step 1: Write failing tests:** bootstrap type carries budget; settings page renders budget/duration controls, saves partial updates, keeps the Privacy card, rejects null client-side; sidebar/nav list includes "New interview"; dashboard shows the CTA when no open Interview and the resume card when one exists (mock `GET /interviews`).
- [ ] **Step 2: Run** `npx vitest run src/components/settings src/components/app-shell "src/app/(app)/dashboard"`. Expected: FAIL.
- [ ] **Step 3: Implement** types, controls (number 500–1000, select durations), `invalidateBootstrap()` after save, sidebar item and dashboard CTA.
- [ ] **Step 4: Run** Step 2, then `npx vitest run`, `npx tsc --noEmit`. Expected: PASS.
- [ ] **Step 5: Commit:** `feat(web): interview budget settings and entry point (R10)`

---

### Task 7: Web setup and ready review

**Covers:** R2 (UI), R10 (setup/ready)

**Files:**
- Create: `web/src/app/(app)/interviews/new/page.tsx`, `web/src/app/(app)/interviews/[id]/page.tsx`
- Create: `web/src/components/interviews/{new-interview-form.tsx, interview-review.tsx, consent-gate.ts}`
- Test: `web/src/components/interviews/new-interview-form.test.tsx`, `web/src/app/(app)/interviews/interviews-pages.test.tsx`

**Interfaces:**
- Consumes: `GET /api/v1/career-profiles`, `GET /api/v1/developer-profile`, `GET /api/v1/settings` (default duration), `GET /api/v1/job-descriptions`, `/resumes`, `GET /api/v1/interviews`, `POST /api/v1/interviews`, detail/start/abandon, `withConsent`.
- Produces: setup form preselected from the Developer Profile defaults and `defaultDurationMinutes`; redirect to `/interviews/[id]` when an open Interview exists; after create navigate to the room's `ready` state; `invalidateBootstrap()` after create, start and abandon; budget copy uses `reservationPhp` + bootstrap `remainingPhp`/`warning`. `consent-gate.ts` exports `runWithConsent<T>(call, openConsentModal)` wrapping the existing `withConsent`, using `getBootstrap().consentVersion` and the existing `ConsentModal` rendered by the setup/room component; setup and Start call it.

- [ ] **Step 1: Write failing tests:** new page redirects on an open Interview; form defaults; voice not offered; both documents selectable and latest version resolved via detail; create navigates and invalidates bootstrap; a create 409 `INTERVIEW_ALREADY_ACTIVE` loads the open Interview and navigates to `/interviews/{id}` (R11 lost-response recovery); ready review shows coverage rows, Start, Abandon; Start failure shows the fixed message and stays ready; other 409 messages shown verbatim.
- [ ] **Step 2: Run** `npx vitest run src/components/interviews "src/app/(app)/interviews"`. Expected: FAIL.
- [ ] **Step 3: Implement** the pages/components using `serverApiJson` for reads and `apiFetch` for mutations, with the existing guards (401 redirect, not-ready shell, 404). The form's create catch treats `INTERVIEW_ALREADY_ACTIVE` as success (R11): fetch `GET /interviews`, find the open row, and navigate to `/interviews/{id}`; other errors keep the current message.
- [ ] **Step 4: Run** Step 2, `npx vitest run`, `npx tsc --noEmit`, `npx eslint src/components/interviews "src/app/(app)/interviews"`. Expected: PASS.
- [ ] **Step 5: Commit:** `feat(web): interview setup and ready review (R10)`

---

### Task 8: Web text room

**Covers:** R7 (UI), R10 (room), R12 (consent path)

**Files:**
- Create: `web/src/components/interviews/{interview-room.tsx, answer-form.tsx, heartbeat.ts, consent-gate.ts}` (reuse Task 7's `consent-gate.ts` if created there; otherwise create it here)
- Modify: `web/src/app/(app)/interviews/[id]/page.tsx`
- Test: `web/src/components/interviews/interview-room.test.tsx`, `web/src/components/interviews/answer-form.test.tsx`

**Interfaces:**
- Consumes: `GET /interviews/{id}/transcript`, `POST /answers`, `/heartbeat`, `/pause`, `/resume`, `/complete`, `/abandon`, `withConsent`.
- Produces: room states per R10; 5-second transcript poll while active/visible; heartbeat every 20s and on visibility change with the 200 end body; answers keep `answerId` on failure and Continue on active newest-answered; `invalidateBootstrap()` after every successful answer/pause/resume/complete/abandon; budget-paused message; 90-minute warning; transcript `answerId` recovery.

- [ ] **Step 1: Write failing tests:** active room submits text, disables while busy, shows a 20,000-character counter and renders the next question; provider failure keeps text/`answerId` and Retry re-posts same id; Continue appears only for active+reserved newest answered and reloads; paused/interrupted show Transcript + Resume + End + Abandon; expired shows a read-only transcript + End + Abandon; ended/abandoned are read-only; budget-paused copy; heartbeat interval and 200 end transition; a successful answer/pause/resume/complete/abandon calls `invalidateBootstrap()`; 409 refreshes; a retried `/complete` or `/abandon` 409 "This interview is already closed." refreshes and shows no error; poll stops when hidden; consent modal path retries once; End asks for confirmation.
- [ ] **Step 2: Run** `npx vitest run src/components/interviews`. Expected: FAIL.
- [ ] **Step 3: Implement** with a single state object from the transcript envelope; use fake timers in tests; no new polling library. A retried `/complete` or `/abandon` 409 "This interview is already closed." refreshes with no error copy.
- [ ] **Step 4: Run** Step 2, `npx vitest run`, `npx tsc --noEmit`, `npx eslint src/components/interviews "src/app/(app)/interviews"`. Expected: PASS.
- [ ] **Step 5: Commit:** `feat(web): text interview room with heartbeat and recovery (R10)`

---

### Task 9: Docs and end-to-end verification

**Covers:** R11, R13 (integration/web docs)

**Files:**
- Modify: `docs/API_SPEC.md` §1/§3/§7/§11, `docs/AI_INTEGRATION.md` §4/§7, `GLOSSARY.md`, `docs/database/schema.sql`, `docs/DATABASE_SCHEMA.md`
- Test: existing suites only

- [ ] **Step 1:** Reconcile API_SPEC §1 (bare array, conditional writes, answerId, no Idempotency-Key for create/start/pause/resume/complete/abandon, and the lost-response 409-as-success client rule), §3 (budget/bootstrap/settings with aiConsent, and mark `/settings/ai-budget` superseded), §7 (this piece's routes, later-piece markers, `mode`/`channel` required), §11 (new codes).
- [ ] **Step 2:** Reconcile AI_INTEGRATION §4/§7 (version FKs + plan JSON, prompt version/model id in the plan) and the GLOSSARY Ready, Active, Interview Plan, Answer, Turn, Usage Ledger and Reservation entries plus the narrowed Expired wording.
- [ ] **Step 3:** Ensure the schema docs match the migration exactly (no planned interview/budget tables or columns remain).
- [ ] **Step 4: Run** `dotnet test .` and from `web/`: `npx vitest run`, `npx tsc --noEmit`, `npx eslint .`. Expected: PASS.
- [ ] **Step 5: Commit:** `docs(interviews): API, schema and AI integration reconciled (R11)`

---

## Review Focus

1. **Active time double-count.** An answer adds `min(now-last_seen,60s)` and **must** set `last_seen_at`; otherwise the next heartbeat and complete re-add the interval. Task 5 `Heartbeat_and_answer_each_add_their_gap_once`.
2. **Budget pause on resume.** Overage is measured since `reservation_spend_baseline_php`, not lifetime spend. Task 3 formula test + Task 5 `Over_reservation_pauses_with_the_budget_reason` and Task 4 `Resume_does_not_immediately_pause_for_lifetime_spend`.
3. **Recovery after reload.** A failed generation leaves an answered Turn with no successor; the transcript's `answerId` and the active-only Continue must regenerate it. Task 5 `Replay_after_reload_generates_the_next_turn_once`.
4. **Follow-up ownership.** A follow-up keeps the answered competency and does not advance scheduling. Task 5 `A_follow_up_keeps_the_answered_competency`.
5. **Cap at Document Analysis.** The guard throws inside `GeminiProvider`; Document Analysis stores `failed` rather than surfacing a 409. Task 3 `document_analysis_at_cap_stores_failed`.

