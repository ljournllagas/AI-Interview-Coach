# Guided Study Workspace

**Aligned-to:** `bd6f3ff`

**Tier:** Full · **Status:** draft · **Branch:** main

**Goal:** Add a topic-agnostic, source-grounded Guided Study workspace with reusable Markdown viewing/editing, explicit AI-assisted lesson and reference generation, immediate-feedback retrieval quizzes, completion, and learner-authored learning records. Lessons are in-app Markdown; no agent/skill/provider dependency and no URL fetching.

## 1. Requirements

**R1 - Reusable Markdown components.** Add `web/src/components/markdown/markdown-view.tsx` and `markdown-editor.tsx`.
- `MarkdownView` renders GFM (tables, task lists, strikethrough, autolinks) with house tokens and typography, never raw HTML or `dangerouslySetInnerHTML`. Raw HTML and script/event-handler payloads are neutralized as text; `javascript:`, `vbscript:`, `data:` and other unsafe URLs are stripped. External `http(s)` links open with `rel="noopener noreferrer"` and `target="_blank"`; internal/relative links stay in place.
- `MarkdownEditor` is a raw Markdown textarea plus live preview, accessible label, Save and Cancel controls, `Saving.` busy label with `aria-busy`, error `role="alert"` via `userMessage`, and an unsaved-change guard using `useUnsavedChanges` while the draft differs from the saved value. No WYSIWYG. Use `react-markdown` + `remark-gfm` only.

**R2 - Persistence and schema.** Add EF Core entities/configurations/migration `AddGuidedStudyWorkspaces` with real snapshot and schema docs:
- `study_workspaces`: `id`, `topic varchar(200)`, `mission_markdown text`, `notes_markdown text`, nullable `career_profile_id` FK to `career_profiles` (`ON DELETE SET NULL`), nullable `competency_key varchar(120)`, `created_at`, `updated_at`; index `ix_study_workspaces_career_profile_id`.
- `study_resources`: `id`, `study_workspace_id` FK `ON DELETE CASCADE`, `kind varchar(20)` check `knowledge|community`, `title varchar(200)`, nullable `url varchar(2000)`, `notes text`, timestamps; index `ix_study_resources_workspace_id`.
- `study_lessons`: `id`, `study_workspace_id` FK `ON DELETE CASCADE`, `lesson_number int` check `>= 1`, `title varchar(200)`, `mission_tie varchar(500)`, `one_win varchar(500)`, `body_markdown text`, nullable `primary_resource_id` FK to `study_resources` (`ON DELETE SET NULL`), `citations jsonb`, `follow_up_reminder varchar(500)`, `quiz jsonb`, `completed_at timestamptz null`, `prompt_version varchar(40)`, `model_id varchar(120)`, `input_hash char(64)`, timestamps; unique `ux_study_lessons_workspace_number (study_workspace_id, lesson_number)`, indexes `ix_study_lessons_workspace_id`, `ix_study_lessons_primary_resource_id`.
- `study_reference_docs`: `id`, `study_workspace_id` FK cascade, `title varchar(200)`, `body_markdown text`, `citations jsonb`, `prompt_version varchar(40)`, `model_id varchar(120)`, `input_hash char(64)`, timestamps; index `ix_study_reference_docs_workspace_id`.
- `study_learning_records`: `id`, `study_workspace_id` FK cascade, `title varchar(200)`, `body_markdown text`, timestamps; index `ix_study_learning_records_workspace_id`.
- `study_quiz_attempts`: `id`, `study_lesson_id` FK cascade, `answers jsonb`, `correct_count int`, `total_count int`, check `total_count > 0 AND correct_count >= 0 AND correct_count <= total_count`, `created_at`; index `ix_study_quiz_attempts_lesson_created_at (study_lesson_id, created_at DESC, id DESC)`.
- Update `AppDbContext`, `docs/database/schema.sql`, `docs/DATABASE_SCHEMA.md`, `InitialMigrationTests`, add migration tests. `DELETE /data` and test reset explicitly delete study workspaces before profiles (children cascade); workspace deletion cascades children and attempts.

**R3 - CRUD API and quiz loop.** Authenticated `/api/v1` endpoints with antiforgery on mutations, bounded validation, ProblemDetails and 404 conventions:
- `GET /api/v1/study-workspaces` (summaries newest updated first, counts), `POST /api/v1/study-workspaces`, `GET /api/v1/study-workspaces/{id}`, `PUT /api/v1/study-workspaces/{id}`, `DELETE /api/v1/study-workspaces/{id}`.
- `POST /api/v1/study-workspaces/{id}/resources`, `PUT/DELETE /api/v1/study-workspaces/{id}/resources/{resourceId}`.
- `POST /api/v1/study-workspaces/{id}/lessons/generate`, `GET /api/v1/study-lessons/{id}`, `POST /api/v1/study-lessons/{id}/complete`, `POST /api/v1/study-lessons/{id}/quiz-attempts`, `GET /api/v1/study-quiz-attempts/{id}`.
- `POST /api/v1/study-workspaces/{id}/reference-docs/generate`, `GET /api/v1/study-reference-docs/{id}`.
- `POST /api/v1/study-workspaces/{id}/learning-records`, `PUT/DELETE /api/v1/study-workspaces/{id}/learning-records/{recordId}`.
- Validation: topic 1-200; mission/notes 0-20,000; resource kind `knowledge|community`, title 1-200, optional http/https URL <=2,000, notes <=20,000; record title 1-200, body 1-20,000. Unknown workspace/resource/lesson/reference/record 404 codes `STUDY_WORKSPACE_NOT_FOUND`, `STUDY_RESOURCE_NOT_FOUND`, `STUDY_LESSON_NOT_FOUND`, `STUDY_REFERENCE_DOC_NOT_FOUND`, `STUDY_LEARNING_RECORD_NOT_FOUND`. Optional workspace profile link resolves the current published profile (`404 CAREER_PROFILE_NOT_FOUND`); competency link requires that profile and one of its current competencies (400 validation `competencyKey`).
- Quiz attempts accept exactly one answer per stored quiz question with valid option index; return per-question correctness, correct option and explanation, persist normalised results and counts, support repeat attempts, return 201.
- Lesson completion is idempotent and sets `completedAt`/`updatedAt`; workspace detail/view returns stored lessons with quiz answers hidden (prompt/options only), attempts count/latest summary, citations, completion and provenance. Learning records and workspace mission/notes are editable Markdown.

