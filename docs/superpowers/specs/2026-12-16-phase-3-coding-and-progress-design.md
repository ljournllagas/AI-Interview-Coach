# Phase 3 — Coding Exercises, Skill Progress and Learning Recommendations

**Tier:** Full · **Status:** approved · **Branch:** main

Part of `docs/ROADMAP.md` Phase 3, building on the Phase 1 core application and the Phase 2 voice work shipped on `main`. Product and domain context: `docs/PRODUCT_SPEC.md` §6–§8, `docs/API_SPEC.md` §4 and §9, `docs/DATABASE_SCHEMA.md`, `docs/AI_INTERVIEWER_GUIDELINES.md` §6, `docs/AI_INTEGRATION.md` §4 and §7, `docs/DESIGN_SYSTEM.md` §6, `docs/CAREER_PROFILE_FRAMEWORK.md` §5–§8, `GLOSSARY.md`, `docs/DECISION_LOG.md` (D-015, D-031, D-033, D-041, D-045, D-047, D-049) and `docs/adr/0001-proficiency-separate-from-rubric-score.md`.

**Goal:** C# coding exercises run in a C# Monaco editor with static-only Gemini review, AI Engineer interviews discuss Python snippets as text without an editor or execution, evaluations emit per-skill proficiency evidence, Progress & Insights shows profile-scoped skills, confidence, history and conservative comparable trends, and learning recommendations are generated from report gaps and can be completed.

## 1. Requirements

**R1 - C# coding question type and Career Profile v2.** `codeWriting` becomes an allowed question type for profiles that declare the C# static-review capability (`codingCapabilities` contains `language: "csharp"`, `editorMode: "static-review"`, `staticReview: true`, `execution: false`). The profile schema and validator accept `codeWriting` as an optional fifth `questionTypeMix` key. The four existing types (`concept`, `scenarioDesign`, `diagnoseDebug`, `codeReading`) remain required for every level and every file. When `codeWriting` is present it must be in `[0, 1)`, may only appear on a profile with the C# static-review capability, and all present shares for each level must sum to 1 within the existing tolerance (requiring `codeWriting < 1` keeps at least one other question type positive). Existing v1 files stay byte-for-byte unchanged. Add `content/career-profiles/dotnet-backend-engineer/v2.json`: version 2, same display name/description/competencies/skills/rubricVersion `"1"`/coding capability as v1, `changeNotes` naming the coding question type, and these exact `questionTypeMix` values:
- junior: concept 0.30, scenarioDesign 0.20, diagnoseDebug 0.20, codeReading 0.10, codeWriting 0.20
- mid: concept 0.20, scenarioDesign 0.25, diagnoseDebug 0.20, codeReading 0.15, codeWriting 0.20
- senior: concept 0.10, scenarioDesign 0.35, diagnoseDebug 0.20, codeReading 0.15, codeWriting 0.20
- architect: concept 0.05, scenarioDesign 0.50, diagnoseDebug 0.15, codeReading 0.10, codeWriting 0.20

AI Engineer keeps v1 with no `codeWriting`. Existing interviews keep their stored plan/profile version snapshot. Publishing v2 makes it the current .NET Backend Engineer version; the publisher's existing immutability and vN-in-order rules apply. Tests update publisher/seed expectations to three files and current .NET version 2. Coding exercises are text-channel only: when `InterviewPlanner.Build` builds a plan for `channel = voice`, it removes `codeWriting` from the starting level's question mix and renormalizes the remaining four shares by dividing each by `1 - codeWritingShare` (deterministically summing to 1 because the validator guarantees at least one other share is positive); voice plans therefore never contain `codeWriting` and voice Turns stay `live_voice`. Text plans keep the full v2 mix. Existing voice behavior otherwise stays `voice-live-2`; D-042's "Monaco available in voice" is narrowed to "coding exercises are text-channel only" and recorded in `docs/DECISION_LOG.md`.

