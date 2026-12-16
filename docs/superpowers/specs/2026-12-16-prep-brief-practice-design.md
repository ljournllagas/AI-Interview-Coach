# Prep Brief Targeted Practice and Behavioral STAR Drills

**Tier:** Full · **Status:** draft · **Branch:** phase-4-enhancements (from main)

**Goal:** Turn a Prep Brief's likely interview questions into first-class Practice Drills that work without a prior ended Interview, including behavioral questions with STAR-aware evaluation feedback, and feed evaluated Practice Drill outcomes back into regenerated Prep Briefs. A candidate can practise a job-specific likely question directly from the Job Description page, answer it, receive rubric-based feedback and an improved answer, try again with one click, and regenerate the Prep Brief so its interview evidence reflects the new practice evidence.

Product and domain context: `docs/PRODUCT_SPEC.md` §5-7, `docs/API_SPEC.md` §5-7, `docs/DATABASE_SCHEMA.md`, `docs/AI_INTERVIEWER_GUIDELINES.md`, `docs/AI_INTEGRATION.md`, `docs/DESIGN_SYSTEM.md`, `GLOSSARY.md`, `docs/DECISION_LOG.md` (D-044, D-065, D-066, D-067, D-069, D-070).

## 1. Requirements

**R1 - Practice Drill persistence for Prep Brief questions.** Add an EF Core migration (`PrepBriefPracticeDrills`) extending `practice_drills`:
- make `source_interview_id` and `source_turn_id` nullable (their existing `ON DELETE CASCADE` foreign keys remain);
- add `source_prep_brief_id uuid NULL REFERENCES prep_briefs(id) ON DELETE CASCADE`;
- add `source_question_index int NULL`;
- add check constraint `ck_practice_drills_source`: `((source_interview_id IS NOT NULL AND source_turn_id IS NOT NULL AND source_prep_brief_id IS NULL AND source_question_index IS NULL) OR (source_interview_id IS NULL AND source_turn_id IS NULL AND source_prep_brief_id IS NOT NULL AND source_question_index IS NOT NULL))`;
- add index `ix_practice_drills_source_prep_brief_id` on `source_prep_brief_id`.

Update the `PracticeDrill` entity and configuration, `docs/database/schema.sql` and `docs/DATABASE_SCHEMA.md` (schema version `1.7`). Existing Interview-sourced Practice Drills remain valid. Deleting a Prep Brief cascades to its Practice Drills; deleting the Job Description or Resume cascades to Prep Briefs and therefore their drills; `DELETE /api/v1/data` leaves zero Practice Drills.

**R2 - Create a Practice Drill from a Prep Brief likely question.** Add authenticated, antiforgery-protected `POST /api/v1/prep-briefs/{id:guid}/practice-drills` accepting `{ questionIndex }` (nullable integer; malformed JSON/binding is the existing 400 binding validation). The authoritative validation order is:
1. `questionIndex` is null or negative → 400 validation field `questionIndex` "Choose a likely question to practise.";
2. unknown Prep Brief id → 404 `PREP_BRIEF_NOT_FOUND` "Prep brief not found.";
3. AI consent not current → 403 `CONSENT_REQUIRED` "AI consent is required.";
4. stored Prep Brief content cannot be read or `questionIndex` is greater than or equal to `content.likelyQuestions.Count` → 400 validation field `questionIndex` "Choose a likely question from this prep brief.";
5. the Prep Brief's Career Profile has no persisted version row (should be impossible through the schema) → 404 `CAREER_PROFILE_NOT_FOUND` "Career Profile not found.".

On success create one `PracticeDrill` row with `status = 'ready'`, `source_interview_id = null`, `source_turn_id = null`, `source_prep_brief_id = brief.Id`, `source_question_index = questionIndex`, `career_profile_id = brief.CareerProfileId`, `career_profile_version_id` = the profile's current published version when a published current version exists, otherwise its newest version ordered by `version_number` descending then `published_at` descending, `question` = the normalized question text, `question_type` = the normalized `kind` (`technical` or `behavioral`), `competency_key = 'prep-brief'`, `target_level = 'ai_assessed'`, `judged_level = 'mid'`, and server clock timestamps. Multiple drills may be created for the same brief question; each creation is a new attempt and makes no AI call. Return 201 with `Location: /api/v1/practice-drills/{id}` and the view in R3. No Interview, reservation, Progress or Prep Brief row is created or modified.

