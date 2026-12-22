# Glossary Recall Mode, Saved Terms and Today's Review Source Implementation Plan

**Aligned-to:** _pending_

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to work through this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first - it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Persist per-user glossary term saved/rating progress in `glossary_term_progress` (migration + widened `ck_review_completions_source` + export/deletion/test-reset/backup-replay coverage), expose authenticated `/api/v1/glossary-progress` GET/full-replacement PUT, show progress/saved-only filtering and a reveal-then-self-rate Practice terms session on `/glossary` (including `?practice={termId}` deep links), and add a `glossary` Today's Review source with fixed 2-day weak-item scheduling whose completion never mutates ratings.

**Architecture:** New user-owned `GlossaryTermProgress` entity/table; `GlossaryTermProgressRules` normalize ratings; `GlossaryProgressService`/`GlossaryProgressEndpoints` implement list/upsert with idempotent rating timestamp semantics; `AccountExportService`/`DeletionService`/`TestResetEndpoints`/replay script cover raw lifecycle. `ReviewQueueRules`/`ReviewQueueService` add a fifth glossary source/link/completion; web `/glossary` server-loads entries + best-effort progress, browser adds saved/preview/practice state, review types/board add labels/counts/Rated due/Practice term link.

**Tech Stack:** .NET 10, EF Core + Npgsql migration/check constraint, xUnit v3 unit/integration tests; Next.js App Router server page + client browser, TypeScript, Vitest + React Testing Library; Playwright optional stack coverage. No new packages/content/AI.

**Spec:** `docs/superpowers/specs/2026-12-22-glossary-recall-design.md`
**Branch:** feat/learning-top-10-round-2 (from main) - final review MERGE_BASE: `git merge-base main HEAD` (if `origin/main` exists and `main` is behind it, use `origin/main`).

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says - append or strike, confirmed with the user - and commit as `spec(glossary-recall): rulings reconciled - <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with full "Rulings I made" list in commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- No AI attribution/tool names in commits/code/comments; no workflow/plan/spec/requirement references in code comments/test names; imperative commit subjects <=72 chars; never push/deploy/merge; one task per commit with tests in same commit; never weaken existing tests or suppress analyzer warnings; no new packages.
- Backend targeted commands from root: `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~GlossaryProgressTests|FullyQualifiedName~ReviewQueueTests|FullyQualifiedName~GlossaryTermProgressMigrationTests|FullyQualifiedName~TestResetEndpointTests|FullyQualifiedName~AllDataDeletionTests"`, `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~ReviewQueueRulesTests|FullyQualifiedName~GlossaryTermProgressRulesTests"`, `node --test scripts/replay-tombstones.test.mjs`; full `dotnet test -v:q` before done (~17 min; wait for notification/summary and record real counts). Web from `web/`: `npx vitest run <paths>`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`.
- No AI call/prompt/consent/budget/ledger/audit content logging; no mastery/Proficiency/Prep Brief evidence/review scheduling changes except additive `glossary` source and its 2-day fixed weak interval; no content (`content/glossary/glossary.json`) or inline `GlossaryTerm` popover changes; no new top-level nav or endpoints beyond glossary-progress; no DELETE glossary route.
- New persistence must be user-scoped (`IUserOwned` filter/stamping/owner-immutability conventions), export raw entity rows in the `glossaryTermProgress` slot after `prepBankProgress` before `reviewCompletions`, explicit deletion/account cascade/test reset/replay delete order; migration `AddGlossaryTermProgress` only creates table + widens `ck_review_completions_source`; Down deletes glossary completions/restores old check/drops table; update schema.sql/DATABASE_SCHEMA.md schema 2.7.
- `ReviewCompletion` check constraint in `ReviewCompletionConfiguration.cs` and `AppDbContextModelSnapshot.cs` must match migration `('learning_plan','quiz_miss','drill','prep_bank','glossary')`; don't widen only raw SQL.
- Existing tests/fixtures updated only for additive counts/fields (`ReviewSourceCounts` glossary, progress/counts fixtures, review board buttons/scoped queries) preserving assertions; legacy/no-glossary rows behave as before; no `GlossaryCatalog` internal reference from IntegrationTests.

## Review Focus

- Storage/migration: `glossary_term_progress` columns/types/checks (`rating` allowlist, rating null iff rated_at null)/unique `(user_id,term_id)`/users cascade/indexes no content FK; widened check in config+snapshot+DB; Down restores old check/drops table/data; schema.sql/DATABASE_SCHEMA 2.7 parity; raw table cleanup.
- Progress API/rules: trimmed/case-sensitive rating allowlist; validation order term 404 before rating 400; null body clears; rating timestamp preserve-vs-stamp; idempotent replay no write; all-cleared retained; concurrency one row; GET ordered/stale rows; `Cache-Control: no-store`; antiforgery/auth/401; no writes outside progress.
- Lifecycle: export raw entity rows exact slot/fields/order & isolation; `DELETE /data`, account deletion, test reset, replay delete order/missing rows; replay script test ordered list.
- Review source: source/key syntax/canonicalization/union, 5-source round robin/cap/order, `Rated Needs practice.` item/null profile/content, 2-day interval suppression anchored to ratedAt, completion never mutates progress, rating changes re-due, got-it/cleared/bookmark/stale never due, cross-user 404, counts/format `Rated` label, Practice term link exact `/glossary?practice=...`.
- Web glossary: page progress failure (HTTP error or non-array -> failed), Retry, `Saved only` disabled/reset on error, inline progress/save toggle preserving rating, practice session deterministic priority/cap/empty/reveal-before-rate/deep-link/Next-Finish-Exit/toggle active rating/clear errors, no history mutation/regressions to existing search/letter/hash/clear.
- Docs/decision/roadmap/handoff accuracy with real counts; e2e assertions or explicit caveat.

---

### Task 1: `glossary_term_progress` storage, widened review completion check and migration tests

**Covers:** R1, R6 (migration/storage tests)

