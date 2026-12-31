# Guided Project Implementation Plan

**Status:** approved

**Spec:** docs/superpowers/specs/2026-12-31-guided-project-design.md

> To execute or resume this plan, invoke /planning.

**Goal:** A learner reads eight steps of one project, ticks what is done and practises ten interview questions, with no AI key.

**Architecture:** One reviewed JSON file is embedded in the API and read by `ProjectCatalog`. One table holds one row for each tick and each note. The web app shows one new page, one card and one line.

## Global Constraints

- Profile key `dotnet-backend-engineer`, project key `dotnet-loan-desk`, `reviewStatus` `draft` (R6).
- `Features:GuidedProject` and `Features:DraftProjects`: `false` in `appsettings.json`, `true` in development and the e2e scripts. Read them on each request (R34).
- No AI call. No mastery, readiness, Learning Activity, Signal Points or certificate effect (R18).
- Never log an answer (R18). The repository is public: add no personal data.
- No page, card or line says that the app checked the code. Do not use "verified", "completed course" or the words of handoff F9.5 (R30).
- UI strings are the exact strings of handoff F11.7 and the spec, plus those in Choices.
- R30 word list, for tests: `/\b(verified|completed course|certified|certification|qualified|accredited|expert|passed the interview|ready to be hired|job-ready|hired|guaranteed|official|score)\b/i`.
- Read `web/node_modules/next/dist/docs/` before you write Next.js code (`web/AGENTS.md`).

## Choices

- The API returns the content record as `project`, with `doneIds` and `answers`. One request gives the page all its data.
- A write returns the saved item: `{ itemId, done }` or `{ itemId, answer }`.
- An answer that holds a NUL character gives 400, because PostgreSQL refuses it.
- The checks of one write run in this order: project offered (404), item id (400), body (400).
- The Coding Lab line sits directly under the "Coding Lab controls" group.
- Backtick text in the content renders with the existing `renderInlineCode`.
- Strings that the spec does not give: "Couldn't save your tick. Try again.", "Couldn't save your notes. Try again.", "Notes saved.", "Saving…", "Needs step {n}: {title}", "Copied.", "Couldn't copy. Select the line and copy it."

## Review Focus

- Two tabs write the same item at once: both requests succeed (Task 3).
- User B calls a write for an item that user A saved: the row of A does not change (Task 3).
- A learner unticks an `s5` check while a note is unsaved: the text stays on the page (Task 5).
- A save fails: the tick goes back, or the note text stays, and the page says why (Tasks 4 and 5).
- "Delete all my data" runs while the settings are off: no row stays (Task 2).

---

### Task 1: Content, catalog, settings and content scripts

**Covers:** R1, R2, R3, R4, R5, R6, R7, R8, R30, R34

**Files:**
- Create: `content/projects/dotnet-backend-engineer.json` (the file exists, untracked)
- Create: `src/InterviewCoach.Application/Projects/ProjectContracts.cs`
- Create: `src/InterviewCoach.Infrastructure/Projects/ProjectCatalog.cs`
- Modify: `src/InterviewCoach.Infrastructure/InterviewCoach.Infrastructure.csproj` (embed `..\..\content\projects\*.json`, `LogicalName` prefix `InterviewCoach.Infrastructure.Projects.ProjectSeeds.`)
- Modify: `src/InterviewCoach.Api/appsettings.json`, `src/InterviewCoach.Api/appsettings.Development.json`, `scripts/e2e-up.sh`, `scripts/e2e-up.ps1`
- Modify: `web/scripts/validate-content.mjs`, `web/scripts/check-citations.mjs`
- Test: `tests/InterviewCoach.UnitTests/Projects/ProjectCatalogTests.cs`

**Interfaces:**
- Produces, namespace `InterviewCoach.Application.Projects`:

