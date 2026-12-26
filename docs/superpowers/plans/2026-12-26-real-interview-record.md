# G9 Real Interview Record Implementation Plan

**Status:** approved

**Spec:** docs/superpowers/specs/2026-12-26-real-interview-record-design.md

> To execute or resume this plan, invoke /planning.

**Goal:** After a real interview the learner writes down the questions, practices the ones that went badly with AI feedback, and the plan for the next round of the same job starts with them.

**Architecture:** The record lives in three new `job_interviews` columns and a `job_interview_questions` table, with one GET and one full-replace PUT guarded by `recorded_at`. A real question becomes an ordinary Practice Drill with a third source shape, so evaluation, Today's Review, My Answers and mastery reuse what exists. The G6 plan service fills its empty `RealQuestionKeys` input.

## Global Constraints

- Build on `feat/g9-real-interview-record` from `feat/interview-gaps`, only after G6 (interview date plan) and G2 (behavioral round) are merged.
- Deploy order: migration, API, web. The migration is additive; its `Down` deletes the drills of the new source, restores the old check constraint, then drops the new table and columns.
- Behavioral key: `behavioral`, or a key that starts with `behavioral.`.
- Due row: `interview_date` today or earlier (Manila, `JobInterviewService.ManilaToday`), status not `cancelled`, no `recorded_at`.
- `result`: `waiting`, `next_round`, `offer`, `rejected`, `withdrew`. `self_rating`: `went_well`, `went_badly`. `question_type`: `technical` (default), `design`, `behavioral`, `coding`.
- Limits: 30 questions; question 1 to 1,000 characters after trimming; answer and notes at most 2,000.
- No log, search result, leaderboard or usage row holds a real question, an answer, a note or a result (R20). The new services write no log line.
- `my_answer`, `notes` and `result` never reach a prompt (R17).
- The self-rating and the result change no mastery, Proficiency or Signal Points (R18).
- Texts, exact: "Write one question on each line", "Add questions", "{n} lines were not added. A record holds 30 questions.", "Went badly", "Went well", "Practice this question", "Real interview question", "How did it go?", "Skip", "Add the next round", "This result does not change your progress here.", "Do not write names of people, or anything that you agreed to keep secret. Some companies ask you not to share their questions.", "This interview is cancelled, so its record cannot change.", "The record opens on the interview date.", "This record changed in another place. Reload to see the newest one.", "This interview date was not found.", "This interview has a record, so its date cannot change. Add the next round instead."
- `TreatWarningsAsErrors` is on. Tests: `dotnet test --project <project> --filter-class "*Name" -v:q` (no `--nologo`). Web, in `web/`: `npm test`, `npm run lint`, `npm run build`, `npx tsc --noEmit`. Read `web/AGENTS.md` before web code. `generated_css_matches_committed` fails locally because of the CRLF checkout.
- No What's New entry inside these tasks; the release adds it.

## Choices

- A `PUT` with no `questions` list (omitted or null) gives 400 on `questions`, so a broken client cannot delete every question and drill.
- For a type other than `behavioral`, the competency matcher gets the profile's competencies without behavioral keys.
- The record view also holds the row's `id` and `label`, for the page header.
- The drill route answers 201 also when it returns the reused drill, because clients read only the body.
- An unknown question on the drill route gives 404 `JOB_INTERVIEW_QUESTION_NOT_FOUND`.
- The record save and the G6 update route take the same advisory lock for the row, so a date change and a save cannot cross.
- While the record form has unsaved changes, the practice actions are disabled with the text "Save before you practice.", because opening a drill would lose the typed text.
- "Newest evidence is after the date of the round" compares the Manila date of the evidence with `interview_date`.

## Review Focus

- A tab that loaded an older record, or an old "Skip": 409 and no question or drill is deleted (Task 2).
- Two saves in a row with the returned `recordedAt`: both succeed (Task 2).
- A rollback with drills from real questions: `Down` succeeds and other drills stay (Task 1).
- Evaluating a drill from a real question: the prompt holds no `my_answer`, note or result (Task 3).
- A failed save: the typed questions stay on the page (Task 5).

---

