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
  documents/resumes/<random-object-id>/<version>
  backups/postgres/YYYY/MM/<timestamp>.dump
  deletion-ledger/YYYY/MM/interviews/<id>.json
  deletion-ledger/YYYY/MM/job-descriptions/<id>.json
  deletion-ledger/YYYY/MM/resumes/<id>.json
  deletion-ledger/YYYY/MM/all/<tombstone-id>.json
```

- Browser upload: API issues short-lived presigned PUT URL; browser uploads direct to R2; API verifies metadata/hash.
- No public read access.
- Lifecycle rule: `backups/postgres/` expires after 30 days.
- Weekly backups write `backups/postgres/YYYY/MM/YYYYMMDDTHHMMSSZ.dump` (UTC timestamp) and
  verify the uploaded object size.
- Do not expire `documents/` automatically; retain until manual deletion.
- Deletion tombstones use the typed dated layout `deletion-ledger/YYYY/MM/<type>/<id>.json`; `<type>` is `interviews`, `job-descriptions`, `resumes` or `all`, and the `YYYY/MM` segment is the UTC date of the object's `deletedAt`. Each object is `{ entityType, entityId, deletedAt }` (ids only).
- Keep deletion ledger at least as long as backups that could resurrect deleted records.

## 6. CI/CD

GitHub Actions workflows:
1. PR validation: restore/build/test .NET; lint/typecheck/test frontend; dependency scan; secret scan.
2. Production deployment: manual `workflow_dispatch` of the Deploy workflow from `main` only; build images, apply migrations, publish Career Profiles, deploy, smoke test. Merges to `main` run CI only. There is no hosted development environment (D-046).
3. Weekly backup: `.github/workflows/backup.yml` runs on Sunday 03:00 UTC and on manual `workflow_dispatch` (single concurrency slot, 30-minute timeout) from `main`. It validates the required secrets and fails naming only the missing names (`NEON_DIRECT_URL`, `R2__ACCOUNTID`, `R2__BUCKET`, `BACKUP_R2_ACCESS_KEY_ID`, `BACKUP_R2_SECRET_ACCESS_KEY`), installs PostgreSQL 17 client tools, and runs `scripts/backup-database.sh` with `R2__ACCOUNTID`/`R2__BUCKET` mapped to `R2_ACCOUNT_ID`/`R2_BUCKET` and the dedicated `BACKUP_R2_*` token mapped to `AWS_ACCESS_KEY_ID`/`AWS_SECRET_ACCESS_KEY` (`AWS_DEFAULT_REGION=auto`). The script writes a custom-format `pg_dump --no-owner --no-privileges`, validates it with `pg_restore --list` and a non-empty check, uploads it to `s3://$R2_BUCKET/backups/postgres/YYYY/MM/YYYYMMDDTHHMMSSZ.dump` at `https://<account>.r2.cloudflarestorage.com` with `--region auto`, and verifies the remote `ContentLength` matches the local byte size. Success writes the backup key and byte size to the step summary; failure writes only the failing stage (`config`, `pg_dump`, `validate`, `upload` or `verify`), creates or comments on an open GitHub issue titled `[backup] Weekly backup failed` containing only the run URL, ref and stage, and fails the job. The next successful run comments on and closes any open matching issue. Output never includes command output, credentials or the database URL.

### Deploy usage

1. Actions › **Deploy** › **Run workflow**, branch `main`.
2. `sha` is optional. Leave it empty to deploy the head of `main`, or paste the full SHA of an
   earlier commit that is already on `main` (a rollback). Any SHA that is not an ancestor of
   `main` is refused before anything is built.
3. The run applies the migration bundle over the direct Neon connection, publishes the Career
   Profiles in `content/career-profiles/` to the same database, deploys the API to Cloud Run from
   source, deploys the Worker with the Cloud Run URL as `API_ORIGIN`, then polls `/health/ready`
   every 10 seconds for up to 5 minutes until it reports the deployed SHA. It fails if that never
   happens.

The Worker hostname for the smoke test comes from the repository variable `WORKER_HOST`, and
the Google Cloud project from `GCP_PROJECT_ID`. The run reads the Actions secrets
`CLOUDFLARE_API_TOKEN`, `CLOUDFLARE_ACCOUNT_ID`, `NEON_DIRECT_CONNECTION`, `GCP_SA_KEY` and
the API secrets listed in `docs/setup/foundation-setup.md` item 8; it stops before deploying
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

## 8. Health and observability

- `/health/live`: process alive.
- `/health/ready`: configuration and database ready.
- Basic Cloudflare metrics and logs plus structured .NET logs.
- Alert on outage, elevated API errors, repeated Cloud Run instance start failure, DB connection failure, backup failure, and AI budget 80%/100% threshold.
- Backup alerts: a failing weekly backup creates or updates an open GitHub issue titled
  `[backup] Weekly backup failed` (run URL, ref and failing stage only) and fails the workflow
  run; the next successful run closes the issue. The step summary carries only the backup key
  and byte size, or the failing stage.
- No full distributed tracing platform required initially.

## 9. Recovery runbook

### Database restore
1. Freeze app writes and disable production access.
2. Select latest valid `.dump` object from `backups/postgres/`.
3. Restore to a new/clean Neon branch/database using `pg_restore`.
4. Apply R2 deletion-ledger tombstones after the backup timestamp: list `deletion-ledger/`, read each object's `deletedAt`, and for every tombstone newer than the dump delete the matching rows and R2 objects before reopening access.
5. Verify row counts, latest interview timestamp, and object references.
6. Run health checks and critical read/write smoke tests.
7. Point API to restored DB, then reopen application.
8. Record recovery time and data-loss window.

### Failed deploy

1. Read the failed Deploy run and note the SHA it was deploying plus the step that failed
   (migration, Worker deploy or smoke test).
2. Do not touch the database by hand. Migrations that already applied stay applied; they are
   expand-only, so the previous release still runs against them.
3. Dispatch Deploy with `sha` set to the last good commit on `main`. It rebuilds, re-runs the
   migration bundle (a no-op for applied migrations), redeploys and smoke-tests.
4. If the last good commit is not an ancestor of `main` or the database itself is damaged, stop
   and follow **Database restore** instead.
5. Record the failed SHA, the recovery SHA and the time window in the incident note.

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
