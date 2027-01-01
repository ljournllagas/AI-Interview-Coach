# Restore drill checklist

A manual drill that proves a weekly backup restores cleanly, the tombstone replay catches up
deletions made after the backup, and the restored service passes its health and smoke checks.
The restore procedure itself is `docs/DEPLOYMENT_OPERATIONS.md` §9.

No drill has been executed yet. The measured RPO/RTO fields and sign-off table stay blank until
the owner runs the first drill.

## Schedule and ownership

- Cadence: every six months, starting from the first drill date.
- Owner: ______________________
- Last drill date: ______________________
- Next drill due: ______________________

Work on an isolated Neon branch created from the production project and a restore-only R2
credential; never point production traffic at the drill branch and never delete the production
branch, `backups/postgres/` or `deletion-ledger/`.

## Preconditions

- [ ] Access to the GitHub repository Actions secrets (or the equivalent values) and the Cloudflare
      R2 bucket; permission to create a Neon branch.
- [ ] At least one backup under `backups/postgres/` exists and was written by the weekly workflow
      (the step summary or issue history shows a `backup_result=` key and byte count).
- [ ] `pg_restore` (PostgreSQL 17 client), `psql`, `aws`, Node 24 and the .NET SDK
      (version in `global.json`) are on `PATH`; an `aws`
      profile or environment variables can read/write the bucket and use the R2 endpoint.
- [ ] The replay credential can list/read `deletion-ledger/` and list/read/delete `resumes/` (the
      dedicated backup token is bucket-wide Object Read & Write and works because the script only
      targets those prefixes and refuses to delete `backups/postgres/` or `deletion-ledger/` keys).
      For a credential restricted in R2 as well, use a separate token scoped to those prefixes.
- [ ] A maintenance window or notice is agreed if the drill is run against a restored copy that
      will be promoted to production.

## 1. Select and validate the backup

- [ ] List the backup objects and choose the newest dump:

      ```bash
      aws s3api list-objects-v2 --bucket "$R2_BUCKET" --prefix backups/postgres/ \
        --endpoint-url "https://$R2_ACCOUNT_ID.r2.cloudflarestorage.com" --region auto \
        --query 'Contents[].{Key:Key,Size:Size,LastModified:LastModified}' --output table
      ```

- [ ] Download the chosen dump and confirm it is non-empty and its structure is readable:

      ```bash
      aws s3 cp "s3://$R2_BUCKET/backups/postgres/2026/12/20261217T030000Z.dump" ./20261217T030000Z.dump \
        --endpoint-url "https://$R2_ACCOUNT_ID.r2.cloudflarestorage.com" --region auto
      pg_restore --list ./20261217T030000Z.dump > /dev/null
      ```

- [ ] Record the chosen key: `backups/postgres/_____/____/__________________.dump`
- [ ] Convert its compact object stamp to the `--backup-time` value. The stamp
      `YYYYMMDDTHHMMSSZ` is UTC; a dump at
      `backups/postgres/2026/12/20261217T030000Z.dump` uses
      `--backup-time 2026-12-17T03:00:00Z`:
      `20261217T030000Z` → `2026-12-17T03:00:00Z`.
- [ ] Record the backup timestamp used: ______________________

## 2. Restore to a clean Neon branch/database

- [ ] Create a new Neon branch/database from the production project and copy its direct
      connection URL into `RESTORE_DATABASE_URL`.
- [ ] Restore the dump:

      ```bash
      pg_restore --no-owner --no-privileges --dbname "$RESTORE_DATABASE_URL" ./20261217T030000Z.dump
      ```

- [ ] Confirm `pg_restore` exited zero (no restore errors in the log).
- [ ] Apply the current migrations, from a checkout of the release that is in production. The
      replay in section 3 fails on a dump that is older than the last migration.
      Run the replay script from the same checkout. A script that does not know a tombstone type
      (for example `certificate`) stops on it, and a script that knows `certificate` stops when the
      `certificates` table is missing. It also stops without the `knowledge_check_attempts` table,
      so apply the migrations before the replay.
      `RESTORE_DATABASE_URL_NPGSQL` is the same connection in the
      `Host=…;Database=…;Username=…;Password=…;SSL Mode=Require` form:

      ```bash
      dotnet tool restore
      dotnet restore src/InterviewCoach.Api
      dotnet ef database update --project src/InterviewCoach.Infrastructure \
        --startup-project src/InterviewCoach.Api --connection "$RESTORE_DATABASE_URL_NPGSQL"
      ```