**Files:**
- Add: `src/InterviewCoach.Domain/Glossary/GlossaryTermProgress.cs`
- Add: `src/InterviewCoach.Domain/Glossary/GlossaryTermRatings.cs`
- Add: `src/InterviewCoach.Infrastructure/Persistence/Configurations/GlossaryTermProgressConfiguration.cs`
- Modify: `src/InterviewCoach.Infrastructure/Persistence/Configurations/ReviewCompletionConfiguration.cs`
- Modify: `src/InterviewCoach.Infrastructure/Persistence/AppDbContext.cs`
- Generate: `src/InterviewCoach.Infrastructure/Persistence/Migrations/<timestamp>_AddGlossaryTermProgress.cs` (+ Designer) and update `AppDbContextModelSnapshot.cs`
- Modify: `docs/database/schema.sql`
- Modify: `docs/DATABASE_SCHEMA.md`
- Add: `tests/InterviewCoach.IntegrationTests/Persistence/GlossaryTermProgressMigrationTests.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Persistence/ReviewCompletionMigrationTests.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Persistence/InitialMigrationTests.cs`

- [ ] **Step 1: Write failing migration tests**:
  - New `GlossaryTermProgressMigrationTests` `[Collection("api")]` cleanup `DELETE FROM glossary_term_progress; DELETE FROM review_completions;` Initialize/Dispose. Assert table columns exact names/types (`id uuid`, `user_id uuid`, `term_id character varying(200)`, `rating character varying(30)`, `rated_at timestamptz`, `saved boolean`, `created_at`/`updated_at timestamptz`), nullability/defaults (only `saved` has default `false`; `created_at`/`updated_at` are NOT NULL with no DB default; `id` default `gen_random_uuid()`), checks `ck_glossary_term_progress_rating` includes `needs-practice`/`got-it`, `ck_glossary_term_progress_rating_timestamp` enforces rating/rated_at pairing, unique index `ux_glossary_term_progress_user_term` on `(user_id, term_id)`, IUserOwned `ix_glossary_term_progress_user_id`, FK `glossary_term_progress->users:CASCADE` and no other FKs, round-trip insert/read via `factory.CreateDbContext` with seeded user id (reuse test pattern from `PrepBankProgressMigrationTests.cs` lines 1-100, including user creation or fixed legacy user), invalid rating/pair mismatch/duplicate `(user_id,term_id)` rejected; widened `ck_review_completions_source` DB + EF model snapshot constraint includes `glossary` and rejects invalid; clean up.
  - Update `ReviewCompletionMigrationTests.cs` expected source check definition/source values to include `glossary` (keep Down/restore test expectations consistent with latest migration; inspect existing test and update only intended check list).
  - Update `InitialMigrationTests.cs` `Creates_exactly_expected_tables` sorted list adding `glossary_term_progress`.
- [ ] **Step 2: Run failing test** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~GlossaryTermProgressMigrationTests|FullyQualifiedName~ReviewCompletionMigrationTests|FullyQualifiedName~InitialMigrationTests"`.
- [ ] **Step 3: Implement domain/config**:
  - `GlossaryTermRatings.cs`: `public static class GlossaryTermRatings { public const string NeedsPractice = "needs-practice"; public const string GotIt = "got-it"; }`.
  - `GlossaryTermProgress.cs`: `public sealed class GlossaryTermProgress : IUserOwned` properties `Guid UserId`, `Guid Id`, `string TermId = string.Empty`, `string? Rating`, `DateTimeOffset? RatedAt`, `bool Saved`, `DateTimeOffset CreatedAt`, `DateTimeOffset UpdatedAt`.
  - `GlossaryTermProgressConfiguration`: table `glossary_term_progress` with check constraint `ck_glossary_term_progress_rating` `"rating IS NULL OR rating IN ('needs-practice','got-it')"` and `ck_glossary_term_progress_rating_timestamp` `"(rating IS NULL) = (rated_at IS NULL)"`; key Id default `gen_random_uuid()`; `TermId` max length 200; `Rating` max length 30; `Saved` default false; unique index `ux_glossary_term_progress_user_term` on `(UserId, TermId)`; user FK/`ix_glossary_term_progress_user_id` via IUserOwned conventions (model verify; add `HasOne<User>()...OnDelete(Cascade)` if IUserOwned convention not auto).
  - `ReviewCompletionConfiguration.cs`: check constraint SQL `source IN ('learning_plan','quiz_miss','drill','prep_bank','glossary')`.
  - `AppDbContext.cs`: add `public DbSet<GlossaryTermProgress> GlossaryTermProgresses => Set<GlossaryTermProgress>();` near `ReviewCompletions`.
  - Run `dotnet ef migrations add AddGlossaryTermProgress -p src/InterviewCoach.Infrastructure -s src/InterviewCoach.Api -o Persistence/Migrations`; inspect and HAND-EDIT the generated migration to guarantee exactly:
    - `Up`: creates `glossary_term_progress` (columns/defaults/checks/indexes/FK) AND drops/re-adds `ck_review_completions_source` to `source IN ('learning_plan','quiz_miss','drill','prep_bank','glossary')` (if EF emits `DropCheckConstraint`/`AddCheckConstraint` or `Sql(...)`, accept equivalent; if it emits nothing for the altered constraint, add explicit `migrationBuilder.DropCheckConstraint`/`AddCheckConstraint` or `migrationBuilder.Sql` statements).
    - `Down`: add explicit `migrationBuilder.Sql("DELETE FROM review_completions WHERE source = 'glossary';")` before restoring the four-value check (`source IN ('learning_plan','quiz_miss','drill','prep_bank')`), then drop `glossary_term_progress`; verify EF does not leave the widened check after Down.
    - `AppDbContextModelSnapshot.cs`/designer record the five-value check and new table defaults. Update `docs/database/schema.sql` and `docs/DATABASE_SCHEMA.md` accordingly.
- [ ] **Step 4: Update schema docs**:
  - `docs/database/schema.sql`: add `CREATE TABLE glossary_term_progress (...)` with checks/FKs matching migration and indexes; update `review_completions` check constraint definition to include `'glossary'`; update header schema version if present to 2.7.
  - `docs/DATABASE_SCHEMA.md`: header `**Schema version:** 2.6` -> `2.7`; add table group/description `glossary_term_progress` (user-owned saved/rating/ratedAt per catalog term, no content FK, users cascade); document relationships (only `users` cascade FK, no career-profile/content FK), indexing (`ux_glossary_term_progress_user_term`, `ix_glossary_term_progress_user_id`), and deletion behavior (removed with user/account deletion, `DELETE /data`, test reset and backup replay; `review_completions` source list/check text includes `glossary`; migration/legacy notes).
