# Cloudflare Free hosting: API on Cloud Run

**Tier:** Spec-only · **Status:** reviewed (9/10, round 3/3) · **Branch:** cf-free-hosting (from phase-1-foundation)

Moves production off Cloudflare Workers Paid. The Next.js Worker (and R2) stays on Cloudflare
Workers Free; the ASP.NET Core API moves from a Cloudflare Container to Google Cloud Run. The
Worker proxies `/api/*`, `/auth/*` and `/health/*` to Cloud Run over HTTPS, and a shared-secret
header keeps the public Cloud Run URL from being used directly. Rate limiting is removed. Amends
[Phase 1 · Piece 1 — Foundation](./2026-12-10-phase-1-foundation-design.md) (R18's rate-limit and
client-IP parts struck, its public-origin rule kept; hosting in R1, R3, R4, R8, R16, R37, R38 changed;
see R12) and decision D-004.

The app has a single user (the owner), who signs in with Google and must match
`AllowedGoogleEmail`.

## Requirements

### Origin lock

- **R1** Every request reaching the API passes an origin-lock check before authentication and
  before any endpoint runs. The check compares the `X-Origin-Auth` request header with the
  configured `Origin:SharedSecret` using a constant-time comparison
  (`CryptographicOperations.FixedTimeEquals` over UTF-8 bytes). A missing or wrong header gets
  `403` with an empty body, and no endpoint, auth handler or database call runs.
- **R2** When `Origin:SharedSecret` is empty or missing: in the `Production` environment every
  request gets `403` (fail closed); in any other environment (`Development`, `Testing`) the check
  is skipped. Every path is covered, `/health/*` included; there are no exemptions.

### Rate limiting removed

- **R3** The API has no rate limiting: `RateLimitingSetup`, `ClientIpResolver`, the
  `AddAppRateLimiting`/`UseRateLimiter` calls, and the `RateLimiting` and `ForwardedHeaders`
  sections of `appsettings.json` are deleted, along with `RateLimitTests`,
  `ClientIpResolverTests` and the `RateLimiting:*` entries in `ApiFactory` and
  `RequiredConfigTests`. No endpoint returns `429`. Nothing in `src/`, `tests/` or `web/src`
  references `CF-Connecting-IP`, `RateLimiting` or `TrustCfConnectingIp` afterwards.

### Worker

- **R4** `web/worker.ts` routes `/api/*`, `/auth/*` and `/health/*` to the API by building a new
  request to `env.API_ORIGIN` + the incoming path and query, with the incoming method, headers and
  body, plus `X-Origin-Auth: env.ORIGIN_SECRET`, and `redirect: "manual"` so redirects (the OIDC
  sign-in flow) reach the browser unchanged. Status, headers (including every `Set-Cookie`) and
  body of the API response are returned to the browser unchanged. Every other path goes to the
  OpenNext worker as today.
- **R5** `serverApiFetch` (`web/src/lib/api/server-fetch.ts`) calls `env.API_ORIGIN` + path with
  `X-Origin-Auth: env.ORIGIN_SECRET` and the incoming `cookie` header when it runs in the
  Cloudflare context (`env.API_ORIGIN` set). Without a Cloudflare context it calls
  `http://localhost:5080` with the cookie and no origin header, as today. It no longer forwards
  `cf-connecting-ip`.
- **R6** `ApiContainer`, the `@cloudflare/containers` dependency, and the `containers`,
  `durable_objects` and `migrations` blocks of `web/wrangler.jsonc` are removed (the Worker was
  never deployed, so no Durable Object deletion migration is needed). `wrangler.jsonc` `vars`
  keep only `APP_VERSION: "dev"` and `API_ORIGIN: ""`; every API setting moves out (R7).
  `ORIGIN_SECRET` is a Worker secret.
- **R6a** When `API_ORIGIN` is empty (local `cf:preview`), both `worker.ts` and `serverApiFetch`
  call `http://localhost:5080` without the origin header, the same as `next dev`. Production
  always gets a non-empty `API_ORIGIN` from Deploy (R8 step 3).

### Cloud Run and deploy

- **R7** Non-secret API settings live in the committed `deploy/cloudrun.env.json`: the values
  currently in `wrangler.jsonc` `vars` that the API reads (`App__PublicOrigin`,
  `Gemini__ApiVersion`, `AiConsent__CurrentVersion`, `Authentication__*`, `Gemini__EconomyModelId`,
  `Gemini__ReasoningModelId`, `Gemini__RateCard__Version`, `AiBudget__FxPhpPerUsd`, and the
  `Gemini__RateCard__Models__*` entries when the owner adds them). It holds no secret.
