# Phase 1 · Piece 1 — Foundation

**Tier:** Full · **Status:** approved · **Branch:** phase-1-foundation (from main)

Part of [Phase 1 decomposition](./2026-12-10-phase-1-decomposition.md). This piece proves the hosting, auth, database, storage and Gemini text paths end to end (a walking skeleton), then builds the shared foundation every later piece uses: app shell, single-account sign-in, Settings, AI Consent, Developer Profile, the Gemini provider adapter and the Usage Ledger. Product and domain context: `docs/` (spec pack v2.2.0), `GLOSSARY.md`, `docs/DECISION_LOG.md`, `docs/adr/`.

## Existing state

This is a greenfield repo: there's no application code, no database, and no deployed environment or clients. The first EF Core migration creates the database from empty. Until production holds real data, rolling back means dropping and recreating the database. After that point, migrations follow the expand/contract rules in `docs/DEPLOYMENT_OPERATIONS.md` §7.

## Requirements

### Setup and spikes

- **R1** `docs/setup/foundation-setup.md` is a checklist the owner completes before any spike runs. For each item it gives the steps and the exact secret or config names it produces:
  - Cloudflare Workers Free plan, a Google Cloud project for Cloud Run, *(amended by 2026-12-12-cloudflare-free-hosting)* and two private R2 buckets, production and development, each with its own least-privilege API token.
  - A Neon project in AWS Singapore (`ap-southeast-1`) with a `main` branch for production and a `dev` branch for local development, each with pooled and direct connection strings. Local development never uses production data.
  - A Google OAuth 2.0 Web client whose redirect URIs are exactly `http://localhost:3000/auth/signin-google` and `https://<worker>.workers.dev/auth/signin-google`.
  - A Gemini Developer API key on a billing-enabled (paid-tier) project.
  - A CORS rule allowing `PUT` from the `workers.dev` origin on the production bucket, and from `http://localhost:3000` on the development bucket.
  - GitHub Actions secrets.
