# Interview Date and Plan Implementation Plan

**Status:** reviewed

**Spec:** docs/superpowers/specs/2026-12-26-interview-date-plan-design.md

> To execute or resume this plan, invoke /planning.

**Goal:** A learner saves a real interview date and sees a plan from today to that date, built from evidence the app already has.

**Architecture:** A new `job_interviews` table with five routes under `/api/v1/job-interviews`. The plan is computed on read by the pure `InterviewDatePlanRules`, fed by the existing mastery, Prep Brief match and activity readers. The web adds a card, a plan page and a dashboard line.

## Global Constraints

- "Today", "week" and "date" mean Asia/Manila (UTC+8). A week runs Monday to Sunday (`ProgressActivityRules.ManilaWeek`).
- Weekly count: 2 competencies for 1 to 3 hours each week, 3 for 4 to 8, 4 for 9 or more.
- R58: no AI call. R67: no log holds the label or the interview date. R59: label and round type come only from the learner's input.
- R45: no "missed" and no streak.
- `TreatWarningsAsErrors` is on. Add no package.
- Copy, exact: "This plan is a suggestion. It is not a hiring prediction." · "Nothing new today. Good luck." · "1 week is not shown." / "{n} weeks are not shown." · "Select this Career Profile to practise it." · "This Career Profile is no longer available." · "The interview date has passed." · "This interview date was not found." · "How did it go?" · "Study this gap" · "Add an interview date" · "Try again".
- Code error: `JOB_INTERVIEW_LIMIT_REACHED` (409). Limit 30 rows for each user.
- Commit subjects name the task and the `R`s: `task <N>: <summary> (<Rs>)`.

## Choices

- `PUT` takes all editable fields. An omitted `hoursPerWeek` or `status` keeps the stored value. Reason: the spec gives a default only for create.
- `POST` answers 201 with the item; `DELETE` answers 204.
- Practice durations in minutes: short plan 15, weekly 30, full 45; round types `behavioral` and `final` use 30 for the short plan too. Reason: R42 with handoff 7.6 (15 minutes short, one a week otherwise).
- The list index is `(user_id, interview_date)`. The app validates `status` and `round_type`; the table has no check constraint. Reason: other tables with such columns are validated in the app.
- A closed or passed row has state `closed` or `passed` even when its profile is inactive. The web shows the R66 sentence whenever `profileActive` is false, and then not the R65 sentence. Reason: R46, R47 and R66 all hold.
- Past week counts run one count query set for each week, at most 8. Reason: reuse of the activity rules; a `shortcut:` comment says to group by week if the read gets slow.

## Review Focus

1. A learner sends another user's job id or row id → 404, and no row is written (Task 3).
2. Two creates at once at 30 rows → one row, one 409 (Task 3).
3. A competency reaches mastery 60 → it leaves the current week and the next one takes its place (Task 2).
4. A plan link opens `/interviews/new` while a saved draft exists → the link values win and the draft survives (Task 5).
5. "Delete data" → rows without a job are removed too (Task 1).

---

### Task 1: Table and data lifecycle

**Covers:** R1, R2, R3, R5, R6, R7
**Risk:** high — schema migration and user data deletion.

**Files:**
- Create: `src/InterviewCoach.Domain/JobInterviews/JobInterview.cs`
- Create: `src/InterviewCoach.Infrastructure/Persistence/Configurations/JobInterviewConfiguration.cs`
- Create: migration `AddJobInterviews` in `src/InterviewCoach.Infrastructure/Persistence/Migrations/`
- Modify: `src/InterviewCoach.Infrastructure/Persistence/AppDbContext.cs` (`DbSet`, `ParentRelations`)
- Modify: `src/InterviewCoach.Infrastructure/Users/AccountExportService.cs`
- Modify: `src/InterviewCoach.Infrastructure/Deletion/DeletionService.cs` (the "delete all data" block near line 210)
- Modify: `src/InterviewCoach.Api/Endpoints/TestResetEndpoints.cs` (truncate list)
- Modify: `scripts/replay-tombstones.mjs`, `scripts/replay-tombstones.test.mjs`
- Modify: `tests/InterviewCoach.IntegrationTests/Deletion/DeletionTestBase.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Persistence/InitialMigrationTests.cs` (add `job_interviews` to the exact table list, in alphabetical order)
- Modify: `docs/database/schema.sql`, `docs/DATABASE_SCHEMA.md`
- Test: `tests/InterviewCoach.IntegrationTests/JobInterviews/JobInterviewDataTests.cs`, `tests/InterviewCoach.IntegrationTests/Persistence/JobInterviewMigrationTests.cs`