### Task 1: Schema and data lifecycle

**Covers:** R1, R2, R3, R4, R5
**Risk:** high — migration, check constraint change, deletion and export of personal data

**Files:**
- Create: `src/InterviewCoach.Domain/JobInterviews/JobInterviewQuestion.cs`, `src/InterviewCoach.Infrastructure/Persistence/Configurations/JobInterviewQuestionConfiguration.cs`, migration `AddInterviewRecords`
- Modify: `JobInterviews/JobInterview.cs`, `Interviews/PracticeDrill.cs`, `Configurations/JobInterviewConfiguration.cs`, `Configurations/PracticeDrillConfiguration.cs`, `Persistence/AppDbContext.cs` (DbSet, `ParentRelations`), `Users/AccountExportService.cs`, `Deletion/DeletionService.cs`, `src/InterviewCoach.Api/Endpoints/TestResetEndpoints.cs`, `scripts/replay-tombstones.mjs`
- Test (in `tests/InterviewCoach.IntegrationTests` unless said): `Persistence/InterviewRecordMigrationTests.cs` (create), `JobInterviews/JobInterviewDataTests.cs`, `Persistence/InitialMigrationTests.cs` (table list), `Endpoints/TestResetEndpointTests.cs`, `scripts/replay-tombstones.test.mjs`

**Interfaces:**
- Consumes: G6 `JobInterview`, `job_interviews`, `JobInterviewDataTests`.
- Produces:

```csharp
public sealed class JobInterviewQuestion : IUserOwned
{ Guid UserId; Guid Id; Guid JobInterviewId; int Sequence; string Question; string? MyAnswer; string? SelfRating;
  string? CompetencyKey; string QuestionType; DateTimeOffset CreatedAt; DateTimeOffset UpdatedAt; }
public static class JobInterviewResults { Waiting = "waiting", NextRound = "next_round", Offer = "offer",
  Rejected = "rejected", Withdrew = "withdrew"; IReadOnlyList<string> All }
public static class JobInterviewSelfRatings { WentWell = "went_well", WentBadly = "went_badly"; All }
public static class JobInterviewQuestionTypes { Technical = "technical", Design = "design",
  Behavioral = "behavioral", Coding = "coding"; All }
// JobInterview gains: string? Result, string? Notes, DateTimeOffset? RecordedAt
// PracticeDrill gains: Guid? SourceJobInterviewQuestionId
// AppDbContext.JobInterviewQuestions
```

Columns: `job_interviews.result` varchar(20), `notes` varchar(2000), `recorded_at` timestamptz, all nullable. `job_interview_questions`: `question` varchar(1000), `my_answer` varchar(2000), `self_rating` varchar(20), `competency_key` varchar(120), `question_type` varchar(40), index `(job_interview_id, sequence)`; `job_interview_id` and `user_id` cascade. `practice_drills.source_job_interview_question_id` uuid, indexed, cascade. Both new foreign keys go into `ParentRelations`.

`ck_practice_drills_source` becomes: each of the two existing shapes with `source_job_interview_question_id IS NULL`, or `source_job_interview_question_id IS NOT NULL` with `source_interview_id`, `source_turn_id`, `source_prep_brief_id` and `source_question_index` all null.

- [x] **Step 1: Write the failing tests.**

```csharp
// InterviewRecordMigrationTests, pattern of JobInterviewMigrationTests (isolated database):
//  seed a job_interview, one question, one drill of the new source and one prep-brief drill
//  migrate to the previous migration: succeeds; the new table and the 4 new columns are gone;
//    the prep-brief drill row remains, the question drill is gone; the constraint rejects a row with no source
//  migrate up again: succeeds
//  on the current schema: a drill with two sources, or with none, violates ck_practice_drills_source
// JobInterviewDataTests: export holds result, notes, recordedAt and "jobInterviewQuestions" with the text;
//  delete one row, delete its job description, DELETE /data and account deletion each leave 0 questions
//  and 0 question drills
// replay-tombstones.test.mjs: the SQL holds "DELETE FROM job_interview_questions WHERE user_id = '...';"
//  before the job_interviews line
```

