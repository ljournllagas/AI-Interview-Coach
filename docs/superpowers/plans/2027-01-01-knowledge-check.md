# Knowledge Check Implementation Plan

**Status:** approved

**Spec:** docs/superpowers/specs/2027-01-01-knowledge-check-design.md

> To execute or resume this plan, invoke /planning.

**Goal:** A learner passes a multiple-choice Knowledge Check, creates a certificate, and sees all certificates on `/certificates`.

**Architecture:** Question banks are JSON files embedded in Infrastructure. A pure rules class picks and grades, a `KnowledgeCheckService` stores attempts in one new table, and the existing certificate table gets the kind `knowledge_check`. The web gets a `/certificates` page and an attempt page; the feature stays behind a setting that is off in production.

## Global Constraints

- An attempt has 30 questions. 24 or more correct is a pass. A failed attempt blocks a new start for 24 hours after its submit.
- Settings: `Features:KnowledgeChecks` and `Features:DraftKnowledgeChecks`. Both are `false` in `appsettings.json`, absent from `deploy/cloudrun.env.json`, and read on each request (R10, R53).
- The feature makes no AI call and needs no Gemini key or AI consent (R24).
- No response, page or export holds a correct option or an explanation of an open attempt (R17, R44).
- No new log lines. No log holds a holder name.
- New texts use none of the words in `BANNED_WORDS` of `web/src/lib/certificates/texts.ts`. Only the certificate, the Knowledge Check part and the attempt page show a score (R33).
- All pages work at 320 px with no horizontal scroll and by keyboard (R43).
- All banks stay `"reviewStatus": "draft"` in this work. Only the user sets `reviewed`.
- Do not make paid Gemini calls. Do not deploy or turn the setting on.
- Test commands use Microsoft.Testing.Platform: `dotnet test --project <project> --filter-class "*Name"`. Stop a running local API first, because it locks the DLLs. Integration tests need the database of `docker-compose.test.yml`.
- Web commands run in `web/`.

## Choices

- Each bank holds 96 questions, spread evenly over the competencies; extra questions go to the higher `coverageWeight`. The spec asks for 95 or more, and each question costs review time.
- A bank's `version` is the integer 1. A question id is `{profileKey}-001` to `{profileKey}-096`.
- The attempt column `questions` also holds the profile name, so the certificate takes the name of the pass without a new column.
- The 30 questions of an attempt are in random order, so competencies do not come in blocks.
- A start checks in this order: unknown profile (404), not offered, open attempt (200), pass, wait, create.
- The state stays `waiting` after 24 hours, and `nextAttemptAt` is then `null`. The browser clock then cannot change the button.
- A save returns 204. A submit returns 200 with the attempt. The 404 code of an attempt is `KNOWLEDGE_CHECK_NOT_FOUND`.
- A submit entry with no `option` is invalid input (400), not a missing answer.
- The `KNOWLEDGE_CHECK_WAIT` problem holds the time in `nextAttemptAt`.
- The page shows dates and times in Manila time, like the rest of the app.
- A delete of a certificate opens `/certificates?profile={key}`.
- The Career Profile choice is the chip list of Progress, moved into a shared component.
- The narrow header shows "Check" for the attempt page.
- One request gives the certificate list and the Coding Lab part, so one notice covers both when it fails.
- The attempt page sends the saves of one question one after another, so an older choice cannot land last.
- Tasks 9 to 11 write out each new text that the spec does not give.
- `@axe-core/playwright` is a new dev dependency: R43 asks for axe, and the repo does not have it. The axe check covers `#main-content`.

## Review Focus

1. A learner reads an open attempt (start, GET, status, export): no response holds `correctIndex` or `explanation`. Tasks 5, 6, 8.
2. Two tabs save different questions at the same time: both answers stay. Task 6.
3. A save failed and the learner submits: the server grades the choices on the page. Task 10.
4. The migration rolls back after a `knowledge_check` certificate exists: `Down` deletes it and restores the old check. Task 3.
5. A learner uses "Delete all my data": no attempt row stays. Task 8.

---

### Task 1: Bank format, bank checks and the first bank

**Covers:** R1, R2, R3, R5, R6, R7, R8, R50, R51, R68 (R4 ends in Task 20)

**Files:**
- Create: `src/InterviewCoach.Application/KnowledgeChecks/KnowledgeBank.cs`
- Create: `src/InterviewCoach.Infrastructure/KnowledgeChecks/KnowledgeCheckCatalog.cs`
- Create: `content/knowledge-checks/dotnet-backend-engineer.json`
- Modify: `src/InterviewCoach.Infrastructure/InterviewCoach.Infrastructure.csproj`
- Modify: `tests/InterviewCoach.UnitTests/CareerProfiles/RepoPaths.cs`
- Test: `tests/InterviewCoach.UnitTests/KnowledgeChecks/KnowledgeBankTests.cs`

**Interfaces:**
- Produces:

```csharp
namespace InterviewCoach.Application.KnowledgeChecks;
public sealed record BankSource(string Title, string Publisher, string Url);
public sealed record BankQuestion(string Id, string CompetencyKey, string Text, IReadOnlyList<string> Options, int CorrectIndex, string Explanation, BankSource Source);
public sealed record KnowledgeBank(string ProfileKey, int Version, string ReviewStatus, IReadOnlyList<BankQuestion> Questions);

namespace InterviewCoach.Infrastructure.KnowledgeChecks;
public static class KnowledgeCheckCatalog
{
    public static IReadOnlyList<KnowledgeBank> All { get; }
    public static KnowledgeBank? ForProfile(string profileKey);
    public static bool IsOffered(IConfiguration configuration, KnowledgeBank? bank);
}
```

`IsOffered` is `bank is not null && On("Features:KnowledgeChecks") && (bank.ReviewStatus == "reviewed" || On("Features:DraftKnowledgeChecks"))`, with `On` as in `ProjectProgressService.IsOn`.

- `RepoPaths.KnowledgeCheckContent` finds `content/knowledge-checks`.

**Bank drafting rules** (Tasks 16 to 20 use them too):

- Take the competencies from the latest `content/career-profiles/{profileKey}/vN.json` (highest N).
- Write 96 questions. Give each competency `96 / n` questions, and 1 more to the `96 % n` competencies with the highest `coverageWeight` (ties by key).
- Write at Junior to Mid-level depth. Use your knowledge and the `modelAnswer` texts of `content/interview-prep/{profileKey}.json`.
- Copy `source` (`title`, `publisher`, `url`) from an item of that prep bank, preferably of the same competency. Do not invent a URL.
- Give each question one answer that a specialist would not dispute. Make each wrong option plausible.
- Keep the 4 options close in length. The correct option must be the longest in 40% of the questions or fewer.
- Do not refer to the order or letter of options, in an option or an explanation.
- Write the explanation as 1 to 3 sentences that say why the correct option is correct.

- [x] **Step 1: Write the failing tests** in `KnowledgeBankTests`.

The test class holds `static List<string> Problems(KnowledgeBank bank, IReadOnlyCollection<string> competencyKeys, IReadOnlyCollection<string> sourceUrls)`. It returns one line for each broken rule.