**Interfaces:**
- Produces:

```csharp
public sealed class JobInterview : IUserOwned
{
    Guid UserId; Guid Id; Guid? JobDescriptionId; string CareerProfileKey; string TargetLevel; string Label;
    string RoundType; DateOnly InterviewDate; int HoursPerWeek; string Status; DateTimeOffset CreatedAt; DateTimeOffset UpdatedAt;
}
public static class JobInterviewStatuses { Planned = "planned"; Done = "done"; Cancelled = "cancelled"; }
public static class JobInterviewRoundTypes { Screening, Technical, Design, Behavioral, Final, Other; IReadOnlyList<string> All }
// AppDbContext
public DbSet<JobInterview> JobInterviews { get; }
```

- Table `job_interviews` with the columns of R2. The `users` cascade and query filter come from `IUserOwned`. Add the `job_descriptions` cascade in the configuration and `(typeof(JobInterview), nameof(JobInterview.JobDescriptionId), "job_descriptions")` to `ParentRelations`.

- [ ] **Step 1: Write the failing tests.** Follow `CodingAttemptRatingMigrationTests` for the migration test and `InterviewDrillDraftTests` plus the deletion and export tests for data.

```csharp
// Migration: up creates job_interviews; migrating to the previous migration drops it (to_regclass is null); up again works.
// Deleting a job description deletes its rows; a row with no job stays.
// Export holds "jobInterviews" with the learner's rows only.
// "Delete all data" removes rows with and without a job; account deletion removes them; test reset empties the table.
// Saving a row that points at another user's job description throws InvalidOperationException.
```

In `replay-tombstones.test.mjs` add `DELETE FROM job_interviews WHERE user_id = '${legacy}';` before the `job_descriptions` line of `deleteOrder`.

- [ ] **Step 2: See it fail.** Run `node --test scripts/replay-tombstones.test.mjs` and `dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*JobInterview*" -v:q`. Expected: FAIL (missing statement; `JobInterview` does not exist).
- [ ] **Step 3: Implement** the entity, configuration and lifecycle edits. Create the migration with `dotnet ef migrations add AddJobInterviews --project src/InterviewCoach.Infrastructure --startup-project src/InterviewCoach.Api`.
- [ ] **Step 4: See it pass.** Run the two commands of Step 2, then `dotnet test --project tests/InterviewCoach.IntegrationTests --filter-namespace "*Deletion" -v:q` and `--filter-class "*InitialMigrationTests"`. Expected: PASS.

### Task 2: Plan rules

**Covers:** R22, R23, R25, R26, R28, R29, R30, R31, R32, R33, R34, R35, R37, R38, R39, R40, R41, R42, R46, R47, R62, R63, R65, R66, R68, R69

**Files:**
- Create: `src/InterviewCoach.Application/Progress/InterviewDatePlanRules.cs`
- Test: `tests/InterviewCoach.UnitTests/Progress/InterviewDatePlanRulesTests.cs`

**Interfaces:**
- Produces:

```csharp
public sealed record PlanCompetencyInput(
    string Key, string DisplayName, decimal CoverageWeight, int SortOrder, int? MasteryScore, bool ReviewDue);
public sealed record InterviewPlanInput(
    DateOnly Today, DateOnly InterviewDate, string Status, string RoundType, int HoursPerWeek,
    bool ProfileActive, bool ProfileSelected, bool HasActiveJob,
    IReadOnlyList<PlanCompetencyInput> Competencies,
    IReadOnlyList<string> RealQuestionKeys,       // group 1; empty until G9
    IReadOnlyList<string> PrepBriefMatchKeys);    // group 2 in R24 order, before R62
public sealed record PlanCompetency(string Key, string DisplayName, int? MasteryScore);
public sealed record PlanPractice(int DurationMinutes, string Mode);     // InterviewModes
public sealed record PlanWeek(
    DateOnly WeekStart, bool Review, IReadOnlyList<PlanCompetency> Competencies, IReadOnlyList<PlanPractice> Practice);
public sealed record PlanDay(
    DateOnly Date, string Kind /* study | review | interview */, bool PrepBrief,
    IReadOnlyList<PlanCompetency> Competencies, IReadOnlyList<PlanPractice> Practice);
public sealed record InterviewPlanResult(
    string State /* long | short | closed | passed | profileUnavailable */, int DaysUntil,
    IReadOnlyList<PlanWeek> Weeks, int HiddenWeeks, IReadOnlyList<PlanDay> Days);
public static class InterviewDatePlanRules
{
    public static IReadOnlyList<PlanCompetency> Queue(InterviewPlanInput input);
    public static InterviewPlanResult Build(InterviewPlanInput input);
    public static (DateOnly WeekStart, DateOnly WeekEnd) Week(DateOnly date);   // Monday .. Monday+7
}
```

**Algorithm (the tests do not fix every detail):**
- State, in order: status not `planned` → `closed`; `InterviewDate < Today` → `passed`; profile not active → `profileUnavailable`; 7 or more days → `long`; else `short`. The first three have no weeks and no days.
- Queue, each key once at its first position: group 1; group 2 (drop a key with mastery ≥ 60 that is not due; drop keys not in `Competencies`); mastery < 60; no mastery; review due. Groups 3 to 5 order by coverage weight descending, then `SortOrder`. All groups empty → all competencies by mastery ascending, then weight descending, then `SortOrder`.
- Long: weeks from `Week(Today)` to `Week(InterviewDate - 1)`. `n` = weekly count, `m = min(n, queue length)`. Week `i` (not the last) lists `queue[(i*n + j) mod length]` for `j < m`, and one practice of 30 minutes, `learning`. The last week lists the first `m`, `Review` true, one practice of 45 minutes, `interview`. More than 26 weeks: keep indexes 0..24 and the last; `HiddenWeeks` = count − 26.
- Short: one day for each date from `Today` to `InterviewDate`. The interview day: `interview` kind, `PrepBrief` = `HasActiveJob`, the queue's competencies with mastery < 60 (at most 3, lowest first, then weight, then order), no practice. Days before it: study days are all of them except the last one; with exactly 1 day before, that day is the study day. Position `p` of the first 3 queue competencies goes to study day `p mod k`. A day before the interview with none lists the first 3 as `review`; the others are `study`. With 2 or more days before, the last one adds a 15-minute `learning` practice. Today adds, when days until is 3 to 6, the 45-minute `interview` practice. Today's `PrepBrief` = `HasActiveJob`.
- `behavioral` and `final`: the 15-minute practice becomes 30. 45 stays.
- `ProfileSelected` false: every `Practice` list is empty.

- [ ] **Step 1: Write the failing tests** (helper `Input(today, date, competencies…)`; `today` = 2026-12-28, a Monday).

```csharp
// queue order across the five groups; a key in two groups appears once at the first
// group 2 drops mastery 75 not due, keeps mastery 75 due and mastery 40
// all groups empty -> all competencies, mastery ascending
// 7 days away (2027-01-04): one plan week, Review true, one 45-minute interview practice
// 21 days, 5 hours, 4 queue items: week 0 = [q0,q1,q2], week 1 = [q3,q0,q1], last = [q0,q1,q2]
// queue of 2 with 9 hours: each week lists 2, no repeat
// 30 weeks -> 26 listed, HiddenWeeks 4, last listed is the week of date-1
// hours 3 -> 2, 4 -> 3, 8 -> 3, 9 -> 4
// 5 days away: days = 6; q0,q1,q2 on study days 0,1,2; day 4 (day before) is review with a 15-minute practice; today has 45 minutes
// 1 day away: today is the study day with q0..q2; no practice
// 2 days away: one study day holds q0,q1,q2 (p mod 1); the day before is review with 15 minutes
// 0 days: only the interview day; no item -> Competencies empty and PrepBrief false with no job
// round behavioral -> 30 minutes for short and weekly
// ProfileSelected false -> no practice anywhere; ProfileActive false -> profileUnavailable, empty
// done / cancelled -> closed; past date planned -> passed
// R68: raise q0 to 60 -> it is gone from week 0 and from today, q1 takes its place, and weeks/study days hold the queue in order with no gap
```