- [ ] Confirm that the command exited zero.

## 3. Replay deletion tombstones and resume reconciliation

Set the replay environment before any command (direct connection to the restored database; the
R2 account, bucket and backup token):

```bash
export DATABASE_URL="<restored database direct connection URL>"
export R2_ACCOUNT_ID="<cloudflare account id>"
export R2_BUCKET="interviewcoach-prod"
export AWS_ACCESS_KEY_ID="<backup R2 access key id>"
export AWS_SECRET_ACCESS_KEY="<backup R2 secret access key>"
export AWS_DEFAULT_REGION=auto
```

- [ ] Dry run and review the plan (no writes; expect `dry_run=true`, selected counts, and the
      planned tombstone/R2 delete lines, or `tombstones=0` when nothing is newer):

      ```bash
      node scripts/replay-tombstones.mjs --backup-time 2026-12-17T03:00:00Z --dry-run
      ```

- [ ] Execute the replay (one psql transaction; idempotent, rerun is safe):

      ```bash
      node scripts/replay-tombstones.mjs --backup-time 2026-12-17T03:00:00Z
      ```

- [ ] Reconcile resume objects uploaded after the dump (list/delete `resumes/` orphans against
      the restored `resume_versions` rows; rerun is safe):

      ```bash
      node scripts/replay-tombstones.mjs --backup-time 2026-12-17T03:00:00Z --prune-orphan-resumes
      ```

- [ ] Confirm the replay handles multi-user tombstones: `all` tombstones are scoped to their `userId` (other users intact), `account` tombstones delete only that user and their resume R2 objects, legacy payloads without `userId` resolve to the legacy owner id, and mirrored `deletion_tombstones`/`audit_events` rows carry `user_id`. Confirm the output contains no database URL, credentials or account secrets, and record the selected tombstone and deleted orphan counts: ______________________
      the selected tombstone and deleted orphan counts: ______________________
- [ ] Note the accepted post-backup data-loss window: rows and uploads created after the dump
      timestamp are not in the backup; replay restores deletions only. Resume objects uploaded
      after the dump (absent from the restored `resume_versions`) are removed by
      `--prune-orphan-resumes`.

## 4. Verification queries

Run against the restored database with `psql "$DATABASE_URL" -c "..."`:

- [ ] Row counts on the main tables (record them for the drill report):

      ```sql
      SELECT 'interviews' AS table_name, count(*) FROM interviews
      UNION ALL SELECT 'job_descriptions', count(*) FROM job_descriptions
      UNION ALL SELECT 'resumes', count(*) FROM resumes
      UNION ALL SELECT 'resume_versions', count(*) FROM resume_versions
      UNION ALL SELECT 'certificates', count(*) FROM certificates
      UNION ALL SELECT 'knowledge_check_attempts', count(*) FROM knowledge_check_attempts
      UNION ALL SELECT 'audit_events', count(*) FROM audit_events
      UNION ALL SELECT 'deletion_tombstones', count(*) FROM deletion_tombstones;
      UNION ALL SELECT 'users', count(*) FROM users;
      ```

- [ ] Latest interview timestamp is not after the backup timestamp:

      ```sql
      SELECT max(created_at) FROM interviews;
      ```

- [ ] Deletion tombstones replayed from the ledger match expectations. Rows newer than the
      backup timestamp must be the replayed deletions; rerunning the replay must not increase
      them:

      ```sql
      SELECT entity_type, count(*) FROM deletion_tombstones GROUP BY entity_type ORDER BY entity_type;
      SELECT entity_type, user_id, count(*) FROM deletion_tombstones GROUP BY entity_type, user_id ORDER BY entity_type;
      SELECT entity_type, entity_id, deleted_at FROM deletion_tombstones
      WHERE deleted_at > '2026-12-17T03:00:00Z' ORDER BY deleted_at;
      ```

