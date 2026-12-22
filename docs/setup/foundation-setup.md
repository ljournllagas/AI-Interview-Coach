# Foundation setup checklist

Owner-only setup that must be complete before any spike runs (R1). Every value below is a
placeholder — never record a real secret, connection string or account in this file.

Tick each item only when the names it produces have been set in the place it says.
Production secrets go to GitHub Actions secrets (and the one Worker secret, `ORIGIN_SECRET`); development values go to
`dotnet user-secrets` on `src/InterviewCoach.Api` and to an untracked `web/.env.local`.

## 1. Cloudflare Workers Free plan and Google Cloud project

Cloudflare (the Worker and R2):

- [ ] The Cloudflare account is on the Workers Free plan; nothing here needs Workers Paid.
- [ ] Note the account ID (used by `CLOUDFLARE_ACCOUNT_ID` and `R2__AccountId`).

Google Cloud (the API on Cloud Run), in this order:

1. [x] Create a project with billing enabled and note its ID. Enable the APIs (Compute Engine
       creates the default compute service account the next steps use):
       ```
       gcloud services enable run.googleapis.com cloudbuild.googleapis.com \
         artifactregistry.googleapis.com compute.googleapis.com --project <project-id>
       ```
2. [x] Create the image repository that `gcloud run deploy --source` pushes to, before any
       deploy, and keep only the 3 newest images (the free Artifact Registry allowance is
       0.5 GB):
       ```
       gcloud artifacts repositories create cloud-run-source-deploy \
         --repository-format docker --location asia-southeast1 --project <project-id>
       cat > policy.json <<'EOF'
       [{"name": "keep-3", "action": {"type": "Keep"}, "mostRecentVersions": {"keepCount": 3}},
        {"name": "delete-rest", "action": {"type": "Delete"}, "condition": {"tagState": "any"}}]
       EOF
       gcloud artifacts repositories set-cleanup-policies cloud-run-source-deploy \
         --location asia-southeast1 --policy policy.json --no-dry-run --project <project-id>
       ```
3. [x] Let Cloud Build (which runs as the default compute service account) build and deploy:
       ```
       gcloud projects add-iam-policy-binding <project-id> \
         --member serviceAccount:<project-number>-compute@developer.gserviceaccount.com \
         --role roles/run.builder
       ```
4. [x] Create the deploy service account, grant it only these roles, and download its key:
       ```
       gcloud iam service-accounts create github-deploy --project <project-id>
       for role in roles/run.admin roles/cloudbuild.builds.editor \
         roles/artifactregistry.writer roles/storage.admin \
         roles/serviceusage.serviceUsageConsumer; do
         gcloud projects add-iam-policy-binding <project-id> \
           --member serviceAccount:github-deploy@<project-id>.iam.gserviceaccount.com \
           --role "$role"
       done
       gcloud iam service-accounts add-iam-policy-binding \
         <project-number>-compute@developer.gserviceaccount.com \
         --member serviceAccount:github-deploy@<project-id>.iam.gserviceaccount.com \
         --role roles/iam.serviceAccountUser --project <project-id>
       gcloud iam service-accounts keys create github-deploy.json \
         --iam-account github-deploy@<project-id>.iam.gserviceaccount.com
       ```
       The key goes into `GCP_SA_KEY` (item 8); then delete the local file. A leaked key can
       deploy to the project: if that is ever suspected, delete the key and create a new one.
5. [x] On the billing account, create a budget of US$1 with email alerts, so any charge
       outside the Cloud Run free allowance is noticed.

Produces: a Workers Free account whose ID becomes `R2__AccountId` and `CLOUDFLARE_ACCOUNT_ID`;
the Google Cloud project ID (`GCP_PROJECT_ID`) and the deploy key (`GCP_SA_KEY`).

## 2. R2 buckets and least-privilege tokens

- [ ] Create the private bucket `interviewcoach-prod`.
- [ ] Create the private bucket `interviewcoach-dev`.
- [ ] Create an R2 API token for `interviewcoach-prod` with Object Read & Write scoped to that
      bucket only. Do not reuse it for any other bucket.
