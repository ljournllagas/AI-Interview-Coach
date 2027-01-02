# Deployment and Operations

## 1. Environments

- Development: local Next.js + local .NET API + Neon development branch/R2 development bucket or prefixes.
- Production: one private production domain.
- No staging environment.
- Do not expose a `/dev` path on the production domain; local development stays on localhost.

## 2. Production route map

| Path | Destination |
|---|---|
| `/` and frontend routes | Next.js Worker |
| `/_next/*` or framework asset path | Next.js Worker/static asset pipeline |
| `/api/*` | ASP.NET Core API on Google Cloud Run, proxied by the Worker |
| `/auth/*` | ASP.NET Core OIDC/cookie endpoints through Worker |
| `/health/*` | API health endpoints through Worker |

No `/hubs/*` route in MVP because SignalR is not required.

## 3. Cloudflare setup

- Workers **Free** plan (D-050). Free limits that matter: 3 MB gzipped Worker (the build is
  about 1.2 MB), 10 ms CPU per request, 100,000 requests per day. If server-rendered pages start
  failing on the CPU limit, move to Workers Paid.
- The Worker hosts Next.js and proxies `/api/*`, `/auth/*` and `/health/*` to the API with
  `fetch()`, passing redirects and `Set-Cookie` back unchanged.
- The API runs on **Google Cloud Run** in `asia-southeast1` (next to Neon Singapore), built by
  Cloud Build from the repo's `Dockerfile` (runner-capable .NET 10 SDK + Python 3.11 image):
  1 vCPU, 2 GiB for Coding Lab runner builds, min 0 / max 1 instances, so it scales to zero when idle. Validate memory under PDF
  parsing and interview load. Keep it awake during an active interview with lightweight
  authenticated heartbeat requests through the Worker; otherwise allow idle sleep.
- **Origin lock.** The `*.run.app` URL is public, so the API rejects (`403`) every request
  without the `X-Origin-Auth` header holding the shared secret; the Worker adds it. In
  Production, a missing secret makes the API reject everything.
- R2 private bucket with separate prefixes and least-privilege access keys.
- Secrets live in GitHub Actions secrets and reach Cloud Run as environment variables at
  deploy; the Worker holds only `ORIGIN_SECRET`. Never in source control. Non-secret API
  settings are in `deploy/cloudrun.env.json`.
- One-time setup (Google Cloud project, deploy service account, image repository and cleanup
  policy, budget alert, secrets): `docs/setup/foundation-setup.md`.

## 4. Neon setup

- Create PostgreSQL project in AWS Singapore (`ap-southeast-1`) if available.
- Start with Free plan for development and initial low-volume usage if its compute/storage/backup constraints fit.
- Use Launch only when usage, monitoring, restore window, or reliability needs justify the usage-based cost.
- API uses pooled endpoint with Npgsql; `pg_dump` uses direct endpoint.
- Set conservative connection pool maximum, command timeout, connection timeout, and transient retry policy.
- Keep minimum compute low; allow scale-to-zero if cold-start latency is acceptable. For active interviews, the API heartbeat keeps the Cloud Run instance warm, not necessarily the database if the DB has no traffic.

## 5. R2 structure

```text
<private-bucket>/
  incoming/<upload-id>                                     (temporary presigned upload target)
  resumes/<resume-id>/<version-id>.<pdf|docx>
  backups/postgres/YYYY/MM/<timestamp>.dump
  deletion-ledger/YYYY/MM/interviews/<id>.json
  deletion-ledger/YYYY/MM/job-descriptions/<id>.json
  deletion-ledger/YYYY/MM/resumes/<id>.json
  deletion-ledger/YYYY/MM/certificates/<id>.json
  deletion-ledger/YYYY/MM/all/<tombstone-id>.json
  deletion-ledger/YYYY/MM/accounts/<userId>.json
```

