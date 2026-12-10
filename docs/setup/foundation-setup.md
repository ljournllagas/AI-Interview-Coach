# Foundation setup checklist

Owner-only setup that must be complete before any spike runs (R1). Every value below is a
placeholder — never record a real secret, connection string or account in this file.

Tick each item only when the names it produces have been set in the place it says.
Production secrets go to the Worker and GitHub Actions secrets; development values go to
`dotnet user-secrets` on `src/InterviewCoach.Api` and to an untracked `web/.env.local`.

## 1. Cloudflare Workers Paid plan

- [ ] The Cloudflare account is on the Workers Paid plan (Containers and cron triggers need it).
- [ ] Note the account ID (used by `CLOUDFLARE_ACCOUNT_ID` and `R2__AccountId`).
- [ ] Confirm the account is allowed to create Containers.

Produces: a paid Workers plan on the account whose ID later becomes `R2__AccountId` and
`CLOUDFLARE_ACCOUNT_ID`.

## 2. R2 buckets and least-privilege tokens

- [ ] Create the private bucket `interviewcoach-prod`.
- [ ] Create the private bucket `interviewcoach-dev`.
- [ ] Create an R2 API token for `interviewcoach-prod` with Object Read & Write scoped to that
      bucket only. Do not reuse it for any other bucket.
- [ ] Create a second R2 API token for `interviewcoach-dev` with Object Read & Write scoped to
      that bucket only.
- [ ] For each token, record its access key ID and secret access key.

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
- [ ] Decide the single allowed Google account and record it as `AllowedGoogleEmail`
      (for example `<your-google-account>`), trimmed and lower-case.

Produces: `Google__ClientId`, `Google__ClientSecret`, `AllowedGoogleEmail`.

## 6. Gemini API key

- [ ] On a billing-enabled (paid-tier) Google AI project, create a Gemini Developer API key.
- [ ] Confirm the project is on the paid tier; the free tier is not used.
- [ ] Record the key.

Produces: `Gemini__ApiKey`.

## 7. Data Protection key encryption key

- [ ] Generate a 32-byte key: `openssl rand -base64 32`.
- [ ] Record the base64 output. It encrypts the Data Protection key ring.

Produces: `DataProtection__KeyEncryptionKey`.

## 8. GitHub Actions secrets

- [ ] In the repository's Actions secrets, add `CLOUDFLARE_API_TOKEN` (a token allowed to
      deploy the Worker and its Container).
- [ ] Add `CLOUDFLARE_ACCOUNT_ID`.
- [ ] Add `NEON_DIRECT_CONNECTION` (the production branch's direct key-value string).
- [ ] In the repository's Actions **variables**, add `WORKER_HOST` - the Worker hostname from
      the CORS and OAuth steps above (`<worker>.workers.dev`, no `https://` prefix). The Deploy
      workflow's `/health/ready` smoke test reads it.

Produces: the three secrets the Deploy workflow reads (R37), plus the repo variable it uses for
the smoke test. No secret is ever committed.

## 9. Cloudflare Worker secrets and vars

Run from `web/`, one command per secret, pasting the value at the prompt:

```
npx wrangler secret put ConnectionStrings__Postgres
npx wrangler secret put Google__ClientId
npx wrangler secret put Google__ClientSecret
npx wrangler secret put AllowedGoogleEmail
npx wrangler secret put DataProtection__KeyEncryptionKey
npx wrangler secret put Gemini__ApiKey
npx wrangler secret put R2__AccountId
npx wrangler secret put R2__AccessKeyId
npx wrangler secret put R2__SecretAccessKey
npx wrangler secret put R2__Bucket
```

- [ ] Set all ten secrets above.
- [ ] Set `App__PublicOrigin` to `https://<worker>.workers.dev` in `web/wrangler.jsonc`
      `vars` **before the first deploy** — the OIDC redirect URI is built from it.
- [ ] Confirm the remaining non-secret production values are Worker `vars` in
      `web/wrangler.jsonc`, not secrets: `App__Version`, `Gemini__ApiVersion`,
      `AiConsent__CurrentVersion`, `Authentication__SlidingExpirationDays`,
      `Authentication__AbsoluteExpirationDays`, `ForwardedHeaders__TrustCfConnectingIp`,
      `RateLimiting__SignInPerMinute`, `RateLimiting__GeminiPerMinute`.
- [ ] After the Gemini spike (R7), set these owner-edited vars: `Gemini__EconomyModelId`,
      `Gemini__ReasoningModelId`, `Gemini__RateCard__Version`,
      `Gemini__RateCard__Models__<id>__InputPerMillionUsd`,
      `Gemini__RateCard__Models__<id>__OutputPerMillionUsd`, `AiBudget__FxPhpPerUsd`.

Produces: every production config and secret the API reads, set on the Worker.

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
dotnet user-secrets set "Gemini__ApiKey" "<gemini-key>" --project src/InterviewCoach.Api
dotnet user-secrets set "R2__AccountId" "<cloudflare-account-id>" --project src/InterviewCoach.Api
dotnet user-secrets set "R2__AccessKeyId" "<dev-bucket-access-key-id>" --project src/InterviewCoach.Api
dotnet user-secrets set "R2__SecretAccessKey" "<dev-bucket-secret-access-key>" --project src/InterviewCoach.Api
dotnet user-secrets set "R2__Bucket" "interviewcoach-dev" --project src/InterviewCoach.Api
```

- [ ] Every value above is set locally.
- [ ] `web/.env.local` (untracked) holds any web-side development value.
- [ ] `git status` shows no secret file staged.
