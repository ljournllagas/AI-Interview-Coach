# Multi-User Accounts, Onboarding and User-Supplied Gemini Keys Implementation Plan

**Aligned-to:** _pending_

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first — it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Turn the single-owner, invite-gated app into a public multi-user product with mandatory resumable onboarding, user-owned Career Profile selections, encrypted per-user Gemini keys (owner app-managed fallback), tenant-isolated data everywhere, and no-key/free-tier UX.

**Architecture:** Add `users` (with a fixed legacy-owner placeholder), `user_career_profiles` and `user_gemini_api_keys`, put `user_id` on every user-owned table and EF global query filters + save-time ownership stamping in one `AppDbContext`. Add account/auth/onboarding services in Infrastructure with API endpoints/filters in Api; route all Gemini text/Live calls through a per-user credential provider and one ordered Gemini error classifier; store keys with versioned AES-256-GCM; enforce a server onboarding gate + Next.js layout redirect; add onboarding/settings/account UI and shared AI-access gating in `web/`.

**Tech Stack:** .NET 10 / ASP.NET Core minimal APIs / EF Core Npgsql / PostgreSQL / xUnit v3 / Testcontainers; Next.js 16 App Router / React 19 / TypeScript / Vitest + RTL; built-in `Microsoft.AspNetCore.RateLimiting` and `System.Security.Cryptography.AesGcm`.