| Rule | Condition of a problem |
|---|---|
| R2 | `ProfileKey` or `ReviewStatus` empty, `ReviewStatus` not `draft`/`reviewed`, `Version` < 1, no questions |
| R3 | an empty text, explanation, source field; not 4 non-empty options; `CorrectIndex` outside 0 to 3 |
| R5 | fewer than 95 questions |
| R6 | a competency with fewer than 3 questions, or a question with an unknown `competencyKey` |
| R7 | two equal options in one question, or a repeated id |
| R8 | `Source.Url` not in `sourceUrls` |
| R50 | the correct option is the single longest in more than 40% of the questions |
| R68 | an option or explanation matches `(?i:of the above)`, `(?i:both) A and\b` or `(?i:option) [A-D]\b` |

```csharp
[Fact] public void A_bad_bank_reports_each_rule()
// one hand-made bank that breaks every row above; Assert.Contains one problem line per rule id ("R2" ... "R68")

[Theory] [MemberData(nameof(Profiles))] // one row per file in RepoPaths.KnowledgeCheckContent
public void Bank_follows_the_rules(string profileKey)
// Assert.Empty(Problems(file, latest competency keys, prep bank urls)); Assert.Equal(profileKey, file.ProfileKey)

[Fact] public void Question_ids_are_unique_across_banks()

[Fact] public void The_catalog_loads_every_bank_file()
// KnowledgeCheckCatalog.All profile keys == file names
```

- [x] **Step 2: See them fail.** Run `dotnet test --project tests/InterviewCoach.UnitTests --filter-class "*KnowledgeBankTests"`. Expected: build FAIL, `KnowledgeCheckCatalog` does not exist.
- [x] **Step 3: Implement** the records and the catalog. Load resources as `ProjectCatalog` does, with the prefix `InterviewCoach.Infrastructure.KnowledgeChecks.BankSeeds.`. Add to the csproj:

```xml
<EmbeddedResource Include="..\..\content\knowledge-checks\*.json" LogicalName="InterviewCoach.Infrastructure.KnowledgeChecks.BankSeeds.%(Filename)%(Extension)" />
```

- [x] **Step 4: Draft** `content/knowledge-checks/dotnet-backend-engineer.json` by the drafting rules.
- [x] **Step 5: See them pass.** Run the command of Step 2. Expected: PASS.

### Task 2: Review script

**Covers:** R52

**Files:**
- Create: `scripts/knowledge-check-review.mjs`
- Modify: `.github/workflows/ci.yml` (job `ops-scripts`)
- Test: `scripts/knowledge-check-review.test.mjs`

**Interfaces:**
- Consumes: the bank format of Task 1.
- Produces: `node scripts/knowledge-check-review.mjs` writes `artifacts/knowledge-check-review/{profileKey}.md`. The script exports `renderBank(bank, competencyNames)` and runs only when called as the main module.

- [x] **Step 1: Write the failing test** (`node:test`, as `scripts/replay-tombstones.test.mjs`).

```js
const text = renderBank(bank, new Map([["c1", "Collections"]]));
// bank: one question, id "p-001", correctIndex 2
assert.match(text, /p-001/);
assert.match(text, /Collections/);
assert.match(text, /\[x\] third option/);
assert.match(text, /\[ \] first option/);
assert.match(text, /Because of this\./);
assert.match(text, /\[Source title\]\(https:\/\/example\.test\/doc\)/);
```

- [x] **Step 2: See it fail.** Run `node --test scripts/knowledge-check-review.test.mjs`. Expected: FAIL, module not found.
- [x] **Step 3: Implement** the script. It reads each bank, takes competency names from the latest profile version, and groups questions by competency. It uses only Node built-ins. Add the test command to `ops-scripts` in `ci.yml`.
- [x] **Step 4: See it pass.** Run the command of Step 2, then `node scripts/knowledge-check-review.mjs`. Expected: PASS, then one `.md` file for each bank.

### Task 3: Attempt table and certificate kind check

**Covers:** R48, R27 (schema)
**Risk:** high — schema change and persisted data.

**Files:**
- Create: `src/InterviewCoach.Domain/KnowledgeChecks/KnowledgeCheckAttempt.cs`
- Create: `src/InterviewCoach.Infrastructure/Persistence/Configurations/KnowledgeCheckAttemptConfiguration.cs`
- Create: `src/InterviewCoach.Infrastructure/Persistence/Migrations/*_KnowledgeCheckAttempts.cs` (generated, then edited)
- Modify: `src/InterviewCoach.Infrastructure/Persistence/AppDbContext.cs`, `.../Configurations/CertificateConfiguration.cs`, `src/InterviewCoach.Domain/Certificates/Certificate.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Persistence/InitialMigrationTests.cs` (table list), `.../Deletion/DeletionTestBase.cs` (clean-up list)
- Test: `tests/InterviewCoach.IntegrationTests/Persistence/KnowledgeCheckMigrationTests.cs`

**Interfaces:**
- Produces:

```csharp
namespace InterviewCoach.Domain.KnowledgeChecks;
public sealed class KnowledgeCheckAttempt : IUserOwned
{
    public Guid UserId { get; set; }
    public Guid Id { get; set; }
    public string CareerProfileKey { get; set; } = string.Empty;
    public string Questions { get; set; } = "{}";   // jsonb
    public string Answers { get; set; } = "{}";     // jsonb
    public int? CorrectCount { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
}
// AppDbContext: public DbSet<KnowledgeCheckAttempt> KnowledgeCheckAttempts => Set<KnowledgeCheckAttempt>();
// Certificate: public const string KnowledgeCheck = "knowledge_check";
```

Configuration: table `knowledge_check_attempts`; `Id` default `gen_random_uuid()`; `CareerProfileKey` max 80; both JSON columns `jsonb`; unique index `ux_knowledge_check_attempts_open` on `(UserId, CareerProfileKey)` with filter `submitted_at IS NULL`. The kind check becomes `kind IN ('coding_track', 'practice_interview', 'knowledge_check')`.

- [x] **Step 1: Write the failing test** `KnowledgeCheckMigrationTests`, in the form of `CodingCertificatesMigrationTests`.

```csharp
// migrate to 20261231142706_CodingCertificates, then to the new migration
// insert one user, one coding_track certificate, one knowledge_check certificate
// a second open attempt for the same user and profile fails with PostgresErrorCodes.UniqueViolation
// after submitted_at is set on the first, a second open attempt succeeds
// migrate back down:
//   knowledge_check_attempts does not exist
//   certificates holds 1 row, kind 'coding_track'
//   inserting kind 'knowledge_check' fails with PostgresErrorCodes.CheckViolation
```

- [x] **Step 2: See it fail.** Run `dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*KnowledgeCheckMigrationTests"`. Expected: FAIL.
- [x] **Step 3: Implement** the entity and configuration. Run `dotnet tool restore`, then `dotnet ef migrations add KnowledgeCheckAttempts --project src/InterviewCoach.Infrastructure --startup-project src/InterviewCoach.Api`. Add this as the first statement of `Down`, before the old check returns:

```csharp
migrationBuilder.Sql("DELETE FROM certificates WHERE kind = 'knowledge_check';");
```

Add the table to `InitialMigrationTests` and `DeletionTestBase`.

- [x] **Step 4: See it pass.** Run `dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*KnowledgeCheckMigrationTests" --filter-class "*InitialMigrationTests"`. Expected: PASS.

### Task 4: Picking and grading rules

**Covers:** R12, R54, R13, R14, R20

**Files:**
- Create: `src/InterviewCoach.Application/KnowledgeChecks/KnowledgeCheckRules.cs`
- Test: `tests/InterviewCoach.UnitTests/KnowledgeChecks/KnowledgeCheckRulesTests.cs`