- Browser upload: API issues short-lived presigned PUT URL; browser uploads direct to R2; API verifies metadata/hash.
- No public read access.
- Lifecycle rule: `backups/postgres/` expires after 30 days; `incoming/` expires after 1 day.
- Weekly backups write `backups/postgres/YYYY/MM/YYYYMMDDTHHMMSSZ.dump` (UTC timestamp) and
  verify the uploaded object size.
- Final resume versions live at `resumes/<resume-id>/<version-id>.<pdf|docx>`; do not expire
  `resumes/` automatically; retain until manual deletion.
- Deletion tombstones use the typed dated layout `deletion-ledger/YYYY/MM/<type>/<id>.json`; `<type>` is `interviews`, `job-descriptions`, `resumes`, `certificates`, `all` or `accounts`, and the `YYYY/MM` segment is the UTC date of the object's `deletedAt`. Each object is `{ entityType, entityId, userId, deletedAt }` (ids only). Pre-migration tombstones without `userId` resolve to the legacy owner id during replay; `all` replay is scoped to the tombstone's `userId`.
- Do not expire `deletion-ledger/`; keep the deletion ledger at least as long as backups that could resurrect deleted records.

## 6. CI/CD

GitHub Actions workflows:
1. PR validation: restore/build/test .NET; lint/typecheck/test frontend; dependency scan; secret scan.
2. Production deployment: manual `workflow_dispatch` of the Deploy workflow from `main` only; build images, apply migrations, publish Career Profiles, deploy, smoke test. Merges to `main` run CI only. There is no hosted development environment (D-046).
3. Weekly backup: `.github/workflows/backup.yml` runs on Sunday 03:00 UTC and on manual `workflow_dispatch` (single concurrency slot, 30-minute timeout) from `main`. It validates the required secrets and fails naming only the missing names (`NEON_DIRECT_URL`, `R2__ACCOUNTID`, `R2__BUCKET`, `BACKUP_R2_ACCESS_KEY_ID`, `BACKUP_R2_SECRET_ACCESS_KEY`), installs PostgreSQL 17 client tools, and runs `scripts/backup-database.sh` with `R2__ACCOUNTID`/`R2__BUCKET` mapped to `R2_ACCOUNT_ID`/`R2_BUCKET` and the dedicated `BACKUP_R2_*` token mapped to `AWS_ACCESS_KEY_ID`/`AWS_SECRET_ACCESS_KEY` (`AWS_DEFAULT_REGION=auto`). The script writes a custom-format `pg_dump --no-owner --no-privileges`, validates it with `pg_restore --list` and a non-empty check, uploads it to `s3://$R2_BUCKET/backups/postgres/YYYY/MM/YYYYMMDDTHHMMSSZ.dump` at `https://<account>.r2.cloudflarestorage.com` with `--region auto`, and verifies the remote `ContentLength` matches the local byte size. Success writes the backup key and byte size to the step summary; failure writes only the failing stage (`config`, `pg_dump`, `validate`, `upload` or `verify`), creates or comments on an open GitHub issue titled `[backup] Weekly backup failed` containing only the run URL, ref and stage, and fails the job. The next successful run comments on and closes any open matching issue. Output never includes command output, credentials or the database URL.
4. On-demand health check: `.github/workflows/check-health.yml` is manual `workflow_dispatch` with `permissions: contents: read` and the optional `expected_sha` input. It reads the `WORKER_HOST` repository variable and fails explicitly when it is unset, requests `https://$WORKER_HOST/health/live` and `/health/ready` with `curl --fail --silent --show-error --connect-timeout 10 --max-time 30`, and validates the bodies with `jq`: both endpoints must return HTTP 200, `/health/live` must report `status=live`, and `/health/ready` must report `status=ready`, `checks.database=ok` and `checks.config=ok`. When `expected_sha` is provided it must be a full 40-character commit SHA and must equal `/health/ready` `version`; any mismatch, non-200 response or unreachable endpoint fails the run. The console and step summary show only status and version, never headers or secrets.

### Deploy usage

1. Actions › **Deploy** › **Run workflow**, branch `main`.
2. `sha` is optional. Leave it empty to deploy the head of `main`, or paste the full SHA of an
   earlier commit that is already on `main` (a rollback). Any SHA that is not an ancestor of
   `main` is refused before anything is built.