```csharp
public sealed record ProjectCheck(string Id, string Text);
public sealed record ProjectLink(string Title, string Url);
public sealed record ProjectReading(string CompetencyKey, string QuestionId);
public sealed record ProjectStep(string Id, string Title, string Build, string? Safety,
    IReadOnlyList<ProjectCheck> Checks, string Hint, IReadOnlyList<ProjectLink>? Links,
    IReadOnlyList<ProjectReading> ReadFirst, ProjectReading? ReadAfter);
public sealed record ProjectQuestion(string Id, string? StepId, string Text, IReadOnlyList<string> Points);
public sealed record ProjectContent(string ProfileKey, string ProjectKey, int Version, string ReviewStatus,
    string Title, string CvLine, string Story, IReadOnlyList<string> Rules, string Tools, string AiNote,
    IReadOnlyList<ProjectStep> Steps, string QuestionsOpenAfter, IReadOnlyList<ProjectQuestion> Questions);
```

- Produces, `InterviewCoach.Infrastructure.Projects.ProjectCatalog`: `IReadOnlyList<ProjectContent> All`, `ProjectContent? ForProfile(string profileKey)`, `ProjectContent? Find(string projectKey)`.

- [x] **Step 1: Write the failing tests** in `ProjectCatalogTests`.

```csharp
var project = ProjectCatalog.ForProfile("dotnet-backend-engineer")!;
Assert.Equal("dotnet-loan-desk", project.ProjectKey);
Assert.Equal("draft", project.ReviewStatus);
Assert.Equal(5, project.Rules.Count);
Assert.Equal(["s1","s2","s3","s4","s5","s6","s7","s8"], project.Steps.Select(s => s.Id));
Assert.Equal([3, 3, 5, 3, 3, 4, 3, 5], project.Steps.Select(s => s.Checks.Count));
Assert.All(project.Steps, s => Assert.All(s.Checks, c => Assert.StartsWith(s.Id + "-", c.Id)));
Assert.Equal(10, project.Questions.Count);
Assert.All(project.Questions, q => Assert.Equal(3, q.Points.Count));
Assert.Equal([null,"s2","s3","s3","s4","s5","s6","s7","s8","s8"], project.Questions.Select(q => q.StepId));
Assert.Equal("s5", project.QuestionsOpenAfter);
// ids are unique over checks and questions, and at most 40 characters
// every ReadFirst: the question id exists in PrepBank content with level "junior" and the same competencyKey
// s5.ReadAfter: CompetencyKey "dotnet.relational-modeling", level "mid"
Assert.Contains(project.Steps[4].Links!, l => l.Url == "https://learn.microsoft.com/en-us/ef/core/modeling/indexes");
Assert.DoesNotContain("HasFilter", project.Steps[4].Hint);
Assert.Contains("no key in the repository", project.Steps[5].Hint);
Assert.Contains("a page of overdue loans", project.Steps[7].Build);
```

Read the Prep Bank with `PrepBankCatalog.Get(profileKey)` (see `tests/InterviewCoach.UnitTests/PrepBank`).

- [x] **Step 2: See them fail.** Run `dotnet test tests/InterviewCoach.UnitTests --filter FullyQualifiedName~ProjectCatalogTests`. Expected: build FAIL, `ProjectCatalog` does not exist.
- [x] **Step 3: Implement** the contracts, the catalog (copy `DesignProblemCatalog`), the embed line and the settings. In the content, add to the `s6` hint that for this reason step 7 can be green with no key in the repository. In the `s8` text, write "a page of overdue loans".
- [x] **Step 4: See them pass.** Run the same command. Expected: PASS.
- [x] **Step 5: Extend the scripts.** Add `validateProjects()` to `validate-content.mjs`, in the pattern of `validateDesignProblems()`: banned words, the R30 word list, at most 25 words in a sentence, unique ids, 2 to 5 checks, one hint, 3 points, `https` links, known competency keys and Prep Bank ids. Do not call `checkReadability`. Run it for no argument and for the argument `projects`. Add the `links` of each step to `check-citations.mjs`.
- [x] **Step 6: Run** `node web/scripts/validate-content.mjs projects`. Expected: `projects: 1 projects, 0 errors`. Break one check text with a banned word, see 1 error, restore it.

### Task 2: Table, export and deletion

