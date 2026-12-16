# Practice Drills Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to work through this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first — it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Turn each graded report question into a targeted re-answer loop: create a Practice Drill from an ended Interview question, re-answer it, evaluate with the existing Evaluation prompt/Rubric/normalizer, and show before/after evidence, with practice drills isolated from Interviews, trends and Proficiency.

**Architecture:** A new `practice_drills` row snapshots the source question/competency/levels and stores one answer plus its normalized evaluation JSON. `PracticeDrillService` owns creation, reading, answer persistence, locked AI evaluation in a child DI scope (so usage-ledger rows commit independently of the row-lock transaction), and retry. Minimal API endpoints expose create/read/answer/evaluate. The web report gains a re-answer button that navigates to a dedicated `/practice/[id]` page.

**Tech Stack:** .NET 10 Minimal APIs, EF Core 10 + Npgsql (snake_case), xUnit v3 + Testcontainers.PostgreSql + WebApplicationFactory + FakeAiProvider, Next.js App Router, TypeScript, React Testing Library + Vitest.

**Spec:** `docs/superpowers/specs/2026-12-16-practice-drills-design.md`
**Branch:** phase-4-enhancements (from main) — final review MERGE_BASE: `git merge-base main HEAD` (if `origin/main` exists and `main` is behind it, use `origin/main`).

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says — append or strike, confirmed with the user — and commit as `spec(practice-drills): rulings reconciled — <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with the full "Rulings I made" list in the commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- Glossary: use **Practice Drill**, **Evaluation**, **Rubric**, **Interview**, **Turn**, **Answer**, **Report**, **Career Profile**. "Practice drill" is a separate entity, never an Interview row; no synonyms such as "retry", "flashcard" or "drill session".
- No AI attribution or tool names in code, comments, commit messages or docs. No workflow/plan/AC references in code comments or test names. Commit subject imperative, ≤72 characters. Never push or deploy.
- Schema exactness (R1): table `practice_drills`; columns `id uuid PK DEFAULT gen_random_uuid()`, `source_interview_id uuid NOT NULL`, `source_turn_id uuid NOT NULL`, `career_profile_id uuid NOT NULL`, `career_profile_version_id uuid NOT NULL`, `question text NOT NULL`, `competency_key varchar(120) NOT NULL`, `question_type varchar(40) NOT NULL`, `target_level varchar(20) NOT NULL`, `judged_level varchar(20) NOT NULL`, `status varchar(20) NOT NULL DEFAULT 'ready'`, `answer_id uuid NULL`, `answer text NULL`, `answered_at timestamptz NULL`, `evaluation jsonb NULL`, `model_id varchar(120) NULL`, `prompt_version varchar(40) NULL`, `evaluated_at timestamptz NULL`, `created_at timestamptz NOT NULL`, `updated_at timestamptz NOT NULL`.
- Checks: `ck_practice_drills_status`: `status IN ('ready','answered','evaluated')`; `ck_practice_drills_target_level`: `target_level IN ('junior','mid','senior','architect','ai_assessed')`; `ck_practice_drills_judged_level`: `judged_level IN ('junior','mid','senior','architect')`. FKs: source interview → `interviews(id) ON DELETE CASCADE`; source turn → `interview_turns(id) ON DELETE CASCADE`; `(career_profile_version_id, career_profile_id)` → `career_profile_versions(id, career_profile_id)` `Restrict` (mirror `InterviewConfiguration`). Indexes on `source_interview_id` and `source_turn_id`.
- Error contracts (Problem Details via `DocumentResults.ToHttp`): `INTERVIEW_NOT_FOUND` 404 "Interview not found."; `TURN_NOT_FOUND` 404 "Turn not found."; `CONSENT_REQUIRED` 403 "AI consent is required."; `PRACTICE_DRILL_SOURCE_NOT_ELIGIBLE` 409 "Only a graded question from an ended interview can be practised."; `PRACTICE_DRILL_NOT_FOUND` 404 "Practice drill not found."; `PRACTICE_DRILL_ALREADY_ANSWERED` 409 "This drill already has an answer."; `PRACTICE_DRILL_NOT_ANSWERED` 409 "Answer this question before evaluating."; existing `AI_OUTPUT_INVALID` 502 "The AI provider returned output that could not be used.".
- Validation messages: invalid `answerId` → 400 field `answerId` "Provide an answer id."; trimmed `text` outside 1–20,000 characters → 400 field `text` "Write between 1 and 20,000 characters.". `/answers` order is R4 steps 1–7: answerId parse, drill load (404), same-answerId replay (200 current view, ignores text), different stored answer (409), text validation (400), atomic `UPDATE ... WHERE status='ready' AND answer IS NULL AND answer_id IS NULL` (zero rows reload: missing → 404; same answerId → 200 current view; different → 409), locked evaluation.
- Evaluation (R5): `OperationId(drillId, answerId) => $"practice-drill:{drillId}:eval:{answerId}:gen:{Guid.NewGuid().ToString("N")[..8]}"`; `TaskAlias = TaskAliases.TextReasoning`; `InterviewId = null`; `EvaluationPrompts.SystemInstruction`, `EvaluationPrompts.UserContent(new EvaluationPromptInput(question, answer, competencyKey, questionType, targetLevel, judgedLevel, rubric, mappedSkills))`, `EvaluationPrompts.SchemaJson`; normalize with `EvaluationValidation.Normalize(model, rubric, drill.Id, competencyKey, judgedLevel)`; store `PracticeDrillEvaluationView` JSON (Directive dropped), `ModelId = result.ModelId`, `PromptVersion = EvaluationPrompts.PromptVersion`. No skill assessments, Interview rows, reservations or progress changes.
- Concurrency/ledger isolation: `/evaluate` and the `/answers` winner use a transaction on the service's main `AppDbContext` with `SELECT * FROM practice_drills WHERE id = @id FOR UPDATE`. Missing row → 404; `evaluated` → current view no AI; `ready` → 409 `PRACTICE_DRILL_NOT_ANSWERED`; `answered` → call `IGenerativeAIProvider` resolved from a child scope (`await using var scope = scopes.CreateAsyncScope()`), so its scoped `IUsageLedger`/`AppDbContext` commit the usage row on a separate connection. On AI failure or `AI_OUTPUT_INVALID`, roll back the lock transaction and keep the usage row; on success update the drill in the lock transaction and commit. Duplicate `/answers` with same answerId never waits or calls AI.
- JSON options: camelCase (`JsonSerializerDefaults.Web`) matching existing API contracts. API route group `.RequireAuthorization()`; every POST endpoint `.AddEndpointFilter<AntiforgerySetup.Filter>()`.
- UI copy: level labels `junior`→"Junior", `mid`→"Mid-level", `senior`→"Senior", `architect`→"Architect", `ai_assessed`→"AI-assessed"; context labels "Target: {level}", "Judged at: {level}"; heading "Practice drill"; back link "Back to report"; buttons "Re-answer this question", "Retry evaluation", "Try again"; busy labels "Starting…" and "Evaluating…"; sections "Your submitted answer", "What worked", "What to improve", "Stronger answer", "Before and after"; link "Interview History"; fallbacks exactly as spec R7/R8; delta `+N`/`-N`/`0` only when both scores assessed numeric, otherwise "Not comparable"; unassessed/missing side "Not assessed".
- Test commands: .NET `dotnet test tests/InterviewCoach.UnitTests`, `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PracticeDrill"`, full `dotnet test`; web from `web/`: `npx vitest run <path>`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`. Integration tests require Docker (Postgres 17 Testcontainer).