**Interfaces:**
- Consumes: `BankQuestion`, `BankSource` (Task 1).
- Produces:

```csharp
public sealed record PickCompetency(string Key, string Name, decimal Weight);
public sealed record AttemptQuestion(string Id, string CompetencyKey, string CompetencyName, string Text, IReadOnlyList<string> Options, int CorrectIndex, string Explanation, BankSource Source);
public sealed record AttemptPaper(string ProfileName, IReadOnlyList<AttemptQuestion> Questions);
public sealed record CompetencyScore(string Key, string Name, int Correct, int Total);
public sealed record WrongAnswer(string QuestionId, string CompetencyKey, string CompetencyName, string Text, IReadOnlyList<string> Options, int Chosen, int Correct, string Explanation, BankSource Source);
public sealed record KnowledgeCheckGrade(int CorrectCount, bool Passed, IReadOnlyList<CompetencyScore> Competencies, IReadOnlyList<WrongAnswer> Wrong);

public static class KnowledgeCheckRules
{
    public const int QuestionCount = 30;
    public const int PassMark = 24;
    public static readonly TimeSpan RetryWait = TimeSpan.FromHours(24);
    public static IReadOnlyList<AttemptQuestion> Pick(IReadOnlyList<PickCompetency> competencies, IReadOnlyList<BankQuestion> bank, IReadOnlyDictionary<string, int> timesSeen, Random random);
    public static KnowledgeCheckGrade Grade(AttemptPaper paper, IReadOnlyDictionary<string, int> answers);
}
```

`Pick`: order competencies by `Weight` descending, then `Key` ordinal. Take passes over that list, 1 question per competency per pass, until 30 questions or a pass adds none. Within a competency, take the unused question with the lowest `timesSeen` (absent = 0); choose at random among equals. Shuffle each question's options and move `CorrectIndex` with them. Return the questions in random order.

- [x] **Step 1: Write the failing tests.**

```csharp
// 22 competencies, 5 questions each:
Assert.Equal(30, picked.Count);
Assert.Equal(30, picked.Select(q => q.Id).Distinct().Count());
// every competency once; exactly the 8 highest weights twice; with equal weights, the 8 first keys
// timesSeen: 4 of the 5 questions of one competency seen once -> the unseen one is picked, for 20 seeds
// options: same set as the bank question, and picked.Options[picked.CorrectIndex] == bank.Options[bank.CorrectIndex]
// over 20 seeds, at least one question has a changed option order
// Grade: 24 right -> Passed true, CorrectCount 24; 23 right -> Passed false
// Grade: Competencies sum to 30; Wrong holds each wrong question with Chosen and Correct
// Grade: a question with no answer counts as wrong and is not in Wrong
```

- [x] **Step 2: See them fail.** Run `dotnet test --project tests/InterviewCoach.UnitTests --filter-class "*KnowledgeCheckRulesTests"`. Expected: build FAIL.
- [x] **Step 3: Implement** the signatures above. `Competencies` keeps the order in which each competency first appears in the paper.
- [x] **Step 4: See them pass.** Run the command of Step 2. Expected: PASS.

### Task 5: Status and start

**Covers:** R9, R10, R53, R11, R15, R16, R17, R21, R22, R24, R25, R26 (start), R59, R60, R70

**Risk:** high — new external contract, auth and concurrency.

**Files:**
- Create: `src/InterviewCoach.Application/KnowledgeChecks/KnowledgeCheckContracts.cs`
- Create: `src/InterviewCoach.Infrastructure/KnowledgeChecks/KnowledgeCheckService.cs`
- Create: `src/InterviewCoach.Api/Endpoints/KnowledgeCheckEndpoints.cs`
- Modify: `src/InterviewCoach.Api/Program.cs` (register the service beside `CertificateService`, map beside `CertificateEndpoints`)
- Modify: `src/InterviewCoach.Api/appsettings.json`, `appsettings.Development.json`, `scripts/e2e-up.sh`, `scripts/e2e-up.ps1`
- Test: `tests/InterviewCoach.IntegrationTests/KnowledgeChecks/KnowledgeCheckEndpointTests.cs`
- Test: `tests/InterviewCoach.UnitTests/KnowledgeChecks/KnowledgeCheckSettingsTests.cs`

**Interfaces:**
- Consumes: `KnowledgeCheckCatalog`, `KnowledgeCheckRules`, `KnowledgeCheckAttempt`, `CareerProfileQueries.GetAsync` and `GetCompetenciesAsync(key, null, ct)`, `ScoreEventWriter.LockAsync`.
- Produces:

```csharp
public sealed record OpenAttemptSummary(Guid Id, int Answered);
public sealed record SubmittedAttemptSummary(Guid Id, int CorrectCount, bool Passed, DateTimeOffset SubmittedAt);
public sealed record KnowledgeCheckStatusView(bool Offered, string State, OpenAttemptSummary? OpenAttempt, SubmittedAttemptSummary? LastAttempt, DateTimeOffset? NextAttemptAt);
public sealed record KnowledgeCheckQuestionView(string Id, string CompetencyName, string Text, IReadOnlyList<string> Options);
public sealed record CompetencyResultView(string Key, string Name, int Correct, int Total, bool InLatestProfile);
public sealed record KnowledgeCheckResultView(int CorrectCount, int QuestionCount, bool Passed, IReadOnlyList<CompetencyResultView> Competencies, IReadOnlyList<WrongAnswer> Wrong);
public sealed record KnowledgeCheckAttemptView(Guid Id, string CareerProfileKey, string ProfileName, bool Offered, DateTimeOffset? SubmittedAt, IReadOnlyList<KnowledgeCheckQuestionView> Questions, IReadOnlyDictionary<string, int> Answers, KnowledgeCheckResultView? Result);
public sealed record KnowledgeCheckStart(KnowledgeCheckAttemptView? Attempt, bool IsNew, DateTimeOffset? NextAttemptAt);

public static class KnowledgeCheckErrors // each (int Status, string Code, string Detail)
{
    NotFound        = (404, "KNOWLEDGE_CHECK_NOT_FOUND",   "Attempt not found.");
    ProfileNotFound = (404, "CAREER_PROFILE_NOT_FOUND",    "Career Profile not found.");
    NotOffered      = (409, "KNOWLEDGE_CHECK_NOT_OFFERED", "The Knowledge Check is not offered now.");
    Passed          = (409, "KNOWLEDGE_CHECK_PASSED",      "You already passed this Knowledge Check.");
    Wait            = (409, "KNOWLEDGE_CHECK_WAIT",        "You can try again 24 hours after your last try.");
    Submitted       = (409, "KNOWLEDGE_CHECK_SUBMITTED",   "This attempt is already submitted.");
    Incomplete      = (409, "KNOWLEDGE_CHECK_INCOMPLETE",  "Answer every question before you submit.");
}

public sealed class KnowledgeCheckService(AppDbContext db, TimeProvider clock, IConfiguration configuration, CareerProfileQueries profiles)
{
    public Task<DocumentOutcome<KnowledgeCheckStatusView>> GetStatusAsync(string profileKey, CancellationToken ct);
    public Task<DocumentOutcome<KnowledgeCheckStart>> StartAsync(string profileKey, CancellationToken ct);
}
```

Routes, in a group `/api/v1/knowledge-checks` with `RequireAuthorization()` and the `no-store` filter of `CertificateEndpoints`:

| Route | Result |
|---|---|
| `GET /{profileKey}` | 200 `KnowledgeCheckStatusView` |
| `POST /{profileKey}/attempts` (with `AntiforgerySetup.Filter`) | 201 attempt with `Location: /api/v1/knowledge-check-attempts/{id}`; 200 for the open one; `NextAttemptAt` set → `ProblemMapping.Problem(409, Wait.Code, Wait.Detail, { ["nextAttemptAt"] })` |

Rules of the service:

- A `profileKey` with `\0` or with no active published profile is `ProfileNotFound`.
- `State` is the first that applies: `created` (a `knowledge_check` certificate for the profile), `passed` (a submitted attempt with `CorrectCount >= 24`), `in_progress`, `waiting` (a submitted attempt), `not_started`.
- `LastAttempt` is the latest by `SubmittedAt`. `NextAttemptAt` is its `SubmittedAt + 24 h` only in state `waiting` and only while that time is ahead.
- A start takes the lock in a transaction, then checks: not offered, open attempt, pass, wait, create.
- `timesSeen` counts each question id over all attempts of the learner for the profile.
- The stored paper takes `ProfileName` from `GetAsync(...).DisplayName` and competency names from `GetCompetenciesAsync`.
- The attempt view of an open attempt has `Result = null`.

**Ruling:** the service has no `\0` check — `profileKey` comes only from the path, and the server refuses `%00` there with 400 before any route runs.

- [x] **Step 1: Write the failing tests.** Use the host and sign-in pattern of `CertificateEndpointTests`, with `factory.WithConfig(("Features:KnowledgeChecks","true"), ("Features:DraftKnowledgeChecks","true"))`, and the profile `dotnet-backend-engineer`.

```csharp
Routes_need_sign_in_onboarding_antiforgery_and_are_never_cached
// anonymous GET and POST -> 401; completeOnboarding:false -> 403 ONBOARDING_REQUIRED
// POST with no token -> 400 and 0 rows; every response has Cache-Control no-store

Start_creates_30_questions_and_hides_the_answers
// 201, Location; questions 30 distinct ids, each 4 options, competencyName not empty
// raw body of the start and of the status holds neither "correctIndex" nor "explanation"
// second start -> 200 with the same id; 1 row
// status: offered true, state "in_progress", openAttempt.answered 0

Two_starts_at_once_make_one_attempt
// Task.WhenAll of two POSTs -> one 201, one 200, same id, 1 row

A_failed_try_waits_24_hours_and_a_pass_ends_the_tries
// set submitted_at = now - 23h, correct_count 23 in the database -> 409 KNOWLEDGE_CHECK_WAIT, nextAttemptAt = submitted_at + 24h
//   status: state "waiting", nextAttemptAt not null, lastAttempt.correctCount 23, passed false
// submitted_at = now - 25h -> status nextAttemptAt null, state "waiting"; start -> 201
//   and the new attempt shares no question id with the first (R13: every competency has an unseen question)
// correct_count 24 -> 409 KNOWLEDGE_CHECK_PASSED; status state "passed"

Not_offered_unless_the_settings_allow_it
// both settings off -> status offered false; start -> 409 KNOWLEDGE_CHECK_NOT_OFFERED
// KnowledgeChecks on, Draft off -> same (the bank is draft)
// a setting changed on the running host applies to the next request (R53)
// with an open attempt and settings off, start -> 409 KNOWLEDGE_CHECK_NOT_OFFERED

An_unknown_profile_is_404 // GET and POST of /knowledge-checks/nope -> 404 CAREER_PROFILE_NOT_FOUND
// A start needs no Gemini key and no AI consent: the signed-in test user has none (R24).
```

`KnowledgeCheckSettingsTests`: read the files from `TempRepo.Real`, as `ProjectCatalogTests` does. `appsettings.json` holds both settings as `false`; `appsettings.Development.json` as `true`; `scripts/e2e-up.sh` and `.ps1` set both; `deploy/cloudrun.env.json` does not contain `KnowledgeChecks`.

- [x] **Step 2: See them fail.** Run `dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*KnowledgeCheckEndpointTests"` and `dotnet test --project tests/InterviewCoach.UnitTests --filter-class "*KnowledgeCheckSettingsTests"`. Expected: FAIL.
- [x] **Step 3: Implement** contracts, service, endpoints and settings.
- [x] **Step 4: See them pass.** Run the commands of Step 2. Expected: PASS.

### Task 6: Read, save and submit an attempt

**Covers:** R18, R55, R56, R19, R69, R57, R76, R79, R20, R23, R58, R71, R15, R26, R25

**Risk:** high — external contract, concurrency and persisted data.

**Files:**
- Modify: the contracts, service and endpoints of Task 5
- Test: `tests/InterviewCoach.IntegrationTests/KnowledgeChecks/KnowledgeCheckAnswerTests.cs`

**Interfaces:**
- Produces:

```csharp
public sealed record KnowledgeAnswerInput(int? Option);
public sealed record KnowledgeSubmitAnswer(string? QuestionId, int? Option);
public sealed record KnowledgeSubmitInput(IReadOnlyList<KnowledgeSubmitAnswer?>? Answers);

// KnowledgeCheckService
public Task<DocumentOutcome<KnowledgeCheckAttemptView>> GetAsync(Guid id, CancellationToken ct);
public Task<DocumentOutcome<bool>> SaveAsync(Guid id, string questionId, KnowledgeAnswerInput? input, CancellationToken ct);
public Task<DocumentOutcome<KnowledgeCheckAttemptView>> SubmitAsync(Guid id, KnowledgeSubmitInput? input, CancellationToken ct);
```

Routes, in a group `/api/v1/knowledge-check-attempts` with the same filters: `GET /{id:guid}` → 200; `PUT /{id:guid}/answers/{questionId}` → 204; `POST /{id:guid}/submit` → 200.

Rules:

- Save and submit take the lock in a transaction, then read the row.
- A save checks: attempt (404), submitted (`Submitted`), offered (`NotOffered`), input (400).
- A submit checks: attempt (404), submitted (200 with the stored result), offered, input (400), missing answers (`Incomplete`).
- Invalid input: a null list entry, no `questionId`, an unknown or repeated id, no `option`, or an option outside 0 to 3. Report it under `answers` for a submit and `option` for a save.
- A submit replaces `Answers` with the submitted set, sets `CorrectCount` and `SubmittedAt`.
- A submitted view has empty `Questions` and `Answers`, and a `Result` from `Grade`. `InLatestProfile` is true when the latest profile version has the competency key. An inactive profile gives false for all.

- [x] **Step 1: Write the failing tests.** A helper reads the stored paper from the database and builds answers with a chosen number of correct ones.

