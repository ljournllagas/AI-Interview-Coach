# Practice Drills - Re-answer and Improve Weak Answers

**Tier:** Full · **Status:** approved · **Branch:** phase-4-enhancements (from main)

**Goal:** Turn the report from a read-only diagnosis into an improvement loop. From any graded question in an ended Interview, the candidate can start a Practice Drill, re-answer that exact question, receive a new Evaluation scored with the same Rubric and the product's current Evaluation prompts/pipeline (stored prompt version recorded on the Drill), and compare the original and new attempts side by side.

Product and domain context: `docs/PRODUCT_SPEC.md` §5-6, `docs/API_SPEC.md`, `docs/DATABASE_SCHEMA.md`, `docs/AI_INTERVIEWER_GUIDELINES.md`, `docs/DESIGN_SYSTEM.md`, `GLOSSARY.md`, and `docs/DECISION_LOG.md` (D-066, D-067).

## 1. Requirements

**R1 - Practice Drill persistence.** Add a `practice_drills` table and matching EF Core entity/configuration/migration. Columns:
- `id uuid PRIMARY KEY DEFAULT gen_random_uuid()`;
- `source_interview_id uuid NOT NULL REFERENCES interviews(id) ON DELETE CASCADE`;
- `source_turn_id uuid NOT NULL REFERENCES interview_turns(id) ON DELETE CASCADE`;
- `career_profile_id uuid NOT NULL` and `career_profile_version_id uuid NOT NULL`, referencing the same Career Profile and Career Profile version as the source Interview with `ON DELETE RESTRICT` (mirror Interview's composite reference to `career_profile_versions`);
- `question text NOT NULL`;
- `competency_key varchar(120) NOT NULL`;
- `question_type varchar(40) NOT NULL`;
- `target_level varchar(20) NOT NULL` with check constraint `junior|mid|senior|architect|ai_assessed`;
- `judged_level varchar(20) NOT NULL` with check constraint `junior|mid|senior|architect`;
- `status varchar(20) NOT NULL DEFAULT 'ready'` with check constraint `ready|answered|evaluated`;
- `answer_id uuid NULL`, `answer text NULL`, `answered_at timestamptz NULL`;
- `evaluation jsonb NULL` holding the normalized Practice Drill Evaluation shape;
- `model_id varchar(120) NULL`, `prompt_version varchar(40) NULL`, `evaluated_at timestamptz NULL`;
- `created_at timestamptz NOT NULL`, `updated_at timestamptz NOT NULL`.

Indexes on `source_interview_id` and `source_turn_id`. Deleting the source Interview or source Turn cascades to its Practice Drills. Deleting all data through `DELETE /api/v1/data` also leaves zero Practice Drills (Interviews and Turns are removed, so the cascade applies). Add the entity to `AppDbContext` and the table to `docs/database/schema.sql` and `docs/DATABASE_SCHEMA.md`.

**R2 - Practice Drill creation.** Add authenticated, antiforgery-protected `POST /api/v1/interviews/{id:guid}/turns/{turnId:guid}/practice-drills` with no request body. It loads the source Interview, the Turn belonging to that Interview, and the Turn's stored `AnswerEvaluation`. Failures, in this order, with fixed details:
- unknown Interview → 404 `INTERVIEW_NOT_FOUND` "Interview not found.";
- missing Turn or Turn belonging to another Interview → 404 `TURN_NOT_FOUND` "Turn not found.";
- AI consent not current → 403 `CONSENT_REQUIRED` "AI consent is required.";
- source Interview status not `ended`, source Turn has a blank Answer, or the Turn has no AnswerEvaluation → 409 `PRACTICE_DRILL_SOURCE_NOT_ELIGIBLE` "Only a graded question from an ended interview can be practised."

On success create one Practice Drill row with `status = 'ready'`, snapshot `question`, `competency_key`, `question_type`, `target_level` from the source Interview, and `judged_level` from the stored source AnswerEvaluation. Multiple Drills may be created for the same source Turn; each creation is a new attempt. Creation makes no AI call, creates no Interview, and does not check or block on an open Interview. Return 201 with `Location: /api/v1/practice-drills/{id}` and the Practice Drill view (R3).

**R3 - Practice Drill read API.** Add authenticated `GET /api/v1/practice-drills/{id:guid}` returning 404 `PRACTICE_DRILL_NOT_FOUND` "Practice drill not found." when absent, otherwise the Practice Drill view:
- `id`, `status`, `sourceInterviewId`, `sourceTurnId`, `sourceInterviewTitle` (`target_role_title` of the source Interview, or "Interview" when blank), `careerProfileKey`, `careerProfileDisplayName` (snapshot display name from the source Profile version), `competencyKey`, `competencyDisplayName` (from the exact Profile version's competency mapping, falling back to `competencyKey`), `question`, `questionType`, `targetLevel`, `judgedLevel`, `answer`, `answerId`, `answeredAt`, `evaluatedAt`, `evaluation`, `original`, `createdAt`, `updatedAt`.
- `evaluation` is `null` unless `status = 'evaluated'`. When present it has `dimensions` (same shape as the report Evaluation: `key`, `displayName`, `score`, `assessed`, `evidence`), `strengths`, `weaknesses`, `improvedAnswer`. It never contains a Directive or Directive note.
- `original` is `null` unless `status = 'evaluated'`. When present it is `{ answer, evaluation }`: the source Turn's saved Answer and the source Turn's stored AnswerEvaluation projected into the same evaluation shape.
- All dates are camelCase ISO-8601 JSON, matching existing endpoints.

**R4 - Answer submission and evaluation.** Add authenticated, antiforgery-protected `POST /api/v1/practice-drills/{id:guid}/answers` accepting the existing `AnswerInput` JSON shape `{ answerId, text }`. The following order is authoritative:
1. Validate `answerId` is a GUID → 400 validation field `answerId` "Provide an answer id.";
2. Load the Drill → 404 `PRACTICE_DRILL_NOT_FOUND` "Practice drill not found.";
3. Replay: when the Drill already has this `answerId`, return 200 with the current view without validating `text`, changing the answer, or calling AI (existing Interview replay also ignores `text`);
4. When the Drill has any stored answer (`answer_id` or `answer` not null) with a different `answerId` (including `answered` or `evaluated`) → 409 `PRACTICE_DRILL_ALREADY_ANSWERED` "This drill already has an answer.";
5. Validate trimmed `text` is 1-20,000 characters → 400 validation field `text` "Write between 1 and 20,000 characters.";
6. Atomically claim the answer with `UPDATE practice_drills SET answer = trimmedText, answer_id = answerId, answered_at = now, updated_at = now, status = 'answered' WHERE id = @id AND status = 'ready' AND answer IS NULL AND answer_id IS NULL`. If it affects zero rows, reload the Drill: when the row no longer exists (for example the source Interview was cascade-deleted concurrently) return 404 `PRACTICE_DRILL_NOT_FOUND` "Practice drill not found."; otherwise return 200 current view immediately when the stored `answerId` equals the request (no AI call and no waiting on any in-flight evaluation), otherwise 409 `PRACTICE_DRILL_ALREADY_ANSWERED`. This makes one winner among concurrent `/answers` calls and prevents overwriting an answer; only the winner proceeds to step 7.
7. Run the Practice Drill evaluation (R5) under the Drill row lock rule in R6. On success persist `evaluation`, `modelId`, `promptVersion = EvaluationPrompts.PromptVersion`, `evaluatedAt = now`, `updatedAt = now`, `status = 'evaluated'`, and return 200 with the updated view. On AI failure return the mapped AI error (403 consent, 409 budget, 502/503 provider/invalid output) and leave the saved answer with `status = 'answered'` so evaluation can be retried.

**R5 - Reuse the existing Evaluation pipeline.** Practice Drill evaluation loads the Rubric snapshot for the Drill's exact `career_profile_version_id` and the skill mappings for the Drill's `competency_key` from that exact version, then calls `IGenerativeAIProvider.GenerateStructuredAsync<EvaluationModel>` with:
- `OperationId = PracticeDrillService.OperationId(drill.Id, answerId)` returning `practice-drill:{drill.Id}:eval:{answerId}:gen:{8 random hex characters}`; the per-call suffix is unique so every AI attempt, including retries, gets its own usage-ledger row (matching `EvaluationPrompts.OperationId` and `GeminiProvider`'s `#attempt` suffixes). `TaskAlias = TaskAliases.TextReasoning`, `InterviewId = null`;
- `EvaluationPrompts.SystemInstruction`, `EvaluationPrompts.UserContent(new EvaluationPromptInput(question, answer, competencyKey, questionType, targetLevel, judgedLevel, rubric, mappedSkills))`, and `EvaluationPrompts.SchemaJson`.

**Usage-ledger isolation:** the provider call and its usage-ledger write run in a child DI scope created with `IServiceScopeFactory.CreateAsyncScope()`, resolving `IGenerativeAIProvider` from that child scope (its scoped `IUsageLedger` and `AppDbContext` use a separate database connection and transaction). The lock transaction in R6 owns only the `practice_drills` row lock and final update on the service's main `AppDbContext`. Because `GeminiProvider` records usage through `IUsageLedger` inside the child scope, the usage row commits independently before the provider returns or throws; rolling back the lock transaction on an AI failure or `AI_OUTPUT_INVALID` must leave that usage row intact. The child scope is disposed after each call.
Normalize with `EvaluationValidation.Normalize(model, rubric, drill.Id, competencyKey, judgedLevel)`. Zero usable dimensions returns 502 `AI_OUTPUT_INVALID` "The AI provider returned output that could not be used." and leaves the Drill `answered` with no evaluation. On success serialize the normalized dimensions/strengths/weaknesses/improvedAnswer as the Drill evaluation JSON (Directive discarded; no skill assessments are written). Each AI call is recorded in the existing usage ledger through the provider; no Interview budget reservation is created or modified.

**R6 - Evaluation retry and concurrency.** Add authenticated, antiforgery-protected `POST /api/v1/practice-drills/{id:guid}/evaluate` with no body. Unknown Drill → 404 `PRACTICE_DRILL_NOT_FOUND` "Practice drill not found."; `ready` → 409 `PRACTICE_DRILL_NOT_ANSWERED` "Answer this question before evaluating."; `evaluated` → 200 current view without an AI call; `answered` → run R5 and return the updated view or the mapped AI error leaving `status = 'answered'`. Evaluation runs inside a transaction on the service's main `AppDbContext` that first locks the Drill row with `SELECT ... FOR UPDATE`; if the row no longer exists (cascade-deleted concurrently) it rolls back/releases and returns 404 `PRACTICE_DRILL_NOT_FOUND` "Practice drill not found."; after acquiring the lock it re-reads the row: if `evaluated` it rolls back/releases and returns the current view with no AI call; if `ready` it rolls back/releases and returns 409 `PRACTICE_DRILL_NOT_ANSWERED`; only `answered` calls AI using the child scope from R5, then updates `practice_drills` in the lock transaction and commits. On AI failure or `AI_OUTPUT_INVALID` the lock transaction rolls back (leaving `status = 'answered'`) while the child-scope usage-ledger row stays committed. A concurrent `/evaluate` waits on the lock and, when the first succeeds, re-reads `evaluated` and returns that view without a second AI call or a second usage row; if the first failed, the row remains `answered` and the next waiter may retry with its own unique OperationId suffix. `/answers` step 7 uses this same locked evaluation path so a client-triggered `/evaluate` cannot race the in-flight `/answers` evaluation. `/answers` step 6 commits its short answer-claim update before evaluation starts, so readers during evaluation see `status = 'answered'` and may submit `/evaluate`, which blocks on the lock until the in-flight evaluation settles as described. A duplicate `/answers` with the same `answerId` does not enter the locked evaluation path: per R4 step 3 (replay) or step 6 (lost claim race) it returns the current view immediately.

**R7 - Report entry point.** In `web/src/components/interviews/report-view.tsx`, each per-question review item gets a `Re-answer this question` button in the expanded evaluation area (`print:hidden`). Pressing it calls the R2 endpoint for the current Interview and question, shows a busy state while creating, and navigates to `/practice/{drillId}` on success. A failure shows a `role="alert"` message with the API error via `userMessage(caught, "Couldn't start a practice drill. Try again.")` and keeps the reader on the report. Only render the button when the report is completed and the question has an evaluation; the existing report tests remain green.

**R8 - Practice Drill page.** Add route `web/src/app/(app)/practice/[id]/page.tsx` and a client component under `web/src/components/practice/`. The server page reads `GET /api/v1/practice-drills/{id}` through `serverApiJson`, redirecting unauthenticated readers to `/signin?returnUrl=...`, rendering `ConnectingShell` for `NotReadyError`, and `notFound()` for 404. The page shows:
- a back link to the source report (`/interviews/{sourceInterviewId}#report-questions`), the heading "Practice drill", and context: source interview title, Career Profile display name, competency display name, and formatted target/judged level using the existing labels `junior`→"Junior", `mid`→"Mid-level", `senior`→"Senior", `architect`→"Architect", `ai_assessed`→"AI-assessed" (so an `ai_assessed` drill shows "Target: AI-assessed" and "Judged at: Mid-level" from its separate `judged_level` snapshot);
- the question in a readable card;
- when `status` is `ready`: an answer form reusing `AnswerForm` (empty draft), submit posts R4 using a `crypto.randomUUID()` answerId generated once per draft and reused when the same draft is resubmitted after a failed request; no original answer, original evaluation, strengths, weaknesses, or improved answer is visible;
- when `status` is `answered`: a retry state that keeps the submitted answer visible and offers `Retry evaluation` posting R6; after a submission error the client refreshes `GET` to discover whether the answer was saved and shows this retry state when it was; if the refresh shows the Drill is still `ready`, the form returns with the draft preserved and the same answerId;
- when `status` is `evaluated`: the new evaluation with its strengths, weaknesses, and improved answer; a before/after comparison of every original and new dimension (matched by dimension key; a dimension present on only one side or unassessed shows "Not assessed" on the missing/unassessed side, the name from the new side when present or the original side otherwise, and the delta as `+N`, `-N` or `0` only when both sides are assessed numeric scores, otherwise "Not comparable"), the original and new answers, a link back to the source report, and a `Try again` button that creates a fresh Drill from the same source Interview and Turn and navigates to it.
- Action busy and error rules: every action button disables and sets `aria-busy` while its request runs, and a second click cannot start another request. Failures show a `role="alert"` message using the API error through `userMessage(caught, fallback)`: submit fallback "Couldn't submit your answer. Try again.", retry-evaluation fallback "Couldn't evaluate your answer. Retry evaluation. Try again.", and try-again fallback "Couldn't start another practice drill. Try again.". A failed retry or try-again keeps the current state and its controls enabled again. If the post-submit-error refresh `GET` fails with a network or 5xx error, show `role="alert"` with `userMessage(caught, "Couldn't refresh this practice drill. Your draft is kept. Try again.")`, restore the enabled ready form, and keep both the draft text and the same generated `answerId`. A 404 from `/answers`, `/evaluate`, the post-error refresh, or `Try again` (including a cascade delete of the source Interview) shows the inline error and an "Interview History" link to `/interviews`; for a 404 from the post-error refresh, the error plus Interview History link replace the form (the Drill is known to be gone, so the form is not restored). `notFound()` is used only for the initial route page load `GET` returning 404.
The page works at 320px and up, uses existing Stagecraft card/button/token classes, exposes labels, headings and alerts accessibly, and never displays the original improved answer before evaluation.

**R9 - Isolation and safety.** Practice Drills never appear in `GET /api/v1/interviews`, `/progress/overview`, `/progress/skills`, `/learning-recommendations`, comparable cohorts, report lists or budget reservations. They do not change any Proficiency or skill evidence in this feature. All Drill writes require authentication and the antiforgery filter; all reads require authentication. No answer or question text is logged. Existing Interview deletion, `DELETE /api/v1/data`, and tombstone behavior keep working; deleting a source Interview removes its Drills via cascade.

**R10 - Documentation.** Update `docs/API_SPEC.md` with the four endpoints (create, read, answers, evaluate), request/response shapes, error codes and replay/retry semantics; update `docs/DATABASE_SCHEMA.md` and `docs/database/schema.sql` with `practice_drills`; keep/verify the existing `Practice Drill` entry in `GLOSSARY.md` (no duplicate row); append a decision row to `docs/DECISION_LOG.md` recording that Drills are separate from Interviews, comparable trends, and Proficiency evidence in this feature.

## 2. Design

### 2.1 Why a separate Practice Drill table

Reusing `interviews` for drills would entangle drills with the single-open-Interview rule, budget reservations, report generation, history, and comparable/progress queries. A dedicated `practice_drills` table keeps drills isolated: cascade-deleted with their source Interview, never listed as Interviews, and unable to affect trends or Proficiency. The evaluation prompt and normalizer are still the same production pipeline, so scores are comparable to the source Evaluation and computed on the same Rubric snapshot.

### 2.2 Data flow

1. Report button → `POST /api/v1/interviews/{sourceInterviewId}/turns/{sourceTurnId}/practice-drills` → Drill row with snapshot question/competency/level and `status = 'ready'` → navigate to `/practice/{id}`.
2. Page submits answer → `POST /api/v1/practice-drills/{id}/answers` persists answer (`answered`), calls evaluation, normalizes and stores result (`evaluated`), returns view with `original`.
3. If AI fails, answer remains `answered`; retry calls `POST /api/v1/practice-drills/{id}/evaluate`; `Try again` creates a new Drill from the same source Turn.

### 2.3 Error and state handling

States are `ready`, `answered`, `evaluated`. A failed AI call is represented by HTTP error plus persisted `answered` state; a retry endpoint avoids losing the typed answer. A failed answer POST causes the client to refresh the Drill so a persisted answer surfaces the retry state. Evaluation with zero usable dimensions is 502 `AI_OUTPUT_INVALID` and leaves `answered`. Deletion of the source Interview cascades, so subsequent reads are 404. There is no background job; the request performs the AI call synchronously like existing answer evaluation.

## 3. Decisions

- Model Practice Drills as their own `practice_drills` table rather than Interview rows, so history, comparable trends, open-Interview limits and budget reservations stay untouched. (default)
- Reuse the exact Evaluation prompt, Rubric snapshot and normalizer under `TaskAliases.TextReasoning` with `InterviewId = null`; do not write skill assessments or change Proficiency in this feature. (default)
- Allow multiple Drills per source Turn (each `Try again` is a new attempt) and require source Interview `ended` with a stored evaluation. (default)
- Persist the submitted answer before calling AI and expose `POST /evaluate` for retry; same-`answerId` POST is idempotent, different answer is 409. (default)
- Withhold the original answer, evaluation and improved answer from the `ready`/`answered` states so the re-attempt is not copied; expose the before/after comparison only once evaluated. (default)
- Keep creation available regardless of an open Interview because Drills do not use Interview lifecycle or reservations. (default)
- Use `EvaluationPrompts.PromptVersion` as the stored Drill `prompt_version` and drop the Directive from stored/returned Drill evaluation. (default)

## 4. Out of scope

- Creating new AI-generated drill questions for a competency or gap; drills re-answer an existing graded question only.
- Updating Proficiency, skill evidence, learning recommendations, or progress trends from Drills.
- Drill history lists, pagination, delete-one-drill endpoints, or tombstones for drills; source Interview deletion cascades.
- Voice drills, coding-editor drills, timed drills, or spaced-repetition scheduling.
- Changing the report, evaluation, rubric, prompt schemas, or existing Interview endpoints.
- Deployed-sample verification (requires authenticated storage state); local seeded verification remains the gate.

## 5. Verification approach

- .NET unit tests: prompt/operation/validation behavior where pure (error constants, JSON serialization of the evaluation shape, state rules if extracted).
- .NET integration tests using the existing `ApiFactory`/fake AI provider: creation eligibility and snapshots; read view with original hidden until evaluated; answer persists then evaluates with unchanged Drill row on AI failure; retry endpoint idempotency and state errors; replay/409 rules and validation order; concurrent `/answers` with different `answerId`s (one wins, one 409, one AI call); concurrent `/evaluate` (one AI call, the other returns the evaluated view); evaluation retry after failure creates distinct usage-ledger rows for each attempt; auth/antiforgery; cascade delete of source Interview; `DELETE /data` removes drills; Drills absent from interview history/progress/reservations.
- Web unit tests: report button creation/navigation/error/print-hidden; Practice Drill page states (ready hides original content, submit success, submission failure refreshes to retry, retry evaluation, evaluated before/after deltas and Try again navigation, notFound/unauthorized guards).
- Gates: `dotnet test`, `npx vitest run`, `npx tsc --noEmit`, `npm run lint`, `npm run build`; local seeded browser check when available.