3. The run authenticates to Google Cloud and sets the Cloud Run service ingress to `internal` (maintenance state) before applying migrations, then applies the migration bundle over the direct Neon connection, publishes the Career Profiles, deploys the API with the new secret set (including `UserKeyEncryption__Keys__1`), restores Cloud Run ingress to `all`, deploys the Worker with the Cloud Run URL as `API_ORIGIN`, and polls `/health/ready` every 10 seconds for up to 5 minutes until it reports the deployed SHA. A failure before the ingress restore leaves the service in maintenance state and fails the run.
   Profiles in `content/career-profiles/` to the same database, deploys the API to Cloud Run from
   source, deploys the Worker with the Cloud Run URL as `API_ORIGIN`, then polls `/health/ready`
   every 10 seconds for up to 5 minutes until it reports the deployed SHA. It fails if that never
   happens.

The Worker hostname for the smoke test comes from the repository variable `WORKER_HOST`, and
the Google Cloud project from `GCP_PROJECT_ID`. The run reads the Actions secrets
`CLOUDFLARE_API_TOKEN`, `CLOUDFLARE_ACCOUNT_ID`, `NEON_DIRECT_CONNECTION`, `GCP_SA_KEY` and
the API secrets listed in `docs/setup/foundation-setup.md` item 8 (including `UserKeyEncryption__Keys__1`);
if any API secret is missing. No secret is stored in the workflow or the repository.

Rollback by `sha` works for commits from the Cloud Run change onward; older commits carry the
Cloudflare Containers config, which cannot deploy on Workers Free.

### Career Profiles publish step

The deploy publishes the Career Profiles in `content/career-profiles/` immediately after the
migration bundle and before the API deploy, over the same direct Neon connection:

```bash
dotnet run --project src/InterviewCoach.Api -c Release -- publish-career-profiles --content "$GITHUB_WORKSPACE/content/career-profiles"
```

The step validates every version file and writes, in one transaction, only the versions that
are not in the database yet. A non-zero exit fails the run, so the API and the Worker are not
deployed and stay on the previous release.

To run it locally against the Neon `dev` branch, pass the dev direct connection string as
`ConnectionStrings__Postgres`:

```bash
ConnectionStrings__Postgres="<dev direct connection>" dotnet run --project src/InterviewCoach.Api -- publish-career-profiles --content "$PWD/content/career-profiles"
```

or keep it in user secrets
(`dotnet user-secrets set "ConnectionStrings:Postgres" "<dev direct connection>" -p src/InterviewCoach.Api`).
`--content` must be an absolute path (or resolved from the repo root): `dotnet run --project`
sets the working directory to the project folder, not the repository root.
The command needs no Google, Gemini, R2 or Data Protection configuration.

A published version never changes: add `v<N+1>.json`, never edit a published file. If the
publisher reports `<file>: version <N> of <profileKey> is already published with different
content. Add v<N+1>.json instead of editing a published file.`, the file changed after it was
published; revert that edit and publish the change as the next version file instead.

Do not run production deployment while an interview is active. Before deployment, check active session state; if active, defer deployment or display a controlled maintenance warning after saving progress.

### Key encryption rotation

1. Generate a new 32-byte base64 key (`openssl rand -base64 32`).
2. Add it as a new Actions secret `UserKeyEncryption__Keys__<n+1>` and map it in `deploy.yml` alongside the existing key names.
3. Bump `UserKeyEncryption__ActiveVersion` to `<n+1>` in `deploy/cloudrun.env.json` and run Deploy. Readiness fails closed if the active version's key is missing or not 32 bytes.
4. Keep the old `Keys:<n>` configured: existing `user_gemini_api_keys` rows lazy re-encrypt to the active version whenever a key is decrypted for use. Remove the old key only after all rows report the new `encryption_key_version`.

## 7. Database migrations

