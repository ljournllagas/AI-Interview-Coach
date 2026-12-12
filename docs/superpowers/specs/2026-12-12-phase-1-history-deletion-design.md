# Phase 1 · Piece 6 — History, Deletion and Comparable Interviews

**Tier:** Full · **Status:** approved · **Branch:** phase-1-history-deletion (from main)

Final Phase 1 piece, building on pieces 1–5 on `main`. Adds interview history, transcript/report access from it, Comparable Interviews in the report, deletion of an Interview, Job Description, Resume or all data, and R2 deletion tombstones. Product context: `docs/PRODUCT_SPEC.md` §6, §9–10, `docs/API_SPEC.md` §7–9, `docs/SECURITY_PRIVACY.md`, `docs/DECISION_LOG.md` (D-038, D-041, D-047), `GLOSSARY.md`.

## Terms

From `GLOSSARY.md`: Interview, Report, Career Profile, Target Level, Assessed Level, Mode, Comparable Interviews, Job Description, Resume, Document Version, Live Session. New: **Deletion Tombstone** (a minimal record that a data item was deleted, kept so a restored backup cannot resurrect it).

## Existing state

- `interviews`, `interview_turns`, `answer_evaluations`, `interview_reports`, `job_descriptions(+versions)`, `resumes(+versions)`, `ai_usage_ledger`, `audit_events`, `app_settings`, `developer_profile` exist. `interview_reports` has a row per ended path.
- `GET /api/v1/interviews` already returns all statuses newest-first; `GET /interviews/{id}`/room already renders ended transcripts and the report; `/interviews/new` redirects an open Interview.
- `IDocumentStorage` can presign, read, copy and delete; it cannot write a server-side object yet. `docs/database/schema.sql` already declares the planned `deletion_tombstones` shape.
- Interview FKs to JD/resume versions are `RESTRICT`; document versions used by an Interview have `used_at` set.

## Requirements

- **R1** One EF migration activates `deletion_tombstones` exactly as declared (`entity_type varchar(80)`, `entity_id varchar(160)`, `deleted_at`, `r2_ledger_key text NULL`, unique `(entity_type, entity_id)`), unchanged from the planned DDL. `IDocumentStorage` gains `Task WriteAsync(string key, byte[] content, string contentType, CancellationToken ct)`; the R2 implementation uses `PutObjectAsync`, the in-memory fake stores the bytes and exposes `FailWrites` (write failures) and `FailDeletes` (delete failures, by key or boolean) for the failure tests; every other `IDocumentStorage` implementation (including `BarrierStorage` in the resume tests) gains the method. `docs/database/schema.sql`/`DATABASE_SCHEMA.md` gain the table detail in §2/§5 and the tombstone-before-delete rule in §8; `InitialMigrationTests` gains the table.

- **R2** Deletion writes a tombstone **before** deleting rows, but **after all validation and rejection**:

  - Every deletion route first performs its existence/status/in-use/confirmation checks (R3–R5). A request that returns 404, 409 or 400 writes **no** tombstone row and **no** R2 object; only an accepted deletion writes the tombstone and then deletes rows.

  - The R2 object is the restore source (its `deletedAt`/key date drives the "after backup timestamp" replay); the DB row is the in-app/future-replay mirror, so neither is redundant.
  - Interview: `deletion-ledger/YYYY/MM/interviews/<id>.json`; Job Description: `deletion-ledger/YYYY/MM/job-descriptions/<id>.json`; Resume: `deletion-ledger/YYYY/MM/resumes/<id>.json`; all data: `deletion-ledger/YYYY/MM/all/<uuid>.json`. Each is `{ "entityType", "entityId", "deletedAt" }` with `entityType` one of `interview`, `job_description`, `resume`, `all`; the all-data entity id is the generated tombstone id. `WriteAsync` uses `application/json`.
  - The DB row (`deletion_tombstones`) is inserted in the same transaction as the deletes with `ON CONFLICT (entity_type, entity_id) DO NOTHING`, so a concurrent/replayed delete is idempotent; `r2_ledger_key` records the object key, and `entity_type` stores the same four fixed strings. The all-data id is generated in application code before the object key is built, and the `YYYY/MM` segment uses UTC.
  - Each accepted deletion also writes one id-only `audit_events` row (`interview.deleted`, `document.deleted`, `data.deleted`) with no names, text or object keys.
  - If the R2 write fails, nothing is deleted and the request returns 502 `DELETION_TOMBSTONE_FAILED` "Couldn't record the deletion. Try again."; the failure is logged as one fixed message without the exception payload or object key. A DB failure rolls the rows back and the orphan tombstone object is acceptable.
  - Tombstone rows survive data deletion (they are the deletion ledger).

- **R3** `DELETE /api/v1/interviews/{id}` deletes one Interview and its Turns/Evaluations/Reports (cascade). The lazy sweep runs first; only `ended`, `abandoned` or `expired` Interviews can be deleted; an open one is 409 `INTERVIEW_NOT_CLOSED` "Finish or abandon the interview first.". Versions that were only referenced by this Interview have their `used_at` cleared in the same transaction. The usage ledger and audit events are kept (no personal content; both are integrity records). Unknown id is 404 `INTERVIEW_NOT_FOUND`. Returns 204.

