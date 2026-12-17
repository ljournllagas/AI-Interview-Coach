# Phase 4 — Hardening and Production Readiness Implementation Plan

**Spec:** `docs/superpowers/specs/2026-12-17-phase-4-hardening-design.md`
**Branch:** phase-4-hardening (from main) — final review MERGE_BASE: git merge-base main HEAD
> **For agentic workers:** Execute tasks in order, one commit per task, and keep every commit's tests in the same commit. In a new session, invoke /planning first — it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Deliver Phase 4: weekly validated PostgreSQL backup to R2 with alerting, executable idempotent tombstone replay and restore runbook/drill checklist, security headers/CSP and document prompt fence hardening with OWASP tests, deterministic Playwright critical-flow/accessibility/responsive coverage with local-stack isolation and CI, on-demand health check and rollback documentation, and an independent UI/UX audit that reaches at least 9.5/10.

**Architecture:** Keep existing Clean Architecture projects and Next.js/OpenNext app. Add operational scripts/workflows, one API security-headers middleware, one Testing-only storage/reset hook, web proxy security headers, Playwright specs/helpers, and docs. No schema migration, new runtime dependency, consent version change or AI budget behavior change.

**Tech Stack:** .NET 10/C# 14, xUnit v3/WebApplicationFactory/Testcontainers, Node 24 (Node test runner, Playwright, Next.js), Bash/PowerShell ops scripts, GitHub Actions, PostgreSQL 17.

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says — append or strike, confirmed with the user — and commit as `spec(phase-4-hardening): rulings reconciled — <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with the full "Rulings I made" list in the commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global constraints

- Work only on `phase-4-hardening`; do not push, deploy or touch production resources. Use existing patterns and modern C# conventions (file-scoped namespaces, sealed classes, records, primary constructors, Async suffix, CancellationToken propagation). No AI attribution, no workflow/spec references in code, commits, tests or test data.
- No new runtime dependency, no migration/schema change, no AI consent version bump. Do not expose credentials, connection URLs, tokens, prompts or user content in logs/output/workflow summaries.
- Keep existing behavior green; run the focused tests named in the task plus `dotnet build` / web tests as relevant; task 10 runs the full gates.
- Commit each task with a one-line imperative subject <=72 chars; fixes on committed work use `git commit --fixup=<hash>`.

### Task 1: Weekly backup script, test and workflow

**Covers:** R2
**Files:**
- Create: `scripts/backup-database.sh`, `scripts/backup-database.test.sh`, `.github/workflows/backup.yml`
- Modify: `docs/setup/foundation-setup.md` (§2 lifecycle rule, §8 secrets), `docs/DEPLOYMENT_OPERATIONS.md` (§5/§6/§8 backup behavior; replay details remain task 3)
- Test: `scripts/backup-database.test.sh`

**Interfaces:**
- `scripts/backup-database.sh` env: `NEON_DIRECT_URL`, `R2_ACCOUNT_ID`, `R2_BUCKET`, `AWS_ACCESS_KEY_ID`, `AWS_SECRET_ACCESS_KEY`, `AWS_DEFAULT_REGION=auto`; commands from `PATH`: `pg_dump`, `pg_restore`, `aws`. Temp dir via `mktemp -d` with trap cleanup, `umask 077`, `set -euo pipefail`, no `set -x`. Dump file name `$stamp.dump`; object key `backups/postgres/${stamp:0:4}/${stamp:4:2}/${stamp}.dump` where `stamp` is UTC `YYYYMMDDTHHMMSSZ`. Commands: `pg_dump --format=custom --no-owner --no-privileges --file "$dump" --dbname "$NEON_DIRECT_URL"`, `pg_restore --list "$dump" >/dev/null` plus non-empty file check, `aws s3 cp "$dump" "s3://$R2_BUCKET/$key" --endpoint-url "https://$R2_ACCOUNT_ID.r2.cloudflarestorage.com" --region auto --only-show-errors`, `aws s3api head-object --bucket "$R2_BUCKET" --key "$key" --endpoint-url "https://$R2_ACCOUNT_ID.r2.cloudflarestorage.com" --region auto --query ContentLength --output text` compared to `wc -c < "$dump" | tr -d ' '`. Error messages name the stage only (no command output/URL/secret); success prints `Backup uploaded: s3://$R2_BUCKET/$key ($bytes bytes)` or equivalent non-secret line.
- `.github/workflows/backup.yml`: `on: schedule` cron `0 3 * * 0` and `workflow_dispatch`; `permissions: {contents: read, issues: write}`; `concurrency: {group: weekly-backup, cancel-in-progress: false}`; job `ubuntu-latest`, `timeout-minutes: 30`. Steps: checkout; check required secrets (`NEON_DIRECT_URL`, `R2__ACCOUNTID`, `R2__BUCKET`, `BACKUP_R2_ACCESS_KEY_ID`, `BACKUP_R2_SECRET_ACCESS_KEY`) and fail naming only missing names; install PostgreSQL 17 client via PGDG apt repo (`postgresql-client-17`); run script with mapped env (`R2_ACCOUNT_ID: ${{ secrets.R2__ACCOUNTID }}`, `R2_BUCKET: ${{ secrets.R2__BUCKET }}`, `AWS_ACCESS_KEY_ID: ${{ secrets.BACKUP_R2_ACCESS_KEY_ID }}`, `AWS_SECRET_ACCESS_KEY: ${{ secrets.BACKUP_R2_SECRET_ACCESS_KEY }}`, `AWS_DEFAULT_REGION: auto`); upload summary/key on success; on failure create/comment open GitHub issue titled including `[backup] Weekly backup failed` via `gh` with `GH_TOKEN: ${{ github.token }}` body only run URL/ref/failure stage; on success comment and close any open matching issue. Keep script failure separate from alert step so alert never masks stage details.
- `scripts/backup-database.test.sh`: `set -euo pipefail`, temp dir + trap, creates fake `pg_dump`/`pg_restore`/`aws` executables, prepends to `PATH`, runs script with test env, covers (a) success with expected key/endpoint/region/size check and no URL/credentials in stdout/stderr, (b) failing `pg_restore --list` no upload, (c) empty dump failure, (d) remote size mismatch non-zero; every case asserts no env URL/credentials in stdout or stderr; exits non-zero on assertion failure. Make executable bits (`chmod +x`) where the repo tracks them.
- Docs: `foundation-setup.md` §2 add lifecycle rule for prefix `backups/postgres/` expire 30 days; §8 add owner steps for `NEON_DIRECT_URL` and dedicated backup R2 token secrets `BACKUP_R2_ACCESS_KEY_ID`/`BACKUP_R2_SECRET_ACCESS_KEY` (object read/write scoped to bucket); `DEPLOYMENT_OPERATIONS.md` update §6 workflow list and backup description (schedule Sunday 03:00 UTC, custom dump, validation, key layout, size verification, issue alerts, dedicated credential).

