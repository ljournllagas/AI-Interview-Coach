-- Reference baseline for PostgreSQL. EF Core migrations remain the source of truth.
CREATE TABLE app_settings (
  id smallint PRIMARY KEY CHECK (id = 1),
  theme_preference varchar(10) NOT NULL DEFAULT 'system' CHECK (theme_preference IN ('light','dark','system')),
  voice_preference jsonb NOT NULL DEFAULT '{}'::jsonb,
  default_interview_duration_minutes int NOT NULL DEFAULT 45 CHECK (default_interview_duration_minutes BETWEEN 15 AND 120),
  ai_budget_limit_php numeric(12,2) NOT NULL DEFAULT 750 CHECK (ai_budget_limit_php BETWEEN 500 AND 1000),
  ai_consent_at timestamptz NULL,
  ai_consent_version varchar(40) NULL,
  updated_at timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE developer_profile (
  id smallint PRIMARY KEY CHECK (id = 1),
  display_name varchar(120) NULL,
  current_role varchar(160) NULL,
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


CREATE TABLE interview_sessions (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  career_profile_id uuid NOT NULL REFERENCES career_profiles(id) ON DELETE RESTRICT,
  career_profile_version_id uuid NOT NULL,
  profile_snapshot jsonb NOT NULL,
  job_description_version_id uuid NULL REFERENCES job_description_versions(id) ON DELETE SET NULL,
  resume_version_id uuid NULL REFERENCES resume_versions(id) ON DELETE SET NULL,
  mode varchar(20) NOT NULL CHECK (mode IN ('interview','learning')),
  input_mode varchar(10) NOT NULL CHECK (input_mode IN ('text','voice')),
  target_level varchar(20) NOT NULL CHECK (target_level IN ('junior','mid','senior','architect','ai_assessed')),
  duration_limit_minutes int NOT NULL CHECK (duration_limit_minutes BETWEEN 1 AND 120),
  status varchar(20) NOT NULL CHECK (status IN ('draft','planned','active','paused','interrupted','finalizing','completed','report_pending','expired','abandoned')),
  rubric_version varchar(40) NOT NULL,
  prompt_version varchar(40) NOT NULL,
  model_config_version varchar(40) NOT NULL,
  started_at timestamptz NULL,
  completed_at timestamptz NULL,
  last_activity_at timestamptz NOT NULL DEFAULT now(),
  resume_until timestamptz NULL,
  warning_90m_sent_at timestamptz NULL,
  current_question_id uuid NULL,
  checkpoint jsonb NOT NULL DEFAULT '{}'::jsonb,
  rolling_summary text NULL,
  provider_resumption_handle_enc bytea NULL,
  provider_handle_expires_at timestamptz NULL,
  report_status varchar(20) NOT NULL DEFAULT 'not_started' CHECK (report_status IN ('not_started','pending','completed','failed')),
  row_version bigint NOT NULL DEFAULT 1,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  FOREIGN KEY (career_profile_version_id, career_profile_id) REFERENCES career_profile_versions(id, career_profile_id) ON DELETE RESTRICT
);
CREATE INDEX ix_interview_sessions_started_at ON interview_sessions(started_at DESC);
CREATE INDEX ix_interview_sessions_status_activity ON interview_sessions(status, last_activity_at DESC);
CREATE INDEX ix_interview_sessions_resume_until ON interview_sessions(resume_until) WHERE status IN ('paused','interrupted');

CREATE TABLE interview_plans (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  session_id uuid NOT NULL UNIQUE REFERENCES interview_sessions(id) ON DELETE CASCADE,
  plan_version varchar(40) NOT NULL,
  plan_json jsonb NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE interview_questions (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  session_id uuid NOT NULL REFERENCES interview_sessions(id) ON DELETE CASCADE,
  parent_question_id uuid NULL REFERENCES interview_questions(id) ON DELETE SET NULL,
  sequence_no int NOT NULL,
  objective_id varchar(100) NULL,
  skill_key varchar(120) NULL,
  competency_key varchar(120) NULL,
  topic varchar(160) NOT NULL,
  difficulty smallint NOT NULL CHECK (difficulty BETWEEN 1 AND 5),
  question_type varchar(30) NOT NULL,
  question_text text NOT NULL,
  status varchar(20) NOT NULL DEFAULT 'asked' CHECK (status IN ('planned','asked','answered','skipped')),
  created_at timestamptz NOT NULL DEFAULT now(),
  UNIQUE(session_id, sequence_no)
);
CREATE INDEX ix_interview_questions_session_sequence ON interview_questions(session_id, sequence_no);

CREATE TABLE interview_answers (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  session_id uuid NOT NULL REFERENCES interview_sessions(id) ON DELETE CASCADE,
  question_id uuid NULL REFERENCES interview_questions(id) ON DELETE SET NULL,
  sequence_no int NOT NULL,
  answer_text text NULL,
  transcript_text text NULL,
  transcript_source varchar(20) NOT NULL DEFAULT 'typed' CHECK (transcript_source IN ('typed','live_input','corrected')),
  transcript_segments jsonb NOT NULL DEFAULT '[]'::jsonb,
  code_submission text NULL,
  submitted_at timestamptz NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  UNIQUE(session_id, sequence_no)
);
CREATE INDEX ix_interview_answers_session_sequence ON interview_answers(session_id, sequence_no);

CREATE TABLE answer_evaluations (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  answer_id uuid NOT NULL REFERENCES interview_answers(id) ON DELETE CASCADE,
  evaluation_version int NOT NULL DEFAULT 1,
  rubric_version varchar(40) NOT NULL,
  prompt_version varchar(40) NOT NULL,
  model_id varchar(120) NOT NULL,
  scores jsonb NOT NULL,
  evidence jsonb NOT NULL DEFAULT '[]'::jsonb,
  strengths jsonb NOT NULL DEFAULT '[]'::jsonb,
  gaps jsonb NOT NULL DEFAULT '[]'::jsonb,
  suggested_answer text NULL,
  confidence numeric(4,3) NOT NULL CHECK (confidence BETWEEN 0 AND 1),
  evaluation_status varchar(20) NOT NULL DEFAULT 'completed' CHECK (evaluation_status IN ('completed','low_confidence','failed')),
  created_at timestamptz NOT NULL DEFAULT now(),
  UNIQUE(answer_id, evaluation_version)
);

CREATE TABLE session_reports (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  session_id uuid NOT NULL REFERENCES interview_sessions(id) ON DELETE CASCADE,
  report_version int NOT NULL DEFAULT 1,
  rubric_version varchar(40) NOT NULL,
  model_id varchar(120) NOT NULL,
  overall_score numeric(4,2) NULL CHECK (overall_score BETWEEN 1 AND 10),
  dimension_scores jsonb NOT NULL,
  report_json jsonb NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  UNIQUE(session_id, report_version)
);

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

CREATE TABLE skill_assessments (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  skill_id uuid NOT NULL REFERENCES skill_catalog(id) ON DELETE RESTRICT,
  career_profile_id uuid NOT NULL REFERENCES career_profiles(id) ON DELETE RESTRICT,
  competency_id uuid NULL REFERENCES career_competencies(id) ON DELETE SET NULL,
  session_id uuid NULL REFERENCES interview_sessions(id) ON DELETE SET NULL,
  evaluation_id uuid NULL REFERENCES answer_evaluations(id) ON DELETE SET NULL,
  proficiency_level varchar(20) NOT NULL CHECK (proficiency_level IN ('beginner','basic','intermediate','advanced','expert')),
  confidence numeric(4,3) NOT NULL CHECK (confidence BETWEEN 0 AND 1),
  evidence jsonb NOT NULL DEFAULT '[]'::jsonb,
  source varchar(20) NOT NULL CHECK (source IN ('ai','manual')),
  manual_reason text NULL,
  assessed_at timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX ix_skill_assessments_skill_date ON skill_assessments(skill_id, assessed_at DESC);
CREATE INDEX ix_skill_assessments_profile_date ON skill_assessments(career_profile_id, assessed_at DESC);

CREATE TABLE learning_recommendations (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  career_profile_id uuid NOT NULL REFERENCES career_profiles(id) ON DELETE RESTRICT,
  competency_id uuid NULL REFERENCES career_competencies(id) ON DELETE SET NULL,
  skill_id uuid NULL REFERENCES skill_catalog(id) ON DELETE SET NULL,
  title varchar(240) NOT NULL,
  activity_type varchar(40) NOT NULL,
  priority smallint NOT NULL CHECK (priority BETWEEN 1 AND 5),
  rationale text NOT NULL,
  resource_url text NULL,
  content_json jsonb NOT NULL DEFAULT '{}'::jsonb,
  status varchar(20) NOT NULL DEFAULT 'recommended' CHECK (status IN ('recommended','in_progress','completed','dismissed')),
  created_at timestamptz NOT NULL DEFAULT now(),
  completed_at timestamptz NULL
);

CREATE TABLE ai_budget_periods (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  period_start date NOT NULL UNIQUE,
  period_end date NOT NULL,
  limit_php numeric(12,2) NOT NULL CHECK (limit_php BETWEEN 500 AND 1000),
  used_php numeric(12,2) NOT NULL DEFAULT 0,
  reserved_php numeric(12,2) NOT NULL DEFAULT 0,
  warning_sent_at timestamptz NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  CHECK (used_php >= 0 AND reserved_php >= 0)
);

CREATE TABLE ai_usage_ledger (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  operation_id varchar(160) NOT NULL UNIQUE,
  session_id uuid NULL REFERENCES interview_sessions(id) ON DELETE SET NULL,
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
CREATE INDEX ix_ai_usage_session ON ai_usage_ledger(session_id);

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
