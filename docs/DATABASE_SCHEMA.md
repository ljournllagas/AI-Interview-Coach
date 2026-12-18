# Database Design

**Engine:** PostgreSQL on Neon | **ORM:** EF Core + Npgsql | **Schema version:** 2.0 | **Application spec:** 2.1.0

## 1. Design rules

- Single-user schema: no `Users`, `Tenants`, or repeated `user_id` foreign keys.
- Keep one singleton `developer_profile` and one singleton `app_settings` record.
- Model career profiles and competencies as versioned reference data; reference the exact profile and document versions on every interview and store the derived plan.
- Keep skill evidence and recommendations scoped to a career profile; never merge proficiency across profiles implicitly.
- Normalize core entities and lifecycle records.
- Use JSONB for versioned AI plan/evaluation/report payloads.
- Store timestamps as `timestamptz` in UTC.
- Store binary files in R2, not PostgreSQL.
- Keep JD and resume versions immutable after use by an interview.
- Evaluations are one row per Turn, upserted by `turn_id`; a re-evaluation replaces the row instead of adding a version. Reports are versioned per Interview and keep one `pending`/`completed`/`failed` row per attempt.

## 2. Entity groups

| Group | Tables | Purpose |
|---|---|---|
| App | `app_settings`, `developer_profile`, `data_protection_keys` | Single-user preferences and cookie key persistence |
| Career profiles | `career_profiles`, `career_profile_versions`, `career_competencies`, `profile_competencies`, `profile_competency_skills` | Versioned career paths, competency catalogues, rubric and skill mappings |
| Documents | `job_descriptions`, `job_description_versions`, `resumes`, `resume_versions`, `document_analysis_cache` | Reusable source material, immutable versions and cached analysis |
| Interview | `interviews`, `interview_turns`, `interview_transcript_segments` | Lifecycle state, hidden plan and turns; reservations are ledger rows |
| Evaluation | `answer_evaluations`, `interview_reports` | One upserted evaluation per answered Turn and versioned report attempts per ended Interview |
| Practice drills | `practice_drills` | Isolated re-answer attempts of graded Turns or Prep Brief likely questions, with one stored answer and normalized evaluation JSON |
| Prep briefs | `prep_briefs` | Saved job-specific preparation analyses generated from a Job Description version, optional Resume version and Progress evidence |
| Coding attempts | `coding_attempts` | Verified coding submissions and hidden-test result summaries for Coding Lab challenges, with nullable replaceable AI feedback columns |
| Skills | `skill_catalog`, `profile_competency_skills`, `skill_assessments`, `learning_recommendations`, `learning_recommendation_sources` | Skill catalogue and profile mappings, profile-scoped assessment history and deduplicated learning recommendations |
| Learning plan | `learning_plan_items` | Persisted per-profile learning plan membership; mastery, evidence and spaced-review dates are computed from existing persisted data |
| Cost | `ai_usage_ledger` | Monthly cap spend, reservations and actual provider usage |
| Operations | `audit_events`, `deletion_tombstones` | Minimal audit and deletion reconciliation |

`app_settings` keeps the singleton row: `monthly_budget_php numeric(10,2) NOT NULL DEFAULT 1000` (checked 500–1000) and `default_duration_minutes int NOT NULL DEFAULT 30` (checked to 15, 30, 45, 60, 90, 120). The monthly cap is read from that row; spend and reservations are computed from `ai_usage_ledger`, so no budget-period table exists.

`deletion_tombstones` is the deletion ledger: `entity_type` (`interview`, `job_description`, `resume`, `all`), `entity_id`, `deleted_at` and the mirrored `r2_ledger_key`, unique on `(entity_type, entity_id)` so a replayed delete is idempotent. Tombstone rows survive every data deletion.

## 3. Career profile data model