- [x] **Step 2: See them fail.** Run `dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*InterviewRecordMigrationTests" -v:q`. Expected: FAIL to compile (`JobInterviewQuestion` missing).
- [x] **Step 3: Implement.** Generate the migration with `dotnet ef migrations add AddInterviewRecords --project src/InterviewCoach.Infrastructure --startup-project src/InterviewCoach.Api`. The first statement of `Down` is `DELETE FROM practice_drills WHERE source_job_interview_question_id IS NOT NULL;`. Add the export list `jobInterviewQuestions` next to `jobInterviews`, the delete in `DeletionService` before `JobInterviews`, the table in the test reset `TRUNCATE`, and the replay line.
- [x] **Step 4: See them pass.** Run the classes `*InterviewRecordMigrationTests`, `*JobInterviewDataTests`, `*InitialMigrationTests`, `*TestResetEndpointTests`, `*LeaderboardDataTests` and `node --test scripts/replay-tombstones.test.mjs`. Expected: PASS.

### Task 2: Record API

**Covers:** R6, R7, R8, R9, R10, R11, R12, R13, R15, R34
**Risk:** high — full replace of persisted data, concurrency

**Files:**
- Create: `src/InterviewCoach.Infrastructure/Progress/JobInterviewRecordService.cs`
- Modify: `src/InterviewCoach.Application/Progress/JobInterviewContracts.cs`, `Progress/JobInterviewService.cs`, `src/InterviewCoach.Api/Endpoints/JobInterviewEndpoints.cs`, the service registration beside `JobInterviewService`
- Test: `tests/InterviewCoach.IntegrationTests/JobInterviews/InterviewRecordApiTests.cs` (create), `JobInterviewApiTests.cs`

**Interfaces:**
- Consumes: Task 1.
- Produces:

```csharp
public sealed record RecordQuestionInput(Guid? Id, string? Question, string? MyAnswer, string? SelfRating,
    string? CompetencyKey, string? QuestionType);
public sealed record JobInterviewRecordInput(string? Result, string? Notes, DateTimeOffset? RecordedAt,
    IReadOnlyList<RecordQuestionInput>? Questions);
public sealed record RecordQuestionView(Guid Id, string Question, string? MyAnswer, string? SelfRating,
    string? CompetencyKey, string QuestionType, bool HasPracticeDrill);
public sealed record JobInterviewRecordView(Guid Id, Guid? JobDescriptionId, string Label, string CareerProfileKey,
    string TargetLevel, DateOnly InterviewDate, string Status, string? Result, string? Notes,
    DateTimeOffset? RecordedAt, IReadOnlyList<RecordQuestionView> Questions);
// JobInterviewView gains DateTimeOffset? RecordedAt (last member)
// JobInterviewRecordService: ReadAsync(Guid id, ct), SaveAsync(Guid id, JobInterviewRecordInput input, ct)
//   -> Task<DocumentOutcome<JobInterviewRecordView>>
// internal static Task LockRowAsync(AppDbContext db, Guid jobInterviewId, CancellationToken ct) on JobInterviewService
```

Routes: `GET /api/v1/job-interviews/{id:guid}/record`, `PUT` the same with `AntiforgerySetup.Filter`.
Error codes: 404 `JOB_INTERVIEW_NOT_FOUND`; 409 `JOB_INTERVIEW_RECORD_CHANGED`, `JOB_INTERVIEW_NOT_YET`, `JOB_INTERVIEW_CANCELLED`, `JOB_INTERVIEW_RECORDED`.
400 field keys: `result`, `notes`, `questions`, `questions[{i}].id|question|myAnswer|selfRating|questionType|competencyKey`.

- [x] **Step 1: Write the failing tests.** Use the clock and sign-in helpers of `JobInterviewApiTests`.

