# Persisted Competency Learning Plan and Mastery Loop Implementation Plan

**Aligned-to:** _pending_

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to execute task by task. In a new session invoke /planning first.

**Goal:** Persist per-profile learning plan items, compute deterministic competency mastery from interview/drill/Coding Lab evidence with spaced review, expose learning-plan API endpoints, and surface save/mastery/next-action UI on Progress and the Learning Map.

**Architecture:** New `learning_plan_items` table + EF migration and domain/config; pure `LearningPlanRules` in Application; Infrastructure `LearningPlanService` performs queries/JSON parsing/matcher attribution and uses `ProgressService` for skill ranks; endpoints under `/api/v1/learning-plan`; web client components on Progress and Career Profile Explorer.

**Tech Stack:** .NET 10, EF Core/PostgreSQL migration, xUnit v3 + Testcontainers, Next.js React client components/Vitest.

**Spec:** `docs/superpowers/specs/2026-12-18-learning-plan-mastery-design.md`
**Branch:** phase-6-career-profile-learning (from main) - final review MERGE_BASE: `git merge-base main HEAD`.

**When you write "Rulings I made":** amend spec for rulings, commit `spec(learning-plan): rulings reconciled - <changes|none>`, follow retarget-base if needed, fix rejected rulings test-first and list as reverted.

## Global Constraints