## Review Focus

1. **Usage-ledger row survives a failed evaluation rollback.** The provider call must be in a child DI scope with its own connection; Task 3 `Failed_ai_keeps_answer_answered_and_retry_records_new_ledger_row` asserts two distinct ledger rows after failure + retry.
2. **Concurrent answer/evaluate writes never overwrite or duplicate AI work.** Task 3 `Concurrent_answers_with_different_ids_one_wins_one_409_one_ai_call` and `Concurrent_evaluate_calls_run_one_ai_and_return_evaluated_view`.
3. **Original material is hidden until evaluated.** Task 2 `Create_returns_201_location_and_ready_view_snapshot`; Task 3 `Answers_persist_then_evaluate_and_show_original_only_when_evaluated` and `Failed_ai_keeps_answer_answered_and_retry_records_new_ledger_row` (asserts `original == null` while `answered`); Task 5 `ready_state_hides_original_answer_and_improved_answer`.
4. **Cascade and all-data deletion remove drills.** Task 3 `Deleting_source_interview_cascades_drills` and `Delete_all_removes_practice_drills`.
5. **A drill deleted before a post-error refresh is not resurrected as an editable form.** Task 5 component test `refresh_404_replaces_form_with_error_and_history_link`.

---

### Task 1: Practice Drill domain, contracts, EF mapping and migration

**Covers:** R1, R3 (contract shapes)

**Files:**
- Create: `src/InterviewCoach.Domain/Interviews/PracticeDrill.cs`
- Create: `src/InterviewCoach.Domain/Interviews/PracticeDrillStatuses.cs`
- Create: `src/InterviewCoach.Application/Interviews/PracticeDrillContracts.cs`
- Create: `src/InterviewCoach.Infrastructure/Persistence/Configurations/PracticeDrillConfiguration.cs`
- Create: migration `src/InterviewCoach.Infrastructure/Persistence/Migrations/<timestamp>_PracticeDrills.cs` (generated)
- Modify: `src/InterviewCoach.Infrastructure/Persistence/AppDbContext.cs` (add `DbSet<PracticeDrill> PracticeDrills`)
- Modify: `tests/InterviewCoach.IntegrationTests/Persistence/InitialMigrationTests.cs` (add `"practice_drills"` between `"learning_recommendations"` and `"profile_competencies"`)
- Modify: `tests/InterviewCoach.IntegrationTests/Interviews/InterviewTestBase.cs` and `tests/InterviewCoach.IntegrationTests/Deletion/DeletionTestBase.cs` (add `DELETE FROM practice_drills;` before `DELETE FROM interview_turns;`)
- Test: `tests/InterviewCoach.IntegrationTests/Persistence/PracticeDrillPersistenceTests.cs`

**Interfaces:**
- Domain `InterviewCoach.Domain.Interviews`:
  - `public sealed class PracticeDrill` with get/set properties: `Guid Id; Guid SourceInterviewId; Guid SourceTurnId; Guid CareerProfileId; Guid CareerProfileVersionId; string Question; string CompetencyKey; string QuestionType; string TargetLevel; string JudgedLevel; string Status = "ready"; Guid? AnswerId; string? Answer; DateTimeOffset? AnsweredAt; string? Evaluation; string? ModelId; string? PromptVersion; DateTimeOffset? EvaluatedAt; DateTimeOffset CreatedAt; DateTimeOffset UpdatedAt;`
  - `public static class PracticeDrillStatuses { public const string Ready = "ready"; public const string Answered = "answered"; public const string Evaluated = "evaluated"; }`
- Application `InterviewCoach.Application.Interviews`:
  - `public sealed record PracticeDrillEvaluationView(IReadOnlyList<EvaluationDimension> Dimensions, string[] Strengths, string[] Weaknesses, string ImprovedAnswer);`
  - `public sealed record PracticeDrillOriginalView(string Answer, PracticeDrillEvaluationView Evaluation);`
  - `public sealed record PracticeDrillView(Guid Id, string Status, Guid SourceInterviewId, Guid SourceTurnId, string SourceInterviewTitle, string CareerProfileKey, string CareerProfileDisplayName, string CompetencyKey, string CompetencyDisplayName, string Question, string QuestionType, string TargetLevel, string JudgedLevel, string? Answer, Guid? AnswerId, DateTimeOffset? AnsweredAt, DateTimeOffset? EvaluatedAt, PracticeDrillEvaluationView? Evaluation, PracticeDrillOriginalView? Original, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);`
  - `public static class PracticeDrillErrors` with `NotFound = (404, "PRACTICE_DRILL_NOT_FOUND", "Practice drill not found.")`, `SourceNotEligible = (409, "PRACTICE_DRILL_SOURCE_NOT_ELIGIBLE", "Only a graded question from an ended interview can be practised.")`, `AlreadyAnswered = (409, "PRACTICE_DRILL_ALREADY_ANSWERED", "This drill already has an answer.")`, `NotAnswered = (409, "PRACTICE_DRILL_NOT_ANSWERED", "Answer this question before evaluating.")`.