**Spec:** docs/superpowers/specs/2026-12-19-multi-user-user-keys-design.md
**Branch:** feat/multi-user-user-keys (from main) — final review MERGE_BASE: git merge-base main HEAD (if origin/main exists and main is behind it, use origin/main)

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says — append or strike, confirmed with the user — and commit as `spec(multi-user-user-keys): rulings reconciled — <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with the full "Rulings I made" list in the commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- Legacy owner placeholder id is `00000000-0000-0000-0000-000000000001`; normalized `AllowedGoogleEmail` claims that unclaimed row on first verified Google sign-in; non-owners never get owner privileges or the app-managed key.
- Google OIDC accepts any account with `email_verified = true`, non-empty `sub` and non-empty `email`; rejected sign-ins redirect `/signin?error=1` (no cookie); `google_sub` is authoritative; conflicting email/`sub` is never auto-merged.
- Auth cookie principal carries the immutable `user_id` claim; every authenticated request checks the `users` row exists; deleted-session API 401 stays the existing empty cookie-auth 401.
- Onboarding steps in order: `profile`, `career-profiles`, `gemini-key`, `consent`. `profile` complete when `displayName` and `currentRole` are non-whitespace; `career-profiles` when at least one selected with exactly one primary; `gemini-key` when active personal key OR legacy owner `app_managed_key_enabled` OR `limited_mode_acknowledged_at` set; `consent` when AI consent state is `current`. `currentStep` is always the first incomplete step or `null`; completion is sticky (`onboarding_completed_at != null`).
- Onboarding gate: authenticated non-allowlisted `/api/v1/*` returns 403 ProblemDetails `code = "ONBOARDING_REQUIRED"` with `currentStep` extension and no state change. Allowlist exact paths: `GET /api/v1/bootstrap`; `GET /api/v1/onboarding`; `POST /api/v1/onboarding/limited-mode`; `GET/PUT /api/v1/developer-profile`; `GET/PUT /api/v1/career-profile-selections`; `GET /api/v1/career-profiles`; `GET /api/v1/career-profiles/{key}`; `GET/PUT/DELETE /api/v1/settings/gemini-key`; `PUT /api/v1/settings/gemini-key/app-managed`; `POST /api/v1/settings/consent`; `/api/v1/test/reset` (Testing only). `/onboarding` canonicalizes incomplete deep links to `currentStep` and preserves a sanitized local `returnUrl`; completed `/onboarding` redirects `/` unless `?mode=edit` (Finish returns `/settings`).
- `PUT /api/v1/career-profile-selections` validation precedence: (1) shape errors -> 400 ValidationProblem (`profileKeys`/`primaryProfileKey`); (2) well-formed empty `profileKeys: []` -> 409 `CAREER_PROFILE_SELECTION_REQUIRED` detail `Select at least one Career Profile.` regardless of primary; (3) missing/blank primary -> 400 field `primaryProfileKey`; (4) unknown/inactive profile key -> 400 field `profileKeys`; (5) primary not in set -> 400 field `primaryProfileKey`; success -> 200 `{ profiles: [{ profileKey, displayName, description, isPrimary, selectedAt }] }`.
- Key encryption config: `UserKeyEncryption:ActiveVersion` (positive int) and `UserKeyEncryption:Keys:<version>` (base64 32-byte key); AES-256-GCM, 12-byte nonce, 16-byte tag, AAD `user-gemini-key:<userId>`; store `encryption_key_version`; lazy upgrade to active version; readiness/startup fails closed when missing/invalid.
- Key states `missing|active|invalid|revoked`; sources `personal|app_managed|none`; tiers `free|paid|unknown`; masked key is `••••••••` + last 4; key input trimmed length 1-500 with no control characters; PUT verifies `GET https://generativelanguage.googleapis.com/{ApiVersion}/models/{EconomyModelId}` with header `x-goog-api-key`.
- Key metadata: active personal wins (`active/personal/masked last4/tier from row`); else legacy owner with app-managed enabled (`active/app_managed/masked null/tier from users.app_managed_key_tier/tierObservedAt from users.app_managed_key_tier_observed_at`); else personal invalid/revoked row (`state/source none/masked last4/tier row`); else `missing/none/null/null`. `appManagedKeyEnabled` boolean only for owner, `null` otherwise.
- Key lifecycle: successful PUT clears `invalidated_at`/`revoked_at`, resets tier to `unknown` and `tier_observed_at` to null unless verification observed evidence, clears limited-mode acknowledgement, sets owner `app_managed_key_enabled = false`; marking invalid sets `invalidated_at` and wipes key material; DELETE revokes/wipes personal row (when present), always sets owner `app_managed_key_enabled = false`, returns 204 idempotent; owner toggle `PUT /app-managed` body `{ enabled: bool }` validates shape 400 field `enabled`, non-owner 403 `OWNER_ONLY`, success 200 metadata.
- Ordered Gemini error classifier (verification and runtime identical): (1) billing evidence (`HTTP 402`, or reason/status case-insensitive `BILLING_NOT_ENABLED`, `CONSUMER_SUSPENDED`, `BillingDisabled`) -> billing (never wipes key); (2) explicit key evidence reasons `API_KEY_INVALID`, `API_KEY_SERVICE_BLOCKED`, `API_KEY_NOT_VALID`, `API_KEY_EXPIRED` -> key invalid; (3) HTTP 401 `UNAUTHENTICATED` or HTTP 403 `PERMISSION_DENIED` with no billing evidence -> key invalid; (4) other 4xx including bare 400 -> generic provider/config error (verification 502 `GEMINI_KEY_VERIFICATION_FAILED`, runtime 502 `AI_PROVIDER_ERROR`); 429 classification: quota identifier token `free_tier`/`freetier` -> free-tier quota (persist `free`), `paid_tier`/`paidtier` -> record `paid`, else structured `RESOURCE_EXHAUSTED` with `PerMinute`/`per_minute`/`RateLimit` or `RetryInfo` -> rate limit, else structured 429 quota -> quota exceeded, bare 429 with no structured error -> transient retry; 5xx/timeout -> bounded retry. `retryAfterSeconds` from positive integer `RetryInfo.retryDelay` `"<n>s"`, else integer `Retry-After`, else 60, capped 1..3600.
- Error codes/details: 409 `GEMINI_KEY_MISSING` `Add your Gemini API key in Settings to use AI features.`; 409 `GEMINI_KEY_INVALID` `Your Gemini API key was rejected by Google. Replace it in Settings.`; 409 `GEMINI_KEY_REVOKED` `You revoked your Gemini API key. Add a new key in Settings to use AI features.`; 422 `GEMINI_KEY_INVALID` verification `Gemini rejected this API key. Check it in Google AI Studio and try again.`; 402 `GEMINI_BILLING_REQUIRED` `Enable billing on your Google AI project to continue.`; 502 `GEMINI_KEY_VERIFICATION_FAILED` `Could not verify the key with Gemini. Try again later.`; 503 `GEMINI_KEY_VERIFICATION_UNAVAILABLE` `Could not reach Gemini to verify the key. Try again.`; 429 `GEMINI_FREE_TIER_QUOTA` `Free-tier quota reached. Wait <n>s and try again, or enable billing on your Google AI project to upgrade.` (`retryAfterSeconds`, `tier: "free"`); 429 `GEMINI_RATE_LIMITED` `Rate limit reached. Wait <n>s and try again.` (`retryAfterSeconds`); 429 `GEMINI_QUOTA_EXCEEDED` `Gemini quota reached. Wait or raise your quota, then try again.` (`retryAfterSeconds`); existing `AI_PROVIDER_TEMPORARILY_UNAVAILABLE` 503, `AI_PROVIDER_ERROR` 502, `AI_OUTPUT_INVALID` 502, `AI_CONSENT_REQUIRED`/`CONSENT_REQUIRED` 403, `AI_BUDGET_LIMIT_REACHED` 409 remain.
- User-owned tables: `app_settings`, `developer_profile` (both PK `user_id`), `job_descriptions`, `job_description_versions`, `resumes`, `resume_versions`, `document_analysis_cache`, `interviews`, `interview_turns`, `interview_transcript_segments`, `answer_evaluations`, `interview_reports`, `practice_drills`, `prep_briefs`, `coding_attempts`, `skill_assessments`, `learning_recommendations`, `learning_recommendation_sources`, `learning_plan_items`, `study_workspaces`, `study_resources`, `study_lessons`, `study_reference_docs`, `study_learning_records`, `study_quiz_attempts`, `ai_usage_ledger`, `user_career_profiles`, `user_gemini_api_keys`; `audit_events.user_id`/`deletion_tombstones.user_id` nullable uuid with no FK; global tables: `career_profiles`, `career_profile_versions`, `career_competencies`, `profile_competencies`, `profile_competency_skills`, `skill_catalog`, `data_protection_keys`.
- User-scoped unique keys: `ai_usage_ledger (user_id, operation_id)`, `ux_interviews_one_open` on `(user_id) WHERE status IN ('ready','active','paused','interrupted')`, `learning_recommendations (user_id, career_profile_id, dedupe_key)`, `learning_plan_items (user_id, career_profile_id, competency_key)`, `document_analysis_cache (user_id, kind, text_hash, parser_version, prompt_version, model_id)`, `user_career_profiles` PK `(user_id, career_profile_id)` + partial unique primary per user, `user_gemini_api_keys (user_id)` unique, `users.email`/`users.google_sub` unique non-null.
- Tombstones: every new R2 payload (`interview`, `job_description`, `resume`, `all`, `account`) carries `userId` UUID; DB `user_id` records owner; pre-migration missing `userId` maps to legacy owner id; `all` replays scoped to `userId`; `account` tombstone `entity_type = "account"`, key `deletion-ledger/YYYY/MM/accounts/<userId>.json`, entity_id/userId = user id, deletes user row + cascades + user's R2 resume objects; `DELETE /api/v1/account` needs recent sign-in, CSRF, `{confirm:"DELETE"}` (400 `CONFIRMATION_REQUIRED`), returns 204 and clears auth cookie; `DELETE /api/v1/data` is per-user content reset, deletes `user_career_profiles` selections and personal key row, clears limited-mode/onboarding, resets owner `app_managed_key_enabled = true` / non-owner `false`, keeps user row; `all` tombstones replay those same resets scoped to their `userId`.
- Account export: `GET /api/v1/account/export` attachment filename `interview-coach-export.json`, only current user's data + key metadata (no ciphertext/plaintext), no binary file bytes.
- Consent versions: AI and Voice both `2026-12-19-user-keys` in `appsettings.json`, `deploy/cloudrun.env.json` (`AiConsent__CurrentVersion`), web notices/privacy page; old versions remain history only.
- Rate limits (configuration-driven under `RateLimiting:*`; tests override): auth IP `/auth/login` + `/auth/signin-google` 30/5 min/IP via `CF-Connecting-IP` only after origin lock else connection IP; gemini key PUT/DELETE 10/hour/user and 20/hour/IP; account export/delete 5/hour/user; authenticated fallback 600/min/user; rejected responses 429 ProblemDetails `RATE_LIMITED` with `Retry-After`; pre-auth limiter applies only to those two auth paths.
- Deploy: `deploy/cloudrun.env.json` has `AiConsent__CurrentVersion = "2026-12-19-user-keys"` and `UserKeyEncryption__ActiveVersion = "1"`; `.github/workflows/deploy.yml` secrets list/env mapping adds only `UserKeyEncryption__Keys__1`; pre-migration step stops traffic (API ingress internal or Worker maintenance) before migrations and restores `--ingress=all` with new revision.
- Tests/gates: `dotnet test -v:q`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build` (in `web/`), `node --test scripts/replay-tombstones.test.mjs`. No new runtime dependency; use built-in `AesGcm` and `Microsoft.AspNetCore.RateLimiting`.

## Review Focus

- Cross-tenant leak through a raw-SQL or cache path missing `user_id` -> covered by `TenantIsolationTests` (including the two-user identical-text cache/ledger test) and `LedgerIsolationTests` in Task 7.
- Legacy owner data/backfill broken or migration fails on existing rows -> covered by `MultiUserMigrationTests` in Task 1.
- Plaintext key exposed through DB/log/response/export or ciphertext moved between users -> covered by `UserKeyCipherTests` (Task 5), `GeminiKeyEndpointTests` log/DB/response checks (Task 5), and `AccountExportTests` (Task 8).
- Billing-disabled 403 wiping a valid key, free tier treated as paid, or quota retried blindly -> covered by `GeminiErrorClassifierTests` and `GeminiProviderKeyTests` in Tasks 5–6.
- Onboarding gate bypassed (API allowlist/deep link) or sticky completion re-locking after revocation -> covered by `OnboardingGateTests` (Task 3) and web layout/onboarding tests (Task 11).

---

### Task 1: User-owned schema foundation, AppDbContext scoping and migration

**Covers:** R2

**Files:**
- Create: `src/InterviewCoach.Domain/Users/User.cs`, `UserCareerProfile.cs`, `UserGeminiApiKey.cs`, `KeyStatuses.cs`, `KeyTiers.cs`, `KeySources.cs`, `IUserOwned.cs`
- Create: `src/InterviewCoach.Application/Auth/ICurrentUser.cs`, `src/InterviewCoach.Application/Auth/UserContext.cs`
- Create: `src/InterviewCoach.Infrastructure/Persistence/SystemCurrentUser.cs`
- Create: `src/InterviewCoach.Api/Auth/HttpContextCurrentUser.cs`
- Create: `src/InterviewCoach.Infrastructure/Persistence/Configurations/UserConfiguration.cs`, `UserCareerProfileConfiguration.cs`, `UserGeminiApiKeyConfiguration.cs`
- Create: `src/InterviewCoach.Infrastructure/Persistence/Migrations/<timestamp>_AddMultiUserAccountsAndUserKeys.cs` (use `dotnet ef migrations add AddMultiUserAccountsAndUserKeys --project src/InterviewCoach.Infrastructure --startup-project src/InterviewCoach.Api`) + updated `AppDbContextModelSnapshot.cs`
- Modify: `src/InterviewCoach.Infrastructure/Persistence/AppDbContext.cs`; all existing domain entities under `src/InterviewCoach.Domain/{Ai,Audit,Deletion,DeveloperProfiles,Documents,Interviews,PrepBriefs,Progress,Settings,Study}/` to implement `IUserOwned` (add `public Guid UserId { get; set; }`); `AppSettings` and `DeveloperProfile` remove `Id`/`DefaultCareerProfileKey`; `AuditEvent`/`DeletionTombstone` add nullable `Guid? UserId`
- Modify: all existing files in `src/InterviewCoach.Infrastructure/Persistence/Configurations/` for `user_id` columns/FKs/indexes; `DeveloperProfiles/DeveloperProfileService.cs`, `Application/DeveloperProfiles/DeveloperProfileService.cs`, `Api/Endpoints/DeveloperProfileEndpoints.cs`, `Infrastructure/Deletion/DeletionService.cs` (remove `DefaultCareerProfileKey` references only), `Infrastructure/Settings/SettingsService.cs` (no `Id` usage), `Api/Program.cs` (register `builder.Services.AddHttpContextAccessor()` and `ICurrentUser` scoped as `HttpContextCurrentUser`; `AddDbContext` constructor gets `ICurrentUser` automatically)
- Test: `tests/InterviewCoach.IntegrationTests/Persistence/MultiUserMigrationTests.cs`; update `tests/InterviewCoach.IntegrationTests/Persistence/InitialMigrationTests.cs`, `DeletionTombstoneMigrationTests.cs`, `InterviewMigrationTests.cs`, `DocumentMigrationTests.cs`, `VoiceMigrationTests.cs`, `Infrastructure/ApiFactory.cs`, `Deletion/DeletionTestBase.cs` raw SQL, `Interviews/InterviewTestBase.cs`, `Endpoints/TestResetEndpointTests.cs`, `Study/StudyTests.cs`, `Endpoints/DeveloperProfileTests.cs`, `Deletion/AllDataDeletionTests.cs` raw SQL/seeds that use `WHERE id = 1`, `UPDATE app_settings`, omitted `user_id`, or removed `DefaultCareerProfileKey`; update bare DI-scope test files `Interviews/EvaluationTests.cs`, `Interviews/ReportTests.cs`, `PrepBriefs/PrepBriefTests.cs`, `Coding/CodingAttemptTests.cs`, `Interviews/PracticeDrillTests.cs` to wrap `host.Services.CreateScope()` usage in `using var user = ApiFactory.UserScope(AppDbContext.LegacyOwnerId);`; Task 2 updates `Infrastructure/ApiClient.cs`

**Interfaces:**
- Consumes: existing EF entities/configurations/migrations.
- Produces:
  - `InterviewCoach.Domain.Users.User { Guid Id; string? Email; string? GoogleSubject; bool IsLegacyOwner; bool AppManagedKeyEnabled; string AppManagedKeyTier; DateTimeOffset? AppManagedKeyTierObservedAt; DateTimeOffset? LimitedModeAcknowledgedAt; DateTimeOffset? OnboardingCompletedAt; DateTimeOffset CreatedAt; DateTimeOffset UpdatedAt; DateTimeOffset? LastSignedInAt; }`
  - `UserCareerProfile { Guid UserId; Guid CareerProfileId; bool IsPrimary; DateTimeOffset SelectedAt; }`
  - `UserGeminiApiKey { Guid Id; Guid UserId; string Status; byte[]? Ciphertext; byte[]? Nonce; byte[]? Tag; int? EncryptionKeyVersion; string? KeyLast4; string Tier; DateTimeOffset? TierObservedAt; DateTimeOffset? VerifiedAt; DateTimeOffset? InvalidatedAt; DateTimeOffset? RevokedAt; DateTimeOffset CreatedAt; DateTimeOffset UpdatedAt; }`
  - static constants: `KeyStatuses.Active/Invalid/Revoked`, `KeyTiers.Free/Paid/Unknown`, `KeySources.Personal/AppManaged/None`
  - `IUserOwned { Guid UserId { get; set; } }`
  - `ICurrentUser { Guid? UserId { get; } Guid RequireUserId(); }`; `SystemCurrentUser(Guid? userId)`; `UserContext` static class in `InterviewCoach.Application.Auth` (referenced by both Infrastructure and Api): `public static IDisposable Impersonate(Guid userId)` sets an `AsyncLocal<Guid?>` override and restores the previous value on dispose, and `public static Guid? CurrentUserId` reads it; `HttpContextCurrentUser(IHttpContextAccessor accessor)` returns `UserContext.CurrentUserId ?? claim "user_id"` (null if missing/invalid); `ApiFactory.UserScope(Guid userId)` returns `UserContext.Impersonate(userId)` for test scopes. Infrastructure services (Task 6) call `UserContext.Impersonate`, never the Api type.
  - `AppDbContext.LegacyOwnerId = Guid.Parse("00000000-0000-0000-0000-000000000001")`; `AppDbContext(DbContextOptions<AppDbContext> options)` (direct/system context uses `SystemCurrentUser(LegacyOwnerId)`) and `AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUser currentUser)` (DI); `public Guid? CurrentUserId`; global filter `e => CurrentUserId != null && e.UserId == CurrentUserId` on every `IUserOwned`; `Users` table is queried unfiltered. `SaveChangesAsync` ownership contract: on new `IUserOwned` rows, if `CurrentUserId` is non-null, stamp blank `UserId` with it and throw `InvalidOperationException` when a non-empty `UserId` differs; if `CurrentUserId` is null (anonymous DI context, e.g. first sign-in registration) require the caller to supply a non-empty `UserId` explicitly and throw if it is blank (anonymous code can insert rows only for the user it just created); on modified rows reject any `UserId` change. Parent-ownership validation: before saving added/modified `IUserOwned` child rows, look up each referenced user-owned parent (`JobDescriptionVersion.JobDescriptionId`, `ResumeVersion.ResumeId`, `InterviewTurn.InterviewId`, `TranscriptSegment.InterviewId`, `AnswerEvaluation.InterviewId/TurnId`, `InterviewReport.InterviewId`, `PracticeDrill.SourceInterviewId/SourceTurnId/SourcePrepBriefId`, `PrepBrief.JobDescriptionVersionId/ResumeVersionId`, `LearningRecommendationSource.RecommendationId/InterviewId`, `SkillAssessment.InterviewId/TurnId`, `StudyResource.StudyWorkspaceId`, `StudyLesson.StudyWorkspaceId/PrimaryResourceId`, `StudyReferenceDoc.StudyWorkspaceId`, `StudyLearningRecord.StudyWorkspaceId`, `StudyQuizAttempt.StudyLessonId`) and throw `InvalidOperationException` if an existing parent's `UserId` differs from the child's `UserId`; missing parents are left to the database FK. `Users` table is queried unfiltered.
  - Non-request scopes: services resolved from a bare `IServiceScope` have no `HttpContext` and therefore see `CurrentUserId = null`; every such resolution in tests must run inside `UserContext.Impersonate(userId)` (via `ApiFactory.UserScope`), and detached background work (see Task 6 `TranscriptSegmentService`) must capture the initiating user id and re-enter `UserContext.Impersonate(userId)` inside the spawned task before creating its child scope.
  - Migration backfill: insert legacy owner (`is_legacy_owner=true`, `app_managed_key_enabled=true`, `app_managed_key_tier='unknown'`), add `user_id` columns, backfill legacy owner, copy active `default_career_profile_key` into `user_career_profiles` primary, make `user_id` NOT NULL + FKs + indexes, drop singleton checks/`id` columns and `default_career_profile_key`, replace unique indexes incl `ai_usage_ledger (user_id, operation_id)`.
- Test helper: `ApiFactory.CreateDbContext()` returns context with `SystemCurrentUser(LegacyOwnerId)`; add `CreateDbContext(Guid userId)` building `new AppDbContext(options, new SystemCurrentUser(userId))`; add `static IDisposable UserScope(Guid userId) => UserContext.Impersonate(userId)` for tests resolving services from bare DI scopes; add `Task<string> CreateDatabaseAtMigrationAsync(string targetMigrationId)` (creates isolated database, runs `db.GetService<IMigrator>().MigrateAsync(targetMigrationId)`, returns connection string) for migration tests.

- [ ] **Step 1: Write failing migration and ownership tests.**

```csharp
// tests/InterviewCoach.IntegrationTests/Persistence/MultiUserMigrationTests.cs
[Collection("api")]
public sealed class MultiUserMigrationTests(ApiFactory api)
{
    private static readonly Guid LegacyOwnerId = Guid.Parse("00000000-0000-0000-0000-000000000001");

    [Fact]
    public async Task Fresh_database_seeds_legacy_owner_with_default_settings_and_profile()
    {
        await using var db = api.CreateDbContext();
        var owner = await db.Users.SingleAsync(u => u.Id == LegacyOwnerId, TestContext.Current.CancellationToken);
        Assert.Equal(LegacyOwnerId, owner.Id);
        Assert.True(owner.IsLegacyOwner);
        Assert.True(owner.AppManagedKeyEnabled);
        Assert.Equal("unknown", owner.AppManagedKeyTier);
        var settings = await db.AppSettings.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(LegacyOwnerId, settings.UserId);
        var profile = await db.DeveloperProfiles.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(LegacyOwnerId, profile.UserId);
    }

    [Fact]
    public async Task Pre_change_data_is_backfilled_for_all_owned_groups_and_default_profile_is_copied()
    {
        var cs = await api.CreateDatabaseAtMigrationAsync("20261219025635_AddStudyLessonWorkspaceIndex");
        // Seed via SQL on cs: settings/profile(default_career_profile_key='dotnet-backend-engineer'), resume+version,
        // job_description+version, interview+turn+evaluation+report, skill_assessment, learning_plan_item,
        // study_workspace+lesson+quiz_attempt, ai_usage_ledger row, audit_event row, deletion_tombstone row.
        // Then migrate latest: await using var db = api.CreateDbContext(cs); await db.Database.MigrateAsync();
        // Assert each seeded table row has user_id == LegacyOwnerId; user_career_profiles has dotnet-backend-engineer primary;
        // default_career_profile_key column absent; ai_usage_ledger unique index is (user_id, operation_id); audit_events.user_id and deletion_tombstones.user_id backfilled.
    }

    [Fact]
    public async Task Child_referencing_another_users_parent_is_rejected_before_insert()
    {
        // Create two HTTP users A and B via signed-in requests; with factory.CreateDbContext(userAId), add StudyResource pointing at user B's StudyWorkspace;
        // Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(...)); assert no row persisted.
    }

    [Fact]
    public async Task Anonymous_context_requires_explicit_user_id_and_rejects_blank()
    {
        // new AppDbContext(options, new SystemCurrentUser(null)): adding AppSettings { UserId = Guid.Empty } throws InvalidOperationException;
        // adding AppSettings { UserId = newUserId } succeeds when explicit id supplied.
    }
}
```

- [ ] **Step 2: Run `dotnet test tests/InterviewCoach.IntegrationTests --filter FullyQualifiedName~MultiUserMigrationTests -v:q`; expect fail (`Users` DbSet/columns missing).**
- [ ] **Step 3: Add domain entities/interfaces/configurations, rewrite `AppDbContext` scoping/stamping, update `DeveloperProfile` service/endpoints to remove `defaultCareerProfileKey`, register `HttpContextCurrentUser`, generate and hand-edit the migration.**
- [ ] **Step 4: Update impacted tests/helpers (`InitialMigrationTests` table list/seed assertions, `DeletionTombstoneMigrationTests` 6 columns with nullable `user_id`, `DeletionTestBase`, `InterviewTestBase`, `StudyTests`, `InterviewMigrationTests`, `DocumentMigrationTests`, `VoiceMigrationTests`, `TestResetEndpointTests`, `AllDataDeletionTests` raw SQL seeds with `user_id`, `DeveloperProfileTests` remove default-field assertions). Run `dotnet build` then `dotnet test -v:q`; expect pass.**
- [ ] **Step 5: Commit (`feat(schema): add user-owned tables, query scoping and backfill migration`).**

### Task 2: Public Google registration, legacy owner claim, user_id cookie claim and test auth helpers

**Covers:** R1

**Files:**
- Create: `src/InterviewCoach.Application/Auth/SignInAccount.cs`, `LegacyOwnerPolicy.cs`
- Create: `src/InterviewCoach.Infrastructure/Users/UserAccountService.cs`
- Modify: `src/InterviewCoach.Api/Auth/SignInDecision.cs`, `AuthSetup.cs`, `TestAuthHandler.cs`, `AuthEndpoints.cs` (`/auth/me` email/onboardingCompleted for now; onboardingStep added Task 3), `src/InterviewCoach.Application/Audit/IAuditLog.cs`, `src/InterviewCoach.Infrastructure/Audit/AuditLog.cs`, `src/InterviewCoach.Api/Program.cs` (register `UserAccountService` scoped)
- Delete: `src/InterviewCoach.Application/Auth/AllowedEmailPolicy.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Auth/PublicRegistrationTests.cs`; update `Auth/AuthFlowTests.cs`, `Auth/LoginChallengeTests.cs`, `Infrastructure/ApiClient.cs`, `tests/InterviewCoach.UnitTests/Auth/AllowedEmailPolicyTests.cs` -> `LegacyOwnerPolicyTests.cs`

**Interfaces:**
- Consumes: `AppDbContext`, `ICurrentUser`, `User`, `AppSettings`, `DeveloperProfile`, `IAuditLog`.
- Produces:
  - `public sealed record SignInAccount(Guid UserId, string Email, bool IsLegacyOwner, bool OnboardingCompleted);`
  - `public static class LegacyOwnerPolicy { public static bool Matches(string? email, string? allowedEmail); }` (normalized trim/lower non-empty equality).
  - `IAuditLog.RecordAsync(string eventType, IReadOnlyDictionary<string, string>? metadata, CancellationToken cancellationToken, Guid? userId = null)`; `AuditLog` sets `AuditEvent.UserId = userId ?? currentUser.UserId`.
  - `UserAccountService(DbContextOptions<AppDbContext> options, TimeProvider clock, IAuditLog audit, IConfiguration configuration)`:
    - `Task<SignInAccount?> SignInAsync(string? email, string? googleSubject, bool emailVerified, CancellationToken ct)`
    - `Task MarkOnboardingCompleteForTestsAsync(Guid userId, CancellationToken ct)` (Testing-only helper sets `OnboardingCompletedAt = clock.GetUtcNow()`)
    - Rules: each sign-in uses a fresh `await using var db = new AppDbContext(options, new SystemCurrentUser(null));` anonymous context so a request that already carries a cookie for user A can still sign in as B and create B's rows without the request-scoped stamping rejecting them; verify email/sub; normalize email; find by `GoogleSubject`; update email when not colliding; reject collision with another user; if not found and unclaimed legacy placeholder (`IsLegacyOwner && GoogleSubject == null`) matches `AllowedGoogleEmail` and no other user has email -> claim placeholder; else create `User` + default `AppSettings { UserId = user.Id, UpdatedAt = now }` + default `DeveloperProfile { UserId = user.Id, UpdatedAt = now }` in one transaction (anonymous context supplies explicit `UserId` per Task 1 contract); audit `auth.sign_in` (with user id) or `auth.sign_in_denied` (`reason`: `unverified|malformed|email_conflict`, no email in metadata).
  - `SignInDecision.ApplyAsync(HttpContext ctx, string? email, bool emailVerified, string? googleSubject, CancellationToken ct) -> Task<SignInAccount?>`.
  - `TestAuthHandler`: headers `X-Test-Email` (default config `AllowedGoogleEmail`), `X-Test-Google-Sub` (default `"test-sub:" + email.Trim().ToLowerInvariant()`), `X-Test-Email-Verified` (default `"true"`), `X-Test-Skip-Onboarding: true` calls `MarkOnboardingCompleteForTestsAsync`; cookie claims `email`, `user_id`, `issued_at`.
  - `AuthSetup`: OIDC `OnTokenValidated` reads `sub`, calls `SignInDecision.ApplyAsync`, rejects to `/signin?error=1`, adds `user_id` claim; `OnValidatePrincipal` rejects/signs out when `user_id` claim missing/invalid or `db.Users` has no matching row (query `Users` unfiltered).
- `ApiClient.SignedInAsync(WebApplicationFactory<Program> host, string? issuedAt = null, string? email = null, string? googleSub = null, bool completeOnboarding = true)` sends headers (`X-Test-Skip-Onboarding: true` when `completeOnboarding`), still fetches CSRF. Existing tests keep working via default owner + completeOnboarding.

- [ ] **Step 1: Write failing public registration tests.**

```csharp
[Fact]
public async Task Any_verified_google_account_is_created_with_defaults_and_audited()
{
    using var host = factory.WithConfig();
    using var client = AuthClient(host);
    using var request = new HttpRequestMessage(HttpMethod.Get, "/auth/login");
    request.Headers.Add("X-Test-Email", "new.user@example.test");
    var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
    Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    Assert.Contains("Set-Cookie", response.Headers.ToString());
    var me = await client.GetFromJsonAsync<JsonElement>("/auth/me", TestContext.Current.CancellationToken);
    Assert.Equal("new.user@example.test", me.GetProperty("email").GetString());
    await using var db = factory.CreateDbContext();
    var user = await db.Users.SingleAsync(u => u.Email == "new.user@example.test", TestContext.Current.CancellationToken);
    Assert.False(user.IsLegacyOwner);
    Assert.False(user.AppManagedKeyEnabled);
    Assert.NotNull(user.GoogleSubject);
    Assert.True(await db.AppSettings.AnyAsync(s => s.UserId == user.Id, TestContext.Current.CancellationToken));
    Assert.True(await db.DeveloperProfiles.AnyAsync(p => p.UserId == user.Id, TestContext.Current.CancellationToken));
}

[Fact]
public async Task Legacy_owner_email_claims_placeholder_preserving_existing_rows()
{
    // seed profile displayName "Owner Data" on placeholder via factory.CreateDbContext(); sign in owner@example.test; assert same user id, IsLegacyOwner true, data still visible via GET /api/v1/developer-profile.
}
[Fact] public async Task Unverified_or_sub_conflict_redirects_signin_error_without_cookie()
{
    // X-Test-Email-Verified: false, and separate case: existing user with same email different google sub -> redirect http://localhost:3000/signin?error=1, no cookie, audit auth.sign_in_denied.
}
[Fact] public async Task Signed_in_as_a_can_sign_in_as_b_without_stamp_conflict()
{
    // Sign in client as user-a@example.test (no skip header); then send GET /auth/login with X-Test-Email user-b@example.test on same client with cookie;
    // assert redirect success, cookie now belongs to B, B user/settings/profile rows exist and A rows remain untouched.
}
```

- [ ] **Step 2: Run `dotnet test tests/InterviewCoach.IntegrationTests --filter FullyQualifiedName~PublicRegistrationTests -v:q`; expect fail.**
- [ ] **Step 3: Implement account service, policies, auth setup/handler/audit changes, `/auth/me` email/onboardingCompleted, ApiClient helper and test updates (called direct `/auth/login` sites in AuthFlow/LoginChallenge/Bootstrap/DeveloperProfile/Settings/CareerProfile/Csrf updated to pass skip header where the test is not about onboarding).**
- [ ] **Step 4: Run `dotnet test -v:q`; expect pass (existing tests continue via skip-onboarding header).**
- [ ] **Step 5: Commit (`feat(auth): allow public Google registration and claim legacy owner`).**

### Task 3: Onboarding service, gate middleware, limited mode, bootstrap and /auth/me onboarding fields

**Covers:** R1, R3, R4, R5

**Files:**
- Create: `src/InterviewCoach.Application/Onboarding/OnboardingContracts.cs` (`OnboardingView`, `OnboardingStepsView`, `ProfileStepView`, `CareerProfilesStepView`, `GeminiKeyStepView`, `ConsentStepView`, `OnboardingSummary`, `OnboardingSteps` constants)
- Create: `src/InterviewCoach.Application/Settings/GeminiKeyContracts.cs` (`GeminiKeyMetadata`, `GeminiKeyStates`, `GeminiKeySources`; uses `KeyTiers`)
- Create: `src/InterviewCoach.Infrastructure/Users/GeminiKeyMetadataPolicy.cs` (`GeminiKeyMetadata Build(User user, UserGeminiApiKey? key)`)
- Create: `src/InterviewCoach.Infrastructure/Users/OnboardingService.cs`
- Create: `src/InterviewCoach.Api/Endpoints/OnboardingEndpoints.cs`
- Create: `src/InterviewCoach.Api/Security/OnboardingGate.cs`
- Modify: `src/InterviewCoach.Api/Program.cs` (register `OnboardingService`, map `OnboardingEndpoints`, `app.UseOnboardingGate()` after auth/authorization), `Endpoints/BootstrapEndpoints.cs`, `Endpoints/AuthEndpoints.cs`, `Endpoints/DeveloperProfileEndpoints.cs` (after successful `PUT` call `OnboardingService.SyncCompletionAsync`), `Endpoints/SettingsEndpoints.cs` (after successful `POST /consent` call `OnboardingService.SyncCompletionAsync`; reject/withdraw unchanged), `Errors/ProblemMapping.cs` (add overload `Problem(int statusCode, string code, string detail, IReadOnlyDictionary<string, object?>? extensions)` used by onboarding gate)
- Test: `tests/InterviewCoach.IntegrationTests/Onboarding/OnboardingGateTests.cs`

**Interfaces:**
- Consumes: Task 1 `UserCareerProfile`, `UserGeminiApiKey`, `AppDbContext`; existing `SettingsService`, `DeveloperProfileService`, `AiConsent`; Task 2 auth `user_id` claim.
- Produces:
  - `public sealed record OnboardingView(DateTimeOffset? CompletedAt, string? CurrentStep, OnboardingStepsView Steps);`
  - `OnboardingSteps.Profile = "profile"`, `CareerProfiles = "career-profiles"`, `GeminiKey = "gemini-key"`, `Consent = "consent"`.
  - `GeminiKeyMetadata(string State, string Source, string? MaskedKey, string? Tier, DateTimeOffset? VerifiedAt, DateTimeOffset? TierObservedAt, DateTimeOffset? InvalidatedAt, DateTimeOffset? RevokedAt, bool? AppManagedKeyEnabled)`; `GeminiKeyStates.Missing/Active/Invalid/Revoked`; `GeminiKeySources.Personal/AppManaged/None`.
  - `GeminiKeyMetadataPolicy.Build(User user, UserGeminiApiKey? key)` implementing exact resolution order in Global Constraints (mask `new string('•', 8) + key.KeyLast4` when last4 present; active personal; owner app-managed; invalid/revoked; missing).
  - `OnboardingService(AppDbContext db, ICurrentUser currentUser, SettingsService settings, TimeProvider clock)`:
    - `Task<OnboardingView> GetAsync(CancellationToken ct)` (derives all steps, always returns derived `currentStep` even after completion);
    - `Task<OnboardingView> SyncCompletionAsync(CancellationToken ct)` (sets `OnboardingCompletedAt = now` once when all four complete; returns view);
    - `Task<OnboardingView> AcknowledgeLimitedModeAsync(CancellationToken ct)` (sets `LimitedModeAcknowledgedAt = now`, calls SyncCompletion);
    - `Task<bool> IsGateOpenAsync(CancellationToken ct)` (`user.OnboardingCompletedAt != null`);
    - `Task<OnboardingSummary> GetSummaryAsync(CancellationToken ct)` -> `new(user.OnboardingCompletedAt != null, view.CurrentStep)`.
  - `OnboardingGate` allowlist per Global Constraints; authenticated incomplete non-allowlisted `/api/v1/*` returns `ProblemMapping.Problem(403, "ONBOARDING_REQUIRED", "Complete onboarding to continue.", new Dictionary<string, object?> { ["currentStep"] = view.CurrentStep })` (the new overload returns TypedResults.Problem with extensions). `OnboardingGate` never reads `X-Test-Skip-Onboarding` (there is no production/test header bypass in the gate); only the Testing-only `TestAuthHandler` in Task 2 handles that header by marking the test user completed at sign-in. All four completion-capable mutations call `SyncCompletionAsync`: `PUT /developer-profile` (Task 3), `POST /settings/consent` (Task 3), `PUT /career-profile-selections` (Task 4), `PUT /settings/gemini-key` (Task 5), plus limited-mode (Task 3 service method).
  - `POST /api/v1/onboarding/limited-mode` is mapped with `.RequireAuthorization()` and `.AddEndpointFilter<AntiforgerySetup.Filter>()`; body must be JSON object with boolean `acknowledge == true`; otherwise 400 ValidationProblem field `acknowledge`; success 200 `OnboardingView`.
  - Bootstrap JSON: existing fields + `onboarding { complete, currentStep }`, `primaryCareerProfileKey`, `selectedCareerProfileKeys`, `aiAccess { keyState, keySource, maskedKey, tier, limitedMode, aiAvailable }`; `aiAvailable = onboarding complete && ai consent current && usable credential` (personal active OR owner app-managed enabled); `limitedMode = onboarding complete && no usable credential`; key metadata via policy.
  - `/auth/me` returns `{ email, onboardingCompleted, onboardingStep }` (`onboardingCompleted = user.OnboardingCompletedAt != null`, `onboardingStep` derived first incomplete or null).

- [ ] **Step 1: Write failing gate/onboarding tests.**

```csharp
[Fact]
public async Task Incomplete_user_is_gated_and_deep_link_api_returns_current_step()
{
    using var host = factory.WithConfig(("AiConsent:CurrentVersion", "2026-12-19-user-keys"));
    var client = await SignedInNoOnboardingAsync(host, "gate1@example.test");
    var bootstrap = await client.GetFromJsonAsync<JsonElement>("/api/v1/bootstrap", TestContext.Current.CancellationToken);
    Assert.False(bootstrap.GetProperty("onboarding").GetProperty("complete").GetBoolean());
    Assert.Equal("profile", bootstrap.GetProperty("onboarding").GetProperty("currentStep").GetString());
    Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/developer-profile", TestContext.Current.CancellationToken)).StatusCode);
    var blocked = await client.GetAsync("/api/v1/interviews", TestContext.Current.CancellationToken);
    Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
    var problem = await blocked.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
    Assert.Equal("ONBOARDING_REQUIRED", problem.GetProperty("code").GetString());
    Assert.Equal("profile", problem.GetProperty("currentStep").GetString());
}

[Fact]
public async Task Limited_mode_requires_explicit_acknowledge_and_completes_when_other_steps_done()
{
    // PUT profile {displayName,currentRole}; POST limited-mode {} -> 400 errors.acknowledge; false -> 400; true -> 200 currentStep "consent";
    // seed a selected profile for this user via factory.CreateDbContext(userId) or use selections endpoint later; POST consent {version new} -> onboarding complete sticky; withdraw consent -> currentStep consent but complete stays true and /api/v1/interviews allowed.
}

[Fact]
public async Task Profile_saved_last_sets_completion_timestamp_and_opens_gate()
{
    // Complete selections (seed row), key (POST limited-mode true), consent (POST current version) first; PUT profile {displayName,currentRole};
    // GET /api/v1/onboarding -> completedAt non-null, currentStep null; GET /api/v1/interviews -> 200.
}
```

- [ ] **Step 2: Run `dotnet test --filter FullyQualifiedName~OnboardingGateTests -v:q`; expect fail.**
- [ ] **Step 3: Implement contracts, metadata policy, onboarding service, endpoints, gate middleware, bootstrap/me changes and Program wiring.**
- [ ] **Step 4: Run `dotnet test -v:q`; expect pass (existing tests use `X-Test-Skip-Onboarding`).**
- [ ] **Step 5: Commit (`feat(onboarding): add derived onboarding state, limited mode and API gate`).**

### Task 4: Career Profile selections API and replace default profile

**Covers:** R6

**Files:**
- Create: `src/InterviewCoach.Application/CareerProfiles/CareerProfileSelectionContracts.cs` (`SelectedCareerProfileView`, `CareerProfileSelectionsView`)
- Create: `src/InterviewCoach.Infrastructure/CareerProfiles/CareerProfileSelectionService.cs`
- Create: `src/InterviewCoach.Api/Endpoints/CareerProfileSelectionEndpoints.cs`
- Modify: `src/InterviewCoach.Api/Program.cs` (map endpoints), `src/InterviewCoach.Api/Endpoints/DeveloperProfileEndpoints.cs` (remove remaining legacy validation); update `tests/InterviewCoach.IntegrationTests/Endpoints/BootstrapTests.cs` (bootstrap exposes selections/primary; profileComplete semantics unchanged); ensure Task 1 removed `defaultCareerProfileKey` everywhere backend
- Test: `tests/InterviewCoach.IntegrationTests/CareerProfiles/CareerProfileSelectionTests.cs`; update `DeveloperProfileTests.cs` to assert no default field is persisted

**Interfaces:**
- Consumes: `AppDbContext`, `OnboardingService` (`SyncCompletionAsync`), `ICurrentUser`, `DocumentOutcome<T>`, `DocumentResults.ToHttp`, `ProblemMapping.Problem`.
- Produces:
  - `public sealed record SelectedCareerProfileView(string ProfileKey, string DisplayName, string Description, bool IsPrimary, DateTimeOffset SelectedAt);`
  - `public sealed record CareerProfileSelectionsView(IReadOnlyList<SelectedCareerProfileView> Profiles);`
  - `CareerProfileSelectionService(AppDbContext db, TimeProvider clock)`:
    - `Task<CareerProfileSelectionsView> ListAsync(CancellationToken ct)` ordered by `DisplayName` ordinal then `ProfileKey` ordinal;
    - `Task<DocumentOutcome<CareerProfileSelectionsView>> ReplaceAsync(JsonElement body, CancellationToken ct)` implementing validation precedence in Global Constraints; returns `Invalid(errors)` (400) or `Failed(409, "CAREER_PROFILE_SELECTION_REQUIRED", "Select at least one Career Profile.")`; success atomically replaces rows (`SelectedAt = now`, new primary flag) and returns view.
  - Routes `GET /api/v1/career-profile-selections` -> 200 view; `PUT /api/v1/career-profile-selections` (RequireAuthorization + antiforgery) -> 200 view / 400 / 409; on success calls `OnboardingService.SyncCompletionAsync`.
- Migration/FK from Task 1: `user_career_profiles` composite PK, partial unique primary index, FK career_profiles restrict, user cascade.

- [ ] **Step 1: Write failing selection contract tests.**

```csharp
[Fact]
public async Task Put_replaces_set_and_primary_then_empty_is_409()
{
    using var host = factory.WithConfig();
    var (client, token) = await ApiClient.SignedInAsync(host, email: "sel1@example.test");
    var put = await ApiClient.SendAsync(client, HttpMethod.Put, "/api/v1/career-profile-selections", token,
        new { profileKeys = new[] { "dotnet-backend-engineer", "ai-engineer" }, primaryProfileKey = "ai-engineer" });
    Assert.Equal(HttpStatusCode.OK, put.StatusCode);
    var body = await ApiClient.ReadJson(put);
    var profiles = body.GetProperty("profiles").EnumerateArray().ToArray();
    Assert.Equal(2, profiles.Length);
    Assert.True(profiles.Single(p => p.GetProperty("profileKey").GetString() == "ai-engineer").GetProperty("isPrimary").GetBoolean());
    var empty = await ApiClient.SendAsync(client, HttpMethod.Put, "/api/v1/career-profile-selections", token,
        new { profileKeys = Array.Empty<string>(), primaryProfileKey = "" });
    Assert.Equal(HttpStatusCode.Conflict, empty.StatusCode);
    Assert.Equal("CAREER_PROFILE_SELECTION_REQUIRED", (await ApiClient.ReadJson(empty)).GetProperty("code").GetString());
}
```

Add cases: duplicate/blank/over-80 key -> 400 errors.profileKeys; missing/blank primary on non-empty -> 400 errors.primaryProfileKey; unknown key -> 400 errors.profileKeys; primary not in set -> 400 errors.primaryProfileKey; removing primary while setting other primary succeeds; second user sees empty list; selected step completes onboarding.

- [ ] **Step 2: Run `dotnet test --filter FullyQualifiedName~CareerProfileSelectionTests -v:q`; expect fail.**
- [ ] **Step 3: Implement contracts/service/endpoints/wiring and sync onboarding completion.**
- [ ] **Step 4: Run `dotnet test -v:q`; expect pass.**
- [ ] **Step 5: Commit (`feat(career-profiles): add user-owned profile selections and primary profile`).**

### Task 5: Versioned key encryption, Gemini error classifier, key verification and key endpoints

**Covers:** R7, R8

**Files:**
- Create: `src/InterviewCoach.Infrastructure/Security/UserKeyEncryptionOptions.cs`, `IUserKeyCipher.cs`, `EncryptedKey.cs`, `AesGcmUserKeyCipher.cs`
- Create: `src/InterviewCoach.Infrastructure/Ai/GeminiErrorKind.cs`, `GeminiErrorInfo.cs`, `GeminiErrorClassifier.cs`
- Create: `src/InterviewCoach.Application/Settings/IGeminiKeyVerifier.cs`, `GeminiKeyVerificationKind.cs`, `GeminiKeyVerification.cs`
- Create: `src/InterviewCoach.Infrastructure/Ai/GeminiKeyVerifier.cs`
- Create: `src/InterviewCoach.Infrastructure/Users/GeminiKeyService.cs`
- Create: `src/InterviewCoach.Api/Endpoints/GeminiKeyEndpoints.cs`
- Modify: `src/InterviewCoach.Api/Program.cs` (register options/cipher/verifier/scoped `GeminiKeyService`, map endpoints), `src/InterviewCoach.Api/Health/RequiredConfig.cs` (validate active encryption key config)
- Test: `tests/InterviewCoach.UnitTests/Security/UserKeyCipherTests.cs`, `tests/InterviewCoach.UnitTests/Ai/GeminiErrorClassifierTests.cs`, `tests/InterviewCoach.IntegrationTests/Settings/GeminiKeyEndpointTests.cs`, `tests/InterviewCoach.IntegrationTests/Infrastructure/CapturingLoggerProvider.cs` (recording logger provider wired via `ApiFactory.WithLogCapture`/`WithWebHostBuilder(builder.ConfigureLogging(logging => logging.AddProvider(provider)))` to capture all log messages), update `tests/InterviewCoach.UnitTests/Health/RequiredConfigTests.cs` (base `Configuration()` includes `UserKeyEncryption:ActiveVersion=1` and a valid 32-byte `UserKeyEncryption:Keys:1`); add ApiFactory defaults `UserKeyEncryption:ActiveVersion=1`, `UserKeyEncryption:Keys:1=<base64 32 bytes>` (keep `AiConsent:CurrentVersion` unchanged until Task 10); provide `WithGeminiKeyVerifier(FakeGeminiKeyVerifier)` helper

**Interfaces:**
- Consumes: `AppDbContext`, `ICurrentUser`, `User`, `UserGeminiApiKey`, `GeminiKeyMetadataPolicy`, `OnboardingService`, `GeminiOptions`, `GeminiKeyContracts` (`GeminiKeyStates`, `GeminiKeySources`, `KeyTiers`), `TimeProvider`, `DocumentOutcome<T>`.
- Produces:
  - `UserKeyEncryptionOptions { int ActiveVersion; Dictionary<string,string> Keys; byte[] GetKey(int version); bool IsValid(out string? error); }` + static `FromConfiguration(IConfiguration)`; active version key must decode to 32 bytes.
  - `EncryptedKey(byte[] Ciphertext, byte[] Nonce, byte[] Tag, int KeyVersion)`; `IUserKeyCipher { EncryptedKey Encrypt(Guid userId, string plaintext); string Decrypt(Guid userId, EncryptedKey encrypted); bool NeedsUpgrade(EncryptedKey encrypted); }`; `AesGcmUserKeyCipher(UserKeyEncryptionOptions options)` uses 12-byte nonce, 16-byte tag, AAD UTF8 `"user-gemini-key:" + userId.ToString("D")`; decrypt uses key for `encrypted.KeyVersion`; `NeedsUpgrade` = `KeyVersion != ActiveVersion`.
  - `GeminiErrorKind { BillingRequired, KeyInvalid, FreeTierQuota, RateLimited, QuotaExceeded, ProviderError, Transient }`; `GeminiErrorInfo(GeminiErrorKind Kind, string? Tier, int? RetryAfterSeconds)`; `GeminiErrorClassifier.Classify(HttpStatusCode status, string? body, string? retryAfterHeader)` implementing ordered rules + structured parsing in Global Constraints (JSON parse tolerant; never returns body text).
  - `GeminiKeyVerificationKind { Valid, InvalidKey, BillingRequired, QuotaLimited, Failed, Unavailable }`; `GeminiKeyVerification(GeminiKeyVerificationKind Kind, string? Tier = null)`; `IGeminiKeyVerifier { Task<GeminiKeyVerification> VerifyAsync(string apiKey, CancellationToken ct); }`; `GeminiKeyVerifier(HttpClient http, GeminiOptions options)` calls `GET {BaseUrl}/{options.ApiVersion}/models/{Uri.EscapeDataString(options.EconomyModelId)}` with `x-goog-api-key`; maps 2xx only when the response body parses as a JSON object with a non-empty string `name` property (expected Gemini model object) -> Valid, otherwise 2xx unparseable/unexpected body -> Failed; 429 QuotaLimited with classifier tier; billing BillingRequired; key invalid InvalidKey; other 4xx Failed; 5xx/timeout/network Unavailable.
  - `GeminiKeyService(AppDbContext db, ICurrentUser currentUser, IUserKeyCipher cipher, IGeminiKeyVerifier verifier, TimeProvider clock)`:
    - `Task<GeminiKeyMetadata> GetAsync(CancellationToken ct)`
    - `Task<DocumentOutcome<GeminiKeyMetadata>> SaveAsync(JsonElement body, CancellationToken ct)` validation field `apiKey` (messages: `Enter your Gemini API key.` / `API key must be 500 characters or fewer.` / `Remove control characters from the API key.`), verify, on Valid/QuotaLimited upsert row (mask last4, encrypted, KeyVersion, status active, verifiedAt now, tier/tierObservedAt, clear invalidated/revoked/limited-mode, disable owner app-managed), return metadata; failures per Global Constraints 422/402/502/503 no changes.
    - `Task<DocumentOutcome<GeminiKeyMetadata>> RevokeAsync(CancellationToken ct)` wipe material, status revoked/revokedAt now if row exists, always owner `AppManagedKeyEnabled = false`, return metadata as Ok;
    - `Task<DocumentOutcome<GeminiKeyMetadata>> SetAppManagedAsync(JsonElement body, CancellationToken ct)` owner check first (403 `OWNER_ONLY` detail `Only the account owner can change the app-managed Gemini key.`), body object + bool `enabled` else Invalid `enabled` (`Send true or false.`), set flag, return metadata Ok.
  - Routes: `/api/v1/settings/gemini-key` GET/PUT/DELETE (antiforgery on PUT/DELETE), `/api/v1/settings/gemini-key/app-managed` PUT (antiforgery); after successful Save/Revoke/SetAppManaged call `OnboardingService.SyncCompletionAsync` and return metadata/problem.
- `RequiredConfig.Missing`/readiness adds `"UserKeyEncryption:ActiveVersion"` and validates `$"UserKeyEncryption:Keys:{ActiveVersion}"` decodes 32 bytes; missing -> readiness 503.

- [ ] **Step 1: Write failing unit and integration tests.**

```csharp
// UserKeyCipherTests.cs
[Fact] public void Encrypt_roundtrips_and_aad_blocks_user_swap()
{
    var options = UserKeyEncryptionOptions.FromConfiguration(ConfigWithKey(version: 1, keyByte: 7));
    var cipher = new AesGcmUserKeyCipher(options);
    var a = Guid.NewGuid(); var b = Guid.NewGuid();
    var encrypted = cipher.Encrypt(a, "AIza-secret-value-1234");
    Assert.NotEqual("AIza-secret-value-1234", Convert.ToBase64String(encrypted.Ciphertext));
    Assert.Equal("AIza-secret-value-1234", cipher.Decrypt(a, encrypted));
    Assert.ThrowsAny<CryptographicException>(() => cipher.Decrypt(b, encrypted));
    encrypted.Ciphertext[0] ^= 0xFF;
    Assert.ThrowsAny<CryptographicException>(() => cipher.Decrypt(a, encrypted));
}

// GeminiErrorClassifierTests.cs
[Theory]
[InlineData(403, """{"error":{"status":"PERMISSION_DENIED","details":[{"reason":"BILLING_NOT_ENABLED"}]}}""", GeminiErrorKind.BillingRequired, null)]
[InlineData(403, """{"error":{"status":"PERMISSION_DENIED"}}""", GeminiErrorKind.KeyInvalid, null)]
[InlineData(400, """{"error":{"status":"INVALID_ARGUMENT","details":[{"reason":"API_KEY_INVALID"}]}}""", GeminiErrorKind.KeyInvalid, null)]
[InlineData(400, """{"error":{"code":400}}""", GeminiErrorKind.ProviderError, null)]
[InlineData(429, """{"error":{"status":"RESOURCE_EXHAUSTED","details":[{"violations":[{"quotaId":"GenerateContentFreeTier"}]}] }}""", GeminiErrorKind.FreeTierQuota, "free")]
public void Classifies_in_order(HttpStatusCode? _, string body, GeminiErrorKind kind, string? tier) { /* status cast from literal helper */ }
```

Integration `GeminiKeyEndpointTests` (with `FakeGeminiKeyVerifier` recording keys and a `CapturingLoggerProvider` host): PUT valid `"AIza-test-secret-9876"` -> 200 active personal masked `••••••••9876`; raw DB row ciphertext/nonce/tag set and none contains UTF8/ASCII key; response body does not contain key; captured logs for success, invalid-key, and verification-failed (unexpected 2xx body) paths never contain `"AIza-test-secret-9876"` or base64 ciphertext; verification 2xx with non-JSON body / JSON without string `name` -> 502 `GEMINI_KEY_VERIFICATION_FAILED` (nothing saved); invalid -> 422 `GEMINI_KEY_INVALID` active row unchanged; billing -> 402; failed -> 502; unavailable -> 503; 429 with tier free -> 200 active tier free with tierObservedAt; revoke -> 204 GET revoked material null, owner flag false; second DELETE -> 204 idempotent, no key material; owner app-managed metadata active/app_managed/masked null; owner toggle 200, non-owner 403 `OWNER_ONLY`; input validation 400 errors.apiKey; rotation: active version 2 decrypts v1 ciphertext.

- [ ] **Step 2: Run `dotnet test --filter "FullyQualifiedName~UserKeyCipherTests|FullyQualifiedName~GeminiErrorClassifierTests|FullyQualifiedName~GeminiKeyEndpointTests" -v:q`; expect fail.**
- [ ] **Step 3: Implement options/cipher/classifier/verifier/key service/endpoints/DI/RequiredConfig.**
- [ ] **Step 4: Run `dotnet test -v:q`; expect pass.**
- [ ] **Step 5: Commit (`feat(keys): add encrypted per-user Gemini key lifecycle and classifier`).**

### Task 6: Per-user credential resolution in GeminiProvider and Live issuer, error mapping and tier persistence

**Covers:** R8, R9, R10, R11, R12

**Files:**
- Create: `src/InterviewCoach.Application/Ai/IGeminiCredentialProvider.cs`, `AiCredential.cs`
- Modify: `src/InterviewCoach.Application/Ai/AiErrors.cs` (add `AiKeyMissingException`, `AiKeyInvalidException`, `AiKeyRevokedException`, `AiFreeTierQuotaException(int retryAfterSeconds)`, `AiRateLimitException(int retryAfterSeconds)`, `AiBillingRequiredException`, `AiQuotaExceededException(int retryAfterSeconds)`)
- Create: `src/InterviewCoach.Infrastructure/Users/GeminiCredentialProvider.cs`
- Modify: `src/InterviewCoach.Infrastructure/Ai/GeminiProvider.cs`, `GeminiLiveTokenIssuer.cs`, `src/InterviewCoach.Api/Errors/ProblemMapping.cs`, `src/InterviewCoach.Api/Program.cs` (register `IGeminiCredentialProvider` scoped), `src/InterviewCoach.Infrastructure/Interviews/TranscriptSegmentService.cs` (capture `ICurrentUser.RequireUserId()` before the fire-and-forget evaluation and inside `EvaluateInBackgroundAsync` wrap the work in `using (UserContext.Impersonate(userId))` before `evaluations.EvaluateAsync(...)` so its child DI scopes preserve the initiating user after HttpContext clears; add `ICurrentUser` constructor parameter), `src/InterviewCoach.Infrastructure/Interviews/AnswerEvaluationService.cs` and `PracticeDrillService.cs` (capture `ICurrentUser.RequireUserId()` before creating any child scope or verify the active impersonation/user context flows; wrap child-scope work in `UserContext.Impersonate(userId)` for detached paths)
- Test: update `tests/InterviewCoach.UnitTests/Ai/GeminiProviderTests.cs`, `tests/InterviewCoach.IntegrationTests/Ai/GeminiLiveTokenSpikeTests.cs`, `tests/InterviewCoach.IntegrationTests/Ai/GeminiLiveSmokeTests.cs`; create `tests/InterviewCoach.UnitTests/Ai/GeminiProviderKeyTests.cs`, `tests/InterviewCoach.UnitTests/Users/GeminiCredentialProviderTests.cs` (including lazy upgrade: old-version ciphertext is re-encrypted with active version and `EncryptionKeyVersion` updated on resolve), `tests/InterviewCoach.UnitTests/Ai/ProblemMappingTests.cs`, `tests/InterviewCoach.IntegrationTests/Users/AiCredentialIsolationTests.cs`, `tests/InterviewCoach.IntegrationTests/Interviews/TranscriptSegmentBackgroundTests.cs` (detached voice evaluation uses initiating user's key/credential after the request scope/HttpContext ends; register fake `IGenerativeAIProvider` capturing current user/credential and assert evaluation runs under the interview owner via `UserContext.Impersonate`)

**Interfaces:**
- Consumes: Task 5 `IUserKeyCipher`, `UserKeyEncryptionOptions`, `GeminiErrorClassifier`, `GeminiErrorInfo`; `AppDbContext`, `ICurrentUser`, `GeminiOptions`, `KeyTiers`, `KeySources`, `KeyStatuses`.
- Produces:
  - `public sealed record AiCredential(Guid UserId, string ApiKey, string Source, string Tier);`
  - `IGeminiCredentialProvider { Task<AiCredential> ResolveAsync(CancellationToken ct); Task MarkInvalidAsync(AiCredential credential, CancellationToken ct); Task RecordTierAsync(AiCredential credential, string tier, CancellationToken ct); }`
  - `GeminiCredentialProvider(AppDbContext db, ICurrentUser currentUser, IUserKeyCipher cipher, GeminiOptions options, TimeProvider clock)`:
    - resolve current user; personal active row: decrypt with stored version; on `CryptographicException`/missing key version or plaintext failure mark row invalid (`status=invalid`, wipe material, `invalidated_at=now`, `tier` unchanged, save) then throw `AiKeyInvalidException`; if `cipher.NeedsUpgrade` re-encrypt with active version/version update and save; return `AiCredential(userId, plaintext, KeySources.Personal, row.Tier)`.
    - else if user `IsLegacyOwner && AppManagedKeyEnabled` and `!string.IsNullOrWhiteSpace(options.ApiKey)` -> `AiCredential(user.Id, options.ApiKey, KeySources.AppManaged, user.AppManagedKeyTier)`.
    - else if personal row `invalid` -> throw `AiKeyInvalidException`; `revoked` -> throw `AiKeyRevokedException`; no row -> throw `AiKeyMissingException`.
    - `MarkInvalidAsync`: personal -> wipe row/set invalid/invalidated_at/save; app-managed -> no row mutation.
    - `RecordTierAsync`: personal active row -> set `Tier`/`TierObservedAt`; app-managed -> set user `AppManagedKeyTier`/`AppManagedKeyTierObservedAt`; save.
  - `GeminiProvider(HttpClient, GeminiOptions, IUsageLedger, IAiConsentReader, IAiBudgetGuard, IGeminiCredentialProvider, TimeProvider, ILogger<GeminiProvider>)`: order consent -> resolve credential -> budget -> attempts; `SendAsync` uses `credential.ApiKey` header; classifier handling per Global Constraints; structured quota/billing/key errors are thrown immediately without retry; bare 429/5xx/timeout keep existing bounded retry; on key invalid call `MarkInvalidAsync`, then throw `AiKeyInvalidException`; on FreeTierQuota/paid evidence call `RecordTierAsync`; exception messages fixed from `AiErrors`.
  - `GeminiLiveTokenIssuer(HttpClient, GeminiOptions, IGeminiCredentialProvider, TimeProvider)`: resolves credential each `IssueAsync`, sends user key header; uses same classifier/error methods (record/mark/tier) and throws the same `AiException` types; success unchanged token payload/locks.
  - `ProblemMapping.ToProblem` maps every new exception with exact status/code/detail/extension from Global Constraints.
- All existing call sites (`DocumentAnalyzer`, `InterviewTurnService`, `AnswerEvaluationService`, `PracticeDrillService` child scope, `ReportService`, `PrepBriefService`, `CodingAttemptService`, `StudyGenerationService`, `LiveTokenService`) keep their public behavior; in-request child scopes inherit `ICurrentUser` through AsyncLocal/HttpContext, while detached background evaluation in `TranscriptSegmentService` captures the initiating `userId` and wraps its work in `UserContext.Impersonate(userId)` (Application layer static, visible to Infrastructure and Api) so `AppDbContext` and `GeminiCredentialProvider` resolve the initiating user after the HTTP request completes.

- [ ] **Step 1: Write failing provider/key tests.**

```csharp
[Fact]
public async Task Missing_key_throws_without_http_or_ledger_and_live_issuer_uses_user_key()
{
    var handler = new StubHandler(_ => Response(HttpStatusCode.OK, Reply(Valid)));
    var provider = CreateProvider(handler, credentials: new FakeCredentialProvider(new AiKeyMissingException()));
    await Assert.ThrowsAsync<AiKeyMissingException>(() => provider.GenerateStructuredAsync<Answer>(Request(), Ct));
    Assert.Equal(0, handler.Calls);
    Assert.Empty(ledger.Records);

    var liveHandler = new StubHandler(_ => Response(HttpStatusCode.OK, """{"name":"auth_tokens/x"}"""));
    var live = new GeminiLiveTokenIssuer(new HttpClient(liveHandler), Options("app-key"), new FixedCredentialProvider(
        new AiCredential(Guid.NewGuid(), "user-live-key", KeySources.Personal, KeyTiers.Unknown)), TimeProvider.System);
    await live.IssueAsync(new LiveTokenRequest(Guid.NewGuid(), "live-model", "instruction"), Ct);
    Assert.Equal("user-live-key", Assert.Single(liveHandler.ApiKeys));
}

