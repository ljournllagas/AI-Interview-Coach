# Question a Score Implementation Plan

**Status:** approved

**Spec:** docs/superpowers/specs/2026-12-26-question-a-score-design.md

> To execute or resume this plan, invoke /planning.

**Goal:** A learner can have one answer graded again and see both results, and can tell the owner that a piece of content is wrong.

**Architecture:** A score check reuses the evaluation prompt input of `AnswerEvaluationService`, makes one reasoning call and stores its comparison in a new `score_checks` table that nothing else reads except the report view and the export. Content reports are a second new table with one AI-free write route. Both get their own endpoint file, service and web component.

## Global Constraints

- Build on `feat/g11-question-a-score` from `feat/interview-gaps`, only after G2 (behavioral round) is merged.
- Deploy order: migration, API, web. The migration is additive; its `Down` drops the two tables.
- Tolerance: the larger of 1.0 and the noise limit of the G1 Baseline.
- Overall values: weighted mean of the common dimensions, 2 places, midpoints away from zero.
- No log, search result, leaderboard or usage row holds a note, an answer or a score check result (R26). The new services write no log line.
- A score check changes no report, evaluation, skill assessment, mastery, Proficiency, trend, readiness, Signal Points, directive or Practice Drill (R10).
- Texts, exact: "Check this score again", "The score is too low", "The score is too high", "This is not what I said", "Another reason", "The score uses this text.", "Both checks agree.", "The two checks do not agree. Trust this score less.", "These checks cannot be compared.", "Not assessed", "The first check used an older version.", "An AI gives these scores. It can be wrong.", "Report a problem", "The app owner reads this note. Do not write private details."
- `TreatWarningsAsErrors` is on. Tests: `dotnet test --project <project> --filter-class "*Name" -v:q` (no `--nologo`). Web: `npm test`, `npm run lint`, `npm run build`, `npx tsc --noEmit`. Read `web/AGENTS.md` before web code.
- No What's New entry inside these tasks; the release adds it.

## Choices

- Error codes: `SCORE_CHECK_UNAVAILABLE` (409) and `CONTENT_REPORT_LIMIT` (429) are from the spec. Unknown item gives 404 `CONTENT_NOT_FOUND`.
- The content report route answers 204 with no body, because no client reads a report back.
- The daily limit uses a transaction with `pg_advisory_xact_lock(hashtextextended('content-report:{userId}', 0))`, the pattern of `SocialLocks`.
- A stored evaluation with zero dimensions counts as "no evaluation for the Turn" (R3), because there is nothing to compare.
- The reasons of a content report in the web form read "It is wrong", "It is unclear", "It is out of date" and "A link is broken".

## Review Focus

- A double click or two tabs on "Check this score again": one stored row, both responses equal (Task 3).
- A score check request for another user's Interview: 404 and no AI call (Task 3).
- The second check must not see the first scores or the reason in its prompt (Task 3).
- 21 concurrent-safe content reports: the 21st new item of a UTC day gives 429; replacing a report of today does not count twice (Task 4).
- "Delete all data" removes content reports, not only score checks (Task 1).

---

### Task 1: Tables, export and deletion

**Covers:** R1, R19, R25
**Risk:** high — schema, persisted user data, deletion

**Files:**
- Create: `src/InterviewCoach.Domain/Interviews/ScoreCheck.cs`, `src/InterviewCoach.Domain/Content/ContentReport.cs`, `src/InterviewCoach.Infrastructure/Persistence/Configurations/ScoreCheckConfiguration.cs`, `ContentReportConfiguration.cs`, migration `AddScoreChecksAndContentReports`
- Modify: `src/InterviewCoach.Infrastructure/Persistence/AppDbContext.cs`, `Users/AccountExportService.cs`, `Deletion/DeletionService.cs`, `src/InterviewCoach.Api/Endpoints/TestResetEndpoints.cs`, `scripts/replay-tombstones.mjs`
- Export order: `LeaderboardDataTests` asserts the consecutive keys from `reviewCompletions`; put `scoreChecks` and `contentReports` outside that block.
- Test: `tests/InterviewCoach.IntegrationTests/ScoreChecks/ScoreCheckDataTests.cs` (create), `Deletion/AllDataDeletionTests.cs`, `Persistence/InitialMigrationTests.cs` (table list), `Persistence/ScoreCheckMigrationTests.cs` (create), `Endpoints/TestResetEndpointTests.cs`, `scripts/replay-tombstones.test.mjs`