- [ ] **Step 5: Run tests** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~GlossaryTermProgressMigrationTests|FullyQualifiedName~ReviewCompletionMigrationTests|FullyQualifiedName~InitialMigrationTests"`.
- [ ] **Step 6: Commit** `git add` all Task1 src/migration/docs/tests files `&& git commit -m "feat(glossary): add term progress storage and migration"`.

---

### Task 2: Glossary progress rules, API service/endpoints and integration contract tests

**Covers:** R2, R6 (API/rules tests)

**Files:**
- Add: `src/InterviewCoach.Application/Glossary/GlossaryTermProgressRules.cs`
- Modify: `src/InterviewCoach.Application/Glossary/GlossaryContracts.cs`
- Add: `src/InterviewCoach.Infrastructure/Glossary/GlossaryProgressService.cs`
- Add: `src/InterviewCoach.Api/Endpoints/GlossaryProgressEndpoints.cs`
- Modify: `src/InterviewCoach.Api/Program.cs`
- Add: `tests/InterviewCoach.UnitTests/Glossary/GlossaryTermProgressRulesTests.cs`
- Add: `tests/InterviewCoach.IntegrationTests/Glossary/GlossaryProgressTests.cs`

- [ ] **Step 1: Write failing unit/API tests**:
  - Unit `GlossaryTermProgressRulesTests`: constants `AllowedRatings`; `TryNormalizeRating(null/""/"  ")` true normalized null; `"needs-practice"`, `" needs-practice "`, `"got-it"`, `"\tgot-it\n"` true normalized trimmed; `"Needs-Practice"`, `"GOT-IT"`, `"solid"`, `"needs-practice extra"` false normalized null; `GlossaryTermRatings` constants values.
  - Integration `GlossaryProgressTests` (`[Collection("api")]`, unique emails, cleanup `DELETE FROM glossary_term_progress` Initialize/Dispose, emulate `PrepBankProgressTests` auth/antiforgery/raw request helpers). Pick two real pinned glossary entry id slugs from `content/glossary/glossary.json` (read a couple ids; do not reference `GlossaryCatalog` internal); optionally assert GET `/api/v1/glossary` contains them. Tests:
    - signed-out GET/PUT 401; key-free/new user GET `/api/v1/glossary-progress` -> `200 []` with `Cache-Control: no-store`; limited-mode/outdated-consent user can GET/PUT.
    - PUT antiforgery missing -> existing 400; malformed JSON array/string/non-object -> framework 400; null JSON body `{?}` use `StringContent("null", ...)` -> 200 all-cleared view `{termId, rating:null, ratedAt:null, saved:false, updatedAt}`; invalid rating `"bad"`/wrong-case -> 400 validation `rating` array with exact `"Choose a glossary rating."` (even for unknown term? order: unknown term returns 404 before rating validation; test unknown + bad rating -> 404); blank/whitespace-encoded term (`%20`) or unknown/stale slug -> 404 `GLOSSARY_TERM_NOT_FOUND` "Glossary term not found."; missing route segment `PUT /api/v1/glossary-progress/` returns framework 404 (no coded body assertion); padded `" needs-practice "` accepted trimmed.
    - valid term saved-only (`{rating:null,saved:true}`) -> 200 rating null/ratedAt null/saved true; needs-practice (`{rating:"needs-practice",saved:false}`) -> ratedAt set/updatedAt set; replay identical with clock advance or immediate returns same timestamps/no extra change; bookmark toggle (`saved:true` keeping rating) preserves `ratedAt`, updates saved/updatedAt; rating same with saved toggle preserves ratedAt; rating change to got-it updates ratedAt; clear rating to null -> ratedAt null; all-cleared retained row; concurrent first PUT same user/term `Task.WhenAll` two 200 one row (or existing+insert race), unique constraint; GET ordered by TermId ordinal including stale stored row inserted under user directly via DbContext/SQL (GET returns stale; PUT stale 404); user A rows invisible in B GET, B PUT own term, cross-user isolation; PUT writes only `glossary_term_progress` (no new logging code is added, so no log-capture assertion is required; rather than reading `RepoPaths.GlossaryContent`, capture `GET /api/v1/glossary` payload before and after PUT and assert byte/JSON equality for catalog content unchanged; snapshot/compare counts and key rows in study/review/mastery/learning/review_completions/prep/drill/coding/`ai_usage_ledger`/`audit_events`/`app_settings` (consent/budget)/`users`/`user_gemini_api_keys` before/after and assert unchanged); response `Cache-Control: no-store` on PUT; GET ignores query string.
  - `GlossaryProgressTests` will later host export/deletion assertions in Task3; keep cleanup.
- [ ] **Step 2: Run failing tests** `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~GlossaryTermProgressRulesTests"` and `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~GlossaryProgressTests"`.
- [ ] **Step 3: Implement rules/contracts**:
  - `GlossaryTermProgressRules`: `AllowedRatings` array; `TryNormalizeRating(string? raw, out string? normalized)`: `var trimmed = raw?.Trim(); if (string.IsNullOrEmpty(trimmed)) { normalized=null; return true; } if (trimmed is GlossaryTermRatings.NeedsPractice or GlossaryTermRatings.GotIt) { normalized=trimmed; return true; } normalized=null; return false;`.
  - `GlossaryContracts.cs`: add `GlossaryProgressInput(string? Rating, bool? Saved)`, `GlossaryProgressView(string TermId, string? Rating, DateTimeOffset? RatedAt, bool Saved, DateTimeOffset UpdatedAt)`, static `GlossaryProgressErrors` with only `public static readonly (int Status, string Code, string Detail) TermNotFound = (404, "GLOSSARY_TERM_NOT_FOUND", "Glossary term not found.");` (mirroring `ReviewQueueErrors.ReviewItemNotFound`); validation errors built inline with `errors["rating"] = ["Choose a glossary rating."]` (no `RatingRequired` tuple).