- EF Core migrations only.
- Apply migrations before app version cutover using expand/contract.
- Every migration is backward-compatible with the release before it: expand-only, with no column
  drops or renames in the same release that stops using them. This is what keeps a rollback to
  the previous SHA deployable across adjacent releases.
- Never blindly roll back a migration after data writes.
- Back up before destructive schema changes.
- Verify against development branch and run smoke tests.
- Career Profiles are versioned seed data, not migrations: the deploy runs the publisher after
  the migration bundle (see §6). Never edit a published `content/career-profiles/*/v<N>.json`;
  add `v<N+1>.json` instead.

### Features that are on before a person checked them

The owner turned these on with their open checks (see the decision row of each). None has a migration in the release that turns it on. The deploy replaces all settings of the service, so change them in the repository and not by hand.

| Feature | On because of | To turn it off, change and deploy |
|---|---|---|
| Interview readiness (D-180) | `Features__InterviewReadiness` in `deploy/cloudrun.env.json` | The value to `"false"` |
| Guided .NET project (D-181) | `Features__GuidedProject` in `deploy/cloudrun.env.json`, and `released` content | The value to `"false"`; ticks and notes stay |
| Design round (D-182) | `released` problems in `content/design-problems/` | The `reviewStatus` of each problem to `draft`, and the tests that expect `released`; an open round continues |

### Knowledge Check

Settings, both `false` in `appsettings.json`, both read on each request: `Features:KnowledgeChecks` offers a `reviewed` bank, and `Features:DraftKnowledgeChecks` also offers a `draft` bank (local and e2e only). Production sets `Features__KnowledgeChecks` to `"true"` in `deploy/cloudrun.env.json` (D-177). The deploy replaces all settings of the service, so a setting added by hand is lost at the next deploy. Never add `Features__DraftKnowledgeChecks` there.

`node scripts/knowledge-check-review.mjs` writes one review file for each bank to `artifacts/knowledge-check-review/`. `docs/reviews/knowledge-check/{profileKey}.jsonl` holds the review of each question, with a quote from its source page. `node scripts/knowledge-check-quotes.mjs <folder outside the repo>` saves the source pages and confirms that each quote is still there. When you change a question, change its review line and run the script.

Deploy and rollback (D-176, migration `KnowledgeCheckAttempts`):

- Get one green weekly backup before the deploy that carries the migration. The owner waived this for the first release (D-177), so no backup was taken.
- Keep all 11 banks `reviewed`. A bank that goes back to `draft` is not offered.
- Rollback: set `Features__KnowledgeChecks` to `"false"` in `deploy/cloudrun.env.json` and deploy. After a `knowledge_check` certificate exists, do not deploy a release older than this one, because it cannot read that certificate.
- On an older release, "Delete all my data" leaves the attempts. Delete that user's `knowledge_check_attempts` rows by hand.

The new replay script fails on a database without the new table, so a restore applies the migrations first.

## 8. Health and observability

- `/health/live`: process alive.
- `/health/ready`: configuration and database ready.
- Basic Cloudflare metrics and logs plus structured .NET logs.
- Alert on outage, elevated API errors, repeated Cloud Run instance start failure, DB connection failure, backup failure, and AI budget 80%/100% threshold.
- Backup alerts: a failing weekly backup creates or updates an open GitHub issue titled
  `[backup] Weekly backup failed` (run URL, ref and failing stage only) and fails the workflow
  run; the next successful run closes the issue. The step summary carries only the backup key
  and byte size, or the failing stage.
- On-demand health check: Actions › **Check health** › **Run workflow** (`.github/workflows/check-health.yml`) checks `/health/live` and `/health/ready` through the Worker. Leave `expected_sha` empty for a plain liveness/readiness check, or pass the full commit SHA a deployment should report (for example after a deploy or rollback, see §9) to confirm the running version. It fails on any mismatch or unreachable endpoint and prints only status and version.
- Alert channels:
  - Deploy failure: the failed Actions run and GitHub's workflow-failure notification to the owner; the Deploy workflow cannot roll forward past a failed migration or smoke test.
  - Backup failure: the open `[backup] Weekly backup failed` GitHub issue plus the failed backup run (see above).
  - AI budget warning: the in-app 80%/100% budget warning UI, with new AI work blocked at the cap.
  - External monitoring: owner-configured uptime monitoring on `https://$WORKER_HOST/health/ready` (or a manual Check health run), Cloudflare notifications (Workers, R2), and Neon alerts (compute/storage). No paid on-call or monitoring service is part of the app.