```csharp
A_save_is_stored_and_a_later_save_replaces_it
// PUT option 1 then 2 -> 204; GET answers[questionId] == 2; status openAttempt.answered 1
Two_saves_at_once_keep_both_answers
// hold ScoreEventWriter.LockAsync in a second context (as CertificateEndpointTests does),
// start two PUTs for different questions, release -> GET holds both
An_open_attempt_shows_questions_and_no_answers
// 30 questions, offered true, raw body has neither "correctIndex" nor "explanation"
Submit_grades_the_sent_answers
// save 1 wrong answer first, submit 24 correct -> passed true, correctCount 24, 6 wrong entries
// each wrong entry: chosen, correct, explanation, source.url; competencies totals sum to 30, inLatestProfile true
// 23 correct on another learner -> passed false
Submit_refuses_bad_input_and_missing_answers
// 29 answers -> 409 KNOWLEDGE_CHECK_INCOMPLETE; repeated id, unknown id, option 4, option null, [null] -> 400
// the attempt stays open and unchanged
After_the_submit
// PUT -> 409 KNOWLEDGE_CHECK_SUBMITTED, also with option 9; second submit with {} -> 200, same result
// also with the settings off: second submit 200 and GET 200
Order_of_checks_while_not_offered
// open attempt: PUT option 9 -> 409 KNOWLEDGE_CHECK_NOT_OFFERED; submit [] -> 409 NOT_OFFERED; GET -> 200 offered false
Another_learner_gets_404 // GET, PUT, submit -> 404 KNOWLEDGE_CHECK_NOT_FOUND, no change
Writes_need_antiforgery_and_are_never_cached
```

- [x] **Step 2: See them fail.** Run `dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*KnowledgeCheckAnswerTests"`. Expected: build FAIL.
- [x] **Step 3: Implement** the three methods and routes.
- [x] **Step 4: See them pass.** Run `dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*KnowledgeCheck*"`. Expected: PASS.

### Task 7: The `knowledge_check` certificate

**Covers:** R27, R61, R62, R28, R29, R65

**Risk:** high — external contract and persisted data.

**Files:**
- Modify: `src/InterviewCoach.Application/Certificates/CertificateContracts.cs`
- Modify: `src/InterviewCoach.Infrastructure/Certificates/CertificateService.cs`
- Test: `tests/InterviewCoach.IntegrationTests/KnowledgeChecks/KnowledgeCheckCertificateTests.cs`

**Interfaces:**
- Consumes: `Certificate.KnowledgeCheck`, `KnowledgeCheckCatalog.IsOffered`, `AttemptPaper`.
- Produces:

```csharp
public sealed record KnowledgeCheckCertificateFacts(string ProfileName, int QuestionCount, int CorrectCount, DateTimeOffset PassedAt);
// CertificateView.Facts changes from CodingCertificateFacts to object; JSON then holds the fields of the kind.
```

Rules of `CreateAsync`:

- `kind` must be `coding_track` or `knowledge_check`: "Only a coding track or Knowledge Check certificate can be created."
- `targetLevel` must be null: "This certificate has no target level."
- Then for both kinds: lock, existing certificate of that kind and profile (200).
- For `knowledge_check`: not offered → `CertificateErrors.NotOffered`; no submitted attempt with `CorrectCount >= 24` → `NotEarned`; else create with `RulesVersion = 1` and facts from that attempt (`ProfileName` from its paper).
- `Features:CodingCertificates` does not affect `knowledge_check`.
- `ToView` picks the facts type by `row.Kind`.

- [x] **Step 1: Write the failing tests.** Seed a submitted attempt directly in the database.

```csharp
Create_checks_input_existing_offer_and_pass_in_that_order
// holderName "" -> 400; no attempt, settings off -> 409 CERTIFICATE_NOT_OFFERED;
// settings on, correct_count 23 -> 409 CERTIFICATE_NOT_EARNED; correct_count 24 -> 201; again -> 200 same id, also with settings off
// unknown profile "nope" -> 409 CERTIFICATE_NOT_OFFERED
The_facts_are_those_of_the_pass_and_stay
// facts: profileName, questionCount 30, correctCount 24, passedAt == submitted_at; no trackName
// change the stored paper's profileName afterwards -> GET facts unchanged
Read_rename_and_delete_work_as_for_coding // list holds it with coding setting off; rename; delete; create again -> 201, same facts
A_coding_certificate_keeps_its_facts // list with one of each kind: coding facts has trackName, languages
```

- [x] **Step 2: See them fail.** Run `dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*KnowledgeCheckCertificateTests"`. Expected: FAIL, `kind` is refused.
- [x] **Step 3: Implement** the rules.
- [x] **Step 4: See them pass.** Run `dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*Certificate*"`. Expected: PASS.

### Task 8: Export and deletion

**Covers:** R44, R45

**Risk:** high — personal data.

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Users/AccountExportService.cs`
- Modify: `src/InterviewCoach.Infrastructure/Deletion/DeletionService.cs`
- Modify: `src/InterviewCoach.Api/Endpoints/TestResetEndpoints.cs`
- Modify: `scripts/replay-tombstones.mjs`
- Test: `tests/InterviewCoach.IntegrationTests/KnowledgeChecks/KnowledgeCheckDataTests.cs` (`: DeletionTestBase`)
- Test: `tests/InterviewCoach.IntegrationTests/Endpoints/TestResetEndpointTests.cs`
- Test: `scripts/replay-tombstones.test.mjs`

**Interfaces:**
- Produces: export property `knowledgeCheckAttempts`, one entry per attempt by `startedAt`: `id`, `careerProfileKey`, `profileName`, `startedAt`, `submittedAt`, `correctCount`, `answers`, `questions`. A question of an open attempt has `id`, `competencyKey`, `competencyName`, `text`, `options`, `source`. A submitted one also has `correctIndex` and `explanation`.

- [x] **Step 1: Write the failing tests.**

```csharp
The_export_holds_attempts_and_hides_the_open_answers
// one submitted and one open attempt; open entry text has neither "correctIndex" nor "explanation"; submitted has both
Delete_all_removes_attempts_and_certificates // 0 rows for the user, another user's rows stay
Account_deletion_removes_attempts
```

Add a `knowledge_check_attempts` row to `TestResetEndpointTests` and assert 0 after the reset. In `replay-tombstones.test.mjs`, expect the line `` `DELETE FROM knowledge_check_attempts WHERE user_id = '${legacy}';` `` after the `project_progress_items` line and before the `certificates` line.

- [x] **Step 2: See them fail.** Run `dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*KnowledgeCheckDataTests" --filter-class "*TestResetEndpointTests"` and `node --test scripts/replay-tombstones.test.mjs`. Expected: FAIL.
- [x] **Step 3: Implement.** Add `await db.KnowledgeCheckAttempts.ExecuteDeleteAsync(ct);` beside the certificate delete, the table to the reset `TRUNCATE`, the SQL line to the replay script, and the export property.
- [x] **Step 4: See them pass.** Run the commands of Step 2. Expected: PASS.

### Task 9: Web certificate kinds

**Covers:** R30, R31, R32, R63, R64, R72, R73, R37 (delete), R29

**Files:**
- Modify: `web/src/lib/certificates/types.ts`, `texts.ts`, `web/src/lib/dates.ts`
- Modify: `web/src/components/certificates/certificate-sheet.tsx`, `certificate-actions.tsx`, `how-earned.tsx`, `certificates-card.tsx`
- Modify: `web/src/app/(app)/certificates/[id]/page.tsx`
- Test: `certificate-sheet.test.tsx`, `certificate-actions.test.tsx` in `web/src/components/certificates/`

**Interfaces:**
- Produces:

```ts
export type KnowledgeCheckCertificateFacts = { profileName: string; questionCount: number; correctCount: number; passedAt: string };
type CertificateBase = { id: string; careerProfileKey: string; holderName: string; code: string; issuedAt: string };
export type CertificateView = CertificateBase &
  ({ kind: "coding_track"; facts: CodingCertificateFacts } | { kind: "knowledge_check"; facts: KnowledgeCheckCertificateFacts });
export function HowEarned({ kind }: { kind: "coding_track" | "knowledge_check" });
export function formatManilaDateTime(value: string): string; // dateStyle "medium", timeStyle "short"
```