- No AI attribution/workflow refs; commits imperative <=72; commands root `dotnet test -v:q`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build` from `web/`.
- **REQUIRES-HUMAN risk areas:** data migrations, business rules, date-sensitive logic (files in spec §3); final report must flag human review before merge.
- R1: `LearningPlanItem` fields/status/timestamps; EF config table `learning_plan_items` columns/FK Restrict/check/unique `(career_profile_id, competency_key)`/index `(career_profile_id, status)`; generate real migration `AddLearningPlanItems` + snapshot with `dotnet ef migrations add AddLearningPlanItems --project src/InterviewCoach.Infrastructure --startup-project src/InterviewCoach.Api --output-dir Persistence/Migrations` (run from root; verify generated names/indexes/FK/check match spec). `AppDbContext.LearningPlanItems` DbSet. View contracts/error `LEARNING_PLAN_ITEM_NOT_FOUND` detail `Learning plan item not found.` in `ProgressContracts.cs`.
- R1 semantics: GET/POST sync/complete validation/profile 404s per spec; sync ranking = **Suggested**: top 3 priorities excluding only `completed` keys (active keys stay eligible so second sync conflicts idempotently; after completing items, next sync inserts next uncompleted wave), exact formula/round6 AwayFromZero/skill ranks via `ProgressService.GetSkillsAsync` fallback empty/sort priority desc, coverage desc, SortOrder asc, key ordinal/take 3; insert `ON CONFLICT (career_profile_id, competency_key) DO NOTHING`; completed never reopened; stale rows absent from current published version hidden from `Items`/`CompletedCount`; `Items` active only sorted `ReviewDue` desc, `MasteryScore` asc null first, `CoverageWeight` desc, `SortOrder` asc, key ordinal; `CompletedCount` counts current-key completed rows; `Suggested` and sync use identical ranking; UI empty state uses completedCount copy.
- R2: pure `LearningPlanRules` in Application: `CompetencyForChallenge` exact 31-key mapping (spec R2), `ComputeMastery` rules (`not_started`; `developing` if evidence<2 or score null/<70; `proficient` if >=2 and score>=70; score round0 AwayFromZero mean non-null scores; NextReviewAt last+1d if evidence<2, else +2d if null/<70, else +7d; ReviewDue now>=Next); `RankSuggestions(competencies, proficiencyRanks, excludedKeys, limit=3)`; Infrastructure service evidence collection: ended-interview AnswerEvaluations (mean numeric dimension scores*10, CreatedAt), PracticeDrills Evaluated (direct competency; Prep Brief resolved via `PrepBriefCompetencyMatcher.Match` against current profile options, unmatched ignored; skip invalid JSON/missing dimensions/empty dimensions/no numeric scores incl all-null dimensions; mean numeric scores*10; EvaluatedAt??UpdatedAt), CodingAttempts profile key mapped via CompetencyForChallenge (unknown ignored; Score=TotalTests>0 ? round0(100*Passed/Total) : passed?100:0; CreatedAt). All rounding `MidpointRounding.AwayFromZero`.
- R3: web types `LearningPlanView`, `LearningPlanItemView`, `LearningPlanSuggestionView` in `web/src/lib/progress/types.ts`; exact copy/labels/accessible names/links/buttons/errors/busy labels from spec R3; `LearningPlanPanel` props `{ careerProfileKey: string; level: LearningLevel; plan: LearningPlanView }` is client `useRouter`; first active item rendered once with `Next best action` annotation + next-action copy; one Practice link per item; Progress page fetches `/api/v1/learning-plan?careerProfileKey=...` `.catch(() => null)`, renders `Learning plan` section/card above reports/overview when non-null with `<LearningPlanPanel key={selected.key} ... level={planLevel} plan={plan} />`, `planLevel: LearningLevel = isLearningLevel(latestLevel) ? latestLevel : "mid"`; `SaveLearningPlanButton` client component no router dependency, rendered in Explorer Suggested learning order card only when `priorities.length > 0`.
- R4 tests/docs: update `InitialMigrationTests` table list, `InterviewTestBase`/`DeletionTestBase`/`TestResetEndpointTests` cleanup SQL, `AllDataDeletionTests` + `TestResetEndpointTests` seed/assert `learning_plan_items`; migration schema assertions in `ProgressMigrationTests` (or new test); unit `LearningPlanRulesTests` per spec including mapping keys exist in current profile content via `CareerProfileContentLoader`, RankSuggestions tie/exclusion/all-expert/zero-skill, AwayFromZero boundaries, intervals/due boundary, counts, coding score, null score; integration `LearningPlanTests` per spec incl 401/400/404, sync idempotent + after-completion next wave + never reopen completed, complete states/404, item ordering, stale-key hidden, evidence aggregation interview+drill+matched Prep Brief drill+coding, ignored unmatched/invalid/all-null drill; web tests `learning-plan-panel.test.tsx`, `save-learning-plan-button.test.tsx`, update `progress-page.test.tsx` (learning-plan fetch branch/assert section + ai_assessed fallback), keep explorer test green + assert save button conditional; docs API_SPEC (endpoints etc + DELETE paragraph + error code), PRODUCT_SPEC, DATABASE_SCHEMA, root GLOSSARY, DECISION_LOG D-091 after D-090 ending See spec; grep stale docs; full gates.

## Review Focus

1. Migration/config/FK/index/check plus deletion/reset cleanup and migration tests.
2. Sync/Suggested shared ranking, mastery evidence and spaced-review rules exact, tests cover all edge states.
3. Web labels/links/actions/state reset, docs accuracy, full gates green.

### Task 1: Persistence migration, contracts and pure mastery rules

**Covers:** R1 (schema/contracts), R2 (pure rules), R4 migration tests

**Files:** `src/InterviewCoach.Domain/Progress/LearningPlanItem.cs`, `src/InterviewCoach.Infrastructure/Persistence/Configurations/LearningPlanItemConfiguration.cs`, `src/InterviewCoach.Infrastructure/Persistence/AppDbContext.cs`, `src/InterviewCoach.Infrastructure/Persistence/Migrations/*AddLearningPlanItems*` + `AppDbContextModelSnapshot.cs`, `src/InterviewCoach.Application/Progress/ProgressContracts.cs`, `src/InterviewCoach.Application/Progress/LearningPlanRules.cs`, `tests/InterviewCoach.UnitTests/Progress/LearningPlanRulesTests.cs`, `tests/InterviewCoach.IntegrationTests/Persistence/InitialMigrationTests.cs`, `tests/InterviewCoach.IntegrationTests/Persistence/ProgressMigrationTests.cs`.

- [ ] Add entity/config/DbSet/contracts + `LEARNING_PLAN_ITEM_NOT_FOUND`; generate `AddLearningPlanItems` migration and inspect it matches spec columns/FK/check/indexes.
- [ ] Implement pure `LearningPlanRules` (31 mappings, `ComputeMastery`, `RankSuggestions`); write unit tests per R4 (including mapping keys exist in loaded current profile content, rounding boundaries, intervals/due boundary, tie order/exclusions/all-expert/zero-skill).
- [ ] Update `InitialMigrationTests` sorted table list (`learning_plan_items` before `learning_recommendation_sources`/`learning_recommendations` and `practice_drills` under ordinal sort — verify exact ordination) and add migration schema assertions in `ProgressMigrationTests` (columns/indexes/check/FK Restrict).
- [ ] Run `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~LearningPlanRulesTests"` and `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~InitialMigrationTests|FullyQualifiedName~ProgressMigrationTests"`.
- [ ] Commit: `git add src tests/InterviewCoach.UnitTests/Progress/LearningPlanRulesTests.cs tests/InterviewCoach.IntegrationTests/Persistence && git commit -m "feat(learning-plan): persist plan items and mastery rules"`.

### Task 2: Learning plan service, endpoints, deletion/reset and integration tests

**Covers:** R1 API, R2 evidence collection, R4 deletion/reset/integration tests

**Files:** `src/InterviewCoach.Infrastructure/Progress/LearningPlanService.cs`, `src/InterviewCoach.Api/Endpoints/ProgressEndpoints.cs`, `src/InterviewCoach.Api/Program.cs`, `src/InterviewCoach.Infrastructure/Deletion/DeletionService.cs`, `src/InterviewCoach.Api/Endpoints/TestResetEndpoints.cs`, `tests/InterviewCoach.IntegrationTests/Progress/LearningPlanTests.cs`, `tests/InterviewCoach.IntegrationTests/Interviews/InterviewTestBase.cs`, `tests/InterviewCoach.IntegrationTests/Deletion/DeletionTestBase.cs`, `tests/InterviewCoach.IntegrationTests/Deletion/AllDataDeletionTests.cs`, `tests/InterviewCoach.IntegrationTests/Endpoints/TestResetEndpointTests.cs`.

- [ ] Implement `LearningPlanService` (inject `AppDbContext`, `TimeProvider`, `ProgressService`; load current profile, evidence, mastery, ranks/suggestions; GET/sync/complete semantics per spec) and register in Program.cs; add endpoints to `ProgressEndpoints` with antiforgery filter on POSTs.
- [ ] Add `learning_plan_items` Delete calls to `DeletionService` and `TestResetEndpoints`; update cleanup SQL in `InterviewTestBase`, `DeletionTestBase`, `TestResetEndpointTests`; seed+assert plan row deletion in `AllDataDeletionTests` and `TestResetEndpointTests`.
- [ ] Write `LearningPlanTests` per spec (auth/validation/404/CSRF, sync idempotency + after completion next wave + never reopen completed, complete/404, item ordering, stale hidden, evidence aggregation interview + practice drill + matched Prep Brief drill + coding attempt, ignored unmatched/invalid/all-null drills). `LearningPlanTests` derives from `InterviewTestBase` (like `ProgressEndpointTests`) so the shared cleanup runs, or carries its own `DELETE FROM learning_plan_items`; use seeded data helpers consistent with `ProgressEndpointTests`/`PrepBriefPracticeTests`.
- [ ] Run `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~LearningPlanTests|FullyQualifiedName~AllDataDeletionTests|FullyQualifiedName~TestResetEndpointTests|FullyQualifiedName~InitialMigrationTests|FullyQualifiedName~ProgressMigrationTests"`.
- [ ] Commit: `git add src tests && git commit -m "feat(progress): add learning plan API and mastery evidence"`.

### Task 3: Web learning plan panel, save button and Progress/Explorer integration

**Covers:** R3, R4 web tests

**Files:** `web/src/lib/progress/types.ts`, `web/src/components/progress/learning-plan-panel.tsx`, `web/src/components/progress/learning-plan-panel.test.tsx`, `web/src/app/(app)/progress/page.tsx`, `web/src/app/(app)/progress/progress-page.test.tsx`, `web/src/components/career-profiles/save-learning-plan-button.tsx`, `web/src/components/career-profiles/save-learning-plan-button.test.tsx`, `web/src/components/career-profiles/career-profile-explorer.tsx`, `web/src/components/career-profiles/career-profile-explorer.test.tsx`.

- [ ] Add types; implement `LearningPlanPanel` with exact states/copy/links/actions/errors/busy labels, first item once annotated `Next best action`, one Practice link per item.
- [ ] Progress page fetch `.catch(() => null)` and render `Learning plan` section/card with `key={selected.key}`, normalized `LearningLevel`; update `progress-page.test.tsx` mock branch and assert section + ai_assessed fallback.
- [ ] Implement `SaveLearningPlanButton` and render in Explorer Suggested learning order card only when `priorities.length > 0`; tests for panel states/actions, button success/failure, explorer conditional button.
- [ ] Run from `web/`: `npx vitest run src/components/progress/learning-plan-panel.test.tsx src/components/career-profiles/save-learning-plan-button.test.tsx "src/app/(app)/progress/progress-page.test.tsx" src/components/career-profiles/career-profile-explorer.test.tsx`, then `npx tsc --noEmit`, `npm run lint`.
- [ ] Commit: `git add web && git commit -m "feat(progress): show saved learning plan and next action"`.

### Task 4: Documentation and full gates

**Covers:** R4 docs/gates

**Files:** `docs/API_SPEC.md`, `docs/PRODUCT_SPEC.md`, `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, `GLOSSARY.md`, `docs/DECISION_LOG.md`.

- [ ] Update docs per spec R4 (API learning-plan endpoints/contracts/validation/404/mastery/ordering/sync + DELETE `/data` paragraph + error-code list; PRODUCT_SPEC Progress/Learning Map plan/mastery/spaced review/next action; DATABASE_SCHEMA `learning_plan_items` + schema version 1.9 -> 2.0; `docs/database/schema.sql` matching `learning_plan_items` DDL/check/FK/indexes; GLOSSARY Learning Plan/mastery; D-091 immediately after D-090 ending `See docs/superpowers/specs/2026-12-18-learning-plan-mastery-design.md.`); grep stale progress/learning docs.
- [ ] Run full gates: root `dotnet test -v:q`; from `web/` `npm test -- --reporter=dot`, `npx tsc --noEmit`, `npm run lint`, `npm run build`.
- [ ] Commit: `git add docs GLOSSARY.md && git commit -m "docs(progress): document learning plan and mastery loop"`.