- Infrastructure: `AppDbContext.PracticeDrills`; migration creates exact Global Constraints table/checks/indexes/FKs. `PracticeDrillConfiguration` uses `ToTable("practice_drills", table => ...)`, `HasColumnType("jsonb")` for `Evaluation`, `Question`/`Answer` text, snake_case naming via existing convention.

- [ ] **Step 1: Write failing persistence tests** in `PracticeDrillPersistenceTests(ApiFactory factory) : IAsyncLifetime` annotated with `[Collection("api")]` (so xUnit injects the shared `ApiFactory`), with cleanup deleting `practice_drills`, `interview_turns`, `interviews` in that order. Use a helper that seeds a Career Profile version (`db.CareerProfiles` + `CareerProfileVersions` existing published rows from `ApiFactory`), an ended Interview, and one InterviewTurn with `Answer = "Old answer."`, `AnswerId = Guid.NewGuid()`, `CompetencyKey = "dotnet.async-concurrency"`, `QuestionType = "concept"`. Tests:
  - `Schema_creates_ready_drill_and_cascades_on_interview_delete`: `PracticeDrills.Add` a drill with `Status = PracticeDrillStatuses.Ready`, save, read back `Status == "ready"`, `CreatedAt`/`UpdatedAt` equal, then delete the Interview and assert `await db.PracticeDrills.CountAsync(Ct) == 0`.
  - `Schema_rejects_unknown_status`: insert a drill with `Status = "planned"` and assert `DbUpdateException` whose inner `PostgresException.SqlState == "23514"`.