[Fact]
public async Task Free_tier_429_records_tier_and_does_not_retry()
{
    var credentials = new RecordingCredentialProvider(new AiCredential(Guid.NewGuid(), "user-key", KeySources.Personal, KeyTiers.Unknown));
    var handler = new StubHandler(_ => Response(HttpStatusCode.TooManyRequests,
        """{"error":{"status":"RESOURCE_EXHAUSTED","details":[{"violations":[{"quotaId":"GenerateContentFreeTier"}]}]}}"""));
    var provider = CreateProvider(handler, credentials: credentials);
    var ex = await Assert.ThrowsAsync<AiFreeTierQuotaException>(() => provider.GenerateStructuredAsync<Answer>(Request(), Ct));
    Assert.Equal(1, handler.Calls);
    Assert.Equal(KeyTiers.Free, Assert.Single(credentials.TierRecords).Tier);
}
```

Add cases: options app key differs from credential key uses credential; missing/invalid/revoked throw before HTTP/ledger; key invalid 400 marks invalid and throws `AiKeyInvalidException`; billing 403 does not mark invalid; generic 400 -> `AiProviderException`; structured rate limit retryAfterSeconds parsed and no retry; quota exceeded; paid marker persists paid; log capture contains no key/provider body; ProblemMapping exact status/code/detail for all new exceptions. Integration `AiCredentialIsolationTests`: host with fake Gemini HTTP handler and key verifier fake; user A and B complete onboarding (skip header) + PUT keys + accept consent; each creates/analyzes own JD; handler observes A request header = A key and B = B key; usage rows have respective `user_id`; user C no key gets 409 `GEMINI_KEY_MISSING` with zero additional Gemini HTTP calls though app key configured; legacy owner without personal key calls with app key; Live token issue routes per-user key (or unit covers plus integration owner/no-key).

- [ ] **Step 2: Run `dotnet test --filter "FullyQualifiedName~GeminiProvider|FullyQualifiedName~ProblemMapping|FullyQualifiedName~AiCredentialIsolation" -v:q`; expect fail.**
- [ ] **Step 3: Implement credential provider, provider/issuer changes, exceptions/mapping, DI and update existing unit test constructors with fake credential providers.**
- [ ] **Step 4: Run `dotnet test -v:q`; expect pass.**
- [ ] **Step 5: Commit (`feat(ai): route Gemini text and Live calls through per-user credentials`).**

### Task 7: Complete tenant isolation for raw SQL, caches, ledger and test reset

**Covers:** R3

**Files:**
- Modify raw SQL/query sites: `src/InterviewCoach.Infrastructure/Ai/UsageLedger.cs`, `Documents/DocumentAnalyzer.cs`, `Interviews/InterviewSweep.cs`, `Interviews/InterviewPause.cs`, `Interviews/InterviewService.cs`, `Interviews/InterviewTurnService.cs`, `Interviews/ReportService.cs`, `Interviews/TranscriptSegmentService.cs`, `Interviews/PracticeDrillService.cs`, `Interviews/AnswerEvaluationService.cs`, `Study/StudyGenerationService.cs`, `Progress/LearningRecommendationWriter.cs`, `Progress/LearningRecommendationService.cs`, `Progress/LearningPlanService.cs`
- Modify: `src/InterviewCoach.Api/Endpoints/TestResetEndpoints.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Security/TenantIsolationTests.cs`, `tests/InterviewCoach.IntegrationTests/Ai/LedgerIsolationTests.cs`; update `tests/InterviewCoach.IntegrationTests/Endpoints/TestResetEndpointTests.cs`, `Deletion/DeletionTestBase.cs`, `Infrastructure/ApiFactory.cs`, `Interviews/InterviewTestBase.cs` (`UsageLedger` constructor), `Documents/AnalysisFlowTests.cs` and `Documents/DocumentAnalyzerTests.cs` (`DocumentAnalyzer` constructor), `Progress/ProgressEndpointTests.cs` and `Interviews/ReportTests.cs` (`LearningRecommendationWriter` constructor)

**Interfaces:**
- Consumes: Task 1 `AppDbContext` filters/stamping, Task 6 credential provider; existing service signatures unchanged.
- Produces:
  - Every raw SQL statement/`FromSql` locking read has `user_id` in its column list/predicate (or reads through user-filtered EF). `UsageLedger` gets `ICurrentUser`; reservation `INSERT` includes `user_id` and `ON CONFLICT (user_id, operation_id) DO UPDATE`; Release/Reconcile/ReReserve update `WHERE id = ... AND user_id = {userId}`; usage `INSERT` includes `user_id` and `ON CONFLICT (user_id, operation_id) DO NOTHING`.
  - `DocumentAnalyzer` cache upsert SQL includes `user_id` conflict target `(user_id, kind, text_hash, parser_version, prompt_version, model_id)` and stores current user.
  - `LearningRecommendationWriter` raw SQL includes `user_id` and `ON CONFLICT (user_id, career_profile_id, dedupe_key)`; `LearningPlanService` raw insert includes `user_id` and `ON CONFLICT (user_id, career_profile_id, competency_key)`.
  - All row-lock selects (`practice_drills`, `study_workspaces`, `answer_evaluations`, `interviews`) add `AND user_id = {userId}`.
  - `TestResetEndpoints.Reset` resets whole test DB: deletes all user-owned rows, key rows, non-placeholder users and tombstones/audit, recreates placeholder legacy owner + default `app_settings`/`developer_profile`, preserves career/skill reference rows and data-protection keys, resets storage; testing-only registration unchanged.
- Test helper updates: ApiFactory config for rate limits added Task 9; DeletionTestBase/raw seed SQL includes `user_id` columns (legacy owner id default or context user id).

- [ ] **Step 1: Write failing isolation tests.**

```csharp
[Fact]
public async Task User_b_cannot_read_change_delete_or_infer_user_a_resources()
{
    using var host = factory.WithConfig(("TestStorage:Enabled", "true"));
    var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: "iso-a@example.test");
    var (clientB, tokenB) = await ApiClient.SignedInAsync(host, email: "iso-b@example.test");
    var created = await ApiClient.SendAsync(clientA, HttpMethod.Post, "/api/v1/job-descriptions", tokenA,
        new { title = "A private JD", rawText = "unique A text" });
    Assert.Equal(HttpStatusCode.Created, created.StatusCode);
    var id = (await ApiClient.ReadJson(created)).GetProperty("id").GetGuid();
    Assert.Equal(HttpStatusCode.NotFound, (await clientB.GetAsync($"/api/v1/job-descriptions/{id}", TestContext.Current.CancellationToken)).StatusCode);
    Assert.Equal(HttpStatusCode.NotFound, (await ApiClient.SendAsync(clientB, HttpMethod.Put, $"/api/v1/job-descriptions/{id}", tokenB, new { title = "hacked" })).StatusCode);
    Assert.Equal(HttpStatusCode.NotFound, (await ApiClient.SendAsync(clientB, HttpMethod.Delete, $"/api/v1/job-descriptions/{id}", tokenB, new { })).StatusCode);
    var listB = await ApiClient.ReadJson(await clientB.GetAsync("/api/v1/job-descriptions", TestContext.Current.CancellationToken));
    Assert.Equal(0, listB.GetArrayLength());
}

