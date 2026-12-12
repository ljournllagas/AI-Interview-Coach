# Phase 1 · Piece 6 — History, Deletion and Comparable Interviews

**Tier:** Full · **Status:** draft · **Branch:** phase-1-history-deletion (from main)

Final Phase 1 piece, building on pieces 1–5 on `main`. Adds interview history, transcript/report access from it, Comparable Interviews in the report, deletion of an Interview, Job Description, Resume or all data, and R2 deletion tombstones. Product context: `docs/PRODUCT_SPEC.md` §7–9, `docs/SECURITY_PRIVACY.md`, `docs/DECISION_LOG.md` (D-038, D-041, D-047), `GLOSSARY.md`.

## Terms

From `GLOSSARY.md`: Interview, Report, Career Profile, Target Level, Assessed Level, Mode, Comparable Interviews, Job Description, Resume, Document Version, Live Session. New: **Deletion Tombstone** (a minimal record that a data item was deleted, kept so a restored backup cannot resurrect it).

## Existing state

- `interviews`, `interview_turns`, `answer_evaluations`, `interview_reports`, `job_descriptions(+versions)`, `resumes(+versions)`, `ai_usage_ledger`, `audit_events`, `app_settings`, `developer_profile` exist. `interview_reports` has a row per ended path.
- `GET /api/v1/interviews` already returns all statuses newest-first; `GET /interviews/{id}`/room already renders ended transcripts and the report; `/interviews/new` redirects an open Interview.
- `IDocumentStorage` can presign, read, copy and delete; it cannot write a server-side object yet. `docs/database/schema.sql` already declares the planned `deletion_tombstones` shape.
- Interview FKs to JD/resume versions are `RESTRICT`; document versions used by an Interview have `used_at` set.

## Requirements

- **R1** One EF migration activates `deletion_tombstones` exactly as declared (`entity_type varchar(80)`, `entity_id varchar(160)`, `deleted_at`, `r2_ledger_key text NULL`, unique `(entity_type, entity_id)`), unchanged from the planned DDL. `IDocumentStorage` gains `Task WriteAsync(string key, byte[] content, string contentType, CancellationToken ct)`; the R2 implementation uses `PutObjectAsync`, the in-memory fake stores the bytes. `docs/database/schema.sql`/`DATABASE_SCHEMA.md` lose the "planned" note; `InitialMigrationTests` gains the table.

- **R2** Deletion writes a tombstone **before** deleting rows:

  - Interview: `tombstones/interviews/<id>.json`; Job Description: `tombstones/job-descriptions/<id>.json`; Resume: `tombstones/resumes/<id>.json`; all data: `tombstones/all/<uuid>.json`. Each is `{ "entityType", "entityId", "deletedAt" }` (the all-data entity id is the generated tombstone id).
  - The DB row (`deletion_tombstones`) is inserted in the same transaction as the deletes; `r2_ledger_key` records the object key.
  - If the R2 write fails, nothing is deleted and the request returns 502 `DELETION_TOMBSTONE_FAILED` "Couldn't record the deletion. Try again."; a DB failure rolls the rows back and the orphan tombstone object is acceptable.
  - Tombstone rows survive data deletion (they are the deletion ledger).

- **R3** `DELETE /api/v1/interviews/{id}` deletes one Interview and its Turns/Evaluations/Reports (cascade). Only `ended`, `abandoned` or `expired` Interviews can be deleted; an open one is 409 `INTERVIEW_NOT_CLOSED` "Finish or abandon the interview first.". The usage ledger and audit events are kept (no personal content; both are integrity records). Unknown id is 404 `INTERVIEW_NOT_FOUND`. Returns 204.

- **R4** `DELETE /api/v1/job-descriptions/{id}` and `DELETE /api/v1/resumes/{id}` delete the document and all its versions. A document any version of which an Interview references (`used_at` set) is 409 `DOCUMENT_IN_USE` "This document is used by an interview.". Unknown id is the existing `*_NOT_FOUND` 404. A Resume deletion also deletes every version's R2 object after the rows commit (best effort; failures are ignored — the tombstone prevents resurrection). Returns 204.