- **R8** The Deploy workflow keeps its existing order and checks (main only, SHA ancestry,
  migrations by EF bundle over `NEON_DIRECT_CONNECTION`), then:
  1. authenticates to Google Cloud with the service-account JSON key in the `GCP_SA_KEY` secret
     (`google-github-actions/auth@v2`), installs the CLI with
     `google-github-actions/setup-gcloud@v2`, and uses project `vars.GCP_PROJECT_ID`;
  2. writes a runtime env file in `$RUNNER_TEMP` by merging `deploy/cloudrun.env.json` with
     `App__Version=$SHA` and the API secrets from GitHub Actions secrets (`jq --arg`, so values
     with `;` `,` `=` survive), and runs
     `gcloud run deploy interviewcoach-api --source . --region asia-southeast1
     --env-vars-file <file> --allow-unauthenticated --min-instances 0 --max-instances 1
     --cpu 1 --memory 1Gi --port 8080`; the runtime file is never uploaded as an artifact;
  3. reads the service URL (`gcloud run services describe … --format 'value(status.url)'`) and
     deploys the Worker with `--var APP_VERSION:$SHA --var API_ORIGIN:<url>`;
  4. runs the existing `/health/ready` smoke test against `vars.WORKER_HOST`, unchanged.
  The API secrets passed in step 2 are `ConnectionStrings__Postgres`, `Google__ClientId`,
  `Google__ClientSecret`, `AllowedGoogleEmail`, `DataProtection__KeyEncryptionKey`,
  `Gemini__ApiKey`, `R2__AccountId`, `R2__AccessKeyId`, `R2__SecretAccessKey`, `R2__Bucket` and
  `Origin__SharedSecret`. Rollback by `sha` input works as before, for SHAs at or after this
  change's merge commit: older SHAs carry the Containers config and cannot deploy on Workers Free.
  Nothing was deployed before this change, so no reachable release is lost.
- **R9** No secret value appears in the repository, workflow file or logs: secrets reach the
  workflow only through `${{ secrets.* }}` env, and the runtime env file is written with
  `umask 077` and deleted at the end of the step.

### Docs

- **R10** `docs/setup/foundation-setup.md` replaces "Cloudflare Workers Paid plan" with the
  Workers Free plan plus a Google Cloud section, in this order:
  1. create the project and enable Cloud Run, Cloud Build, Artifact Registry and Compute Engine
     (Compute Engine creates the default compute service account steps 3–4 use);
  2. create the Docker repository `cloud-run-source-deploy` in `asia-southeast1` before any
     deploy (the name `--source` deploys use, so they push to it instead of trying to create
     it), with a cleanup policy keeping the 3 newest versions;
  3. grant the default compute service account `roles/run.builder` (Cloud Build runs as it);
  4. create the deploy service account with `roles/run.admin`,
     `roles/cloudbuild.builds.editor`, `roles/artifactregistry.writer`, `roles/storage.admin`,
     `roles/serviceusage.serviceUsageConsumer`, and `roles/iam.serviceAccountUser` on the default compute service account; download its
     key into the `GCP_SA_KEY` secret;
  5. a US$1 billing budget alert on the billing account.
  The Gemini item (§6) adds setting a spend cap on the Gemini key's Google Cloud project. The
  origin secret item says: generate it once with `openssl rand -base64 32`; put the same value
  in the Worker secret `ORIGIN_SECRET` and the GitHub secret `Origin__SharedSecret`; a mismatch
  makes every API call `403`; to rotate, update the GitHub secret first, then run Deploy, and
  run `wrangler secret put ORIGIN_SECRET` only once the Deploy log shows the new Cloud Run
  revision live (any time after that); API calls get `403` from then until the
  Worker secret is updated, a window of seconds rather than the length of the build. Its Worker-secrets section shrinks
  to `ORIGIN_SECRET`, and its GitHub-secrets section lists the R8 secrets plus `GCP_SA_KEY` and
  `vars.GCP_PROJECT_ID`. The `RateLimiting__*` and `ForwardedHeaders__TrustCfConnectingIp`
  items go.