[Fact]
public async Task Two_users_analyzing_identical_text_get_separate_cache_and_ledger_rows()
{
    // host with fake Gemini HTTP handler returning valid JD analysis; users A/B save identical rawText and POST /analyze (force);
    // assert document_analysis_cache has 2 rows with different user_id, ai_usage_ledger has 2 operation rows (one per user_id), and budget spent for each is independent.
}
```

Also cover interviews/turns/reports/transcripts/practice/prep-briefs/coding/progress/study/settings/profile/settings/consent/usage-budget isolation and TestReset resets all users/recreates placeholder.

- [ ] **Step 2: Run `dotnet test --filter "FullyQualifiedName~TenantIsolationTests|FullyQualifiedName~LedgerIsolationTests|FullyQualifiedName~TestResetEndpointTests" -v:q`; expect fail.**
- [ ] **Step 3: Update every raw SQL/FromSql site per Interfaces and rewrite TestResetEndpoints; update test fixtures raw seed SQL.**
- [ ] **Step 4: Run `dotnet test -v:q`; expect pass.**
- [ ] **Step 5: Commit (`feat(security): scope every query, raw SQL path and test reset per user`).**

### Task 8: Account export, account deletion, per-user delete-all and multi-user tombstone replay

**Covers:** R15

**Files:**
- Create: `src/InterviewCoach.Infrastructure/Users/AccountExportService.cs`
- Create: `src/InterviewCoach.Api/Endpoints/AccountEndpoints.cs`
- Modify: `src/InterviewCoach.Infrastructure/Deletion/DeletionTombstoneWriter.cs`, `DeletionService.cs`, `src/InterviewCoach.Api/Endpoints/DeletionEndpoints.cs`, `src/InterviewCoach.Api/Program.cs`, `scripts/replay-tombstones.mjs`
- Test: `tests/InterviewCoach.IntegrationTests/Deletion/AccountDeletionTests.cs`, `AccountExportTests.cs`, update `AllDataDeletionTests.cs`, `Deletion/DeletionTestBase.cs`, `tests/InterviewCoach.UnitTests/Deletion/DeletionTombstoneWriterTests.cs`, `scripts/replay-tombstones.test.mjs`

**Interfaces:**
- Consumes: Task 1 user_ids/tables, Task 3 `OnboardingService` not needed, existing `IDocumentStorage`, `RecentSignIn.Filter`, `AntiforgerySetup.Filter`, `DeletionErrors`, `ProblemMapping`.
- Produces:
  - `AccountExportService(AppDbContext db, ICurrentUser currentUser, TimeProvider clock) : Task<byte[]> ExportAsync(CancellationToken ct)` returning UTF-8 JSON with exact R15 sections (`exportedAt`, `account`, `developerProfile`, `settings`, `careerProfileSelections`, `geminiKey` metadata only, `jobDescriptions` with versions/analyses, `resumes` with extractedText/analysis metadata no bytes, `interviews` with turns/transcriptSegments/evaluations/reports, `practiceDrills`, `prepBriefs`, `codingAttempts`, `skillAssessments`, `learningRecommendations`, `learningPlanItems`, `studyWorkspaces` children, `usageLedger` rows); uses filtered EF context only.
  - `AccountEndpoints.Map`: `GET /api/v1/account/export` (RequireAuthorization) sets `Cache-Control: no-store` on the response and returns `Results.File(bytes, "application/json", "interview-coach-export.json")`; `DELETE /api/v1/account` (RequireAuthorization + antiforgery + RecentSignIn, body `DeleteAllInput`) -> 400 `CONFIRMATION_REQUIRED` when not `"DELETE"`, calls `DeletionService.DeleteAccountAsync`, on success `SignOutAsync(AuthSetup.CookieScheme)` and `Results.NoContent()`.
  - `DeletionTombstoneWriter.WriteAsync(string segment, string entityType, string entityId, Guid userId, CancellationToken ct)` payload `{ entityType, entityId, userId, deletedAt }` (camelCase Web JSON) at existing key path.
  - `DeletionService` injects `ICurrentUser`; `DeleteInterview/JobDescription/Resume` find within filtered context (404 cross-user), pass userId to tombstones, tombstone mirror SQL includes `user_id`; individual tombstone `Audit` includes `UserId = userId` via AuditEvent property (not IAuditLog).
  - `DeleteAllAsync` per-user: filtered queries; delete current user's `UserCareerProfiles` selection rows and personal `UserGeminiApiKeys` row; reset profile fields (without default key), settings fields, consents; clear `LimitedModeAcknowledgedAt` and `OnboardingCompletedAt`; set owner flag `AppManagedKeyEnabled = true`, non-owner `false`; tombstone `all` with `userId`; insert mirror with user_id; audit `data.deleted` with user_id; R2 object deletes filtered to user's resume versions; keeps User row.
  - `DeleteAccountAsync(CancellationToken ct)`: current user; write account tombstone segment `accounts`, entityType `"account"`, entityId userId, R2 key `deletion-ledger/YYYY/MM/accounts/<userId>.json`; collect current user's resume R2 keys; delete objects (failure -> storage failed no DB); transaction: remove User row (DB cascades all user-owned rows incl key), insert tombstone mirror with user_id, audit `account.deleted` subject `account` id userId user_id userId; commit; return Ok.
  - `scripts/replay-tombstones.mjs`: `ENTITY_TYPES` includes `account`; segments include `accounts`; `validateTombstone` reads optional `userId` (required for account, default `00000000-0000-0000-0000-000000000001`, validate UUID); `buildReplaySql` scopes `all` reset to user and includes explicit user-scoped deletes/updates for content tables plus `user_career_profiles` selections, `user_gemini_api_keys` row deletion, settings/profile resets, consents/limited-mode/onboarding clear, and owner `app_managed_key_enabled = true`/non-owner false reset; adds `account` delete SQL, tombstone/audit inserts include `user_id`, countByType includes accounts, resume key collection scoped to tombstone user; legacy payload fallback.
  - `DeletionErrors.ConfirmationRequired` existing error is reused for account confirm; `OWNER_ONLY` belongs to Task 5's key service.

- [ ] **Step 1: Write failing integration + script tests.**

```csharp
[Fact]
public async Task Account_delete_removes_only_that_user_key_data_and_r2_objects_and_blocks_old_cookie()
{
    using var host = factory.WithConfig(("TestStorage:Enabled", "true"));
    var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: "del-a@example.test");
    var (clientB, tokenB) = await ApiClient.SignedInAsync(host, email: "del-b@example.test");
    // seed a job description for each; save key for A via fake verifier or direct encryption helper; upload/seed resume with object for A
    var bad = await ApiClient.SendAsync(clientA, HttpMethod.Delete, "/api/v1/account", tokenA, new { confirm = "NOPE" });
    Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    var deleted = await ApiClient.SendAsync(clientA, HttpMethod.Delete, "/api/v1/account", tokenA, new { confirm = "DELETE" });
    Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    Assert.Equal(HttpStatusCode.Unauthorized, (await clientA.GetAsync("/auth/me", TestContext.Current.CancellationToken)).StatusCode);
    // assert user A row + key row + content rows gone; user B rows and R2 object still present; deletion_tombstones has account row with user_id=A and r2_ledger_key accounts path
    // re-register del-a@example.test with the same sub -> new non-owner user id with empty data, not the deleted id
}
```

Additional tests in this task: `DELETE /api/v1/account` without CSRF token -> 400; with old `issued_at` (>15 min) -> 403 `REAUTH_REQUIRED` nothing deleted; storage `DeleteAsync` throwing -> 502 `DELETION_STORAGE_FAILED` and user/rows remain; legacy owner deletes account on an isolated database then same `AllowedGoogleEmail` signs in again -> fresh non-owner user with `IsLegacyOwner=false` and `AppManagedKeyEnabled=false` and no app-managed privilege; export response includes `Cache-Control: no-store`; delete-all assertion that `user_career_profiles` selection rows are gone and onboarding career-profiles step is incomplete again; replay script cases per Interfaces (including `all` selection/key/limited-mode/onboarding/owner-flag SQL).

Export test: `GET /api/v1/account/export` for A has `Content-Disposition attachment; filename=interview-coach-export.json`, includes A sections, excludes B rows, `geminiKey.maskedKey == "••••••••1234"` and serialized bytes do not contain plaintext/ciphertext base64. Delete-all test: A key row deleted, limited/onboarding cleared, owner flag reset appropriately, B untouched. `DeletionTombstoneWriterTests` assert payload has `userId` for every type. `replay-tombstones.test.mjs` add: user-scoped all reset SQL contains `WHERE user_id = '...'` for owner and not global; account tombstone validation requires userId, SQL deletes user and descendants, audit/tombstone inserts include user_id; legacy payload defaults legacy owner id; dry-run/count includes accounts; resume key query scoped.

- [ ] **Step 2: Run `dotnet test --filter "FullyQualifiedName~AccountDeletionTests|FullyQualifiedName~AccountExportTests|FullyQualifiedName~AllDataDeletionTests|FullyQualifiedName~DeletionTombstoneWriterTests" -v:q` and `node --test scripts/replay-tombstones.test.mjs`; expect fail.**
- [ ] **Step 3: Implement export service/endpoints, deletion changes, tombstone writer/service/replay script and update existing deletion tests/fixtures.**
- [ ] **Step 4: Run tests again; expect pass.**
- [ ] **Step 5: Commit (`feat(account): add account export/delete and user-scoped tombstones`).**

### Task 9: Rate limiting, rejected-response shape and global safe error handler

**Covers:** R14

**Files:**
- Create: `src/InterviewCoach.Api/Security/RateLimitOptions.cs`, `AuthIpRateLimitMiddleware.cs`, `GeminiKeyRateLimitFilter.cs`, `RateLimitSetup.cs` (policy `"account"` and global per-user fallback; registers the two partitioned limiters used by `GeminiKeyRateLimitFilter`)
- Create: `src/InterviewCoach.Api/Errors/GlobalExceptionHandler.cs`
- Modify: `src/InterviewCoach.Api/Program.cs` (options bind `RateLimiting:*`; `UseAuthIpRateLimit()` after origin lock before authentication; `UseAuthentication`, `UseAuthorization`, `UseRateLimiter()`, `UseOnboardingGate()`; add exception handler/problem details), `src/InterviewCoach.Api/Endpoints/GeminiKeyEndpoints.cs` (add `GeminiKeyRateLimitFilter` to `PUT` and `DELETE` `/api/v1/settings/gemini-key`), `src/InterviewCoach.Api/Endpoints/AccountEndpoints.cs` (`.RequireRateLimiting("account")` on account export and delete)
- Test: `tests/InterviewCoach.IntegrationTests/Security/RateLimitTests.cs`, `tests/InterviewCoach.UnitTests/Security/RateLimitOptionsTests.cs`; ApiFactory defaults high limits for normal tests (`RateLimiting:Auth:PermitLimit=10000`, `RateLimiting:GeminiKey:PermitLimit=10000`, `RateLimiting:GeminiKey:IpPermitLimit=10000`, `RateLimiting:Account:PermitLimit=10000`, `RateLimiting:Fallback:PermitLimit=100000`)

**Interfaces:**
- Consumes: `OnboardingGate`, Task 5/8 endpoints, `ProblemMapping`, `IExceptionHandler` (.NET 10).
- Produces:
  - `RateLimitOptions` bound from `RateLimiting` section: `Auth { PermitLimit=30, WindowSeconds=300 }`, `GeminiKey { PermitLimit=10, IpPermitLimit=20, WindowSeconds=3600 }`, `Account { PermitLimit=5, WindowSeconds=3600 }`, `Fallback { PermitLimit=600, WindowSeconds=60 }`.
  - `AuthIpRateLimitMiddleware` (after origin lock, before authentication) limits only requests whose path equals `/auth/login` or `/auth/signin-google`; partition key is `CF-Connecting-IP` header when origin lock passed else `HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"`; uses `System.Threading.RateLimiting.PartitionedRateLimiter` fixed window; rejected writes 429 JSON ProblemDetails `{ title: "RATE_LIMITED", status: 429, detail: "Too many requests. Wait a moment and try again.", code: "RATE_LIMITED" }`, `Retry-After` header from lease metadata, application/problem+json.
  - Per-user limiting after authentication/authorization uses three fixed designs: (a) `GeminiKeyRateLimitFilter` endpoint filter attached to `PUT`/`DELETE /api/v1/settings/gemini-key` checks two `PartitionedRateLimiter<HttpContext,string>` instances in `RateLimitSetup` — user partition keyed by `user_id` claim at 10/hour and IP partition keyed by `CF-Connecting-IP`/connection IP at 20/hour; if either lease is denied it returns the shared 429 ProblemDetails with `Retry-After` = max lease retry-after; (b) policy `"account"` (`.RequireRateLimiting("account")` on account export/delete) partitions by `user_id` claim at 5/hour; (c) `GlobalLimiter` (built-in `AddRateLimiter`) partitions authenticated `/api/v1/*` requests by `user_id` claim at 600/minute and returns `NoLimiter` for unauthenticated or non-`/api/v1` requests. All rejections use the same 429 ProblemDetails shape (`RATE_LIMITED`, detail `Too many requests. Wait a moment and try again.`, Retry-After header).
  - `GlobalExceptionHandler : IExceptionHandler` logs sanitized metadata only and writes 500 ProblemDetails `code = "INTERNAL_ERROR"`, detail `"Something went wrong. Try again."` (no stack/provider/body); registered `AddExceptionHandler<GlobalExceptionHandler>(); AddProblemDetails(); app.UseExceptionHandler();` after security headers.
  - Deleted-session 401 remains existing empty 401.