- `career_profiles` is the stable identity/catalogue row (e.g., `dotnet-backend-engineer`, `ai-engineer`).
- `career_profile_versions` stores immutable published configuration: question blueprint, rubric definition, rubric version, coding capabilities, and the content hash; it also copies the version's display name and description.
- `career_competencies` stores reusable competency identities; `profile_competencies` assigns them to a specific profile version with ordering, coverage weight, level expectations, and scenario seeds.
- `profile_competency_skills` maps reusable skills to a profile competency with a relevance weight, so published versions stay immutable.
- `interviews` requires both profile identity and the exact profile version (`career_profile_id`, `career_profile_version_id`, `profile_version_number`, `rubric_version`); a composite foreign key `(career_profile_version_id, career_profile_id)` to `career_profile_versions(id, career_profile_id)` ensures the version belongs to the named profile. The immutable document version FKs and the derived `plan jsonb` are the interview snapshot, so no duplicated profile/rubric snapshot is stored.
- `interview_turns` stores one question and its answer per row, ordered by `(interview_id, sequence)`, with the client `answer_id` idempotency key unique per interview when set.
- `interview_transcript_segments` stores ordered voice transcript pieces: `segment_id` unique per interview (`ux_interview_transcript_segments_interview_segment`), joins ordered by `(turn_index, direction, sequence)`, checked `turn_index`/`sequence` 1–1000, `direction` `input`/`output`, text 1–4000 chars, cascade-deleted with the interview. The four voice columns on `interviews` (`voice_prompt_version`, `live_model_id`, `voice_next_competency`, `voice_summary`) and three consent columns on `app_settings` (`voice_consent_at`, `voice_consent_version`, `voice_consent_withdrawn_at`) stay null for existing rows; no backfill (text-only history).
- `answer_evaluations` stores the hidden per-Turn evaluation: `judged_level` (`startingLevel`), the interview's `rubric_version`, the `scores jsonb` payload (dimensions, strengths, weaknesses, improved answer), the normalized `directive jsonb` (`type`, optional `competencyKey`/`note`), `model_id` and `prompt_version`. Re-evaluation upserts by `turn_id`, so a Turn has at most one row.
- `interview_reports` stores one row per generation attempt: `version` (first row is 1, retries use `max + 1`), `status` (`pending`/`completed`/`failed`), `report jsonb` once completed, `coverage_partial`, `assessed_level`, `model_id` and `prompt_version`. The latest version is the Interview's report.
- `coding_attempts` stores immutable Coding Lab test executions: `id`, `challenge_key varchar(80)`, `language varchar(20)` (check `csharp`/`python`), `career_profile_key varchar(80)`, `code text`, `status varchar(20)` (check `passed`/`failed`/`compile_error`/`runtime_error`/`timeout`), `passed_tests`/`total_tests` (check non-negative and passed <= total), `result jsonb` (status/tests/errors/timedOut, no nonce/code), nullable `feedback jsonb`, `feedback_prompt_version varchar(40)`, `feedback_model_id varchar(120)`, `feedback_at timestamptz` (feedback columns replaced on regeneration), `created_at`. Indexes `ix_coding_attempts_profile_created_at (career_profile_key, created_at DESC, id DESC)` and `ix_coding_attempts_challenge_profile_created_at (career_profile_key, challenge_key, created_at DESC, id DESC)`. Attempts are immutable except nullable feedback columns replaced on explicit review; no FK to profiles/Interviews/Progress, and `DELETE /data` deletes attempts with feedback.
- `prep_briefs` stores immutable job-specific Prep Brief generations: `id`, `job_description_version_id` (`ON DELETE CASCADE`), nullable `resume_version_id` (`ON DELETE CASCADE`), `career_profile_id` (`ON DELETE RESTRICT`), `input_hash char(64)`, `prompt_version varchar(40)`, `model_id varchar(120)`, `content jsonb` (normalized `{ summary, requirements, gaps, likelyQuestions, studyActions }`), `created_at` and `updated_at`. There is no unique constraint: each POST is an explicit generation attempt and reads select the newest matching row.
- `practice_drills` stores targeted re-answer attempts of graded Turns or Prep Brief likely questions: `id`, nullable `source_interview_id` and `source_turn_id` (`ON DELETE CASCADE`), nullable `source_prep_brief_id` (`ON DELETE CASCADE`) and `source_question_index`, `career_profile_id` and `career_profile_version_id` (composite FK to `career_profile_versions(id, career_profile_id)` `ON DELETE RESTRICT`), snapshotted `question`, `competency_key`, `question_type`, `target_level` (checked `junior`/`mid`/`senior`/`architect`/`ai_assessed`), `judged_level` (checked `junior`/`mid`/`senior`/`architect`), `status` (`ready`/`answered`/`evaluated`, default `ready`), nullable `answer_id`, `answer`, `answered_at`, `evaluation jsonb`, `model_id`, `prompt_version`, `evaluated_at`, and `created_at`/`updated_at`. Check `ck_practice_drills_source` requires exactly one source shape: Interview+Turn with null Prep Brief fields, or Prep Brief+question index with null Interview fields. It is not an Interview row: it has no relationship to `skill_assessments` and is never read by Interview list/report, Progress or comparable report queries; Prep Brief drills do not create Interview/reservation/Progress rows.
- `skill_assessments` stores append-only proficiency evidence scoped to `career_profile_id` and `skill_id` (both `ON DELETE RESTRICT`): `id`, nullable `interview_id` and `turn_id` (both `ON DELETE CASCADE`, null for manual rows), nullable `competency_key`, `source` (`ai`/`manual`), `proficiency` (`beginner`/`basic`/`intermediate`/`advanced`/`expert`), nullable `confidence` (`low`/`medium`/`high` when set), nullable `evidence`, nullable `explanation`, `assessed_at` and `created_at`. Check `ck_skill_assessments_shape` requires AI rows to have non-null `interview_id`, `turn_id`, `competency_key`, `confidence` and `evidence` with null `explanation`, and manual rows to have non-null `explanation` with `interview_id`, `turn_id`, `competency_key`, `confidence` and `evidence` all null. Unique partial index `ux_skill_assessments_turn_skill` on `(turn_id, skill_id) WHERE turn_id IS NOT NULL`; indexes on `(career_profile_id, skill_id, assessed_at DESC)` and `interview_id` plus `skill_id`. AI rows are replaced per Turn on re-evaluation; manual rows survive interview deletion.
- `learning_recommendations` stores one row per profile gap: `id`, `career_profile_id` (`ON DELETE RESTRICT`), `competency_key`, nullable `skill_id` (`ON DELETE SET NULL`), `dedupe_key char(64)` (SHA-256 of the canonical competency/skill/title key), `title varchar(160)`, `activity`, `rationale`, `recurrence_count int DEFAULT 1` (checked `>= 1`), `status varchar(20) DEFAULT 'active'` (checked `active`/`completed`), nullable `source_interview_id` and `last_source_interview_id` (`ON DELETE SET NULL`), `created_at`, `updated_at` and nullable `completed_at`. Unique `ux_learning_recommendations_profile_dedupe` on `(career_profile_id, dedupe_key)`; `ix_learning_recommendations_profile_status` on `(career_profile_id, status, recurrence_count DESC, updated_at DESC)`; indexes on `skill_id`, `source_interview_id` and `last_source_interview_id`.
- `learning_recommendation_sources` records which Interviews sourced each recommendation: composite primary key `(recommendation_id, interview_id)`, `created_at`, recommendation FK `ON DELETE CASCADE`, interview FK `ON DELETE CASCADE`, and index on `interview_id`. Recurrence counts distinct source Interviews; a repeated source row is a no-op.
- `learning_plan_items` stores per-profile saved plan membership: `id`, `career_profile_id` (`ON DELETE RESTRICT`), `competency_key varchar(120)`, `status varchar(20) DEFAULT 'active'` (checked `active`/`completed`), `created_at`, `updated_at` and nullable `completed_at`. Unique `ux_learning_plan_items_profile_competency` on `(career_profile_id, competency_key)` and index `ix_learning_plan_items_profile_status` on `(career_profile_id, status)`. Mastery state, evidence counts, scores, review due dates and suggested priorities are computed from interviews, evaluated practice drills, coding attempts and current profile skills rather than stored on the row; rows whose competency key is absent from the current published profile version are hidden from views and counts but remain stored.