- [ ] **Step 2: Run tests to confirm failure:** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PracticeDrillPersistenceTests"`. Expected: FAIL (relation/entity missing).
- [ ] **Step 3: Implement entities/contracts/configuration/DbSet, then generate the migration:** `dotnet ef migrations add PracticeDrills -p src/InterviewCoach.Infrastructure -s src/InterviewCoach.Api -o Persistence/Migrations`. Inspect the migration: only `CreateTable("practice_drills")`, checks, two indexes, and FKs; no changes to other tables. Update the expected table list and test base cleanup SQL.
- [ ] **Step 4: Run tests to confirm pass:** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PracticeDrillPersistenceTests"` and `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~InitialMigrationTests"`. Expected: PASS.
- [ ] **Step 5: Commit:** `git add src tests && git commit -m "feat(practice-drills): schema, domain and migration (R1)"`.

---

### Task 2: Creation and read API

**Covers:** R2, R3, R9 (read/auth/antiforgery/creation isolation)

**Files:**
- Create: `src/InterviewCoach.Infrastructure/Interviews/PracticeDrillService.cs`
- Create: `src/InterviewCoach.Api/Endpoints/PracticeDrillEndpoints.cs`
- Modify: `src/InterviewCoach.Api/Program.cs` (register `builder.Services.AddScoped<PracticeDrillService>();` and `PracticeDrillEndpoints.Map(app);` beside the interview registrations)
- Test: `tests/InterviewCoach.IntegrationTests/Interviews/PracticeDrillTests.cs`

**Interfaces:**
- `PracticeDrillService` (`public sealed class`, namespace `InterviewCoach.Infrastructure.Interviews`), constructor `(AppDbContext db, IServiceScopeFactory scopes, SettingsService settings, TimeProvider clock)`:
  - `public async Task<DocumentOutcome<PracticeDrillView>> CreateAsync(Guid interviewId, Guid turnId, CancellationToken ct)`
  - `public async Task<DocumentOutcome<PracticeDrillView>> ReadAsync(Guid id, CancellationToken ct)`
  - private `ViewAsync(PracticeDrill drill, CancellationToken ct)` builds the view: source interview `TargetRoleTitle` fallback "Interview"; `CareerProfileKey` from `CareerProfiles` by drill `CareerProfileId`; `CareerProfileDisplayName` from `CareerProfileVersions.DisplayName`; `CompetencyDisplayName` from `ProfileCompetencies` join `CareerCompetencies` on exact `CareerProfileVersionId` and `CompetencyKey`, fallback `CompetencyKey`; `Original` only when `Status == Evaluated` from source `InterviewTurns.Answer` and source `AnswerEvaluations` `Scores` deserialized via a local `StoredEvaluationScores` record; `Evaluation` deserialized from `drill.Evaluation` with `JsonSerializerDefaults.Web` when non-null.
- `PracticeDrillEndpoints.Map(IEndpointRouteBuilder app)`:
  - `var interviews = app.MapGroup("/api/v1/interviews").RequireAuthorization();` and `interviews.MapPost("/{id:guid}/turns/{turnId:guid}/practice-drills", Create).AddEndpointFilter<AntiforgerySetup.Filter>();` returning `DocumentResults.ToHttp(outcome, view => TypedResults.Created($"/api/v1/practice-drills/{view.Id}", view))`.
  - `var drills = app.MapGroup("/api/v1/practice-drills").RequireAuthorization();` and `drills.MapGet("/{id:guid}", Read)` returning `Results.Ok(view)`.
  - `Create` calls `service.CreateAsync(id, turnId, ct)`; `Read` calls `service.ReadAsync(id, ct)`. `/answers` and `/evaluate` are added in Task 3.

- [ ] **Step 1: Write failing endpoint tests** in `PracticeDrillTests(ApiFactory factory) : InterviewTestBase(factory)`. Add helper `SeedGradedTurnAsync(AppDbContext db, string interviewStatus = InterviewStatuses.Ended, bool withAnswer = true, bool withEvaluation = true)` that seeds an Interview with `SeedInterviewAsync(db, interviewStatus)`, reads the first competency key of its profile version from `ProfileCompetencies` + `CareerCompetencies`, inserts a Turn (`Sequence = 1`, `Question = "How do you prevent deadlocks?"`, `CompetencyKey = key`, `QuestionType = "concept"`, `Answer = withAnswer ? "Old answer." : null`, `AnswerId = withAnswer ? Guid.NewGuid() : null`, `AnsweredAt = withAnswer ? now : null`), optionally inserts an `AnswerEvaluation` with `JudgedLevel = "mid"`, `RubricVersion = interview.RubricVersion`, `Scores = """{"dimensions":[{"key":"technical_accuracy","displayName":"Technical Accuracy","score":5,"assessed":true,"evidence":"Old evidence."}],"strengths":["Old strength"],"weaknesses":["Old weakness"],"improvedAnswer":"Old improved answer."}"""`, `Directive = """{"type":"none"}"""`, `ModelId = "test-reasoning"`, `PromptVersion = "answer-eval-3"`, returning `(interview, turn, evaluation)`. Tests use `using var host = Factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage()); var (client, token) = await ApiClient.SignedInAsync(host);` and `ApiClient.SendAsync(client, HttpMethod.Post, path, token, null)`:
  - `Create_returns_201_location_and_ready_view_snapshot`: POST `/api/v1/interviews/{interview.Id}/turns/{turn.Id}/practice-drills` → 201, `Location == "/api/v1/practice-drills/{id}"`, body fields `status == "ready"`, `sourceInterviewId`, `sourceTurnId`, `sourceInterviewTitle == "Engineer"`, `careerProfileKey == interview.CareerProfileKey`, `careerProfileDisplayName` non-empty, `competencyKey == turn.CompetencyKey`, `competencyDisplayName` non-empty, `question == turn.Question`, `questionType == "concept"`, `targetLevel == "mid"`, `judgedLevel == "mid"`, `answer == null`, `answerId == null`, `evaluation == null`, `original == null`. GET `/api/v1/practice-drills/{id}` returns the same fields (HTTP 200).
  - `Create_allows_multiple_drills_for_the_same_turn`: two POSTs → 201 with different `id`s; DB count 2.
  - `Create_returns_fixed_errors_in_spec_order`: assert each: unknown interview → 404 `code == "INTERVIEW_NOT_FOUND"`; turn from another interview/unknown → 404 `code == "TURN_NOT_FOUND"`; revoke consent (`UPDATE app_settings SET ai_consent_at = NULL`) on a valid source → 403 `code == "CONSENT_REQUIRED"`, then immediately restore consent (`UPDATE app_settings SET ai_consent_at = now(), ai_consent_version = '2026-12-10', ai_consent_withdrawn_at = NULL`) before the remaining assertions; active source interview → 409 `code == "PRACTICE_DRILL_SOURCE_NOT_ELIGIBLE"` detail exact; blank source answer → same 409; missing evaluation → same 409. Assert `ai.CallCount == 0` throughout.
  - `Read_unknown_is_404_PRACTICE_DRILL_NOT_FOUND`: GET random Guid → 404 with code and detail.
  - `Drills_require_authentication_and_antiforgery`: unauthenticated GET/POST without auth → 401; authenticated POST without X-CSRF-TOKEN → 400; authenticated POST with token → 201.
  - `Creation_does_not_create_an_interview_reservation_or_list_item`: after creating a drill, DB `Interviews.Count == 1`, `AiUsageLedger.Count == 0`, GET `/api/v1/interviews` contains only the source interview id.
  - `Create_is_allowed_while_another_interview_is_open`: seed the ended source Interview with its graded Turn plus a second Interview with status `InterviewStatuses.Ready`; POST the source turn's drill endpoint → 201 with `status == "ready"` (no open-Interview check).
- [ ] **Step 2: Run tests to confirm failure:** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PracticeDrillTests"`. Expected: FAIL (service/endpoints missing).
- [ ] **Step 3: Implement `PracticeDrillService` creation/read and view building, endpoints, registrations.** Creation order: load source interview (404), load turn by id+interview (404 `EvaluationErrors.TurnNotFound`), check `settings.GetStateAsync(ct) == AiConsentState.Current` (403 `InterviewErrors.ConsentRequired`), then check source `Status == InterviewStatuses.Ended`, trimmed turn answer non-empty, stored `AnswerEvaluations` row exists (409 `PracticeDrillErrors.SourceNotEligible`). Snapshot `JudgedLevel = evaluation.JudgedLevel`, `TargetLevel = interview.TargetLevel`, `Question = turn.Question`, `CompetencyKey = turn.CompetencyKey`, `QuestionType = turn.QuestionType`, profile ids from interview, `CreatedAt = UpdatedAt = clock.GetUtcNow()`. Add and save; return `Ok(await ViewAsync(drill, ct))`.
- [ ] **Step 4: Run tests to confirm pass:** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PracticeDrillTests"`. Expected: PASS.
- [ ] **Step 5: Commit:** `git add src tests && git commit -m "feat(practice-drills): create and read endpoints (R2, R3)"`.

---

### Task 3: Answer, evaluation, retry, concurrency and deletion isolation

