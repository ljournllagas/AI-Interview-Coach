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
| `/api/*` | ASP.NET Core Container through Worker binding |
| `/auth/*` | ASP.NET Core OIDC/cookie endpoints through Worker |
| `/health/*` | API health endpoints through Worker |

No `/hubs/*` route in MVP because SignalR is not required.

## 3. Cloudflare setup

- Workers Paid plan (Containers require paid-plan usage allowances).
- Cloudflare Worker hosts Next.js and routes API calls to Container.
- Container uses custom Dockerfile with official .NET 10 ASP.NET runtime image.
- Start with `basic` instance (1/4 vCPU, 1 GiB RAM, 4 GB disk); validate memory/CPU under PDF parsing and interview load. Move to `standard-1` only if measurements require it.
- Container scale-to-zero/cold-start behavior must be tested. Keep it awake during an active interview with lightweight authenticated heartbeat requests; otherwise allow idle sleep.
- Container placement should be as close as practical to Neon Singapore if placement controls are available.
- R2 private bucket with separate prefixes and least-privilege access keys.
- Store all secrets as Cloudflare secrets, never in source control.

## 4. Neon setup

- Create PostgreSQL project in AWS Singapore (`ap-southeast-1`) if available.
- Start with Free plan for development and initial low-volume usage if its compute/storage/backup constraints fit.
- Use Launch only when usage, monitoring, restore window, or reliability needs justify the usage-based cost.
- API uses pooled endpoint with Npgsql; `pg_dump` uses direct endpoint.
- Set conservative connection pool maximum, command timeout, connection timeout, and transient retry policy.
- Keep minimum compute low; allow scale-to-zero if cold-start latency is acceptable. For active interviews, the API heartbeat keeps the application container warm, not necessarily the database if the DB has no traffic.

## 5. R2 structure

```text
<private-bucket>/
  documents/resumes/<random-object-id>/<version>
  backups/postgres/YYYY/MM/<timestamp>.dump
  deletion-ledger/YYYY/MM/<tombstone-id>.json
```

- Browser upload: API issues short-lived presigned PUT URL; browser uploads direct to R2; API verifies metadata/hash.
- No public read access.
- Lifecycle rule: `backups/postgres/` expires after 30 days.
- Do not expire `documents/` automatically; retain until manual deletion.
- Keep deletion ledger at least as long as backups that could resurrect deleted records.

## 6. CI/CD

GitHub Actions workflows:
1. PR validation: restore/build/test .NET; lint/typecheck/test frontend; dependency scan; secret scan.
2. Production deployment: manual `workflow_dispatch` of the Deploy workflow from `main` only; build images, apply migrations, deploy, smoke test. Merges to `main` run CI only. There is no hosted development environment (D-046).
3. Weekly backup: run `pg_dump` from direct Neon connection, validate archive, upload to R2 backup prefix, verify object, emit success/failure alert.

### Deploy usage

1. Actions › **Deploy** › **Run workflow**, branch `main`.
2. `sha` is optional. Leave it empty to deploy the head of `main`, or paste the full SHA of an
   earlier commit that is already on `main` (a rollback). Any SHA that is not an ancestor of
   `main` is refused before anything is built.
3. The run applies the migration bundle over the direct Neon connection, deploys the Worker and
   its Container, then polls `/health/ready` every 10 seconds for up to 5 minutes until it
   reports the deployed SHA. It fails if that never happens.

The Worker hostname for the smoke test comes from the repository variable `WORKER_HOST`. The
run reads the Actions secrets `CLOUDFLARE_API_TOKEN`, `CLOUDFLARE_ACCOUNT_ID` and
`NEON_DIRECT_CONNECTION`; no secret is stored in the workflow.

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

## 8. Health and observability

- `/health/live`: process alive.
- `/health/ready`: configuration and database ready.
- Basic Cloudflare metrics and logs plus structured .NET logs.
- Alert on outage, elevated API errors, repeated container start failure, DB connection failure, backup failure, and AI budget 80%/100% threshold.
- No full distributed tracing platform required initially.

## 9. Recovery runbook

### Database restore
1. Freeze app writes and disable production access.
2. Select latest valid `.dump` object from `backups/postgres/`.
3. Restore to a new/clean Neon branch/database using `pg_restore`.
4. Apply R2 deletion-ledger tombstones after backup timestamp.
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
- Keep app API container at smallest instance that passes load/memory tests.
- No idle worker/container service beyond the API and frontend.
