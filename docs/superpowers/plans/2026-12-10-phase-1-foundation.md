# Phase 1 · Piece 1: Foundation Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to work through this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first; it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** prove hosting, auth, database, storage and Gemini text end to end (a walking skeleton), then build the shared foundation that every later piece uses: app shell, single-account sign-in, Settings, AI Consent, Developer Profile, the Gemini adapter and the Usage Ledger.

**Architecture:** a modular monolith. `src/` holds the ASP.NET Core .NET 10 API in four Clean Architecture projects. `web/` holds a Next.js App Router app, built with OpenNext and served by one Cloudflare Worker, which forwards `/api`, `/auth` and `/health` to the API running as a Cloudflare Container. Neon PostgreSQL is reached through EF Core and Npgsql, and migrations are applied only by an EF migration bundle. Tasks 1–6 are the pre-spike skeleton. Task 7 is the owner-run spike gate. Tasks 8–16 are features, and none of them start until Task 7 passes (spec R9).

**Tech Stack:** .NET 10 (SDK 10.0.303, pinned), ASP.NET Core Minimal APIs, EF Core 10 + Npgsql + EFCore.NamingConventions, xUnit v3, Testcontainers.PostgreSql, Microsoft.AspNetCore.Mvc.Testing, Microsoft.Extensions.TimeProvider.Testing, JsonSchema.Net, AWSSDK.S3 (spike only). Next.js (latest stable, App Router, TypeScript, Tailwind v4, shadcn/ui, npm), `@opennextjs/cloudflare`, `@cloudflare/containers`, wrangler, Vitest + React Testing Library, Playwright. GitHub Actions.

**Spec:** `docs/superpowers/specs/2026-12-10-phase-1-foundation-design.md`
**Branch:** phase-1-foundation (from main). Final review MERGE_BASE: `git merge-base main HEAD` (if `origin/main` exists and `main` is behind it, use `origin/main`).

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says (append or strike, confirmed with the user), and commit as `spec(phase-1-foundation): rulings reconciled — <changes, or "none change the spec">`, using `--allow-empty` if nothing changed, with the full "Rulings I made" list in the commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change. Before the menu: fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- Every commit message ends with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>` (or the executing agent's own equivalent attribution line). Never push, and never deploy.
- No secret is ever committed. Secrets come from .NET User Secrets or an untracked `web/.env.local` in development, and from Cloudflare and GitHub Actions secrets in production (R38). `.gitignore` covers `.env*.local`, `appsettings.*.local.json`, `efbundle*`, `bin/`, `obj/`, `node_modules/`, `.next/`, `.open-next/`, `.wrangler/`, `test-results/` and `playwright-report/`.
- No log, error message or audit event contains prompt text, response text, document content, the API key or cookie values (R33).
- The API never applies migrations itself, at startup or otherwise (R5). Tests may call `MigrateAsync` inside their own fixture.
- `global.json` pins SDK `10.0.303` with `rollForward: latestPatch` (an SDK 11 RC is installed on the dev machine).
- Database naming is snake_case through `UseSnakeCaseNamingConvention()`. Every timestamp is `timestamptz` in UTC.
- API errors are RFC 7807 Problem Details. A coded error carries `code` as an extension member.
- Glossary terms: Developer Profile, AI Consent, Usage Ledger, Career Profile, Target Level. Don't use synonyms such as "user profile", "privacy agreement" or "cost log".
- Local ports: API `http://localhost:5080`, web `http://localhost:3000`. `App:PublicOrigin` is `http://localhost:3000` in Development.
- Config names (copy exactly): `ConnectionStrings:Postgres`, `App:PublicOrigin`, `App:Version`, `Google:ClientId`, `Google:ClientSecret`, `AllowedGoogleEmail`, `DataProtection:KeyEncryptionKey` (base64, 32 bytes), `Authentication:SlidingExpirationDays` (default 7), `Authentication:AbsoluteExpirationDays` (default 30), `ForwardedHeaders:TrustCfConnectingIp` (default false), `RateLimiting:SignInPerMinute` (default 10), `RateLimiting:GeminiPerMinute` (default 20), `Gemini:ApiKey`, `Gemini:ApiVersion` (`v1beta`), `Gemini:EconomyModelId`, `Gemini:ReasoningModelId`, `Gemini:RateCard:Version`, `Gemini:RateCard:Models:<modelId>:InputPerMillionUsd|OutputPerMillionUsd`, `AiBudget:FxPhpPerUsd`, `AiConsent:CurrentVersion` (committed as `2026-12-10`), `R2:AccountId`, `R2:AccessKeyId`, `R2:SecretAccessKey`, `R2:Bucket`.
- Routes (the spec wins over `docs/API_SPEC.md`, which Task 8 updates to match): `GET /auth/login?returnUrl=`, `GET /auth/signin-google` (OIDC callback), `GET /auth/me`, `POST /auth/logout`, `GET /api/v1/bootstrap`, `GET|PUT /api/v1/settings`, `POST|DELETE /api/v1/settings/consent`, `GET|PUT /api/v1/developer-profile`, `GET /health/live`, `GET /health/ready`. Web pages: `/` (Dashboard), `/settings`, `/signin`, `/private`.

## Review Focus

1. **Open redirects through `returnUrl`.** `//evil.com`, `/\evil.com`, `https://evil.com`, `%2F%2Fevil.com` and an empty value must all resolve to `/`. Pinned in Task 8.
2. **Allow-list email normalization.** `" Me@Example.COM "` against a configured `me@example.com` succeeds, but a lookalike (`me@example.com.evil`) or `email_verified=false` fails. Pinned in Task 4.
3. **Concurrent ledger writes for the same `operation_id`.** Two parallel `RecordAsync` calls produce one row and no exception. Pinned in Task 10.
4. **A Gemini attempt with no `usageMetadata`** (for example a 500 with an empty body). It writes no ledger row and doesn't throw while recording. Pinned in Task 10.
5. **The browser and the API disagree on the notice version** (a stale tab after a deploy). Accept returns 409 and the web shows the reload message; a bootstrap version with no notice text shows "being updated" and no Accept button. Pinned in Task 14.

---

## Phase A: pre-spike skeleton (Tasks 1–7)

### Task 1: Owner setup checklist and spike records

Covers: R1, R2

**Files:**
- Create: `docs/setup/foundation-setup.md`
- Create: `docs/spikes/01-container.md`, `02-nextjs-adapter.md`, `03-neon.md`, `04-r2.md`, `05-gemini-text.md`, `06-sign-in.md`

- [x] **Step 1: Write `docs/setup/foundation-setup.md`.** Write one checkbox section per R1 item, in this order:
  1. Cloudflare Workers Paid plan.
  2. R2 buckets `interviewcoach-prod` and `interviewcoach-dev`, each with its own Object Read & Write token scoped to that bucket only. Each produces `R2__AccountId`, `R2__AccessKeyId`, `R2__SecretAccessKey` and `R2__Bucket`.
  3. A CORS rule on each bucket: `PUT` from `https://<worker>.workers.dev` on prod, and from `http://localhost:3000` on dev. Allowed header `content-type`.
  4. Neon project in `aws-ap-southeast-1` with branches `main` and `dev`. Record the pooled and the direct connection string for each, in Npgsql key-value form (`Host=…;Database=…;Username=…;Password=…;SSL Mode=Require`), as `ConnectionStrings__Postgres` (pooled) and `NEON_DIRECT_CONNECTION` (direct; used by the EF bundle). Also record the direct `postgresql://` URI as `NEON_DIRECT_URL`, which `pg_dump` uses.
  5. Google OAuth Web client with exactly these two redirect URIs: `http://localhost:3000/auth/signin-google` and `https://<worker>.workers.dev/auth/signin-google`. It produces `Google__ClientId` and `Google__ClientSecret`.
  6. Gemini key on a billing-enabled project, producing `Gemini__ApiKey`.
  7. Generate `DataProtection__KeyEncryptionKey` with `openssl rand -base64 32`.
  8. GitHub Actions secrets: `CLOUDFLARE_API_TOKEN`, `CLOUDFLARE_ACCOUNT_ID` and `NEON_DIRECT_CONNECTION`.
  9. Cloudflare Worker secrets, set from `web/` with one `npx wrangler secret put <name>` per name: `ConnectionStrings__Postgres`, `Google__ClientId`, `Google__ClientSecret`, `AllowedGoogleEmail`, `DataProtection__KeyEncryptionKey`, `Gemini__ApiKey`, `R2__AccountId`, `R2__AccessKeyId`, `R2__SecretAccessKey` and `R2__Bucket`. Non-secret production values are Worker vars in `web/wrangler.jsonc` `vars`. Set `App__PublicOrigin` (`https://<worker>.workers.dev`) before the first deploy, since the OIDC redirect URI is built from it. These are owner-edited after the Gemini spike: `Gemini__EconomyModelId`, `Gemini__ReasoningModelId`, `Gemini__RateCard__Version`, `Gemini__RateCard__Models__<id>__InputPerMillionUsd`/`OutputPerMillionUsd`, and `AiBudget__FxPhpPerUsd`.
  10. Local dev: `dotnet user-secrets set` for each dev value on `src/InterviewCoach.Api`.

  Each item lists the steps and the exact names it produces. Use placeholders only; never real values.
