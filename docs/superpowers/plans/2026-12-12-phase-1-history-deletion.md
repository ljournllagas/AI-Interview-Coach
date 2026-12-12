# Phase 1 · Piece 6 — History, Deletion and Comparable Interviews Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first — it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Interview history, per-item and all-data deletion with R2 tombstones and re-auth, and Comparable Interviews in the report.

**Architecture:** Activate `deletion_tombstones`, add `IDocumentStorage.WriteAsync` (with in-memory failure hooks), and a `DeletionService` that validates → writes tombstone → deletes R2 objects → deletes rows. History reuses `GET /interviews` with filters and snapshotted profile names; comparables are computed at report read time. Web adds `/interviews`, delete dialogs and the re-auth recovery.

**Tech Stack:** .NET 10, EF Core 10, xUnit v3 + Testcontainers, Next.js 16, Vitest/RTL.

**Spec:** `docs/superpowers/specs/2026-12-12-phase-1-history-deletion-design.md`

**Branch:** phase-1-history-deletion (from main) — final review MERGE_BASE: git merge-base main HEAD (if origin/main exists and main is behind it, use origin/main)

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says — append or strike, confirmed with the user — and commit as `spec(phase-1-history-deletion): rulings reconciled — <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with the full "Rulings I made" list in the commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- **Tombstone keys:** `deletion-ledger/YYYY/MM/<segment>/<id>.json` (UTC) where segment is `interviews`, `job-descriptions`, `resumes`, `all`; the stored `entity_type` is the separate singular value `interview`, `job_description`, `resume`, `all`. Body `{ entityType, entityId, deletedAt }`, `application/json`.
- **Order:** validate (404/409/400) → tombstone R2 write → R2 object deletes → DB transaction (deletes + tombstone row + audit). Rejections write nothing. Tombstone row upsert is idempotent.
- **Errors:** `INTERVIEW_NOT_CLOSED` 409 "Finish or abandon the interview first."; `DOCUMENT_IN_USE` 409 "This document is used by an interview."; `CONFIRMATION_REQUIRED` 400 "Type DELETE to confirm."; `REAUTH_REQUIRED` 403 "Sign in again to continue."; `DELETION_TOMBSTONE_FAILED` 502 "Couldn't record the deletion. Try again."; `DELETION_STORAGE_FAILED` 502 "Couldn't delete the files. Try again.".
- **Re-auth:** every DELETE route requires `issued_at` within 15 minutes.
- **History:** `GET /interviews?status=all|ended|abandoned|expired&careerProfileKey=`; one row per Interview; `closedAt = endedAt ?? abandonedAt ?? expiredAt`; `reportStatus` = latest version status or null; display name from `career_profile_versions.display_name`.
- **Comparables:** ended, same profile key/target level/rubric version, `mode=interview`, exclude `ai_assessed`, latest completed report per Interview, newest 10 by `endedAt`; `[]` unless the current report's latest status is `completed`; Learning/AI-assessed current → `[]`.
- **Keeps:** `ai_usage_ledger` (release reservations first), `audit_events`, `deletion_tombstones`, `data_protection_keys`, all `skill_catalog`, career-profile data.
- **All-data:** empties the Developer Profile in place; resets settings; consent all-null; wrong confirm writes nothing; full page load after success.
- **Privacy:** tombstone/audit ids only; delete failure logs one fixed message without key or exception payload.
- **Test commands:** `dotnet test .`; web `npx vitest run`, `npx tsc --noEmit`, `npx eslint .`.

---

### Task 1: Tombstones, storage write, migration

**Covers:** R1

**Files:**
- Create: `src/InterviewCoach.Domain/Deletion/DeletionTombstone.cs`, `src/InterviewCoach.Infrastructure/Persistence/Configurations/DeletionTombstoneConfiguration.cs`
- Modify: `src/InterviewCoach.Application/Documents/IDocumentStorage.cs`, `Infrastructure/Documents/R2DocumentStorage.cs`, `Persistence/AppDbContext.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Infrastructure/InMemoryDocumentStorage.cs` (`WriteAsync`, `FailWrites`, `FailDeletes`), `Documents/ResumeUploadTests.cs` (`BarrierStorage` method), `Persistence/InitialMigrationTests.cs`
- Create: migration `Persistence/Migrations/<timestamp>_DeletionTombstones.cs`
- Modify: `docs/database/schema.sql`, `docs/DATABASE_SCHEMA.md` (§2/§5/§8)
- Test: `tests/InterviewCoach.IntegrationTests/Persistence/DeletionTombstoneMigrationTests.cs`, `UnitTests/Documents/DeletionTombstoneTests.cs`

**Interfaces:**
- `DeletionTombstone { Guid Id; string EntityType; string EntityId; DateTimeOffset DeletedAt; string? R2LedgerKey; }`; `AppDbContext.DeletionTombstones`.
- `IDocumentStorage.WriteAsync(string key, byte[] content, string contentType, CancellationToken ct)`.
- In-memory: `HashSet<string> FailWrites`, `HashSet<string> FailDeletes` (empty set = none; a boolean `FailAll` option is acceptable if both tests can name a key).
- `DeletionTombstoneWriter` (Task 2) builds the key; Task 1 only the entity/storage.

- [ ] **Step 1:** failing migration test (columns, unique `(entity_type, entity_id)`, no status check needed) + `InitialMigrationTests` list.
- [ ] **Step 2:** run the filter → FAIL.
- [ ] **Step 3:** implement entity/config/migration (`dotnet ef migrations add DeletionTombstones -o Persistence/Migrations -p src/InterviewCoach.Infrastructure -s src/InterviewCoach.Api`), storage methods, fake hooks, `BarrierStorage`, docs.
- [ ] **Step 4:** run migration + document tests → PASS.
- [ ] **Step 5:** commit `feat(deletion): tombstone schema, storage write and failure hooks (R1)`.

---

### Task 2: Deletion service, re-auth, audit and routes

**Covers:** R2, R3, R4, R5, R8 (API), R10, R11 (errors)

**Files:**
- Create: `src/InterviewCoach.Application/Deletion/DeletionContracts.cs`
- Create: `src/InterviewCoach.Infrastructure/Deletion/{DeletionService.cs, DeletionTombstoneWriter.cs}`
- Create: `src/InterviewCoach.Api/Security/RecentSignIn.cs` (endpoint filter)
- Create: `src/InterviewCoach.Api/Endpoints/DeletionEndpoints.cs` (the `/api/v1/data` route)
- Modify: `src/InterviewCoach.Api/Endpoints/{InterviewEndpoints.cs, JobDescriptionEndpoints.cs, ResumeEndpoints.cs}`, `Program.cs`, `Infrastructure/DependencyInjection.cs`, `src/InterviewCoach.Api/Auth/TestAuthHandler.cs` (honour an `X-Test-Issued-At` header)
- Create: `src/InterviewCoach.Application/Deletion/DeletionErrors.cs` (all four new codes)
- Test: `tests/InterviewCoach.IntegrationTests/Deletion/{InterviewDeletionTests.cs, DocumentDeletionTests.cs, AllDataDeletionTests.cs, RecentSignInTests.cs}`

**Interfaces:**
- `DeletionService` methods `Task<DocumentOutcome<bool>> DeleteInterviewAsync(Guid id, ct)`, `DeleteJobDescriptionAsync(Guid id, ct)`, `DeleteResumeAsync(Guid id, ct)`, `DeleteAllAsync(ct)`.
- `DeletionTombstoneWriter.WriteAsync(string segment, string entityType, string entityId, ct)` returns `(Guid tombstoneId, string key)`; it writes only the R2 object — the DB row is inserted by `DeletionService` inside the delete transaction.
- `RecentSignIn.Filter` reads `SignInDecision.IssuedAtClaim`; older than 15 min → 403 `REAUTH_REQUIRED`.
- Tests sign in normally and send `X-Test-Issued-At` (a test-only header handled by `TestAuthHandler`) to mint an old `issued_at`; production ignores the header.
- Audit codes `interview.deleted`, `document.deleted`, `data.deleted`.

- [ ] **Step 1:** failing tests per R12: tombstone success at the dated typed key; rejection writes zero rows/objects; re-auth via an old `X-Test-Issued-At`; the sweep runs before the status check; closed/open/404; a repeated delete is 404 with exactly one tombstone row/object; **resume** objects+versions+cache (JD has no R2 object, only versions+cache); in-use 409; FailWrites/FailDeletes pairings; all-data (profile empty, settings reset, open interview reservations released, keeps, confirm).
- [ ] **Step 2:** run `--filter "FullyQualifiedName~Deletion|FullyQualifiedName~RecentSignIn"` → FAIL.
- [ ] **Step 3:** implement the writer/service/filter/routes/DI; `DeleteInterviewAsync` runs `InterviewSweep.RunAsync` before its status check.
- [ ] **Step 4:** run filter, then `dotnet test .` → PASS.
- [ ] **Step 5:** update `docs/API_SPEC.md` §5/§6/§7/§9/§11.
- [ ] **Step 6:** commit `feat(deletion): tombstones, re-auth and delete routes (R2-R5)`.

---

### Task 3: History API and comparable interviews

**Covers:** R6, R9

**Files:**
- Modify: `src/InterviewCoach.Application/Interviews/InterviewContracts.cs` (`InterviewHistoryItem`), `Infrastructure/Interviews/InterviewService.cs` (List), `ReportContracts.cs` (`ComparableInterview`), `Infrastructure/Interviews/ReportService.cs`
- Create: `src/InterviewCoach.Application/Interviews/ComparableRules.cs` (pure selection helper)
- Modify: `src/InterviewCoach.Api/Endpoints/InterviewEndpoints.cs`
- Test: `UnitTests/Interviews/ComparableRulesTests.cs`, `IntegrationTests/Interviews/{HistoryTests.cs, ComparableTests.cs}`

**Interfaces:**
- `InterviewHistoryItem(Guid Id, string Status, string CareerProfileKey, string CareerProfileDisplayName, string TargetLevel, string Mode, string Channel, int DurationLimitMinutes, int ActiveSeconds, DateTimeOffset? ClosedAt, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, string? ReportStatus)`.
- `ComparableInterview(Guid InterviewId, DateTimeOffset EndedAt, decimal Overall)`; `ReportView` gains `IReadOnlyList<ComparableInterview> Comparable`.
- `ComparableCandidate(Guid InterviewId, string CareerProfileKey, string TargetLevel, string RubricVersion, string Mode, DateTimeOffset EndedAt, int ReportVersion, string ReportStatus, decimal? Overall)`; `ComparableRules.Select(currentInterviewId, string careerProfileKey, string targetLevel, string rubricVersion, bool currentCompleted, IReadOnlyList<ComparableCandidate> candidates)` filters profile/level/rubric/mode/current, keeps each Interview's latest completed version, sorts by `EndedAt` desc, takes 10. `ReportService` supplies candidates from a DB query; the unit test calls the pure helper.

- [ ] **Step 1:** failing tests: history filters/one row/closedAt/null status/open rows/version display name; comparable selection/collapse/gate/empty for learning+AI-assessed.
- [ ] **Step 2:** run filters → FAIL.
- [ ] **Step 3:** implement.
- [ ] **Step 4:** run filters, `dotnet test .` → PASS.
- [ ] **Step 5:** update API_SPEC §7; commit `feat(history): filtered history and comparable interviews (R6, R9)`.

---

### Task 4: Web history

**Covers:** R7

**Files:**
- Create: `web/src/app/(app)/interviews/page.tsx`, `web/src/components/interviews/history-list.tsx`, `history-list.test.tsx`
- Modify: `web/src/components/app-shell/sidebar.tsx` (+test), `web/src/lib/interviews/types.ts` (`InterviewHistoryItem`, `ComparableInterview`), `web/src/components/interviews/report-view.tsx` (+test)

**Interfaces:** server page fetches unfiltered history for filter options and filtered rows; rows link to `/interviews/[id]`; date `closedAt ?? createdAt` in `Asia/Manila`; nav "Interviews"; report renders comparables with caveat.

- [ ] **Step 1:** failing tests: list/status filter/options independent of filter/links/date/nav; comparable list + caveat + hidden for learning/AI-assessed.
- [ ] **Step 2:** run web tests → FAIL; implement; run all web gates.
- [ ] **Step 3:** commit `feat(web): interview history and comparable report list (R7)`.

---

### Task 5: Web deletion and re-auth recovery

**Covers:** R8 (web), R10

**Files:**
- Create: `web/src/components/deletion/{delete-dialog.tsx, delete-all-data.tsx}`
- Modify: `interview-room.tsx`, `job-description-detail.tsx`, `resume-detail.tsx`, `settings/page.tsx`, web types
- Test: room/document/settings tests

**Interfaces:** dialogs with "Delete"/"Cancel"; all-data body and DELETE typing; 403 `REAUTH_REQUIRED` shows the message + `/signin?returnUrl=` link; 404 after confirm navigates; all-data full reload.

- [ ] **Step 1:** failing tests (cancel no request, confirm request+nav, reauth copy/link, all-data reload).
- [ ] **Step 2:** implement; run `npx vitest run`, tsc, eslint.
- [ ] **Step 3:** commit `feat(web): deletion dialogs and re-auth recovery (R8)`.

---

### Task 6: Docs and full gates

**Covers:** R11

**Files:** `docs/API_SPEC.md` §1/§2/§3/§4/§5/§6/§7/§9/§11, `docs/SECURITY_PRIVACY.md`, `docs/DEPLOYMENT_OPERATIONS.md`, `docs/TECHNICAL_ARCHITECTURE.md`, `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, `GLOSSARY.md`

- [ ] **Step 1:** reconcile re-auth, tombstones, deletion routes/errors, history shape, bootstrap reset, API §4 version route deferred, history location, dated ledger layout, all-data keeps.
- [ ] **Step 2:** run `dotnet test .`, web `npx vitest run`, `npx tsc --noEmit`, `npx eslint .`; report counts.
- [ ] **Step 3:** commit `docs(deletion): API, security and operations reconciled (R11)`.

---

## Review Focus

1. **Tombstone before data, after validation.** Rejections write nothing; accepted deletes write one object/row. Task 2 `rejections_write_no_tombstone`.
2. **No silent R2 residue.** Object deletion failure aborts with `DELETION_STORAGE_FAILED`; Task 2 `FailDeletes` resume/all-data tests.
3. **Copy-on-write survives shared versions.** Deleting one Interview does not clear `used_at` on a version another Interview still references. Task 2 `two_interviews_share_a_version_then_one_is_deleted`.
4. **One history row per retried Interview.** Latest report version only. Task 3 `history_one_row_per_retried_interview`.
5. **Comparable gates.** Latest completed per Interview, current completed, learning/AI-assessed `[]`. Task 3 unit + integration.