- [ ] **Step 4: Implement service** `GlossaryProgressService(AppDbContext db, TimeProvider clock)`:
  - Exact signatures: `public async Task<DocumentOutcome<IReadOnlyList<GlossaryProgressView>>> ListAsync(CancellationToken ct)`; `public async Task<DocumentOutcome<GlossaryProgressView>> UpsertAsync(string termId, GlossaryProgressInput? input, CancellationToken ct)`.
  - `ListAsync`: `db.GlossaryTermProgresses.AsNoTracking().ToListAsync(ct)`, order `TermId` ordinal, map View; no writes.
  - `UpsertAsync` order/row semantics from spec R2: trim term; lookup exact `GlossaryCatalog.All` entry else Failed 404 `GlossaryProgressErrors.TermNotFound`; normalize rating via rules else Invalid dict `rating` "Choose a glossary rating."; `saved = input?.Saved ?? false`; now clock. Load trimmed-term row. If row missing: create new `GlossaryTermProgress` `Id=Guid.NewGuid()`, `TermId=trimmed`, `CreatedAt=now`, `UpdatedAt=now`, apply rating/saved (`RatedAt = nextRating is null ? null : now`), insert/save; unique violation 23505 detach/reload/apply/update as PrepBankProgressService. If row exists: compute if semantic state would change (`rating` differs, `saved` differs, or rating non-null && RatedAt is null); if unchanged (deterministic RatedAt preserve when same non-null rating and RatedAt non-null) return Ok(View(row)) without writing or bumping `UpdatedAt`; if change: apply (null rating -> clear both; non-null same rating preserving RatedAt, new/changed rating -> RatedAt=now), `Saved=saved`, `UpdatedAt=now`, save; return Ok(View(row)). (Missing row + null body creates all-cleared row with timestamps `now`; existing all-cleared replay unchanged no write.)
- [ ] **Step 5: Implement endpoints/registration**:
  - `GlossaryProgressEndpoints.Map(IEndpointRouteBuilder app)`: group `/api/v1/glossary-progress` RequireAuthorization; `MapGet("", List)` handler takes `HttpContext context, GlossaryProgressService service, CancellationToken` -> `context.Response.Headers.CacheControl = "no-store"; DocumentResults.ToHttp(await service.ListAsync(ct), views => Results.Ok(views))`; `MapPut("/{termId}", Upsert).AddEndpointFilter<AntiforgerySetup.Filter>()` handler `(string termId, GlossaryProgressInput? input, HttpContext context, GlossaryProgressService service, CancellationToken)` -> set no-store; `DocumentResults.ToHttp(await service.UpsertAsync(termId, input, ct), view => Results.Ok(view))`. Match existing `PrepBankProgressEndpoints` binding: JSON `null` body with `application/json` binds `input = null` and returns 200 all-clear view; malformed/non-object JSON returns framework 400; empty body follows minimal API default (no special allowance).
  - `Program.cs`: `builder.Services.AddScoped<GlossaryProgressService>();` near other progress services (~line 69); `GlossaryProgressEndpoints.Map(app);` after `GlossaryEndpoints.Map(app)` (~line 159).
- [ ] **Step 6: Run tests** filters above; all pass.
- [ ] **Step 7: Commit** `git add` Task2 files `&& git commit -m "feat(glossary): add glossary progress API"`.

---

### Task 3: Export, deletion, test-reset and backup-replay lifecycle coverage

**Covers:** R2 lifecycle, R6 (lifecycle tests), R5 (replay script test)

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Users/AccountExportService.cs`
- Modify: `src/InterviewCoach.Infrastructure/Deletion/DeletionService.cs`
- Modify: `src/InterviewCoach.Api/Endpoints/TestResetEndpoints.cs`
- Modify: `scripts/replay-tombstones.mjs`
- Modify: `scripts/replay-tombstones.test.mjs`
- Modify: `tests/InterviewCoach.IntegrationTests/Glossary/GlossaryProgressTests.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Deletion/AllDataDeletionTests.cs` (and `DeletionTestBase.cs` cleanup if needed)
- Modify: `tests/InterviewCoach.IntegrationTests/Endpoints/TestResetEndpointTests.cs`
- Modify: fixtures cleanup as needed (`tests/InterviewCoach.IntegrationTests/Interviews/InterviewTestBase.cs`, `Progress/ReviewQueueTests.cs`)

- [ ] **Step 1: Write failing assertions**:
  - `GlossaryProgressTests`: save two terms for user A + one for user B; `GET /api/v1/account/export` parse JSON: `glossaryTermProgress` exists at exact property position (enumerate root properties, index immediately after `prepBankProgress` and before `reviewCompletions`), contains raw entity rows with exact fields `id,userId,termId,rating,ratedAt,saved,createdAt,updatedAt`, ordered `termId` ordinal; user A export has only A rows, B export only B; all fields match saved row values.
  - `AllDataDeletionTests`: seed `GlossaryTermProgress` row for signed-in user in existing test fixture (notes: test class uses direct user DB/seed workspace; add seed and call `DELETE /api/v1/data` path used there), assert row deleted after call while other user's row remains (if test isolation uses two users) or add focused test preserving existing assertions; update fixture cleanup to `DELETE FROM glossary_term_progress` if class clears tables.
  - `GlossaryProgressTests` add account-deletion isolation test `Account_delete_removes_glossary_progress_and_preserves_other_user`: create user A + B, save rows for each (existing test helpers/token), call `DELETE /api/v1/account` for A with antiforgery + recent sign-in as in `PrepBankProgressTests.Export_delete_all_and_account_deletion_cover_own_progress` (inspect that test's exact request/cookie pattern), assert A's `glossary_term_progress` rows gone via user-scoped DB query and B's row survives. Include this test class in the normal `GlossaryProgressTests` filter (no conditional separate class).
  - `TestResetEndpointTests`: seed `GlossaryTermProgress` row (via `factory.CreateDbContext` with user id), POST `/api/v1/test/reset`, assert table empty; update test fixture cleanup SQL to include `DELETE FROM glossary_term_progress` if list of mutable tables there.
  - `scripts/replay-tombstones.test.mjs`: add expected ordered statement `` `DELETE FROM glossary_term_progress WHERE user_id = '${legacy}';` `` after `prep_bank_progress` before `review_completions` in `deleteOrder`; assert script emits it.
- [ ] **Step 2: Run failing tests** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~GlossaryProgressTests|FullyQualifiedName~AllDataDeletionTests|FullyQualifiedName~TestResetEndpointTests"` and `node --test scripts/replay-tombstones.test.mjs`.
- [ ] **Step 3: Implement lifecycle**:
  - `AccountExportService`: after `prepBankRows`/`prepBankProgress` load `var glossaryRows = await db.GlossaryTermProgresses.AsNoTracking().ToListAsync(ct); var glossaryTermProgress = glossaryRows.OrderBy(row => row.TermId, StringComparer.Ordinal).ToList();` and add `glossaryTermProgress,` in `export` anonymous object immediately after `prepBankProgress,` and before `reviewCompletions,`.
  - `DeletionService.DeleteAllAsync`: `await db.GlossaryTermProgresses.ExecuteDeleteAsync(ct);` after `PrepBankProgress` execute delete and before `ReviewCompletions` (or matching table order).
  - `TestResetEndpoints.Reset`: add `glossary_term_progress` to `TRUNCATE TABLE ...` list (after `prep_bank_progress`, before `review_completions`).
  - `scripts/replay-tombstones.mjs` `buildAllResetSql`: add `DELETE FROM glossary_term_progress WHERE user_id = ${user};` after `prep_bank_progress` delete and before `review_completions`.
  - Add `DELETE FROM glossary_term_progress` to fixture cleanups that currently clear progress tables (`DeletionTestBase`, `InterviewTestBase`, `ReviewQueueTests.Initialize/Dispose`, `TestResetEndpointTests` fixture if needed). Account deletion isolation test is required in `GlossaryProgressTests` Step 1 above (call `/api/v1/account` with A, verify A row removed/B row survives); no conditional placement.