- **R2** Each spike below has a record at `docs/spikes/NN-<name>.md`. The record states the pass criteria, PASS or FAIL, measured values, and anything chosen (adapter, model IDs, instance type). When a spike passes and it fixed a choice, the choice is added to `docs/DECISION_LOG.md` as a new row.
- **R3 Spike: API hosting.** *(amended by 2026-12-12-cloudflare-free-hosting)* The API image (the repo's `Dockerfile`, official .NET 10 ASP.NET runtime image) runs on Google Cloud Run in `asia-southeast1`. `/health/live` and `/health/ready` answer through the Worker on the `workers.dev` URL with the deployed SHA. A direct call to the `*.run.app` URL without the `X-Origin-Auth` header gets `403`. The record includes idle memory and cold-start time to ready.
- **R4 Spike: Next.js adapter.** The Next.js App Router app is deployed to the same Worker on `workers.dev` and must pass all of these:
  - a server-rendered page
  - a Server Component that reads data from the API
  - static assets
  - an auth cookie set by the API that reaches the browser and is sent back on later requests
  - `/api/*`, `/auth/*` and `/health/*` forwarded to the API on Cloud Run *(amended by 2026-12-12-cloudflare-free-hosting)*
  - the Worker bundle within the Workers Free 3 MB gzip limit *(amended by 2026-12-12-cloudflare-free-hosting)*

  OpenNext is tried first. Another adapter is tried only if OpenNext fails a check.
- **R5 Spike: Neon.** An EF Core migration bundle, run over the direct connection, applies migrations; this is the same path R37 uses in production. The deployed API, connected over the pooled connection, then serves `/health/ready` reporting the database as ready. A manual `pg_dump` over the direct connection succeeds. The API never applies migrations itself, at startup or otherwise.
- **R6 Spike: R2.** A temporary endpoint `POST /api/v1/_spike/upload-intent` (signed-in only) returns a presigned PUT URL. The browser uploads a test PDF directly to the private bucket. The API confirms the object exists and its size and hash match. An unsigned or public request for the object is refused.
- **R7 Spike: Gemini text.** Using the paid key, a test runs one structured-output call per text alias, `gemini.text.economy` and `gemini.text.reasoning`. Each returns schema-valid JSON along with usage metadata. The chosen model IDs are recorded, and the ledger rate card is checked against current Gemini pricing.
- **R8 Spike: Sign-in.** Google sign-in works on the `workers.dev` URL. After the API instance restarts (forced by deploying a new Cloud Run revision), *(amended by 2026-12-12-cloudflare-free-hosting)* the same browser stays signed in, because the Data Protection key ring is persisted.
- **R9** Spikes build only what they depend on, in final form: R10 (structure), R11 (the first migration), R13, R16 and the public-origin rule of R18 *(amended by 2026-12-12-cloudflare-free-hosting)* (sign-in, the key ring and the redirect URI). Those requirements count as met once they pass their own checks. Every other requirement from R12 onward starts only after all spikes pass. If any spike fails, work stops: the FAIL record is written, and the owner decides the alternative before anything else continues. Once R6 passes, the `_spike` endpoint is removed.

### Skeleton and schema

- **R10** The repo has `src/InterviewCoach.Domain`, `src/InterviewCoach.Application`, `src/InterviewCoach.Infrastructure`, `src/InterviewCoach.Api`, `tests/` and `web/` (Next.js App Router, TypeScript, Tailwind, shadcn/ui, npm). Locally, the web dev server forwards `/api`, `/auth` and `/health` to the local API.
- **R11** The first EF Core migration creates exactly these tables:
  - `app_settings`: singleton; theme, `ai_consent_at`, `ai_consent_version`, `ai_consent_withdrawn_at`, `updated_at`.
  - `developer_profile`: singleton; the R20 fields plus `updated_at`.
  - `data_protection_keys`
  - `ai_usage_ledger`: as in `docs/database/schema.sql`, minus `session_id`, plus `rate_card_version`.
  - `audit_events`

  The migration seeds the two singleton rows, so a first run never finds them missing. No other table from `schema.sql` is created.
- **R12** All web visual values come from `docs/design-tokens.json`. Theme can be Light, Dark or System, is saved in `app_settings`, and is applied without a flash of the wrong theme after sign-in. Before sign-in, System is used.

### Authentication

- **R13** Sign-in uses Google OIDC with state, nonce and PKCE. It succeeds only when the ID token's email exactly matches `AllowedGoogleEmail` after trimming and case-normalizing both, and `email_verified` is true.
- **R14** Any other Google account, or an unverified email, lands on a "This app is private" page with no session cookie set, and an `auth.sign_in_denied` audit event is recorded. A successful sign-in records `auth.sign_in`.
- **R15** The session cookie has these properties:
  - name `__Host-interviewcoach`
  - HttpOnly and Secure
  - SameSite=Lax
  - 7-day sliding expiry and 30-day absolute expiry, from `Authentication` config; if those values are missing, these defaults apply

  An expired or missing cookie makes the API return 401, and the web app sends the user to sign in, then back to the page they were on.
- **R16** The Data Protection key ring is stored in `data_protection_keys`, encrypted with a key from `DataProtection__KeyEncryptionKey`. Cookies stay valid across API instance restarts and redeploys. *(amended by 2026-12-12-cloudflare-free-hosting)*
- **R17** Every state-changing API request (POST, PUT, PATCH, DELETE), including `POST /auth/logout`, requires a valid antiforgery token in the `X-CSRF-TOKEN` header. The web app gets the token from `GET /api/v1/bootstrap`. Requests without a valid token get 400 with a Problem Details response. Authentication is checked before antiforgery, so an expired session always gets 401, never 400. The one exemption is the OIDC callback `/auth/signin-google`, which Google calls cross-site and which is protected by the state, nonce and correlation checks instead.
- **R18** ~~The sign-in endpoints (`GET /auth/login` and the OIDC callback `/auth/signin-google`) and every endpoint that calls Gemini are rate-limited per client IP, with limits from `RateLimiting` config (defaults if missing: 10 requests per minute for sign-in, 20 per minute for Gemini endpoints). `GET /auth/me` and `POST /auth/logout` aren't limited. Over the limit, the response is 429.~~ Rate limiting removed; the public-origin rule below stays in force. *(amended by 2026-12-12-cloudflare-free-hosting)*
  - **Public origin.** The API never derives its external scheme or host from request headers. `App:PublicOrigin` config gives it: `https://<worker>.workers.dev` in production, `http://localhost:3000` in development. The OIDC redirect URI is `<PublicOrigin>/auth/signin-google`, and every redirect the API issues (after sign-in, after sign-out, on OIDC failure) is built from it, so local sign-in lands on the web app, not on the API's port.
  - ~~**Client IP.** When `ForwardedHeaders:TrustCfConnectingIp` is true (production only, where R3 proves the Container is reachable only through the Worker), the client IP is `CF-Connecting-IP`. Otherwise it is the TCP remote address. `X-Forwarded-*` headers are never trusted. When the web app's server side calls the API on behalf of a browser request (Server Components, route handlers), it copies the incoming `CF-Connecting-IP` onto the API request. If the setting is true but the header is missing, the API uses the TCP remote address and logs a warning.~~ Struck with rate limiting. *(amended by 2026-12-12-cloudflare-free-hosting)*
- **R19** `GET /auth/me` returns the signed-in email. `POST /auth/logout` clears the cookie and goes to the sign-in page.

### Developer Profile, Settings, AI Consent

- **R20** `GET/PUT /api/v1/developer-profile` reads and replaces the Developer Profile. All five fields are optional:
  - display name: max 120 characters
  - current role: max 160 characters
  - years of experience: 0–60, one decimal
  - default Career Profile: a Career Profile key, max 80 characters
  - default Target Level: `junior`, `mid`, `senior`, `architect` or `ai_assessed`

  Invalid input returns 400 with field errors. Until piece 2 publishes Career Profiles, the default Career Profile selector is empty and disabled.
- **R21** `GET/PUT /api/v1/settings` reads and updates the theme and returns the AI Consent state. The state is derived from `app_settings`, checked in this order:
  1. `withdrawn`: `ai_consent_withdrawn_at` is set
  2. `never`: `ai_consent_at` is null
  3. `current`: `ai_consent_version` equals the current version
  4. `outdated`: anything else
- **R22** The current notice version comes from `AiConsent:CurrentVersion` in the API's committed `appsettings.json`, so it always ships with the code it belongs to; it is a date string `YYYY-MM-DD`, initially `2026-12-10`. It is the source of truth, and `GET /api/v1/bootstrap` returns it. The web app holds notice texts keyed by that exact string and shows the one matching the bootstrap version. If it has no text for that version, the consent modal and Settings › Privacy & AI say "The privacy notice is being updated. AI features are unavailable until then." and offer no Accept button. The notice names:
  - Google Gemini as the processor and the use of the paid tier
  - the data categories sent: Developer Profile fields, JD and resume content, interview plan and context, answers and transcripts, submitted code
  - that saved history is kept when consent is withdrawn
- **R23** `POST /api/v1/settings/consent` with `{version}` records acceptance: it sets `ai_consent_at` to the current UTC time, sets `ai_consent_version`, and clears `ai_consent_withdrawn_at`. It does this only if `version` equals the current version; otherwise it returns 409, and the web app shows "The privacy notice was updated. Reload to see the new version." `DELETE /api/v1/settings/consent` sets `ai_consent_withdrawn_at` and leaves the other columns unchanged. Both actions record audit events: `consent.accepted` and `consent.withdrawn`, each with the version.
- **R24** The Gemini provider refuses to make any call unless consent state is `current`, and the API returns 403 Problem Details with code `CONSENT_REQUIRED`. When the web app receives that code, it opens a reusable AI Consent modal showing the notice with Accept and Cancel. Accept records consent, then automatically retries the blocked request once. Cancel leaves the action not done.
- **R25** `GET /api/v1/bootstrap` returns:
  - the app version
  - whether the Developer Profile is complete (display name and current role are set)
  - the AI Consent state
  - the current consent notice version (R22)

### App shell and pages

- **R26** The app shell follows `docs/DESIGN_SYSTEM.md` §5: collapsible sidebar, header, and a mobile drawer. Navigation contains only Dashboard and Settings. The header shows the signed-in email and a sign-out action.
- **R27** The Dashboard shows a welcome using the display name, or a neutral greeting without one. It shows a "Complete your Developer Profile" prompt linking to Settings while the profile is incomplete, and the AI Consent state with a link to Settings › Privacy & AI when the state is anything but `current`.
- **R28** Settings has four sections:
  - Appearance: theme
  - Developer Profile: the R20 form
  - Privacy & AI: the notice, consent state, and Accept or Withdraw
  - Account: signed-in email and sign out

  Each form shows loading, saved, validation-error and server-error states.

### Gemini adapter and Usage Ledger

- **R29** `IGenerativeAIProvider`, with a Gemini REST implementation, supports structured-output text calls on the `gemini.text.economy` and `gemini.text.reasoning` aliases. Model IDs and API version come from config. Output is validated against the requested schema; invalid output is retried once with a repair instruction, then fails with a typed error.
- **R30** Transient Gemini failures (429, 5xx, timeout) are retried at most 3 times with exponential backoff. After that, the API returns 503 Problem Details with code `AI_PROVIDER_TEMPORARILY_UNAVAILABLE`. Non-transient errors are not retried.
- **R31** Each provider attempt that returns usage metadata writes exactly one `ai_usage_ledger` row, and that includes R29 repair calls and R30 retries. Each row has:
  - `operation_id` = `<logical operation id>#<attempt number>`; the caller generates the logical ID once per operation, and the attempt number starts at 1
  - the task alias and model ID
  - input, output and thinking tokens
  - the raw usage metadata, without any content
  - the estimated USD cost from the rate card in config (thinking tokens priced at the output rate), plus `rate_card_version`
  - the FX rate from config, and the estimated PHP cost
  - `reservation_status = reconciled`

  Writing a row for an `operation_id` that already exists (a retried ledger write) never creates a second row.
- **R32** If writing the ledger row fails after retries, the AI result is still returned. A structured error log is written containing the operation ID, alias, model and token counts, so the call can be reconciled by hand.
- **R33** No log, error message or audit event contains prompt text, response text, document content, the API key or cookie values.

### Operations

- **R34** `/health/live` reports only that the process is up. Both health endpoints return the app version, which is the Git commit SHA the image was built from. `/health/ready` also checks database connectivity and that the required config is present. Required config is: the connection string, `App:PublicOrigin`, Google client ID and secret, `AllowedGoogleEmail`, `DataProtection__KeyEncryptionKey`, the Gemini API key and model IDs, `AiConsent:CurrentVersion`, the rate card and FX rate. `Authentication` expiry values are optional and fall back to the R15 defaults. *(amended by 2026-12-12-cloudflare-free-hosting)* Readiness fails while Neon is unreachable, while liveness stays healthy.
  - **"Connecting…" state.** The web app treats a network failure, or a 502, 503 or 504 response that isn't Problem Details with a `code`, as "not ready". A response with a `code` (such as R30's `AI_PROVIDER_TEMPORARILY_UNAVAILABLE`) is handled as that error, never as not ready. For page renders and reads (Server Components and browser GETs), not ready shows a "Connecting…" shell instead of an error page. The shell polls `/health/ready` every 2 seconds and reloads the page when it returns 200. After 60 seconds it shows "The service isn't responding" with a Retry button that restarts the 60-second wait. For mutations, not ready shows the form's server-error state (R28) with the user's input kept; the page never reloads.