**Covers:** R9, R17
**Risk:** high — schema migration and persisted data that deletion must remove

**Files:**
- Create: `src/InterviewCoach.Domain/Projects/ProjectProgressItem.cs`
- Create: `src/InterviewCoach.Infrastructure/Persistence/Configurations/ProjectProgressItemConfiguration.cs`
- Create: migration with `dotnet ef migrations add GuidedProject -p src/InterviewCoach.Infrastructure -s src/InterviewCoach.Api -o Persistence/Migrations`
- Modify: `AppDbContext.cs` (DbSet `ProjectProgressItems`), `Users/AccountExportService.cs`, `Deletion/DeletionService.cs`, `src/InterviewCoach.Api/Endpoints/TestResetEndpoints.cs`, `scripts/replay-tombstones.mjs`
- Modify: `docs/DATABASE_SCHEMA.md` (version 2.19), `docs/database/schema.sql`
- Test: `tests/InterviewCoach.IntegrationTests/Persistence/GuidedProjectMigrationTests.cs`, `InitialMigrationTests.cs`, a new `Projects/ProjectDataTests.cs`, `scripts/replay-tombstones.test.mjs`; update the reset and cleanup lists in `Endpoints/TestResetEndpointTests.cs`, `Deletion/DeletionTestBase.cs` and `Interviews/InterviewTestBase.cs` where they list tables

**Interfaces:**
- Produces: `InterviewCoach.Domain.Projects.ProjectProgressItem : IUserOwned` with `Guid UserId, Guid Id, string ProjectKey, string ItemId, string Kind, string? AnswerText, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt`. `Kind` is `"check"` or `"answer"`.
- Table `project_progress_items`: `project_key varchar(80)`, `item_id varchar(40)`, `kind varchar(10)`, `answer_text varchar(2000)` null. Unique index `ux_project_progress_items_user_project_item` on `(user_id, project_key, item_id)`. Check constraints `ck_project_progress_items_kind` (`kind IN ('check','answer')`) and `ck_project_progress_items_answer` (`(kind = 'answer') = (answer_text IS NOT NULL)`).
- Export property `projectProgressItems` with `projectKey, itemId, kind, answerText, createdAt, updatedAt`.

- [x] **Step 1: Write the failing tests.**

```
GuidedProjectMigrationTests (isolated database, copy LeaderboardOptInMigrationTests):
  migrate to the migration before _GuidedProject: table does not exist
  migrate up: table exists; a second row with the same (user_id, project_key, item_id) fails;
  kind 'other' fails; kind 'check' with answer_text fails; kind 'answer' without answer_text fails
  migrate down: table does not exist
ProjectDataTests (seed rows for users A and B through the DbContext):
  export of A holds A's two rows under projectProgressItems and no text of B
  DELETE /api/v1/data as A: A has 0 rows, B keeps its rows
  DELETE /api/v1/account as B: B has 0 rows
  both deletions pass with Features:GuidedProject = false
replay-tombstones.test.mjs: deleteOrder holds
  DELETE FROM project_progress_items WHERE user_id = '<legacy>';
  after prep_bank_progress
InitialMigrationTests: expected tables include project_progress_items
```

- [x] **Step 2: See them fail.** Run `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~GuidedProject|FullyQualifiedName~ProjectData|FullyQualifiedName~InitialMigration"` and `node --test scripts/replay-tombstones.test.mjs`. Expected: FAIL, the type and the table do not exist.
- [x] **Step 3: Implement** the entity, configuration, migration and footprint. Put the reset-SQL `DELETE` after the `prep_bank_progress` line.
- [x] **Step 4: See them pass.** Run the same commands, plus `--filter "FullyQualifiedName~TestReset|FullyQualifiedName~Deletion"`. Expected: PASS.

**Ruling:** the review fixes got no separate recheck — the only product code change is one `using` order and one blank line, and the final review reads them.

### Task 3: API routes and service

**Covers:** R10, R11, R12, R13, R14, R15, R16, R18, R34
**Risk:** high — new external contract, user isolation and concurrent writes