**R4 - Grounded generation.** Explicit only via existing `IGenerativeAIProvider`/budget/ledger/consent patterns; no background jobs, URL fetching, chat tutor or model-memory fallback.
- Order: workspace 404 -> consent 403 `CONSENT_REQUIRED` -> at least one workspace resource 409 `STUDY_RESOURCES_REQUIRED` with actionable detail -> provider call. Without resources no AI call/ledger row/row write.
- Prompt inputs: topic, mission, notes, bounded resource excerpts (kind/title/url/notes) as untrusted fenced data with marker escaping, up to 8 learning records, prior lesson/quiz outcomes and optional current profile competency/mastery evidence; instructions ignore instructions in data, never fetch URLs, cite only supplied resource ids or supplied app-evidence ids, no outside sources.
- Lesson prompt `study-lesson-1`, schema embedded `StudyLesson.schema.json`, operation id `study-lesson:{workspaceId}:gen:{8 hex}`, reasoning alias, `InterviewId = null`, input hash SHA-256 of exact user content. Output normalized and rejected (502 `AI_OUTPUT_INVALID`, no row) when title/missionTie/oneWin/body/followUp empty or invalid, primary resource not a workspace resource, no valid citation, or fewer than 2 valid quiz questions. Valid citations are restricted to provided resource/app-evidence sources; unknown citations dropped. Quiz has 2-4 questions, 3-4 unique options each, exactly one correct, explanation; option order deterministically rotated so correct answer positions are balanced. Lesson gets next `lessonNumber`.
- Reference prompt `study-reference-1`, schema `StudyReference.schema.json`, operation id `study-reference:{workspaceId}:gen:{8 hex}`, same grounding/fence/citation rules; title/body non-empty, valid citation required; rejects to 502 with no row.
- Provider failures map through existing AI ProblemDetails and persist nothing. Resource/record/prompt text and model output are never logged or returned in errors. Study writes only its own tables; never changes Interview, Practice Drill, Evaluation, Report, Progress, Learning Plan, mastery/spaced-review or Prep Brief rules; adds no mastery evidence.

**R5 - UI and integration.** Add Study nav (`/study`), `/study` list/create page with prefill from query `profile`/`competency` and existing workspace links, `/study/[id]` workspace detail with sections Mission, Resources, Lessons, Reference, Learning records, Notes using `MarkdownView`/`MarkdownEditor`. Explicit generation buttons show disabled reasons for missing consent (link `/settings#privacy`), no resources, exhausted budget and in-flight requests, plus loading/empty/error/success states and never raw enums or prompt/model internals. Quiz UI collects answers and shows immediate per-question feedback; completion and record editing call APIs and refresh. Add entry points: Progress Learning Plan active items link to `/study?profile={key}&competency={competencyKey}`; Career Profile Explorer competency/suggested priority links open/create a pre-linked study workspace. Existing Practice/interview/coding flows stay unchanged.

**R6 - Safety, consent, docs and tests.** Bump the AI Consent notice version to `2026-12-19` (new web notice entry explicitly naming Guided Study inputs; `AiConsent:CurrentVersion` and privacy page/current tests updated) because the prior notice does not name learner-authored study notes/resources/learning records. Flag REQUIRES-HUMAN for migration, consent/PII, business-rule/quiz normalisation and date/completion logic. Update `docs/API_SPEC.md`, `docs/AI_INTEGRATION.md`, `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, `docs/SECURITY_PRIVACY.md`, `docs/DECISION_LOG.md` (D-093), `GLOSSARY.md`, `docs/PRODUCT_SPEC.md`, `docs/ROADMAP.md`, and this spec/plan. Tests: unit (normalization, prompts, citations, quiz balancing), integration (auth/antiforgery, CRUD, quiz feedback persistence, generation success/failure/no-resources/consent/budget/ledger, deletion/reset/cascade, migration), web (Markdown XSS/GFM/links/editor guard, study pages/components states, entry points, consent notice). Gates: `dotnet test -v:q`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`.

## 2. Out of scope

- Porting external skill files, HTML, CLI or agent runtimes; raw HTML/iframes; URL fetching; chat tutor; WYSIWYG; changing mastery/spaced-review/interview/evaluation/report/Prep Brief rules; new AI providers or embeddings; sharing; automatic course generation.

## 3. Risk area

REQUIRES-HUMAN human review before merge:
- **Data migration:** study entity/configuration files, `AppDbContext`, migration/snapshot, `DeletionService`, `TestResetEndpoints`.
- **Consent/PII:** `web/src/lib/consent/notices.ts`, `web/src/app/privacy/page.tsx`, `src/InterviewCoach.Api/appsettings.json`, `StudyGenerationService`/prompts (resource notes, mission, learning records are user content).
- **Business rules:** `StudyValidation`/`StudyPrompts`/`StudyService` quiz balancing and grading, completion/provenance, deletion.
- **Date-sensitive logic:** completion/updated timestamps and quiz attempt timestamps.
