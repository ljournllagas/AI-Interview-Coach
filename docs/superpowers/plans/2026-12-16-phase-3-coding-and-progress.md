# Phase 3 — Coding Exercises, Skill Progress and Learning Recommendations Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: use subagent-driven execution task by task. In a new session, invoke `/planning` first. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Deliver Phase 3: C# coding exercises with Monaco and static code review, text-only Python discussion for AI Engineer, profile-scoped skill assessments/proficiency/history/confidence, conservative Progress & Insights, and completed-capable learning recommendations from report gaps.

**Architecture:** Extend the existing plan/evaluation/report pipeline with an optional `codeWriting` question type (dotnet v2 profile), prompt guidance and static-review instructions, per-skill evaluation output persisted in new `skill_assessments` and `learning_recommendations` tables, read/write progress APIs scoped to the profile id, and web UI that consumes those APIs plus a browser-only Monaco C# form.

**Tech Stack:** .NET 10 Minimal APIs, EF Core 10 + Npgsql, xUnit v3 + Testcontainers, Next.js 16 + React + TypeScript, Vitest + React Testing Library, `@monaco-editor/react` + `monaco-editor`.

**Spec:** `docs/superpowers/specs/2026-12-16-phase-3-coding-and-progress-design.md`

**Branch:** main

## Global Constraints

- Profile content invalidation: never edit `content/career-profiles/*/v1.json`; add `.NET Backend Engineer` v2 only. The publisher must still publish v2 after v1 and leave AI Engineer at v1.
- Question types: existing four (`concept`, `scenarioDesign`, `diagnoseDebug`, `codeReading`) stay required and sum to 1; `codeWriting` is optional and allowed only with C# static-review capability; shares sum to 1 when present.
- Voice planning: when `channel = voice`, filter `codeWriting` out of the starting-level question mix and renormalize the remaining four shares by dividing each by `1 - codeWritingShare` (validator requires `codeWriting < 1`); voice plans/Turns never get coding exercises. Text plans keep the full v2 mix. `InterviewPlanner.PromptVersion = "interview-turn-4"`, `EvaluationPrompts.PromptVersion = "answer-eval-3"`, `ReportPrompts.PromptVersion = "report-3"`. Voice prompt stays `voice-live-2`.
- No execution claims anywhere: code is statically reviewed only (for `codeWriting`/`codeReading`/`diagnoseDebug` turns or when the question/answer contains code, including a `live_voice` turn with code; never all voice answers unconditionally); never claim compilation, execution or passing tests; no Python editor/execution in UI or prompt. Python text-snippet guidance is allowed only when the interview's exact profile version lacks C# static-review capability.
- Skill assessment rows: AI rows come only from evaluations in the interview's exact profile version mapping; re-evaluation replaces that Turn's AI rows; manual rows are append-only with required explanation and never count as AI evidence; Learning Mode and low confidence never change proficiency.
- Progress API: all responses are profile-scoped by `career_profile_id`/`career_profile_key`; no shared-skill score/proficiency copying; comparable trend requires same profile, target level, rubric version and `mode = interview`, excluding `ai_assessed`; no trend or delta without two comparable reports.
- Recommendation dedupe key: `ToLowerInvariant(trim(competencyKey)) + "\n" + ToLowerInvariant(trim(skillKey ?? "")) + "\n" + ToLowerInvariant(collapseWhitespace(trim(title)))` encoded UTF-8 SHA-256 lowercase hex (64 chars); one row per `(career_profile_id, dedupe_key)` regardless of status; recurrence increments only when inserting a new `(recommendation_id, interview_id)` row into `learning_recommendation_sources`; completed recommendations reactivate when the gap recurs; never catch unique violations inside a transaction (use `ON CONFLICT DO UPDATE` / `DO NOTHING`).
- API rules: all routes authorized; persona-changing routes keep `/api/v1`; every mutation uses `AntiforgerySetup.Filter`; validation messages exactly as in the spec; error codes `SKILL_NOT_FOUND`, `LEARNING_RECOMMENDATION_NOT_FOUND`; unknown profiles use `CAREER_PROFILE_NOT_FOUND`.
- Do not touch the pre-existing uncommitted branding files (`web/src/app/favicon.ico`, `web/brand/`, icons/manifest). Do not include them in any commit.
- Every code change ships with its test in the same commit; commit each task separately before starting the next. No AI attribution or workflow-reference comments in code.