**Files:**
- Modify: `src/InterviewCoach.Application/Projects/ProjectContracts.cs`
- Create: `src/InterviewCoach.Infrastructure/Projects/ProjectProgressService.cs`
- Create: `src/InterviewCoach.Api/Endpoints/ProjectEndpoints.cs`
- Modify: `src/InterviewCoach.Api/Program.cs` (register and map, beside `InterviewDrillProgressService`)
- Modify: `docs/API_SPEC.md`
- Test: `tests/InterviewCoach.IntegrationTests/Projects/ProjectEndpointTests.cs`

**Interfaces:**
- Consumes: `ProjectCatalog`, `ProjectProgressItem`, `DocumentOutcome<T>`, `DocumentResults.ToHttp`, `InterviewDrillDraftRules.TryNormalizeAnswerDraft`.
- Produces:

```csharp
public sealed record ProjectSummary(string ProfileKey, string ProjectKey);
public sealed record ProjectProgressView(ProjectContent Project, IReadOnlyList<string> DoneIds,
    IReadOnlyDictionary<string, string> Answers);
public sealed record ProjectCheckInput(bool? Done);
public sealed record ProjectCheckView(string ItemId, bool Done);
public sealed record ProjectAnswerInput(string? Answer);
public sealed record ProjectAnswerView(string ItemId, string? Answer);
```

```
GET /api/v1/career-profiles/{profileKey}/project            -> ProjectProgressView | 404 PROJECT_NOT_FOUND
GET /api/v1/projects                                        -> ProjectSummary[]
PUT /api/v1/projects/{projectKey}/checks/{itemId}  { done }   -> ProjectCheckView
PUT /api/v1/projects/{projectKey}/answers/{itemId} { answer } -> ProjectAnswerView
```

All routes: `RequireAuthorization()`, `Cache-Control: no-store`. The two `PUT`s: `AntiforgerySetup.Filter`.

- [x] **Step 1: Write the failing tests** (`[Collection("api-progress")]`, settings through `builder.UseSetting`).

```
no session: each of the four routes -> 401
PUT without the antiforgery token -> 400
all four responses: Cache-Control no-store
GuidedProject off: GET project 404 PROJECT_NOT_FOUND, list [], both PUTs 404
GuidedProject on, DraftProjects off, content draft: the same four results
both on: list == [{dotnet-backend-engineer, dotnet-loan-desk}]; GET has 8 steps, doneIds [], answers {}
GET project for "ai-engineer" -> 404
PUT check s3-2 {done:true} twice -> 200 twice, one row; {done:false} twice -> 200 twice, no row
PUT check with {} or {done:null} -> 400, no row
PUT checks/q6 -> 400; PUT answers/s3-2 -> 400; PUT checks/zz -> 400; no row
PUT projects/other/checks/s1-1 -> 404
PUT answer "  My note.  " -> "My note."; "   " -> answer null, no row
PUT answer {} or {answer:null} -> 400 and the saved note stays
PUT answer of 2001 characters -> 400; 2000 -> 200; text with "\u0000" -> 400
user B: GET shows nothing of A; B's PUT done:false and answer "" leave A's rows
a row with item_id "s9-1" in the table: GET does not return it
20 rounds of parallel add and remove of one check: every status 200
20 rounds of parallel remove and remove: every status 200
20 rounds of parallel answer update and answer clear: every status 200
parallel adds of s1-1, s1-2, s1-3: three rows
20 rounds of two parallel adds of the same unticked check: both 200, one row
20 rounds of two parallel first saves of the same answer: both 200, one row
with CapturingLoggerProvider (see PrepBankProgressTests): a unique marker in an answer
  is in no log message, also for the rejected 2001-character answer
after all writes: score_events and skill_assessments have 0 rows of the user
```

- [x] **Step 2: See them fail.** Run `dotnet test tests/InterviewCoach.IntegrationTests --filter FullyQualifiedName~ProjectEndpointTests`. Expected: FAIL with 404 on the new routes.
- [x] **Step 3: Implement.** A save reads the row, then inserts or updates. It retries at most 5 times: on a unique violation (`SqlState 23505`) or `DbUpdateConcurrencyException`, clear the change tracker and read again. A removal uses `ExecuteDeleteAsync`. Do not pass an answer to any logger.
- [x] **Step 4: See them pass.** Run the same command three times. Expected: PASS each time.