**Covers:** R4, R5, R6, R9

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Interviews/PracticeDrillService.cs` (add `AnswerAsync`, `EvaluateAsync`, `OperationId`, private locked evaluation, evaluation JSON helpers)
- Modify: `src/InterviewCoach.Api/Endpoints/PracticeDrillEndpoints.cs` (add POST `/answers` with `AnswerInput`, POST `/evaluate`)
- Test: `tests/InterviewCoach.IntegrationTests/Interviews/PracticeDrillTests.cs` (append tests; add `using InterviewCoach.Application.Ai;` and `using InterviewCoach.Infrastructure.Documents;` as needed)
- Test: `tests/InterviewCoach.IntegrationTests/Deletion/InterviewDeletionTests.cs` or `AllDataDeletionTests.cs` only if needed for the two deletion tests; prefer keeping them in `PracticeDrillTests.cs` using `DeletionService` through `host.Services.CreateScope()`.

**Interfaces:**
- `PracticeDrillService` adds:
  - `public static string OperationId(Guid drillId, Guid answerId)` exact Global Constraints format.
  - `public async Task<DocumentOutcome<PracticeDrillView>> AnswerAsync(Guid id, AnswerInput input, CancellationToken ct)`
  - `public async Task<DocumentOutcome<PracticeDrillView>> EvaluateAsync(Guid id, CancellationToken ct)`
  - private `EvaluateLockedAsync(Guid id, CancellationToken ct)` returning `DocumentOutcome<PracticeDrillView>`: open transaction on `db`, lock with `db.PracticeDrills.FromSqlInterpolated($"SELECT * FROM practice_drills WHERE id = {id} FOR UPDATE").FirstOrDefaultAsync(ct)`; missing → rollback, 404 `PracticeDrillErrors.NotFound`; `evaluated` → rollback, `Ok(await ViewAsync(drill, ct))`; `ready` → rollback, `Failed(PracticeDrillErrors.NotAnswered)`; `answered` → load `RubricSnapshot.LoadAsync(db, drill.CareerProfileVersionId, ct)` and mapped skills for exact version/competency (`ProfileCompetencies` join `ProfileCompetencySkills` join `SkillCatalog`, ordered by `SkillKey`), create child scope via `await using var scope = scopes.CreateAsyncScope()`, resolve `IGenerativeAIProvider` from scope, call `GenerateStructuredAsync<EvaluationModel>` with Global Constraints request, catch `AiException` → rollback and `new DocumentOutcome<PracticeDrillView>.AiFailed(error)`, normalize (`EvaluationValidation.Normalize(model, rubric, drill.Id, drill.CompetencyKey, drill.JudgedLevel)`); null → rollback 502 `EvaluationErrors.AiOutputInvalid`; on success set `drill.Evaluation = JsonSerializer.Serialize(new PracticeDrillEvaluationView(view.Dimensions, view.Strengths, view.Weaknesses, view.ImprovedAnswer), JsonOptions)`, `ModelId = result.ModelId`, `PromptVersion = EvaluationPrompts.PromptVersion`, `EvaluatedAt = UpdatedAt = now`, `Status = PracticeDrillStatuses.Evaluated`, save/commit main context, return `Ok(await ViewAsync(drill, ct))`.
  - `AnswerAsync`: exact R4 order; step 2 and zero-row reloads use `.AsNoTracking()`; atomic SQL `UPDATE practice_drills SET answer = {text}, answer_id = {answerId}, answered_at = {now}, updated_at = {now}, status = 'answered' WHERE id = {id} AND status = 'ready' AND answer IS NULL AND answer_id IS NULL`; zero rows reload `AsNoTracking` (missing → 404; same answerId → `Ok(await ViewAsync(current, ct))`; else 409 `AlreadyAnswered`); winner calls `EvaluateLockedAsync(id, ct)` and returns its outcome. `EvaluateLockedAsync` calls `db.ChangeTracker.Clear()` after beginning the transaction and before its `FromSqlInterpolated(... FOR UPDATE)` query so EF identity resolution never returns a stale pre-UPDATE entity. `EvaluateAsync`: call `EvaluateLockedAsync(id, ct)` directly (it owns the state errors).
- `PracticeDrillEndpoints`: `drills.MapPost("/{id:guid}/answers", Answer).AddEndpointFilter<AntiforgerySetup.Filter>();` and `drills.MapPost("/{id:guid}/evaluate", Evaluate).AddEndpointFilter<AntiforgerySetup.Filter>();`; handlers unwrap `AnswerInput` and call service; `DocumentResults.ToHttp(..., view => Results.Ok(view))`.

- [ ] **Step 1: Add failing tests** to `PracticeDrillTests` (use a helper `EvalModel(params...)` returning `EvaluationModel` with one `technical_accuracy` dimension score 8 and evidence "New evidence.", strengths `["Clearer"]`, weaknesses `["Still vague"]`, improved answer "New improved answer.", directive null; set `ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel()`). Tests:
  - `Answers_persist_then_evaluate_and_show_original_only_when_evaluated`: create drill; GET before answer has `original == null` and `evaluation == null`; POST `/answers` body `{ answerId = answerId.ToString(), text = "  New answer.  " }` → 200, `status == "evaluated"`, `answer == "New answer."`, `answerId == answerId`, `answeredAt`/`evaluatedAt` non-null, `evaluation.dimensions[0].score == 8`, `evaluation.improvedAnswer == "New improved answer."`, `original.answer == "Old answer."`, `original.evaluation.dimensions[0].score == 5`; DB `PracticeDrills` row `Evaluation` contains `"New evidence."`, `ModelId == "test-economy"`, `PromptVersion == "answer-eval-3"`; AI call `OperationId` matches `$"practice-drill:{drillId}:eval:{answerId}:gen:"` prefix and `InterviewId == null`; DB `SkillAssessments` count 0; `AnswerEvaluations` still only the seeded source row; `Interviews` count 1.
  - `Replay_same_answer_id_returns_current_view_and_ignores_text`: after evaluation, POST `/answers` same `answerId` with `text = ""` and with changed text → both 200 same status/answer, `ai.CallCount` unchanged; POST same answerId before evaluation? not required.
  - `Different_answer_id_is_409_and_does_not_overwrite`: after evaluation, POST new answerId → 409 code `PRACTICE_DRILL_ALREADY_ANSWERED`, detail exact; persisted answer unchanged; after a failed evaluation (see below) new answerId also 409.
  - `Answer_validation_and_404_order`: POST invalid answerId `"not-a-guid"` → 400 body `errors.answerId` contains "Provide an answer id."; POST valid answerId to random drill with blank text → 404 `PRACTICE_DRILL_NOT_FOUND`; POST valid answerId blank text to real ready drill → 400 `errors.text` contains "Write between 1 and 20,000 characters."; 20,001-character text → 400 same; `ai.CallCount == 0`.
  - `Failed_ai_keeps_answer_answered_and_retry_records_new_ledger_row`: `using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage(), recordLedger: true);` set `ai.FailByOperation[FakeAiProvider.Operations.Eval] = new AiProviderUnavailableException();` POST answers → HTTP 503, GET drill status `"answered"`, `answer` saved, `evaluation == null`, `original == null`; `ai.CallCount == 1`; ledger rows for this operation prefix count 1 (the recorded usage row survived rollback). Clear `FailByOperation`; POST `/evaluate` → 200 status `"evaluated"`, `ai.CallCount == 2`; ledger rows for `practice-drill:{drillId}:eval:{answerId}:gen:%` count 2 with distinct `operation_id`s.
  - `Zero_usable_dimensions_is_502_and_leaves_answered`: set `RespondByOperation[Eval]` to `EvaluationModel([new EvaluationDimensionModel("bogus", null, 8m, true, "x")], [], [], "x", null)`; POST answers → 502 `code == "AI_OUTPUT_INVALID"` detail exact; GET status `"answered"`; `evaluation == null`; then set valid model and POST `/evaluate` → 200 evaluated.
  - `Evaluate_ready_is_409_and_evaluated_is_idempotent`: create drill, POST `/evaluate` → 409 `PRACTICE_DRILL_NOT_ANSWERED` exact detail, no AI; answer/evaluate normally, POST `/evaluate` again → 200 evaluated same `evaluation`, `ai.CallCount` unchanged.
  - `Concurrent_answers_with_different_ids_one_wins_one_409_one_ai_call`: create drill; issue two `ApiClient.SendAsync` POST `/answers` tasks concurrently with different GUIDs and different text (use same client); `await Task.WhenAll`; one response 200, one 409 code `PRACTICE_DRILL_ALREADY_ANSWERED`; `ai.CallCount == 1`; stored answer equals the 200 request text; post `/evaluate` 200 no new AI.
  - `Concurrent_evaluate_calls_run_one_ai_and_return_evaluated_view`: create drill; fail first answer evaluation (`FailByOperation`); clear fail; record `callsBefore = ai.CallCount`; set `ai.BeforeOperation = op => op == FakeAiProvider.Operations.Eval ? Task.Delay(150) : Task.CompletedTask;`; launch two POST `/evaluate` tasks concurrently; both return 200 with status `"evaluated"` and the same evaluation; `ai.CallCount - callsBefore == 1`; reset `BeforeOperation = null`.
  - `Deleting_source_interview_cascades_drills`: create drill; use HTTP DELETE `/api/v1/interviews/{interview.Id}` (as in `InterviewDeletionTests`, deletion requires closed ended interview; use `using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage())` and signed client; or call `DeletionService` through scope) → 204; DB `PracticeDrills` count 0; GET drill → 404 `PRACTICE_DRILL_NOT_FOUND`.
  - `Delete_all_removes_practice_drills`: create drill + evaluate; call `host.Services.CreateScope()` -> `DeletionService.DeleteAllAsync(Ct)` (with fake AI/storage); assert `PracticeDrills` count 0.
  - `Drills_are_absent_from_history_progress_and_reservations`: after evaluated drill, GET `/api/v1/progress/overview?careerProfileKey={interview.CareerProfileKey}` returns 200 with `completedReportCount == 0` (no reports in fixture) and GET `/api/v1/interviews` returns only the source Interview; DB `Interviews.Count() == 1`, no `ai_usage_ledger` row with `task_alias == "interview.reservation"`.
- [ ] **Step 2: Run tests to confirm failure:** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PracticeDrillTests"`. Expected: FAIL (endpoints/methods missing).
- [ ] **Step 3: Implement exact R4/R5/R6 behavior in `PracticeDrillService` and endpoints** per Global Constraints/Interfaces. Keep the AI provider call inside the child scope while the lock transaction stays on the service's main `AppDbContext`; rollback on every non-success branch; never write `skill_assessments`.
- [ ] **Step 4: Run tests to confirm pass:** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PracticeDrillTests"`. Expected: PASS.
- [ ] **Step 5: Commit:** `git add src tests && git commit -m "feat(practice-drills): evaluate answers, retry and isolate writes (R4-R6, R9)"`.