- [ ] **Step 4: Run tests** filters above + `node --test scripts/replay-tombstones.test.mjs`.
- [ ] **Step 5: Commit** `git add` Task3 files `&& git commit -m "feat(glossary): cover glossary progress in data lifecycle"`.

---

### Task 4: Today's Review `glossary` source backend and review UI

**Covers:** R5, R6 (review rules/backend/web tests)

**Files:**
- Modify: `src/InterviewCoach.Application/Progress/ReviewQueueRules.cs`
- Modify: `src/InterviewCoach.Application/Progress/ReviewQueueContracts.cs`
- Modify: `src/InterviewCoach.Infrastructure/Progress/ReviewQueueService.cs`
- Modify: `tests/InterviewCoach.UnitTests/Progress/ReviewQueueRulesTests.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Progress/ReviewQueueTests.cs`
- Modify: `web/src/lib/review/types.ts`
- Modify: `web/src/components/review/review-queue-board.tsx`
- Modify: `web/src/lib/review/types.test.ts` (create if absent or add tests in existing review types test; search `web/src/lib/review` tests)
- Modify: `web/src/components/review/review-queue-board.test.tsx`
- Modify: `web/src/components/review/review-queue-card.test.tsx`

- [ ] **Step 1: Write failing unit/backend tests**:
  - `ReviewQueueRulesTests`: `SourceGlossary == "glossary"`; canonicalize source accepts trimmed glossary; `IsGlossaryTermKeySyntax` accepts lowercase slug `"async-await"`, `"term-2"`, rejects uppercase, spaces, colon, leading/trailing/double hyphen, empty, >200; union `IsValidItemKeySyntax` accepts slug/GUID/two-segment/prep-bank-slug; `TryCanonicalizeItemKey("glossary", " async-await ", out key)` true key trimmed `"async-await"`, wrong-case false; 5-source `SelectSession(...,[glossary])` round robin order `learning_plan,quiz_miss,drill,prep_bank,glossary`, cap 5, exhausted skipped; 4-source overload unchanged order/results; `ReviewSourceCounts` glossary/total.
  - `ReviewQueueTests`: update fixture cleanup delete glossary_term_progress; update counts tests to assert glossary property 0 where exact/needed preserving existing. Add tests:
    - Seed glossary progress needs-practice with RatedAt Base.AddHours(-1) + saved-only + got-it rows for user; GET `/review` returns only needs-practice item exact fields source `"glossary"`, itemKey term id, title glossary term, description `"Rated Needs practice."`, dueAt = RatedAt, profile/competency/drill/study/quiz fields & content null; counts `{glossary:1,total...}`; bookmark-only/got-it/cleared/stale/unknown term never due.
    - Completion POST `{source:"glossary",itemKey:termId}` sets completedAt Base/nextReviewAt Base+2 days; replay active unchanged; GET rate/ratedAt saved untouched after completion; POST unknown/cross-user/not-needs-practice/got-it/bookmark-only -> 404 `REVIEW_ITEM_NOT_FOUND`; rating re-save/update changes ratedAt and re-dues when not suppressed; completion before new ratedAt doesn't suppress; after ratedAt newer than completion suppression works until 2 days; rating got-it/cleared makes completion 404; concurrent completion both 200 one row; validation trims outer whitespace, rejects invalid slug key, source casing invalid; five-source round robin selection with glossary item/cap/count includes glossary; key-free/no-consent reads/completes glossary item.
    - Export test existing in ReviewQueueTests maybe assert glossaryTermProgress order? Task3 covers; update existing export absence assertions if it asserted no glossary progress? inspect.
  - Web `review/types.test.ts` (`web/src/lib/review/types.ts` has tests? If no file create `web/src/lib/review/types.test.ts`): counts normalization includes glossary default 0/non-negative/total includes; `formatReviewBreakdown` singular `1 glossary term` / plural `{n} glossary terms` appended after prepBank; `reviewSourceLabel("glossary")=="Glossary"`; `formatReviewDueLabel({source:"glossary",dueAt})` -> `Rated {formatManilaDate(dueAt)}`; existing counts fixtures without glossary normalize 0 preserving behavior.
  - `review-queue-board.test.tsx`: glossary item fixture renders source label `Glossary`, meta `Rated {date}` (via formatReviewDueLabel), link `Practice term {suffix}` href `/glossary?practice=${encodeURIComponent(itemKey)}` and `Mark reviewed` unchanged; no recall toggle (`Practice question` absent).
  - `review-queue-card.test.tsx`: extend fixture/add test for a glossary item preview showing title + `Glossary` label, counts total including glossary and singular/plural breakdown `1 glossary term`/`2 glossary terms` (with existing preview cap 3), and existing tests preserved.