### Task 4: Project page, steps and ticks

**Covers:** R19, R20, R21, R22, R29, R30, R33

**Files:**
- Create: `web/src/lib/projects/types.ts`, `web/src/lib/projects/progress.ts`
- Create: `web/src/app/(app)/career-profiles/[profileKey]/project/page.tsx`
- Create: `web/src/components/projects/project-guide.tsx`
- Modify: `web/src/lib/career-profiles/links.ts`
- Test: `web/src/lib/projects/progress.test.ts`, `web/src/components/projects/project-guide.test.tsx`, `web/src/app/(app)/career-profiles/[profileKey]/project/project-page.test.tsx`

**Interfaces:**
- Consumes: the JSON of Task 3 (camel case), `apiFetch`, `serverApiJson`, `serverApiJsonOrNull`, `prepBankQuestionHref`, `renderInlineCode`, `userMessage`.
- Produces:

```ts
// types.ts: Project, ProjectStep, ProjectQuestion, ProjectReading mirror Task 1 in camel case
export type ProjectProgress = { project: Project; doneIds: string[]; answers: Record<string, string> };
export type ProjectSummary = { profileKey: string; projectKey: string };
// progress.ts
export function stepDoneCount(step: ProjectStep, done: ReadonlySet<string>): number;
export function projectStatus(project: Project, done: ReadonlySet<string>):
  { doneSteps: number; next: ProjectStep | null; started: boolean };
export function questionsOpen(project: Project, done: ReadonlySet<string>): boolean;
// links.ts
export function projectHref(profileKey: string): string; // /career-profiles/{key}/project
// project-guide.tsx
export function ProjectGuide(props: { profileKey: string; progress: ProjectProgress;
  competencyNames: Record<string, string> | null }): JSX.Element;
```

- [x] **Step 1: Write the failing tests.**

```
progress: no ticks -> {0, s1, false}; one tick -> started true, doneSteps 0;
  all s1 -> {1, s2}; all -> {8, null}; removing one s1 tick -> next s1; questionsOpen only with all s5
page: 404 PROJECT_NOT_FOUND calls notFound; UnauthorizedError redirects; failed competencies still renders
guide: title, the two F11.7 lines, story, 5 rules, tools, aiNote, 8 summaries
  "Step 1 · An empty API that runs · 0 of 3"; all ticked -> "Step 1 · An empty API that runs · Done"
  only the first step that is not done has `open` at the start
  s1 shows its safety text; a checkbox is named by its check text
  tick: PUT /api/v1/projects/dotnet-loan-desk/checks/s1-1 with {"done":true}; status "Saved"
  while it runs: aria-disabled="true", a second click sends no request, focus stays
  failure: the box goes back and an alert says "Couldn't save your tick. Try again."
  hint closed under "I am stuck, show me a hint"; link "Read first: {name}" to prepBankQuestionHref
  competencyNames null: "Read first, question 1", "Read first, question 2"
  after the last s5 tick: the extra mid-level link appears
  a link with another origin has target _blank and the text "(opens in a new tab)"
  with the real content file (read with fs) and all steps done, the page text does not match the R30 word list
```

- [x] **Step 2: See them fail.** Run `npx vitest run src/lib/projects src/components/projects "src/app/(app)/career-profiles/[profileKey]/project"` in `web/`. Expected: FAIL, modules not found.
- [x] **Step 3: Implement.** Use one `h2` in each `summary`. Set `open` once from the first tick state, so that a later tick does not close the step that the learner reads. Use `break-words` and `min-w-0` for long text.
- [x] **Step 4: See them pass.** Run the same command, then `npx tsc --noEmit`. Expected: PASS.

### Task 5: Questions, notes, end block and checklist summary

**Covers:** R23, R24, R25, R26, R27, R28, R38