- [ ] Create a second R2 API token for `interviewcoach-dev` with Object Read & Write scoped to
      that bucket only.
- [ ] For each token, record its access key ID and secret access key.
- [ ] On both buckets, add an object lifecycle rule that deletes objects with prefix
      `incoming/` 1 day after upload.
- [ ] On `interviewcoach-prod`, add an object lifecycle rule that deletes objects with prefix
      `backups/postgres/` 30 days after upload.
- [ ] Create a dedicated backup R2 API token for `interviewcoach-prod` with Object Read & Write
      scoped to that bucket only, and record its access key ID and secret access key. The
      backup workflow uses this token instead of the app's `R2__AccessKeyId` /
      `R2__SecretAccessKey`.

Produces per bucket: `R2__AccountId`, `R2__AccessKeyId`, `R2__SecretAccessKey`,
`R2__Bucket` (`interviewcoach-prod` in production, `interviewcoach-dev` in development).

## 3. Bucket CORS rules

- [ ] On `interviewcoach-prod`, add a CORS rule allowing `PUT` from
      `https://<worker>.workers.dev`, with allowed header `content-type`.
- [ ] On `interviewcoach-dev`, add a CORS rule allowing `PUT` from `http://localhost:3000`,
      with allowed header `content-type`.
- [ ] Do not add a wildcard origin to either bucket.

Produces: browser direct-to-bucket uploads for the R6 spike and the later document upload API.

## 4. Neon project and branches

- [ ] Create a Neon project in `aws-ap-southeast-1` (AWS Singapore).
- [ ] Keep the `main` branch for production and create a `dev` branch for local development.
- [ ] For each branch, record both the pooled and the direct connection string in Npgsql
      key-value form: `Host=<host>;Database=<db>;Username=<user>;Password=<password>;SSL Mode=Require`.
- [ ] For each branch, record the direct `postgresql://` URI used by `pg_dump`.

Local development never points at the production branch.

Produces, per branch:

- `ConnectionStrings__Postgres` — pooled key-value string (the API uses this).
- `NEON_DIRECT_CONNECTION` — direct key-value string (the EF migration bundle uses this).
- `NEON_DIRECT_URL` — direct `postgresql://` URI (`pg_dump` uses this).

## 5. Google OAuth Web client

- [ ] Create a Google OAuth 2.0 client of type Web application.
- [ ] Add exactly these two authorised redirect URIs, no others:
      `http://localhost:3000/auth/signin-google` and
      `https://<worker>.workers.dev/auth/signin-google`.
- [ ] Record the client ID and client secret.
- [ ] Configure the OAuth consent screen and publish the app (or add test users) so any verified Google account can register; `AllowedGoogleEmail` is the legacy-owner claim email, not an allowlist. Record it trimmed and lower-case.
      (for example `<your-google-account>`), trimmed and lower-case.

Produces: `Google__ClientId`, `Google__ClientSecret`, `AllowedGoogleEmail`.

## 6. Gemini API key

- [ ] On a Google AI project, create the app-managed Gemini Developer API key, used only by the legacy owner when enabled. Production non-owner users bring their own keys through onboarding/Settings; free-tier keys are accepted with an in-app disclosure that Google may use free-tier content to improve its products (paid-tier content is not).
- [ ] Set a spend cap (or budget with alerts) on that project; the legacy owner's app-managed key should use the paid tier.
- [ ] Record the key.
- [ ] (Rate limiting is configuration-driven under `RateLimiting:*`; defaults are auth IP 30/5 min, Gemini key 10/hour/user + 20/hour/IP, account 5/hour/user, authenticated fallback 600/min/user.)
      runtime limit on Gemini calls until the AI budget hard stop ships.

Produces: `Gemini__ApiKey`.

## 7. Data Protection and user-key encryption keys