- [x] **Step 2: Write the six spike records.** Each record is a template with these headings: `Pass criteria` (copied verbatim from the spike's R3–R8), `Result: PENDING`, `Measured`, `Choices`, `Notes`. The Container record's `Measured` section lists idle memory, cold start to ready, and the unreachable-except-through-Worker check. The adapter record lists the five R4 checks as a checklist.
- [x] **Step 3: Commit.** `git add docs/setup docs/spikes && git commit -m "docs(foundation): owner setup checklist and spike records (R1, R2)"`

### Task 2: Repo skeleton and health endpoints

Covers: R10; also the version and liveness parts of R34 that the spikes need

**Files:**
- Create: `global.json`, `.gitignore`, `.editorconfig`, `Directory.Build.props` (nullable, implicit usings, `TreatWarningsAsErrors`), `Directory.Packages.props` (central package versions), `InterviewCoach.slnx`, `.config/dotnet-tools.json` (dotnet-ef 10.x)
- Create: `src/InterviewCoach.Domain/`, `src/InterviewCoach.Application/`, `src/InterviewCoach.Infrastructure/`, `src/InterviewCoach.Api/` (references flow Api → Infrastructure → Application → Domain)
- Create: `src/InterviewCoach.Api/Program.cs` (ends with `public partial class Program;`), `src/InterviewCoach.Api/Health/HealthEndpoints.cs`, `src/InterviewCoach.Api/appsettings.json`, `src/InterviewCoach.Api/Properties/launchSettings.json` (http 5080, environment Development)
- Create: `tests/InterviewCoach.UnitTests/`, `tests/InterviewCoach.IntegrationTests/` (xUnit v3), `tests/InterviewCoach.IntegrationTests/Health/HealthLiveTests.cs`
- Create: `web/` via `npx create-next-app@latest web --ts --tailwind --eslint --app --src-dir --use-npm --import-alias "@/*"`, then `npx shadcn@latest init` (defaults). Add `web/next.config.ts` rewrites for `/api/:path*`, `/auth/:path*` and `/health/:path*` to `http://localhost:5080/...` in development.

**Interfaces:**
- Produces: `GET /health/live` → `200 {"status":"live","version":"<App:Version or \"dev\">"}`. `HealthEndpoints.Map(IEndpointRouteBuilder app)`; Task 3 adds `/health/ready` to it.
- Produces: `public partial class Program` for `WebApplicationFactory<Program>`.

- [x] **Step 1: Write the failing test.** `HealthLiveTests.Live_returns_status_and_version`: start the factory with `App:Version=abc123`; `GET /health/live` returns 200 and a JSON body with `status == "live"` and `version == "abc123"`.
- [x] **Step 2: Run it.** `dotnet test tests/InterviewCoach.IntegrationTests --filter HealthLiveTests` should FAIL (the project or endpoint is missing).
- [x] **Step 3: Implement.** Create the projects and `HealthEndpoints.Map` with the `/health/live` handler. `appsettings.json` holds every non-secret config name from Global Constraints: empty strings for the model IDs, `AiConsent:CurrentVersion: "2026-12-10"`, `Gemini:ApiVersion: "v1beta"`, `App:PublicOrigin: ""`. `appsettings.Development.json` sets `App:PublicOrigin` to `http://localhost:3000`.
- [x] **Step 4: Run all tests.** `dotnet test` should PASS. Then run `npm --prefix web run build` and `npm --prefix web run lint`; both should succeed.
- [x] **Step 5: Commit.** `git commit -m "feat(foundation): repo skeleton, health live, web app (R10)"`

### Task 3: Persistence, first migration, readiness

Covers: R11, R5 (the code half; the run happens in Task 7)

**Files:**
- Create: `src/InterviewCoach.Domain/Settings/AppSettings.cs`, `src/InterviewCoach.Domain/DeveloperProfiles/DeveloperProfile.cs`, `src/InterviewCoach.Domain/Ai/AiUsageLedgerEntry.cs`, `src/InterviewCoach.Domain/Audit/AuditEvent.cs`
- Create: `src/InterviewCoach.Infrastructure/Persistence/AppDbContext.cs` (implements `IDataProtectionKeyContext`), `Persistence/Configurations/*.cs`, `Persistence/Migrations/` (generated), `src/InterviewCoach.Infrastructure/DependencyInjection.cs`
- Modify: `src/InterviewCoach.Api/Health/HealthEndpoints.cs` (add `/health/ready`), `src/InterviewCoach.Api/Program.cs`
- Create: `tests/InterviewCoach.IntegrationTests/Infrastructure/ApiFactory.cs`, `tests/InterviewCoach.IntegrationTests/Persistence/InitialMigrationTests.cs`, `tests/InterviewCoach.IntegrationTests/Health/HealthReadyTests.cs`

**Schema (exact):**
- `app_settings`: `id smallint PK CHECK (id = 1)`, `theme_preference varchar(10) NOT NULL DEFAULT 'system' CHECK IN ('light','dark','system')`, `ai_consent_at timestamptz NULL`, `ai_consent_version varchar(40) NULL`, `ai_consent_withdrawn_at timestamptz NULL`, `updated_at timestamptz NOT NULL`.
- `developer_profile`: `id smallint PK CHECK (id = 1)`, `display_name varchar(120) NULL`, `current_role varchar(160) NULL`, `years_experience numeric(4,1) NULL`, `default_career_profile_key varchar(80) NULL`, `default_target_level varchar(20) NULL CHECK IN ('junior','mid','senior','architect','ai_assessed')`, `updated_at timestamptz NOT NULL`.
- `data_protection_keys`: `id`, `friendly_name`, `xml`, using EF's `DataProtectionKey` entity.
- `ai_usage_ledger`: every column in `docs/database/schema.sql` §ai_usage_ledger except `session_id` (and its index), plus `rate_card_version varchar(40) NOT NULL`. Keep `operation_id varchar(160) NOT NULL UNIQUE`, the `reservation_status` CHECK and `ix_ai_usage_period`.
- `audit_events`: as in `schema.sql`, including `ix_audit_events_created`.
- Seed (HasData): `app_settings(id=1, theme_preference='system')` and `developer_profile(id=1)`, with `updated_at` = `2026-12-10T00:00:00Z`.

**Interfaces:**
- Produces: `AppDbContext` with `DbSet<AppSettings> AppSettings`, `DbSet<DeveloperProfile> DeveloperProfiles`, `DbSet<AiUsageLedgerEntry> AiUsageLedger`, `DbSet<AuditEvent> AuditEvents` and `DbSet<DataProtectionKey> DataProtectionKeys`.
- Produces: `services.AddInfrastructure(IConfiguration)`, registering `AppDbContext` on `ConnectionStrings:Postgres`.
- Produces: `ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime`. It starts a `postgres:17` Testcontainer and runs `MigrateAsync()` once. It sets environment `Testing` and this config:
  - `ConnectionStrings:Postgres` (the container's)
  - `App:PublicOrigin=http://localhost:3000`
  - `Google:ClientId=test-client` and `Google:ClientSecret=test-secret`
  - `AllowedGoogleEmail=owner@example.test`
  - `DataProtection:KeyEncryptionKey=` a fixed test value of 32 zero bytes in base64
  - `TestAuth:Enabled=true` (read from Task 8 onward)
  - `RateLimiting:SignInPerMinute=10000` and `RateLimiting:GeminiPerMinute=10000`, so the shared fixture never hits 429. Only `RateLimitTests` lowers them, through `WithConfig`.

  It exposes `CreateDbContext()` and `WithConfig(params (string Key, string? Value)[])` for per-test config overrides. Every later integration test uses it via `[Collection("api")]`.
- Produces: `GET /health/ready` → 200 `{"status":"ready","version":...,"checks":{"database":"ok"}}`, or 503 with the failing check named (`"database":"unreachable"`). Task 11 adds the `config` check.

- [x] **Step 1: Write the failing tests.**
  - `InitialMigrationTests.Creates_exactly_foundation_tables`: the public-schema table names from `information_schema.tables`, excluding `__EFMigrationsHistory`, equal exactly `{app_settings, developer_profile, data_protection_keys, ai_usage_ledger, audit_events}`.
  - `InitialMigrationTests.Seeds_singletons`: one `app_settings` row with id 1 and theme `system`, and one `developer_profile` row with id 1.
  - `InitialMigrationTests.Ledger_has_rate_card_version_and_no_session_id`: checked through `information_schema.columns`.
  - `HealthReadyTests.Ready_when_database_reachable` returns 200.
  - `HealthReadyTests.Not_ready_but_live_when_database_unreachable`: with the connection string overridden to port 1, `/health/ready` returns 503 and `/health/live` returns 200.
  - `HealthReadyTests.Api_startup_does_not_migrate`: a fresh empty database plus factory startup means `__EFMigrationsHistory` doesn't exist.
- [x] **Step 2: Run them.** `dotnet test tests/InterviewCoach.IntegrationTests --filter "InitialMigrationTests|HealthReadyTests"` should FAIL.
- [x] **Step 3: Implement.** Add the entities, configurations and `AppDbContext`. Then `dotnet tool restore && dotnet ef migrations add InitialFoundation -p src/InterviewCoach.Infrastructure -s src/InterviewCoach.Api -o Persistence/Migrations`. For `/health/ready`, use `db.Database.CanConnectAsync()` with a 3-second timeout.
- [x] **Step 4: Verify.** Re-run Step 2's command and expect PASS. Then `dotnet ef migrations bundle -p src/InterviewCoach.Infrastructure -s src/InterviewCoach.Api --self-contained -r linux-x64 -o artifacts/efbundle --force` should succeed. Delete `artifacts/` after this; it's git-ignored.
- [x] **Step 5: Commit.** `git commit -m "feat(foundation): first migration and readiness (R11, R5)"`

### Task 4: Sign-in core: OIDC, allow-list, key ring, public origin, client IP

Covers: R13, R16, R18 (Public origin and Client IP bullets only)

**Files:**
- Create: `src/InterviewCoach.Api/Auth/AuthSetup.cs`, `src/InterviewCoach.Api/Auth/AuthEndpoints.cs`, `src/InterviewCoach.Application/Auth/AllowedEmailPolicy.cs`
- Create: `src/InterviewCoach.Infrastructure/Security/AesGcmXmlEncryptor.cs`, `AesGcmXmlDecryptor.cs`, `DataProtectionSetup.cs`
- Create: `src/InterviewCoach.Api/Networking/ClientIpResolver.cs`
- Test: `tests/InterviewCoach.UnitTests/Auth/AllowedEmailPolicyTests.cs`, `tests/InterviewCoach.UnitTests/Security/AesGcmXmlEncryptorTests.cs`, `tests/InterviewCoach.UnitTests/Networking/ClientIpResolverTests.cs`, `tests/InterviewCoach.IntegrationTests/Auth/LoginChallengeTests.cs`, `tests/InterviewCoach.IntegrationTests/Auth/KeyRingPersistenceTests.cs`

**Interfaces:**
- Produces: `static bool AllowedEmailPolicy.IsAllowed(string? email, bool emailVerified, string allowedEmail)`. It trims and lowercases both with `ToLowerInvariant()`, and requires an exact match and `emailVerified`.
- Produces: `static string ClientIpResolver.Resolve(HttpContext ctx, bool trustCfConnectingIp, ILogger logger)`.
- Produces: cookie scheme `Cookies` (name `__Host-interviewcoach`, HttpOnly, `SecurePolicy=Always`, `SameSite=Lax`, `Path=/`) and OIDC scheme `Google`. Task 8 adds expiry, 401 and denial handling to these.
- Produces: `GET /auth/login?returnUrl=` → Challenge(`Google`). For now `returnUrl` is passed through as-is, and Task 8 adds sanitizing. A successful sign-in lands on `{PublicOrigin}{returnUrl}`, defaulting to `{PublicOrigin}/`.
- Produces: `GET /auth/me` → `200 {"email": "<signed-in email>"}`, or 401 when signed out. The cookie scheme's `OnRedirectToLogin` returns 401 rather than redirecting, for every request. This is R19's read half, pulled forward as the R8 spike probe (allowed by R9: sign-in in final form). Task 8 adds logout and the remaining cookie rules.

- [x] **Step 1: Write the failing tests.**
  - `AllowedEmailPolicyTests`: `(" Me@Example.COM ", true, "me@example.com") → true`; `("me@example.com", false, …) → false`; `("me@example.com.evil", true, "me@example.com") → false`; `(null, true, …) → false`.
  - `AesGcmXmlEncryptorTests.Round_trips_and_ciphertext_hides_key`: encrypting then decrypting `<key><secret>abc</secret></key>` returns the same XML, and the encrypted XML doesn't contain `abc`.
  - `ClientIpResolverTests`: trust on with header `CF-Connecting-IP: 203.0.113.9` gives `203.0.113.9`; trust off with that header gives the remote IP; trust on with no header gives the remote IP plus one warning logged; `X-Forwarded-For` is ignored in every case.
  - `LoginChallengeTests.Login_redirects_to_google_with_public_origin_callback`: with `App:PublicOrigin=https://x.workers.dev` and `TestAuth:Enabled=false`. Through `ConfigureTestServices`, `PostConfigure<OpenIdConnectOptions>("Google")` sets a static `Configuration` with authorization endpoint `https://accounts.google.com/o/oauth2/v2/auth`, so no test calls Google's discovery endpoint. `GET /auth/login` returns 302 to `accounts.google.com`, with `redirect_uri=https://x.workers.dev/auth/signin-google`, `code_challenge_method=S256`, a `nonce`, a `state` and `response_mode=query`.
  - `LoginChallengeTests.Oidc_temp_cookies_are_secure_lax`: the challenge response's `Set-Cookie` headers for `.AspNetCore.Correlation.*` and `.AspNetCore.OpenIdConnect.Nonce.*` each contain `secure` and `samesite=lax`, even though the test request is http.
  - `LoginChallengeTests.Me_is_401_when_signed_out`: `GET /auth/me` with no cookie returns 401 with no `Location` header.
  - `KeyRingPersistenceTests.Keys_survive_new_host_instance`: protect a payload with factory A, then unprotect it with a second factory against the same database and the same `DataProtection:KeyEncryptionKey`. It succeeds, and the `data_protection_keys.xml` text doesn't contain `<masterKey` in plaintext.
- [x] **Step 2: Run them.** `dotnet test --filter "AllowedEmailPolicy|AesGcmXmlEncryptor|ClientIpResolver|LoginChallenge|KeyRingPersistence"` should FAIL.
- [x] **Step 3: Implement.**
  - OIDC: Authority `https://accounts.google.com`, `ResponseType=code`, `UsePkce=true`, `ResponseMode=query`, scopes `openid email`, `CallbackPath=/auth/signin-google`. `CorrelationCookie` and `NonceCookie` use `SecurePolicy=Always` and `SameSite=Lax`: the Container sees plain http behind the Worker, and the callback is a top-level GET with `response_mode=query`. In `OnRedirectToIdentityProvider`, set `RedirectUri = $"{PublicOrigin}/auth/signin-google"`. In `OnTokenValidated`, check `AllowedEmailPolicy` against the `email` and `email_verified` claims. On success, add an `issued_at` claim (current UTC, ISO-8601) to the principal and let the handler sign in. On failure, call `context.HandleResponse()` and redirect to `{PublicOrigin}/private` without signing in. Task 8 moves this into `SignInDecision`.
  - Data Protection: `PersistKeysToDbContext<AppDbContext>()`, `SetApplicationName("InterviewCoach")`, and `KeyManagementOptions.XmlEncryptor = new AesGcmXmlEncryptor(key)`. The decryptor resolves the key from `IConfiguration` through its `IServiceProvider` constructor.
  - Readiness doesn't check `KeyEncryptionKey` yet (Task 11), but startup throws if it's present and not 32 bytes.
- [x] **Step 4: Run them again.** Re-run Step 2's command and expect PASS.
- [x] **Step 5: Commit.** `git commit -m "feat(auth): Google OIDC core, allow-list, persisted key ring, public origin, client IP (R13, R16, R18)"`

### Task 5: Container, Worker and Next.js adapter

Covers: R3, R4 (built and verified locally; deployed in Task 7); R18 (web forwards `CF-Connecting-IP`)

**Files:**
- Create: `Dockerfile` at the repo root. Multi-stage: `mcr.microsoft.com/dotnet/sdk:10.0` publishes `src/InterviewCoach.Api`, then `mcr.microsoft.com/dotnet/aspnet:10.0`, non-root `app` user, `ASPNETCORE_HTTP_PORTS=8080`, `EXPOSE 8080`.
- Create: `.dockerignore`
- Create: `web/open-next.config.ts`, `web/wrangler.jsonc`, `web/worker.ts`, `web/src/lib/api/server-fetch.ts`, `web/src/app/spike/page.tsx`
- Test: `web/src/lib/api/server-fetch.test.ts`

**Interfaces:**
- Produces: `web/worker.ts`, which exports `ApiContainer extends Container` (`defaultPort = 8080`, `sleepAfter = "30m"`, `envVars` copies every string-valued entry of the Worker `env` whose name contains `__` or equals `AllowedGoogleEmail` unchanged (this covers item 9's fixed names and the dynamic `Gemini__RateCard__Models__<id>__…` names), plus `App__Version` from the `APP_VERSION` var and `ForwardedHeaders__TrustCfConnectingIp = "true"`). Its default `fetch` sends paths starting `/api/`, `/auth/` or `/health/` to `getContainer(env.API, "singleton").fetch(request)`, and everything else to the OpenNext handler imported from `./.open-next/worker.js`. It re-exports whatever OpenNext's worker exports.
- Produces: `web/wrangler.jsonc`, with a `vars` block holding `APP_VERSION: "dev"` and placeholder values for `docs/setup/foundation-setup.md` item 9's non-secret names, `main: "worker.ts"`, `compatibility_flags: ["nodejs_compat"]`, the assets binding from OpenNext, `containers: [{ class_name: "ApiContainer", image: "../Dockerfile", instance_type: "basic", max_instances: 1 }]`, a durable object binding `API` → `ApiContainer`, and the matching `migrations` entry.
- Produces: `serverApiFetch(path: string, init?: RequestInit): Promise<Response>` in `web/src/lib/api/server-fetch.ts`, server-only. In production (a Cloudflare context is present) it calls `env.API` through `getContainer`; in development it calls `http://localhost:5080`. It always copies the incoming `cookie` and `cf-connecting-ip` headers from `next/headers`. Tasks 12–14 build on it.

- [x] **Step 1: Write the failing test.** `server-fetch.test.ts`: with `next/headers` mocked to return `cookie: a=b` and `cf-connecting-ip: 203.0.113.9`, and global `fetch` mocked in dev mode, `serverApiFetch("/health/live")` calls `http://localhost:5080/health/live` with both headers.
- [x] **Step 2: Run it.** `npm --prefix web run test -- server-fetch` should FAIL. Add Vitest first if `create-next-app` didn't: `vitest`, `@vitejs/plugin-react`, `jsdom`, `@testing-library/react`, `@testing-library/jest-dom`, and a `"test": "vitest run"` script.
- [x] **Step 3: Implement** the files above. `web/src/app/spike/page.tsx` is a Server Component that renders the JSON from `serverApiFetch("/health/live")`, served dynamically. Add npm scripts `"cf:build": "opennextjs-cloudflare build"`, `"cf:preview": "opennextjs-cloudflare preview"` and `"cf:deploy": "wrangler deploy"` (npm runs scripts from `web/`, so `wrangler.jsonc` resolves; add `wrangler` as a devDependency).
- [x] **Step 4: Verify.**
  - `npm --prefix web run test` should PASS.
  - `docker build -t interviewcoach-api .` should succeed, and `docker run --rm -d -p 8080:8080 -e App__Version=local interviewcoach-api` followed by `curl localhost:8080/health/live` should return `{"status":"live","version":"local"}` (stop the container afterwards).
  - `npm --prefix web run cf:build` should succeed.
- [x] **Step 5: Commit.** `git commit -m "feat(hosting): API container image, Worker routing, OpenNext build, server fetch (R3, R4, R18)"`

### Task 6: Spike harnesses for R2 and Gemini

Covers: R6, R7 (harness code only; runs are in Task 7)

**Files:**
- Create: `src/InterviewCoach.Api/Spike/SpikeEndpoints.cs` (to be deleted in Task 7), `web/src/app/spike/upload/page.tsx`
- Create: `tests/InterviewCoach.IntegrationTests/Spike/GeminiTextSpikeTests.cs`

**Interfaces:**
- Produces (temporary): `POST /api/v1/_spike/upload-intent`, which requires an authenticated user. Body `{fileName, sizeBytes, sha256}`; response `{objectKey, uploadUrl}`, a presigned `PUT` URL valid for 10 minutes, created with `AWSSDK.S3` against `https://<R2:AccountId>.r2.cloudflarestorage.com` (`ForcePathStyle`). `POST /api/v1/_spike/upload-confirm {objectKey, sizeBytes, sha256}` returns `{exists, sizeMatches, hashMatches}`; the hash check downloads the object and hashes it.

- [x] **Step 1: Write the test.** `GeminiTextSpikeTests.Structured_output_per_alias`, skipped unless the env var `GEMINI_LIVE=1`: for each of `Gemini:EconomyModelId` and `Gemini:ReasoningModelId`, a raw `HttpClient` POST to `generateContent` with `responseMimeType: application/json` and a `responseJsonSchema` of `{"type":"object","properties":{"ok":{"type":"boolean"}},"required":["ok"]}` returns JSON with `ok` set, and `usageMetadata.promptTokenCount > 0`. Write the model ID and token counts to the test output (no content).
- [x] **Step 2: Implement** the spike endpoints and a minimal upload page: a file input, then intent, then `fetch(uploadUrl, {method: "PUT"})`, then confirm, with the three booleans displayed.
- [x] **Step 3: Verify.** `dotnet test` should PASS, with the Gemini spike test skipped. `npm --prefix web run build` should succeed.
- [x] **Step 4: Commit.** `git commit -m "feat(spike): R2 upload and Gemini text spike harnesses (R6, R7)"`

### Task 7: Owner spike gate (an autonomous executor stops here)

Covers: R2, R3, R4, R5, R6, R7, R8, R9

This task needs the owner and the real accounts from `docs/setup/foundation-setup.md`. An executor with no owner present marks it `blocked: owner gate` and stops. Tasks 8–16 don't start until every record says PASS.

- [x] **Step 1:** The owner completes the setup checklist.
- [x] **Step 2: Deploy** from PowerShell on the owner's Windows machine:
  1. `dotnet ef migrations bundle -p src/InterviewCoach.Infrastructure -s src/InterviewCoach.Api --self-contained -r win-x64 -o artifacts/efbundle.exe --force`
  2. `artifacts/efbundle.exe --connection $env:NEON_DIRECT_CONNECTION`
  3. `npm --prefix web run cf:build`
  4. `npm --prefix web run cf:deploy -- --var "APP_VERSION:$(git rev-parse HEAD)"`. Task 5 defines `cf:deploy` as `wrangler deploy`, run from `web/`, so `wrangler.jsonc` and its relative paths resolve.

  Task 16's CI builds the bundle for `linux-x64` instead.
- [x] **Step 3: Run each spike and fill its record.**
  - R3: memory, cold start, and the direct-reach refusal.
  - R4: the five checks.
  - R5: ready shows database `ok`, and `pg_dump` over the direct URL succeeds.
  - R6: the upload page shows true/true/true, and an unsigned `GET` on the object is refused.
  - R7: `GEMINI_LIVE=1 dotnet test --filter GeminiTextSpikeTests`, with the model IDs recorded and the rate card checked.
  - R8: open `https://<worker>.workers.dev/auth/login?returnUrl=/health/live`, sign in with the allowed account, then open `/auth/me`, which shows the email. Restart the container deterministically by deploying a new image: make a throwaway commit (`git commit --allow-empty -m "spike: restart"`) and repeat Step 2's item 4 with the new SHA, then confirm `/health/live` reports that SHA (the container reads `App__Version` only at start, so a new SHA proves a restart). If it still reports the old SHA, the container wasn't replaced: wait 31 minutes with no traffic (past `sleepAfter = "30m"`), then confirm the new SHA. Open `/auth/me` again in the same browser, and it still shows the email. A denied account lands on `/private`, which is a 404 until Task 13 builds it; the only check there is that no cookie is set.
- [x] **Step 4:** For each passing spike that fixed a choice (adapter, model IDs, instance type), add a row to `docs/DECISION_LOG.md`.
- [x] **Step 5: If any spike fails, stop.** _(n/a: all spikes passed)_ Write the FAIL record, and let the owner pick the alternative (spec R9).
- [x] **Step 6: When all spikes pass,** delete `SpikeEndpoints.cs` and `web/src/app/spike/upload/`, then commit `chore(spike): spikes passed, remove _spike endpoints (R2–R9)`. Keep `web/src/app/spike/page.tsx` out of production: delete it too.

## Phase B: features (Tasks 8–16, only after Task 7)

### Task 8: Auth completion: denial, cookie lifetime, CSRF, rate limits, sign-out, failures, test handler

Covers: R14, R15, R17, R18 (rate limits), R19, R39, R42 (API half)

**Files:**
- Modify: `src/InterviewCoach.Api/Auth/AuthSetup.cs`, `src/InterviewCoach.Api/Auth/AuthEndpoints.cs`, `src/InterviewCoach.Api/Program.cs`
- Create: `src/InterviewCoach.Api/Auth/ReturnUrl.cs`, `src/InterviewCoach.Api/Auth/SignInDecision.cs`, `src/InterviewCoach.Api/Auth/TestAuthHandler.cs`, `src/InterviewCoach.Api/Security/AntiforgerySetup.cs`, `src/InterviewCoach.Api/Security/RateLimitingSetup.cs`
- Create: `src/InterviewCoach.Application/Audit/IAuditLog.cs`, `src/InterviewCoach.Infrastructure/Audit/AuditLog.cs`
- Modify: `docs/API_SPEC.md` (auth rows → `/auth/login` and `/auth/signin-google`)
- Test: `tests/InterviewCoach.UnitTests/Auth/ReturnUrlTests.cs`, `tests/InterviewCoach.IntegrationTests/Auth/AuthFlowTests.cs`, `tests/InterviewCoach.IntegrationTests/Security/CsrfTests.cs`, `tests/InterviewCoach.IntegrationTests/Security/RateLimitTests.cs`

**Interfaces:**
- Consumes: the Task 4 schemes, `ClientIpResolver.Resolve`, and `ApiFactory`.
- Produces: `static Task<bool> SignInDecision.ApplyAsync(HttpContext ctx, string? email, bool emailVerified, CancellationToken ct)` in `src/InterviewCoach.Api/Auth/SignInDecision.cs`. It runs `AllowedEmailPolicy`, writes `auth.sign_in` or `auth.sign_in_denied`, returns whether sign-in is allowed, and never signs in or redirects itself.
- Produces: `static string ReturnUrl.Sanitize(string? value)`, which returns `value` only if it starts with a single `/`, has no `//` or `/\` prefix, and survives URL-decoding with that rule intact; otherwise it returns `/`.
- Produces: `IAuditLog.RecordAsync(string eventType, IReadOnlyDictionary<string, string>? metadata, CancellationToken ct)`. Event types used: `auth.sign_in`, `auth.sign_in_denied`, `consent.accepted`, `consent.withdrawn`.
- Produces: `TestAuthHandler`, registered only when the environment is `Testing`. It becomes the challenge scheme for `/auth/login` only when `TestAuth:Enabled=true` (the `ApiFactory` default). Tests of the real OIDC path (Task 4's `LoginChallengeTests`, and `Oidc_remote_failure_redirects_signin_with_error` below) set it to false and use the static OIDC `Configuration`. `GET /auth/login` signs `AllowedGoogleEmail` in immediately (issuing the real cookie) and redirects to `{PublicOrigin}{returnUrl}`. Header `X-Test-Email` on `/auth/login` simulates another account, which takes the denial path.
- Produces: `GET /api/v1/bootstrap` must include a `csrfToken` field (Task 9 owns the rest of bootstrap; this task adds an `/api/v1/bootstrap` stub returning `{csrfToken}` that Task 9 extends). Antiforgery header name `X-CSRF-TOKEN`.
- Produces: rate-limit policies `"sign-in"` and `"gemini"`, partitioned by `ClientIpResolver.Resolve`. Task 10 applies `"gemini"` to AI endpoints.

- [x] **Step 1: Write the failing tests.**
  - `ReturnUrlTests` (theory): `"/settings?x=1"` → same; and `null`, `""`, `"//evil.com"`, `"/\\evil.com"`, `"https://evil.com"`, `"%2F%2Fevil.com"`, `"settings"` → `"/"`.
  - `AuthFlowTests`:
    - `Allowed_sign_in_sets_host_cookie_and_audits`: the `Set-Cookie` header has name `__Host-interviewcoach`, `httponly`, `secure`, `samesite=lax` and `path=/`, and an `auth.sign_in` row exists.
    - `Denied_account_redirects_private_without_cookie_and_audits`: the response is a 302 to `http://localhost:3000/private` (`{PublicOrigin}/private`), with no cookie and an `auth.sign_in_denied` row. The test handler and the real `OnTokenValidated` both call one shared `SignInDecision.ApplyAsync` (contract in the Interfaces block and Step 3), so this test exercises the production denial code.
    - `Me_returns_email`.
    - `Me_without_cookie_is_401`: this API endpoint must not redirect.
    - `Expired_cookie_is_401`: use a `FakeTimeProvider` advanced 31 days.
    - `Sliding_expiry_defaults_7_days_absolute_30`: the configured `ExpireTimeSpan` and the absolute check use the defaults when config is missing.
    - `Logout_clears_cookie_and_redirects_signin`: `POST` with a valid CSRF token gives 302 to `{PublicOrigin}/signin` and an expired cookie.
    - `Oidc_remote_failure_redirects_signin_with_error`: raise `OnRemoteFailure` by calling `/auth/signin-google?error=access_denied&state=bad`; the result is a 302 to `{PublicOrigin}/signin?error=1`, never 500.
    - `Login_return_url_is_sanitized`: `returnUrl=//evil.com` gives a final redirect to `{PublicOrigin}/`.
    - `Test_handler_absent_in_production`: a factory with environment `Production` has no `Test` auth scheme registered.
  - `CsrfTests`, all against `POST /auth/logout`:
    - `Post_without_token_is_400_problem`: authenticated, no header, gives 400 `application/problem+json`.
    - `Post_unauthenticated_without_token_is_401`.
    - The callback exemption is structural: Google calls it with GET (`response_mode=query`), and antiforgery applies only to POST, PUT, PATCH and DELETE endpoints. So there's no test for it; `Oidc_remote_failure_redirects_signin_with_error` covers the callback's failure path.
  - `RateLimitTests.Sign_in_limited_per_ip_me_not_limited`: with `RateLimiting:SignInPerMinute=2`, the third `/auth/login` returns 429, and 5 calls to `/auth/me` don't.
  - `RateLimitTests.Callback_limited_per_ip`: with `RateLimiting:SignInPerMinute=2` and `TestAuth:Enabled=false`, three `GET /auth/signin-google?state=bad` calls: the first two give 302 and the third gives 429.
  - `RateLimitTests.Limits_partitioned_by_cf_connecting_ip`: with `ForwardedHeaders:TrustCfConnectingIp=true` and the limit at 2, two calls from `CF-Connecting-IP: 203.0.113.1` plus one from `203.0.113.2` all succeed.
- [x] **Step 2: Run them.** `dotnet test --filter "ReturnUrl|AuthFlow|Csrf|RateLimit"` should FAIL.
- [x] **Step 3: Implement.**
  - `SignInDecision`: `static Task<bool> ApplyAsync(HttpContext ctx, string? email, bool emailVerified, CancellationToken ct)`. It runs `AllowedEmailPolicy`, writes `auth.sign_in` or `auth.sign_in_denied`, and returns whether the sign-in is allowed; it never signs in itself. The OIDC `OnTokenValidated` calls it. If it returns true, add `issued_at` (Task 4) and let the OIDC handler sign in; if false, `HandleResponse()` and redirect to `{PublicOrigin}/private`. `TestAuthHandler` calls it too. If it returns true, the handler builds a principal with `email` and `issued_at`, calls `SignInAsync("Cookies", …)` and redirects to `{PublicOrigin}{returnUrl}`; if false, it redirects to `{PublicOrigin}/private`.
  - Cookie: `SlidingExpiration = true` and `ExpireTimeSpan` = sliding days. Enforce the absolute limit in `OnValidatePrincipal`: read the `issued_at` claim (not `IssuedUtc`, which resets on renewal) and reject the principal when it's older than the absolute days. `OnRedirectToLogin` returns 401, and so does `OnRedirectToAccessDenied`.
  - Antiforgery: `AddAntiforgery(o => o.HeaderName = "X-CSRF-TOKEN")`, validated by an endpoint filter on POST, PUT, PATCH and DELETE, applied after authorization (so missing auth gives 401 first). Mark `/auth/signin-google` exempt; it's handled by the OIDC middleware, not an endpoint.
  - `OnRemoteFailure` and `OnAccessDenied` call `HandleResponse()` and redirect to `{PublicOrigin}/signin?error=1`.
  - Rate limiting: `AddRateLimiter` with fixed-window limiters, and a global `PartitionedRateLimiter` keyed on `ClientIpResolver.Resolve`. Its partition function picks the `"sign-in"` limit when the request path is `/auth/login` or `/auth/signin-google`. The `"gemini"` limit comes from endpoint metadata (`.RequireRateLimiting("gemini")`), and everything else gets no limiter. `app.UseRateLimiter()` runs before `UseAuthentication()`, so the OIDC middleware's callback is limited too. Rejections return 429.
- [x] **Step 4: Run them again.** Re-run Step 2's command and expect PASS. Update the `docs/API_SPEC.md` auth rows.
- [x] **Step 5: Commit.** `git commit -m "feat(auth): denial, cookie lifetime, CSRF, rate limits, logout, OIDC failures, test handler (R14, R15, R17, R18, R19, R39, R42)"`

### Task 9: Developer Profile, Settings, AI Consent and bootstrap API

Covers: R20, R21, R22 (API), R23 (API), R25

**Files:**
- Create: `src/InterviewCoach.Domain/Settings/AiConsentState.cs`, `src/InterviewCoach.Application/Settings/SettingsService.cs`, `src/InterviewCoach.Application/DeveloperProfiles/DeveloperProfileService.cs`, `src/InterviewCoach.Api/Endpoints/SettingsEndpoints.cs`, `src/InterviewCoach.Api/Endpoints/DeveloperProfileEndpoints.cs`, `src/InterviewCoach.Api/Endpoints/BootstrapEndpoints.cs`
- Test: `tests/InterviewCoach.UnitTests/Settings/AiConsentStateTests.cs`, `tests/InterviewCoach.IntegrationTests/Endpoints/DeveloperProfileTests.cs`, `SettingsTests.cs`, `ConsentTests.cs`, `BootstrapTests.cs`

**Interfaces:**
- Produces: `enum AiConsentState { Never, Current, Outdated, Withdrawn }`, serialized lowercase. `static AiConsentState AiConsent.Derive(DateTimeOffset? consentAt, string? consentVersion, DateTimeOffset? withdrawnAt, string currentVersion)`, applying the R21 order.
- Produces: `IAiConsentReader.GetStateAsync(CancellationToken) : Task<AiConsentState>` in Application, implemented by `SettingsService`. Task 10 uses it.
- Produces JSON contracts (camelCase):
  - `GET /api/v1/developer-profile` → `{displayName, currentRole, yearsExperience, defaultCareerProfileKey, defaultTargetLevel}`, with every field nullable. `PUT` takes the same body and returns the saved body.
  - `GET /api/v1/settings` → `{theme: "light"|"dark"|"system", aiConsent: {state, acceptedVersion, acceptedAt, withdrawnAt, currentVersion}}`. `PUT` takes `{theme}`.
  - `POST /api/v1/settings/consent` takes `{version}`. It returns 204, or 409 Problem Details with code `CONSENT_VERSION_MISMATCH`. `DELETE /api/v1/settings/consent` returns 204.
  - `GET /api/v1/bootstrap` → `{appVersion, profileComplete, aiConsentState, consentVersion, csrfToken}`.

- [x] **Step 1: Write the failing tests.**
  - `AiConsentStateTests` covers all four R21 rows, plus withdrawn-wins-even-when-version-current.
  - `DeveloperProfileTests`:
    - `Put_then_get_round_trips`.
    - `Validation_errors` (theory): a display name of 121 chars, a current role of 161 chars, years `-1`, years `60.5`, years `3.25`, a career key of 81 chars, and target level `"expert"` each give 400 with `errors` keyed by the camelCase field.
    - `All_null_is_valid`.
  - `SettingsTests.Theme_round_trips` and `Invalid_theme_is_400`.
  - `ConsentTests`:
    - `Accept_current_sets_fields_clears_withdrawn_and_audits`: the audit metadata is `{version}`.
    - `Accept_stale_version_is_409_CONSENT_VERSION_MISMATCH`.
    - `Withdraw_sets_withdrawn_only_and_audits`.
    - `State_transitions_never_current_withdrawn_current`.
  - `BootstrapTests.Returns_version_completeness_consent`: `profileComplete` is false until both display name and current role are set, and `consentVersion == "2026-12-10"`.
- [x] **Step 2: Run them.** `dotnet test --filter "AiConsentState|DeveloperProfileTests|SettingsTests|ConsentTests|BootstrapTests"` should FAIL.
- [x] **Step 3: Implement.** Use the minimal-API endpoint groups under `/api/v1`, with `.RequireAuthorization()` and the Task 8 CSRF filter. Validate through `IValidatableObject` or explicit checks that return `TypedResults.ValidationProblem`. "One decimal" means `value * 10` is an integer.
- [x] **Step 4: Run them again.** Re-run Step 2's command and expect PASS.
- [x] **Step 5: Commit.** `git commit -m "feat(settings): Developer Profile, Settings, AI Consent, bootstrap API (R20–R23, R25)"`

### Task 10: Gemini adapter and Usage Ledger

Covers: R24 (server guard), R29, R30, R31, R32, R33, R40

**Files:**
- Create: `src/InterviewCoach.Application/Ai/IGenerativeAIProvider.cs`, `AiErrors.cs`, `IUsageLedger.cs`
- Create: `src/InterviewCoach.Infrastructure/Ai/GeminiOptions.cs`, `GeminiProvider.cs`, `RateCard.cs`, `UsageLedger.cs`
- Create: `src/InterviewCoach.Api/Errors/ProblemMapping.cs`
- Test: `tests/InterviewCoach.UnitTests/Ai/GeminiProviderTests.cs`, `tests/InterviewCoach.UnitTests/Ai/RateCardTests.cs`, `tests/InterviewCoach.IntegrationTests/Ai/UsageLedgerTests.cs`, `tests/InterviewCoach.IntegrationTests/Ai/GeminiLiveSmokeTests.cs`
- Delete: `tests/InterviewCoach.IntegrationTests/Spike/GeminiTextSpikeTests.cs` (replaced by the live smoke test)

**Interfaces:**
- Consumes: `IAiConsentReader` (Task 9) and the rate-limit policy `"gemini"` (Task 8). No endpoint calls Gemini in this piece, so the policy is applied by the first AI endpoint in a later piece.
- Produces, in Application:
  - `Task<StructuredResult<T>> IGenerativeAIProvider.GenerateStructuredAsync<T>(StructuredRequest request, CancellationToken ct)`
  - `record StructuredRequest(string OperationId, string TaskAlias, string SystemInstruction, string UserContent, string ResponseJsonSchema)`
  - `record StructuredResult<T>(T Value, string ModelId, int Attempts)`
  - Task aliases are constants `TaskAliases.TextEconomy = "gemini.text.economy"` and `TaskAliases.TextReasoning = "gemini.text.reasoning"`.
- Produces errors in `AiErrors.cs`, mapped in `ProblemMapping`: `AiConsentRequiredException` → 403 `CONSENT_REQUIRED`; `AiProviderUnavailableException` → 503 `AI_PROVIDER_TEMPORARILY_UNAVAILABLE`; `AiOutputInvalidException` → 502 `AI_OUTPUT_INVALID`; `AiProviderException` → 502 `AI_PROVIDER_ERROR`. Problem `detail` never contains provider text.
- Produces: `Task IUsageLedger.RecordAsync(UsageRecord record, CancellationToken ct)`, with `record UsageRecord(string OperationId, string TaskAlias, string ModelId, long InputTokens, long OutputTokens, long ThinkingTokens, string UsageMetadataJson)`.
- Produces: `RateCard.Estimate(string modelId, long input, long output, long thinking) : (decimal Usd, string Version)`, with thinking priced at the output rate and per-million pricing.

**Behaviour the tests pin:**
- Every HTTP attempt within one call increments a single attempt counter starting at 1. Each attempt whose response has `usageMetadata` records the ledger operation `"{OperationId}#{attempt}"`.
- Transient means 429, 5xx, `HttpRequestException`, or a timeout not caused by the caller's token. Up to 3 retries, with backoff of 1s, 2s and 4s through the injected `TimeProvider`.
- Output that fails `JsonSchema.Net` validation gets one repair call (the original request plus an instruction to return only valid JSON for the schema). If that also fails, throw `AiOutputInvalidException`.
- Ledger writes: `INSERT … ON CONFLICT (operation_id) DO NOTHING`, retried 3 times. After that, log at Error level with `{OperationId, TaskAlias, ModelId, InputTokens, OutputTokens, ThinkingTokens}` and still return the AI result.

- [x] **Step 1: Write the failing tests.** Use a fake `HttpMessageHandler` and `FakeTimeProvider`.
  - `GeminiProviderTests`:
    - `Success_returns_value_and_records_one_row`: operation `op1#1`, alias, model, token counts, `reservation_status` reconciled, cost from the rate card, `rate_card_version`, FX and PHP cost.
    - `Invalid_then_repaired_records_two_rows`: `#1` and `#2`.
    - `Invalid_twice_throws_AiOutputInvalid`.
    - `Transient_429_then_success_retries`: 2 rows, and the delay was 1s.
    - `Transient_exhausted_after_3_retries_throws_unavailable`: 4 attempts in total.
    - `Non_transient_400_not_retried_throws_AiProviderException`: 1 attempt.
    - `Consent_not_current_throws_without_http_call`: the handler's call count is 0, for each of never, outdated and withdrawn.
    - `Attempt_without_usage_metadata_writes_no_row`.
    - `Ledger_failure_still_returns_result_and_logs_counts_only`: the logged message has no prompt or response text, and the API key doesn't appear in any log.
    - `Api_key_sent_in_header_not_url`.
  - `RateCardTests.Thinking_priced_as_output`: 1M input at $1, plus 1M output and 1M thinking at $2, gives $5.
  - `UsageLedgerTests.Duplicate_operation_id_creates_one_row` (sequential), and `Concurrent_same_operation_id_one_row_no_exception` (parallel, `Task.WhenAll` of 2).
  - `GeminiLiveSmokeTests`: skipped unless `GEMINI_LIVE=1`; one economy call through the real provider succeeds.
- [x] **Step 2: Run them.** `dotnet test --filter "GeminiProvider|RateCard|UsageLedger"` should FAIL.
- [x] **Step 3: Implement.** Request: `POST {base}/{ApiVersion}/models/{modelId}:generateContent`, with header `x-goog-api-key`, `systemInstruction`, `contents`, and `generationConfig.responseMimeType="application/json"` with `responseJsonSchema`. Read usage from `promptTokenCount`, `candidatesTokenCount` and `thoughtsTokenCount`. Register the provider through `AddHttpClient` with a 60s timeout.
- [x] **Step 4: Run them again.** Re-run Step 2's command and expect PASS.
- [x] **Step 5: Commit.** `git commit -m "feat(ai): Gemini structured-output adapter, consent guard, Usage Ledger (R24, R29–R33, R40)"`

### Task 11: Readiness config check and audit purge

Covers: R34 (API half), R35

**Files:**
- Modify: `src/InterviewCoach.Api/Health/HealthEndpoints.cs`
- Create: `src/InterviewCoach.Api/Health/RequiredConfig.cs`, `src/InterviewCoach.Infrastructure/Audit/AuditPurgeService.cs` (`BackgroundService`)
- Test: `tests/InterviewCoach.UnitTests/Health/RequiredConfigTests.cs`, `tests/InterviewCoach.IntegrationTests/Audit/AuditPurgeTests.cs`

**Interfaces:**
- Produces: `static IReadOnlyList<string> RequiredConfig.Missing(IConfiguration c)`, which returns the names that are missing or whitespace from this list: `ConnectionStrings:Postgres`, `App:PublicOrigin`, `Google:ClientId`, `Google:ClientSecret`, `AllowedGoogleEmail`, `DataProtection:KeyEncryptionKey`, `Gemini:ApiKey`, `Gemini:EconomyModelId`, `Gemini:ReasoningModelId`, `AiConsent:CurrentVersion`, `Gemini:RateCard:Version`, `AiBudget:FxPhpPerUsd`, plus a `Gemini:RateCard:Models:<id>` entry for each configured model ID. `/health/ready` adds `"config": "ok"`, or the missing names; names only, never values.
- Produces: `AuditPurgeService` runs once at start, then on a 24h `PeriodicTimer` using the injected `TimeProvider`. It runs `ExecuteDeleteAsync` on `created_at < now - 90 days`.

- [x] **Step 1: Write the failing tests.**
  - `RequiredConfigTests.All_present_is_empty`.
  - `Missing_model_rate_is_reported`.
  - `Optional_auth_and_rate_limit_not_required`.
  - `AuditPurgeTests.Deletes_older_than_90_days_on_start_keeps_newer`: seed rows at 91 and 89 days old, start the host, and only the 89-day row remains.
  - `Runs_again_after_24h`: advance the `FakeTimeProvider` by 24h, and a newly aged row is deleted.
- [x] **Step 2: Run them.** `dotnet test --filter "RequiredConfig|AuditPurge"` should FAIL.
- [x] **Step 3: Implement** the files above.
- [x] **Step 4: Run them again.** Re-run Step 2's command and expect PASS. Then run the full `dotnet test`.
- [x] **Step 5: Commit.** `git commit -m "feat(ops): readiness config check, 90-day audit purge (R34, R35)"`

### Task 12: Web foundation: tokens, theme, API client, Connecting state

Covers: R12, R15 (web redirect), R34 (web half)

**Files:**
- Create: `web/scripts/build-tokens.mjs` (reads `../docs/design-tokens.json` and writes `web/src/app/tokens.css`), `web/src/app/tokens.css` (generated, committed). It emits these CSS custom properties, named by kebab-casing the JSON path:
  - `:root`: `color.palette.*` as `--palette-<group>-<step>`; `color.brand.*` as `--brand-<key>`; `color.accent.*` (except `name`) as `--accent-<key>`; `color.semantic.light.*` as `--color-<key>`; `typography.fontFamily.*` as `--font-<key>` (array values joined with `, `, and names containing spaces quoted); `typography.scale.*` as `--text-<key>`; `typography.weights.*` as `--font-weight-<key>`; `typography.lineHeight.*` as `--leading-<key>`; `spacing.scale.*` as `--space-<key>`; `radius.*` as `--radius-<key>`; `shadows.*` except `guidance` (prose) as `--shadow-<key>`; `motion.durationsMs.*` as `--duration-<key>` (in ms); and `motion.easing.*` as `--ease-<key>`.
  - `[data-theme=dark]`, and `[data-theme=system]` inside `@media (prefers-color-scheme: dark)`: `color.semantic.dark.*` as `--color-<key>`.
- Modify: `web/src/app/globals.css`, `web/src/app/layout.tsx`
- Create: `web/src/lib/api/client.ts`, `web/src/lib/api/errors.ts`, `web/src/components/connecting-shell.tsx`
- Modify: `web/src/lib/api/server-fetch.ts`. Add `serverApiJson<T>(path: string, init?: RequestInit): Promise<T>`, which wraps `serverApiFetch`. It throws `NotReadyError` on a network error (any thrown `fetch` error) or when `isNotReady(status, body)` holds, `ApiError` on any other non-2xx, and `UnauthorizedError` (added to `errors.ts`) on 401. Server Components use `serverApiJson`.
- Test: `web/src/lib/api/server-fetch.test.ts` adds `json_network_error_throws_NotReady`, `json_503_without_code_throws_NotReady`, `json_503_with_code_throws_ApiError` and `json_401_throws_Unauthorized`.
- Test: `web/src/lib/api/client.test.ts`, `web/src/components/connecting-shell.test.tsx`, `web/scripts/build-tokens.test.ts`

**Interfaces:**
- Produces, in `errors.ts`: `class ApiError extends Error { status: number; code?: string; fieldErrors?: Record<string, string[]> }`, `class NotReadyError extends Error`, and `isNotReady(status: number, body: unknown): boolean`. The last is true only for 502, 503 or 504 when the body isn't Problem Details with a `code`.
- Produces, in `client.ts`:
  - `apiFetch<T>(path: string, init?: RequestInit): Promise<T>`, browser-side. It attaches `X-CSRF-TOKEN` from `getBootstrap()` on non-GET requests. On 401 it sets `window.location.href = "/signin?returnUrl=" + encodeURIComponent(pathname + search)`. Not-ready and network failures throw `NotReadyError`; any other non-2xx throws `ApiError`.
  - `getBootstrap(): Promise<Bootstrap>` (cached, with `invalidateBootstrap()`).
  - `type Bootstrap = {appVersion: string; profileComplete: boolean; aiConsentState: "never"|"current"|"outdated"|"withdrawn"; consentVersion: string; csrfToken: string}`.
- Produces: `<ConnectingShell />`, a client component. It polls `/health/ready` every 2000 ms and calls `location.reload()` on a 200. After 60 000 ms it shows "The service isn't responding" with a Retry button that restarts the wait.
- Produces: `<html data-theme="light|dark|system">`. The root layout reads the theme with `serverApiJson("/api/v1/settings")` when the session cookie is present, and otherwise (or on any error) uses `system`. CSS applies dark tokens for `[data-theme=dark]` and for `[data-theme=system]` inside `@media (prefers-color-scheme: dark)`, so there's no flash and no script.

- [x] **Step 1: Write the failing tests.**
  - `client.test.ts`:
    - `adds_csrf_header_on_put`.
    - `no_csrf_on_get`.
    - `401_redirects_to_signin_with_return_url`.
    - `503_without_code_throws_NotReady`.
    - `503_with_code_throws_ApiError_with_code`: uses `AI_PROVIDER_TEMPORARILY_UNAVAILABLE`.
    - `network_error_throws_NotReady`.
    - `400_maps_field_errors`.
  - `connecting-shell.test.tsx`, with fake timers: `reloads_when_ready`, and `shows_retry_after_60s_and_retry_restarts`.
  - `build-tokens.test.ts.generated_css_matches_committed`: running the generator to a string equals the committed `tokens.css`. The output includes every leaf value of `color.palette`, `color.semantic.light`, `color.semantic.dark`, `spacing.scale`, `radius` and `shadows` (except `shadows.guidance`, which must be absent), and each `color.semantic.dark` key appears inside both dark selectors.
- [x] **Step 2: Run them.** `npm --prefix web run test` should FAIL.
- [x] **Step 3: Implement.** Map the generated CSS variables into the Tailwind v4 `@theme` in `globals.css`. Add `"tokens": "node scripts/build-tokens.mjs"`.
- [x] **Step 4: Verify.** `npm --prefix web run test` should PASS, and so should `npm --prefix web run lint` and `npx --prefix web tsc --noEmit -p web`.
- [x] **Step 5: Commit.** `git commit -m "feat(web): design tokens, theme without flash, API client, Connecting state (R12, R15, R34)"`

### Task 13: Sign-in page, private page, app shell, Dashboard

Covers: R26, R27, R42 (web half), R19 (sign-out action), R14 (private page)

**Files:**
- Create: `web/src/app/signin/page.tsx`, `web/src/app/private/page.tsx`, `web/src/app/(app)/layout.tsx`, `web/src/app/(app)/page.tsx` (Dashboard), `web/src/components/app-shell/sidebar.tsx`, `header.tsx`, `mobile-drawer.tsx`, `sign-out-button.tsx`
- Delete: `web/src/app/page.tsx` (the create-next-app default)
- Create: `web/src/middleware.ts`
- Test: `web/src/app/signin/page.test.tsx`, `web/src/components/app-shell/app-shell.test.tsx`, `web/src/app/(app)/dashboard.test.tsx`, `web/src/middleware.test.ts`, `web/src/app/(app)/app-layout.test.tsx`
- Rule: `(app)/page.tsx` and `(app)/settings/page.tsx` catch `UnauthorizedError` from `serverApiJson` and redirect exactly as the layout does (same `x-pathname` rule), because Next renders pages and layouts concurrently.

**Interfaces:**
- Consumes: `serverApiJson`, `UnauthorizedError`, `apiFetch`, `getBootstrap`, `ConnectingShell` and `NotReadyError`.
- Not-ready handling (R34), one rule: every Server Component that calls `serverApiJson` (Task 12) catches `NotReadyError` and renders `<ConnectingShell/>`. Those are the root layout's theme read (Task 12; it falls back to `system` and doesn't render the shell, since the `(app)` layout below it will), `(app)/layout.tsx`, `(app)/page.tsx` and `(app)/settings/page.tsx`. Client components that `GET` through `apiFetch` (none in this piece beyond `getBootstrap`) render `<ConnectingShell/>` on `NotReadyError`. Mutations never do (Task 14).
- Produces: the `(app)/layout.tsx` server layout. It fetches `/auth/me` and `/api/v1/bootstrap` through `serverApiJson`. On `UnauthorizedError` it calls `redirect("/signin?returnUrl=" + encodeURIComponent(path))`. Here `path` is the `x-pathname` request header, set by `web/src/middleware.ts` (created in this task) to `pathname + search` for every request (Next layouts don't receive the pathname); not ready renders `<ConnectingShell/>`. Otherwise it renders the shell (DESIGN_SYSTEM §5: collapsible sidebar, header, and a mobile drawer under the `md` breakpoint) with nav items exactly Dashboard (`/`) and Settings (`/settings`), and the email and a sign-out button in the header.
- Sign-out: `POST /auth/logout` with CSRF, then follow the response to `/signin`.
- Copy (exact):
  - Sign-in page: the app name "AI Interview Coach" and the button "Sign in with Google" (an `<a href="/auth/login?returnUrl=…">`). With `?error=1`, it shows "Sign-in didn't work. Please try again."
  - Private page: "This app is private" plus a link back to `/signin`.
  - Dashboard greeting: "Welcome back, {displayName}" or "Welcome back".
  - Incomplete prompt: "Complete your Developer Profile", linking to `/settings#developer-profile`.
  - Consent prompt when the state isn't `current`: "AI Consent: {Never given|Outdated|Withdrawn}", linking to `/settings#privacy`.

- [x] **Step 1: Write the failing tests.**
  - Sign-in: `renders_button_with_return_url` and `shows_error_message_on_error_param`.
  - App shell: `nav_has_only_dashboard_and_settings`, `header_shows_email_and_sign_out`, `sidebar_collapses`, `mobile_drawer_opens`.
  - `middleware.test.ts.sets_x_pathname_with_search`.
  - `app-layout.test.tsx`: `unauthorized_redirects_to_signin_with_return_url`, with `redirect` mocked, `x-pathname` set to `/settings?x=1`, and the expected target `/signin?returnUrl=%2Fsettings%3Fx%3D1`; and `not_ready_renders_connecting_shell`.
  - Dashboard: `greets_by_display_name`, `neutral_greeting_without_name`, `shows_profile_prompt_when_incomplete`, `hides_profile_prompt_when_complete`, `shows_consent_link_unless_current`.
- [x] **Step 2: Run them.** `npm --prefix web run test` should FAIL.
- [x] **Step 3: Implement.** Use shadcn components (`button`, `sheet`, `card`, `separator`) added through `npx shadcn@latest add`.
- [x] **Step 4: Verify.** `npm --prefix web run test`, lint and typecheck should all PASS.
- [x] **Step 5: Commit.** `git commit -m "feat(web): sign-in, private page, app shell, Dashboard (R14, R19, R26, R27, R42)"`

### Task 14: Settings page and AI Consent modal

Covers: R22 (web), R23 (web), R24 (web), R28, R41 (Vitest part)

**Files:**
- Create: `web/src/app/(app)/settings/page.tsx`, `web/src/components/settings/appearance-form.tsx`, `developer-profile-form.tsx`, `privacy-section.tsx`, `account-section.tsx`
- Create: `web/src/lib/consent/notices.ts`, `web/src/components/consent/consent-modal.tsx`, `web/src/lib/consent/with-consent.ts`
- Test: `web/src/components/settings/*.test.tsx`, `web/src/components/consent/consent-modal.test.tsx`, `web/src/lib/consent/with-consent.test.ts`

**Interfaces:**
- Produces: `notices: Record<string, NoticeText>` in `notices.ts`, keyed `"2026-12-10"`. Its text covers the three R22 points: Google Gemini as the processor on the paid tier; the data categories (Developer Profile fields, JD and resume content, interview plan and context, answers and transcripts, submitted code); and that saved history is kept on withdrawal. `getNotice(version: string): NoticeText | undefined`.
- Produces: `withConsent<T>(call: () => Promise<T>, openModal: () => Promise<boolean>): Promise<T | undefined>`. On `ApiError` with code `CONSENT_REQUIRED`, it opens the modal. Accept means `POST /api/v1/settings/consent {version}`, `invalidateBootstrap()`, then retry `call` exactly once. Cancel resolves `undefined`.
- Produces: `<ConsentModal version open onResult(accepted: boolean) />`. A 409 shows "The privacy notice was updated. Reload to see the new version." A version with no notice text shows "The privacy notice is being updated. AI features are unavailable until then." and no Accept button.
- Settings sections have anchors `#appearance`, `#developer-profile`, `#privacy` and `#account`. Each form has loading, saved ("Saved"), validation-error (per-field messages from `fieldErrors`) and server-error ("Couldn't save. Your changes are still here; try again.") states. A `NotReadyError` on save shows the server-error state and keeps the input.
- The default Career Profile `<select>` is empty and disabled, with the helper text "Career Profiles arrive in a later update."

- [x] **Step 1: Write the failing tests.**
  - `appearance-form`: `saves_theme_and_shows_saved`, which also asserts that `document.documentElement.dataset.theme` equals the saved value afterwards. The form sets that attribute itself after a successful `PUT`, while the server render sets it on the next load.
  - `settings-page.test.tsx.renders_connecting_shell_when_not_ready`: with `serverApiJson` mocked to throw `NotReadyError`, the page renders `<ConnectingShell/>`.
  - `developer-profile-form`:
    - `shows_field_errors_from_400`.
    - `server_error_keeps_input`.
    - `not_ready_on_save_keeps_input_no_reload`.
    - `career_profile_select_disabled`.
  - `privacy-section`:
    - `accept_posts_current_version`.
    - `withdraw_calls_delete`.
    - `409_shows_reload_message`.
    - `unknown_version_shows_updating_and_no_accept`.
  - `account-section.shows_email_and_sign_out`.
  - `with-consent`:
    - `retries_once_after_accept`: the call count is 2.
    - `cancel_returns_undefined_no_retry`.
    - `second_consent_required_not_retried_again`: the call count stays 2.
- [x] **Step 2: Run them.** `npm --prefix web run test` should FAIL.
- [x] **Step 3: Implement** the files above.
- [x] **Step 4: Verify.** Tests, lint and typecheck should all PASS.
- [x] **Step 5: Commit.** `git commit -m "feat(web): Settings and AI Consent modal (R22–R24, R28, R41)"`

### Task 15: Playwright smoke

Covers: R41 (Playwright part)

**Files:**
- Create: `web/playwright.config.ts`, `web/e2e/foundation-smoke.spec.ts`, and `docker-compose.test.yml` at the repo root (`postgres:17` on 55432)
- Create: `scripts/e2e-up.ps1` and `scripts/e2e-up.sh`. Both start compose, run the migration bundle (or `dotnet ef database update` against the test database, which is fine for this local-only database), then start the API on port 5080 with exactly this config (mirroring `ApiFactory`):
  - `ASPNETCORE_ENVIRONMENT=Testing` and `TestAuth__Enabled=true`
  - `ConnectionStrings__Postgres=Host=localhost;Port=55432;Database=interviewcoach;Username=postgres;Password=postgres`
  - `App__PublicOrigin=http://localhost:3000` and `AllowedGoogleEmail=owner@example.test`
  - `Google__ClientId=test-client` and `Google__ClientSecret=test-secret`
  - `DataProtection__KeyEncryptionKey=AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=`

  Because test auth is on, the OIDC handler is registered but never contacted.

- [x] **Step 1: Write the test.** `foundation-smoke.spec.ts`:
  1. Go to `/`, which redirects to `/signin`.
  2. Click "Sign in with Google"; the test handler lands on the Dashboard showing "Welcome back".
  3. Open Settings and fill display name "Ada" and current role "Engineer". Save shows "Saved".
  4. The Dashboard shows "Welcome back, Ada" and no profile prompt.
  5. In Settings › Privacy, Accept, and the state shows current.
  6. Sign out lands on `/signin`.
- [x] **Step 2: Run it.** `scripts/e2e-up.sh` then `npm --prefix web run e2e` should PASS. `playwright.config.ts` `webServer` starts `npm run dev`.
- [x] **Step 3: Commit.** `git commit -m "test(e2e): foundation Playwright smoke (R41)"`

### Task 16: CI, Deploy workflow, deploy docs

Covers: R36, R37, R38

**Files:**
- Create: `.github/workflows/ci.yml`, `.github/workflows/deploy.yml`, `.gitleaks.toml` (default rules, allowlisting `docs/configuration/*.example*`)
- Modify: `docs/DEPLOYMENT_OPERATIONS.md` (§6 Deploy usage with the `sha` input; §9 a new "Failed deploy" runbook: dispatch Deploy with the last good `sha`; §7 note expand-only across adjacent releases)

**Behaviour:**
- `ci.yml` runs `on: pull_request` with these jobs:
  - `dotnet`: setup-dotnet from `global.json`, then `restore`, `build --no-restore`, `test --no-build` (Testcontainers works on `ubuntu-latest`), then `dotnet list package --vulnerable --include-transitive`, failing if the output contains "has the following vulnerable packages".
  - `web`: `npm ci`, `lint`, `tsc --noEmit`, `test`, then `npm audit --audit-level=high`.
  - `secrets`: `gitleaks/gitleaks-action@v2` with `fetch-depth: 0`.
- `deploy.yml` runs `on: workflow_dispatch` with an optional input `sha`. It fails unless `github.ref == 'refs/heads/main'`. Steps:
  1. Check out `main` with full history, resolve `SHA=${inputs.sha || HEAD}`, and fail unless `git merge-base --is-ancestor $SHA origin/main`. Then check out `$SHA`.
  2. Build the migration bundle and run it with `--connection "${{ secrets.NEON_DIRECT_CONNECTION }}"`.
  3. In `web/` (`working-directory: web`): `npm ci`, `npm run cf:build`, then `npm run cf:deploy -- --var APP_VERSION:$SHA` (this builds and pushes the container image).
  4. Loop: `curl -fsS https://<worker>.workers.dev/health/ready` every 10s for up to 30 tries. Pass when the HTTP status is 200 and `.version == $SHA` (checked with `jq`); otherwise fail.

  The `<worker>` host comes from the repo variable `WORKER_HOST`, and the R1 checklist gains that line.

- [x] **Step 1:** Write both workflows and `.gitleaks.toml`.
- [x] **Step 2: Verify locally.**
  - `npx --yes @action-validator/cli .github/workflows/ci.yml` and the same for `deploy.yml` should both validate. If the tool is unavailable, use `actionlint` via `docker run --rm -v "$PWD:/repo" -w /repo rhysd/actionlint:latest`.
  - `docker run --rm -v "$PWD:/repo" zricethezav/gitleaks:latest detect --source /repo --no-git` should report no leaks.
- [x] **Step 3:** Update `docs/DEPLOYMENT_OPERATIONS.md` and add the `WORKER_HOST` line to `docs/setup/foundation-setup.md`.
- [x] **Step 4: Commit.** `git commit -m "ci: PR checks and manual Deploy workflow with sha rollback (R36–R38)"`