```csharp
// GET on a new row: 200, recordedAt null, questions []
// PUT full record on a row dated today: 200, status "done", sequence order kept, question trimmed,
//   empty answer stored null, questionType default "technical"
// PUT twice, each with the returned recordedAt (clock has 100 ns ticks, e.g. Now.AddTicks(7)): both 200,
//   the second recordedAt differs from the first
// PUT with a stale or null recordedAt on a saved record: 409 JOB_INTERVIEW_RECORD_CHANGED, rows unchanged
// an item with a stored id updates it (same id); a missing stored question is deleted together with its
//   seeded drill; an unknown id or the same id twice: 400, nothing changed
// 31 questions, "" and 1001 characters, answer and notes of 2001, unknown result, self_rating and type:
//   400 with the field key; 30 questions of 1000 characters pass
// questions omitted: 400 "questions", nothing changed
// row dated tomorrow: 409 NOT_YET; cancelled row: 409 CANCELLED; GET works for both
// behavioral + "behavioral.conflict" stores it; behavioral + no key or "behavioral.nope" or a technical key
//   stores "behavioral"
// technical + behavioral key stored nowhere: treated as no key -> matcher result or null
// technical + no key: PrepBriefCompetencyMatcher match of the profile, else null
// technical + key of the profile stores it; technical + stored key stays accepted after the profile is retired;
//   any other key: 400 questions[0].competencyKey
// 401 without sign-in, 400 without antiforgery token, 404 for another user's row on GET and PUT
// G6 update: new date on a recorded row: 409 JOB_INTERVIEW_RECORDED with the exact page text as detail;
//   same date with other fields: 200
//   done row without record, new date today or later, status "done" sent: saved status "planned"
// GET /api/v1/job-interviews returns recordedAt
```

- [x] **Step 2: See them fail.** Run `dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*InterviewRecordApiTests" -v:q`. Expected: FAIL (404 on the new route).
- [x] **Step 3: Implement.** `SaveAsync` opens a transaction, takes `LockRowAsync` (`pg_advisory_xact_lock(hashtextextended('job-interview:{id}', 0))`), then loads the row and compares `row.RecordedAt` with `input.RecordedAt`. The new value is `clock.GetUtcNow()` cut to whole microseconds (`Ticks - Ticks % 10`), and at least 1 microsecond after the old one. Competencies come from `ProgressProfileContext.LoadAsync` plus `LearningPlanService.LoadCompetenciesAsync`; a null context means no match and only the stored key is accepted. The G6 `UpdateAsync` runs in a transaction with the same lock before it loads the row.
- [x] **Step 4: See them pass.** Run the classes `*InterviewRecordApiTests` and `*JobInterviewApiTests`. Expected: PASS.

### Task 3: Practice drills from real questions

**Covers:** R14, R15, R17, R18, R19, R20
**Risk:** high — changes the shared review query and drill views, AI consent gate

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Interviews/PracticeDrillService.cs`, `src/InterviewCoach.Application/Interviews/PracticeDrillContracts.cs`, `Progress/ReviewQueueService.cs` (`LatestEvaluatedDrills`, `BuildPracticeDrillItemsAsync`), `AnswerLibrary/AnswerLibraryService.cs`, `src/InterviewCoach.Api/Endpoints/JobInterviewEndpoints.cs`
- Test: `tests/InterviewCoach.IntegrationTests/JobInterviews/RealQuestionDrillTests.cs` (create)

**Interfaces:**
- Consumes: Tasks 1 and 2; G2 `BehavioralThemes.DisplayName`.
- Produces:

```csharp
// PracticeDrillService
public Task<DocumentOutcome<PracticeDrillView>> CreateFromRealQuestionAsync(Guid jobInterviewId, Guid questionId,
    CancellationToken ct);