The database enforces referential integrity and weight bounds. Application validation additionally ensures the published profile's competency weights total 1.0, validates rubric weights, prevents editing published versions, and blocks interview creation for planned/retired profiles.

## 4. Document data model

- `job_descriptions` holds `title` (`varchar(200)`, nullable — a null title shows as "Untitled job description"), `title_is_user_set`, `company` (`varchar(200)`, nullable), `status` (`active`/`archived`), `latest_version_number`, `created_at` and `updated_at`.
- `job_description_versions` holds the pasted `raw_text` and one row per version. `analysis` is nullable `jsonb`, `analysis_status` is one of `pending`, `completed`, `failed`, `consent_required`, and `analysis_edited` defaults to false. `text_hash` is the SHA-256 of the version's current text (`char(64)`, set on every text save; null only for a resume without completed extraction); `parser_version`, `prompt_version` and `model_id` record the cache key the analysis belongs to. `used_at` marks a version an interview references. Unique on `(job_description_id, version_number)`.
- `resumes` mirrors `job_descriptions` with a required `display_name` instead of a title.
- `resume_versions` adds the file record — `r2_object_key` (unique), `original_file_name`, `content_type` (`varchar(120)`), `file_size_bytes` (over 0), `file_hash` (`char(64)`) — plus `extracted_text` and `extraction_status`, which is only `completed` or `failed` because extraction finishes before the row is written; `extraction_error` (`varchar(40)`) holds the `NO_TEXT`/`TOO_LONG`/`UNREADABLE` code. `upload_id` is the `<uuid>` of the `incoming/<uuid>` key that created the version and is unique, so a replay is detected; copies made by copy-on-write have it null. Unique on `(resume_id, version_number)`.
- `document_analysis_cache` stores one analysis per cache key, with `kind` (`job_description`/`resume`), `edited` and nullable-free `analysis jsonb`. The key is the unique index `ux_document_analysis_cache_key` on `(kind, text_hash, parser_version, prompt_version, model_id)`; it is named explicitly because the default name exceeds 63 characters.
- Cache key parts: `text_hash` is the lowercase hex SHA-256 of the UTF-8 text; `parser_version` is `paste-1` for pasted job descriptions and `pdfpig-<x.y.z>` or `openxml-<x.y.z>` for resumes; `prompt_version` is `jd-analysis-2` or `resume-analysis-2`; `model_id` is the configured economy model.
- Object keys: uploads land under `incoming/<uuid>` and are copied to `resumes/<resumeId>/<versionId><ext>` on completion, so each version owns its file. A 1-day R2 lifecycle rule expires abandoned `incoming/` objects.