- [ ] **Step 1: Write failing rate limit tests.**

```csharp
[Fact]
public async Task Auth_login_is_rate_limited_per_ip_with_problem_details_and_retry_after()
{
    using var host = factory.WithConfig(("RateLimiting:Auth:PermitLimit", "2"), ("RateLimiting:Auth:WindowSeconds", "300"));
    using var client = AuthClient(host);
    for (var i = 0; i < 2; i++)
    {
        using var allowed = new HttpRequestMessage(HttpMethod.Get, "/auth/login");
        allowed.Headers.Add("CF-Connecting-IP", "203.0.113.9");
        await client.SendAsync(allowed, TestContext.Current.CancellationToken);
    }
    using var request = new HttpRequestMessage(HttpMethod.Get, "/auth/login");
    request.Headers.Add("CF-Connecting-IP", "203.0.113.9");
    var limited = await client.SendAsync(request, TestContext.Current.CancellationToken);
    Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
    Assert.Equal("application/problem+json", limited.Content.Headers.ContentType?.MediaType);
    Assert.Equal("RATE_LIMITED", (await ApiClient.ReadJson(limited)).GetProperty("code").GetString());
    Assert.True(limited.Headers.Contains("Retry-After"));
}

[Fact]
public async Task Key_verification_and_account_routes_enforce_per_user_limits_without_verifier_oracle()
{
    // Host with FakeGeminiKeyVerifier counting calls and WithConfig GeminiKey PermitLimit=2;
    // same signed-in user: 2 key PUTs invoke verifier twice; 3rd PUT -> 429 RATE_LIMITED and fake verifier call count stays 2;
    // second user separate partition still allowed; account export 2nd call with Account PermitLimit=1 -> 429.
}
```