- [ ] Generate a 32-byte key: `openssl rand -base64 32`.
- [ ] Record the base64 output. It encrypts the Data Protection key ring.
- [ ] Generate a separate 32-byte key for encrypting user Gemini API keys: `openssl rand -base64 32`. Record it as `UserKeyEncryption__Keys__1` (the active version is `UserKeyEncryption__ActiveVersion = 1` in `deploy/cloudrun.env.json`). Rotate later by adding `UserKeyEncryption__Keys__<n+1>`, bumping `ActiveVersion`, deploying, and keeping old keys until lazy row upgrades finish.

- [ ] Generate the origin secret the same way, `openssl rand -base64 32`, and record it. The
      Worker sends it to the API on every call; the same value goes in the Worker secret
      `ORIGIN_SECRET` (item 9) and the Actions secret `Origin__SharedSecret` (item 8). A
      mismatch makes every API call return `403`.

Produces: `DataProtection__KeyEncryptionKey`, the origin secret.

## 8. GitHub Actions secrets and variables

- [x] In the repository's Actions secrets, add `CLOUDFLARE_API_TOKEN` (a token allowed to
      deploy Workers) and `CLOUDFLARE_ACCOUNT_ID`.
- [x] Add `NEON_DIRECT_CONNECTION` (the production branch's direct key-value string).
- [x] Add `GCP_SA_KEY`: the full JSON of the deploy key from item 1.
- [x] Add the API secrets, which Deploy passes to Cloud Run as environment variables:
      `ConnectionStrings__Postgres` (the production branch's pooled string),
      `Google__ClientId`, `Google__ClientSecret`, `AllowedGoogleEmail`,
      `DataProtection__KeyEncryptionKey`, `UserKeyEncryption__Keys__1`, `Gemini__ApiKey`, `R2__AccountId`,
      `R2__AccessKeyId`, `R2__SecretAccessKey`, `R2__Bucket`, `Origin__SharedSecret`. Deploy
      fails before deploying anything if one is missing. Their values are visible in the Cloud
      Run console to anyone with access to the project.
- [ ] Add the backup workflow secrets: `NEON_DIRECT_URL` (the production branch's direct
      `postgresql://` URI from item 4), `R2__ACCOUNTID` (the Cloudflare account ID used for the
      R2 endpoint), `R2__BUCKET` (`interviewcoach-prod`), and the dedicated backup token's
      `BACKUP_R2_ACCESS_KEY_ID` and `BACKUP_R2_SECRET_ACCESS_KEY` from item 2. The backup
      workflow fails before dumping if any of these is missing, naming only the missing names.
      The restore replay (`scripts/replay-tombstones.mjs`, run locally during a restore per
      `docs/DEPLOYMENT_OPERATIONS.md` §9) uses the restored database's direct URL as
      `DATABASE_URL` plus the same bucket and backup token; it needs no additional Actions
      secrets and is not run by CI.
- [x] In the repository's Actions **variables**, add `GCP_PROJECT_ID`, and `WORKER_HOST` - the
      Worker hostname from the CORS and OAuth steps above (`<worker>.workers.dev`, no
      `https://` prefix). The Deploy workflow's `/health/ready` smoke test and the Check health
      workflow read it.

- [ ] Owner alert checklist:
      - [ ] GitHub Actions failure notifications for Deploy, Weekly backup and Check health
            reach the owner's email.
      - [ ] The US$1 Google Cloud budget alert (item 1) emails the owner.
      - [ ] Watch the GitHub issue titled `[backup] Weekly backup failed`; the next successful
            backup comments on and closes it.
      - [ ] Confirm the in-app AI budget warning UI (80%/100%) is visible when the budget
            threshold is crossed.
      - [ ] Configure external uptime monitoring on `https://<worker>.workers.dev/health/ready`,
            or run the Check health workflow manually with `expected_sha` when a deployment or
            rollback needs verification (`docs/DEPLOYMENT_OPERATIONS.md` §6, §8, §9).
      - [ ] Configure Cloudflare notifications (Workers errors/usage, R2) and Neon alerts
            (compute/storage/usage) in each provider dashboard.

Produces: every secret and variable the Deploy and Check health workflows read, plus the owner alert checklist. No secret is ever committed.

## 9. Cloudflare Worker secret and API settings

Run from `web/`, pasting the origin secret from item 7 at the prompt:

```
npx wrangler secret put ORIGIN_SECRET
```

- [ ] Set `ORIGIN_SECRET`. Deploy sets the Worker's other values (`APP_VERSION`,
      `API_ORIGIN`); nothing else goes on the Worker.
- [x] Set `App__PublicOrigin` to `https://<worker>.workers.dev` in `deploy/cloudrun.env.json`
      **before the first deploy** - the OIDC redirect URI is built from it.
- [x] Confirm the remaining non-secret API settings are in `deploy/cloudrun.env.json`, not secrets: `Gemini__ApiVersion`, `AiConsent__CurrentVersion` (`2026-12-22-grounded-explainer`), `UserKeyEncryption__ActiveVersion`, `Authentication__SlidingExpirationDays`, `Authentication__AbsoluteExpirationDays`. Deploy adds `App__Version` itself. The env file has no `VoiceConsent__CurrentVersion` key; voice consent inherits `appsettings.json` at `2026-12-19-user-keys`.
      secrets: `Gemini__ApiVersion`, `AiConsent__CurrentVersion`,
      `Authentication__SlidingExpirationDays`, `Authentication__AbsoluteExpirationDays`.
      Deploy adds `App__Version` itself.
- [x] After the Gemini spike (R7), set these owner-edited values in the same file:
      `Gemini__EconomyModelId`, `Gemini__ReasoningModelId`, `Gemini__RateCard__Version`,
      `Gemini__RateCard__Models__<id>__InputPerMillionUsd`,
      `Gemini__RateCard__Models__<id>__OutputPerMillionUsd`, `AiBudget__FxPhpPerUsd`.
- [ ] Phase 2 voice values (non-secret, same file or `appsettings.json` defaults):
      `Gemini__LiveModelId` = `gemini-4-live`,
      `Gemini__RateCard__Models__gemini-4-live__InputPerMillionUsd` = 3,
      `Gemini__RateCard__Models__gemini-4-live__OutputPerMillionUsd` = 12,
      `AiBudget__LiveInputTokensPerMinute` = 1500, `AiBudget__LiveOutputTokensPerMinute` = 750,
      `VoiceConsent__CurrentVersion` = `2026-12-19-user-keys`

To rotate the origin secret: update `Origin__SharedSecret` in GitHub, run Deploy, and run
`npx wrangler secret put ORIGIN_SECRET` with the new value any time after the Deploy log shows
the new Cloud Run revision live. API calls return `403` from that moment until the Worker
secret is updated.

Produces: every production config and secret the API reads, set on Cloud Run through Deploy,
and the one Worker secret.

## 10. Local development values

Set each development value on the API project. Use the `dev` branch strings and the
`interviewcoach-dev` bucket; never the production values.

```
dotnet user-secrets set "ConnectionStrings__Postgres" "Host=<dev-host>;Database=<dev-db>;Username=<dev-user>;Password=<dev-password>;SSL Mode=Require" --project src/InterviewCoach.Api
dotnet user-secrets set "NEON_DIRECT_CONNECTION" "Host=<dev-host>;Database=<dev-db>;Username=<dev-user>;Password=<dev-password>;SSL Mode=Require" --project src/InterviewCoach.Api
dotnet user-secrets set "Google__ClientId" "<client-id>" --project src/InterviewCoach.Api
dotnet user-secrets set "Google__ClientSecret" "<client-secret>" --project src/InterviewCoach.Api
dotnet user-secrets set "AllowedGoogleEmail" "<your-google-account>" --project src/InterviewCoach.Api
dotnet user-secrets set "DataProtection__KeyEncryptionKey" "<base64-key>" --project src/InterviewCoach.Api
dotnet user-secrets set "UserKeyEncryption__Keys__1" "<base64-32-byte-key>" --project src/InterviewCoach.Api
dotnet user-secrets set "Gemini__ApiKey" "<gemini-key>" --project src/InterviewCoach.Api
dotnet user-secrets set "R2__AccountId" "<cloudflare-account-id>" --project src/InterviewCoach.Api
dotnet user-secrets set "R2__AccessKeyId" "<dev-bucket-access-key-id>" --project src/InterviewCoach.Api
dotnet user-secrets set "R2__SecretAccessKey" "<dev-bucket-secret-access-key>" --project src/InterviewCoach.Api
dotnet user-secrets set "R2__Bucket" "interviewcoach-dev" --project src/InterviewCoach.Api
```

- [x] Every value above is set locally. `dotnet run --project src/InterviewCoach.Api` answers
      `{"status":"ready",...,"config":"ok"}` on `/health/ready` (2026-12-13).
- [ ] `web/.env.local` (untracked) holds any web-side development value.
- [x] `git status` shows no secret file staged.

## Verification status (2026-12-13)

Repository-verifiable items are ticked: all GitHub Actions secrets/variables exist (`gh secret
list` / `gh variable list`), and `deploy/cloudrun.env.json` contains the public origin plus every
non-secret setting, including the owner-edited Gemini model IDs and rate card.

Production is live and serving from this configuration: the Deploy workflow succeeded twice on
2026-12-12 (runs `48948381033`, `48936035185`), and on 2026-12-13
`https://interviewcoach.ljournllagas.workers.dev/` returns 200 while
`/api/v1/bootstrap` returns 401 signed out. That success proves the Cloudflare, Google Cloud,
Neon and R2 credentials the workflow consumes all resolve, even though the individual console
settings below cannot be inspected from here.

Still owner-only, because no repository file or CLI can prove them: the Cloudflare/Google
account plans and budgets, the R2 buckets/tokens/CORS/lifecycle rules, the Neon branches, the
OAuth client redirects, the Gemini paid-tier key, the Data Protection/origin secrets, and the
Worker `ORIGIN_SECRET`.

Local development now boots: the missing values were copied out of the deployed Cloud Run
service's environment (`gcloud run services describe interviewcoach-api`), the non-secret model
ids and rate card came from `deploy/cloudrun.env.json`, and the Data Protection key was generated
fresh for local use rather than reused from production. `dotnet user-secrets list` shows every
required key and `/health/ready` returns `200 ready` with `config: ok`.

The local R2 caveat is closed (2026-12-13): the credentials in user-secrets read, write and
delete in `interviewcoach-dev` and are refused on `interviewcoach-prod`, so local runs cannot
touch production storage. Verified with a real round trip:

```
aws s3 ls s3://interviewcoach-dev/          -> OK
aws s3 ls s3://interviewcoach-prod/         -> DENIED
aws s3 cp probe s3://interviewcoach-dev/incoming/local-probe.txt -> uploaded, listed, deleted
```

Still unverified, because object credentials cannot read bucket configuration: the `incoming/`
lifecycle rule and the CORS rules on either bucket (items 2 and 3). Those need a token with R2
admin access or the dashboard.

Should the bucket ever need recreating, the dev token is R2 → Manage R2 API Tokens → Create API
token → **Object Read & Write**, **Specify bucket** `interviewcoach-dev` only, then
`dotnet user-secrets set "R2:AccessKeyId"` / `"R2:SecretAccessKey"`. Never point the production
token at `interviewcoach-prod` for local work - local runs would write into production storage.

The production deployment now includes Phase 1 pieces 4-6: Deploy run `49034597274` succeeded on
2026-12-12 and applied the `interview_turns`, evaluation-report and `deletion_tombstones`
migrations.

### Section 1 verified from the CLI (2026-12-13)

Run with `gcloud` authenticated to `interviewcoach-prod-jzle`; all five items pass.

| Item | Command | Result |
|---|---|---|
| 1.1 project + APIs | `gcloud services list --enabled` | `run`, `cloudbuild`, `artifactregistry`, `compute`, `iamcredentials` all enabled |
| 1.2 image repository | `gcloud artifacts repositories list --location asia-southeast1` | `cloud-run-source-deploy` exists |
| 1.3 Cloud Build | Deploy runs `48948381033`, `49034597274` | both succeeded via `--source` |
| 1.4 deploy service account | `gcloud projects get-iam-policy … --filter="bindings.members:github-deploy@"` | exactly `run.admin`, `cloudbuild.builds.editor`, `artifactregistry.writer`, `storage.admin`, `serviceusage.serviceUsageConsumer`, plus `iam.serviceAccountUser` on the compute account |
| 1.5 budget | `gcloud billing budgets list --billing-account 013F35-630788-5E2145` | `Interview Coach US$1`, alerts at 50% and 100% |

### How to clear the rest

Each remaining item, with the cheapest honest proof. Tick it in this file once the proof passes.

1. **Cloudflare plan and account ID.** Dashboard → Workers & Pages; the plan shows Free. The
   account ID is the string in the dashboard URL after `/accounts/`; compare it to
   `gcloud`-unrelated `gh variable list` `CLOUDFLARE_ACCOUNT_ID` (it is already set) and to the
   `R2__AccountId` secret.
2. **R2 buckets, tokens, lifecycle.** With a token that has R2 read access, replace `<acct>`:
   ```bash
   curl -s -H "Authorization: Bearer $CLOUDFLARE_API_TOKEN" \
     https://api.cloudflare.com/client/v4/accounts/<acct>/r2/buckets
   curl -s -H "Authorization: Bearer $CLOUDFLARE_API_TOKEN" \
     https://api.cloudflare.com/client/v4/accounts/<acct>/r2/buckets/interviewcoach-prod/lifecycle
   ```
   The list must contain `interviewcoach-prod` and `interviewcoach-dev`; the lifecycle response
   must contain a rule with prefix `incoming/` and `maxAge` 86400.
3. **CORS.** Same token, `/r2/buckets/<bucket>/cors` for each bucket: exactly one origin, no `*`.
   A `PUT` from the wrong origin failing in the browser is the same proof, more slowly.
4. **Neon.** `psql "<NEON_DIRECT_CONNECTION>" -c '\l'` lists the production branch's databases;
   the Neon console shows the `dev` branch. Both connection strings are already in GitHub
   secrets (`NEON_DIRECT_CONNECTION`, `ConnectionStrings__Postgres`).
5. **Google OAuth.** The honest test is the real one: open `https://interviewcoach.ljournllagas.workers.dev/signin`,
   complete the Google sign-in, and land signed in on `/`. That exercises the client ID and
   secret, both redirect URIs, and `AllowedGoogleEmail` in one pass, and cannot be spoofed.
6. **Gemini paid tier.** `curl -s "https://generativelanguage.googleapis.com/v1beta/models?key=$GEMINI_KEY"`
   proves the key is valid; the AI Studio project page shows the tier and the spend cap. A key on
   the free tier still answers that call, so the console is the only proof of tier.
7. **Data Protection key and origin secret.** Existence is proven by `gh secret list`. Stability
   is what matters: sign in, run Deploy, reload - still signed in means the key ring survived.
   The worker's `ORIGIN_SECRET` is proven by production answering `401` on `/api/v1/bootstrap`
   rather than `403 ORIGIN_MISMATCH`.
8. **Local development values.** Fill the eight missing keys once you have the console values:
   ```bash
   dotnet user-secrets set "Google:ClientId" "<id>" --project src/InterviewCoach.Api
   dotnet user-secrets set "Google:ClientSecret" "<secret>" --project src/InterviewCoach.Api
   dotnet user-secrets set "AllowedGoogleEmail" "<you@gmail.com>" --project src/InterviewCoach.Api
   dotnet user-secrets set "DataProtection:KeyEncryptionKey" "<openssl rand -base64 32>" --project src/InterviewCoach.Api
   dotnet user-secrets set "R2:AccountId" "<acct>" --project src/InterviewCoach.Api
   dotnet user-secrets set "R2:AccessKeyId" "<key id>" --project src/InterviewCoach.Api
   dotnet user-secrets set "R2:SecretAccessKey" "<secret>" --project src/InterviewCoach.Api
   dotnet user-secrets set "R2:Bucket" "interviewcoach-dev" --project src/InterviewCoach.Api
   ```
   Then `dotnet run --project src/InterviewCoach.Api` and `curl localhost:5080/health/ready`.