- **R4** `DELETE /api/v1/job-descriptions/{id}` and `DELETE /api/v1/resumes/{id}` delete the document and all its versions. A document is 409 `DOCUMENT_IN_USE` "This document is used by an interview." when **an existing Interview row references any of its versions** (the `used_at` marker is informational and does not by itself block deletion once that Interview is gone). Unknown id is the existing `*_NOT_FOUND` 404. Deletion purges `document_analysis_cache` rows matching the deleted versions' `kind` plus current `text_hash` (null hashes skipped); analyses of earlier edited text are not attributable and survive until the all-data delete, which clears the table. A Resume deletion deletes every version's R2 object **before** the DB rows commit; if any object delete fails, the request aborts with 502 `DELETION_STORAGE_FAILED` "Couldn't delete the files. Try again." and no rows are deleted (files already deleted stay gone; the already-written tombstone is an accepted orphan). If the DB transaction fails after the objects are gone, the rows stay and the files are unrecoverable; the response is the generic 500 and retrying the delete completes the row removal. Returns 204.

- **R5** `DELETE /api/v1/data` with body `{ "confirm": "DELETE" }` deletes all user data:

  - Interviews (cascade turns/evals/reports, including an open one; its `reserved` ledger rows are set `released` first), Job Descriptions, Resumes (plus all their R2 objects), every `document_analysis_cache` row, and resets the Developer Profile to empty (name/role/years/defaults null, the singleton row stays so the app keeps working) and `app_settings` to defaults (theme `system`, budget 1000, duration 30, consent cleared).
  - Keeps `ai_usage_ledger` (with reservations released), `audit_events`, `deletion_tombstones`, `data_protection_keys`, every `skill_catalog` row and career-profile reference data.
  - Writes the all-data R2 tombstone first (R2), then deletes every Resume version object (aborting with `DELETION_STORAGE_FAILED` if any fails, before rows are touched), then one DB transaction. Consent is cleared to `never` (all three consent columns null). A wrong/missing `confirm` is 400 `CONFIRMATION_REQUIRED` "Type DELETE to confirm." and writes nothing. Returns 204.

- **R6** History API: `GET /api/v1/interviews?status=all|ended|abandoned|expired&careerProfileKey=<key>` (default `all`) returns one row per Interview, newest by `createdAt`, sweep applied first, with `[{ id, status, careerProfileKey, careerProfileDisplayName, targetLevel, mode, channel, durationLimitMinutes, activeSeconds, closedAt, createdAt, updatedAt, reportStatus }]`. `reportStatus` is the latest report version's status, or null when the Interview has no report (abandoned/expired/open); the history renders null as "—". `closedAt = endedAt ?? abandonedAt ?? expiredAt` (null while open). A status must be one of the four values; `careerProfileDisplayName` comes from the Interview's snapshotted `career_profile_versions.display_name` (never the mutable profile row). The history filter's Career Profile options come from one **unfiltered** history fetch (independent of the active status filter), one option per `careerProfileKey` using the newest snapshotted `career_profile_versions.display_name`, so retired/renamed profiles stay selectable. An unknown status is a validation problem on `status` ("Use all, ended, abandoned or expired."); an unknown key is one on `careerProfileKey` ("Choose a career profile.").

- **R7** History web `/interviews`: every Interview newest-first with Career Profile, target level, mode, status, displayed date `closedAt ?? createdAt`, and report status; an "All / Ended / Abandoned / Expired" filter and an optional Career Profile filter; each row links to `/interviews/[id]`, which keeps its existing room actions (Resume/End/Abandon where applicable) and report. Dates render as `closedAt ?? createdAt` in `Asia/Manila`. The nav gets "Interviews" (`/interviews`), and `/interviews/new` keeps its redirect. No pagination in this piece.

- **R8** Every deletion route requires **re-authentication**, not just confirmation: the auth cookie's `issued_at` claim must be no older than 15 minutes, otherwise the request is 403 `REAUTH_REQUIRED` "Sign in again to continue." with nothing deleted/tombstoned. The web shows that message with a link to `/signin?returnUrl=<current>` on a destructive action.

  Deletion UI: a Delete action on a closed Interview's room and on Job Description/Resume detail pages, each with a confirmation dialog; Settings gains "Delete all data" with a dialog requiring the word DELETE. Destructive actions use fixed copy: the confirm button is "Delete", cancel is "Cancel", and the all-data dialog body is "This deletes every interview, job description, resume and profile setting. Type DELETE to confirm." They show the fixed error copy and never delete on cancel; a 404 after a confirmed delete is treated as success (the row is already gone); the all-data action calls `invalidateBootstrap()` and does a full page load (`window.location.assign("/")`) after success so the reset theme/consent apply. After the other deletes, the user returns to the list (`/interviews`, `/job-descriptions`, `/resumes`).