Also test `/auth/signin-google` callback is rate-limited (returns 429 before OIDC handling with bad state), fallback limit low triggers 429 on authenticated route, unauthenticated API remains 401 not 429 fallback, unit tests defaults/options binding.

- [ ] **Step 2: Run `dotnet test --filter "FullyQualifiedName~RateLimit" -v:q`; expect fail.**
- [ ] **Step 3: Implement options, limiters/middleware, policies on endpoints, exception handler and pipeline wiring; add ApiFactory default high config.**
- [ ] **Step 4: Run `dotnet test -v:q`; expect pass.**
- [ ] **Step 5: Commit (`feat(security): add rate limiting and safe global error responses`).**

### Task 10: Bump AI and voice consent versions and notice copy

**Covers:** R13

**Files:**
- Modify: `src/InterviewCoach.Api/appsettings.json` (`AiConsent:CurrentVersion` and `VoiceConsent:CurrentVersion` -> `2026-12-19-user-keys`), `deploy/cloudrun.env.json` (`AiConsent__CurrentVersion`), `web/src/lib/consent/notices.ts` (add `2026-12-19-user-keys` entries for AI and voice; keep old versions), `web/src/app/privacy/page.tsx` constants
- Test: create `tests/InterviewCoach.IntegrationTests/Endpoints/ConsentVersionTests.cs`; update `tests/InterviewCoach.IntegrationTests/Infrastructure/ApiFactory.cs` (`VoiceConsent:CurrentVersion` -> `2026-12-19-user-keys`, replacing `test-voice-version` and updating tests that reference it); update backend tests asserting old version: `Endpoints/BootstrapTests.cs`, `Deletion/DeletionTestBase.cs`, `Endpoints/SettingsTests.cs` (if any version), `Interviews`/`Study` tests using `2026-12-19` in accept bodies; update web `privacy/page.test.tsx`, `components/settings/privacy-section.test.tsx`, `components/consent/consent-modal.test.tsx`, `components/settings/settings-page.test.tsx`, `signin/page.test.tsx` as applicable