- [ ] **Step 2: See it fail.** Run `dotnet test --project tests/InterviewCoach.UnitTests --filter-class "*InterviewDatePlanRulesTests" -v:q`. Expected: build error.
- [ ] **Step 3: Implement** `InterviewDatePlanRules`.
- [ ] **Step 4: See it pass.** Same command. Expected: PASS.

### Task 3: Rows API

**Covers:** R4, R8, R9, R10, R11, R12, R13, R14, R15, R16, R17, R18, R19, R20, R21, R67
**Risk:** high — new public API contract, authorization, and a limit under concurrency.

**Files:**
- Create: `src/InterviewCoach.Application/Progress/JobInterviewContracts.cs`
- Create: `src/InterviewCoach.Infrastructure/Progress/JobInterviewService.cs`
- Create: `src/InterviewCoach.Api/Endpoints/JobInterviewEndpoints.cs`
- Modify: `src/InterviewCoach.Api/Program.cs` (register and map, beside `ProgressEndpoints`)
- Modify: `docs/API_SPEC.md`
- Test: `tests/InterviewCoach.IntegrationTests/JobInterviews/JobInterviewApiTests.cs`

**Interfaces:**
- Consumes: Task 1; `DocumentOutcome<T>`, `DocumentResults.ToHttp`, `AntiforgerySetup.Filter`, `CareerProfileSelectionService.ListAsync`.
- Produces:

```csharp
public sealed record JobInterviewInput(
    Guid? JobDescriptionId, string? CareerProfileKey, string? TargetLevel, string? Label, string? RoundType,
    DateOnly? InterviewDate, int? HoursPerWeek, string? Status);
public sealed record JobInterviewView(
    Guid Id, Guid? JobDescriptionId, string? JobTitle, bool JobArchived, string CareerProfileKey,
    string CareerProfileName, string TargetLevel, string Label, string RoundType, DateOnly InterviewDate,
    int HoursPerWeek, string Status, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed class JobInterviewService   // ListAsync, CreateAsync(input), UpdateAsync(id, input), DeleteAsync(id), FindViewAsync(id)
```

- Routes: `GET`, `POST ""`, `PUT "/{id:guid}"`, `DELETE "/{id:guid}"` in the group `/api/v1/job-interviews` with `.RequireAuthorization()`; each write adds `AntiforgerySetup.Filter`.
- Validation errors use the camelCase field names: `careerProfileKey`, `targetLevel`, `label`, `roundType`, `interviewDate`, `hoursPerWeek`, `status`. `label` is stored trimmed. `status` is ignored on create.
- R14, R17: compare with the stored value on update; an unchanged key or date is not checked again.
- R19: create with an unknown job id (or another user's, which the query filter hides) → 404.
- R21: in one transaction, take `SELECT pg_advisory_xact_lock(hashtextextended({"job-interviews:" + userId}, 0))`, count, then insert, as `AnswerCoachService` does.

- [ ] **Step 1: Write the failing tests** through HTTP with `ApiFactory`, one for each rule: 401 without a session; 400 without the antiforgery token; each field error with its name; 404 for another user's job and row on `PUT` and `DELETE`; list order and `jobTitle`/`jobArchived`; `hoursPerWeek` default 5; `jobDescriptionId` unchanged by `PUT`; an old row with a past date and an unselected profile updates its label; date today and today+365 pass, yesterday and +366 fail (use the factory's clock at 23:30 Manila to cover the zone); 31st row → 409 `JOB_INTERVIEW_LIMIT_REACHED`; two parallel creates at 29 rows → one 201 and one 409.
- [ ] **Step 2: See it fail.** Run `dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*JobInterviewApiTests" -v:q`. Expected: FAIL with 404 responses.
- [ ] **Step 3: Implement** the contracts, service and endpoints, and add the routes to `API_SPEC.md`.
- [ ] **Step 4: See it pass.** Same command. Expected: PASS.

### Task 4: Plan route