**R2 - Coding exercise question templates and prompt guidance.** Add `CodingExerciseTemplates` with prompt guidance used by `InterviewPrompts.UserContent` for the allowed question types and profile capability. `InterviewTurnService.BuildPromptAsync` loads whether the interview's exact `CareerProfileVersionId` has the C# static-review capability and passes it to the prompt input (`HasCSharpStaticReview`), so historical dotnet v1 plans and new dotnet v2 plans are both treated as C# profiles and AI Engineer is not. Guidance:
- When the plan's question mix includes `codeWriting`, add guidance telling the model that a `codeWriting` question is a short realistic C# coding exercise (for example implement, complete or fix a method/class), states the expected behaviour and constraints, gives a short starter signature when useful, asks the candidate to write C# in the editor, asks them to explain edge cases and tests, and states that the code is reviewed statically and is not compiled or run.
- Only when `HasCSharpStaticReview` is false and the plan includes `codeReading` or `diagnoseDebug`, add guidance that a question may include a short Python (or other non-C#) snippet in the question text and ask the candidate to read, review or discuss it in prose, and that there is no code editor or execution for that snippet. Never claim a Python editor or execution exists. Profiles with C# capability (including dotnet v1) never receive this Python guidance.
`InterviewPlanner.PromptVersion` becomes `"interview-turn-4"` because the turn prompt changed. The question schema/model shape is unchanged (`question`, `isFollowUp`, `questionType`). Turn validation already accepts any key present in `plan.QuestionTypeMix`.

**R3 - Static code review in evaluation.** `EvaluationPrompts` adds a static code review rule whenever the Turn's `questionType` is `codeWriting`, `codeReading` or `diagnoseDebug`, or whenever the question or answer contains a code block/snippet (including a `live_voice` Turn that contains code): judge correctness plausibility, edge cases, readability, complexity, maintainability and language conventions; never claim code compiles, runs or passes tests; call the judgment a static review and never invent execution results. Purely spoken conceptual voice answers are not forced into a code-review instruction. `EvaluationPrompts.PromptVersion` becomes `"answer-eval-3"`.

**R4 - Evaluation skill assessments.** The evaluation prompt, schema and model gain per-skill assessments. `EvaluationPromptInput` receives the mapped skills for the Turn's competency as `Key` and `DisplayName`. The prompt lists those skills and asks for one assessment per listed skill with:
- `skillKey`: one of the listed skill keys;
- `proficiency`: one of `beginner`, `basic`, `intermediate`, `advanced`, `expert`, judged independently of target level and rubric scores;
- `confidence`: one of `low`, `medium`, `high`;
- `evidence`: a non-empty answer-specific reason.

`EvaluationModel` gains optional `SkillAssessments` (`SkillAssessmentModel`: `SkillKey`, `Proficiency`, `Confidence`, `Evidence`). `EvaluationValidation.NormalizeSkillAssessments(model, mappedSkills)` trims and lowercases proficiency/confidence, keeps only skills mapped to the Turn's competency, drops unknown/duplicate/blank/proficiency-invalid/confidence-invalid/evidence-over-2,000-characters entries, and returns the accepted list. `AnswerEvaluationService` loads the mapped skills from the interview's exact `CareerProfileVersionId` and `turn.CompetencyKey` via `profile_competencies`/`profile_competency_skills`, passes them to the prompt, and replaces the Turn's `source = "ai"` `skill_assessments` rows with the normalized accepted rows in the same DB transaction as the Evaluation save: delete existing AI rows for the Turn first (`ExecuteDeleteAsync`), then upsert the Evaluation and insert accepted rows and commit. In the existing concurrent unique-violation recovery path, roll back, clear the tracker, reload the winning Evaluation, start a fresh transaction, delete that Turn's AI rows and insert this run's accepted rows before commit. Re-evaluation replaces that Turn's rows; it never appends duplicates. Low-confidence and Learning Mode assessments are stored but are not qualifying. Existing evaluations/reports are not backfilled with skill assessments; after the Progress page rewrite, historical interviews without assessment rows show skills as "Not yet assessed" until new evaluations exist (an explicit tested expectation).

**R5 - Skill assessment storage.** Add table `skill_assessments`:
- `id uuid PK default gen_random_uuid()`;
- `interview_id uuid NULL REFERENCES interviews(id) ON DELETE CASCADE`;
- `turn_id uuid NULL REFERENCES interview_turns(id) ON DELETE CASCADE`;
- `career_profile_id uuid NOT NULL REFERENCES career_profiles(id) ON DELETE RESTRICT`;
- `skill_id uuid NOT NULL REFERENCES skill_catalog(id) ON DELETE RESTRICT`;
- `competency_key varchar(120) NULL`;
- `source varchar(10) NOT NULL` checked to `ai`/`manual`;
- `proficiency varchar(20) NOT NULL` checked to `beginner`/`basic`/`intermediate`/`advanced`/`expert`;
- `confidence varchar(20) NULL` checked to `low`/`medium`/`high` when not null;
- `evidence text NULL`;
- `explanation text NULL`;
- `assessed_at timestamptz NOT NULL`;
- `created_at timestamptz NOT NULL`.

Check constraint: AI rows have `source = 'ai'`, non-null `interview_id`, `turn_id`, `competency_key`, `confidence` and `evidence`, and null `explanation`; manual rows have `source = 'manual'`, `explanation` non-null, and `interview_id`, `turn_id`, `competency_key`, `confidence` and `evidence` all null. Unique index on `(turn_id, skill_id) WHERE turn_id IS NOT NULL`; indexes on `(career_profile_id, skill_id, assessed_at DESC)` and `(interview_id)`. Deleting an Interview cascades its AI assessments. Manual rows survive interview deletion. `DELETE /data` explicitly deletes all `skill_assessments` (including manual rows), all `learning_recommendation_sources` and all `learning_recommendations` before/with the rest of the data reset.

**R6 - Profile-scoped progress API and conservative trends.** Add APIs (all `RequireAuthorization`, `/api/v1`):
- `GET /progress/overview?careerProfileKey={key}`
- `GET /progress/skills?careerProfileKey={key}`
- `PUT /progress/skills/{skillId:guid}/manual-level` with antiforgery filter
- `GET /learning-recommendations?careerProfileKey={key}`
- `POST /learning-recommendations/{id:guid}/complete` with antiforgery filter

Every GET route and the manual PUT require a non-blank `careerProfileKey` query (or body field for the PUT): missing/blank returns 400 validation on `careerProfileKey` "Choose a career profile."; an unknown, planned, retired or otherwise non-active profile returns 404 `CAREER_PROFILE_NOT_FOUND` "Career Profile not found.". `POST /learning-recommendations/{id}/complete` requires `?careerProfileKey={key}` in the same way, validates the profile first, and then finds the recommendation only within that profile (an id belonging to another profile or unknown id returns 404 `LEARNING_RECOMMENDATION_NOT_FOUND` "Learning recommendation not found."). `PUT /progress/skills/{skillId}/manual-level` validates the profile from its body then checks the skill belongs to that profile's current published version (otherwise 404 `SKILL_NOT_FOUND` "Skill not found."). All queries use the exact profile's `career_profile_id`; shared skills never copy assessments or proficiency between profiles. Skills are resolved for the profile's currently published version through its competency mappings.

`GET /progress/overview` returns:
```json
{
  "careerProfileKey": "dotnet-backend-engineer",
  "displayName": ".NET Backend Engineer",
  "profileVersionNumber": 2,
  "rubricVersion": "1",
  "completedReportCount": 4,
  "recentReports": [
    { "interviewId": "…", "endedAt": "…", "targetLevel": "senior", "rubricVersion": "1", "mode": "interview", "overall": 7.5, "comparable": true }
  ],
  "comparable": [
    { "interviewId": "…", "endedAt": "…", "targetLevel": "senior", "rubricVersion": "1", "overall": 6.8, "dimensions": [ { "key": "technical_accuracy", "displayName": "Technical Accuracy", "score": 7, "assessed": true, "weight": 0.35, "evidence": "…" } ] }
  ],
  "latest": { "interviewId": "…", "endedAt": "…", "targetLevel": "senior", "rubricVersion": "1", "overall": 7.5, "dimensions": [] },
  "previous": { "interviewId": "…", "endedAt": "…", "targetLevel": "senior", "rubricVersion": "1", "overall": 6.8, "dimensions": [] },
  "delta": 0.7,
  "dimensions": [ { "key": "technical_accuracy", "displayName": "Technical Accuracy", "score": 7.4, "assessedCount": 2, "latestInterviewId": "…" } ],
  "recurringGaps": [ { "label": "Rarely mentions monitoring", "count": 2, "latestInterviewId": "…" } ]
}
```
Rules: only an ended Interview whose latest report attempt (`MAX(version)`) is `completed` with a numeric `overall` counts as a completed report for this profile; an older completed report version hidden by a newer failed/pending attempt is excluded everywhere in this response. `recentReports` holds the up to 10 newest completed reports for the profile (any mode/level), newest `endedAt` descending then `interviewId`, with `comparable` true only for rows in the selected comparable cohort. To select the cohort, take the newest completed report for this profile whose Interview is `mode = interview` and `targetLevel != ai_assessed` (ordered `endedAt` descending then `interviewId`); if none, `comparable = []`, `latest = null`, `previous = null`, `delta = null`, and `dimensions = []`. Otherwise `comparable` holds up to 10 completed reports for this profile (chronological oldest to newest by `endedAt` ascending then `interviewId`) with the same profile, same `targetLevel`, same `rubricVersion` and `mode = interview`, excluding `ai_assessed`; one row per Interview using its latest attempt. `latest` is the newest cohort entry (always present when the cohort is non-empty) and `previous` is the second-newest (null when fewer than two); both carry the full `dimensions` array from their report document. `delta` is `round(latest.overall - previous.overall, 1)` only when both exist, otherwise null. `dimensions` averages only `assessed = true` numeric dimension scores across the comparable cohort, rounded to one decimal away from zero, ordered ascending by average score then key; entries with no assessed values are omitted; `assessedCount` counts reports where that dimension was assessed and `latestInterviewId` is the newest cohort Interview where it was assessed. `recurringGaps` counts trimmed `weaknesses` strings from completed Interview Mode reports for the profile whose target level is not `ai_assessed` (one latest completed report per Interview); each weakness string counts at most once per report, groups case-insensitively with whitespace collapsed (label from the newest occurrence), returns up to 4 ordered by count descending then label ordinal, and links each label to the newest Interview reporting it (ignore empty strings). `completedReportCount` is the number of ended Interviews for the profile whose latest attempt report is completed with a numeric overall (all modes/levels).

**R7 - Skill catalogue, proficiency history, confidence and manual adjustment.** `GET /progress/skills` returns:
```json
{
  "careerProfileKey": "dotnet-backend-engineer",
  "displayName": ".NET Backend Engineer",
  "profileVersionNumber": 2,
  "rubricVersion": "1",
  "skills": [
    {
      "id": "…",
      "skillKey": "async-await",
      "displayName": "Async/await",
      "category": "C# and .NET runtime",
      "competencies": [ { "key": "dotnet.async-concurrency", "displayName": "Async and concurrency" } ],
      "proficiency": "intermediate",
      "source": "ai",
      "confidence": "medium",
      "evidenceCount": 4,
      "qualifyingCount": 3,
      "lastAssessedAt": "…",
      "manualExplanation": null,
      "history": [
        { "id": "…", "source": "ai", "proficiency": "intermediate", "confidence": "medium", "evidence": "…", "explanation": null, "assessedAt": "…", "interviewId": "…", "turnId": "…", "competencyKey": "dotnet.async-concurrency" }
      ]
    }
  ]
}
```
The skill list contains every active skill mapped through the current published profile version's competencies, one entry per skill, sorted by display name then skill key; `competencies` lists all mappings for that profile version sorted by key. `history` is newest `assessedAt` first with `createdAt` then `id` descending as tie-breaks, capped at 20 entries, and includes both AI and manual rows. `evidenceCount` counts all AI rows for that profile and skill; `qualifyingCount` counts AI rows whose Interview is `ended`, `mode = interview` and `confidence` is `medium` or `high`. `lastAssessedAt` is the newest row of either source, or null.

Current `proficiency` rules: if any manual row exists for the profile and skill, the newest manual row (`assessed_at` descending, `created_at` descending, `id` descending) controls; `source = "manual"`, `confidence = null`, `manualExplanation` is its explanation. Otherwise take qualifying AI rows newest first using the same ordering; if at least 3 exist and the first 3 come from at least 2 distinct Interviews, `proficiency` is the median of those 3 proficiency ranks (`beginner`=1, `basic`=2, `intermediate`=3, `advanced`=4, `expert`=5); `source = "ai"`; `confidence` is `medium` if any of those 3 rows has `medium` confidence, else `high`; `manualExplanation = null`. With fewer than 3 qualifying rows or only one Interview, `proficiency`, `source` and `confidence` are null.

`PUT /progress/skills/{skillId}/manual-level` body `{ "careerProfileKey": "…", "proficiency": "advanced", "explanation": "…" }`. Validation order: profile required/known (400 validation field `careerProfileKey` / 404 `CAREER_PROFILE_NOT_FOUND`); skill exists and is mapped to the profile's current published version (otherwise 404 `SKILL_NOT_FOUND`); proficiency is required and one of the five labels `beginner`/`basic`/`intermediate`/`advanced`/`expert` (400 validation field `proficiency` "Choose a proficiency level."); trimmed explanation length 1–500 (400 validation field `explanation` "Explain this change in 1 to 500 characters."). Success inserts one `source = "manual"` row at the server clock time (`assessed_at = created_at = now`) with `career_profile_id`, `skill_id`, `proficiency`, `explanation`, and returns 200 with the single `SkillProgressView` object as the body (not the list envelope). The manual row never counts as an AI evidence row; AI history remains visible. Skills removed by a newer published profile version keep their stored assessments but disappear from the current catalogue; their rows return if a later version maps them again.

**R8 - Learning recommendations.** Add tables `learning_recommendations`:
- `id uuid PK default gen_random_uuid()`;
- `career_profile_id uuid NOT NULL REFERENCES career_profiles(id) ON DELETE RESTRICT`;
- `competency_key varchar(120) NOT NULL`;
- `skill_id uuid NULL REFERENCES skill_catalog(id) ON DELETE SET NULL`;
- `dedupe_key char(64) NOT NULL`;
- `title varchar(160) NOT NULL`;
- `activity text NOT NULL`;
- `rationale text NOT NULL`;
- `recurrence_count int NOT NULL DEFAULT 1` checked `>= 1`;
- `status varchar(20) NOT NULL DEFAULT 'active'` checked `active`/`completed`;
- `source_interview_id uuid NULL REFERENCES interviews(id) ON DELETE SET NULL`;
- `last_source_interview_id uuid NULL REFERENCES interviews(id) ON DELETE SET NULL`;
- `created_at`, `updated_at` timestamptz NOT NULL;
- `completed_at timestamptz NULL`;

and `learning_recommendation_sources` (`recommendation_id uuid NOT NULL REFERENCES learning_recommendations(id) ON DELETE CASCADE`, `interview_id uuid NOT NULL REFERENCES interviews(id) ON DELETE CASCADE`, `created_at timestamptz NOT NULL`, primary key `(recommendation_id, interview_id)`). Unique index on `learning_recommendations (career_profile_id, dedupe_key)` (one row per profile gap, regardless of status), plus index on `(career_profile_id, status, recurrence_count DESC, updated_at DESC)`. `ReportModel`/`Report.schema.json` gain optional `recommendations` array of at most 5 items `{ competencyKey, skillKey?, title, activity, rationale }`. `ReportPrompts` receives the exact profile version's mapped skill keys per competency, asks for 1–5 concrete activities tagged to planned competencies and optionally mapped skills, adds the static-review caveat for `codeWriting`/`codeReading`/`diagnoseDebug` turns or when the question/answer contains code (including a `live_voice` turn with code), and bumps `ReportPrompts.PromptVersion` to `"report-3"`. `ReportValidation.Normalize` additionally receives `competencySkillKeys` (the profile version mapping) and builds `ReportRecommendationView` entries: competency must be in the plan; `title`/`activity`/`rationale` are trimmed and non-empty (title ≤160, activity ≤1000, rationale ≤500; longer text is truncated to `limit - 1` characters plus `…`, blank items dropped); an unlisted or wrongly-mapped `skillKey` becomes null; duplicates within one report by `(competencyKey, skillKey, lower(title))` keep the first; max 5 kept. The stored `ReportDocument` gains `recommendations`.

Dedupe key canonical algorithm: take trimmed `competencyKey` lowercased with `ToLowerInvariant`, trimmed `skillKey ?? ""` lowercased with `ToLowerInvariant`, and title with leading/trailing whitespace trimmed, internal whitespace runs collapsed to one ASCII space and lowercased with `ToLowerInvariant`; join those three with a single `\n`, encode UTF-8, SHA-256, and format as lowercase hex (64 chars). When a report row transitions to `completed` (the conditional `UPDATE` affects exactly 1 row and the report/recommendation writes share one DB transaction), `ReportService` materializes its recommendations for `interview.CareerProfileId` through `LearningRecommendationWriter.RecordAsync(interview, recommendations, now, ct)` using an atomic `INSERT ... ON CONFLICT (career_profile_id, dedupe_key) DO UPDATE ... RETURNING id` upsert (the result tells whether the row was newly inserted or conflicted) inside the caller's transaction:
- Newly inserted recommendation: insert with `recurrence_count = 1`, `status = 'active'`, `source_interview_id = interview.Id`, `last_source_interview_id = interview.Id`, `created_at = updated_at = now`; then insert `(recommendation.id, interview.Id, created_at)` into `learning_recommendation_sources` with `ON CONFLICT DO NOTHING`; no further recurrence increment is applied.
- Existing recommendation: first insert `(recommendation.id, interview.Id, created_at = now)` into `learning_recommendation_sources` with `ON CONFLICT DO NOTHING`. If no source row was added (this Interview already materialized this recommendation, e.g. a retry or A → B → A), make no changes at all: leave content, status, `completed_at`, `recurrence_count`, `last_source_interview_id` and `updated_at` untouched. If a source row was added, update `title`, `activity`, `rationale`, `skill_id`, `updated_at = now`, and `last_source_interview_id = interview.Id`; increment `recurrence_count` by 1; if `status = 'completed'`, set `status = 'active'` and `completed_at = NULL` (a newly recurring gap reactivates a completed recommendation); preserve `source_interview_id`.
This makes retries for the same Interview (including A → B → A) complete no-ops, counts recurrence by distinct source Interviews, and never relies on catching a unique violation inside a transaction. If recommendation materialization fails, roll back the report completion transaction so the report row stays pending/failed and the existing failure path can retry/mark it failed; a failed report writes no recommendations.

`GET /learning-recommendations?careerProfileKey={key}` returns a bare JSON array of active recommendations for that profile ordered by `recurrenceCount` descending, then `updatedAt` descending, then `id`, with `{ id, careerProfileKey, competencyKey, competencyDisplayName, skillId, skillKey, skillDisplayName, title, activity, rationale, recurrenceCount, status, sourceInterviewId, createdAt, updatedAt, completedAt }` (nullable skill fields when not set; `competencyDisplayName` from `career_competencies` or the key if missing). `POST /learning-recommendations/{id}/complete?careerProfileKey={key}` validates the profile first, then finds the recommendation by id scoped to that profile; returns 200 with the recommendation view after setting `status = completed`, `completed_at = now` and `updated_at = now`; completing an already-completed row returns the same 200 view; an unknown id or an id belonging to another profile returns 404 `LEARNING_RECOMMENDATION_NOT_FOUND` "Learning recommendation not found.". Completed recommendations are not returned by GET.

**R9 - Web C# coding workspace.** Add `@monaco-editor/react` with its required Monaco dependency using the latest stable npm versions. Add a browser-only Monaco-backed `CodeEditor` component (client-only dynamic import so Monaco is never bundled server-side) and a controlled presentational `CodeAnswerForm` used by `InterviewRoom` in place of `AnswerForm` when the newest Turn's `questionType` is `codeWriting`; all other turns keep the textarea `AnswerForm`. `InterviewRoom` continues to own draft autosave, submit, busy/locked and retry state; `CodeAnswerForm` receives the same `value`/`onChange`/`busy`/`locked`/`savedAt`/`onSubmit` props, enforces the 20,000-character maximum by ignoring/rejecting edits that would exceed it (keeping the previous value and keeping the visible count), and does not submit while over limit. The editor has accessible label/description, follows the active light/dark theme (or a documented fixed Monaco theme), and shows this notice beside the editor: "Static review only — your code is not compiled or run, and tests are not executed." The code answer is submitted as the Turn answer text through the existing `/answers` route. AI Engineer never gets a Monaco editor because its blueprint has no `codeWriting`; voice sessions never show Monaco because voice plans exclude `codeWriting`. Tests mock Monaco and cover the form and the `codeWriting` switch.

**R10 - Progress & Insights page.** Rewrite the Progress & Insights server page to read the new progress endpoints instead of aggregating all reports in the page: load `/career-profiles` for profile pills and selected profile (an absent or unknown `?profile=` falls back to the first active profile), then `/progress/overview`, `/progress/skills` and `/learning-recommendations` for that profile. Handle Unauthorized with the existing sign-in redirect and NotReady with `ConnectingShell`; preserve profile isolation (one profile at a time). Empty states: no active profiles shows a no-profiles message; a profile with no completed reports shows its catalogue/recommendations and a "no completed reports" message without a score or trend. Show the latest comparable score whenever `latest` is non-null (even with one comparable report), the previous score and delta only when `delta` is non-null, and a caveat that only comparable interviews (same profile, target level and rubric version) are trended. Show the dimension breakdown (weakest first), recurring gaps with evidence links to the latest Interview report, recent reports with a Comparable/Not comparable label, the skill catalogue (collapsed by default) with proficiency label or "Not yet assessed", source, confidence, evidence/qualifying counts, last assessed date, a History disclosure listing date, source, proficiency, confidence, evidence/explanation and an Interview link when present, and a manual proficiency form (label select + required explanation, submits the PUT route). Show active learning recommendations with their competency/skill tag, activity, rationale, recurrence count and a Mark complete action (calls the complete route with `careerProfileKey`). Use existing design tokens/components and accessible form labels/buttons. Tests cover profile switching fallback, conservative trend display with zero/one/two comparable reports, skill labels/confidence/history, manual adjustment, recommendation completion, empty states, redirect and NotReady.

**R11 - Integrity, deletion and privacy.** No hidden rubric text, system prompts, raw model output or private directive notes are returned by progress/recommendation APIs; returned assessment evidence and recommendation text are the user-facing stored fields. No profile progress query or write crosses career profile ids. Changing the current profile version changes the visible skill catalogue mapping for live views only; existing assessments and recommendations retain their stored profile id and competency/skill ids, and skills removed by the new version stay stored but hidden until mapped again (an explicit tested expectation). Deleting an interview cascades its AI skill assessments and `learning_recommendation_sources` rows; recommendations keep their text with `source_interview_id`/`last_source_interview_id` set null. `DELETE /data` deletes all skill assessments (including manual rows), recommendation sources and learning recommendations before/with the rest of the data reset.

**R12 - Verification and documentation.** EF Core migration adds the new tables, indexes and constraints; schema migration tests cover them. Unit tests cover profile v2 validation, coding/static-review prompt guidance, evaluation skill assessment normalization, proficiency threshold/median/manual rules, report recommendation normalization and dedupe/recurrence, and progress query rules. Integration tests cover all new endpoints, profile isolation, comparability, skill assessments persisted/replaced from evaluations, recommendations materialized on completed reports, deletion behavior, auth/antiforgery/validation/404 cases. Web tests cover Monaco code form and the rewritten progress page. Run the .NET unit and integration suites, web Vitest, TypeScript, ESLint and the production web build where feasible. Update `docs/API_SPEC.md` (including the comparable "latest attempt completed" rule), `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, `docs/AI_INTEGRATION.md`, `docs/AI_INTERVIEWER_GUIDELINES.md`, `docs/DECISION_LOG.md` (add Phase 3 decisions and narrow D-042's Monaco-in-voice note), `docs/PRODUCT_SPEC.md` (confidence stored as low/medium/high label rather than numeric; note discovered-skill merge/hide remains deferred beyond Phase 3), `docs/ROADMAP.md` and `docs/IMPLEMENTATION_CHECKLIST.md` when complete.

## 2. Decisions

- Coding exercises use `codeWriting` only where the profile declares C# static review, and only for text-channel Interviews; voice plans remove and renormalize `codeWriting` away. No execution, compiler or test runner exists in MVP.
- AI Engineer Python snippets stay text-only inside ordinary question text; no Python editor or Python-specific exercise template is added.
- Numeric rubric scores and skill proficiency stay separate; proficiency is the evaluator's level-independent label, changed only by the median of the last 3 qualifying assessments from at least 2 Interviews, with manual overrides stored as history rows.
- Learning Mode and low-confidence assessments are retained as evidence but never change proficiency or comparable trends.
- Progress trends and the existing report comparable list use the same rule: only an ended Interview whose latest report attempt is completed with a numeric overall, same profile, target level, rubric version and Interview Mode, excluding `ai_assessed`, and only two such reports produce a delta.
- Learning recommendations are tagged to the profile and competency/skill, deduplicated by a canonical key per profile, reactivate when a completed gap recurs, and count recurrence by distinct source Interviews in `learning_recommendation_sources`.
- Existing stored evaluations/reports are not backfilled with skill assessments; historical skills start as Not yet assessed.
- Discovered-skill auto-add/merge/hide is not part of the Phase 3 roadmap tasks and stays deferred; `PRODUCT_SPEC.md` wording is reconciled in R12 docs.

## 3. Out of scope

- Code compilation, execution, test runners, sandboxing or Python editor modes.
- New Career Profile versions beyond the .NET Backend Engineer v2 coding question mix; AI Engineer stays v1.
- Admin/authoring APIs for profiles, skills or discovered-skill merging (Discovered Skills remain out of scope).
- Pagination of progress or recommendation lists; no queued/background workers or AI call for recommendation generation beyond the report call.
- Changes to Phase 2 voice behavior; voice sessions keep `voice-live-2`, do not receive coding exercises, and keep their stored plan snapshots.
- Existing evaluations/reports backfill, discovered-skill merge/hide, or skill-catalogue authoring APIs.