**Steps:**
- [ ] Write `scripts/backup-database.test.sh` and script test-first (run `bash scripts/backup-database.test.sh`, expect fail).
- [ ] Implement `scripts/backup-database.sh`; rerun test to pass; manually check `bash -n` both.
- [ ] Add `.github/workflows/backup.yml`; validate workflow YAML structure by inspection (`actionlint` not required) and ensure no secret values printed.
- [ ] Update docs; confirm `git diff --check`.
- [ ] Commit `feat(ops): add weekly validated backup workflow`.

### Task 2: Tombstone replay script and ops-scripts CI job

**Covers:** R3, R2 (CI), R11 partial
**Files:**
- Create: `scripts/replay-tombstones.mjs`, `scripts/replay-tombstones.test.mjs`
- Modify: `.github/workflows/ci.yml` (add `ops-scripts` job)
- Test: `scripts/replay-tombstones.test.mjs`

**Interfaces:**
- `replay-tombstones.mjs` ESM Node 24, exported pure/planner helpers for tests (`parseArgs`, `validateTombstone`, `validateLedgerKey`, `validateResumeKey`, `selectTombstones`, `planReplay`, `buildReplaySql` or equivalent) and injection point for command runner/read-only DB queries; guard CLI with `import.meta.url` check so importing tests does not execute.
- CLI synopsis `node scripts/replay-tombstones.mjs --backup-time <ISO-8601 UTC> [--dry-run] [--prune-orphan-resumes]`; require `--backup-time` valid ISO with `Z`/offset normalized UTC; required env `DATABASE_URL`, `R2_ACCOUNT_ID`, `R2_BUCKET`, `AWS_ACCESS_KEY_ID`, `AWS_SECRET_ACCESS_KEY`; pass `--region auto --endpoint-url https://$R2_ACCOUNT_ID.r2.cloudflarestorage.com` on every `aws s3api list-objects-v2`, `aws s3 cp`, `aws s3 rm`. Pagination via `NextContinuationToken`; no tombstones under prefix is successful no-op (exit 0). Fail before any write on malformed JSON, missing/invalid fields, unsupported entityType, invalid UUID, invalid object key layout `^deletion-ledger/\d{4}/\d{2}/(interviews|job-descriptions|resumes|all)/[0-9a-f-]{36}\.json$` matching type segment, invalid resume key layout `^resumes/[0-9a-f-]{36}/[0-9a-f-]{36}\.(pdf|docx)$`.
- Selection: `deletedAt` parsed as instant, strictly `> backupTime`; deterministic order: `all` reset first (once; still mirror every replayed tombstone row/audit? Define: for the earliest/all tombstones, mirror all replayed tombstones; run one data reset), then individuals by `deletedAt` ascending, type rank `interview` before `job_description`/`resume`.
- SQL via `psql "$DATABASE_URL" --single-transaction -v ON_ERROR_STOP=1 -At` (for queries `-At`; for writes no `-At` needed), values only validated; use `psql -v` vars or strictly validated literals. `all` reset executes: release held reservations referenced by interviews (update `reservation_status='released'`, `actual_cost_php` = sum of that interview's `interview:<id>:turn:%`, `eval:%`, `report:%`, `live:%` estimated_cost_php or 0, `reconciled_at=now()`; mirror `UsageLedger.ReleaseAsync`), delete `practice_drills`, `prep_briefs`, `skill_assessments`, `coding_attempts`, `learning_recommendation_sources`, `learning_recommendations`, `interviews`, `job_descriptions`, `resumes`, `document_analysis_cache`, reset `developer_profile` fields and `app_settings` fields exactly like `DeletionService.DeleteAllAsync`, retain `skill_catalog`/career-profile reference tables/`audit_events`/`data_protection_keys`/`deletion_tombstones`; individual interview deletes row and clears `used_at` on job/resume versions no longer referenced by another interview (after delete), individual job/resume purges matching `document_analysis_cache` rows then deletes row. For every replayed tombstone insert `deletion_tombstones` `ON CONFLICT (entity_type, entity_id) DO NOTHING` with ledger key and insert matching audit event only if inserted (CTE `RETURNING`/`EXISTS`), so rerun leaves one tombstone + one audit per tombstone. Audit event types: `all` -> `data.deleted` subject `all`/all id; `interview` -> `interview.deleted` subject `interview`/id; `job_description`/`resume` -> `document.deleted` subject type/id; `created_at`/metadata consistent (id-only/no content, metadata `'{}'::jsonb`).
- Resume R2 deletion before DB transaction: query `SELECT r2_object_key FROM resume_versions WHERE resume_id = '<uuid>'` (validated), for each key validate layout then `aws s3 rm s3://$R2_BUCKET/<key> --endpoint-url ... --region auto --only-show-errors`; any failure exit non-zero before psql writes; for `all`, delete every backup-referenced resume object key. With `--prune-orphan-resumes` after DB commit: list all objects prefix `resumes/` (paginated), query restored `resume_versions.r2_object_key`, compare; orphans not referenced and validated by regex; delete via aws; dry-run reports planned orphans using post-replay projected refs (exclude rows deleted by tombstones/the `all` reset) without deleting. `--dry-run` performs only reads (list/read tombstones, read-only psql SELECTs) and outputs planned actions/ids/keys/counts, never secrets/URLs.
- `.github/workflows/ci.yml`: add `ops-scripts` job on `ubuntu-latest`, `actions/checkout@v4`, `actions/setup-node@v4` Node 24, run `bash scripts/backup-database.test.sh` and `node --test scripts/replay-tombstones.test.mjs`.

**Steps:**
- [ ] Write tests first covering spec R3 list: older/equal ignored incl offset timestamp instant comparison; empty prefix no-op; `all` reset plan + exact reservation accounting SQL; individual plans incl `used_at` clear/cache purge; malformed/invalid inputs fail before writes; dry-run no writes (read-only SELECT okay); resume keys deletion before DB tx + key layout rejection; R2 delete failure leaves DB untouched; interview+document overlapping timestamps order; rerun idempotent tombstone+audit SQL; SQL only validated values; `--prune-orphan-resumes` selection/dry-run/projected refs/key rejection/R2 failure. Run `node --test scripts/replay-tombstones.test.mjs`, expect fail.
- [ ] Implement script; test passes; manually run `node scripts/replay-tombstones.mjs --help` or invalid args check exit behavior.
- [ ] Add CI job; verify YAML.
- [ ] Commit `feat(ops): add idempotent tombstone replay script`.

### Task 3: Restore runbook, restore drill checklist and storage layout docs

**Covers:** R4, R3 docs, R11 partial
**Files:**
- Create: `docs/runbooks/restore-drill.md`
- Modify: `docs/DEPLOYMENT_OPERATIONS.md` (§5 R2 structure/expiration wording, §9 Database restore exact commands/order, RPO/RTO exact wording, `--prune-orphan-resumes`, post-backup upload data-loss note), `docs/TECHNICAL_ARCHITECTURE.md` (R2 layout `documents/` → `resumes/`), `docs/SECURITY_PRIVACY.md` only backup credential wording if needed, `docs/setup/foundation-setup.md` if not complete in task 1
- Test: docs consistency review (`rg "documents/resumes|Do not expire .*documents/" docs` no stale references)

**Steps:**
- [ ] Update `DEPLOYMENT_OPERATIONS.md` §5 to actual `resumes/<resume-id>/<version-id>.<pdf|docx>` and expiration wording `resumes/` (plus `backups/postgres/` 30 days, ledger retention). Update `TECHNICAL_ARCHITECTURE.md` layout.
- [ ] Rewrite §9 Database restore steps with exact commands using `scripts/replay-tombstones.mjs --backup-time <dump timestamp from filename UTC>` (dry-run then execute, then `--prune-orphan-resumes`), restore to clean Neon branch/DB with `pg_restore`, verification queries, accepted post-backup upload data-loss window, RPO wording "up to 7 days between scheduled backups, plus the time since the last successful run", RTO "target to be measured at the first restore drill", and note no claim of measured RTO.
- [ ] Create `docs/runbooks/restore-drill.md`: six-month cadence with owner/date fields, preconditions, backup selection/validation, restore, replay (dry-run then apply, prune orphans), verification SQL/checks (row counts, latest interview timestamp, deletion tombstone expectations including `all` reset retention of reference/audit tables, R2 references), health/smoke checks (`/health/ready`, sign-in/read/write), measured RPO/RTO blanks, sign-off table, follow-up actions. Do not mark a drill as executed.
- [ ] Check stale references `rg "documents/resumes|documents/\`|Do not expire.*documents" docs` and update remaining wording (`docs/configuration/appsettings.Example.json` R2.DocumentPrefix optional cleanup if present).
- [ ] Commit `docs(ops): add restore runbook and drill checklist`.

### Task 4: Security headers, CSP and document prompt fence hardening

**Covers:** R5, R6 partial
**Files:**
- Create: `src/InterviewCoach.Api/Security/SecurityHeaders.cs`, `tests/InterviewCoach.UnitTests/Security/SecurityHeadersTests.cs`, `tests/InterviewCoach.IntegrationTests/Security/SecurityHeadersTests.cs`
- Modify: `src/InterviewCoach.Api/Program.cs`, `web/src/proxy.ts`, `web/src/proxy.test.ts`, `src/InterviewCoach.Infrastructure/Documents/Analysis/DocumentPrompts.cs`, `tests/InterviewCoach.UnitTests/Documents/DocumentPromptsTests.cs`, `docs/DATABASE_SCHEMA.md`, `docs/AI_INTEGRATION.md` if they state current `jd-analysis-1`/`resume-analysis-1` current versions, `tests/InterviewCoach.UnitTests/Interviews/ReportPromptsTests.cs` and `tests/InterviewCoach.UnitTests/Interviews/VoiceSummaryTests.cs` only to add missing marker-stripping assertions if absent
- Test: unit + integration security headers tests, `DocumentPromptsTests`, existing prompt tests, `web/src/proxy.test.ts`

**Interfaces:**
- `SecurityHeaders` API middleware: set `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, `Permissions-Policy: camera=(), microphone=(), geolocation=()`, `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'` on every response; add `Strict-Transport-Security: max-age=31536000; includeSubDomains` only when host environment is Production; expose static pure helper (e.g. `Apply(IHeaderDictionary headers, bool includeHsts)`) for unit test; register before `UseOriginLock` in `Program.cs`. Test: Testing host `/health/live` (200), `/api/v1/bootstrap` (401), origin-lock 403 all have headers and no HSTS; unit helper includeHsts true/false; production host or helper asserts HSTS.
- `web/src/proxy.ts`: set response headers on `NextResponse.next({ request: { headers } })`: `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, `Permissions-Policy: camera=(), microphone=(self), geolocation=()`, `Content-Security-Policy` = `default-src 'self'; base-uri 'self'; object-src 'none'; frame-ancestors 'none'; form-action 'self'; img-src 'self' data: blob:; font-src 'self' data:; style-src 'self' 'unsafe-inline'; script-src 'self' 'unsafe-inline' 'unsafe-eval'; worker-src 'self' blob:; connect-src 'self' https://generativelanguage.googleapis.com wss://generativelanguage.googleapis.com https://*.r2.cloudflarestorage.com` plus ` ws://localhost:3000` in connect-src only when `process.env.NODE_ENV === "development"`; HSTS header only when `NODE_ENV === "production"`. Update `web/src/proxy.test.ts` to assert headers, CSP directives, dev ws presence/absence as testable, HSTS absent in test env.
- `DocumentPrompts`: add `Safe(value)` replacing both `----- BEGIN DOCUMENT -----` and `----- END DOCUMENT -----` with `[data marker removed]`; wrap text with `Safe(text)`. Bump constants to `jd-analysis-2`, `resume-analysis-2`. Update `DocumentPromptsTests` with exact one begin/end fence + marker removal + version constants + untrusted system instruction. Keep other prompt tests green; add marker stripping assertions where missing (`ReportPromptsTests` turn question/answer with end marker yields one end fence; `VoiceSummaryTests` maybe existing markers test already covers — add if absent).
- Docs: update current prompt version references in `docs/DATABASE_SCHEMA.md` and `docs/AI_INTEGRATION.md`; historical fixtures/plans can retain old literals as historical rows (no need rewrite integration fixture inserted PromptVersion values), only docs stating current values.

**Steps:**
- [ ] Write failing transform tests (`DocumentPromptsTests`, `SecurityHeadersTests`, `web/src/proxy.test.ts` additions) first; run focused tests expect fail.
- [ ] Implement API middleware + Program registration; run `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~SecurityHeaders|FullyQualifiedName~DocumentPrompts"`; run integration `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~SecurityHeaders"` (Testcontainers; if slow, still run this focused class).
- [ ] Implement `proxy.ts` headers + tests; run `npm --prefix web test -- src/proxy.test.ts` or `npm test` focused.
- [ ] Update docs prompt versions; verify existing prompt tests `ReportPromptsTests`, `VoiceSummaryTests`, `EvaluationPromptsTests`, `PrepBriefPromptsTests`, `CodingReviewPromptsTests`.
- [ ] Commit `feat(security): add response headers and harden document prompts`.

### Task 5: Complete OWASP-focused security tests

**Covers:** R6
**Files:**
- Modify: `tests/InterviewCoach.IntegrationTests/Security/OriginLockTests.cs`, `tests/InterviewCoach.IntegrationTests/Security/CsrfTests.cs`, `tests/InterviewCoach.IntegrationTests/Documents/ResumeUploadTests.cs` (or new `tests/InterviewCoach.IntegrationTests/Security/OwaspTests.cs`), `tests/InterviewCoach.IntegrationTests/Auth/AuthFlowTests.cs` only if explicit verified-email gap; optionally add security headers/CORS tests there if cleaner
- Test: the above test files

**Steps:**
- [ ] Add origin-lock integration tests: `/api/v1/bootstrap` without/wrong header 403, correct header reaches auth as 401; Production host with empty `Origin:SharedSecret` returns 403 on `/health/live` (verify config works; if factory required config interferes use `factory.WithConfig(("Origin:SharedSecret","")).WithWebHostBuilder(b=>b.UseEnvironment("Production"))`).
- [ ] Add strict same-origin CORS tests: GET /health/live or /api/v1/bootstrap with `Origin: https://evil.example` has no `Access-Control-Allow-Origin` or wildcard; OPTIONS preflight with Origin+Access-Control-Request-Method has no `Access-Control-Allow-Origin`/`Access-Control-Allow-Methods`.
- [ ] Extend CSRF theory: signed-in client sends POST/PUT/DELETE without token with valid JSON bodies to `/api/v1/settings`, `/api/v1/developer-profile`, `/api/v1/job-descriptions`, `/api/v1/resumes/upload-intents`, `/api/v1/resumes/complete-upload`, `/api/v1/coding-attempts`, `/api/v1/interviews`; assert 400 `application/problem+json` (antiforgery filter rejects before handler; avoid requiring DB rows by using valid-body false ids where needed and confirm title/problem). Also add upload unauth 401 for upload-intents and complete-upload, and reuse existing wrong-type/missing-object/hash-mismatch tests as validation evidence (add missing ones only if not covered).
- [ ] Confirm existing auth tests remain as cited evidence and add an explicit verified-email/allowlist boundary assertion if missing (read `SignInDecision` and tests first; do not duplicate already-covered behavior).
- [ ] Run focused `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~OriginLockTests|FullyQualifiedName~CsrfTests|FullyQualifiedName~ResumeUploadTests|FullyQualifiedName~AuthFlowTests"` and unit security tests.
- [ ] Commit `test(security): cover origin lock csrf upload and cors boundaries`.

### Task 6: Local e2e stack hardening (test storage, reset endpoint, publisher)

**Covers:** R7 partial
**Files:**
- Create: `src/InterviewCoach.Api/Testing/InMemoryTestDocumentStorage.cs` (or similar), `src/InterviewCoach.Api/Endpoints/TestResetEndpoints.cs` (or Testing folder), integration test `tests/InterviewCoach.IntegrationTests/Endpoints/TestResetEndpointTests.cs` (or Security/Testing)
- Modify: `src/InterviewCoach.Api/Program.cs` (+ DI registration), `scripts/e2e-up.sh`, `scripts/e2e-up.ps1`
- Test: new integration test + script smoke (run `scripts/e2e-up` locally if Docker available; otherwise report)

**Interfaces:**
- `InMemoryTestDocumentStorage : IDocumentStorage` with dictionary keyed by string, thread-safe/no network; methods CreateUploadUrl returns `PresignedUpload($"https://test-r2.local/{key}", expiresAt)`, ReadAsync returns stored content or null (respecting maxBytes behavior as needed), WriteAsync stores bytes, CopyAsync copies, DeleteAsync removes (idempotent); `Reset()` clears. Register after `AddInfrastructure` only when `environment.IsEnvironment("Testing") && TestStorage:Enabled=true`: add singleton concrete + `IDocumentStorage` forwarding same instance. Ensure no effect in Production/Testing default (existing integration `WithDocumentFakes` replaces interface anyway).
- Reset endpoint `POST /api/v1/test/reset` mapped only when Testing && `TestAuth:Enabled` && `TestReset:Enabled` && `TestStorage:Enabled`; no auth/antiforgery; returns 204; idempotent. Uses scoped `AppDbContext` + concrete storage reset: delete mutable user rows in FK-safe order (practice_drills, prep_briefs, skill_assessments, coding_attempts, learning_recommendation_sources, learning_recommendations, interviews, job_descriptions, resumes, document_analysis_cache, deletion_tombstones, audit_events, ai_usage_ledger), reset `app_settings` (system/1000/30/consent nulls incl withdrawn/updated_at now) and `developer_profile` (all nullable fields null/updated_at now) to fresh defaults, clear test storage; do NOT delete career profile reference tables, skill_catalog, profile_competency_skills, data_protection_keys. Use EF/raw SQL matching schema; if `interviews` cascade deletes children, order safe. Test asserts reset endpoint returns 204 twice, clears seeded mutable rows/tombstones/storage and resets settings/profile, preserves career profiles; assert not mapped in Production/Testing when flags off (404) — note mapping is at startup so use separate host configs.
- `scripts/e2e-up.sh` and `.ps1`: start fresh DB/migrate as today; after migrations publish Career Profiles with absolute content path (`"$root/content/career-profiles"` / `Join-Path $root "content/career-profiles"`) and direct connection env; launch API with existing testing config plus placeholder `R2__AccountId=test-account`, `R2__AccessKeyId=test-key`, `R2__SecretAccessKey=test-secret`, `R2__Bucket=test-bucket`, `TestStorage__Enabled=true`, `TestReset__Enabled=true`, `TestAuth__Enabled=true`; after `/health/ready` success verify direct SQL count of active published profiles = 2 via `docker compose -f docker-compose.test.yml exec -T postgres psql -U postgres -d interviewcoach -tAc "SELECT count(*) FROM career_profiles WHERE lifecycle_status = 'active' AND current_version_number IS NOT NULL"`; print expected ready line and exit non-zero on failure. Keep `artifacts/e2e/api.pid` behavior.

**Steps:**
- [ ] Write failing integration tests for reset endpoint mapping and reset behavior + test storage behavior (could test via endpoint). Note existing ApiFactory may need config helper if Reset tests use `WithConfig(("TestStorage:Enabled","true"), ("TestReset:Enabled","true"))`; `TestAuth:Enabled` already true default; `TestStorage:Enabled` must also be set for endpoint to map (add both).
- [ ] Implement storage, endpoint, Program wiring; run focused `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~TestReset"` (and relevant Document tests if storage changes affect them).
- [ ] Update `scripts/e2e-up.sh`/`.ps1`; run `bash -n scripts/e2e-up.sh`; if Docker available run `scripts/e2e-up.sh` and verify API ready + reset endpoint 204 (or `pwsh scripts/e2e-up.ps1` on Windows; do not leave stray process if avoidable, kill pid after check).
- [ ] Commit `test(e2e): add test storage reset endpoint and stack setup`.

### Task 7: Playwright critical flows, accessibility/responsive audit specs and e2e CI

**Covers:** R7, R8, R11 partial
**Files:**
- Create: `web/e2e/reset.ts`, `web/e2e/critical-flows.spec.ts`, `web/e2e/accessibility-responsive.spec.ts`
- Modify: `web/e2e/foundation-smoke.spec.ts` (import reset helper and `beforeEach`), `web/e2e/ui-audit.spec.ts` (same), `.github/workflows/ci.yml` (add e2e job)
- Test: Playwright specs locally against `scripts/e2e-up.*`; CI YAML review

**Interfaces:**
- `web/e2e/reset.ts`: `export async function resetAppState(request: APIRequestContext): Promise<void>` POST `/api/v1/test/reset` and throw on non-OK. Both existing and new specs call `test.beforeEach(async ({ request }) => { await resetAppState(request); });`.
- `critical-flows.spec.ts` independent tests:
  1. Job Description flow: sign in via `/signin` link, ensure onboarding not blocking; go `/job-descriptions/new`; fill Name unique ("E2E JD <uuid/short>") and Job description text; click submit button matching `Save & analyse` or `Save & set up AI consent` (if consent gate/modal appears handle as needed; reads existing UI tests). Expect URL `/job-descriptions/<uuid>`; expect heading/title text and text visible; edit InlineName title maybe use existing control (read `inline-name.tsx`/tests for interaction) and verify updated; click Archive -> status Archived, Restore -> active; click `Delete this job description` -> dialog -> `Delete job description`; expect URL `/job-descriptions` and unique title absent from list; track `page.on("pageerror")` / console error collection and assert no unexpected errors (filter known benign? avoid blanket silencing).
  2. Coding Lab flow: sign in; go `/coding`; find first challenge card (`Cosine similarity` / heading) scoped; click `Run tests for Cosine similarity`; wait for result status within that card (`role=status` or text `Failed`/`Passed`), ensure not "unavailable"/alert; reload `/coding`; expect `Attempt history` visible in that card and `Load attempt` button visible; click load attempt; expect result status still visible and editor code restored (or no error). Skip AI feedback.
  3. Interview setup flow: sign in; ensure consent current: on dashboard/settings if AI Consent not current, click accept in Privacy section (`#privacy` button `Accept` if present) and wait status current; go `/interviews/new`; choose first Career Profile radio/label and target level `Mid-level` (check `new-interview-form.test.tsx` for labels/values), click `Review & start`; wait URL `/interviews/<uuid>`; expect `Ready`/session heading visible (read InterviewReview markup); clean up: click `Abandon` -> dialog `Abandon interview`, then Delete interview dialog if visible (`Delete interview`) or call authenticated API via `page.request` with csrf token from `/api/v1/bootstrap` to `DELETE /api/v1/interviews/<id>` (note delete requires recent sign-in; test cookie issued now so okay; easier UI if available). Verify cleanup by `/interviews` list/API no open interview.
- `accessibility-responsive.spec.ts`: sign in then for routes `["/","/interviews","/interviews/new","/job-descriptions","/coding","/progress","/settings"]` and signed-out `/signin` separate context/page (sign out or new no-cookie request? Use page.goto signin before sign in? Could structure one signed-in test and one signed-out test; still beforeEach reset). For widths [320,390,768,1024,1280,1440] set viewport, goto route, wait networkidle/heading, assert `document.documentElement.scrollWidth <= window.innerWidth` (allow +1 rounding). Accessibility: on app page first `Tab` focuses skip link `Skip to content` visible; press Enter moves focus to `#main-content` (check `document.activeElement.id === "main-content"`); nav/sidebar landmarks present; active nav link has `aria-current="page"`; mobile viewport open `Open menu`, verify dialog/drawer focus trap moves focus inside, Escape closes and returns focus to trigger; accessible names for buttons/links/inputs via DOM check (`el.getAttribute('aria-label') || el.innerText.trim() || title || associated label`; skip hidden/sr-only exceptions carefully; if implementing heuristic finds real issues, fix UI); heading level no skips in `#main-content` (sequence h1..h6 increments <=1); collect console errors during visits (filter benign dev warnings only if unavoidable and documented); assert response headers `x-content-type-options: nosniff`, `x-frame-options: DENY`, `referrer-policy: no-referrer`, `permissions-policy`, `content-security-policy` contains `default-src 'self'` and required production directives (`frame-ancestors 'none'`, `connect-src` includes generativelanguage and `*.r2.cloudflarestorage.com`, `worker-src` includes blob:), and `strict-transport-security` absent in dev. Fix any layout/accessibility issues found in components with targeted changes + existing Vitest regression test, and record self-audit section in `docs/design/2026-12-17-phase-4-ui-ux-audit.md` (can be created in task 9 or now with self-audit).
- `.github/workflows/ci.yml` add `e2e` job on pull_request (`ubuntu-latest`, `timeout-minutes: 30`): checkout; setup-dotnet global.json; setup-node Node 24 cache npm web/package-lock.json; setup-python 3.11; `npm ci` in web; `npx playwright install --with-deps chromium` in web; `bash scripts/e2e-up.sh`; `npm run e2e` in web; on failure upload `web/test-results/` and `artifacts/e2e/api.log` with `if-no-files-found: warn`; always step kill pid from `artifacts/e2e/api.pid` if present. No cloud secrets. Ensure `scripts/e2e-up.sh` API process survives step boundaries (uses background process; if background gets killed between steps, run e2e and up in same step or add `nohup`/disown; test locally and adjust).

**Steps:**
- [ ] Add reset helper + specs; ensure existing specs call reset. Run `npm --prefix web run e2e` against local API started by task 6 stack (if Docker unavailable, attempt `scripts/e2e-up.ps1`; document any environment limitation and still run `npx tsc --noEmit`/`npm run lint`/Vitest). Fix failing specs/layout/a11y defects in app code with regression tests.
- [ ] Add CI e2e job; inspect YAML.
- [ ] Create/seed `docs/design/2026-12-17-phase-4-ui-ux-audit.md` with the R8 self-audit section (scope, widths/routes/checks, fixes, results) — independent reviewer section added in task 9.
- [ ] Commit `test(e2e): cover critical flows and accessibility responsiveness`.

### Task 8: On-demand health check workflow, deployment/rollback docs and Phase 4 docs sync

**Covers:** R9, R11, R1 docs
**Files:**
- Create: `.github/workflows/check-health.yml`
- Modify: `docs/DEPLOYMENT_OPERATIONS.md` (§6 workflow list, §8 on-demand checks/alerts, §9 extend existing Failed deploy subsection), `docs/setup/foundation-setup.md` (owner alert checklist), `docs/SECURITY_PRIVACY.md` (security headers/CSP/document prompt escaping/dedicated backup credential; no contradictions), `docs/ROADMAP.md` (Phase 4 done items), `docs/IMPLEMENTATION_CHECKLIST.md` (operations/release shipped items; keep restore drill process accurate), `docs/DECISION_LOG.md` (append D-078), `docs/TECHNICAL_ARCHITECTURE.md`/`docs/API_SPEC.md` only if contracts affected
- Test: docs consistency review; workflow YAML inspection

**Interfaces:**
- `.github/workflows/check-health.yml`: `workflow_dispatch` with optional `expected_sha` input; `permissions: contents: read`; runs-on ubuntu-latest; uses `vars.WORKER_HOST`; step curls `https://$WORKER_HOST/health/live` and `/health/ready` with `curl --fail --silent --show-error --connect-timeout 10 --max-time 30`
; validates JSON with `jq`: live 200, ready 200, `.status == "ready"`, `.checks.database == "ok"`, `.checks.config == "ok"`, and when input non-empty `.version == expected_sha`; prints concise summary with status/version only, never headers/secrets; fails on any mismatch/unreachable. Handle missing `WORKER_HOST` explicit error.
- Docs content:
  - `DEPLOYMENT_OPERATIONS.md` §6 add check-health workflow; §8 describe on-demand `check-health.yml` usage with expected SHA and alert channels (Deploy failure notification, backup failure GitHub issue, AI budget warning UI, owner-configured external uptime/Cloudflare/Neon alerts); §9 extend "Failed deploy" with check-health/post-rollback verification and incident note, using existing structure (do not duplicate second procedure).
  - `foundation-setup.md` owner alert checklist: budget alerts, external uptime monitor on Worker `/health/ready` or manual check-health, Cloudflare/Neon alerts, backup issue watch; plus backup secrets if task 1 missed doc details.
  - `SECURITY_PRIVACY.md` update §3 security headers/CSP/CSRF/origin/CORS status (describe implemented headers/CSP sources and HSTS prod-only), §4 upload validation already mostly accurate; §9 backups dedicated backup credential and lifecycle; §5 mention document prompt fence hardening? Add where prompt injection/consent/coding described fit. Avoid claiming cloud-only manual CSP verification as CI-proven.
  - `ROADMAP.md` Phase 4 mark all 8 bullets complete with `[x]`/Done status consistent with existing Phase 2/3 style; `IMPLEMENTATION_CHECKLIST.md` tick operations/release items: monthly AI budget cap (verified existing tests), weekly pg_dump to R2/lifecycle (workflow/docs shipped; owner secrets/lifecycle rules remain owner steps—phrase accurately), restore validation/tombstone replay, restore drill every six months (checklist/runbook shipped, drill execution is recurring owner task), security tests, accessibility/responsive tests, end-to-end critical path tests, production health and backup alerts (workflows + owner alert checklist). Do not claim the real restore drill or production alert services were executed if they were not; mark shipped artifacts and note owner setup.
  - `DECISION_LOG.md` append D-078 row summarizing Phase 4: backup workflow/script/dedicated credential, replay script/runbook/drill, security headers/CSP/proxy/document prompt versions `jd-analysis-2`/`resume-analysis-2`, Playwright local stack test storage/reset endpoint/e2e coverage/accessibility audit, check-health workflow/rollback docs, reference spec/plan; bump doc version/date if header has one.
  - `API_SPEC.md` only if needed (security headers apply globally; could add one line under health/overview if appropriate) else leave.

**Steps:**
- [ ] Add `check-health.yml`; validate shell/jq logic with a local dry run against a fake JSON string or `bash -n` if extracted; inspect YAML.
- [ ] Update docs listed; ensure no stale `documents/resumes`/current prompt version references; confirm spec R9 wording matches.
- [ ] Commit `docs(ops): add health check workflow and Phase 4 rollback guidance` (code/workflow + docs can share task commit; if docs large still one coherent ops/docs commit).

### Task 9: Independent UI/UX audit to >=9.5 and fixes

**Covers:** R10, R8 evidence
**Files:**
- Create/modify: `docs/design/2026-12-17-phase-4-ui-ux-audit.md` (append independent reviewer section), plus targeted UI fixes/tests only for findings below 9.5

**Steps:**
- [ ] Ensure local stack can run and capture evidence (`scripts/e2e-up.*`, Playwright `ui-audit.spec.ts` screenshots in `artifacts/ui-audit/`; if screenshots aren't present, run the audit or provide code/doc evidence to reviewer). Spawn a separate read-only reviewer subagent (`general` or `code-reviewer` with same model `opencode-go/deepseek-v4.1-flash`) persona: senior UI/UX designer + technical recruiter + certification proctor; ask for score /10 against R10 areas (technical recruiting realism, proctoring/exam-integrity trust cues, WCAG 2.2 AA accessibility/responsive, clarity, visual hierarchy, consistency, feedback/error states, critical-flow usability), prioritized findings with file/line/screen evidence, and strict 9.5 threshold. Do not allow reviewer to modify code.
- [ ] Fix/justify every finding blocking reaching 9.5, with regression tests where applicable; commit fixes (if on already-committed work use fixup or new commit with imperative message). Re-run Playwright/unit tests; re-dispatch same reviewer session for re-audit until score >=9.5 or three rounds reached (if below after 3, escalate summary to owner per spec and do not mark R10 complete).
- [ ] Append clearly labeled independent reviewer section (persona, date, model, evidence, initial score, findings, fixes, final score >=9.5) to `docs/design/2026-12-17-phase-4-ui-ux-audit.md`; keep self-audit separate.
- [ ] Commit `docs(design): record Phase 4 UI UX audit and fixes` (plus any code fixes in their own commits/fixups before docs commit).

### Task 10: Final verification, whole-branch review and wrap-up

**Covers:** R1, R11 (final evidence)
**Files:** none required except any fixes; ensure docs/plan status and checklist accurate.

**Steps:**
- [ ] Run full gates and capture summarized evidence: `dotnet test -v:q` (unit+integration, expect all pass/skip as before), `npm --prefix web test`, `npx --prefix web tsc --noEmit` (or working dir web), `npm --prefix web run lint`, `npm --prefix web run build`, `bash scripts/backup-database.test.sh`, `node --test scripts/replay-tombstones.test.mjs`, `npm --prefix web run e2e` against local stack (if feasible in environment). Confirm `git status` clean after commits; no secrets staged.
- [ ] Verify spec coverage R1–R11 against commits/files/tests; confirm `docs/DECISION_LOG.md` D-078, roadmap/checklist, audit score >=9.5, no stale docs/version strings; check `git diff main...HEAD --stat` and `git log --oneline main..HEAD`.
- [ ] Dispatch separate read-only same-model code-reviewer subagent over full branch diff `main...HEAD` against spec and plan; require findings with file/line/severity. Fix critical/important findings test-first, commit fixes (`fixup!` against owning commit if appropriate or new `fix:` commit), rerun affected gates; record review evidence. Do not push/deploy unless user asks.
- [ ] Update work-state/claude-mem summary and report files changed, test results, commits, UI/UX score and any residual risks.

## Review focus

- Every R1–R11 is covered by at least one task and executable test/evidence.
- Backup/replay scripts fail closed, validate timestamps/keys/ids, never log secrets/URLs, idempotent replay, safe `RESTRICT` ordering, exact `all` reset retention/reservation accounting.
- API/web headers apply on all required responses, HSTS production-only, CSP allows local dev/Monaco/R2/Gemini paths; document prompt versions bumped and fence stripped.
- Local e2e stack is deterministic (test storage/reset endpoint/publisher/profile check); all Playwright specs reset state per test and run order-independently in CI; accessibility checks have no blanket exceptions.
- Rollback/health docs and workflows match actual secrets/env and existing §9 structure; UI/UX audit is independent same-model with >=9.5 final score and documented evidence; no claims of unexecuted drills/cloud verification.
