# Database Design

**Engine:** PostgreSQL on Neon | **ORM:** EF Core + Npgsql | **Schema version:** 1.2 | **Application spec:** 2.1.0

## 1. Design rules

- Single-user schema: no `Users`, `Tenants`, or repeated `user_id` foreign keys.
- Keep one singleton `developer_profile` and one singleton `app_settings` record.
- Model career profiles and competencies as versioned reference data; snapshot the resolved profile configuration on every interview.
- Keep skill evidence and recommendations scoped to a career profile; never merge proficiency across profiles implicitly.
- Normalize core entities and lifecycle records.
- Use JSONB for versioned AI plan/evaluation/report payloads.
- Store timestamps as `timestamptz` in UTC.
- Store binary files in R2, not PostgreSQL.
- Keep JD and resume versions immutable after use by an interview.
- Preserve old evaluation versions; re-evaluation creates a new record.

## 2. Entity groups

| Group | Tables | Purpose |
|---|---|---|
| App | `app_settings`, `developer_profile`, `data_protection_keys` | Single-user preferences and cookie key persistence |
| Career profiles | `career_profiles`, `career_profile_versions`, `career_competencies`, `profile_competencies`, `profile_competency_skills` | Versioned career paths, competency catalogues, rubric and skill mappings |
| Documents | `job_descriptions`, `job_description_versions`, `resumes`, `resume_versions`, `document_analysis_cache` | Reusable source material, immutable versions and cached analysis |
| Interview | `interview_sessions`, `interview_plans`, `interview_questions`, `interview_answers` | Session state, hidden plan, questions, transcript/answers |
| Evaluation | `answer_evaluations`, `session_reports` | Evidence-backed answer and session assessment |
| Skills | `skill_catalog`, `skill_assessments`, `learning_recommendations` | Profile-scoped proficiency history and focused practice |
| Cost | `ai_budget_periods`, `ai_usage_ledger` | Monthly cap, reservations, actual provider usage |
| Operations | `audit_events`, `deletion_tombstones` | Minimal audit and deletion reconciliation |

## 3. Career profile data model

- `career_profiles` is the stable identity/catalogue row (e.g., `dotnet-backend-engineer`, `ai-engineer`).
- `career_profile_versions` stores immutable published configuration: question blueprint, rubric definition, rubric version, coding capabilities, and the content hash; it also copies the version's display name and description.
- `career_competencies` stores reusable competency identities; `profile_competencies` assigns them to a specific profile version with ordering, coverage weight, level expectations, and scenario seeds.
- `profile_competency_skills` maps reusable skills to a profile competency with a relevance weight, so published versions stay immutable.
- `interview_sessions` requires both profile identity and profile version, plus a JSONB `profile_snapshot`. A composite foreign key ensures the selected version belongs to the selected profile.
- `skill_assessments` and `learning_recommendations` carry `career_profile_id`; competency attribution is retained when known.

The database enforces referential integrity and weight bounds. Application validation additionally ensures the published profile's competency weights total 1.0, validates rubric weights, prevents editing published versions, and blocks session creation for planned/retired profiles.

## 4. Document data model

- `job_descriptions` holds `title` (`varchar(200)`, nullable — a null title shows as "Untitled job description"), `title_is_user_set`, `company` (`varchar(200)`, nullable), `status` (`active`/`archived`), `latest_version_number`, `created_at` and `updated_at`.
- `job_description_versions` holds the pasted `raw_text` and one row per version. `analysis` is nullable `jsonb`, `analysis_status` is one of `pending`, `completed`, `failed`, `consent_required`, and `analysis_edited` defaults to false. `text_hash` is the SHA-256 of the version's current text (`char(64)`, set on every text save; null only for a resume without completed extraction); `parser_version`, `prompt_version` and `model_id` record the cache key the analysis belongs to. `used_at` marks a version an interview references. Unique on `(job_description_id, version_number)`.
- `resumes` mirrors `job_descriptions` with a required `display_name` instead of a title.
- `resume_versions` adds the file record — `r2_object_key` (unique), `original_file_name`, `content_type` (`varchar(120)`), `file_size_bytes` (over 0), `file_hash` (`char(64)`) — plus `extracted_text` and `extraction_status`, which is only `completed` or `failed` because extraction finishes before the row is written; `extraction_error` (`varchar(40)`) holds the `NO_TEXT`/`TOO_LONG`/`UNREADABLE` code. `upload_id` is the `<uuid>` of the `incoming/<uuid>` key that created the version and is unique, so a replay is detected; copies made by copy-on-write have it null. Unique on `(resume_id, version_number)`.
- `document_analysis_cache` stores one analysis per cache key, with `kind` (`job_description`/`resume`), `edited` and nullable-free `analysis jsonb`. The key is the unique index `ux_document_analysis_cache_key` on `(kind, text_hash, parser_version, prompt_version, model_id)`; it is named explicitly because the default name exceeds 63 characters.
- Cache key parts: `text_hash` is the lowercase hex SHA-256 of the UTF-8 text; `parser_version` is `paste-1` for pasted job descriptions and `pdfpig-<x.y.z>` or `openxml-<x.y.z>` for resumes; `prompt_version` is `jd-analysis-1` or `resume-analysis-1`; `model_id` is the configured economy model.
- Object keys: uploads land under `incoming/<uuid>` and are copied to `resumes/<resumeId>/<versionId><ext>` on completion, so each version owns its file. A 1-day R2 lifecycle rule expires abandoned `incoming/` objects.

## 5. Important relationships

- A job description has many immutable versions.
- A resume has many immutable versions.
- An interview references the exact JD version, optional resume version, and exact career-profile version used.
- An interview plan stores a full profile/competency/rubric snapshot so historical reports remain stable after catalogue updates.
- Profile competencies map to reusable skills through explicit mappings. Skill assessments and learning recommendations retain the originating profile and competency.
- An interview has one hidden plan, many questions, many answers, and multiple evaluation/report versions.
- A question can have follow-up questions through `parent_question_id`.
- An answer can have multiple evaluations over time.
- Skill assessments reference the source interview and evaluation evidence.
- AI usage ledger rows can be linked to an interview but also record document analysis and other AI operations.

## 6. Indexing

- Index interview session by `started_at DESC`, `status`, and `resume_until`.
- Index questions by `(session_id, sequence_no)`.
- Index answers by `(question_id, created_at)` and `(session_id, sequence_no)`.
- Index evaluations by `answer_id, created_at DESC`.
- Index skill assessments by `(career_profile_id, skill_id, assessed_at DESC)`.
- Index profile versions uniquely by `(career_profile_id, version_number)` and profile competencies by `(career_profile_version_id, sort_order)`.
- Index AI usage by `(period_start, created_at)` and `session_id`.
- Use unique constraints for R2 object keys, version numbers, operation idempotency keys, and one budget period per month.
- Add PostgreSQL full-text/trigram search only when actual search needs justify it; do not add extra search infrastructure.

## 7. Migration approach

EF Core migrations are the source of truth. `database/schema.sql` is a reviewable baseline reference for the initial schema, not a second independent migration mechanism. Use expand/contract changes and verify migrations against a Neon development branch before production deployment.

## 8. Backup and deletion behavior

Weekly `pg_dump` backups are stored in R2 under `backups/postgres/` for 30 days. Deletion tombstones are stored separately under `deletion-ledger/`. After a restore, replay tombstones before reopening the application so records deleted after the backup are not resurrected.