Texts:

| Where | `knowledge_check` |
|---|---|
| Sheet, main line | `answered {correct} of 30 multiple-choice questions correctly in the **{profile name}** Knowledge Check.` |
| Sheet, facts line | `The pass mark is 24 of 30. Passed on {date}.` |
| CV line | `Certificate of practice, Knowledge Check, {profile name}, AI Interview Coach, {month year}` |
| List title | `Certificate of practice, {profile name} Knowledge Check, {date}` |
| Delete body | `This removes the certificate, your name on it and its code. Your Knowledge Check result stays.` |
| How this is earned | `Each attempt has 30 multiple-choice questions, with at least one for each competency of the Career Profile.` / `You need 24 of 30 to pass.` / `After a try that does not pass, you can try again 24 hours later.` |

Both kinds: the sheet foot says `How this is earned: see Certificates in the app.` The heading, code line and "What this does not say" box do not change.

- [x] **Step 1: Write the failing tests** with a `knowledge_check` fixture (`correctCount: 26`).

```ts
// sheet: textContent contains each sheet text above with 26 and "Data Engineer", and the new foot; not "coding challenges"
// actions: copy writes the CV line; the delete dialog shows the Knowledge Check body; after delete push("/certificates?profile=data-engineer")
// coding fixture: delete pushes "/certificates?profile=data-engineer"; old texts unchanged
// HowEarned kind="knowledge_check" has the three items
// BANNED_WORDS: none in the sheet outside the "What this does not say" box
```

- [x] **Step 2: See them fail.** Run `npx vitest run src/components/certificates`. Expected: FAIL.
- [x] **Step 3: Implement.** Branch on `certificate.kind` in `copyLine`, `certificateTitle`, the sheet and the actions. The certificate page passes `certificate.kind` to `HowEarned`.
- [x] **Step 4: See them pass.** Run `npx vitest run src/components/certificates` and `npx tsc --noEmit`. Expected: PASS. The card passes `kind="coding_track"`.

### Task 10: Attempt page

**Covers:** R40, R41, R42, R67, R75, R77, R78

**Files:**
- Create: `web/src/lib/knowledge-check/types.ts`
- Create: `web/src/components/knowledge-check/attempt-form.tsx`, `attempt-result.tsx`
- Create: `web/src/app/(app)/certificates/attempts/[id]/page.tsx`
- Test: `attempt-form.test.tsx`, `attempt-result.test.tsx` beside the components

**Interfaces:**
- Consumes: the JSON of `KnowledgeCheckAttemptView` (Task 5), `setArrival`/`takeArrival`, `apiFetch`, `ApiError`.
- Produces: `types.ts` mirrors `KnowledgeCheckStatusView`, `KnowledgeCheckAttemptView` and their parts in camelCase. The state type is `"not_started" | "in_progress" | "waiting" | "passed" | "created"`.
- `AttemptForm({ attempt })`, `AttemptResult({ attempt })`.

The page is a server component like `certificates/[id]/page.tsx` (same three guards, `notFound` on 404). Title: "Knowledge Check". It renders `AttemptResult` when `result` is set; else the message when `offered` is false; else `AttemptForm`.

Texts: heading `{profile name} Knowledge Check`; button `Submit`; link `Back to Certificates` to `/certificates?profile={key}`; unavailable: `The Knowledge Check is not available right now. Answers that were saved stay.`
Result: heading `Your result`; `You got {c} of 30. You passed.` or `You got {c} of 30. You need 24 to pass.`; heading `By competency`; rows `{name}: {correct} of {total}`; for a competency with a wrong answer and `inLatestProfile`, the name links to `/career-profiles/{key}/competencies/{competencyKey}`; heading `Questions you got wrong`; `Your answer: {text}`, `Correct answer: {text}`, explanation, `Source: {title}, {publisher}` as a link. The result has no link to create a certificate: `Back to Certificates` leads to the button.

Form behaviour:

- One `fieldset` with `legend` per question, numbered 1 to 30, with 4 radios.
- `{n} of 30 answered` counts the choices on the page; it starts from `answers`.
- Each change sends `PUT .../answers/{questionId}` with `{ option }`. Saves of one question chain on the previous one.
- A failed save keeps the choice and shows `Your answer was not saved. Submit still sends it.` (`role="alert"`) at that question.
- While n < 30, show `Answer {30 - n} more to submit.`; the button is `aria-disabled` and a click sends nothing.
- Submit sends all 30 choices. On success: `setArrival(path)` and `router.refresh()`.
- On `KNOWLEDGE_CHECK_SUBMITTED` or `KNOWLEDGE_CHECK_NOT_OFFERED` (save or submit): `router.refresh()`.
- On another submit failure: keep the choices and show `Your answers were not submitted. Try again.`
- The result heading takes focus when `takeArrival(path)` is true, as `CertificateHeading` does.

- [x] **Step 1: Write the failing tests.**

```ts
// form: 30 groups; "0 of 30 answered"; "Answer 30 more to submit."; a click on Submit calls nothing
// a choice calls PUT with { option: 2 } and shows "1 of 30 answered"
// a rejected PUT keeps the radio checked and shows the not-saved text; Submit still sends that choice
// two quick changes of one question: the second PUT starts after the first settles
// 30 choices -> POST submit with 30 { questionId, option } entries
// ApiError code KNOWLEDGE_CHECK_SUBMITTED on save and NOT_OFFERED on submit -> router.refresh
// a 500 on submit -> the retry text, choices stay
// result: both summary lines by passed; link only for a competency with a wrong answer and inLatestProfile;
//   a competency with inLatestProfile false shows its name with no link; chosen and correct texts; source link
// no BANNED_WORDS in either component
```

- [x] **Step 2: See them fail.** Run `npx vitest run src/components/knowledge-check`. Expected: FAIL, modules not found.
- [x] **Step 3: Implement** the types, components and page with the `ui/` components and `field-*` classes of `name-form.tsx`.
- [x] **Step 4: See them pass.** Run `npx vitest run src/components/knowledge-check` and `npx tsc --noEmit`. Expected: PASS.

### Task 11: Certificates page

**Covers:** R34, R66, R38, R39, R74, R32, R33, R72 (closed part)

**Files:**
- Create: `web/src/app/(app)/certificates/page.tsx`
- Create: `web/src/components/certificates/certificate-list.tsx`, `coding-part.tsx`, `knowledge-check-part.tsx`, `load-failed.tsx`
- Create: `web/src/components/career-profiles/profile-chips.tsx`
- Modify: `web/src/components/certificates/certificates-card.tsx` (uses the new list and coding part)
- Modify: `web/src/app/(app)/progress/page.tsx` (uses the shared chips)
- Test: `web/src/app/(app)/certificates/certificates-page.test.tsx`, `web/src/components/certificates/knowledge-check-part.test.tsx`

**Interfaces:**
- Consumes: `KnowledgeCheckStatusView`, `formatManilaDateTime`, `HowEarned`, `NameForm`, `resolveCareerProfile`.
- Produces:

```ts
CertificateList({ certificates }: { certificates: CertificateView[] })     // the <ul> of the card
CodingPart({ track }: { track: CodingTrackView })                          // TrackPart of the card
KnowledgeCheckPart({ profileKey, status }: { profileKey: string; status: KnowledgeCheckStatusView })
LoadFailed({ text }: { text: string })                                     // text + "Try again" (router.refresh)
ProfileChips({ profiles, selectedKey, defaultKey, learnerKeys, basePath }: {...})  // the <nav aria-label="Career Profile"> of Progress
```

Page:

- `PageHeader` title `Certificates`, description `Your certificates of practice and the ways to earn them.`
- Reads `/api/v1/career-profiles`, `/api/v1/bootstrap`, then in parallel `/api/v1/certificates?careerProfileKey={key}` and `/api/v1/knowledge-checks/{key}`, each with `.catch(() => null)`.
- Keeps the sign-in and `ConnectingShell` guards of `progress/page.tsx`.
- Cards in this order: `Your certificates` (only when the list is not empty), `Coding Lab` (`CodingPart` and `HowEarned kind="coding_track"`, only when `enabled && track`), `Knowledge Check`.
- With no active Career Profile, read `/api/v1/certificates` with no key and show only the list, or the empty message.
- Each part is keyed by the profile, so an open name form does not move to another profile.
- A failed request: `Your certificates and the Coding Lab part did not load.` or `The Knowledge Check part did not load.`
- When both requests worked, the list is empty, the coding part is not offered and `status.offered` is false: `No certificate is offered right now.`

`KnowledgeCheckPart` shows the table of R39, with `Start` and `Try again` posting to `/attempts` and then opening `/certificates/attempts/{id}`. `Continue` and `See your answers` are links to the open and the last submitted attempt. `Create my certificate` opens `NameForm`, posts `{ kind: "knowledge_check", careerProfileKey, holderName }`, calls `setArrival` and opens `/certificates/{id}`. A failed start shows `Couldn't start the Knowledge Check. Try again.`; a 409 also calls `router.refresh()`. `KnowledgeCheckPart` renders its own `Card`. When `offered` is false it shows only `See your answers`, and returns `null` with no `lastAttempt`, so no empty card shows. The closed `How this is earned` is `HowEarned kind="knowledge_check"`.

- [x] **Step 1: Write the failing tests.**

```ts
// part, one case per row of R39 (exact texts, button names):
//  not_started, in_progress "12 of 30 answered.", waiting with nextAttemptAt "You got 20 of 30. You can try again after {formatManilaDateTime}.",
//  waiting with null ("Try again"), passed "You passed with 26 of 30.", created (only "See your answers")
//  offered false: with lastAttempt only "See your answers"; without, empty output
//  Start posts and pushes /certificates/attempts/{id}; Create posts the kind and pushes /certificates/{id}
// page: ?profile=data-engineer selects it, default is the primary; chips link to /certificates?profile=
//  engineering-manager (track null): no Coding Lab section, no "has no coding track" text
//  empty + nothing offered -> "No certificate is offered right now."
//  certificates request fails -> its notice and the Knowledge Check part; knowledge request fails -> the reverse
//  no BANNED_WORDS
```

- [x] **Step 2: See them fail.** Run `npx vitest run src/components/certificates "src/app/(app)/certificates"`. Expected: FAIL.
- [x] **Step 3: Implement.** Move code out of the card and `progress/page.tsx`; do not copy it. The card keeps its own texts until Task 12 removes it.
- [x] **Step 4: See them pass.** Run `npx vitest run src/components/certificates "src/app/(app)/certificates" "src/app/(app)/progress"` and `npx tsc --noEmit`. Expected: PASS.

### Task 12: Menu, Progress link and other links

**Covers:** R35, R36, R37, R66

**Files:**
- Modify: `web/src/components/app-shell/nav.ts`, `app-shell.test.tsx`
- Modify: `web/src/app/(app)/progress/page.tsx`, `progress-page.test.tsx`
- Modify: `web/src/components/coding/coding-lab.tsx`, `coding-lab.test.tsx`
- Modify: `web/src/lib/whats-new/updates.ts` (CRLF line ends), `updates.test.ts`
- Delete: `web/src/components/certificates/certificates-card.tsx`, `certificates-card.test.tsx`

- [x] **Step 1: Change the tests first.**

```ts
// app-shell: navItems has length 14; the Track group ends with { href: "/certificates", label: "Certificates" }
// pageTitle("/certificates") == "Certificates"; "/certificates/abc" == "Certificate";
// pageTitle("/certificates/attempts/abc") == "Knowledge Check"; pageShortTitle(same) == "Check"
// progress: a link "Certificates" to /certificates?profile={selected}; no region "Certificates"; no request to /api/v1/certificates
// coding lab: the certificate link is "/certificates?profile=dotnet-backend-engineer"
// updates[0].link == { href: "/certificates", label: "Open Certificates" }
```

Move each assertion of `certificates-card.test.tsx` that Task 11 did not cover into `coding-part` cases in `certificates-page.test.tsx`. Drop the "has no coding track" assertion (R66 removes that text).

- [x] **Step 2: See them fail.** Run `npx vitest run src/components/app-shell src/components/coding src/lib/whats-new "src/app/(app)/progress"`. Expected: FAIL.
- [x] **Step 3: Implement.** Add the menu item with the lucide `Award` icon after `Progress & Insights`. Add the two titles before the `/certificates` entry. On Progress, put the link where the card was. Delete the card.
- [x] **Step 4: See them pass.** Run the command of Step 2, `npx vitest run src/components/certificates "src/app/(app)/certificates"` and `npx tsc --noEmit`. Expected: PASS.

### Task 13: Names in the delete dialog and privacy texts

**Covers:** R46

**Files:**
- Modify: `web/src/components/deletion/delete-all-data.tsx`
- Modify: `web/src/app/privacy/page.tsx`, `docs/SECURITY_PRIVACY.md`
- Test: `web/src/components/deletion/delete-all-data.test.tsx`, `web/src/app/privacy/page.test.tsx`

- [x] **Step 1: Write the failing tests:** the dialog text contains `Knowledge Check attempt`. In `page.test.tsx`, replace the expected certificate sentence (line 85) with the new `/privacy` text of Step 3.
- [x] **Step 2: See them fail.** Run `npx vitest run src/components/deletion "src/app/privacy"`. Expected: FAIL.
- [x] **Step 3: Implement.** In the dialog, write `Coding Lab attempt and certificate, every Knowledge Check attempt,`. On `/privacy`, change the certificate item to `Certificates and Knowledge Check: your attempts with their answers, each certificate of practice and the name that you type on it. The app sends nothing of them to Google Gemini.` In `SECURITY_PRIVACY.md`, add the table, its fields, its delete and export behaviour beside the certificates entry (line 106) and the delete-all entry.
- [x] **Step 4: See it pass.** Run `npx vitest run src/components/deletion "src/app/privacy"`. Expected: PASS.

### Task 14: End-to-end and accessibility

**Covers:** R49, R43, R24, R37

**Files:**
- Create: `web/e2e/knowledge-check.spec.ts`
- Modify: `web/e2e/certificate.spec.ts`, `web/e2e/accessibility-responsive.spec.ts`, `web/package.json`, `web/package-lock.json`

- [x] **Step 1: Add axe and write the tests.** Run `npm install --save-dev @axe-core/playwright`.

`knowledge-check.spec.ts`, with the `beforeEach` reset and the AI request watch of `certificate.spec.ts`:

```ts
// read ../content/knowledge-checks/dotnet-backend-engineer.json; map question text -> correct option text
// sign in; click the menu link "Certificates"; open /certificates?profile=dotnet-backend-engineer
// click "Start the Knowledge Check"
// for each of the 30 groups: find the bank question whose text ends the legend, check its correct option (exact name)
// expect "30 of 30 answered"; click "Submit"; expect "You got 30 of 30. You passed."
// click the link "Back to Certificates"; click the button "Create my certificate";
// type "Ada Tester" in the name field; click the button "Create my certificate"
// expect URL /certificates/{uuid}, heading "Certificate of practice", article contains "30 of 30"
// expect aiRequests == []
```

In `certificate.spec.ts`, expect `/certificates?profile=dotnet-backend-engineer`, take the Coding Lab section in place of the region "Certificates", and change the menu and return URLs that point at Progress.

In `accessibility-responsive.spec.ts`, add one test for `/certificates?profile=dotnet-backend-engineer`, an open attempt (started with `apiJson`) and its result (submitted with `apiJson`). On each page, at 1280 px and 320 px, run `assertAccessibleNames`, `assertHeadings`, `assertNoOverflow` and:

```ts
const axe = await new AxeBuilder({ page }).include("#main-content").analyze();
expect(axe.violations, route).toEqual([]);
```

On the open attempt, use the keyboard:

```ts
await page.getByRole("radio").first().focus();
await page.keyboard.press("Space");
await expect(page.getByText("1 of 30 answered")).toBeVisible();
await page.keyboard.press("ArrowDown");
await expect(page.getByRole("radio").nth(1)).toBeChecked();
await page.getByRole("button", { name: "Submit" }).focus();
await expect(page.getByRole("button", { name: "Submit" })).toBeFocused();
```

- [x] **Step 2: Start the API.** Run `pwsh scripts/e2e-up.ps1` from the repo root. Playwright starts the web server.
- [x] **Step 3: Run the tests.** In `web/`, run `npx playwright test knowledge-check certificate accessibility-responsive`. Expected: PASS. If a test fails, fix the code.

### Task 15: Documents

**Covers:** R47, and the Deploy and rollback section of the spec

**Files:**
- Modify: `GLOSSARY.md`, `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, `docs/API_SPEC.md`, `docs/PRODUCT_SPEC.md`, `docs/DESIGN_SYSTEM.md`, `docs/DEPLOYMENT_OPERATIONS.md`, `docs/runbooks/restore-drill.md`, `docs/DECISION_LOG.md`

- [x] **Step 1: Write** each item.

| File | Content |
|---|---|
| `GLOSSARY.md` | Add **Knowledge Check**, **Bank**, **Attempt** from the spec's Terms. Change **Certificate** to cover both kinds. |
| `DATABASE_SCHEMA.md` | Version 2.21, migration `KnowledgeCheckAttempts`, the table, the widened check, what `Down` loses. |
| `database/schema.sql` | The table, its index and foreign key, and the new check, in the file's format. |
| `API_SPEC.md` | The 5 routes of Tasks 5 and 6 with codes and bodies; `knowledge_check` in the certificate routes; the export property. |
| `PRODUCT_SPEC.md` | The Knowledge Check and the Certificates page, both behind the setting. |
| `DESIGN_SYSTEM.md` | Replace the Progress card text (lines 109–110 and 280) with the Certificates page and the attempt page. |
| `DEPLOYMENT_OPERATIONS.md` | Both settings; the 4 points of "Deploy and rollback" of the spec. |
| `restore-drill.md` | Count `knowledge_check_attempts`; apply migrations before the replay script; the manual delete after a rollback. |
| `DECISION_LOG.md` | Row D-176: Knowledge Check certificate and Certificates page, with the `(user)` Decisions. |

- [x] **Step 2: Check.** Run `git diff --stat` and `rg -n "Progress.*Certificates|#certificates" docs/DESIGN_SYSTEM.md docs/PRODUCT_SPEC.md`. Expected: 9 files changed; no line still puts the card on Progress.

### Task 16: Banks for `engineering-manager` and `ai-engineer`

**Covers:** R4, R5, R6, R8, R50, R68

**Files:**
- Create: `content/knowledge-checks/engineering-manager.json`, `ai-engineer.json`

- [x] **Step 1: Draft** `engineering-manager.json` by the drafting rules of Task 1. Then read its review file once and fix each question that has no single defensible answer.
- [x] **Step 2: Draft** `ai-engineer.json` in the same way.
- [x] **Step 3: Check.** Run `dotnet test --project tests/InterviewCoach.UnitTests --filter-class "*KnowledgeBankTests"` and `node scripts/knowledge-check-review.mjs`. Expected: PASS.

### Task 17: Banks for `cloud-solutions-architect` and `data-engineer`

**Covers:** R4, R5, R6, R8, R50, R68

**Files:**
- Create: `content/knowledge-checks/cloud-solutions-architect.json`, `data-engineer.json`

- [x] **Step 1: Draft** `cloud-solutions-architect.json` by the drafting rules of Task 1, then review it as in Task 16.
- [x] **Step 2: Draft** `data-engineer.json` in the same way.
- [x] **Step 3: Check.** Run the commands of Task 16, Step 3. Expected: PASS.

### Task 18: Banks for `data-scientist` and `forward-deployed-ai-engineer`

**Covers:** R4, R5, R6, R8, R50, R68

**Files:**
- Create: `content/knowledge-checks/data-scientist.json`, `forward-deployed-ai-engineer.json`

- [x] **Step 1: Draft** `data-scientist.json` by the drafting rules of Task 1, then review it as in Task 16.
- [x] **Step 2: Draft** `forward-deployed-ai-engineer.json` in the same way.
- [x] **Step 3: Check.** Run the commands of Task 16, Step 3. Expected: PASS.

### Task 19: Banks for `full-stack-product-engineer` and `ml-platform-engineer`

**Covers:** R4, R5, R6, R8, R50, R68

**Files:**
- Create: `content/knowledge-checks/full-stack-product-engineer.json`, `ml-platform-engineer.json`

- [ ] **Step 1: Draft** `full-stack-product-engineer.json` by the drafting rules of Task 1, then review it as in Task 16.
- [ ] **Step 2: Draft** `ml-platform-engineer.json` in the same way.
- [ ] **Step 3: Check.** Run the commands of Task 16, Step 3. Expected: PASS.

### Task 20: Banks for `platform-sre-engineer` and `security-engineer`

**Covers:** R4, R5, R6, R8, R50, R68

**Files:**
- Create: `content/knowledge-checks/platform-sre-engineer.json`, `security-engineer.json`
- Test: `tests/InterviewCoach.UnitTests/KnowledgeChecks/KnowledgeBankTests.cs`

- [ ] **Step 1: Write the failing test** `Every_career_profile_has_a_bank`: the file names in `content/knowledge-checks` equal the folder names in `content/career-profiles`, and there are 11.
- [ ] **Step 2: See it fail.** Run `dotnet test --project tests/InterviewCoach.UnitTests --filter-class "*KnowledgeBankTests"`. Expected: FAIL, 2 banks missing.
- [ ] **Step 3: Draft** `platform-sre-engineer.json` by the drafting rules of Task 1, then review it as in Task 16.
- [ ] **Step 4: Draft** `security-engineer.json` in the same way.
- [ ] **Step 5: See it pass.** Run the commands of Task 16, Step 3. Expected: PASS.