- [ ] **Step 2: Run failing tests** unit/integration filter `ReviewQueueRulesTests|ReviewQueueTests` and web targeted.
- [ ] **Step 3: Implement backend rules/contracts/service**:
  - `ReviewQueueRules`: add `SourceGlossary = "glossary"`; `IsGlossaryTermKeySyntax(string? itemKey)` trims outer whitespace like `IsPrepBankKeySyntax`, then requires length 1..200, ASCII lowercase letters/digits (`a-z0-9`) starts/ends, with single `-` separators between non-empty segments (equivalent to `^[a-z0-9]+(?:-[a-z0-9]+)*$`), no case folding; `IsValidItemKeySyntax` adds `|| IsGlossaryTermKeySyntax(trimmed)` to union; `TryCanonicalizeItemKey` case `SourceGlossary`: valid syntax -> canonical = trimmedKey unchanged casing (must already be lowercase per regex); `CanonicalizeSource` includes glossary; `ReviewSourceCounts` adds `Glossary`; `SelectSession` 5-source overload plus old 4-source delegating (preserve old signature/default `maxItems=MaxSessionItems`; new method with explicit 5 params `maxItems=MaxSessionItems`, internal service uses new). Implementation round-robin sources `[learningPlan, quizMiss, drill, prepBank, glossary]`.
  - `ReviewQueueService`: add `GlossaryDescription = "Rated Needs practice."`; `GetAsync` build glossary items and pass to 5-source SelectSession; counts `new ReviewSourceCounts(learningCount, quizCount, drillCount, prepCount, glossaryCount, total)`. `BuildGlossaryItemsAsync(now, completions, ct)` query `db.GlossaryTermProgresses.AsNoTracking().Where(row => row.Rating == GlossaryTermRatings.NeedsPractice && row.RatedAt != null)`; for each row lookup term in `GlossaryCatalog.All` by exact id (skip missing), completion check source glossary itemKey termId + `ReviewQueueRules.IsFixedIntervalSuppressed(completion.CompletedAt, row.RatedAt!.Value, completion.NextReviewAt, now)`; create candidate dueAt `row.RatedAt.Value`, itemKey termId, `new ReviewItemView(SourceGlossary, termId, null,null,null,null, entry.Term, GlossaryDescription, dueAt, null,null,null,null)` (trailing optional quiz/prep default null); order by dueAt then itemKey ordinal. `CompleteAsync` switch add glossary -> `CompleteGlossaryAsync(canonicalKey, now, ct)`: catalog entry exact else NotFound; find user row `TermId == canonicalKey && Rating == NeedsPractice && RatedAt != null` (global filter) else NotFound; existing completion source glossary/key; if active suppression (`IsFixedIntervalSuppressed(completion.CompletedAt, row.RatedAt.Value, completion.NextReviewAt, now)`) return Ok(completion); else `UpsertAsync(completion, SourceGlossary, canonicalKey, now, now + WeakReviewInterval, ct)`; no modification to glossary row.
  - Ensure `ReviewSourceCounts` constructor call updates all compile points; tests existing web counts fixtures optional.
- [ ] **Step 4: Implement review web**:
  - `web/src/lib/review/types.ts`: `ReviewSourceCounts` add `glossary?: number`; `normalizeReviewQueue` `const glossary = toCount(rawCounts.glossary);` total `Math.max(learningPlan+quizMiss+drill+prepBank+glossary, items.length)`; counts includes glossary; sourceLabels add `glossary: "Glossary"`; formatReviewBreakdown append singular/plural after prepBank; `formatReviewDueLabel` include `glossary` in `Rated {date}` branch.
  - `ReviewQueueBoard`: for glossary item source in action row render `LinkButton` href `/glossary?practice=${encodeURIComponent(item.itemKey)}` outline size sm min-h-11 classes, `aria-label={`Practice term ${suffix}`}`, visible `Practice term`, alongside Mark reviewed. No change to recall card or completion.
  - `ReviewQueueCard` only uses shared labels/counts (no code change unless type property; verify preview source label).
- [ ] **Step 5: Run tests** backend filter + web `npx vitest run src/lib/review/types.test.ts src/components/review/review-queue-board.test.tsx src/components/review/review-queue-card.test.tsx src/components/review/review-recall-card.test.tsx`, `npx tsc --noEmit`.
- [ ] **Step 6: Commit** `git add` Task4 files `&& git commit -m "feat(review): add glossary recall source"`.

---

### Task 5: Web glossary progress types/client, page progress fetch, saved-only and practice UI

**Covers:** R3, R4, R6 (web tests)

**Files:**
- Modify: `web/src/lib/glossary/types.ts`
- Add: `web/src/lib/glossary/progress.ts`
- Add: `web/src/lib/glossary/practice.ts` (pure selection helper + tests)
- Add/modify tests: `web/src/lib/glossary/progress.test.ts`, `web/src/lib/glossary/practice.test.ts` (or combined), `web/src/lib/glossary/types.test.ts` if exists
- Modify: `web/src/app/(app)/glossary/page.tsx`
- Modify: `web/src/components/glossary/glossary-browser.tsx`
- Modify: `web/src/app/(app)/glossary/glossary-page.test.tsx`
- Modify: `web/src/components/glossary/glossary-browser.test.tsx`