- No full distributed tracing platform required initially.

## 9. Recovery runbook

### Database restore

Order: freeze writes → pick a valid dump → restore to a new Neon branch/database →
apply the current migrations → run the tombstone replay → verify → point the API at the restored database → reopen.
The recurring six-month drill is in `docs/runbooks/restore-drill.md`.

1. Freeze app writes and disable production access (stop/scale the API to zero or block the
   Worker proxy). No new rows, uploads or tombstones should be created while restoring.
2. Pick the latest backup object under `backups/postgres/` and confirm its timestamp. A dump
   at `backups/postgres/2026/12/20261217T030000Z.dump` uses
   `--backup-time 2026-12-17T03:00:00Z`: the compact object stamp `YYYYMMDDTHHMMSSZ` is
   converted to an extended ISO-8601 UTC timestamp (`YYYY-MM-DDTHH:MM:SSZ`).
3. Restore the dump into a new/clean Neon branch or database. Create the branch from the same
   project, get its direct connection string, download the dump, and restore with
   `pg_restore`:

   ```bash
   aws s3 cp "s3://$R2_BUCKET/backups/postgres/2026/12/20261217T030000Z.dump" ./20261217T030000Z.dump \
     --endpoint-url "https://$R2_ACCOUNT_ID.r2.cloudflarestorage.com" --region auto
   pg_restore --no-owner --no-privileges --dbname "$RESTORE_DATABASE_URL" ./20261217T030000Z.dump
   ```

4. Apply the current migrations to the restored database, from a checkout of the release that is
   in production. The replay script writes to current columns, so it fails on a dump that is
   older than the last migration. This needs the .NET SDK. `RESTORE_DATABASE_URL_NPGSQL` is the
   same connection in the `Host=…;Database=…;Username=…;Password=…;SSL Mode=Require` form:

   ```bash
   dotnet tool restore
   dotnet restore src/InterviewCoach.Api
   dotnet ef database update --project src/InterviewCoach.Infrastructure \
     --startup-project src/InterviewCoach.Api --connection "$RESTORE_DATABASE_URL_NPGSQL"
   ```

   Run the replay script of step 5 from the same checkout. A script that does not know the
   tombstone type `certificate` stops on it, and a newer script stops when the `certificates`
   table is missing. After a rollback to a release without that table, "Delete all my data" does
   not remove certificates, so delete that user's rows by hand.