## 5. Important relationships

- A job description has many immutable versions.
- A resume has many immutable versions.
- An interview references the exact JD version, optional resume version, and exact career-profile version used.
- An interview stores its derived plan and lifecycle state on the `interviews` row; the referenced profile/rubric versions never change, so historical reads stay stable.
- Profile competencies map to reusable skills through explicit mappings.
- An interview has many turns; a turn may exist unanswered and its answer is stored on the same row.
- An answered turn has at most one evaluation, upserted by `turn_id`; a report belongs to the interview and gains a new version per retry attempt.
- A `practice_drill` references one source Interview and one source Turn; deleting either cascades to its drills, and `DELETE /data` removes them through the Interview cascade. Drills are isolated from reports, comparable trends, learning recommendations, Proficiency evidence and budget reservations.
- A `prep_brief` references one exact Job Description version, an optional exact Resume version and one Career Profile; deleting a Job Description or Resume (or its version) cascades to its Prep Briefs, and `DELETE /data` removes them through those document cascades. Prep Briefs are isolated from Interviews, Reports, Progress and learning recommendations.
- A turn's AI skill assessments cascade with the turn and interview; manual skill assessments belong only to the profile and skill and survive interview deletion. Deleting an interview cascades its `learning_recommendation_sources` rows and sets a recommendation's `source_interview_id`/`last_source_interview_id` to null while keeping its text. `DELETE /data` explicitly deletes all skill assessments, recommendation sources, recommendations and learning plan items while keeping the skill catalogue and career-profile rows.
- AI usage ledger rows link to an interview through the `interview:<id>:` operation-id prefix rather than a column, and also record document analysis and other AI operations.
- The interview's budget reservation is one `ai_usage_ledger` row per interview (`operation_id = 'interview:<id>:reservation'`, `task_alias = 'interview.reservation'`, `reservation_status = 'reserved'`), referenced by `interviews.reservation_ledger_entry_id` (`ON DELETE SET NULL`). Pause/interrupt/abandon/expiry set it to `released` with `actual_cost_php`/`reconciled_at`; resume re-reserves the same row over the remaining minutes; complete sets it to `reconciled`. No second reservation row is inserted.
- A `deletion_tombstones` row is written before the deleted item's rows are removed and is never deleted with them; its `r2_ledger_key` points at the `deletion-ledger/YYYY/MM/<segment>/<id>.json` object a restore replays. The table has no foreign keys, so it holds ids for rows that no longer exist.