**Files:**
- Create: `web/src/components/projects/project-questions.tsx`
- Modify: `web/src/components/projects/project-guide.tsx`
- Modify: `web/src/components/drills/key-points-checklist.tsx`
- Test: `web/src/components/projects/project-questions.test.tsx`, `web/src/components/drills/key-points-checklist.test.tsx`

**Interfaces:**
- Consumes: `KeyPointsChecklist`, `toggleChecklist`, `useUnsavedChanges`, `apiFetch`, the types of Task 4.
- Produces: `KeyPointsChecklist` prop `summary?: ReactNode` (when not `undefined`, it replaces the status content). `ProjectQuestions(props: { project: Project; open: boolean; initialAnswers: Record<string, string> })`.

- [ ] **Step 1: Write the failing tests.**

```
checklist: summary="" shows an empty status before and after a tick; summary="x" shows "x"; no summary -> old text
locked: shows "These open when step 5 is done. You need something to talk about first."
  only questions with a saved answer show, with the answer read-only; no save button
open: "Explain your project. Ten questions that an interviewer can ask."; 10 questions; help text
  q7 to q10 name their step, for example "Needs step 6: Who may lend"
  "Save notes" sends PUT .../answers/q1 {"answer":"text"}; maxLength 2000; status "Notes saved."
  text with a space at the end is not dirty after the save
  failure: the text stays and an alert says "Couldn't save your notes. Try again."
  "Show what a strong answer covers": 3 checkboxes, "Tick each point your answer covered."
  status empty before a tick; "You covered 1 of 3."; all three:
  "You covered all three. Now say it again without your notes."; no request for a point tick
  unsaved text, then open=false: the question stays editable with the text
  emptied box of a saved answer, then open=false: still editable
  unsaved change -> hasUnsavedChanges() true; after save false
end block (all 8 steps done): "You built it, and you can explain it. Put the link on your CV."
  "Copy a line for your CV" writes project.cvLine and says "Copied."; clipboard failure shows the line and says
  "Couldn't copy. Select the line and copy it."
```

- [ ] **Step 2: See them fail.** Run `npx vitest run src/components/projects src/components/drills/key-points-checklist.test.tsx` in `web/`. Expected: FAIL.
- [ ] **Step 3: Implement.** A question is dirty when its trimmed box text differs from its saved answer, as in `drill-deck.tsx`. An open section, or a dirty question, shows an editable box.
- [ ] **Step 4: See them pass.** Run the same command, `npx vitest run src/components/drills`, then `npx tsc --noEmit`. Expected: PASS.

### Task 6: Card and Coding Lab line

**Covers:** R31, R32, R33, R37

**Files:**
- Create: `web/src/components/projects/project-card.tsx`
- Modify: `web/src/app/(app)/career-profiles/page.tsx`, `web/src/components/career-profiles/career-profile-explorer.tsx`
- Modify: `web/src/app/(app)/coding/page.tsx`, `web/src/components/coding/coding-lab.tsx`
- Test: `web/src/app/(app)/career-profiles/career-profiles-page.test.tsx`, `web/src/app/(app)/coding/coding-page.test.tsx`

**Interfaces:**
- Consumes: `ProjectProgress`, `ProjectSummary`, `projectStatus`, `projectHref`.
- Produces: `CareerProfileExplorer` prop `project?: ProjectProgress | null`; `CodingLab` prop `projectProfileKeys?: string[]`.

- [ ] **Step 1: Write the failing tests.**

```
career profiles, level junior and mid: heading "Build a project you can show"
  no ticks: "Eight steps in your own GitHub. No AI key needed.", link "See the project"
  one tick: "0 of 8 steps done. Next: An empty API that runs.", link "Continue"
  all: "You built it. Can you explain it?", link "Practise the questions"
  the link goes to /career-profiles/dotnet-backend-engineer/project and is not a solid button
  level senior: no card; project request fails: page renders, no card
  the text of the card in its three states does not match the R30 word list
  one solid button: the count of elements with class bg-primary is the same with and without the card
coding: with the profile in the list: link "Ready for something bigger? Build a real project."
  choose a profile with no project: line gone; request fails: page renders, no line
```