**Interfaces:**
- Produces:

```csharp
public sealed class ScoreCheck : IUserOwned
{ Guid Id; Guid UserId; Guid InterviewId; Guid TurnId; string Reason; string FirstScores; string SecondScores;
  string FirstModelId; string FirstPromptVersion; decimal? FirstOverall; decimal? SecondOverall;
  string Agreement; string ModelId; string PromptVersion; DateTimeOffset CreatedAt; }
public sealed class ContentReport : IUserOwned
{ Guid Id; Guid UserId; string ContentType; string ContentId; string Reason; string? Note; DateTimeOffset CreatedAt; }
// db.ScoreChecks, db.ContentReports
// export properties "scoreChecks" and "contentReports"
```

`score_checks`: unique index on `turn_id`; `interview_id` FK to `interviews` and `turn_id` FK to `interview_turns`, both `ON DELETE CASCADE`; `first_scores`, `second_scores` jsonb; overall columns `numeric(4,2)`; check constraints on `reason` (`too_low`, `too_high`, `not_what_i_said`, `other`) and `agreement` (`agree`, `differ`, `not_comparable`). `content_reports`: unique index on `(user_id, content_type, content_id)`; `content_id` varchar 200; `note` varchar 500; check constraints on `content_type` (`prep_bank`, `interview_drill`, `coding_challenge`, `glossary_term`) and `reason` (`wrong`, `unclear`, `out_of_date`, `broken_link`). The `user_id` FK and query filter come from `IUserOwned` in `AppDbContext`; confirm the FK cascades. Add `(ScoreCheck, InterviewId, "interviews")` and `(ScoreCheck, TurnId, "interview_turns")` to `ParentRelations` in `AppDbContext`, so a row cannot point at another user's Interview or Turn; test that such an insert fails.

- [x] **Step 1:** Write failing tests: seed one row of each table for two users, then assert: export of user A holds A's two rows and none of B's; `DeleteInterviewAsync` removes the score check and keeps the content report; `DeleteAllAsync` removes both of A and keeps B's; account deletion removes both; the test reset leaves both tables empty; the replay script's "all" SQL holds `DELETE FROM content_reports WHERE user_id` (score checks cascade from `DELETE FROM interviews`).
In `ScoreCheckMigrationTests`, follow `Persistence/CodingAttemptRatingMigrationTests.cs`: migrate down to the migration before this one, assert both tables are gone, migrate up, assert both exist.

- [x] **Step 2:** `dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*ScoreCheckDataTests" -v:q` — fails to compile.
- [x] **Step 3:** Implement. Create the migration with `dotnet ef migrations add AddScoreChecksAndContentReports --project src/InterviewCoach.Infrastructure --startup-project src/InterviewCoach.Api`.
- [x] **Step 4:** Run the five C# classes, `node --test scripts/replay-tombstones.test.mjs`, then `dotnet test -v:q` once (other tests assert export keys and table lists). All pass.

**Ruling:** the full `dotnet test` run of Step 4 moved to the end of the build — parallel worktrees made it run past the 30-minute limit; the listed classes passed.

### Task 2: Comparison rules and tolerance

**Covers:** R7, R8, R9

**Files:**
- Create: `src/InterviewCoach.Application/Interviews/ScoreCheckRules.cs`
- Test: `tests/InterviewCoach.UnitTests/Interviews/ScoreCheckRulesTests.cs` (create)

**Interfaces:**
- Produces:

```csharp
public static class ScoreCheckRules
{
    public const decimal OverallTolerance = 1.0m; // set to max(1.0, Baseline noise limit) from tests/grading-checks/results
    public const string Agree = "agree", Differ = "differ", NotComparable = "not_comparable";
    public static (decimal? First, decimal? Second, string Agreement) Compare(
        IReadOnlyList<EvaluationDimension> first, IReadOnlyList<EvaluationDimension> second,
        IReadOnlyDictionary<string, decimal> weights);
}
```

A common dimension has `Assessed` true and a `Score` in both lists. A key without a weight in `weights` is not common.

- [x] **Step 1:** Write failing tests.

```csharp
// weights a=0.5 b=0.5; first a=7 b=7; second a=7 b=8 -> (7.00, 7.50, agree)
// first a=7 b=7; second a=8 b=8 -> (7.00, 8.00, differ)            // difference == tolerance
// first a=7 b=9; second a=9 b=7 -> (8.00, 8.00, differ)            // a dimension differs by 2
// a assessed only in first, b in both -> only b counts
// no common dimension -> (null, null, not_comparable)
// weights a=1 b=2; first a=5 b=6 -> 5.67
// Tolerance_matches_the_committed_baseline: newest accepted result in tests/grading-checks/results with
//   promptVersion BaselineGate.BaselinePromptVersion and modelId BaselineGate.BaselineModelId:
//   Assert.Equal(Math.Max(1.0m, (decimal)(result.NoiseLimit ?? 0)), ScoreCheckRules.OverallTolerance)
```

The tolerance test loads results the way the G1 gate test in `tests/InterviewCoach.UnitTests/GradingChecks/` does. It fails when no accepted Baseline exists.

- [x] **Step 2:** `dotnet test --project tests/InterviewCoach.UnitTests --filter-class "*ScoreCheckRulesTests" -v:q` — fails to compile.
- [x] **Step 3:** Implement. Round each overall with `Math.Round(value, 2, MidpointRounding.AwayFromZero)`, then compare the rounded values.
- [x] **Step 4:** Run again. PASS.

### Task 3: Score check route and report fields

**Covers:** R2, R3, R4, R5, R6, R10, R11, R26
**Risk:** high — AI call with the learner's answer, concurrency, API contract

**Files:**
- Create: `src/InterviewCoach.Application/Interviews/ScoreCheckContracts.cs`, `src/InterviewCoach.Infrastructure/Interviews/ScoreCheckService.cs`
- Modify: `AnswerEvaluationService.cs`, `ReportService.cs`, `ReportContracts.cs`, `src/InterviewCoach.Infrastructure/DependencyInjection.cs`, `src/InterviewCoach.Api/Endpoints/InterviewEndpoints.cs`
- Test: `tests/InterviewCoach.IntegrationTests/ScoreChecks/ScoreCheckTests.cs` (create)

**Interfaces:**
- Consumes: Task 1 entity, Task 2 `Compare`.
- Produces:

```csharp
public sealed record ScoreCheckInput(string? Reason);
public sealed record ScoreCheckSide(IReadOnlyList<EvaluationDimension> Dimensions, string[] Strengths, string[] Weaknesses, decimal? Overall);
public sealed record ScoreCheckView(Guid TurnId, string Reason, ScoreCheckSide First, ScoreCheckSide Second,
    string Agreement, DateTimeOffset CreatedAt);
// ReportEvaluationView gains: ScoreCheckView? ScoreCheck = null, bool FirstCheckOutdated = false
// ScoreCheckService.CreateAsync(Guid interviewId, Guid turnId, ScoreCheckInput? input, CancellationToken ct)
//   : Task<DocumentOutcome<ScoreCheckView>>
// POST /api/v1/interviews/{id}/turns/{turnId}/score-checks  (antiforgery filter) -> 200 ScoreCheckView
```

In `AnswerEvaluationService`, move the code that loads mapped skills, competency text and hints and builds `EvaluationPromptInput` into one method, and use it from both services:

```csharp
internal static Task<(EvaluationPromptInput Input, IReadOnlyDictionary<string, Guid> SkillIdsByKey)> BuildPromptInputAsync(
    AppDbContext db, Interview interview, InterviewTurn turn, RubricSnapshot rubric, string judgedLevel, CancellationToken ct);
```

G2's STAR flag (`AskStar`) is set inside this method, so both callers send it.

`CreateAsync` order: interview by id (query filter; missing → `InterviewErrors.NotFound`), turn of that interview (→ `EvaluationErrors.TurnNotFound`), reason (→ 400 on `reason`), existing row → return it, then 409 `SCORE_CHECK_UNAVAILABLE` unless status is ended, the latest report is completed, and the Turn has an evaluation with at least one dimension. Then the call with `EvaluationPrompts.SystemInstruction`, `UserContent`, `SchemaJson`, `TaskAliases.TextReasoning`, `InterviewId` = the interview, operation id `interview:{id}:score-check:{turnId}:gen:{8 hex}`, judged level = the stored `JudgedLevel`. `AiException` → `AiFailed`, nothing stored. `EvaluationValidation.Normalize` returning null → `EvaluationErrors.AiOutputInvalid`, nothing stored. Weights come from the rubric. On a unique violation of `turn_id`, detach and read the winner. Always return the row as read back from the database, so `createdAt` is the same in every response. `second_scores` and `first_scores` hold dimensions, strengths and weaknesses only.

`ReportService.LoadEvaluationViewsAsync` joins the rows of `db.ScoreChecks` by turn id; `FirstCheckOutdated` = `FirstPromptVersion != PromptVersion || FirstModelId != ModelId`, all four from the score check row (R11).

- [x] **Step 1:** Write failing tests in `ScoreCheckTests` (use the fake AI provider and the ended-interview helpers of `InterviewTestBase`):

```csharp
// happy path: 200; First dimensions equal the stored evaluation; agreement per the two fake scores; one row
// prompt of the check call: equals the prompt of the first evaluation call byte for byte
//   (so it holds no first score and no reason)
// second POST: 200 same body, provider call count unchanged
// two parallel POSTs: both 200 with equal bodies, one row
// other user's interview -> 404, unknown turn -> 404, no provider call
// reason "bad" or missing -> 400 with field "reason"
// interview not ended; report pending; turn without evaluation -> 409 SCORE_CHECK_UNAVAILABLE
// signed out -> 401; missing antiforgery token -> 400; no provider call
// no consent / provider AiException -> the status other AI routes give; no row
// unusable model output -> 502 AI_OUTPUT_INVALID; no row
// after a check: answer_evaluations, skill_assessments, interview_reports rows are unchanged
// GET report: evaluations[i].scoreCheck null before, set after; firstCheckOutdated false
// evaluation prompt_version set to "old" BEFORE the check -> firstCheckOutdated true
```

- [x] **Step 2:** `dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*ScoreCheckTests" -v:q` — fails to compile.
- [x] **Step 3:** Implement.
- [x] **Step 4:** Run `*ScoreCheckTests`, `*EvaluationTests`, `*ReportTests`. PASS.

**Ruling:** `ScoreCheckView` also carries `FirstCheckOutdated` — the page does not reload after the POST, so without it R15 stays silent until the next load.

### Task 4: Content report route

**Covers:** R20, R21, R22, R26
**Risk:** high — new write contract with a per-user limit under concurrency

**Files:**
- Create: `src/InterviewCoach.Application/Content/ContentReportContracts.cs`, `src/InterviewCoach.Infrastructure/Content/ContentReportService.cs`, `src/InterviewCoach.Api/Endpoints/ContentReportEndpoints.cs`
- Modify: `DependencyInjection.cs`, `src/InterviewCoach.Api/Program.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Content/ContentReportTests.cs` (create)