// PracticeDrillView gains, after the last member: Guid? SourceJobInterviewId, Guid? SourceJobInterviewQuestionId
// sourceKind "job_interview" in the drill view and the answer library item
```

Route: `POST /api/v1/job-interviews/{id:guid}/questions/{questionId:guid}/practice-drills`, antiforgery filter, 201.

- [x] **Step 1: Write the failing tests.** Use the fake AI provider of the drill tests.

```csharp
// drill: question text, competency key or "prep-brief", row profile, target and judged level = row level,
//   type behavioral->"behavioral", design->"scenarioDesign", coding and technical->"concept", answer null,
//   0 AI calls
// no current consent: the same error as the Prep Brief drill route
// profile whose versions are all retired, and a profile with no version: CareerProfileNotFound
// second POST returns the same drill id while it is not evaluated; after the question text, type or key
//   changed, or after the drill is evaluated, it returns a new one
// another user's row, or a question of another row: 404; no antiforgery token: 400; anonymous: 401
// view: sourceKind "job_interview", sourceInterviewTitle "Real interview question", original null,
//   sourceJobInterviewId and questionId set; name "Real interview question" for key "prep-brief",
//   "Behavioral" for "behavioral", "Behavioral: conflict" for "behavioral.conflict"
// evaluate: the captured prompt holds neither my_answer, notes nor result (unique marker strings for the first two, result "withdrew");
//   then generate a Prep Brief for the same profile: its captured prompt holds the drill question and
//   none of the three markers
// two evaluated weak drills of one question: Today's Review holds one item, for the newest
// GET answer library: the item has sourceKind "job_interview", deep link "/job-interviews/{rowId}/record",
//   and the same competency names as above; the Today's Review item also shows those names
// GET progress activity counts the drill; an evaluated drill with a competency key changes that
//   competency's mastery as other drills do; a self_rating and a result alone change nothing
// a cancelled row: the route still works
```

- [x] **Step 2: See them fail.** Run `dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*RealQuestionDrillTests" -v:q`. Expected: FAIL to compile.
- [x] **Step 3: Implement.** The creator takes the published version of the row's profile with its current version number, and gives `ProgressErrors.CareerProfileNotFound` when there is none. It does not use the fallback to retired versions of `CreateFromPrepBriefAsync`. The creator runs in a transaction with `pg_advisory_xact_lock(hashtextextended('question-drill:{questionId}', 0))`, so a double click makes one drill. In `ViewAsync` the source kind is `job_interview` when `SourceJobInterviewQuestionId` is set. In `LatestEvaluatedDrills` group by `SourceJobInterviewQuestionId`, and add `drill.SourceJobInterviewQuestionId == null` to the self-only branch. In Today's Review a job drill keeps its competency key except `prep-brief`, which is null with the name "Real interview question". In the drill view, Today's Review and `AnswerLibraryService` alike, a job drill shows "Real interview question" for `prep-brief`, "Behavioral" for the bare `behavioral` key and `BehavioralThemes.DisplayName(key)` for a theme.
- [x] **Step 4: See them pass.** Run the classes `*RealQuestionDrillTests`, `*PracticeDrillTests`, `*ReviewQueueTests`, `*AnswerLibraryTests`. Expected: PASS.

**Ruling:** the drill route takes the row lock of the record (`job-interview:{id}`), not `question-drill:{questionId}` — one lock stops a double click and a delete or save that removes the question midway.

### Task 4: Went-badly questions lead the queue

**Covers:** R16

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Progress/JobInterviewPlanService.cs`
- Test: `tests/InterviewCoach.IntegrationTests/JobInterviews/JobInterviewPlanTests.cs`

**Interfaces:**
- Consumes: Task 1; G6 `InterviewPlanInput.RealQuestionKeys` (G6 passes `[]`).
- Produces: nothing new.

- [x] **Step 1: Write the failing tests** with the seed helpers of the class.

```csharp
// two earlier rows of the same job, went_badly keys: the queue starts with the newer round's keys in
//   question order, then the older round's
// ignored: went_well or unrated questions, a cancelled earlier row, a row on the same or a later date,
//   a row of another job, a key that the profile does not have
// mastery >= 60 with newest evidence after that round's date: the key leaves the group
// mastery >= 60 with newest evidence on or before that date: it stays; newer evidence with mastery < 60: stays
// a row with no job: the queue equals the queue without any record
```

- [x] **Step 2: See them fail.** Run `dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*JobInterviewPlanTests" -v:q`. Expected: FAIL, the queue starts with another key.
- [x] **Step 3: Implement** `RealQuestionKeysAsync(JobInterviewView interview, ...)`: rows of the same `JobDescriptionId` with `InterviewDate <` this date and status not `cancelled`, joined to `went_badly` questions with a key, ordered by date descending, creation descending, sequence. Filter with the mastery score and the newest `LearningEvidence.OccurredAt` that the service already loads, using the date of the newest round that holds the key.
- [x] **Step 4: See them pass.** Same command. Expected: PASS.