- **R35** An in-process job deletes `audit_events` rows older than 90 days. It runs at API startup and every 24 hours while the API is running.
- **R36** CI on every pull request:
  - .NET restore, build and tests
  - web lint, typecheck and tests
  - a dependency vulnerability scan
  - a secret scan

  Any failure fails the check.
- **R37** A `Deploy` GitHub Actions workflow runs only through manual `workflow_dispatch` on `main`. It takes an optional `sha` input, defaulting to the head of `main`, and refuses any SHA that isn't an ancestor of `main`. It:
  1. applies EF migrations as a migration bundle over the direct connection
  2. deploys the API to Cloud Run from source (Cloud Build builds the image)
  3. deploys the Worker with the Cloud Run URL as `API_ORIGIN` *(amended by 2026-12-12-cloudflare-free-hosting)*
  4. smoke-tests `/health/ready`, retrying every 10 seconds for up to 5 minutes to absorb the cold start, until it returns 200 with the version equal to the deployed SHA; the run fails if that never happens

  Merges to `main` never deploy. A failed smoke test doesn't roll back automatically. The recovery, documented in `docs/DEPLOYMENT_OPERATIONS.md`, is to dispatch Deploy with `sha` set to the last good commit. For that to work, every migration is backward-compatible with the previous release: expand-only, with no column drops or renames in the same release that stops using them.
