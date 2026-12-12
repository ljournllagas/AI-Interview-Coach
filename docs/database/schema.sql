-- Reference baseline for PostgreSQL. EF Core migrations remain the source of truth.
CREATE TABLE app_settings (
  id smallint PRIMARY KEY CHECK (id = 1),
  theme_preference varchar(10) NOT NULL DEFAULT 'system' CHECK (theme_preference IN ('light','dark','system')),
  voice_preference jsonb NOT NULL DEFAULT '{}'::jsonb,
  monthly_budget_php numeric(10,2) NOT NULL DEFAULT 1000 CHECK (monthly_budget_php BETWEEN 500 AND 1000),
  default_duration_minutes int NOT NULL DEFAULT 30 CHECK (default_duration_minutes IN (15,30,45,60,90,120)),
  ai_consent_at timestamptz NULL,
  ai_consent_version varchar(40) NULL,
  updated_at timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE developer_profile (
  id smallint PRIMARY KEY CHECK (id = 1),
  display_name varchar(120) NULL,
  "current_role" varchar(160) NULL,
  years_experience numeric(4,1) NULL,
  target_level varchar(20) NULL CHECK (target_level IN ('junior','mid','senior','architect','ai_assessed')),
  technology_profile jsonb NOT NULL DEFAULT '{}'::jsonb,
  goals jsonb NOT NULL DEFAULT '[]'::jsonb,
  updated_at timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE data_protection_keys (
  id varchar(200) PRIMARY KEY,
  friendly_name text NULL,
  xml text NOT NULL
);

CREATE TABLE job_descriptions (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  title varchar(200) NULL,
  title_is_user_set boolean NOT NULL DEFAULT false,
  company varchar(200) NULL,
  status varchar(20) NOT NULL DEFAULT 'active' CHECK (status IN ('active','archived')),
  latest_version_number int NOT NULL DEFAULT 1,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL
);

CREATE TABLE job_description_versions (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  job_description_id uuid NOT NULL REFERENCES job_descriptions(id) ON DELETE CASCADE,
  version_number int NOT NULL,
  raw_text text NOT NULL,
  analysis jsonb NULL,
  analysis_status varchar(20) NOT NULL CHECK (analysis_status IN ('pending','completed','failed','consent_required')),
  analysis_edited boolean NOT NULL DEFAULT false,
  text_hash char(64) NULL,
  parser_version varchar(40) NULL,
  prompt_version varchar(40) NULL,
  model_id varchar(120) NULL,
  used_at timestamptz NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL,
  UNIQUE(job_description_id, version_number)
);

CREATE TABLE resumes (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  display_name varchar(200) NOT NULL,
  status varchar(20) NOT NULL DEFAULT 'active' CHECK (status IN ('active','archived')),
  latest_version_number int NOT NULL DEFAULT 1,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL
);

CREATE TABLE resume_versions (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  resume_id uuid NOT NULL REFERENCES resumes(id) ON DELETE CASCADE,
  version_number int NOT NULL,
  r2_object_key text NOT NULL UNIQUE,
  original_file_name text NOT NULL,
  content_type varchar(120) NOT NULL,
  file_size_bytes bigint NOT NULL CHECK (file_size_bytes > 0),
  file_hash char(64) NOT NULL,
  extracted_text text NULL,
  analysis jsonb NULL,
  analysis_status varchar(20) NOT NULL CHECK (analysis_status IN ('pending','completed','failed','consent_required')),
  analysis_edited boolean NOT NULL DEFAULT false,
  text_hash char(64) NULL,
  parser_version varchar(40) NULL,
  prompt_version varchar(40) NULL,
  model_id varchar(120) NULL,
  extraction_status varchar(20) NOT NULL CHECK (extraction_status IN ('completed','failed')),
  extraction_error varchar(40) NULL,
  upload_id uuid NULL UNIQUE,
  used_at timestamptz NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL,
  UNIQUE(resume_id, version_number)
);

CREATE TABLE document_analysis_cache (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  kind varchar(20) NOT NULL CHECK (kind IN ('job_description','resume')),
  text_hash char(64) NOT NULL,
  parser_version varchar(40) NOT NULL,
  prompt_version varchar(40) NOT NULL,
  model_id varchar(120) NOT NULL,
  analysis jsonb NOT NULL,
  edited boolean NOT NULL DEFAULT false,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL
);
CREATE UNIQUE INDEX ux_document_analysis_cache_key
  ON document_analysis_cache(kind, text_hash, parser_version, prompt_version, model_id);


-- Versioned, data-driven career profiles. EF Core migrations remain authoritative.
CREATE TABLE career_profiles (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  profile_key varchar(80) NOT NULL UNIQUE,
  display_name varchar(160) NOT NULL,
  description text NOT NULL,
  lifecycle_status varchar(20) NOT NULL CHECK (lifecycle_status IN ('planned','active','retired')),
  current_version_number int NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE career_profile_versions (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  career_profile_id uuid NOT NULL REFERENCES career_profiles(id) ON DELETE RESTRICT,
  version_number int NOT NULL,
  status varchar(20) NOT NULL CHECK (status IN ('published','retired')),
  display_name varchar(160) NOT NULL,
  description text NOT NULL,
  question_blueprint jsonb NOT NULL,
  rubric_definition jsonb NOT NULL,
  rubric_version varchar(40) NOT NULL,
  coding_capabilities jsonb NOT NULL,
  change_notes text NULL,
  content_hash varchar(64) NOT NULL,
  published_at timestamptz NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  UNIQUE(career_profile_id, version_number),
  UNIQUE(id, career_profile_id)
);

CREATE TABLE career_competencies (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  competency_key varchar(120) NOT NULL UNIQUE,
  display_name varchar(160) NOT NULL,
  category varchar(120) NOT NULL,
  description text NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE profile_competencies (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  career_profile_version_id uuid NOT NULL REFERENCES career_profile_versions(id) ON DELETE RESTRICT,
  competency_id uuid NOT NULL REFERENCES career_competencies(id) ON DELETE RESTRICT,
  sort_order int NOT NULL,
  coverage_weight numeric(6,5) NOT NULL CHECK (coverage_weight >= 0 AND coverage_weight <= 1),
  level_expectations jsonb NOT NULL,
  scenario_seeds jsonb NOT NULL,
  UNIQUE(career_profile_version_id, competency_id)
);
CREATE INDEX ix_profile_competencies_order ON profile_competencies(career_profile_version_id, sort_order);


-- Interview lifecycle. One Interview row holds the lifecycle state, the hidden plan JSON
-- and the budget reservation; a Turn is one question plus its answer. AI usage rows
-- link to an Interview through the `interview:<id>:` operation-id prefix, not a column.
CREATE TABLE interviews (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  status varchar(20) NOT NULL DEFAULT 'ready' CHECK (status IN ('ready','active','paused','interrupted','expired','ended','abandoned')),
  paused_reason varchar(20) NULL CHECK (paused_reason IN ('budget')),
  career_profile_key varchar(100) NOT NULL,
  career_profile_id uuid NOT NULL,
  career_profile_version_id uuid NOT NULL,
  profile_version_number int NOT NULL,
  rubric_version varchar(40) NOT NULL,
  job_description_version_id uuid NULL REFERENCES job_description_versions(id) ON DELETE RESTRICT,
  resume_version_id uuid NULL REFERENCES resume_versions(id) ON DELETE RESTRICT,
  mode varchar(20) NOT NULL CHECK (mode IN ('interview','learning')),
  channel varchar(20) NOT NULL CHECK (channel IN ('text','voice')),
  target_level varchar(20) NOT NULL CHECK (target_level IN ('junior','mid','senior','architect','ai_assessed')),
  starting_level varchar(20) NOT NULL CHECK (starting_level IN ('junior','mid','senior','architect')),
  target_role_title varchar(200) NOT NULL,
  duration_limit_minutes int NOT NULL CHECK (duration_limit_minutes IN (15,30,45,60,90,120)),
  plan jsonb NOT NULL,
  active_seconds int NOT NULL DEFAULT 0 CHECK (active_seconds >= 0),
  reservation_spend_baseline_php numeric(12,4) NOT NULL DEFAULT 0,
  last_seen_at timestamptz NULL,
  last_checkpoint_at timestamptz NOT NULL,
  reservation_ledger_entry_id uuid NULL,
  started_at timestamptz NULL,
  ended_at timestamptz NULL,
  abandoned_at timestamptz NULL,
  expired_at timestamptz NULL,
  created_at timestamptz NOT NULL,
  updated_at timestamptz NOT NULL,
  FOREIGN KEY (career_profile_version_id, career_profile_id) REFERENCES career_profile_versions(id, career_profile_id) ON DELETE RESTRICT
);

-- One open Interview at a time (D-040). The constant expression admits a single row.
CREATE UNIQUE INDEX ux_interviews_one_open ON interviews ((true))
  WHERE status IN ('ready','active','paused','interrupted');

CREATE TABLE interview_turns (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  interview_id uuid NOT NULL REFERENCES interviews(id) ON DELETE CASCADE,
  sequence int NOT NULL,
  question text NOT NULL,
  answer text NULL,
  competency_key varchar(120) NOT NULL,
  is_follow_up boolean NOT NULL DEFAULT false,
  question_type varchar(40) NOT NULL,
  answer_id uuid NULL,
  created_at timestamptz NOT NULL,
  answered_at timestamptz NULL,
  UNIQUE(interview_id, sequence)
);
CREATE UNIQUE INDEX ix_interview_turns_interview_id_answer_id
  ON interview_turns(interview_id, answer_id) WHERE answer_id IS NOT NULL;
CREATE TABLE skill_catalog (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  skill_key varchar(120) NOT NULL UNIQUE,
  display_name varchar(160) NOT NULL,
  category varchar(120) NOT NULL,
  origin varchar(20) NOT NULL CHECK (origin IN ('predefined','ai_discovered','user_added')),
  status varchar(20) NOT NULL DEFAULT 'active' CHECK (status IN ('active','merged','archived')),
  created_at timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE profile_competency_skills (
  profile_competency_id uuid NOT NULL REFERENCES profile_competencies(id) ON DELETE CASCADE,
  skill_id uuid NOT NULL REFERENCES skill_catalog(id) ON DELETE RESTRICT,
  relevance_weight numeric(6,5) NOT NULL CHECK (relevance_weight >= 0 AND relevance_weight <= 1),
  PRIMARY KEY (profile_competency_id, skill_id)
);

-- skill_assessments and learning_recommendations return with Phase 3, and
-- answer_evaluations/session_reports return with pieces 5-6 against interview_turns/interviews.

CREATE TABLE ai_usage_ledger (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  operation_id varchar(160) NOT NULL UNIQUE,
  task_alias varchar(80) NOT NULL,

  provider varchar(40) NOT NULL DEFAULT 'google_gemini',
  model_id varchar(120) NOT NULL,
  input_tokens bigint NOT NULL DEFAULT 0,
  output_tokens bigint NOT NULL DEFAULT 0,
  input_audio_seconds numeric(14,3) NOT NULL DEFAULT 0,
  output_audio_seconds numeric(14,3) NOT NULL DEFAULT 0,
  thinking_tokens bigint NOT NULL DEFAULT 0,
  estimated_cost_usd numeric(14,8) NOT NULL DEFAULT 0,
  actual_cost_usd numeric(14,8) NULL,
  fx_php_per_usd numeric(10,4) NOT NULL,
  estimated_cost_php numeric(12,4) NOT NULL DEFAULT 0,
  actual_cost_php numeric(12,4) NULL,
  reservation_status varchar(20) NOT NULL CHECK (reservation_status IN ('reserved','reconciled','released','failed')),
  usage_metadata jsonb NOT NULL DEFAULT '{}'::jsonb,
  created_at timestamptz NOT NULL DEFAULT now(),
  reconciled_at timestamptz NULL
);
CREATE INDEX ix_ai_usage_period ON ai_usage_ledger(created_at);

-- Reservation/turn rows link to an Interview through the operation-id prefix
-- `interview:<id>:` (`interview:<id>:reservation`, `interview:<id>:turn:<sequence>:gen|fix:<hex>`).
ALTER TABLE interviews
  ADD CONSTRAINT fk_interviews_ai_usage_ledger_reservation_ledger_entry_id
  FOREIGN KEY (reservation_ledger_entry_id) REFERENCES ai_usage_ledger(id) ON DELETE SET NULL;

CREATE TABLE audit_events (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  event_type varchar(80) NOT NULL,
  subject_type varchar(80) NULL,
  subject_id varchar(160) NULL,
  metadata jsonb NOT NULL DEFAULT '{}'::jsonb,
  created_at timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX ix_audit_events_created ON audit_events(created_at DESC);

CREATE TABLE deletion_tombstones (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  entity_type varchar(80) NOT NULL,
  entity_id varchar(160) NOT NULL,
  deleted_at timestamptz NOT NULL DEFAULT now(),
  r2_ledger_key text NULL,
  UNIQUE(entity_type, entity_id)
);