### Task 5: Record page

**Covers:** R21, R22, R23, R24, R28, R29, R30, R31, R32

**Files:**
- Create: `web/src/app/(app)/job-interviews/[id]/record/page.tsx` and `page.test.tsx`, `web/src/components/job-interviews/record-form.tsx` and `record-form.test.tsx`, `web/src/lib/job-interviews/record.ts` and `record.test.ts`
- Modify: `web/src/lib/job-interviews/types.ts`, `test-data.ts`, `links.ts`, `components/job-interviews/job-interview-form.tsx`, `app/(app)/job-interviews/[id]/page.tsx`, `lib/interviews/behavioral.ts` (export the eight theme keys)

**Interfaces:**
- Consumes: the JSON of Task 2 and the drill route of Task 3; G2 `behavioralName`.
- Produces:

```ts
export function recordHref(id: string): string;                       // /job-interviews/{id}/record
export type InterviewRecord = { id; jobDescriptionId; label; careerProfileKey; targetLevel; interviewDate;
  status; result; notes; recordedAt; questions: RecordQuestion[] };   // field names of the API
export function addLines(box: string, count: number):
  { added: string[]; rest: string; overLimit: number; tooLong: boolean };
// JobInterview gains recordedAt: string | null
// JobInterviewForm gains defaultTargetLevel?: JobInterview["targetLevel"]
```

- [x] **Step 1: Write the failing tests.**

```tsx
// addLines: blank lines skipped; lines past 30 total stay in `rest` and count in overLimit;
//   a 1001-character line stays in `rest` with tooLong true; a 1000-character line is added
// form: label "Write one question on each line", button "Add questions"; added questions can be rated before Save;
//   overLimit shows "{n} lines were not added. A record holds 30 questions."
// Save sends the whole list with recordedAt, stored ids, and no id for new rows; the response replaces the state
// failed save: typed text stays, error with "Try again"; RECORD_CHANGED, CANCELLED, NOT_YET show the exact texts
// saved "went_badly" question: "Practice this question" is the primary button, others secondary;
//   click posts the drill route and pushes /practice/{id}; a consent error shows the existing consent message
// unsaved changes: practice buttons disabled, "Save before you practice."
// removing a question with hasPracticeDrill asks to confirm; without a drill it does not
// behavioral type lists the themes, other types the profile competencies without behavioral keys plus the
//   stored key; changing the type clears the key; competencies that fail to load leave the stored key only
// behavioral list starts with "No theme"; a stored key "behavioral" shows it, and it saves no key
// result next_round (saved): "Add the next round" opens the add form with job, profile and level;
//   an unselected profile is not filled in (the form falls back to the first selected one, as it does now)
// result rejected (saved): "This result does not change your progress here." and the went-badly questions
//   with their practice actions
// page: privacy sentence above the form; future date shows "The record opens on the interview date." and no form;
//   cancelled shows the cancelled sentence, a saved record as text with practice actions, no form;
//   404 shows "This interview date was not found." with a link to /progress; load error has "Try again"
// plan page: link to the record page when recordedAt is set, or the date is today or earlier and not cancelled
```

- [x] **Step 2: See them fail.** In `web/`, `npx vitest run src/lib/job-interviews src/components/job-interviews "src/app/(app)/job-interviews"`. Expected: FAIL (modules missing).
- [x] **Step 3: Implement.** Read `docs/DESIGN_SYSTEM.md` and reuse `PageHeader`, `Card`, `Button`, `field-input`, `RetryButton` and the dialog that `DeleteDialog` uses. The page guards errors as the plan page does. It loads the record, the selected Career Profiles the way the Progress page does, and `/api/v1/career-profiles/{key}/competencies`. Rated choices are radio groups with a visible legend. Use wrapping flex layouts, so 390 pixels has no horizontal scroll.
- [x] **Step 4: See them pass.** Same command, then `npm run lint` and `npx tsc --noEmit`. Expected: PASS.

### Task 6: "How did it go?" and drill screens