5. Replay deletions recorded after the backup. The replay script needs Node 24, `psql` and
   `aws` on `PATH`, plus this environment block (direct connection to the restored database,
   R2 bucket and a token with list/read on `deletion-ledger/` and list/read/delete on
   `resumes/`; the dedicated backup token is bucket-wide Object Read & Write and works because
   the script never targets `backups/postgres/` or `deletion-ledger/` for deletion and refuses
   protected keys):

   ```bash
   export DATABASE_URL="<restored database direct connection URL>"
   export R2_ACCOUNT_ID="<cloudflare account id>"
   export R2_BUCKET="interviewcoach-prod"
   export AWS_ACCESS_KEY_ID="<backup R2 access key id>"
   export AWS_SECRET_ACCESS_KEY="<backup R2 secret access key>"
   export AWS_DEFAULT_REGION=auto
   ```

   Run the dry run first and review the printed plan (selected tombstone types, ids and
   R2 keys; no writes):

   ```bash
   node scripts/replay-tombstones.mjs --backup-time 2026-12-17T03:00:00Z --dry-run
   ```

   Then execute the replay, and reconcile resume objects uploaded after the dump:

   ```bash
   node scripts/replay-tombstones.mjs --backup-time 2026-12-17T03:00:00Z
   node scripts/replay-tombstones.mjs --backup-time 2026-12-17T03:00:00Z --prune-orphan-resumes
   ```

   Replaying is idempotent, so a rerun after a failure is safe. `all` tombstones replay scoped to their `userId` (resetting that user's content, key row, selections, consents, limited mode, onboarding completion and owner flag only; other users are untouched), `account` tombstones delete that user (`users` row and cascaded rows) and their resume R2 objects, and legacy payloads without `userId` resolve to the legacy owner id.
   the backup resets user data to the same shape as `DELETE /data` and keeps the reference
   tables, `skill_catalog`, `audit_events`, `data_protection_keys` and deletion tombstones.
   `--prune-orphan-resumes` deletes `resumes/` objects not referenced by the restored
   `resume_versions` rows.

6. Verify row counts, the latest interview timestamp, deletion tombstone expectations and R2
   object references (see `docs/runbooks/restore-drill.md` for the query list).
7. Run health checks (`/health/live`, `/health/ready`) and critical read/write smoke tests
   (sign-in, read lists, create/delete a document) against the restored database.
8. Point the API at the restored database (update its `ConnectionStrings__Postgres` secret and
   redeploy, or switch the connection string to the new Neon branch), then reopen application
   access.
9. Record the recovery start/end time, the dump timestamp used and the data-loss window.

Post-backup data-loss window: writes and uploads after the dump timestamp are lost unless
recorded in the deletion ledger — the replay restores deletions, not new or edited rows.
Resume files uploaded after the dump but absent from the restored database are removed by
`--prune-orphan-resumes`; objects for versions that exist in the restored database stay.

RPO: up to 7 days between scheduled backups, plus the time since the last successful run.
RTO: target to be measured at the first restore drill (no measured RTO exists yet).

### Failed deploy

1. Read the failed Deploy run and note the failing SHA and the step that failed (migration,
   Worker deploy or smoke test).
2. Do not touch the database by hand. Confirm the migrations are expand-only: migrations that
   already applied stay applied, so the previous release still runs against them.
3. Dispatch Deploy with `sha` set to the last good commit on `main`. It rebuilds, re-runs the
   migration bundle (a no-op for applied migrations), redeploys and smoke-tests `/health/ready`
   until it reports that SHA.
4. If the last good commit is not an ancestor of `main` or the database itself is damaged, stop
   and follow **Database restore** instead.
5. Run the **Check health** workflow (`.github/workflows/check-health.yml`) with `expected_sha`
   set to the full recovery SHA. It must report live and ready HTTP 200, `status=ready`,
   `checks.database=ok`, `checks.config=ok` and a matching version; fix or roll back further if
   it fails.
6. Verify the app flows through the Worker after the rollback: sign in, load the lists, open a
   document or report, and create and delete a test job description or resume to confirm writes
   reach R2 and the database.
7. Record the failing SHA, the recovery SHA, the Check health result and the time window in the
   incident note.

### Interrupted interview
1. Load session state and last persisted checkpoint.
2. If provider resumption handle is still valid, attempt resume.
3. Otherwise build fresh Live session context from transcript + rolling summary + current plan.
4. Continue in voice if available; otherwise offer text mode.
5. Do not fabricate missing audio or unsaved content.

## 10. Cost controls

- Set Cloudflare spending alerts/limits separately from application AI budget.
- Review Neon CU-hour/storage usage monthly.
- Monitor R2 storage and request counts.
- Keep the Cloud Run service at the smallest size that passes load/memory tests, scaled to
  zero when idle, so usage stays inside the Cloud Run free allowance. A US$1 budget alert on the
  Google Cloud billing account catches anything outside it.
- Workers Free and R2's free allowance cover the frontend; no Cloudflare plan charge.
- No idle worker or service beyond the API and frontend.

- Coding Lab runner-capable image includes the .NET 10 SDK and Python 3.11+; Cloud Run runs with 2 GiB memory for runner builds, matching the recommended >=2 GiB headroom. Verify memory headroom before raising concurrency or adding heavier challenge builds.