- **R11** `docs/DEPLOYMENT_OPERATIONS.md` §2 (route map: API on Cloud Run behind the Worker),
  §3 (hosting: Workers Free + Cloud Run, origin lock, 3 MB gzip / 10 ms CPU free limits, pointer to
  the setup checklist for one-time steps), §6 (Deploy usage reads the new secrets and vars) and
  §10 (Cloud Run free allowance and the GCP budget alert) describe the new setup.
  `docs/DECISION_LOG.md` gets D-050 (supersedes D-004's hosting line; records the removal of rate
  limiting and why; the public-origin rule stays), and its qualification §3 ("Cloudflare Container hosting requires a .NET
  proof of concept") is restated for Cloud Run. `docs/PRODUCT_SPEC.md` §217,
  `docs/API_SPEC.md` (sign-in rate limit / `429`), `docs/SECURITY_PRIVACY.md`,
  `docs/ROADMAP.md`, the security-tests line of `docs/IMPLEMENTATION_CHECKLIST.md`, and the
  hosting descriptions in `docs/TECHNICAL_ARCHITECTURE.md`, `docs/diagrams/deployment.mmd`,
  `docs/COST_MODEL.md` and `docs/README.md` drop rate limiting and Cloudflare Containers / Workers
  Paid in favour of Workers Free + Cloud Run.
- **R12** The foundation spec (`2026-12-10-phase-1-foundation-design.md`) is amended in place,
  each change marked `(amended by 2026-12-12-cloudflare-free-hosting)`: in R18 the rate-limit
  sentence and the **Client IP** sub-bullet are struck, and the **Public origin** sub-bullet
  stays in force (behind the proxy the API sees the `*.run.app` host, so every redirect must keep
  coming from `App:PublicOrigin`); R9's reference becomes "the public-origin rule of R18"; R34
  stops naming `RateLimiting` as optional config; R1, R3, R4, R8, R16, R37 and R38 say Workers Free, Cloud
  Run, Worker proxy and GitHub-secrets instead of Workers Paid, Container and Cloudflare secrets.
  The new R3 spike pass criteria are: the API image (same `Dockerfile`) runs on Cloud Run in
  `asia-southeast1`; `/health/live` and `/health/ready` answer through the Worker on
  `workers.dev` with the deployed SHA; a direct call to the `*.run.app` URL without the header
  gets `403`; the record includes idle memory and cold-start time to ready. The spike records
  `docs/spikes/01-container.md` (renamed in its title to "API hosting"), `02-nextjs-adapter.md`
  ("forwarded to the API" instead of "to the Container", plus "Worker bundle within the 3 MB
  gzip Free limit") and `06-sign-in.md` ("after the API instance restarts", forced by deploying a
  new revision) are updated to match. All stay `PENDING`.

## Decisions

- API on Google Cloud Run, `asia-southeast1`, scale to zero, max 1 instance, 1 vCPU / 1 GiB.
  Closest free container host to Neon Singapore with fast cold starts. (user)
- Origin lock by shared-secret header, not Cloud Run IAM. Smallest mechanism that keeps the public
  URL from being used directly. (user)
- Rate limiting removed entirely, not re-plumbed. Single user, Google sign-in plus email
  allowlist, and the origin lock blocks direct calls. (user)
- Secrets as GitHub Actions secrets passed to Cloud Run env vars, not Secret Manager. One place
  for secrets; values readable in the Cloud Run revision config to project owners (the owner
  only) is accepted. (user)
- Deploy authenticates with a service-account JSON key, not Workload Identity Federation. Fewer
  setup steps; a leaked key allows deploys to the project, accepted, rotate on suspicion. (user)
- `gcloud run deploy --source .` (Cloud Build builds the root `Dockerfile`), not a self-managed
  docker build/push. (user)
- `worker.ts` and `serverApiFetch` each build their own API request; no shared helper. Each is
  covered by its own test of URL and origin header. (user)
- No separate setup runbook. (user)
- The one-time setup commands go in the existing `docs/setup/foundation-setup.md`, which already
  holds every other one-time step; DEPLOYMENT_OPERATIONS §3 describes the hosting and points there,
  so the steps are not written twice. (default)
- The Worker was never deployed: drop the container blocks without a DO deletion migration. (user)
- Fail closed in `Production` when the origin secret is missing; skip the check elsewhere so
  local dev and the integration tests (`Testing` environment) keep working. (default)
- `redirect: "manual"` on the Worker's proxy fetch, so the API's `302`s reach the browser. (default)
- `API_ORIGIN` read from `gcloud run services describe` at deploy time, not a repo variable, so
  there is no manual copy step. (default)
- Non-secret API config as JSON (`deploy/cloudrun.env.json`): JSON is valid YAML for
  `--env-vars-file`, and `jq` merges it with secrets without a YAML tool. (default)
- Setup pre-creates `cloud-run-source-deploy` instead of giving the deploy account repo-create
  rights, so the cleanup policy exists from the first image and the deploy role stays narrow.
  (default)
- An empty `API_ORIGIN` means local API, so `cf:preview` works without a Cloud Run service.
  (default)
- `--env-vars-file` replaces the whole env set on each deploy, so a removed setting does not
  linger on the service. (default)

## Out of scope

- Cloud Run IAM / ID-token auth, Secret Manager, Workload Identity Federation.
- A custom domain for Cloud Run; the `*.run.app` URL is only ever called by the Worker.
- Keeping the Cloudflare Container path as a switchable option.
- R2 changes (bucket, CORS, tokens stay as they are).
- Running migrations at API startup; the EF bundle step stays.
- Measuring the Workers Free 10 ms CPU limit before launch; watched after the first deploy, with
  Workers Paid as the fallback.
- An AI budget hard stop: it does not exist yet (later piece). See Risks.
- The keep-warm heartbeat during interviews (later piece); it will go through the Worker like any
  other `/api` call.

## Risks

- **No Gemini cost cap until the AI budget piece ships.** The per-minute Gemini limit was the only
  runtime cap, and the Usage Ledger records but does not block. Until the budget hard stop lands,
  set a spend cap on the Gemini API key's Google Cloud project.
- **Workers Free CPU.** Server-rendered pages may exceed 10 ms CPU and fail intermittently. The
  bundle fits (1.24 MB gzip of 3 MB, measured 2026-12-12).
- **Cloud Run free allowance** in `asia-southeast1` must be confirmed at setup; the US$1 budget
  alert catches a surprise.
- **Deploy key** in GitHub can deploy to the project if leaked; rotate on suspicion.

## Implementation notes

Order: API first (R1–R3), then Worker (R4–R6), then deploy and config (R7–R9), then docs
(R10–R11). Each step leaves the suites green.

| R | Files | Test |
|---|---|---|
| R1, R2 | New `src/InterviewCoach.Api/Security/OriginLock.cs` (middleware via `app.Use`, registered first in `Program.cs`) | Integration `tests/InterviewCoach.IntegrationTests/Security/OriginLockTests.cs` with `factory.WithConfig(("Origin:SharedSecret", "s"))`: no header → 403, wrong header → 403, right header → `/health/live` 200; unit test of the decision function for `Production` + empty secret → reject, `Testing` + empty → allow. |
| R3 | Delete `Security/RateLimitingSetup.cs`, `Networking/ClientIpResolver.cs`, their tests; edit `Program.cs`, `appsettings.json`, `ApiFactory.cs`, `RequiredConfigTests.cs` | Full `dotnet test` green; `grep -rn "RateLimiting\|TrustCfConnectingIp\|CF-Connecting-IP" src tests web/src` returns nothing. |
| R4 | `web/worker.ts` | New `web/src/worker.test.ts` (inside the Vitest include) importing the default export with `.open-next/worker.js` mocked: `/api/v1/x?y=1` → fetch called with `https://api.example/api/v1/x?y=1`, `X-Origin-Auth` set, `redirect: "manual"`, method/body kept; a `302` with two `Set-Cookie` headers comes back unchanged; `/` goes to the OpenNext mock. If importing `worker.ts` from `src/` is awkward, export the proxy function from `worker.ts` and test that. |
| R5 | `web/src/lib/api/server-fetch.ts`, `server-fetch.test.ts` | Existing dev test updated (no `cf-connecting-ip`); new test with `getCloudflareContext` returning `{ API_ORIGIN, ORIGIN_SECRET }` asserts the URL and `X-Origin-Auth`. |
| R6 | `web/wrangler.jsonc`, `web/package.json`, `package-lock.json` | `npm run cf:build` and `npx wrangler deploy --dry-run` succeed. |
| R7–R9 | New `deploy/cloudrun.env.json`; `.github/workflows/deploy.yml` | `actionlint` if available; review the workflow against R8/R9 line by line; the env-merge `jq` command run locally on sample values containing `;,=` produces valid JSON. Live deploy is the owner's first run. |
| R6a | `web/worker.ts`, `server-fetch.ts` | In the R4 and R5 tests: `API_ORIGIN: ""` → `http://localhost:5080`, no `X-Origin-Auth`. |
| R10–R12 | `docs/setup/foundation-setup.md`, `docs/DEPLOYMENT_OPERATIONS.md`, `docs/DECISION_LOG.md`, the foundation spec, `docs/spikes/01-container.md`, `02-nextjs-adapter.md`, `06-sign-in.md`, and the R11 doc list | Read-through; `grep -rniE "workers paid\|rate.?limit\|container" docs` only hits struck, amended or historical text (the foundation plan is a historical record and is not edited). |