**Covers:** R8, R19, R24, R27, R28, R36, R44, R46, R47, R58, R64, R68
**Risk:** high — a new public route with user data and authorization, and a refactor of four shared services.

**Files:**
- Create: `src/InterviewCoach.Infrastructure/Progress/JobInterviewPlanService.cs`
- Modify: `src/InterviewCoach.Api/Endpoints/JobInterviewEndpoints.cs`, `Program.cs`
- Modify: `src/InterviewCoach.Infrastructure/Progress/LearningPlanService.cs` (shared review-date lookup)
- Modify: `src/InterviewCoach.Infrastructure/CareerProfiles/CompetencyHubService.cs` (use it)
- Modify: `src/InterviewCoach.Infrastructure/PrepBriefs/PrepBriefService.cs` (shared matcher call)
- Modify: `src/InterviewCoach.Infrastructure/Progress/ProgressActivityService.cs` (shared week counts)
- Modify: `docs/API_SPEC.md`
- Test: `tests/InterviewCoach.IntegrationTests/JobInterviews/JobInterviewPlanTests.cs`

**Interfaces:**
- Consumes: Tasks 2 and 3.
- Produces:

```csharp
public sealed record PastWeek(DateOnly WeekStart, int ActivityTotal, int InterviewsEnded);
public sealed record JobInterviewPlanView(
    JobInterviewView Interview, DateOnly Today, bool ProfileActive, bool ProfileSelected, InterviewPlanResult Plan,
    IReadOnlyList<PastWeek> PastWeeks);
// LearningPlanService
// keyed by competency key, only for competencies of the active learning plan that have a review completion
internal Task<IReadOnlyDictionary<string, DateTimeOffset>> LoadLastReviewedAsync(ProgressProfileContext profile, CancellationToken ct);
// PrepBriefService
internal static IReadOnlyList<PrepBriefStudyLinkView> MatchStudyLinks(PrepBriefContent content, IReadOnlyList<PrepBriefCompetencyOption> options);
// ProgressActivityService
internal Task<(int Total, int Interviews)> CountAsync(DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct);
```

- `GET /api/v1/job-interviews/{id:guid}/plan`. Unknown or foreign row → 404.
- Mastery for every competency of the profile's current version: `LearningPlanService.LoadCompetenciesAsync` + `LoadEvidenceAsync` + `LearningPlanRules.ComputeMastery` with the review date of the active learning plan item, as the hub does (R27). `SortOrder` and `CoverageWeight` come from the same rows.
- Group 2: the newest (`CreatedAt`) Prep Brief with the row's profile among all versions of the row's job; `MatchStudyLinks`; keys of kind `gap` in order, then kind `requirement`.
- `ProgressProfileContext.LoadAsync` returning null → `ProfileActive` false.
- `HasActiveJob` = the job exists and is not archived.
- Past weeks: Manila weeks from the week of `CreatedAt`, before the current week, not after the week of `InterviewDate`; the latest 8, oldest first.

- [ ] **Step 1: Write the failing tests:** mastery and review date equal the Competency Hub response for one scored competency; group 2 comes from the newest brief of the same profile, and a brief of another profile is ignored; a scored competency that reaches 60 leaves week 0; past weeks equal `GET /api/v1/progress/activity` totals for a seeded week (move the factory clock); at most 8; archived job → `jobArchived` true and no `prepBrief` day; an unselected profile → no practice; 404 for another user's row; no AI request is made.
- [ ] **Step 2: See it fail.** Run `dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*JobInterviewPlanTests" -v:q`. Expected: FAIL with 404.
- [ ] **Step 3: Implement.** Extract the three shared methods; do not copy their logic.
- [ ] **Step 4: See it pass.** Run Step 2's command, then `--filter-namespace "*CareerProfiles"`, `"*PrepBriefs"` and `"*Progress"`. Expected: PASS.

### Task 5: Plan page and interview link

**Covers:** R30, R36, R43, R44, R46, R47, R50, R51, R52, R53, R56, R63, R64, R65, R66, R70, R71