- **R5** `DELETE /api/v1/data` with body `{ "confirm": "DELETE" }` deletes all user data:

  - Interviews (cascade turns/evals/reports), Job Descriptions, Resumes (plus all their R2 objects), the Developer Profile, and resets `app_settings` to defaults (theme `system`, budget 1000, duration 30, consent cleared).
  - Keeps `ai_usage_ledger`, `audit_events`, `deletion_tombstones` and career-profile reference data.
  - Writes the all-data R2 tombstone first (R2), then one DB transaction; R2 version objects are deleted best-effort after commit. A wrong/missing `confirm` is 400 `CONFIRMATION_REQUIRED` "Type DELETE to confirm.". Returns 204.

- **R6** History API: `GET /api/v1/interviews?status=all|ended|abandoned|expired&careerProfileKey=<key>` (default `all`) returns `[{ id, status, careerProfileKey, targetLevel, mode, durationLimitMinutes, activeSeconds, endedAt, createdAt, reportStatus }]`, newest by `createdAt`, sweep applied first. `reportStatus` is the latest report status or null. Unknown status/careerProfileKey is a validation problem.

- **R7** History web `/interviews`: every Interview newest-first with Career Profile, target level, mode, status, date and report status; an "All / Ended / Abandoned / Expired" filter and an optional Career Profile filter; each row links to `/interviews/[id]` (existing read-only room/report). The nav gets "Interviews" (`/interviews`), and `/interviews/new` keeps its redirect. No pagination in this piece.

- **R8** Deletion UI: a Delete action on a closed Interview's room and on Job Description/Resume detail pages, each with a confirmation dialog; Settings gains "Delete all data" with a dialog requiring the word DELETE. Destructive actions show the fixed error copy and never delete on cancel. After a delete, the user returns to the list (`/interviews`, `/job-descriptions`, `/resumes`) or `/` for all-data.

- **R9** Comparable Interviews: `GET /interviews/{id}/report` gains `comparable: [{ interviewId, endedAt, overall }]` — other **ended** Interviews with the same `career_profile_key`, `target_level` and `rubric_version`, `mode = interview`, excluding `ai_assessed` targets and the current Interview, newest 10, only reports with `overall`. Learning Mode and AI-assessed Interviews never appear (D-038, D-041, D-047). The ended report renders a short "Comparable interviews" list (date + overall); empty shows nothing. No chart and no trend calculation beyond the list.

- **R10** Privacy and safety: deleting never logs document text, file names or object keys; tombstone content carries ids only. All routes require sign-in; mutations require antiforgery. Deletion responses are 204 with no body.

- **R11** Docs: `docs/API_SPEC.md` §7 (history filters/fields, deletion routes, errors), §9 (`DELETE /data` body), §11 (`INTERVIEW_NOT_CLOSED`, `DOCUMENT_IN_USE`, `CONFIRMATION_REQUIRED`, `DELETION_TOMBSTONE_FAILED`), `DATABASE_SCHEMA.md`/`schema.sql` (active tombstones), `SECURITY_PRIVACY.md` (tombstone-before-delete rule), `GLOSSARY.md` (Deletion Tombstone).

- **R12** Tests:

  - Unit: tombstone JSON, comparable selection (same profile/level/rubric/mode; excludes learning/AI-assessed/current; newest 10; only overall).
  - Integration: migration table; delete closed Interview cascades and leaves ledger/audit; open Interview 409; unknown 404; JD/resume delete removes versions + R2 objects, used document 409, missing tombstone 502 with nothing deleted; all-data resets settings/profile, keeps ledger/audit/tombstones, deletes R2 objects, wrong confirm 400; history filters/fields/reportStatus; comparable in report; 401/antiforgery for every route.
  - Web: history list/filters/links; delete confirmations (cancel does nothing) for interview/document/all-data; comparable list render.

## Decisions

- Tombstone is written to R2 before any row is deleted; a tombstone failure aborts the deletion. (default)
- Used documents cannot be deleted; used versions are detected by `used_at`. (default)
- Open Interviews cannot be deleted; finish/abandon first. (default)
- Usage ledger and audit events are retained on every deletion, including all-data. (default)
- All-data resets settings and deletes the Developer Profile; career-profile reference data stays. (default)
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
- Coding/Monaco.