- **R38** All secrets come from GitHub Actions secrets (passed to Cloud Run as env vars) and the Worker secret `ORIGIN_SECRET` in production, *(amended by 2026-12-12-cloudflare-free-hosting)* and from .NET User Secrets or an untracked `.env.local` in development. No secret is committed.

### Testing

- **R39** API integration tests run against PostgreSQL in Testcontainers. A test-only authentication handler stands in for Google, is registered only in the Testing environment, and a test asserts it is absent in Production.
- **R40** Gemini adapter tests use a fake HTTP handler to cover success, schema repair, transient retry, non-transient failure, consent refusal and ledger idempotency. One opt-in live smoke test, skipped unless the owner sets an environment flag, calls real Gemini.
- **R41** Web tests use Vitest and React Testing Library for the Settings forms and the consent modal. One Playwright smoke test, using the test auth handler locally, covers sign-in → Dashboard → edit Developer Profile → accept consent → sign out.
- **R42** The sign-in page shows the app name and a "Sign in with Google" button. Any OIDC failure returns to the sign-in page with a generic error message and never a 500: a Google error, a user cancelling at Google, or a failed state, nonce or correlation check. The post-sign-in return URL must be a local path. Any other value is replaced with `/`.

## Decisions

- None of the external services exist yet; R1 is the owner's setup checklist. (user)
- Production runs on a `workers.dev` subdomain; a custom domain comes later. (user)
- The first migration creates foundation tables only; each later piece adds its own tables. (user)
- Ledger rows include an estimated USD/PHP cost from a config rate card and FX rate, written as reconciled until piece 4 adds reservations. (user)
- AI Consent is enforced by a server guard in the Gemini provider plus a just-in-time modal and Settings › Privacy & AI; a new notice version requires consent again. (user)
- Production deploys only through manual `workflow_dispatch` from `main`, because private-repo environment approvals may not be available on the owner's plan. D-046 already says this; `docs/DEPLOYMENT_OPERATIONS.md` §6 is corrected to match. (user)
- The Developer Profile has exactly five optional fields; `technology_profile` and `goals` from `schema.sql` are dropped. (user)
- Navigation shows only built sections; later pieces add their own items. (user)
- Walking skeleton first: spikes are built in the real repo structure and kept, and features start only after every spike passes. (user)
- A failed spike stops the work and the owner decides the alternative (decomposition doc). (user)
- Amended 2026-12-10: R9's ordering is relaxed. Tasks for R12 onward may start before the spikes pass, built and tested locally (Docker, stubs). The spikes still run before any production deploy, and a failed spike still stops work so the owner can decide; work it invalidates is redone. (user)
- Amended 2026-12-10: when `DataProtection__KeyEncryptionKey` is missing or empty, the API still starts and keeps the key ring unencrypted; `/health/ready` reports the key as missing required config (R34), so production shows not-ready until it is set. R16's encryption holds whenever the key is configured. (user)
- OpenNext is tried first for the Next.js adapter, per the stability guidance in `docs/TECHNICAL_ARCHITECTURE.md` §6. (default)
- npm is the web package manager, because it's installed and pnpm isn't. (default)
- The R2 spike uses a temporary endpoint that's removed afterwards, because piece 3 owns the real upload API. (default)
- `app_settings` omits voice preference, default duration and budget limit; the pieces that use them (Phase 2 and piece 4) add them. (default)
- A ledger write failure doesn't fail the AI operation: the spend has already happened, and losing the result would waste it. A structured log keeps it reconcilable. (default)
- A Developer Profile counts as complete when display name and current role are set; the other fields are preferences. (default)
- Audit events in this piece: `auth.sign_in`, `auth.sign_in_denied`, `consent.accepted`, `consent.withdrawn`. (default)
- Consent withdrawal is stored as its own column (`ai_consent_withdrawn_at`) rather than derived from audit events, because those are deleted after 90 days. (default)
- One ledger row per billed attempt, keyed `<logical id>#<attempt>`, so every billed call is recorded, repair and retry calls included. (default)
- Migrations are applied only by the migration bundle over the direct connection, never by the API, because Neon's pooled endpoint doesn't reliably support the session-level migration lock. (default)
- Antiforgery uses a token sent as a header on state-changing requests (the standard SPA pattern); SameSite=Lax alone isn't relied on. (default)
- The API's external origin comes from `App:PublicOrigin` config, not from forwarded headers, because the Worker binding gives the API no reliable way to tell a proxied request, and the local dev proxy's port differs from the web app's. (default)
- Local development uses a Neon `dev` branch and a separate development R2 bucket (D-046), never production resources. (default)
- The API's `AiConsent:CurrentVersion` is the source of truth for the notice version; the web app follows it through bootstrap. (default)
- Rollback is a re-dispatch of the previous commit, so migrations are expand-only across adjacent releases. (default)

## Out of scope

- AI budget reservations, the monthly cap, budget settings and the budget UI (piece 4).
- The pre-deploy check for an active Interview (piece 4). Until then, the owner just doesn't deploy mid-Interview.
- Application-level field encryption (D-026 "where justified"; nothing in this piece warrants it).
- Re-authentication before destructive actions (piece 6, with deletion).
- Career Profiles and the Career Profile list (piece 2). The default Career Profile selector stays disabled until then.
- Gemini Live, voice preferences and Live spikes (Phase 2).
- Nav items and pages for Interviews, History, Job Descriptions, Resume and Progress.
- Weekly backups, R2 lifecycle rules and the restore drill (Phase 4).
- A custom domain, staging, or a hosted development environment.
- Any user-facing AI feature; the adapter is exercised only by tests and the spike.