- **R9** Comparable Interviews: `GET /interviews/{id}/report` gains `comparable: [{ interviewId, endedAt, overall }]` — other **ended** Interviews with the same `career_profile_key`, `target_level` and `rubric_version`, `mode = interview`, excluding `ai_assessed` targets and the current Interview, newest 10 by `endedAt`, using the **latest completed report per Interview** (duplicate versions collapse), and only reports with `overall`. Learning Mode and AI-assessed Interviews never appear (D-038, D-041, D-047). The cohort is each Interview's **latest completed report** (an Interview whose newer retry failed still contributes its last completed overall), while the current report's section renders only when its latest status is `completed`. A Learning Mode or `ai_assessed` current report returns `comparable: []`; `comparable` is also `[]` unless the current report's latest status is `completed`. The ended report renders a short "Comparable interviews" list (date + overall) **only when the current report is `completed`**, with the caveat "Compared with N interviews using the same Career Profile, Target Level and rubric version." (singular "1 interview" when N is 1); empty shows nothing. `POST /report/retry` returns the same `comparable` because it shares `ReportView`. No chart and no trend calculation beyond the list.

- **R10** Privacy and safety: deleting never logs document text, file names or object keys; tombstone content carries ids only. All routes require sign-in; mutations require antiforgery. Deletion responses are 204 with no body.

- **R11** Docs: `docs/API_SPEC.md` §1 (pagination deferred), §2/§3 (bootstrap `profileComplete`/consent reset after all-data), §5/§6 (document DELETE routes), §7 (history filters/fields/closedAt, report shape gains `comparable`, deletion routes, errors), §9 (`DELETE /data` body), §11 (`INTERVIEW_NOT_CLOSED`, `DOCUMENT_IN_USE`, `CONFIRMATION_REQUIRED`, `REAUTH_REQUIRED`, `DELETION_TOMBSTONE_FAILED`, `DELETION_STORAGE_FAILED`), `DATABASE_SCHEMA.md` (§2 entity group, §5 relationships, §8 backup/deletion rule) / `schema.sql`, `SECURITY_PRIVACY.md` (`deletion-ledger/` rule, re-auth, R2-file deletion is not best-effort), `DEPLOYMENT_OPERATIONS.md` (typed `deletion-ledger/YYYY/MM/<type>/<id>.json` layout), `TECHNICAL_ARCHITECTURE.md` (history at `/interviews`, no separate History page), `GLOSSARY.md` (Deletion Tombstone). `API_SPEC.md` §4's `career-profiles/{key}/versions/{version}` route is marked deferred (not implemented in Phase 1).

- **R12** Tests:

  - Unit: tombstone JSON, comparable selection (same profile/level/rubric/mode; excludes learning/AI-assessed/current; newest 10; only overall).
  - Integration: migration table; **tombstone success** at the dated typed key with truthful JSON; **rejections write no tombstone**; every delete route 403 `REAUTH_REQUIRED`; repeated delete is idempotent; delete closed Interview cascades/audits/leaves ledger; deleting the Interview then its document succeeds; `two_interviews_share_a_version_then_one_is_deleted`; `deleting_the_last_reference_clears_used_at`; open Interview 409; unknown 404; JD/resume delete removes versions + R2 objects + matching cache rows, referenced document 409; `FailWrites` → interview/JD/resume/all-data tombstone 502; `FailDeletes` → resume/all-data object step 502 with rows kept; all-data resets settings/profile, deletes cache rows, keeps ledger/audit/tombstones/keys/catalogue, deletes R2 objects, releases an open Interview's reservations, wrong confirm 400; history unfiltered options/fields/closedAt/null-status/open rows/reportStatus/one row per retried interview/version display name; comparables collapse/gate/empty; 401/antiforgery.
  - Web: history list/filters/links; delete confirmations (cancel does nothing) for interview/document/all-data; comparable list render with sample-size caveat and hidden for Learning/AI-assessed.

## Decisions

- Tombstone is written to R2 before any row is deleted; a tombstone failure aborts the deletion. (default)
- Used documents cannot be deleted; the block is an existing Interview row referencing the version (`used_at` is informational). (default)
- Open Interviews cannot be deleted; finish/abandon first. (default)
- Usage ledger and audit events are retained on every deletion, including all-data. (default)
- All-data resets settings and empties the Developer Profile in place (keeps the singleton row); career-profile reference data stays. (default)
- History is one unfiltered-by-default list, no pagination. (default)
- Comparable list is computed at read time from stored reports, not persisted. (default)
- Learning Mode and AI-assessed Interviews are excluded from comparables (user, D-038/D-041/D-047).
- AI-assessed Interviews are excluded from trends (user, D-038).

## Out of scope

- Voice/Live history or deletion specifics beyond the stored rows.
- Backup/restore drill, 30-day lifecycle, tombstone replay automation (Phase 4).
- Data export UI.
- Proficiency, Qualifying Assessments, trend charts (Phase 3).
- Pagination/search beyond the filters above.
- A Career Profile version-browsing endpoint/UI (the history uses the snapshotted version name).
- Coding/Monaco.