**Files:**
- Create: `web/src/lib/job-interviews/types.ts`, `links.ts`
- Create: `web/src/app/(app)/job-interviews/[id]/page.tsx`
- Create: `web/src/components/job-interviews/plan-view.tsx`, `status-prompt.tsx`
- Modify: `web/src/app/(app)/interviews/new/page.tsx`, `web/src/components/interviews/new-interview-form.tsx`
- Modify: `web/src/app/(app)/job-descriptions/[id]/page.tsx`, `web/src/components/prep-briefs/prep-brief-panel.tsx` (and the component between them that passes `primaryCareerProfileKey`)
- Test: `web/src/app/(app)/job-interviews/[id]/page.test.tsx`, `web/src/components/job-interviews/plan-view.test.tsx`, `web/src/lib/job-interviews/links.test.ts`, existing `new-interview-form.test.tsx`

**Interfaces:**
- Consumes: the JSON of Tasks 3 and 4 (camelCase).
- Produces:

```ts
export type JobInterview = { id; jobDescriptionId: string | null; jobTitle: string | null; jobArchived: boolean; careerProfileKey; careerProfileName; targetLevel; label; roundType; interviewDate: string; hoursPerWeek: number; status: "planned" | "done" | "cancelled"; createdAt; updatedAt };
export type JobInterviewPlan = { interview: JobInterview; today: string; profileActive: boolean; profileSelected: boolean; plan: {...}; pastWeeks: {...}[] };
export function planHref(id: string): string;                                  // /job-interviews/{id}
export function planInterviewHref(interview: JobInterview, practice: {durationMinutes; mode}): string;
export function prepBriefHref(interview: JobInterview): string | null;         // /job-descriptions/{jd}?profile={key}#prep-brief; null without an active job
export function daysUntilText(days: number): string;                           // "today", "tomorrow", "in {n} days"
```

- `planInterviewHref`: `/interviews/new?profile=&level=&duration=&mode=&from=plan` plus `jd` only when the job exists and is not archived.
- Page: server component, as `job-descriptions/[id]/page.tsx` for auth and not-ready guards. A 404 renders the R71 text with a `Link` to `/progress`, not `notFound()`. Another error renders an error with "Try again".
- The view shows `plan.weeks` or `plan.days`. When `plan.hiddenWeeks` > 0 it shows "{n} weeks are not shown." ("1 week is not shown." for 1) before the last week (R30). In every state (long, short, closed, passed, profile unavailable) it then lists `pastWeeks`: week start, Learning Activity total and ended interview count (R44, R46, R47).
- The interview day shows "Nothing new today. Good luck." when `prepBrief` is false and it has no competency (R63).
- The page loads `competencies` from `/api/v1/career-profiles/{key}/competencies` (use `.competencies`) and `prepBank` from `/api/v1/interview-prep/{key}`, as `career-profiles/page.tsx` does, each with `.catch(() => null)`. Without them there is no practice link and the page still renders.
- Competency rows: "Study this gap" → `competencyHubHref`; the practice link is the `href` of the row for that competency in `levelPractice(profileKey, targetLevel, competencies, await loadSelfRatedSources(serverApiJson), prepBank)`, when not null. No practice link when `profileSelected` is false (R65). The interview day links to the hub only. Today's entry starts with the Prep Brief link when `prepBrief` is true.
- Passed state: "The interview date has passed.", then "How did it go?" with three actions: mark as done, change the date (date input), mark as cancelled. Each sends `PUT` with `apiFetch` and the row's fields, then `router.refresh()`.
- Form: `/interviews/new` passes `fromPlan = params?.from === "plan"`. With it, the form skips `readDraft`, and both `clearDraft` calls (the not-dirty effect and after create) do not run while no field has changed.
- Job page: pass `searchParams.profile` to the Prep Brief panel as the preselected key, ahead of `primaryCareerProfileKey`.