---

### Task 4: Report re-answer entry point

**Covers:** R7

**Files:**
- Create: `web/src/lib/practice/types.ts`
- Modify: `web/src/components/interviews/report-view.tsx`
- Modify: `web/src/components/interviews/report-view.test.tsx` (add `vi.mock("next/navigation", () => ({ useRouter: () => ({ push: pushMock }) }))` or equivalent mock; add tests)
- Check any other test rendering `ReportView` and add the same navigation mock only if required (search `grep "ReportView" web/src`).

**Interfaces:**
- `web/src/lib/practice/types.ts`: `PracticeDrillStatus = "ready" | "answered" | "evaluated"`; `PracticeDrillDimension` (matching `EvaluationDimension` JSON `{ key, displayName, score: number | null, assessed: boolean, evidence }`); `PracticeDrillEvaluation = { dimensions: PracticeDrillDimension[]; strengths: string[]; weaknesses: string[]; improvedAnswer: string }`; `PracticeDrillOriginal = { answer: string; evaluation: PracticeDrillEvaluation }`; `PracticeDrillView` matching R3 fields.
- `ReportView` render: in each expanded evaluation item, when `report?.status === "completed"`, add a `Button` (`variant="outline"`, `className="w-fit print:hidden"`, `disabled={drillBusyTurnId !== null}`, `aria-busy={drillBusyTurnId === evaluation.turnId}`) labelled `Re-answer this question` (or `Starting…` with spinner while that turn is busy) calling `startPracticeDrill(evaluation.turnId)`. Above the per-question card (or inside it) render `{drillError && <p role="alert" className="rounded-field border border-danger/30 bg-danger/5 px-3 py-2 text-sm text-danger">{drillError}</p>}`. Handler uses `useRouter().push`, `apiFetch<PracticeDrillView>(\`/api/v1/interviews/\${interview.id}/turns/\${turnId}/practice-drills\`, { method: "POST" })`, `userMessage(caught, "Couldn't start a practice drill. Try again.")`, resets busy in `finally`.