**R3 - Practice Drill view and evaluation reuse for brief drills.** Extend `PracticeDrillView` with `sourceKind` (`"interview"` for Interview-sourced drills, `"prep_brief"` for Prep Brief drills), `sourcePrepBriefId` (`Guid?`), `sourceQuestionIndex` (`int?`) and `sourceJobDescriptionId` (`Guid?`); `sourceInterviewId` and `sourceTurnId` become nullable. Existing fields keep their names. For Interview-sourced drills all prior behaviour and values are unchanged (`sourceKind = "interview"`, new fields null). For Prep Brief drills:
- `sourceInterviewId`, `sourceTurnId` and `original` are always null, even after evaluation;
- `sourceInterviewTitle` is the linked Job Description's trimmed title, or "Untitled job description" when blank;
- `sourceJobDescriptionId` is the linked Job Description id;
- `careerProfileKey`, `careerProfileDisplayName` come from the Prep Brief's Career Profile and its exact snapshotted profile version; `competencyKey` is `"prep-brief"` and `competencyDisplayName` is "Prep brief question".

Answer submission (`POST /api/v1/practice-drills/{id}/answers`) and evaluation retry (`POST /api/v1/practice-drills/{id}/evaluate`) keep the exact R4/R6 rules of the Practice Drills spec, including locking, replay, 409s, child-scope usage-ledger isolation and leaving `status = answered` on AI failure. Evaluation still uses `EvaluationPrompts`, the Rubric snapshot for the drill's exact profile version, no mapped skills for `competency_key = 'prep-brief'`, and `EvaluationValidation.Normalize`. Directives and skill assessments remain unpersisted. Prep Brief drills do not create Interviews, reservations, Progress rows or skill assessments, and are absent from Interview history, Progress overview/skills, comparable cohorts and learning recommendations.

**R4 - Behavioral STAR evaluation guidance.** In `EvaluationPrompts.UserContent`, when `input.QuestionType == "behavioral"`, add one instruction: this is a behavioral interview question; judge whether the answer gives a specific, believable example with the candidate's own actions and a clear result; the improved answer must follow Situation, Task, Action, Result (STAR) structure. Non-behavioral prompts are unchanged. Bump `EvaluationPrompts.PromptVersion` to `"answer-eval-4"`; update current-version assertions in existing tests (`EvaluationPromptsTests`, `EvaluationTests`, `PracticeDrillTests`) and documentation (`docs/API_SPEC.md`, `docs/AI_INTEGRATION.md`). No schema change is needed for this version bump; existing stored evaluations retain their stored prompt version.

**R5 - Prep Brief evidence from evaluated Practice Drills.** Extend the Prep Brief prompt input and Progress evidence so regenerated Prep Briefs see completed practice outcomes. Bump `PrepBriefPrompts.PromptVersion` to `"prep-brief-2"`.
- `PrepBriefService.LoadContextAsync` reads up to 5 evaluated `practice_drills` rows for the profile (`career_profile_id = profile.ProfileId`, `status = 'evaluated'`, `evaluation IS NOT NULL`), ordered `evaluated_at` descending then `id` descending, selecting question, question type and stored evaluation JSON. It parses each evaluation into up to 3 weaknesses and up to 5 dimension score strings `${displayName}: ${score 0.0}` for dimensions with `assessed = true` and numeric score; malformed stored JSON contributes no weaknesses/scores rather than failing brief generation.
- `PrepBriefPromptInput` gains `IReadOnlyList<PrepBriefDrillEvidence> PracticeDrills` (with question, question type, weaknesses and dimension scores). `PrepBriefPrompts.ProgressSummary` appends a deterministic `Practice drills:` section: `Practice drills: None.` when empty, otherwise one entry per drill (max 5) with the question capped 200, question type capped 40, weaknesses (max 3, each capped 200, `Weaknesses: None.` when empty) and scores (max 5, each capped 80, `Scores: None.` when empty), all marker-escaped like other evidence. The existing 4000-character Progress evidence cap truncates the whole summary as before. The prompt still emits exactly five fenced untrusted blocks; no new block is added.
- Because `input_hash` hashes the exact prompt `UserContent`, a newly evaluated drill changes the nested Prep Brief GET hash and prompt version: older or uninformed briefs return 404 until regenerated; `GET /api/v1/prep-briefs/{id}` still returns stored briefs by id. No Prep Brief rows are rewritten.