**Interfaces:**
- Consumes: existing `SettingsService`/`AiConsent`/notice modal/privacy page.
- Produces:
  - AI notice entry `2026-12-19-user-keys` paragraphs covering: per-user isolated account data; AI sends content to Google Gemini using the user's own key (owner app-managed key only for legacy owner); key encrypted at rest and never shown back; free-tier content may be used by Google to improve products and paid-tier is not; unknown tier disclosure; withdrawal keeps history; deleting data/account removes stored key; voice separate consent.
  - Voice notice entry same version covering microphone/audio to Gemini Live, text transcript only, provider session context retention, user/app-managed key + free-vs-paid data-use distinction, withdrawal stops new voice sessions.
  - `ConsentVersionTests`: POST old version `2026-12-19` -> 409 `CONSENT_VERSION_MISMATCH`; POST `2026-12-19-user-keys` -> 204 state current; voice same; bootstrap reports new current versions; onboarding consent step uses new version.
- Existing old versions remain in `notices.ts` history.

- [ ] **Step 1: Write failing `ConsentVersionTests` + update web privacy tests to expect new version/copy (user key/free tier/paid).**
- [ ] **Step 2: Run targeted tests; expect fail.**
- [ ] **Step 3: Update config/notices/privacy page and impacted test fixtures (use constant `"2026-12-19-user-keys"`).**
- [ ] **Step 4: Run `dotnet test -v:q` and `npm test`; expect pass.**
- [ ] **Step 5: Commit (`feat(privacy): update AI and voice consent for multi-user user keys`).**

### Task 11: Frontend onboarding route, app-layout gate, sign-in/public/privacy and shared key/tier helpers

**Covers:** R5, R6, R16

**Files:**
- Create: `web/src/lib/onboarding/types.ts` (`OnboardingStep`, `OnboardingView`, `GeminiKeyMetadata` shared types)
- Create: `web/src/lib/ai/key-state.ts` (`tierDisclosure(tier: "free"|"paid"|"unknown"|null, source?)`, `keyUnavailableMessage(state, limitedMode, source)`, `addKeyHref(fromOnboarding?: boolean)`)
- Create: `web/src/components/ai/gemini-tier-disclosure.tsx`
- Create: `web/src/app/onboarding/page.tsx`, `web/src/components/onboarding/onboarding-flow.tsx`
- Modify: `web/src/lib/api/client.ts` (`Bootstrap` type adds `onboarding`, `primaryCareerProfileKey`, `selectedCareerProfileKeys`, `aiAccess` exact fields from spec), `web/src/app/(app)/layout.tsx` (after fetching bootstrap/me/interviews, if `!bootstrap.onboarding.complete` redirect `/onboarding?step=${bootstrap.onboarding.currentStep}&returnUrl=${encodeURIComponent(path)}`), `web/src/app/signin/page.tsx` (public sign-up copy + generic error + privacy copy), `web/src/app/private/page.tsx` (redirect `/signin`), `web/src/app/privacy/page.tsx` (version constants already Task 10)
- Test: `web/src/components/onboarding/onboarding-flow.test.tsx`, `web/src/app/onboarding/onboarding-page.test.tsx`, update `web/src/app/(app)/app-layout.test.tsx`, `web/src/app/signin/page.test.tsx`, create `web/src/app/private/page.test.tsx`, update `web/src/app/privacy/page.test.tsx`, update bootstrap fixtures across tests for new required fields (or make client fields optional in local fixtures where casts used; typed fixtures updated)

**Interfaces:**
- Consumes: onboarding/profile/selections/key/consent APIs, `serverApiJson`, `ConnectingShell`, `getNotice`, `getVoiceNotice`, `apiFetch`, `invalidateBootstrap`, `ApiError`/`userMessage`; navigation uses `window.location.assign` after completion/edit Finish.
- Produces:
  - `Bootstrap` type exact new fields:
```ts
export type OnboardingStep = "profile" | "career-profiles" | "gemini-key" | "consent";
export type AiAccess = {
  keyState: "missing" | "active" | "invalid" | "revoked";
  keySource: "personal" | "app_managed" | "none";
  maskedKey: string | null;
  tier: "free" | "paid" | "unknown" | null;
  limitedMode: boolean;
  aiAvailable: boolean;
};
export type Bootstrap = { /* existing */; onboarding: { complete: boolean; currentStep: OnboardingStep | null }; primaryCareerProfileKey: string | null; selectedCareerProfileKeys: string[]; aiAccess: AiAccess; };
```
  - `/onboarding` server page: fetch `/api/v1/onboarding`, `/api/v1/developer-profile`, `/api/v1/career-profile-selections`, `/api/v1/career-profiles`, `/api/v1/settings/gemini-key` in parallel; Unauthorized -> `/signin?returnUrl=<path>`; NotReady -> ConnectingShell; validate `returnUrl` local path same logic as signin `localPath`; if complete and `mode !== "edit"` redirect `/`; if incomplete canonicalize to currentStep (`redirect` with step/currentStep + returnUrl; keep `mode=edit` only for completed edit); pass props to `OnboardingFlow`.
  - `OnboardingFlow` client: renders progress (`Profile`, `Career profiles`, `API key`, `Privacy & AI`), current step form; step 1 fields display name/current role required + years experience/default target level optional -> `PUT /api/v1/developer-profile`; step 2 multi-select career profiles with descriptions, radio primary, at least one, `PUT /api/v1/career-profile-selections`; step 3 password input, `PUT /api/v1/settings/gemini-key` mapping errors, masked key + `GeminiTierDisclosure` for free/unknown/paid, owner note/source app_managed, limited mode checkbox/button `POST /api/v1/onboarding/limited-mode {acknowledge:true}`, `Add API key` guidance; step 4 full AI notice from `getNotice("2026-12-19-user-keys")` + `POST /api/v1/settings/consent {version}` + privacy link; after each mutation fetch `/api/v1/onboarding`; completion navigates `returnUrl || "/"`; edit-mode Finish navigates `/settings`; step navigation back to completed steps only, no jump past current; show validation/errors inline, role=alert/status, accessible labels.
  - `GeminiTierDisclosure`: exact non-blocking copy for free/unknown/paid per spec; `key-state.ts` centralizes copy/CTA target; `AiUnavailableNotice` added Task 13 consumes same helpers.
  - `(app)/layout` redirect preserves path+query from `x-pathname`.
- Onboarding copy: `Sign in or create an account with Google`, error `Sign-in didn't work. Please try again.`, privacy sentence updated; `/private` redirects `/signin`.

- [ ] **Step 1: Write failing onboarding/layout/web tests.**

```tsx
// onboarding-flow.test.tsx
it("walks profile -> career profiles -> key limited mode -> consent and navigates returnUrl", async () => {
  const apiFetchMock = vi.mocked(apiFetch);
  const onboardingResponses = [
    onboardingView({ currentStep: "profile" }),
    onboardingView({ currentStep: "career-profiles" }),
    onboardingView({ currentStep: "gemini-key" }),
    onboardingView({ currentStep: "consent" }),
    onboardingView({ currentStep: null, completedAt: "2026-12-19T00:00:00Z" }),
  ];
  apiFetchMock.mockImplementation(async (path, init) => {
    if (path === "/api/v1/onboarding" && (init?.method ?? "GET") === "GET") return onboardingResponses.shift()!;
    if (path === "/api/v1/developer-profile" && init?.method === "PUT") return profileView;
    if (path === "/api/v1/career-profile-selections" && init?.method === "PUT") return { profiles: [] };
    if (path === "/api/v1/onboarding/limited-mode" && init?.method === "POST") return onboardingResponses[0];
    if (path === "/api/v1/settings/consent" && init?.method === "POST") return undefined;
    throw new Error(`unexpected ${init?.method ?? "GET"} ${path}`);
  });
  render(<OnboardingFlow ... />);
  // fill displayName/currentRole, submit; assert PUT /api/v1/developer-profile body includes displayName/currentRole;
  // selections: choose 2 profiles + primary, submit, assert PUT /api/v1/career-profile-selections body { profileKeys: [...], primaryProfileKey: "..." };
  // key step click "Continue without AI features" acknowledging, assert POST /api/v1/onboarding/limited-mode body { acknowledge: true };
  // consent step click "Accept and finish", assert POST /api/v1/settings/consent body { version: "2026-12-19-user-keys" } and window.location.assign(returnUrl)
});
it("shows invalid key error and keeps owner app-managed note", ...);
// app-layout.test.tsx: bootstrap onboarding complete false currentStep "gemini-key" -> redirect throws Error("redirect:/onboarding?step=gemini-key&returnUrl=%2Fsettings")
```

Add server page test for canonical deep-link redirect `?step=consent&returnUrl=/interviews/1` -> currentStep profile redirect preserving returnUrl; completed no mode redirect `/`; completed `mode=edit` renders flow; auth redirect; privacy/signin tests update.

- [ ] **Step 2: Run `npm test -- src/app/onboarding src/components/onboarding src/app/\\(app\\)/app-layout.test.tsx src/app/signin src/app/private src/app/privacy` in `web/`; expect fail.**
- [ ] **Step 3: Implement types/helpers/components/pages/layout gate/signin/private updates and update Bootstrap fixtures/tests.**
- [ ] **Step 4: Run `npm test` in `web/`; expect pass.**
- [ ] **Step 5: Commit (`feat(web): add onboarding flow, layout gate and public sign-in copy`).**

### Task 12: Settings career profiles, Gemini key, account export/delete and replace default-profile consumers

**Covers:** R6, R7, R8, R16

**Files:**
- Create: `web/src/components/settings/career-profiles-section.tsx`, `gemini-key-section.tsx`, `delete-account.tsx`
- Modify: `web/src/components/settings/account-section.tsx` (client: email, Download my data link `<a href="/api/v1/account/export" download>`, `<DeleteAccountDialog />`, SignOutButton), `web/src/app/(app)/settings/page.tsx` (fetch selections, key metadata and `/api/v1/onboarding` for limited-mode status; sections add Career Profiles, Gemini API key after Developer Profile, Account; pass props), `web/src/components/settings/developer-profile-form.tsx` (remove defaultCareerProfileKey input/state/messages), `web/src/lib/career-profiles/types.ts` if needed
- Modify default-profile consumers: `web/src/app/(app)/career-profiles/page.tsx`, `web/src/components/career-profiles/career-profile-explorer.tsx` (add add-to-selections action and selected state; explorer still lists all published profiles), `web/src/app/(app)/coding/page.tsx`, `web/src/app/(app)/progress/page.tsx`, `web/src/app/(app)/study/page.tsx`, `web/src/app/(app)/job-descriptions/[id]/page.tsx`, `web/src/components/documents/job-description-detail.tsx` (rename forwarded prop to `primaryCareerProfileKey`), `web/src/components/prep-briefs/prep-brief-panel.tsx`, `web/src/app/(app)/page.tsx`, `web/src/app/(app)/interviews/new/page.tsx`, `web/src/components/interviews/new-interview-form.tsx`; replace `defaultCareerProfileKey` reads with `primaryCareerProfileKey` from bootstrap/selections endpoint (prep brief prop becomes `primaryCareerProfileKey` passed from job-description detail page which fetches selections/bootstrap); New Interview shows selected profiles only from bootstrap `selectedCareerProfileKeys` filtered against `/career-profiles` list (fallback all if missing), primary as default; Career Profiles explorer defaults to primary and exposes add-to-selections; Coding/Progress/Study defaults primary.
- Test: `web/src/components/settings/career-profiles-section.test.tsx`, `gemini-key-section.test.tsx`, `delete-account.test.tsx`, update `account-section.test.tsx`, `settings-page.test.tsx`, `developer-profile-form.test.tsx`, `career-profiles/career-profile-explorer.test.tsx` (add-to-selections PUT/full set/invalidateBootstrap); update affected page/component tests listed above (`career-profiles-page.test.tsx`, `coding-page.test.tsx`, `progress-page.test.tsx`, `study-pages.test.tsx`, `job-description-detail-page.test.tsx`, `documents/job-description-detail.test.tsx`, `documents/job-description-detail-panel.test.tsx`, `prep-brief-panel.test.tsx`, `dashboard.test.tsx`, `interviews-pages.test.tsx`, `new-interview-form.test.tsx`, `app-layout.test.tsx` bootstrap fixtures)