- [ ] **Step 1: Write failing tests** in `report-view.test.tsx`:
  - `re_answer_button_creates_a_drill_and_navigates`: `apiFetchMock.mockResolvedValueOnce({ id: "drill-1" })`; render report; click `screen.getByRole("button", { name: "Re-answer this question" })` (there may be multiple when >1 evaluation; use single evaluation helper); `await waitFor(() => expect(push).toHaveBeenCalledWith("/practice/drill-1"))`; expect `apiFetchMock` called with `"/api/v1/interviews/interview-1/turns/turn-1/practice-drills"`, `{ method: "POST" }`.
  - `re_answer_button_shows_error_when_create_fails`: `apiFetchMock.mockRejectedValueOnce(new Error("offline"))`; click; expect alert "Couldn't start a practice drill. Try again."; expect no navigation call; button re-enabled after failure.
  - `re_answer_button_is_print_hidden_and_only_completed_reports_show_it`: button class contains `print:hidden`; for `report({ status: "failed", evaluations: [evaluation()] })` query button is null; for completed it exists.
  - `re_answer_button_disables_while_creating`: unresolved promise; click; button disabled and `aria-busy="true"` with text `Starting…`; resolve and check navigation.
- [ ] **Step 2: Run failing tests:** from `web/`, `npx vitest run src/components/interviews/report-view.test.tsx`. Expected: FAIL (button/mock missing).
- [ ] **Step 3: Implement types and report button/handler/error.** Do not change existing report layout outside the new button/error; keep all existing tests passing.
- [ ] **Step 4: Run tests:** `npx vitest run src/components/interviews/report-view.test.tsx`. Expected: PASS.
- [ ] **Step 5: Commit:** `git add web/src && git commit -m "feat(web): add report re-answer drill button (R7)"`.

---

### Task 5: Practice Drill page and re-answer experience

**Covers:** R8

**Files:**
- Create: `web/src/app/(app)/practice/[id]/page.tsx`
- Create: `web/src/components/practice/practice-drill-room.tsx`
- Create: `web/src/components/practice/practice-drill-room.test.tsx`
- Create: `web/src/app/(app)/practice/practice-page.test.tsx`

**Interfaces:**
- `PracticeDrillPage({ params }: { params: Promise<{ id: string }> })` (server component): reads `headers()` for `x-pathname ?? \`/practice/${id}\``; `serverApiJson<PracticeDrillView>(\`/api/v1/practice-drills/${id}\`)`; catches `UnauthorizedError` → `redirect(\`/signin?returnUrl=${encodeURIComponent(path)}\`)`, `NotReadyError` → `<ConnectingShell />`, `ApiError` with `status === 404` → `notFound()`; renders `<PracticeDrillRoom initialDrill={drill} />`.
- `PracticeDrillRoom({ initialDrill }: { initialDrill: PracticeDrillView })` (`"use client"`): state `drill`, `draft`, `answerId` (initial `crypto.randomUUID()`), `busy: "answer" | "evaluate" | "again" | null`, `error: string | null`, `gone: boolean`. Helper `isNotFound(caught)` checks `caught instanceof ApiError && caught.status === 404`. Helpers `levelLabel`, `formatScore(score, assessed)`, `deltaLabel(original, next)` per Global Constraints. Actions use `apiFetch<PracticeDrillView>` with `{ method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(...) }` for answers; GET refresh after submit error; router.replace for Try again. Handles states ready/answered/evaluated, busy/disabled, error alerts, gone state with `Link href="/interviews"` labelled "Interview History"; computed comparison union by key with new-side ordering then original-only keys.

- [ ] **Step 1: Write failing component tests** in `practice-drill-room.test.tsx` with `// @vitest-environment jsdom` at the top (mock `next/navigation` `useRouter` `{ replace, push, refresh }`; mock `@/lib/api/client` `apiFetch`; existing tests render Link components without a mock; stub `crypto.randomUUID` with `vi.stubGlobal`/spy to return `"00000000-0000-4000-8000-000000000001"`):
  - `ready_state_shows_question_and_hides_original_answer_and_improved_answer`: ready drill with `original`/`evaluation` null; assert heading "Practice drill", context title/profile/competency and "Target: AI-assessed"/"Judged at: Mid-level" for `targetLevel: "ai_assessed"`, question visible, `Your submitted answer` absent, original/improved answer strings absent; textarea/button "Send answer" present.
  - `submit_posts_answer_with_generated_id_then_shows_before_after`: `apiFetchMock.mockResolvedValueOnce(evaluatedDrill)`; type answer, click Send answer; expect POST `/api/v1/practice-drills/drill-1/answers` with JSON body `{ answerId: "00000000-0000-4000-8000-000000000001", text: "New answer." }`; assert "Before and after" visible, original/new scores and delta `+3` (original 5, new 8), "Not comparable"/"Not assessed" for an unassessed or missing dimension, original/new answers, "What worked", "What to improve", "Stronger answer", back link `href="/interviews/interview-1#report-questions"`.
  - `submit_failure_refreshes_to_retry_state_when_answer_saved`: first `apiFetch` rejects `new ApiError(503, "The AI provider is temporarily unavailable. Try again.", "AI_PROVIDER_TEMPORARILY_UNAVAILABLE")`, second GET resolves `answeredDrill`; click submit; expect alert with API message or fallback "Couldn't submit your answer. Try again.", "Retry evaluation" button visible and answer preserved; click Retry evaluation; mock POST `/evaluate` resolves evaluated; assert evaluated view.
  - `failed_retry_shows_alert_and_re_enables_action`: answered state; POST `/evaluate` rejects `new Error("boom")`; assert alert "Couldn't evaluate your answer. Retry evaluation. Try again."; button enabled again.
  - `refresh_failure_keeps_draft_and_same_answer_id`: submit rejects `new Error("network")`; refresh GET rejects `new Error("refresh failed")`; assert alert "Couldn't refresh this practice drill. Your draft is kept. Try again."; textarea retains draft; resubmit sends same answerId.
  - `refresh_shows_ready_drill_restores_form_with_draft_and_same_answer_id`: submit rejects `new Error("network")`; refresh GET resolves the still-`ready` drill; assert the form returns with the typed draft and clicking Send answer again posts the same `answerId`.
  - `refresh_404_replaces_form_with_error_and_history_link`: submit rejects, refresh rejects `new ApiError(404, "Practice drill not found.", "PRACTICE_DRILL_NOT_FOUND")`; assert alert error, link "Interview History" `href="/interviews"`, and "Send answer" button absent.
  - `busy_actions_disable_and_block_duplicate_clicks`: use an unresolved promise for submit, Retry evaluation, and Try again in turn; for each assert the button has `disabled` and `aria-busy="true"` while pending and a second click produces no extra `apiFetch` call.
  - `try_again_creates_new_drill_and_replaces_route`: evaluated state; POST create button returns `{ ...evaluatedDrill, id: "drill-2" }`; click "Try again"; expect POST `/api/v1/interviews/interview-1/turns/turn-1/practice-drills` and `replace("/practice/drill-2")`; failure shows fallback "Couldn't start another practice drill. Try again.".
  - `action_404s_show_history_link`: evaluated state; `/evaluate` returning `new ApiError(404, "Practice drill not found.", "PRACTICE_DRILL_NOT_FOUND")` in the answered state and `Try again` returning the same 404 each show the inline alert and link "Interview History" `href="/interviews"` and hide that action button.