**R6 - Prep Brief panel practice action and landing anchor.** In `PrepBriefPanel` (`web/src/components/prep-briefs/prep-brief-panel.tsx`), render the panel root with `id="prep-brief"` (or an equivalent single wrapping element with that id) so `/job-descriptions/{id}#prep-brief` lands on it. For every rendered likely interview question, add a `Practice this` button. Rules:
- starting a practice drill posts `POST /api/v1/prep-briefs/{brief.id}/practice-drills` with body `{ questionIndex: index }` and navigates to `/practice/{drillId}` on success using the App Router;
- while a creation request is in flight, all `Practice this` buttons are disabled, the active button has `aria-busy="true"` and label `Starting.`, and duplicate clicks do not start another request;
- failure shows a `role="alert"` message using `userMessage(caught, "Couldn't start a practice drill. Try again.")` and re-enables the actions;
- keep existing panel behaviour, selects, generate/regenerate and disabled precedence intact; works from 320px up with existing Stagecraft tokens/components and accessible names.

**R7 - Practice Drill page for brief drills.** In `web/src/components/practice/practice-drill-room.tsx` and `web/src/lib/practice/types.ts`:
- extend the client view type with `sourceKind`, `sourcePrepBriefId`, `sourceQuestionIndex`, `sourceJobDescriptionId` and nullable `sourceInterviewId`/`sourceTurnId`;
- for `sourceKind === "prep_brief"`, show a back link `Back to prep brief` to `/job-descriptions/{sourceJobDescriptionId}#prep-brief` instead of `Back to report`; context still shows source title, profile, competency "Prep brief question", and the existing level labels (`Target: AI-assessed`, `Judged at: Mid-level`);
- when evaluated with `original === null`, do not render the `Before and after` card; render the existing strengths (`What worked`), weaknesses (`What to improve`) and improved answer (`Stronger answer`) cards and the evaluated answer view where applicable;
- `Try again` for a brief drill posts `POST /api/v1/prep-briefs/{sourcePrepBriefId}/practice-drills` with `{ questionIndex: sourceQuestionIndex }` and navigates to the new drill; for Interview drills keep posting to the existing Interview/Turn route; busy/error/404 rules and fallbacks stay unchanged;
- existing Interview drill rendering and tests remain green.

**R8 - Documentation.** Update `docs/API_SPEC.md` for the new Prep Brief practice creation route, view fields/source types, evaluation `answer-eval-4` behavioral rule, Prep Brief `prep-brief-2` prompt input/drill evidence/hash implications; update `docs/AI_INTEGRATION.md` prompt versions (`answer-eval-4`, note `prep-brief-2` if Prep Brief prompts are described there); update `docs/DATABASE_SCHEMA.md` (version `1.7`) and `docs/database/schema.sql`; update `docs/SECURITY_PRIVACY.md` §5 to note that Practice Drill derived evidence is included in Prep Brief generations under the existing AI Consent categories and that version `2026-12-10` remains unchanged; append D-071 to `docs/DECISION_LOG.md`; keep exactly one `Practice Drill` and one `Prep Brief` entry in `GLOSSARY.md` (no duplicates).

## 2. Design

### 2.1 Persistence and source polymorphism

`practice_drills` already stores immutable snapshots of question, competency, type and levels plus an answer/evaluation pair. Adding nullable `source_prep_brief_id` and `source_question_index` with a check constraint keeps Interview drills unchanged while allowing a Prep Brief question to be snapshotted into the same table and evaluated through the same locked pipeline. The check constraint guarantees a drill has exactly one source shape; cascades mirror ownership (delete a brief or its job/resume, delete its drills). Prep Brief drills use the neutral `prep-brief` competency with no mapped skills, `ai_assessed` target and `mid` judged level because a likely question has no source Interview evaluation or target level; the existing Evaluation prompt accepts that context and scores only dimensions the answer evidences.

### 2.2 Prompt and evidence flow

Behavioral questions use the same Evaluation schema and rubric, with one added STAR instruction; the prompt version bumps so stored evaluations identify the prompt that produced them. Prep Brief generation already hashes its exact prompt user content; adding deterministic recent drill outcomes to the progress evidence makes new practice change the hash naturally, so the existing nested GET returns 404 until the user explicitly regenerates. Stored briefs are never edited or deleted by this flow. No new AI call is introduced by creating a drill from a brief; the only AI calls remain explicit generation/evaluation calls.