**Interfaces:**
- Consumes: `GET/PUT /api/v1/career-profile-selections`; `GET/PUT/DELETE /api/v1/settings/gemini-key`, `PUT .../app-managed`; `GET /api/v1/account/export`, `DELETE /api/v1/account`; `GeminiTierDisclosure`, `key-state.ts`, `apiFetch`, `invalidateBootstrap`, `userMessage`, `isReauth`/`ReauthNotice` from `components/deletion/delete-dialog`.
- Produces:
  - `CareerProfilesSection({ initialProfiles, allProfiles })`: list selected profiles with primary badge; add/remove select + "Make primary"; always PUTs full key set/primary; disables removing last profile; error/success role; calls `invalidateBootstrap`; tests assert exact body.
  - `GeminiKeySection({ initialMetadata, isOwner, limitedModeAcknowledged })`: shows masked/state/source/tier disclosure and limited-mode status (`Limited mode: no key added` when acknowledged and no usable key); state-specific guidance and Add API key CTA when missing/invalid/revoked; add/replace password input (`autoComplete="off"`) PUT body `{apiKey}`; maps 400 field/422/402/502/503 errors to actionable messages; revoke button confirm DELETE; owner app-managed checkbox/toggle PUT `{enabled}`; inline error/success; invalidates bootstrap after mutation.
  - `CareerProfileExplorer` receives `selectedProfileKeys` (from page) and on each unselected published profile renders an `Add to my profiles` button that PUTs `/api/v1/career-profile-selections` with the existing `selectedProfileKeys` plus the clicked profile and the existing primary (or clicked profile if none), then invalidates bootstrap and updates local selected state; tests assert all published profiles remain listed and the PUT body.
  - `DeleteAccountDialog`/`AccountSection`: confirm typed `DELETE`; calls DELETE `/api/v1/account` JSON `{confirm}`; 403 REAUTH shows ReauthNotice; success `invalidateBootstrap`, `window.location.assign("/signin")`; export link present; accessible dialog labels.
  - Settings page fetches selections (`{ profiles }`), key metadata and `/api/v1/onboarding` in parallel (Unauthorized/NotReady handled like existing page; other errors rethrow); `isOwner = metadata.appManagedKeyEnabled !== null`; `limitedModeAcknowledged = onboarding.steps.geminiKey.limitedModeAcknowledged`.
  - New Interview default profile: `initial.careerProfileKey` if valid else `primaryCareerProfileKey` if valid else first selected profile else first profile.
  - All default-profile tests updated to assert primary behavior and no `defaultCareerProfileKey` usage.

- [ ] **Step 1: Write failing key/settings tests.**

```tsx
it("adds, replaces, and revokes a Gemini key with masked state and tier disclosure", async () => {
  // render GeminiKeySection initial missing; type key; submit; assert apiFetch("/api/v1/settings/gemini-key", { method: "PUT", headers: {"Content-Type":"application/json"}, body: JSON.stringify({apiKey:"AIza-test"}) });
  // mock response active masked "••••••••1234" tier unknown; assert masked text, tier disclosure "couldn't confirm", revoke confirm calls DELETE.
});
it("builds full selection set on add/remove/primary", async () => {
  // render CareerProfilesSection with selected [dotnet primary, ai]; click Make primary on ai -> apiFetch PUT body {profileKeys:["dotnet-backend-engineer","ai-engineer"], primaryProfileKey:"ai-engineer"}
});
it("delete account requires typed DELETE and handles reauth", ...);
```

- [ ] **Step 2: Run targeted `npm test`; expect fail.**
- [ ] **Step 3: Implement components/settings page/default-profile consumer updates and update all impacted fixtures/tests.**
- [ ] **Step 4: Run `npm test` and `npx tsc --noEmit` in `web/`; expect pass.**
- [ ] **Step 5: Commit (`feat(web): add career-profile/key/account settings and primary-profile defaults`).**

### Task 13: AI availability gating, tier disclosure and actionable provider errors across AI surfaces

**Covers:** R11, R12, R16

**Files:**
- Create: `web/src/components/ai/ai-access-provider.tsx` (client context: `AiAccessProvider({ initialAiAccess, children })`, `useAiAccess(): { aiAccess, refreshAiAccess }`; default available when no provider for isolated component tests; `refreshAiAccess` invalidates bootstrap, calls `getBootstrap`, updates state)
- Create: `web/src/components/ai/ai-unavailable-notice.tsx` (`AiUnavailableNotice({ feature })` inline per-state message + `Add API key` link `/settings#gemini-key` or onboarding key step; `role="status"`; never modal)
- Create: `web/src/lib/api/ai-errors.ts` (`aiErrorAction(caught): { message: string; actionHref?: string } | null` maps codes GEMINI_KEY_MISSING/INVALID/REVOKED -> exact guidance + `/settings#gemini-key`; GEMINI_FREE_TIER_QUOTA/GEMINI_BILLING_REQUIRED -> message + `/settings#gemini-key`; GEMINI_RATE_LIMITED/GEMINI_QUOTA_EXCEEDED -> message; uses the coded `ApiError.message` from ProblemDetails which already includes `retryAfterSeconds`)
- Modify: `web/src/app/(app)/layout.tsx` wrap children with `<AiAccessProvider initialAiAccess={bootstrap.aiAccess}>`; update `Bootstrap` fetch usage
- Modify AI action components (disable action + render `AiUnavailableNotice` when `!aiAvailable`, keep non-AI actions enabled, map provider errors via `aiErrorAction`/`userMessage` and refresh ai access on key-state errors):
  - `web/src/components/documents/analysis-panel.tsx` (Analyze/Re-analyze)
  - `web/src/components/interviews/new-interview-form.tsx` (interview create/start uses AI planning on first turn; gate submit when no key; viewing history/progress remains enabled)
  - `web/src/components/interviews/interview-room.tsx` (answer submit/evaluate/report retry; abandon/delete remain enabled)
  - `web/src/components/interviews/voice/voice-room.tsx` (start/mint Live token start gated; continue-in-text remains enabled)
  - `web/src/components/practice/practice-drill-room.tsx` (evaluate button gated; answer save and non-AI navigation remain enabled)
  - `web/src/components/prep-briefs/prep-brief-panel.tsx` (Generate Prep Brief)
  - `web/src/components/coding/coding-lab.tsx` (AI feedback button only; Run tests remains enabled)
  - `web/src/components/study/study-workspace.tsx` (Generate lesson/reference; notes/resources/records/quiz remain enabled)
  - On auth error codes from API mid-session (409/422 key codes, 429/402), catch and display message; if key state error call `refreshAiAccess()` or invalidate bootstrap; update existing consent/budget messaging precedence (no-key notice before consent/budget when !aiAvailable).
- Test: `web/src/components/ai/ai-access-provider.test.tsx`, `ai-unavailable-notice.test.tsx`, `web/src/lib/api/ai-errors.test.ts`; update selected component tests: `analysis-panel.test.tsx`, `new-interview-form.test.tsx`, `interview-room.test.tsx`, `voice-room.test.tsx`, `practice-drill-room.test.tsx`, `prep-brief-panel.test.tsx`, `coding-lab.test.tsx`, `study-workspace.test.tsx` (existing tests default provider available; add unavailable/limited-mode cases and error copy tests)

**Interfaces:**
- Consumes: Task 11 `Bootstrap` `aiAccess`, `key-state.ts`, `GeminiTierDisclosure`; `userMessage`/`ApiError`; `ConsentModal`; existing forms.
- Produces:
  - `useAiAccess()` returns `{ aiAccess: AiAccess; refreshAiAccess: () => Promise<AiAccess | null>; setAiAccess(next: AiAccess): void }`; no provider fallback `{ keyState: "active", keySource: "personal", maskedKey: null, tier: "unknown", limitedMode: false, aiAvailable: true }` so existing isolated tests stay green.
  - `AiUnavailableNotice` per-state messages: missing -> `AI features need your own Gemini API key. Add one to enable them; everything else still works.`; invalid -> `Your Gemini API key was rejected by Google. Replace it in Settings to use AI features.`; revoked -> `You revoked your Gemini API key. Add a new key in Settings to use AI features.`; limited mode same as missing with limited-mode note; CTA link text `Add API key` href `/settings#gemini-key`; free/unknown tier disclosure rendered by `GeminiTierDisclosure` on relevant surfaces (Settings/key onboarding done Task 11/12; interview/coding/study/prep brief/document analysis show notice when tier free/unknown per spec "no-key/free-tier notice on AI surfaces" via `AiUnavailableNotice` or a small `TierNotice`).
  - `aiErrorAction(caught)` returns actionable message for all new codes and null for unrelated errors; surfaces use it before generic `userMessage`.
  - AI buttons/forms disabled with `aria-disabled`/disabled and inline guidance when `aiAvailable === false`; non-AI flows unaffected; tests assert clicking disabled action makes no `apiFetch` call.

- [ ] **Step 1: Write failing shared + surface tests.**

```tsx
it("shows distinct missing/invalid/revoked guidance with Add API key CTA and blocks AI action", () => {
  // render <AiAccessProvider initialAiAccess={{...missing...}}><AiUnavailableNotice feature="analysis" /></AiAccessProvider>
  // expect text "AI features need your own Gemini API key" and link "Add API key" href="/settings#gemini-key"
  // AnalysisPanel with provider aiAvailable false: analyze button disabled, no apiFetch on click; manual edit still works.
});
it("maps free-tier quota and billing errors to actionable copy without generic failure", async () => {
  // component fetch rejects new ApiError(429, "Free-tier quota reached. Wait 42s ...", "GEMINI_FREE_TIER_QUOTA"); assert message + upgrade/billing guidance rendered.
});
```

Add tests for paid/unknown/free tier disclosure copy and limited mode; update existing tests as needed (default provider available keeps their behavior, consent tests unchanged).

- [ ] **Step 2: Run targeted `npm test` in `web/`; expect fail.**
- [ ] **Step 3: Implement provider/notice/error helper, wrap layout, gate listed components and wire error mapping; update tests.**
- [ ] **Step 4: Run `npm test`, `npx tsc --noEmit`, `npm run lint` in `web/`; expect pass.**
- [ ] **Step 5: Commit (`feat(web): gate AI actions on key availability and surface tier/provider guidance`).**

### Task 14: Documentation, deploy config and full verification

**Covers:** R17, R18

**Files:**
- Modify: `.github/workflows/deploy.yml` (add `UserKeyEncryption__Keys__1` to secret names/env mapping only; add pre-migration traffic-stop/resume ingress steps per Global Constraints), `src/InterviewCoach.Api/appsettings.json` (verify consent defaults Task 10), `src/InterviewCoach.Api/Health/RequiredConfig.cs` (verify Task 5 validation), `docs/API_SPEC.md`, `docs/AI_INTEGRATION.md`, `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql` (baseline new tables/columns/indexes), `docs/SECURITY_PRIVACY.md`, `docs/PRODUCT_SPEC.md`, `docs/DECISION_LOG.md` (add D-094), `docs/DEPLOYMENT_OPERATIONS.md`, `docs/setup/foundation-setup.md` (new secret/key encryption/rotation/public OAuth/legacy owner/rate limits), `docs/runbooks/restore-drill.md` (multi-user tombstone replay), `docs/README.md`, `docs/ROADMAP.md`, `GLOSSARY.md` (verify new User/Onboarding/Key Tier terms)
- Test: update/add `tests/InterviewCoach.UnitTests/Health/RequiredConfigTests.cs` (encryption version/key validation); confirm no stale tests; verify all gates.

**Interfaces:**
- Consumes: all prior tasks; deployment workflows `deploy.yml` existing structure (`names` array, `jq` merge `deploy/cloudrun.env.json`).
- Produces:
  - Deploy steps: auth gcloud → stop API traffic before migrations (e.g. `gcloud run services update interviewcoach-api --region asia-southeast1 --ingress=internal`) → apply migrations/profile publish → deploy new revision with `--ingress=all` (or update ingress after deploy) → smoke `/health/ready`; on failure leave maintenance state and fail workflow.
  - RequiredConfig validates `"UserKeyEncryption:ActiveVersion"` presence/positive integer and `$"UserKeyEncryption:Keys:{active}"` base64 32 bytes; tests cover missing/invalid/wrong length/valid.
  - Docs state multi-user model, user-owned keys, encryption rotation (add `Keys:<n+1>`, bump `ActiveVersion`, keep old keys until lazy upgrades complete, deploy secret `UserKeyEncryption__Keys__<n>`), owner app-key exception, free-vs-paid behavior, onboarding gate/allowlist, selections, export/account delete, rate limits, destructive down migration/backup-first strategy, new env/deploy files.
  - No conflicting single-user statements remain in updated docs (`rg -n "single-user|allowlist|private" docs/SECURITY_PRIVACY.md docs/PRODUCT_SPEC.md docs/DATABASE_SCHEMA.md docs/README.md` reviewed; historical decision rows can remain marked superseded/qualified).

- [ ] **Step 1: Write failing RequiredConfig tests for new encryption config if not already green (Task 5 added validation; add explicit test cases).**
- [ ] **Step 2: Update deploy.yml/cloudrun env/docs/schema baseline; run `node --test scripts/replay-tombstones.test.mjs`, `dotnet test -v:q`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build` in `web/` (and build API if needed); capture pass summaries.**
- [ ] **Step 3: Fix any gate failures (bounded 3 iterations per failure), preserving assertions.**
- [ ] **Step 4: Commit (`docs(release): document multi-user model and deploy configuration`).**