- [ ] **Step 2: Write failing page tests** in `practice-page.test.tsx` with `// @vitest-environment jsdom` at the top, mirroring `progress-page.test.tsx`: mock `next/headers`, `next/navigation` (`redirect`, `notFound` throwing markers, `useRouter: () => ({ replace: vi.fn(), push: vi.fn(), refresh: vi.fn() })`), `@/lib/api/server-fetch`; tests: `page_renders_drill_from_get` (serverApiJson receives `/api/v1/practice-drills/drill-1`, question rendered), `page_redirects_unauthenticated` (UnauthorizedError → marker `/signin?returnUrl=%2Fpractice%2Fdrill-1`), `page_shows_connecting_shell_when_not_ready`, `page_not_found_on_404_api_error`.
- [ ] **Step 3: Run failing tests:** `npx vitest run src/components/practice/practice-drill-room.test.tsx "src/app/(app)/practice/practice-page.test.tsx"`. Expected: FAIL.
- [ ] **Step 4: Implement page and client component with existing cards/buttons/answer form/tokens; include accessible headings, labels, alerts, disabled/aria-busy states.** Ensure `router.replace` navigation and error/gone states exactly match tests.
- [ ] **Step 5: Run tests + typecheck/lint:** `npx vitest run src/components/practice/practice-drill-room.test.tsx "src/app/(app)/practice/practice-page.test.tsx"`, `npx tsc --noEmit`, `npm run lint`. Expected: PASS.
- [ ] **Step 6: Commit:** `git add web/src && git commit -m "feat(web): add practice drill page and before-after view (R8)"`.

---

### Task 6: Documentation updates

**Covers:** R10

**Files:**
- Modify: `docs/API_SPEC.md` (add Practice Drills section after the interview/evaluation routes: four endpoints — `POST /api/v1/interviews/{id}/turns/{turnId}/practice-drills`, `GET /api/v1/practice-drills/{id}`, `POST /api/v1/practice-drills/{id}/answers`, `POST /api/v1/practice-drills/{id}/evaluate` — `AnswerInput` body, response view shape, error table, replay/retry/concurrency semantics, note that drills are isolated from history/progress/reservations and `OperationId` includes per-call suffix)
- Modify: `docs/DATABASE_SCHEMA.md` (add `practice_drills` table, columns, checks, indexes, FKs/cascades)
- Modify: `docs/database/schema.sql` (add `practice_drills` DDL and indexes matching migration)
- Modify: `docs/DECISION_LOG.md` (append row D-069: Practice Drills are a separate entity from Interviews, isolated from comparable trends/Proficiency, evaluated with the current Evaluation prompt version and per-call usage ledger; practice answer stored before AI, lock transaction with child-scope usage)
- Verify `GLOSSARY.md` contains the single `Practice Drill` entry (no duplicate; R10).
- Optionally update `docs/ROADMAP.md` Later list only if it contradicts the shipped feature (do not add scope).

- [ ] **Step 1: Update docs with exact endpoint/schema/decision facts from the approved spec.** Keep tables/lists sorted and follow existing doc style.
- [ ] **Step 2: Verify docs:** `Select-String -Path docs/API_SPEC.md,docs/DATABASE_SCHEMA.md,docs/database/schema.sql,docs/DECISION_LOG.md,GLOSSARY.md -Pattern 'practice-drills|practice_drills|Practice Drill|D-069'` must show each expected entry and `GLOSSARY.md` must have exactly one `**Practice Drill**:` heading.
- [ ] **Step 3: Commit:** `git add docs GLOSSARY.md && git commit -m "docs(practice-drills): document API, schema and decision (R10)"`.

---

## Execution Finish

After all tasks, run the full gates: `dotnet test`, `npm test` from `web/`, `npx tsc --noEmit`, `npm run lint`, `npm run build`. Then dispatch a separate code-review subagent with `BASE_SHA` = the commit after `spec(practice-drills): approved` and the spec path as requirements; fix Critical/Important findings test-first. Before finishing, reconcile any Rulings in the spec per the Finish line above, then run the feature-level evaluator.