- [ ] **Step 1: Write the failing tests** (vitest and Testing Library, as the existing component tests do): the link builder outputs, archived job leaves out `jd` and the Prep Brief link; long and short plans render their weeks and days; an unselected profile renders no interview link and no practice link; a passed plan states that the date passed; the four exact sentences for `profileUnavailable`, unselected profile, empty interview day and the suggestion line; `daysUntilText` 0, 1, 5; the hidden weeks sentence for `hiddenWeeks` 1 (singular) and 4; past weeks with their two counts in a long plan and in a done plan; page test: a 404 shows the R71 sentence and a link to `/progress`, another error shows "Try again"; form with `fromPlan` and a saved draft shows the link values and `localStorage` still holds the draft after mount and after a create with no change.
- [ ] **Step 2: See it fail.** Run `npx vitest run src/components/job-interviews src/lib/job-interviews "src/app/(app)/job-interviews" src/components/interviews/new-interview-form.test.tsx` in `web/`. Expected: FAIL.
- [ ] **Step 3: Implement.** Use the existing `Card`, `PageHeader`, `LinkButton` and design tokens. No new visual style.
- [ ] **Step 4: See it pass.** Same command, then `npx tsc --noEmit`. Expected: PASS.

### Task 6: Cards and dashboard line

**Covers:** R48, R49, R53, R54, R55, R56, R57

**Files:**
- Create: `web/src/components/job-interviews/real-interviews-card.tsx`, `job-interview-form.tsx`
- Modify: `web/src/components/documents/job-description-detail.tsx` (or the job page), `web/src/app/(app)/progress/page.tsx`, `web/src/app/(app)/page.tsx`
- Test: `real-interviews-card.test.tsx`, `web/src/app/(app)/dashboard.test.tsx`, `progress-page.test.tsx`

**Interfaces:**
- Consumes: Task 5's types, links, `status-prompt.tsx`.
- Produces: `<RealInterviewsCard jobDescriptionId?: string profiles: {key, displayName}[] defaultProfileKey?: string />`, a client component that loads `GET /api/v1/job-interviews` itself.

- Card with a job id: that job's rows; without: all rows, ordered upcoming by date, then passed `planned` rows newest first, then closed rows newest first. A row added without a job id has no job.
- Each row: label, date, round type, status; link to the plan; edit; delete behind a confirmation (as other delete actions in the app); "How did it go?" for a passed `planned` row.
- For the nearest upcoming row (of the card's rows) load its plan and show the competencies of the current week, or of today in a short plan.
- Form fields: label, round type, date, hours each week (default 5), target level, Career Profile (selected profiles; an edit keeps the row's own key as an option).
- A failed load shows an error and "Try again" inside the card only.
- Dashboard: load the list with `.catch(() => null)`; take the first upcoming row by date whose `jobArchived` is false; show `"{label} for {jobTitle} {in n days | today | tomorrow}"` (no "for …" without a job) linking to the plan; no row or a failed load shows nothing. `n` counts from today in Manila.

- [ ] **Step 1: Write the failing tests:** ordering; add, edit, delete with confirm; error with retry; dashboard text for 0, 1, 12 days, no job, archived job skipped, failed load shows no line and the page still renders.
- [ ] **Step 2: See it fail.** Run `npx vitest run src/components/job-interviews "src/app/(app)"` in `web/`. Expected: FAIL.
- [ ] **Step 3: Implement** with the existing components. No new visual style.
- [ ] **Step 4: See it pass.** Same command, then `npx tsc --noEmit` and `npm run lint`. Expected: PASS.

### Task 7: Browser check and docs

**Covers:** R60, R61

**Files:**
- Create: `web/e2e/job-interviews.spec.ts`
- Modify: `docs/DECISION_LOG.md` (D-161), `GLOSSARY.md`, `docs/PRODUCT_SPEC.md`, `docs/SECURITY_PRIVACY.md`, `docs/DATABASE_SCHEMA.md`

**Interfaces:**
- Consumes: the pages of Tasks 5 and 6.

- [ ] **Step 1: Write the e2e test** following `progress-activity.spec.ts`: reset, sign in, add a date from Progress, open the plan, check the suggestion line; then at 390 and 1440 wide, light and dark, assert `scrollWidth <= clientWidth` on Progress, the plan page, the job page and the dashboard.
- [ ] **Step 2: Run it.** `npx playwright test job-interviews.spec.ts` in `web/`. Expected: PASS; fix overflow in the owning component if it fails.
- [ ] **Step 3: Docs.** D-161 (spec Decisions, including that an interview date is a stored goal while Learning Activity stays free of goals and streaks); `GLOSSARY.md` terms from the spec; product, security (new personal data, export and deletion) and schema docs.