**Covers:** R19, R25, R26, R27, R34

**Files:**
- Modify: `web/src/components/job-interviews/status-prompt.tsx`, `real-interviews-card.tsx`, `plan-view.tsx`, `web/src/lib/job-interviews/rows.ts`, `save.ts`, `web/src/app/(app)/page.tsx`, `web/src/components/practice/practice-drill-room.tsx`, `lib/practice/types.ts`, `lib/answer-library/types.ts`, `components/answers/answer-library-browser.tsx`
- Test: `real-interviews-card.test.tsx`, `plan-view.test.tsx`, `rows.test.ts`, `app/(app)/dashboard.test.tsx`, `practice-drill-room.test.tsx`, the answer library tests

**Interfaces:**
- Consumes: `recordHref`, `JobInterview.recordedAt` (Task 5); the drill view of Task 3.
- Produces:

```ts
export function isDue(row: JobInterview, today: string): boolean;   // replaces isPassed for the prompt
export function latestDue(rows: JobInterview[], today: string): JobInterview | undefined; // newest date, job not archived
export async function skipRecord(id: string): Promise<void>;       // PUT record, recordedAt null, questions []
```

- [x] **Step 1: Write the failing tests.**

```tsx
// isDue: today and past true; future, cancelled and recorded false; status done without a record true
// card and plan page on a due row: "How did it go?" with a link to the record page, "Skip",
//   change the date, "Mark as cancelled"; no "Mark as done"
// Skip sends {result: null, notes: null, recordedAt: null, questions: []} and reloads; on 409 it reloads
//   and shows the server text
// change date on a recorded row is refused: the card and the edit form show
//   "This interview has a record, so its date cannot change. Add the next round instead."
// dashboard: the upcoming line stays; a second line "How did it go?" links to the newest due row whose job
//   is not archived; none when there is no due row
// drill room, sourceKind "job_interview": back link "Back to interview record" to the record page;
//   "Try again" posts /api/v1/job-interviews/{id}/questions/{questionId}/practice-drills;
//   the "drill is gone" state links to the record page, not to Interview History
// answer library: a job_interview item parses, and its source link reads "Open record"
```

- [x] **Step 2: See them fail.** In `web/`, `npm test`. Expected: the new tests FAIL.
- [x] **Step 3: Implement.** `orderRows` keeps `isPassed` for its grouping. The row of today stays in the upcoming group and also gets the prompt.
- [x] **Step 4: See them pass.** `npm test`, `npm run lint`, `npm run build`, `npx tsc --noEmit`. Expected: PASS.

### Task 7: Docs and browser check

**Ruling:** Step 2 (run the e2e test) is left for the coordinator — the dispatch forbids this worker to start the e2e stack. The test is written, type-checked, linted and listed, but not run.

**Covers:** R31, R33

**Files:**
- Modify: `docs/DECISION_LOG.md` (D-162), `docs/API_SPEC.md`, `docs/PRODUCT_SPEC.md`, `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, `docs/SECURITY_PRIVACY.md`, `GLOSSARY.md`, `web/e2e/job-interviews.spec.ts`

**Interfaces:** Consumes: all earlier tasks.

- [x] **Step 1: Write the e2e test** in `web/e2e/job-interviews.spec.ts`: add a row dated today, open "How did it go?", add two question lines, mark one "Went badly", save, start "Practice this question" and see the drill page. At 390 and 1440 pixels in both themes, `document.documentElement.scrollWidth <= clientWidth` on the record page.
- [ ] **Step 2: Run it** with the stack of `scripts/e2e-up.ps1`: `npx playwright test e2e/job-interviews.spec.ts`. Expected: PASS; if it fails, fix the page, not the assertion.
- [x] **Step 3: Write the docs.** API routes, codes and shapes; the data model and the third drill source; export, deletion and privacy lines (including that a question reaches the AI only through drill evaluation and Prep Brief evidence); the record page behaviour; glossary **Real interview record**; D-162. Update `schema.sql` from the migration.
- [x] **Step 4: Check.** `rtk grep "job_interview_questions" docs scripts` shows the schema, privacy and replay lines.