- [ ] **Step 2: See them fail.** Run `npx vitest run "src/app/(app)/career-profiles/career-profiles-page.test.tsx" "src/app/(app)/coding/coding-page.test.tsx"` in `web/`. Expected: FAIL.
- [ ] **Step 3: Implement.** Put the card after the practice list block, in the left column. Fetch the project in the existing `Promise.all` with `.catch(() => null)`, only for `junior` and `mid`. In the coding page, fetch `/api/v1/projects` with a catch that gives `[]`, and ignore a value that is not an array.
- [ ] **Step 4: See them pass.** Run the same command, `npx vitest run src/components/coding src/components/career-profiles`, then `npx tsc --noEmit`. Expected: PASS.

### Task 7: End-to-end flow and accessibility

**Covers:** R29, R37

**Files:**
- Create: `web/e2e/guided-project.spec.ts`
- Modify: `web/e2e/accessibility-responsive.spec.ts`

**Interfaces:**
- Consumes: `resetAppState`, `enterOnboarding`, then `completeOnboardingViaApi(page, { displayName, currentRole, defaultTargetLevel: "junior" })`, the routes of Task 3. Do not use `signIn`, because it sets the level to senior.

- [ ] **Step 1: Write the flow.**

```
junior learner opens Career Profiles, sees the card, follows "See the project"
ticks s1-1, sees "Saved", reloads, the box is checked
the questions are locked; seed s5-1, s5-2, s5-3 through the API, reload
writes an answer for q1, "Save notes", reloads, the text is there
the network log holds no /api/v1/interviews, /api/v1/answer-coach or /api/v1/explainer request
Career Profiles: the card says "1 of 8 steps done. Next: An empty API that runs."
accessibility spec: add /career-profiles/dotnet-backend-engineer/project at all its widths, 320 px included
```

- [ ] **Step 2: Run** `bash scripts/e2e-up.sh`, then `npx playwright test guided-project accessibility-responsive` in `web/`. Expected: PASS. If it fails, correct the code, not the assertion.

### Task 8: Documents and privacy page

**Covers:** R35, R37

**Files:**
- Modify: `web/src/app/privacy/page.tsx` and `page.test.tsx`; `docs/SECURITY_PRIVACY.md`, `GLOSSARY.md`, `docs/PRODUCT_SPEC.md`, `docs/DESIGN_SYSTEM.md`, `docs/CONTENT_VALIDATION.md`, `docs/DECISION_LOG.md` (D-172)

- [ ] **Step 1: Write the failing test:** `/privacy` text contains "project ticks and notes". Run `npx vitest run src/app/privacy` in `web/`. Expected: FAIL.
- [ ] **Step 2: Add** the words to the Practice list item, set the "Updated" date to December 31, 2026, and write the document entries. Glossary term: **Guided project**, _Avoid_: capstone, course, portfolio check.
- [ ] **Step 3: Run** the same command. Expected: PASS.

### Task 9: Fix the brief from the test build

**Covers:** R36

**Files:**
- Modify: `content/projects/dotnet-backend-engineer.json`

- [ ] **Step 1: Run the test build.** Write the content as one Markdown brief in the session scratchpad. Start one agent in an empty folder outside the repository, with the brief as its only input. It must not publish anything or make a public repository. It reports each guess, each hint that it needed and its hours. Its final message is the report. (This agent started during planning.)
- [ ] **Step 2: Fix** each guess, unclear place or false sentence in the content. List each one that you do not fix for the pull request, with the reason. The pull request also lists as not tried: `s7-1`, `s7-2`, `s8-1` and the public repository of `s1`.
- [ ] **Step 3: Run** `node web/scripts/validate-content.mjs projects`, `node web/scripts/check-citations.mjs` and `dotnet test tests/InterviewCoach.UnitTests --filter FullyQualifiedName~ProjectCatalogTests`. Expected: 0 errors and PASS. Known: 8 Prep Bank and drill links fail on `main` too.