- [ ] **Step 1: Write failing tests**:
  - `progress.test.ts`: `normalizeGlossaryProgress` valid rows/trims? rating/ratedAt/saved/updatedAt; skip malformed rows/duplicates first wins; `glossaryProgressLabel` exact; `loadGlossaryProgress` apiFetch GET and normalized; `saveGlossaryProgress` exact PUT URL/body/headers; validates response including `termId` mismatch throw `Error("Invalid glossary progress response.")`; invalid updatedAt/rating/saved/ratedAt throws.
  - `practice.test.ts`: pure `buildGlossaryPracticeSession(entries, progress, focusTermId?)` deterministic priority needs-practice by ratedAt asc then order -> unrated -> got-it, cap 8, filters passed entries, focus term first + up to 7 others, unknown focus ignored, empty returns [].
  - Page tests: mock `serverApiJson` + `serverApiJsonOrNull` (add mock). Existing glossary fetch tests updated path-based: glossary payload + progress payload `[{termId:"alpha-source", rating:"needs-practice", ratedAt:"...", saved:true, updatedAt:"..."}]`; assert page calls `/api/v1/glossary-progress`, passes normalized progress (e.g. browser renders progress text/Saved state); progress null/unavailable/non-array -> browser shows error/Retry state while entries still render; `?practice=alpha-source` passed as initial term and opens practice (assert term card visible), array first value; auth/not-ready handling from progress still redirects/connecting (serverApiJsonOrNull throws Unauthorized/NotReady). Existing tests preserved.
  - Browser tests:
    - Progress initial ready fixture (default `{}` existing tests pass unchanged; add new tests with progress prop): term articles show exact `Progress: Not practiced`/`Progress: Needs practice · Saved`/`Progress: Got it`; Save term/Saved button labels/aria-pressed; click save PUT exact body preserving current rating and updatedAt response updates state/label; pending disables; failure role alert `Couldn't update saved terms. Try again.` keeps state; `Saved only` toggle filters only saved entries, `aria-pressed`, included in filtersActive/Clear filters resets it, disabled when initialProgress null/error; progress error state shows `role=alert` `Couldn't load glossary progress. Try again.` + `Retry` (`aria-label="Retry glossary progress"`), loading `role=status` `Loading glossary progress.`; retry `loadGlossaryProgress` mock success -> ready controls enabled; entries still render/searchable; unknown progress term ids ignored.
    - Practice: click `Practice terms` builds session per helper visible entries/filters (needs-practice priority/ratedAt order etc), panel shows `Practice terms`, `Term 1 of N`, current term + aliases, definition/example not in DOM; buttons `Needs practice`/`Got it` disabled before reveal; `Reveal definition` shows definition/example and toggles Hide; rating buttons enabled after reveal, active rating toggled -> PUT `rating:null`/other preserving saved, pressed state/update progress; bookmark toggle preserves rating; pending/errors; `Next term` advances/resets reveal/error; last shows `Finish practice` closes panel/reset (no stuck term); `Exit practice` closes; empty visible entries shows `No terms match these practice filters.`; deep link `initialPracticeTermId` (initial progress ready) opens session with that term first; deep link with failing progress starts after Retry success; unknown term no auto-start; filters saved/profile/competency affect practice session; existing search/letter/hash/clear tests preserved (new buttons no collisions/scoped if needed).
- [ ] **Step 2: Run failing tests** targeted `npx vitest run src/lib/glossary/progress.test.ts src/lib/glossary/practice.test.ts "src/app/(app)/glossary/glossary-page.test.tsx" src/components/glossary/glossary-browser.test.tsx`.
- [ ] **Step 3: Implement types/progress/practice libs** per spec R3/R4:
  - types add types/`normalizeGlossaryProgress`/`glossaryProgressLabel`.
  - progress.ts `loadGlossaryProgress`/`saveGlossaryProgress` with validation and termId mismatch Error.
  - practice.ts pure `GLOSSARY_PRACTICE_SIZE = 8`, `buildGlossaryPracticeSession(entries, progress, focusTermId?)` with deterministic priority/order/focus first/cap; include rating sort key `needs-practice=0, null=1, got-it=2`; ratedAt missing last; preserve input order tie.
- [ ] **Step 4: Implement glossary page**:
  - Widen `searchParams` type to include `practice?: string | string[]`; parse first `practice` string trimmed/capped 200 as `initialPracticeTermId`.
  - Keep the progress fetch inside the existing outer `try` block that wraps glossary entries loading so Unauthorized/NotReady rethrows trigger the existing redirect/ConnectingShell catch. After entries are loaded/normalized: `let initialProgress: GlossaryProgress | null = null; try { const raw = await serverApiJsonOrNull<unknown>("/api/v1/glossary-progress"); initialProgress = Array.isArray(raw) ? normalizeGlossaryProgress(raw) : null; } catch (error) { if (error instanceof UnauthorizedError || error instanceof NotReadyError) throw error; initialProgress = null; }` (non-auth failures -> null; non-array -> null); pass `initialProgress`, `initialPracticeTermId` to `GlossaryBrowser`; existing entries behavior preserved.