## 6. Indexing

- Enforce one open interview with the partial unique index `ux_interviews_one_open` on `interviews ((true)) WHERE status IN ('ready','active','paused','interrupted')`.
- Index turns uniquely by `(interview_id, sequence)` and, where set, by `(interview_id, answer_id)`; that second index is partial (`answer_id IS NOT NULL`).
- Index evaluations uniquely by `turn_id` (one row per Turn, re-evaluation upserts) and reports uniquely by `(interview_id, version)`.
- Index `practice_drills` on `source_interview_id`, `source_turn_id` and `source_prep_brief_id` (plus the composite FK index on `(career_profile_version_id, career_profile_id)`). Deleting a Prep Brief cascades to its drills, and deleting a Job Description or Resume version cascades through Prep Briefs to their drills.
- Index `coding_attempts` with `ix_coding_attempts_profile_created_at` and `ix_coding_attempts_challenge_profile_created_at`; Prep Brief evidence reads latest 3 attempts per profile and previousAttempt reads latest other attempt per profile/challenge.
- Index `prep_briefs` with `ix_prep_briefs_job_description_version_id`, `ix_prep_briefs_resume_version_id`, `ix_prep_briefs_career_profile_id`, and composite lookup index `ix_prep_briefs_lookup` on `(job_description_version_id, career_profile_id, input_hash)`.
- Index skill assessments uniquely by `(turn_id, skill_id) WHERE turn_id IS NOT NULL` (one AI row per Turn skill), and by `(career_profile_id, skill_id, assessed_at DESC)`, `interview_id` and `skill_id`.
- Enforce one learning recommendation per `(career_profile_id, dedupe_key)` with unique index `ux_learning_recommendations_profile_dedupe`, and prioritize active lists with `(career_profile_id, status, recurrence_count DESC, updated_at DESC)`. `learning_recommendation_sources` is keyed by its composite primary key `(recommendation_id, interview_id)` with an index on `interview_id`.
- Enforce one learning plan item per `(career_profile_id, competency_key)` with unique index `ux_learning_plan_items_profile_competency` and index `ix_learning_plan_items_profile_status` on `(career_profile_id, status)`.
- Index profile versions uniquely by `(career_profile_id, version_number)` and profile competencies by `(career_profile_version_id, sort_order)`.
- Index AI usage by `created_at`; reservation rows are found by `reservation_status` and their `interview:<id>:` operation-id prefix.
- Use unique constraints for R2 object keys, version numbers, operation idempotency keys, and the single open interview.
- Add PostgreSQL full-text/trigram search only when actual search needs justify it; do not add extra search infrastructure.

## 7. Migration approach

EF Core migrations are the source of truth. `database/schema.sql` is a reviewable baseline reference for the initial schema, not a second independent migration mechanism. Use expand/contract changes and verify migrations against a Neon development branch before production deployment.

## 8. Backup and deletion behavior

Weekly `pg_dump` backups are stored in R2 under `backups/postgres/` for 30 days. Deletion tombstones are stored separately under `deletion-ledger/` (`deletion-ledger/YYYY/MM/<segment>/<id>.json`, UTC, segment one of `interviews`, `job-descriptions`, `resumes`, `all`). After a restore, replay tombstones before reopening the application so records deleted after the backup are not resurrected.

A deletion writes its tombstone before it deletes rows, but only after every existence, status, in-use and confirmation check passes: a rejected request (404/409/400) writes no R2 object and no row. Deleting data never deletes its tombstones — they are the ledger the replay reads.