## Review Focus

1. `content/career-profiles/dotnet-backend-engineer/v2.json` validates and publishes after v1; `codeWriting` rejected on profiles without C# static-review capability.
2. `CodingExerciseTemplates` guidance appears in `InterviewPrompts.UserContent` only for allowed question types and never advertises Python editor/execution.
3. `EvaluationPrompts` static review instructions and `answer-eval-3`; skill assessments accepted only for mapped skills and replaced on re-evaluation.
4. `SkillAssessment` table constraints, EF configuration, migration and deletion rules match spec.
5. `/progress/overview` comparable cohort/delta/dimensions/gaps and `/progress/skills` proficiency threshold/median/manual rules match spec exactly.
6. Report recommendations normalize safely, materialize idempotently on completed reports, increment recurrence per distinct source interview, and GET/POST endpoints match contracts.
7. Monaco code form renders only for `codeWriting`, preserves draft/save/submit semantics, discloses static review, and AI Engineer never sees Monaco.
8. Progress page uses progress APIs, preserves profile isolation, displays conservative trend labels, skill confidence/history/manual form and recommendation complete action.

---

### Task 1: Backend domain, migration, content, prompts and report/evaluation integration

**Covers:** R1–R5, R8 backend normalization/materialization, R12 backend tests.

**Files:**
- Create: `content/career-profiles/dotnet-backend-engineer/v2.json`
- Modify: `src/InterviewCoach.Infrastructure/CareerProfiles/career-profile-version.schema.json`
- Modify: `src/InterviewCoach.Infrastructure/CareerProfiles/CareerProfileValidator.cs`
- Create: `src/InterviewCoach.Infrastructure/Interviews/CodingExerciseTemplates.cs`
- Modify: `src/InterviewCoach.Application/Interviews/InterviewPlanner.cs` (voice plan filters and renormalizes away `codeWriting`; prompt version)
- Modify: `src/InterviewCoach.Application/Interviews/PlanInput.cs` (add required `channel`)
- Modify: `src/InterviewCoach.Infrastructure/Interviews/InterviewProfileSnapshot.cs` (`BuildPlan` takes and forwards the channel)
- Modify: `src/InterviewCoach.Infrastructure/Interviews/InterviewService.cs` (pass `input.Channel` into `BuildPlan`)
- Modify: `src/InterviewCoach.Infrastructure/Interviews/InterviewPrompts.cs` (add `HasCSharpStaticReview` to `TurnPromptInput`; guidance from `CodingExerciseTemplates`)
- Modify: `src/InterviewCoach.Infrastructure/Interviews/InterviewTurnService.cs` (load exact profile version C# static-review capability for prompt input)
- Modify: `src/InterviewCoach.Application/Interviews/EvaluationContracts.cs`
- Modify: `src/InterviewCoach.Infrastructure/Interviews/EvaluationPrompts.cs`
- Modify: `src/InterviewCoach.Infrastructure/Interviews/EvaluationValidation.cs`
- Modify: `src/InterviewCoach.Infrastructure/Interviews/Evaluation.schema.json`
- Modify: `src/InterviewCoach.Infrastructure/Interviews/AnswerEvaluationService.cs`
- Modify: `src/InterviewCoach.Application/Interviews/ReportContracts.cs`
- Modify: `src/InterviewCoach.Infrastructure/Interviews/ReportPrompts.cs`
- Modify: `src/InterviewCoach.Infrastructure/Interviews/ReportValidation.cs`
- Modify: `src/InterviewCoach.Infrastructure/Interviews/Report.schema.json`
- Modify: `src/InterviewCoach.Infrastructure/Interviews/ReportService.cs`
- Modify: `src/InterviewCoach.Infrastructure/Deletion/DeletionService.cs` (`DeleteAllAsync` removes skill assessments/recommendation sources/recommendations)
- Create: `src/InterviewCoach.Domain/Progress/SkillAssessment.cs`
- Create: `src/InterviewCoach.Domain/Progress/LearningRecommendation.cs`
- Create: `src/InterviewCoach.Domain/Progress/LearningRecommendationSource.cs`
- Modify: `src/InterviewCoach.Infrastructure/Persistence/AppDbContext.cs`
- Create: `src/InterviewCoach.Infrastructure/Persistence/Configurations/SkillAssessmentConfiguration.cs`
- Create: `src/InterviewCoach.Infrastructure/Persistence/Configurations/LearningRecommendationConfiguration.cs`
- Create: `src/InterviewCoach.Infrastructure/Persistence/Configurations/LearningRecommendationSourceConfiguration.cs`
- Create migration: `src/InterviewCoach.Infrastructure/Persistence/Migrations/<timestamp>_Phase3Progress.cs` + `.Designer.cs` (generated with `dotnet ef migrations add Phase3Progress -p src/InterviewCoach.Infrastructure -s src/InterviewCoach.Api`), update `AppDbContextModelSnapshot.cs`
- Create service: `src/InterviewCoach.Infrastructure/Progress/LearningRecommendationWriter.cs` with `Task RecordAsync(Interview interview, IReadOnlyList<ReportRecommendationView> recommendations, DateTimeOffset now, CancellationToken ct)` using the caller's `AppDbContext` transaction. Per recommendation: `INSERT INTO learning_recommendations (id, career_profile_id, competency_key, skill_id, dedupe_key, title, activity, rationale, recurrence_count, status, source_interview_id, last_source_interview_id, created_at, updated_at, completed_at) VALUES (..., 1, 'active', interview.Id, interview.Id, now, now, NULL) ON CONFLICT (career_profile_id, dedupe_key) DO UPDATE SET id = learning_recommendations.id RETURNING id, (xmax = 0) AS inserted` (the no-op assignment keeps content/timestamps untouched on conflict); if inserted, insert source row `(id, interview.Id, created_at = now)` with `ON CONFLICT DO NOTHING` and stop; if conflict, insert source row `(id, interview.Id, created_at = now)` with `ON CONFLICT DO NOTHING`; if 0 rows inserted return with no changes at all; if 1 row inserted execute `UPDATE learning_recommendations SET title = ..., activity = ..., rationale = ..., skill_id = ..., updated_at = now, last_source_interview_id = interview.Id, recurrence_count = recurrence_count + 1, status = 'active', completed_at = NULL WHERE id = id` (preserving `source_interview_id` and leaving active rows active/null). Same-interview retries (including A→B→A) are complete no-ops.
- Tests: `tests/InterviewCoach.UnitTests/CareerProfiles/SeedContentTests.cs`, `CareerProfileContentLoaderTests.cs`, `CareerProfileValidatorTests.cs`, `tests/InterviewCoach.UnitTests/Interviews/InterviewPromptsTests.cs`, `InterviewPlannerTests.cs`, `EvaluationPromptsTests.cs`, `EvaluationValidationTests.cs`, `ReportPromptsTests.cs`, `ReportValidationTests.cs`, `tests/InterviewCoach.IntegrationTests/CareerProfiles/PublisherTests.cs`, `PublishCommandTests.cs`, `tests/InterviewCoach.IntegrationTests/Endpoints/CareerProfileTests.cs` (choose latest file per profile, expect three files/current versions), `tests/InterviewCoach.IntegrationTests/Interviews/EvaluationTests.cs` (prompt version and persisted skill-assessment replacement/re-eval/concurrent only), `ReportTests.cs` (prompt version and persisted report/recommendation rows only), `InterviewVoiceCreateTests.cs`, `InterviewCreateTests.cs`, `HistoryTests.cs`, `tests/InterviewCoach.IntegrationTests/Deletion/AllDataDeletionTests.cs` (seed manual assessment + recommendation and assert all deleted while profiles/skills remain), create `tests/InterviewCoach.IntegrationTests/Persistence/ProgressMigrationTests.cs` modeled on `EvaluationReportMigrationTests.cs` covering `skill_assessments`, `learning_recommendations`, `learning_recommendation_sources`, checks, unique/index constraints and FK delete rules, `tests/InterviewCoach.IntegrationTests/Infrastructure/FakeAiProvider.cs`

**Steps:**
- [x] Add `codeWriting` optional schema/validator support (require `codeWriting < 1` when present, only with C# static-review capability) and create dotnet v2 JSON exactly per spec; add `channel` to `PlanInput`, thread it through `InterviewProfileSnapshot.BuildPlan`/`InterviewService.CreateAsync` and filter `codeWriting` out + renormalize remaining shares by dividing by `1 - codeWritingShare` in `InterviewPlanner.Build` for voice; add an integration assertion that a voice .NET interview's stored plan omits `codeWriting` with shares summing to 1 while a text .NET interview's plan includes it; update seed content tests (3 files, latest dotnet v2, choose latest version per profile), `CareerProfileContentLoaderTests` (3 files), `PublisherTests`/`PublishCommandTests` (three published versions, dotnet current version 2, profile competency count 54), and `Endpoints/CareerProfileTests` (select latest file per profile and expect current versions 2 and 1).
- [x] Add `CodingExerciseTemplates` and include both coding guidance branches in `InterviewPrompts.UserContent` using `HasCSharpStaticReview` loaded from the interview's exact profile version (Python branch only when false and mix includes codeReading/diagnoseDebug; C# branch only when mix includes codeWriting); bump `InterviewPlanner.PromptVersion` to `interview-turn-4` and update pinned literal tests including dotnet v1 historical prompt has no Python guidance and AI Engineer has it.
- [x] Extend evaluation prompt/schema/model with mapped skills, per-skill assessments and static review instructions (static review applies for codeWriting/codeReading/diagnoseDebug or when question/answer contains a code block/snippet, including a live_voice turn with code; never all voice Turns unconditionally); bump `answer-eval-3`; normalize skill assessments and persist/replace `skill_assessments` for the Turn with mapped-skill validation in `AnswerEvaluationService`. Replace the Turn's AI rows inside a DB transaction: delete existing `source = 'ai'` rows for the Turn with `ExecuteDeleteAsync`, then upsert the Evaluation and insert the accepted rows and commit together. In the existing unique-violation (concurrent evaluation) path, roll back, reload the winning evaluation row, start a fresh transaction, delete that Turn's AI rows and insert this run's accepted rows before committing; cover re-evaluation and concurrent evaluation tests.
- [x] Extend report prompt/schema/model with recommendations and static-review caveat specifically for `codeWriting`/`codeReading`/`diagnoseDebug` or when question/answer contains code (including live_voice with code) (add `ReportPromptsTests` coverage for those conditions and mapped skill keys passed to the prompt); bump `report-3`; load the exact profile version's competency→skill mapping in `ReportService` and pass it to BOTH `ReportPrompts.UserContent` (so the model can tag mapped skills) and `ReportValidation.Normalize`; normalize recommendations with competency/skill mapping and store in `ReportDocument`. Change `FinishAsync` so when status is `completed` the conditional `UPDATE` and `LearningRecommendationWriter.RecordAsync(...)` run in one transaction; materialize only when the `UPDATE` affected exactly 1 row (otherwise write nothing). If recommendation materialization throws, roll back the report update, then use the existing failure path to mark the report `failed` so it stays retryable; use the writer's `ON CONFLICT` upsert and `learning_recommendation_sources` insert (never catch a unique violation inside an aborted transaction) exactly as specified above: insert recurrence 1 with source/last_source/created/updated/status/completed_at set and source row `created_at = now`; conflict branch is a no-op when the source row already exists (no content, status, completed_at, recurrence, last_source or updated_at changes); only a newly inserted source row updates title/activity/rationale/skill/updated_at/last_source, increments recurrence by 1, and reactivates completed rows to status active with `completed_at = NULL`. Failed reports write none; tests cover first write, retry no-op, A→B→A no-op and completed→new-source reactivation.
- [x] Add domain entities, EF configurations, migration, indexes/checks; update `DeleteAllAsync` to delete skill assessments (including manual rows), recommendation sources and recommendations; verify interview delete cascades AI assessments/sources and preserves manual rows/recommendations with null source ids; add `ProgressMigrationTests` per spec R12.
- [x] Run `dotnet test tests/InterviewCoach.UnitTests/InterviewCoach.UnitTests.csproj` and the affected integration tests; fix until green.
- [x] Commit task changes only (no branding files) with imperative message ≤72 chars, e.g. `feat(progress): add coding exercises and skill assessments`.

### Task 2: Progress and learning-recommendation API

**Covers:** R6–R8 APIs, R11 endpoint behavior, R12 integration tests.

**Files:**
- Create: `src/InterviewCoach.Application/Progress/ProgressContracts.cs`
- Create: `src/InterviewCoach.Infrastructure/Progress/ProgressService.cs` (overview, skills, manual level) and `LearningRecommendationService.cs` (read/complete)
- Create: `src/InterviewCoach.Api/Endpoints/ProgressEndpoints.cs` mapping `/api/v1/progress/...` and `/api/v1/learning-recommendations...`
- Modify: `src/InterviewCoach.Api/Program.cs` to register services and map endpoints
- Modify: `src/InterviewCoach.Infrastructure/DependencyInjection.cs` if needed
- Modify: `src/InterviewCoach.Application/Interviews/ComparableRules.cs` and `src/InterviewCoach.Infrastructure/Interviews/ReportService.cs` (`ComparableAsync`) to apply the same "latest attempt report must be completed with numeric overall" rule as progress overview; update `tests/InterviewCoach.UnitTests/Interviews/ComparableRulesTests.cs` and `tests/InterviewCoach.IntegrationTests/Interviews/ComparableTests.cs` (add older-completed/newer-failed exclusion)
- Modify tests bases: `tests/InterviewCoach.IntegrationTests/Interviews/InterviewTestBase.cs` and `tests/InterviewCoach.IntegrationTests/Deletion/DeletionTestBase.cs` add `DELETE FROM learning_recommendation_sources; DELETE FROM skill_assessments; DELETE FROM learning_recommendations;` cleanup after interview/turn cleanup
- Tests: new `tests/InterviewCoach.IntegrationTests/Progress/ProgressEndpointTests.cs` (API endpoints, auth, antiforgery, validation, profile isolation, blank/unknown/planned/retired profile 404, comparability including latest-attempt rule with older completed + newer failed excluded, skill threshold/median/manual/history, recommendations, deletion/reset, no hidden prompt/rubric/raw model output/directive-note leakage, profile-version change behaviour) and unit tests for pure proficiency/comparability helpers in `tests/InterviewCoach.UnitTests/Progress/...` (add pure helpers in Application/Infrastructure as needed). Task 2 owns these new files, ComparableRules updates and test-base cleanup; Task 1 owns existing evaluation/report/seed test edits.

**Steps:**
- [x] Define DTO contracts exactly per spec §R6–R8 (camelCase JSON via defaults) and error mappings (`SKILL_NOT_FOUND`, `LEARNING_RECOMMENDATION_NOT_FOUND`, validation messages). Every route is under `/api/v1`; all GET routes, the manual PUT (body `careerProfileKey`) and the complete POST (`?careerProfileKey=`) require a non-blank `careerProfileKey`; complete validates profile first then recommendation scoped to that profile.
- [x] Implement `GET /api/v1/progress/overview` with the shared latest-attempt-report rule (latest report attempt must be completed with numeric overall; older completed + newer failed/pending excludes), profile-scoped cohort selection, latest/previous/delta, dimensions, recurring gaps, recent reports, completedReportCount, deterministic ordering and case-insensitive whitespace-collapsed gap grouping per spec.
- [x] Implement `GET /api/v1/progress/skills` with current published profile version mappings, current proficiency rules (manual wins with assessed_at/created_at/id ordering; median of latest 3 qualifying from >=2 interviews; null until threshold), confidence/evidence counts/last assessed/history (max 20, newest first with tie-breaks).
- [x] Implement `PUT /api/v1/progress/skills/{skillId}/manual-level` with antiforgery, validation order/field names, profile-scoped skill check, manual row insert with `assessed_at = created_at = now`, 200 single `SkillProgressView` body.
- [x] Implement `GET /api/v1/learning-recommendations` active list ordering and `POST /api/v1/learning-recommendations/{id}/complete?careerProfileKey=...` idempotent completion/404 scoped to profile, antiforgery.
- [x] Add integration tests for auth, antiforgery, missing/blank/unknown/planned/retired profile 404, shared-skill profile isolation, comparability exclusions (learning, ai_assessed, different target/rubric, latest attempt not completed), delta absence, assessment replacement on re-eval, proficiency threshold/median/low confidence/manual override/history, recommendation generation/idempotency/A→B→A/recurrence/complete/scoped profile, no hidden prompt/rubric/raw model/directive leakage in any progress response, profile-version publish changing catalogue mapping (removed skills hidden but stored; stored profile/competency/skill ids preserved), historical interviews/reports without skill_assessments are not backfilled and stay null/Not yet assessed until new evaluations exist, and deletion cascade/reset. Use existing `ApiFactory`/`FakeAiProvider`; update both test bases for cleanup.
- [x] Run all .NET unit and integration tests; fix until green.
- [x] Commit task changes only with imperative message, e.g. `feat(progress): add profile-scoped progress and recommendations API`.

### Task 3: Web Monaco coding workspace and Progress & Insights UI

**Covers:** R9–R10, R12 web tests.

**Files:**
- Modify: `web/package.json`, `web/package-lock.json` (install latest stable `@monaco-editor/react` and required Monaco dependency using `npm install` from `web/`; no hand-edited versions)
- Create: `web/src/components/interviews/code-editor.tsx` (browser-only Monaco wrapper, C# syntax, theme handling, accessible label, static-review note optionally separate)
- Create: `web/src/components/interviews/code-answer-form.tsx`
- Modify: `web/src/components/interviews/interview-room.tsx` (switch on `newest.questionType === "codeWriting"`, keep AnswerForm otherwise)
- Create: `web/src/components/interviews/code-answer-form.test.tsx`, update `interview-room.test.tsx`
- Create: `web/src/components/progress/skill-catalogue.tsx` + test, `web/src/components/progress/learning-recommendations.tsx` + test (client components for interactive mutations) or equivalent names
- Modify: `web/src/app/(app)/progress/page.tsx` and rewrite `web/src/app/(app)/progress/progress-page.test.tsx`
- Modify: `web/src/lib/interviews/types.ts` (progress contracts) or create `web/src/lib/progress/types.ts`
- Any small shared UI helpers only if needed; reuse existing tokens/components.

**Steps:**
- [x] Install Monaco packages in `web`; add `code-editor.tsx` (client-only dynamic import, never server-bundled) and presentational `code-answer-form.tsx` with the same controlled props as `AnswerForm` (`value`, `onChange`, `busy`, `locked`, `savedAt`, `onSubmit`) and static-review notice; reject edits over the 20,000-character cap (keep previous value, visible count, submit disabled over limit) because Monaco has no `maxLength`; `InterviewRoom` keeps the existing draft autosave/send/retry state and swaps `AnswerForm` for `CodeAnswerForm` only when `newest.questionType === "codeWriting"`; mock Monaco in tests and cover switching/non-code path, cap rejection and static-review notice.
- [x] Rewrite `ProgressPage` to fetch `/career-profiles`, `/progress/overview`, `/progress/skills`, `/learning-recommendations` for the selected profile (invalid/unknown `?profile=` falls back to first); render latest score whenever non-null, previous/delta only when delta non-null with comparable caveat (zero/one/two comparable reports), dimension breakdown, recurring gaps evidence links, recent reports comparable labels, collapsed skill catalogue with "Not yet assessed" for null proficiency, source, confidence, evidenceCount and qualifyingCount, last assessed date, history disclosure (date/source/proficiency/confidence/evidence-or-explanation/interview link), manual form, active recommendations with competency/skill tag, activity, rationale, recurrence count and complete action (passes `careerProfileKey`), and deterministic empty/error/auth/NotReady handling; tests assert these fields.
- [x] Build client `SkillCatalogue` (display proficiency/source/confidence/evidence and qualifying counts/last assessed/history details and manual PUT with validation/error display + refresh; "Not yet assessed" for null proficiency) and `LearningRecommendations` (list with competency/skill tag, activity, rationale, recurrenceCount + complete POST with `careerProfileKey` + refresh).
- [x] Update/add Vitest + RTL tests, run `npm --prefix web run test`, `npx --prefix web tsc --noEmit`, `npm --prefix web run lint`, and `npm --prefix web run build` (build may need env; report if environment blocks); fix until green.
- [x] Commit task changes only (ensure branding files not staged; include package lock changes) with imperative message, e.g. `feat(progress): add coding workspace and progress insights UI`.

### Task 4: Documentation, roadmap and final verification

**Covers:** R12 docs, roadmap/checklist completion.

**Files:**
- Modify: `docs/API_SPEC.md` (progress/recommendations contracts including complete `?careerProfileKey=`, `codeWriting`, error codes, prompt versions, comparable "latest attempt completed" rule)
- Modify: `docs/DATABASE_SCHEMA.md` (schema version 1.4, `skill_assessments`, `learning_recommendations`, `learning_recommendation_sources` with composite PK/cascade FKs, relationships/indexes)
- Modify: `docs/database/schema.sql` (new tables/indexes)
- Modify: `docs/AI_INTEGRATION.md` (prompt versions, skill assessments, recommendations, static code review)
- Modify: `docs/AI_INTERVIEWER_GUIDELINES.md` (static coding review/no execution, skill assessments)
- Modify: `docs/DECISION_LOG.md` (add D-065–D-067 per spec decisions and narrow D-042's Monaco-in-voice note)
- Modify: `docs/PRODUCT_SPEC.md` (confidence stored as low/medium/high label rather than numeric; note discovered-skill merge/hide deferred beyond Phase 3)
- Modify: `docs/ROADMAP.md` and `docs/IMPLEMENTATION_CHECKLIST.md` (mark Phase 3 items done)
- Modify: `docs/superpowers/plans/2026-12-16-phase-3-coding-and-progress.md` checkboxes as tasks complete (optional but preferred)

**Steps:**
- [ ] Sync docs to implemented contracts and prompt versions; ensure no stale `interview-turn-3`/`answer-eval-2`/`report-2` claims where Phase 3 applies, keeping historical Phase 2 docs accurate.
- [ ] Mark Phase 3 roadmap/checklist items done only after code and tests pass.
- [ ] Run full verification: `dotnet build`, `dotnet test tests/InterviewCoach.UnitTests/InterviewCoach.UnitTests.csproj`, `dotnet test tests/InterviewCoach.IntegrationTests/InterviewCoach.IntegrationTests.csproj`, web test/tsc/lint/build; report any environment-limited check explicitly.
- [ ] Commit docs with imperative message, e.g. `docs(progress): document Phase 3 coding and progress`.

### Task 5: Cold code review and fixes

**Covers:** required independent code review after implementation.

**Steps:**
- [ ] Dispatch a separate read-only reviewer subagent on the full Phase 3 diff against the spec and plan; require findings with file/line and severity, including spec mismatches, security/profile isolation, prompt-injection, data-loss, migration and test gaps.
- [ ] Fix every blocker and should-fix finding in focused fix commits (with tests); re-run verification; re-review until clean.
- [ ] Report final status with commit hashes and test output.