- [ ] **Step 5: Implement browser UI/state**:
  - Props optional `initialProgress?: GlossaryProgress | null`, `initialPracticeTermId?: string | null`.
  - State init: progress `initialProgress === undefined ? {} : initialProgress`, progressState `initialProgress === null ? "error" : "ready"`; savedOnly false; pendingTermId/errorByTerm; practice state `session: GlossaryEntryView[] | null`, index, revealed, pending, error, pendingPracticeFocusRef; deep-link initial: if progress ready/undefined and initialPracticeTermId matches an entry id -> initial session = focus term first + up to 7 others via `buildGlossaryPracticeSession(entries, progress, initialPracticeTermId)`; if initialProgress null keep pending focus and on Retry success when entries include focus build session with focus first.
  - Retry progress handler calls `loadGlossaryProgress`, loading state, mounted/epoch guard, sets progress/ready or error (resets savedOnly false and disables it on error); when success and pending focus matches entry, start practice session with focus first.
  - `Saved only` button in controls row (visible `Saved only`, `aria-pressed`, min-h-11, `disabled={progressState !== "ready"}`); `filtersActive` includes savedOnly; `clearFilters` resets savedOnly false; `visibleEntries` applies savedOnly filter preserving existing search/profile/competency filter order/status copy.
  - Add `Practice terms` trigger button in controls row (visible `Practice terms`, `aria-label="Practice terms"`, outline, min-h-11, `disabled={progressState !== "ready"}` only — enabled when ready even if `visibleEntries` is empty so clicking opens the panel with `No terms match these practice filters.`); clicking sets session snapshot = `buildGlossaryPracticeSession(visibleEntries, progress)` (empty -> `[]`), index 0, revealed false, error null; clicking while a session exists restarts the snapshot from current visibleEntries. Deep-link focus: match `initialPracticeTermId` against all `entries`; if found, initial session = `[focusEntry, ...buildGlossaryPracticeSession(visibleEntries.filter(e => e.id !== focusEntry.id), progress).slice(0, 7)]` so focus is always first even if not in current visible filters and other terms come from eligible visible entries; if not found no auto-start. `buildGlossaryPracticeSession(entries, progress)` itself orders eligible entries needs-practice (ratedAt asc) -> unrated -> got-it, preserves input order ties, caps 8.
  - Term articles when progress ready: inline `<p className="text-xs text-text-muted">{`Progress: ${glossaryProgressLabel(entry.rating)}${entry.saved ? " · Saved" : ""}`}</p>` and article bookmark button visible `Save term`/`Saved`, `aria-pressed={entry.saved}`, `aria-label={`${entry.saved ? "Saved" : "Save term"} ${entry.term}`}`, min-h-11; click save preserving rating; pending disables that term's bookmark; scoped `role="alert"` `Couldn't update saved terms. Try again.` keeps state; unknown progress ids ignored.
  - Practice panel conditional when session !== null: `<section aria-label="Glossary practice">`; header `Practice terms`, progress `Term {index+1} of {session.length}`, `Exit practice` button resets session/index/revealed/error; if session empty shows `No terms match these practice filters.`; otherwise current term entry (id key): term heading, aliases line; `Reveal definition`/`Hide definition` button aria-label exact, definition/example not rendered before reveal; after reveal definition paragraph/example block; rating buttons `Needs practice`/`Got it` aria-label `${label} for ${term}`, pressed current rating, disabled `!revealed || progressState !== "ready" || pending`; click active -> null else value, PUT preserving `saved` via saveGlossaryProgress, update progress state; practice bookmark button visible `Save term`/`Saved`, `aria-label={`${saved ? "Saved" : "Save term"} in practice for ${term}`}` (distinct from article button to avoid accessible-name duplicates), toggles saved preserving rating; scoped error `role="alert"` `Couldn't save your rating. Try again.`/`Couldn't update saved terms. Try again.`; pending disables all practice buttons; `Next term` advances index and resets revealed/error; last term button label `Finish practice` closes/reset session exactly like `Exit practice`; updates reflect immediately inline list/articles.
  - Use pure `buildGlossaryPracticeSession` from `@/lib/glossary/practice`; no history/storage writes; existing search/letter/clear/hash/related behavior preserved.
- [ ] **Step 6: Run tests** targeted and `npx tsc --noEmit`; fix existing browser/page tests as needed preserving assertions.
- [ ] **Step 7: Commit** `git add` Task5 files `&& git commit -m "feat(glossary): add progress, saved filter and practice mode"`.

---

### Task 6: Docs, decision log, handoff row, e2e and full gates

**Covers:** R7, all requirements verification

**Files:**
- Modify: `docs/API_SPEC.md`
- Modify: `docs/DATABASE_SCHEMA.md`/`docs/database/schema.sql` (verify Task1 parity)
- Modify: `docs/SECURITY_PRIVACY.md`
- Modify: `GLOSSARY.md`
- Modify: `docs/DESIGN_SYSTEM.md`
- Modify: `docs/PRODUCT_SPEC.md`
- Modify: `docs/DECISION_LOG.md`
- Modify: `docs/ROADMAP.md`
- Modify: `docs/HANDOFF_TOP_10_LEARNING_FEATURES_ROUND_2.md`
- Add/update Playwright: `web/e2e/glossary-recall.spec.ts` (or extend existing glossary/accessibility spec) if stack available

- [ ] **Step 1: Update docs** per spec R7. Before writing, run an explicit prerequisite check on the current branch: confirm `docs/DECISION_LOG.md` contains D-112 with header 2.22.0, `docs/ROADMAP.md` contains Phase 24, and the handoff table contains the Order 5 / #4 Explain-it-back row. If any is missing, stop and coordinate/finish Order 5 first (do not assign its D-112/Phase 24/Order 5 ids to glossary); once present, derive the real next `D-` id / header version / `Phase` number / Order number from those files (expected D-113 / `2.22.0`->`2.23.0` / Phase 25 / Order 6 only when Order 5 is fully landed). Update `docs/API_SPEC.md` (endpoints/contracts/validation/no-store/review source/Rated/Practice term), verify schema 2.7 docs from Task 1, `docs/SECURITY_PRIVACY.md` (new user data/export raw rows/order/no AI/consent/logging), `GLOSSARY.md` (add `Glossary Term Progress` + update Glossary/Today's Review/Review Completion), `docs/DESIGN_SYSTEM.md` (Glossary progress/saved-only/practice UI + Review glossary source/link/counts/Rated label), `docs/PRODUCT_SPEC.md` (Glossary/Today's Review/acceptance), `docs/DECISION_LOG.md` (new D entry next id; bump current header version/date 22 December 2026), `docs/ROADMAP.md` (new Phase after current last before `## Later (not MVP)`), and handoff `Delivery status (Round 2)` row with real spec/plan rounds read from git log, real commits/gates and review pending (exact next Order/#6 if prerequisite landed; do not overwrite other features' rows).
- [ ] **Step 2: Add/update Playwright e2e**: new `web/e2e/glossary-recall.spec.ts` or extend existing glossary flow asserting `/glossary` saved-only filter hides unsaved terms, practice panel hides definition until reveal and rates a term, and `/review` glossary item `Practice term` navigates to `/glossary?practice={termId}` opening practice with term. Run targeted spec if local stack available (pre-existing 600/min limiter caveat: rerun full/target with `RateLimiting__Fallback__PermitLimit=100000` supplied to `e2e-up.ps1`); if stack unavailable/flake 429 prevents run, record exact reason/caveat in handoff row (do not claim pass without output).
- [ ] **Step 3: Full gates**:
  - Root `dotnet test -v:q` (~17 min; wait for completion notification and capture exact summary/exit code; never invent), `node --test scripts/replay-tombstones.test.mjs`, `node web/scripts/validate-content.mjs` (content unchanged; confirm 0 errors/warnings if run), `node web/scripts/verify-snippets.mjs` if relevant unchanged.
  - From `web/`: `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`.
  - Verify `rg -n "glossary_term_progress|ck_review_completions_source" src docs/database/schema.sql` matches migration/config/snapshot; `rg -n "correctOptionIndex|explanation" src/InterviewCoach.Application/Glossary` none; no new AI calls/packages; migration only table+constraint; old check restored in Down.
- [ ] **Step 4: Commit** `git add` docs/e2e files `&& git commit -m "docs(glossary): document glossary recall and saved terms"`; add small `docs:` follow-up if handoff row needs docs commit hash.