**Interfaces:**
- Consumes: Task 1 `ContentReport`.
- Produces: `PUT /api/v1/content-reports` (authorized, antiforgery) with `{ contentType, contentId, reason, note }` → 204.

Item checks: `prep_bank` → `PrepBankQueries.GetAsync(profileKey)` has an item with `questionId`; `interview_drill` → `InterviewDrillCatalog.Find(profileKey, drillId)`; `coding_challenge` → `CodingChallengeCatalog.Find(key)`; `glossary_term` → `GlossaryQueries.ListAsync` holds the term id. Split `profileKey:questionId` at the first `:`. A blank note is stored as null. Limit: in one transaction take the advisory lock, count rows of the user with `created_at` on the current UTC day whose `(content_type, content_id)` is not the requested one; 20 or more → 429; else insert or replace.

- [x] **Step 1:** Write failing tests. The integration tests share one database and these rows do not cascade from Interviews, so the class clears `content_reports` first.

```csharp
// each of the four types with a real id -> 204 and one row
// same item again -> 204, one row, new reason, note and createdAt
// unknown id of each type, "prep_bank" id without ":" -> 404 CONTENT_NOT_FOUND
// unknown type -> 400 "contentType"; unknown reason -> 400 "reason"; note of 501 chars -> 400 "note"; 500 -> 204
// 20 items today, a 21st -> 429 CONTENT_REPORT_LIMIT; replacing one of the 20 -> 204
// 19 rows today, two parallel new items -> one 204 and one 429
// rows created yesterday (UTC) do not count
// signed out -> 401; missing antiforgery token -> 400; no provider call in any case
```

- [x] **Step 2:** `dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*ContentReportTests" -v:q` — fails.
- [x] **Step 3:** Implement.
- [x] **Step 4:** Run again. PASS.

**Ruling:** `ContentReportService` is registered in `Program.cs`, not `DependencyInjection.cs` — the `PrepBankQueries` and `GlossaryQueries` it needs are registered there. `CodingChallengeCatalog` is in `InterviewCoach.Application/Coding`.

### Task 5: Score check in the web app

**Covers:** R12, R13, R14, R15, R16, R17, R18

**Files:**
- Create: `web/src/components/interviews/score-check.tsx`, `score-check.test.tsx`
- Modify: `web/src/components/interviews/report-view.tsx`, `web/src/lib/interviews/types.ts`
- Test: also `report-view.test.tsx`, `web/src/app/sample-report/page.test.tsx`

**Interfaces:**
- Consumes: Task 3 route and view.
- Produces:

```ts
export type ScoreCheckSide = { dimensions: ReportEvaluation["dimensions"]; strengths: string[]; weaknesses: string[]; overall: number | null };
export type ScoreCheck = { turnId: string; reason: string; first: ScoreCheckSide; second: ScoreCheckSide; agreement: "agree" | "differ" | "not_comparable"; createdAt: string };
// ReportEvaluation gains: scoreCheck?: ScoreCheck | null; firstCheckOutdated?: boolean
export function ScoreCheckSection(props: { interviewId: string; turnId: string; answer: string | null;
  scoreCheck: ScoreCheck | null; firstCheckOutdated: boolean; aiBlocked: boolean }): JSX.Element
```

The action is a quiet button that opens a labelled radio group and a "Send" button. A new result replaces the action in component state; no reload. The table has the headers "Dimension", "First check", "Second check" and uses the dimension display names; a dimension only one side assessed shows "Not assessed" on the other. `report-view.tsx` renders the section inside each question, only when `!sample`, the report is completed and the evaluation has dimensions; it renders the R16 line once under the Per-question review heading, also for the sample. Errors use the same alert style and `userMessage`, with a "Try again" button; the chosen reason stays. Without a key, the button is disabled and `AiUnavailableNotice` (`compact`, `feature="score-check"`, not "report", which adds a sample report link) shows.

- [x] **Step 1:** Write failing tests:

```tsx
// no scoreCheck: button "Check this score again"; click -> four radios with the exact labels; Send without a choice does nothing
// "This is not what I said": shows the answer and "The score uses this text."; first Send click shows a
//   confirm button, no fetch yet; second click POSTs {reason:"not_what_i_said"}
// success: table with both scores, "Not assessed", new strengths and weaknesses, the agreement sentence for each of three values
// firstCheckOutdated true -> "The first check used an older version."
// failed fetch: alert, "Try again", chosen radio still checked
// aiAvailable false: button disabled, settings link shown
// sample view: "An AI gives these scores. It can be wrong." present, no "Check this score again"
```

- [x] **Step 2:** `cd web && npx vitest run src/components/interviews/score-check.test.tsx` — fails.
- [x] **Step 3:** Implement. Follow DESIGN.md tokens already used in `report-view.tsx`; the action is hidden in print.
- [x] **Step 4:** Run the three test files, `npm run lint`. PASS.

**Ruling:** `ScoreCheck` in `types.ts` also has `firstCheckOutdated` (see the Task 3 Ruling).

### Task 6: "Report a problem" in the web app

**Covers:** R23

**Files:**
- Create: `web/src/components/content/report-problem.tsx`, `report-problem.test.tsx`
- Modify: `web/src/components/drills/prep-bank-panel.tsx`, `drill-deck.tsx`, `web/src/components/coding/coding-lab.tsx`, `web/src/components/glossary/glossary-browser.tsx`

**Interfaces:**
- Consumes: Task 4 route.
- Produces:

```ts
export function ReportProblem(props: { contentType: "prep_bank" | "interview_drill" | "coding_challenge" | "glossary_term"; contentId: string }): JSX.Element
```

A quiet "Report a problem" button opens an inline form: a labelled reason select ("It is wrong", "It is unclear", "It is out of date", "A link is broken"), a labelled note textarea (`maxLength={500}`), the owner sentence, "Send report" and "Cancel". Success shows "Report sent." with `role="status"`. A failure shows `userMessage(caught, "Couldn't send the report. Try again.")` and keeps both fields. The parent gives it `key={contentId}` so a change of item resets it.

Placement: the revealed answer of the Prep Bank question and of the drill; the shown challenge in `coding-lab.tsx`; each term in `glossary-browser.tsx` (in the term's `<article>` card, outside the `<details>`, so every term has it).

- [x] **Step 1:** Write failing tests for `ReportProblem`: opens; shows the owner sentence; sends `{contentType, contentId, reason, note}` with PUT; confirms; keeps input after a rejected fetch. Add one assertion to each of the four parents' tests: the button is present for the shown item (and absent before reveal for the two drill kinds).
- [x] **Step 2:** `cd web && npx vitest run src/components/content` — fails.
- [x] **Step 3:** Implement.
- [x] **Step 4:** `npm test`, `npm run lint`, `npm run build`, `npx tsc --noEmit`. PASS (the known local CRLF failure `generated_css_matches_committed` excepted).

### Task 7: Runbook and documents

**Covers:** R24, R27

**Files:**
- Create: `docs/runbooks/content-reports.md`
- Modify: `docs/DECISION_LOG.md` (D-164), `docs/API_SPEC.md`, `docs/PRODUCT_SPEC.md`, `docs/AI_INTEGRATION.md`, `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, `docs/SECURITY_PRIVACY.md`, `GLOSSARY.md`

- [x] **Step 1:** Write the runbook with this query, and say that it must run with a read-only connection:

```sql
BEGIN READ ONLY;
SELECT content_type, content_id, reason, note, created_at
FROM content_reports
ORDER BY created_at DESC
LIMIT 200;
ROLLBACK;
```

- [x] **Step 2:** Update the documents: the two routes with their errors, the two tables (also in `schema.sql`), the second AI call and that it changes nothing, the privacy of notes, and the glossary entries **Score check** and **Content report**.
- [x] **Step 3:** `dotnet test --project tests/InterviewCoach.UnitTests -v:q`. PASS.