### 2.3 UI flow

The Prep Brief panel owns a per-question practice action. It snapshots the brief question server-side by index, so the client cannot inject arbitrary drill text and repeated clicks create independent attempts safely. Navigating to `/practice/{id}` reuses the existing room; brief drills show a back link to the anchored panel and omit the before/after comparison because there is no original answer. After evaluation, `Try again` creates a fresh brief drill from the same question index. Regenerating the Prep Brief picks up the evaluated drill evidence.

## 3. Decisions

- Extend `practice_drills` with nullable Interview source columns and `source_prep_brief_id`/`source_question_index` plus a source-shape check constraint, rather than creating a second drill table or faking an Interview/Turn. (default)
- Create brief drills from a zero-based `questionIndex` against immutable stored brief content, with no AI question generation and no client-supplied question text. (default)
- Use `competency_key = 'prep-brief'` with no mapped skills, `target_level = 'ai_assessed'` and `judged_level = 'mid'` for brief drills; return `competencyDisplayName = "Prep brief question"` and `original = null`. (default)
- Apply a behavioral-only STAR instruction in `EvaluationPrompts` and bump the prompt version to `answer-eval-4`; keep the Evaluation schema and rubric dimensions unchanged. (default)
- Include up to 5 recent evaluated drills (question, type, weaknesses and dimension scores) inside the existing Progress evidence block of `PrepBriefPrompts` and bump `prep-brief-2`; nested GET naturally 404s until regeneration after practice. (default)
- Require current AI consent for brief drill creation like Interview drill creation; reading drills still requires no consent. (default)
- Keep gap-generated drills, drill lists, drill-driven Progress/skill updates and coding execution out of this feature. (default)

## 4. Out of scope

- AI-generated drill questions from a Prep Brief gap, requirement or study action; only existing `likelyQuestions` entries can be practised.
- Listing Prep Brief drills, drill history, deleting individual drills, or showing per-question drill outcomes inside the Prep Brief panel before regeneration.
- Changing the Evaluation rubric dimensions, adding a STAR score dimension, or changing report scoring/normalization.
- Updating Proficiency, skill evidence, Progress trends, learning recommendations or comparable cohorts from Practice Drills.
- Editing or rewriting stored Prep Briefs, backfilling old prompt versions, or changing `GET /api/v1/prep-briefs/{id}`.
- Python/C# code execution, test runners, or hands-on coding drills (separate enhancement).
- Background jobs, streaming, automatic regeneration after a drill, or voice drills.

## 5. Verification approach

- Unit tests: `EvaluationPrompts` behavioral instruction present only for `behavioral` question type and version `answer-eval-4`; `PrepBriefPrompts` version `prep-brief-2`, exact five fences, deterministic `Practice drills:` summary with no-evidence/empty-weakness/empty-score cases, per-item caps, marker escaping and total 4000 cap.
- Integration tests (`PrepBriefPracticeTests`/existing bases): brief drill creation validation order and exact codes/details (missing/negative index, unknown brief, consent, corrupt/out-of-range index, malformed body), auth/antiforgery, successful view snapshot (sourceKind, sourcePrepBriefId, index, sourceJobDescriptionId, title/profile/competency/levels, no Interview/reservation/Progress writes), `GET /practice-drills/{id}`, answer/evaluate reuse with behavioral prompt version `answer-eval-4` and no original, Try-again creation, multiple attempts, cascade delete of brief and JD/resume, `DELETE /data`; Prep Brief generation includes up to 5 evaluated drill summaries and bump `prep-brief-2`, changes hash after evaluation, nested GET 404 until regenerate, by-id read unchanged; existing Practice Drill and Prep Brief tests updated for prompt versions/response fields.
- Web tests: `PrepBriefPanel` renders `Practice this` per likely question, posts correct body, disables all while busy, busy label/aria-busy, navigates on success, alert/fallback and re-enable on failure, keeps existing panel tests green; `PracticeDrillRoom` brief-source back link, no before/after when original null, evaluation cards, Try again posts brief route, existing Interview drill tests updated for nullable source ids/type; page test for `/job-descriptions/[id]` unaffected.
- Gates: `dotnet test`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`; targeted integration tests before full run.