- [ ] When a replayed `all` tombstone ran, the reset matches `DELETE /data` per-user retention for that tombstone's `userId` only: that user's interviews, job descriptions, resumes, selections, key row and other work tables are cleared and their onboarding/consents reset (owner flag reset for the legacy owner), while other users' rows remain intact and `skill_catalog`, career-profile reference tables, `audit_events`, `data_protection_keys` and `deletion_tombstones` still have rows. `account` tombstone replay removes that `users` row and cascades its owned rows:
      interviews, job descriptions, resumes, resume versions and other user work tables are
      empty, while `skill_catalog`, career-profile reference tables, `audit_events`,
      `data_protection_keys` and `deletion_tombstones` still have rows:

      ```sql
      SELECT
        (SELECT count(*) FROM interviews) AS interviews,
        (SELECT count(*) FROM job_descriptions) AS job_descriptions,
        (SELECT count(*) FROM resumes) AS resumes,
        (SELECT count(*) FROM skill_catalog) AS skill_catalog,
        (SELECT count(*) FROM career_profiles) AS career_profiles,
        (SELECT count(*) FROM audit_events) AS audit_events,
        (SELECT count(*) FROM data_protection_keys) AS data_protection_keys,
        (SELECT count(*) FROM deletion_tombstones) AS deletion_tombstones;
      ```

- [ ] R2 references: every restored resume version has an object under `resumes/` (compare the
      two sorted key lists; no missing object, and after pruning no extra orphan):

      ```bash
      psql "$DATABASE_URL" -At -c "SELECT r2_object_key FROM resume_versions ORDER BY r2_object_key"
      aws s3api list-objects-v2 --bucket "$R2_BUCKET" --prefix resumes/ \
        --endpoint-url "https://$R2_ACCOUNT_ID.r2.cloudflarestorage.com" --region auto \
        --query 'Contents[].Key' --output text | tr '\t' '\n' | sort
      ```

- [ ] `backups/postgres/` and `deletion-ledger/` objects are untouched (spot-check the backup
      object and one ledger object still exist via `head-object`).

- [ ] A certificate that was deleted after the backup is not in `certificates`. The replay output
      counts `certificates=`.
- [ ] If production was rolled back to a release without the `certificates` table, and a user ran
      "Delete all my data" there, delete that user's rows by hand:
      `DELETE FROM certificates WHERE user_id = '<user id>';`
- [ ] The same for a rollback to a release without the `knowledge_check_attempts` table:
      `DELETE FROM knowledge_check_attempts WHERE user_id = '<user id>';`

## 5. Health and smoke checks

Point a test API instance at the restored database (`ConnectionStrings__Postgres` set to
`$RESTORE_DATABASE_URL`) with the normal production configuration, or promote the branch only
after these pass:

- [ ] `GET /health/live` returns 200.
- [ ] `GET /health/ready` returns 200 with `status=ready`, `database=ok`, `config=ok`.
- [ ] Sign-in with the legacy owner Google account succeeds and keeps existing data; a different verified Google account can register, is gated to onboarding, and cannot see the owner's or another user's data.
- [ ] Sign in, read the interview and job-description lists, open a restored resume/download,
      create and delete a throwaway job description (or a resume), and confirm the deletion
      writes its tombstone and removes its row.
- [ ] If an `all` reset was replayed for the signed-in user, that user sees onboarding incomplete and fresh defaults (profile, selections, key, consents cleared) while another user's data is unchanged.
      empty lists show, settings are at defaults, and AI consent is unset.

## 6. Measured results

Record the actual values from this drill; leave blank until the drill is run.

- Drill start (UTC): ______________________
- Restore completed (UTC): ______________________
- Replay + verification completed (UTC): ______________________
- Backup timestamp used (UTC): ______________________
- Data-loss window (start of drill minus backup timestamp): ______________________
- Measured RTO (start to service restored and smoke-tested): ______________________
- Measured RPO (actual data-loss window): ______________________
- R2 orphan resumes pruned: ______________________
- Tombstones replayed: ______________________

## 7. Sign-off

| Role | Name | Result (pass/fail) | Date | Notes |
|---|---|---|---|---|
| Drill owner |  |  |  |  |
| Reviewer |  |  |  |  |

## 8. Follow-up actions

Record every problem found during the drill with an owner and due date.

| # | Finding | Severity | Owner | Due date | Status |
|---|---|---|---|---|---|
| 1 |  |  |  |  |  |
