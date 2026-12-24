# Signal Points and Leaderboards (Release 1) Implementation Plan

**Status:** approved

**Spec:** docs/superpowers/specs/2026-12-24-leaderboards-design.md

> To execute or resume this plan, invoke /planning.

**Goal:** Users earn Signal Points from server-graded results and compare them on one leaderboard for each Career Profile.

**Architecture:** The coding and report services write a `score_events` row in the same transaction as the record that earns it. Pure rules in `InterviewCoach.Application/Leaderboards` and one grouped SQL query compute counted points, ranks and tiers on each read. The Next.js app adds the notice, the Settings section, the board page, the player card and the point notes.

## Global Constraints

- Build release 1 only. Do not add copy, fields, routes or tables for kudos, follows, Rival Challenges or block (spec "Releases").
- Call the score "Signal Points" and a "practice score". Never call it a readiness, hiring or skill score. Never compare it with Mastery or Proficiency (R48).
- Signal Points must not change Mastery, Proficiency, Learning Plan evidence, Prep Briefs, Today's Review or Learning Activity (R48).
- Use the word "tier" for a Player Tier. Never call a tier a level (R29j).
- Only `coding_pass` and `interview_report` earn points (R2). Do not backfill (R12).
- Do not add free-text messages, comments or bios (R44).
- Do not add packages, AI calls or background jobs.
- Every new API route is under `/api/v1`, returns `Cache-Control: no-store`, needs antiforgery on writes, and writes no usage-ledger rows.
- Never log an email, a Google name, a Leaderboard Name, an answer or code.
- Read the guide in `web/node_modules/next/dist/docs/` before you write web code (`web/AGENTS.md`).
- Start each shell command with `rtk`. Integration tests need Docker.
- In a test, a "member" is a user with a `leaderboard_members` row.

## Choices

1. The new AI Consent version is `2026-12-24-leaderboards`.
2. Members with equal points and equal times share a rank. The next rank skips (1, 1, 3).
3. `nextAbove` is the nearest listed member with more points. Its `points` is the difference. A member with equal points is not "the next rank".
4. A passed attempt from before launch does not stop a later pass from earning (R12). Only an existing Score Event or a recorded solution open stops it.
5. Interview points round half values away from zero.
6. The name change limit uses a fixed 7-day window that starts at the first counted change.
7. Nickname letters and digits are Unicode letters and digits. `Learner1234` and `learner 1234` are both reserved.
8. A blocked word matches a whole word of the nickname, or the whole nickname without spaces, `-` and `_`. Task 2 gives the first list.
9. Error status codes: `NAME_INVALID` 400, `NAME_TAKEN` 409, `NAME_CHANGE_LIMIT` 429, a report of your own name 400 `CANNOT_REPORT_SELF`. A name option that is blocked or has no value returns 400 `NAME_INVALID`.
10. A member row without `notice_seen_at` (after `DELETE /data`) counts as no member row on boards and on the Dashboard. "No member row" wins over "Profile not selected".
11. The grouped query returns one row for each listed member. The server ranks the rows and returns the top 50 and the viewer. Add the summary table if a board read is over 300 ms at p95.
12. On the player card, the pass and interview counts are all-time counts for each profile. "Month joined" is the Manila month of the member row's creation. The owner's card lists each Selected Career Profile, also when hidden.
13. The app disables the save button while the R29b warning is open.
14. Release 1 adds no What's New entry and no sidebar item. The R23 dialog tells existing users. The product tour does not start while the dialog is due.
15. The export lists each name report with the reported name and time only.
16. New copy that the spec does not give:
    - Blocked name option: "Other users reported this name. You cannot select it again."
    - Selected option without a value: "We show your generated name because this option has no value."
    - Board help: "Coding Lab passes and Interview Mode reports earn Signal Points, a practice score. Your 3 highest Interviews each week count. Limited Mode accounts earn coding points only, because an Interview needs a Gemini API Key. In Limited Mode, Engineering Manager earns nothing."
    - `/privacy` paragraph: "Other signed-in users can see these details of a leaderboard member: Leaderboard Name, the Career Profiles where you are visible, points, tier and rank, counts of counted coding passes and interviews, and the month you joined. They see your email or Google name only if you choose it as your Leaderboard Name. You can hide yourself in Settings."
    - Sign-in page: "create your own private workspace" replaces "create your own isolated workspace".
    - Report sent: "Report sent." Changed name: "This name changed. Close the card and try again."

## Review Focus

1. A user opens a reference solution and then passes: the pass earns 0 points and the Coding Lab says why. Test: Task 3.
2. A member did not choose their email or Google name: no board or card response contains it. Test: Task 7.
3. A user finishes onboarding or closes the dialog without **Continue**: no board lists them. Tests: Tasks 5 and 11.
4. A user runs `DELETE /data`: a passed challenge earns 0 again, and a hidden member stays hidden. Test: Task 9.
5. A Score Event write fails: the attempt or report is still saved. Tests: Tasks 3 and 4.

---

### Task 1: Schema

**Covers:** R1, R3, R11, R12
**Risk:** high — schema

**Files:**
- Create: `src/InterviewCoach.Domain/Leaderboards/LeaderboardEntities.cs`
- Create: `src/InterviewCoach.Infrastructure/Persistence/Configurations/LeaderboardConfigurations.cs`
- Create: migration `AddLeaderboards` in `src/InterviewCoach.Infrastructure/Persistence/Migrations/`
- Modify: `src/InterviewCoach.Domain/Users/User.cs`, `src/InterviewCoach.Infrastructure/Persistence/Configurations/UserConfiguration.cs`, `src/InterviewCoach.Infrastructure/Persistence/AppDbContext.cs`
- Modify: `src/InterviewCoach.Api/Endpoints/TestResetEndpoints.cs`, `tests/InterviewCoach.IntegrationTests/Interviews/InterviewTestBase.cs`, `tests/InterviewCoach.IntegrationTests/Persistence/InitialMigrationTests.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Persistence/LeaderboardsMigrationTests.cs`

**Interfaces:**
- Produces: entities, all `IUserOwned`:

```csharp
LeaderboardMember { Guid UserId; Guid PublicId; string NameOption; string GeneratedName; string? Nickname; bool Visible;
  DateTimeOffset? NoticeSeenAt; int NameChangeCount; DateTimeOffset? NameChangeWindowStart; List<string> BlockedNicknames;
  bool GoogleNameBlocked; bool EmailBlocked; bool NameResetPending; DateTimeOffset CreatedAt; DateTimeOffset UpdatedAt }
LeaderboardProfileVisibility { Guid UserId; string CareerProfileKey; bool Visible }
ScoreEvent { Guid Id; Guid UserId; string CareerProfileKey; string Source; string SourceKey; Guid? InterviewId;
  string? TargetLevel; int Points; DateOnly WeekStart; DateTimeOffset EarnedAt }
CodingSolutionOpen { Guid UserId; string CareerProfileKey; string ChallengeKey; DateTimeOffset FirstViewedAt }
LeaderboardNameReport { Guid UserId /* column reporter_user_id */; Guid ReportedUserId; string ReportedName; DateTimeOffset CreatedAt }
```
- Produces: `User.GoogleName` (`string?`, `users.google_name varchar(100)`), `DbSet`s `LeaderboardMembers`, `LeaderboardProfileVisibility`, `ScoreEvents`, `CodingSolutionOpens`, `LeaderboardNameReports`.

Table rules (the spec "Data" table gives the columns):

| Table | Key and constraints |
| --- | --- |
| `leaderboard_members` | PK `user_id`. Unique `public_id`, `generated_name`. Check `ck_leaderboard_members_name_option` in `generated`, `nickname`, `google_name`, `email`. `blocked_nicknames text[]`. `visible` default true. |
| `leaderboard_profile_visibility` | PK `(user_id, career_profile_key)` |
| `score_events` | PK `id`. Unique `ux_score_events_source` `(user_id, career_profile_key, source, source_key)`. Index `(career_profile_key, week_start)`. Check `ck_score_events_source` in `coding_pass`, `interview_report`. Check `ck_score_events_points` `points > 0`. Check `ck_score_events_interview`: `interview_id` and `target_level` are both set for `interview_report` and both null for `coding_pass`. FK `interview_id` → `interviews`, cascade. |
| `coding_solution_views` | PK `(user_id, career_profile_key, challenge_key)` |
| `leaderboard_name_reports` | PK `(reporter_user_id, reported_user_id, reported_name)`. FK `reported_user_id` → `users`, cascade. |

Add the nickname index in the migration with SQL, because EF cannot model it:

```sql
CREATE UNIQUE INDEX ux_leaderboard_members_nickname_normalized ON leaderboard_members (lower(nickname)) WHERE nickname IS NOT NULL;
```

- [x] **Step 1: Write the failing test** `LeaderboardsMigrationTests`. Follow `PrepBankProgressMigrationTests`.

```csharp
// one fact each:
Assert_columns("users", "google_name");                       // nullable, varchar(100)
Assert_tables("leaderboard_members", "leaderboard_profile_visibility", "score_events",
              "coding_solution_views", "leaderboard_name_reports");
Duplicate_score_event_source_throws("23505");
Coding_pass_with_interview_id_throws("23514");
Interview_report_without_target_level_throws("23514");
Zero_points_throws("23514");
Nicknames_that_differ_only_in_case_throw("23505");            // "Ada" and "ada"
Deleting_an_interview_deletes_its_score_event();              // count == 0
Deleting_a_user_deletes_rows_in_all_five_tables();
Score_event_for_another_users_interview_throws_InvalidOperationException();
Migrating_down_drops_the_five_tables_and_google_name();       // CreateDatabaseAtMigrationAsync + migrate back
```

Add the five table names to the sorted list in `InitialMigrationTests.Creates_exactly_expected_tables`.

- [x] **Step 2: See it fail.** Run `rtk dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*LeaderboardsMigrationTests"`. Expected: FAIL, the types do not exist.
- [x] **Step 3: Implement** the entities and configurations. Add `(typeof(ScoreEvent), nameof(ScoreEvent.InterviewId), "interviews")` to `AppDbContext.ParentRelations`. Create the migration with `rtk dotnet ef migrations add AddLeaderboards --project src/InterviewCoach.Infrastructure --startup-project src/InterviewCoach.Api`. Add the five tables to the `TRUNCATE` list in `TestResetEndpoints.cs` and the five `DELETE FROM` statements to `InterviewTestBase.InitializeAsync`.
- [x] **Step 4: See it pass.** Run the same command, then `--filter-class "*InitialMigrationTests"` and `"*TestResetEndpointTests"`. Expected: PASS.

### Task 2: Point, tier, rank and name rules

**Covers:** R7, R8, R14, R15, R17, R29, R29e, R29f, R29g, R29i

**Files:**
- Create: `src/InterviewCoach.Application/Leaderboards/LeaderboardRules.cs`, `LeaderboardNameRules.cs`
- Create: `content/leaderboard/blocked-names.json`
- Create: `src/InterviewCoach.Infrastructure/Leaderboards/BlockedNames.cs`
- Modify: `src/InterviewCoach.Infrastructure/InterviewCoach.Infrastructure.csproj`
- Test: `tests/InterviewCoach.UnitTests/Leaderboards/LeaderboardRulesTests.cs`, `LeaderboardNameRulesTests.cs`

**Interfaces:**
- Consumes: `ProgressActivityRules.ManilaWeek(DateTimeOffset)`.
- Produces:

```csharp
public static class ScoreSources { public const string CodingPass = "coding_pass"; public const string InterviewReport = "interview_report"; }
public sealed record ScoreFact(Guid Id, string Source, string? TargetLevel, int Points, DateOnly WeekStart, DateTimeOffset EarnedAt);
public sealed record ScoreTotal(int Points, DateTimeOffset? ReachedAt);
public sealed record MemberScore(Guid UserId, Guid MemberId, string Name, int Points, int AllTimePoints, DateTimeOffset? ReachedAt, bool Listed);
public sealed record RankedMember(MemberScore Member, int? Rank);

public static class LeaderboardRules
{
    public const int CodingPassPoints = 10;
    public const int CountedInterviewsPerWeek = 3;
    public const int MinAnsweredTurns = 3;
    public const int BoardSize = 50;
    public static int InterviewPoints(decimal overall);                 // round(overall * 10), away from zero
    public static DateOnly WeekStart(DateTimeOffset instant);           // Manila Monday
    public static IReadOnlySet<Guid> CountedIds(IReadOnlyCollection<ScoreFact> events);   // one user, one profile
    public static ScoreTotal Total(IReadOnlyCollection<ScoreFact> events, DateOnly? week, string? targetLevel);  // counted only
    public static string Tier(int allTimePoints);
    public static (string Name, int PointsNeeded)? NextTier(int allTimePoints);
    public static string? TierReached(IReadOnlyCollection<ScoreFact> events, Guid eventId);
    public static IReadOnlyList<RankedMember> Rank(IEnumerable<MemberScore> members);
}

public static class LeaderboardNameRules
{
    public static string? ValidNickname(string? input, IReadOnlySet<string> blockedWords);  // trimmed value, or null
    public static string GeneratedName(int digits, Func<int, int> next);                   // "Learner 0193"
    public static string DisplayName(string nameOption, string generatedName, string? nickname, string? googleName, string email);
}

public static class BlockedNames { public static IReadOnlySet<string> Words { get; } }     // Infrastructure
```

`Rank` returns the members ordered by points (high first), then `ReachedAt` (early first), then name (ignore case). A rank is 1 plus the number of `Listed` members with points above zero that are strictly ahead by points or time. A member with 0 points has a null rank. An unlisted member gets the rank it would have and does not move other ranks.

`TierReached` compares the counted total of the events with `EarnedAt` at or before the given event, with and without that event. It returns the new tier name only when the tier is higher.

`blocked-names.json` is `{"words":["admin","administrator","moderator","support","official","signalroom","anthropic","google","gemini","fuck","shit","bitch","asshole","cunt","dick","pussy","nigger","nigga","faggot","retard","whore","slut","rape","nazi","hitler","porn","sex","putangina","gago","tanga","bobo"]}`. Embed it as the Glossary seeds are embedded, with `LogicalName="InterviewCoach.Infrastructure.Leaderboards.blocked-names.json"`.

- [x] **Step 1: Write the failing tests.**

```csharp
Assert.Equal(10, InterviewPoints(1.0m));  Assert.Equal(75, InterviewPoints(7.5m));  Assert.Equal(100, InterviewPoints(10.0m));
Assert.Equal(new DateOnly(2026,12,14), WeekStart(DateTimeOffset.Parse("2026-12-20T15:59:59Z")));   // Sunday 23:59 Manila
Assert.Equal(new DateOnly(2026,12,21), WeekStart(DateTimeOffset.Parse("2026-12-20T16:00:00Z")));   // Monday 00:00 Manila
// Four interview events in one week: 90, 80, 70, 60. Coding pass 10.
Assert.Equal(250, Total(events, week, null).Points);
Assert.Equal(220, Total(without90, week, null).Points);                        // 60 is promoted
// Equal points: the earlier event counts.
Assert.Contains(earlierId, CountedIds(fourEqual));  Assert.DoesNotContain(latestId, CountedIds(fourEqual));
// Level tab: only counted interview events of that level; coding and ai_assessed are not on a level tab.
Assert.Equal(0, Total([codingPass], week, "senior").Points);
Assert.Equal(0, Total(threeHigherJuniorAndOneSenior, week, "senior").Points);  // the senior one is not counted
// Tiers: 0,79 Bronze; 80,599 Silver; 600,1499 Gold; 1500,2999 Platinum; 3000 Diamond.
Assert.Equal(("Silver", 1), NextTier(79));  Assert.Null(NextTier(3000));
Assert.Equal("Silver", TierReached(eightCodingPasses, eighthId));  Assert.Null(TierReached(eightCodingPasses, seventhId));
// Rank: A 100 at t1, B 100 at t1, C 50, D 0, H 75 unlisted
Assert.Equal([1, 1, 3], listedRanks);  Assert.Null(rankOfD);  Assert.Equal(3, rankOfH);
// Nickname
Assert.Equal("Ada L", ValidNickname("  Ada L ", words));
foreach (var bad in new[] { "ab", new string('a', 25), "a@b.com", "www.site", "Learner 1234", "learner1234", "admin", "x admin", "f u c k" })
    Assert.Null(ValidNickname(bad, words));
Assert.NotNull(ValidNickname("Essex Coder", words));
Assert.Equal("Learner 0193", GeneratedName(4, _ => 193));
Assert.Equal("Learner 0193", DisplayName("google_name", "Learner 0193", null, "", "a@example.com"));
Assert.Equal("a@example.com", DisplayName("email", "Learner 0193", null, null, "a@example.com"));
```

- [x] **Step 2: See it fail.** Run `rtk dotnet test --project tests/InterviewCoach.UnitTests --filter-class "*Leaderboard*"`. Expected: FAIL, the types do not exist.
- [x] **Step 3: Implement** the signatures above.
- [x] **Step 4: See it pass.** Run the same command. Expected: PASS.

### Task 3: Coding Lab points

**Covers:** R4, R5, R10, R29i
**Risk:** high — persisted data that users rely on

**Files:**
- Create: `src/InterviewCoach.Infrastructure/Leaderboards/ScoreEventWriter.cs`
- Modify: `src/InterviewCoach.Infrastructure/Coding/CodingAttemptService.cs`, `src/InterviewCoach.Application/Coding/CodingAttemptContracts.cs`, `src/InterviewCoach.Infrastructure/DependencyInjection.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Leaderboards/CodingPointsTests.cs`

**Interfaces:**
- Consumes: Task 1 entities, `LeaderboardRules`.
- Produces:

```csharp
public sealed class ScoreEventWriter(AppDbContext db, ILogger<ScoreEventWriter> logger)
{
    // Savepoint, then INSERT ... ON CONFLICT ON the unique source key DO NOTHING. On failure: roll back to the savepoint and log.
    public Task TryRecordAsync(IDbContextTransaction transaction, ScoreEvent scoreEvent, CancellationToken ct);
}
public sealed record SignalPointsView(int Earned, string? Reason, string? NewTier);   // InterviewCoach.Application.Leaderboards
// CodingAttemptView gains a last parameter: SignalPointsView? SignalPoints
```

Rules:
- `SubmitAsync` saves the attempt and the event in one transaction.
- `TryRecordAsync` sets `UserId` to `db.RequireUserId()`.
- Write an event only when the status is `passed`, `PassedTests == TotalTests`, and no `coding_solution_views` row has `first_viewed_at <= attempt.CreatedAt` for the profile and challenge.
- Event values: `source_key` = challenge key, `points` = 10, `earned_at` = attempt `CreatedAt`, `week_start` = `WeekStart(CreatedAt)`.
- `ReadSolutionAsync` inserts a `coding_solution_views` row with `ON CONFLICT DO NOTHING` when the solution unlocks and the user has no passed attempt for the challenge.
- `ViewAsync` sets `SignalPoints` to null when the attempt did not pass all tests. Else: `Earned = 10` when an event has `earned_at` equal to the attempt's creation time. Else `Earned = 0` with `Reason = "solution_opened"` when an open row is at or before that time. Else `"already_earned"` when an event exists. Else null. `NewTier` comes from `TierReached`.
- Compare the times inside the database query, not in memory, because Postgres keeps microseconds.

- [x] **Step 1: Write the failing tests.** Use `FakeRunner` as `CodingAttemptTests` does.

```csharp
Pass_earns_10_points():      POST pass → signalPoints.earned == 10; one score_events row, points 10, source "coding_pass".
Second_pass_earns_0():       → earned == 0, reason == "already_earned"; still one row.
Open_solution_then_pass():   fail, GET solution, pass → earned == 0, reason == "solution_opened"; zero rows.
Pass_then_open_keeps_10():   pass, GET solution → one row; zero coding_solution_views rows.
Failed_attempt_has_no_signalPoints(): 2/4 tests → signalPoints is JSON null; zero rows.
Later_open_keeps_first_time(): GET solution twice → first_viewed_at does not change.
Event_write_failure_saves_attempt():
  // ALTER TABLE score_events ADD CONSTRAINT tmp_fail CHECK (false) NOT VALID; drop it in finally
  → 200, one coding_attempts row, zero score_events rows.
Eighth_pass_reports_Silver(): seed 7 coding_pass events of 10, pass → newTier == "Silver".
```

- [x] **Step 2: See it fail.** Run `rtk dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*CodingPointsTests"`. Expected: FAIL, `signalPoints` is missing.
- [x] **Step 3: Implement** the rules above. Register `ScoreEventWriter` as scoped.
- [x] **Step 4: See it pass.** Run the same command and `--filter-class "*CodingAttemptTests"`. Expected: PASS.

### Task 4: Interview points

**Covers:** R6, R7, R8, R10, R29i
**Risk:** high — persisted data that users rely on

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Interviews/ReportService.cs`, `src/InterviewCoach.Application/Interviews/ReportContracts.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Leaderboards/InterviewPointsTests.cs`

**Interfaces:**
- Consumes: `ScoreEventWriter.TryRecordAsync`, `LeaderboardRules`.
- Produces: `public sealed record ReportSignalPointsView(int Earned, bool Counted, string? NewTier);` in `InterviewCoach.Application.Leaderboards`. `ReportView` gains a last parameter `ReportSignalPointsView? SignalPoints`.

Rules:
- In `FinishAsync`, inside the `affected == 1` block, read the Interview row again from the database (`AsNoTracking`).
- Write an event only when mode is `interview`, status is `ended`, `EndedAt` is set, and at least 3 Turns have an answer that is not blank.
- Event values: `source_key` = interview id, `interview_id`, `target_level` = the Interview's Target Level, `points` = `InterviewPoints(overall)` from `reportJson`, `earned_at` = `EndedAt`, `week_start` = `WeekStart(EndedAt)`.
- `ViewAsync` returns null when no event has this `interview_id`. Else `Earned` = its points, `Counted` = its id is in `CountedIds` of the user's events on that profile.

- [x] **Step 1: Write the failing tests.** Follow the report set-up in `ReportTests`.

```csharp
Completed_report_earns_round_overall_times_10(): overall 7.5, 3 answered turns → points 75, earned_at == ended_at, target_level == "senior"
Two_answered_turns_earn_nothing():   zero rows, signalPoints null
Three_answers_without_evaluations_earn()
Learning_mode_earns_nothing()
Failed_report_then_retry_earns_once(): first call fails → zero rows; retry → one row
Week_is_the_week_of_the_Interview_end(): ended Sunday 23:50 Manila, report Monday 00:10 → week_start is the old week
Fourth_higher_interview_drops_the_lowest(): 4 reports in one week → lowest has counted == false, the others true
Event_write_failure_completes_report(): tmp_fail constraint → report status "completed", zero rows
Deleting_the_Interview_removes_the_event(): DELETE interview → zero rows
```

- [x] **Step 2: See it fail.** Run `rtk dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*InterviewPointsTests"`. Expected: FAIL, `signalPoints` is missing.
- [x] **Step 3: Implement** the rules above.
- [x] **Step 4: See it pass.** Run the same command and `--filter-class "*ReportTests"`. Expected: PASS.

### Task 5: Membership and Leaderboard Name API

**Covers:** R21, R22 (gate), R22b, R25, R26, R28, R29, R29a
**Risk:** high — external contract and personal data

**Files:**
- Create: `src/InterviewCoach.Application/Leaderboards/LeaderboardContracts.cs`
- Create: `src/InterviewCoach.Infrastructure/Leaderboards/LeaderboardMemberService.cs`
- Create: `src/InterviewCoach.Api/Endpoints/LeaderboardEndpoints.cs`
- Modify: `src/InterviewCoach.Api/Program.cs`, `src/InterviewCoach.Api/Security/OnboardingGate.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Leaderboards/MembershipTests.cs`

**Interfaces:**
- Consumes: Tasks 1 and 2.
- Produces:

```csharp
public sealed record LeaderboardMeView(bool NoticeSeen, bool Visible, string NameOption, string? DisplayName,
    string? GeneratedName, string? Nickname, string Email, string? GoogleName,
    string? GoogleNameDisabledReason, string? EmailDisabledReason, bool NameValueMissing, bool NameResetPending,
    IReadOnlyList<LeaderboardProfileState> Profiles);
public sealed record LeaderboardProfileState(string ProfileKey, string DisplayName, bool Visible, int WeekPoints, int AllPoints, string Tier);
public sealed record LeaderboardMeUpdate(bool? Visible, Dictionary<string, bool>? ProfileVisibility, string? NameOption,
    string? Nickname, bool? ConfirmNotice, bool? DismissNameReset);

public sealed class LeaderboardMemberService
{
    public Task<LeaderboardMeView> ReadAsync(CancellationToken ct);
    public Task<DocumentOutcome<LeaderboardMeView>> UpdateAsync(LeaderboardMeUpdate input, CancellationToken ct);
    public Task<string> NewGeneratedNameAsync(CancellationToken ct);   // 10 tries with 4 digits, then 6 digits
}
```
Routes: `GET` and `PUT /api/v1/leaderboard/me`.

Rules:
- A field that is null or absent does not change. `Profiles` lists the Selected Career Profiles.
- Without a row: `NoticeSeen` false, `Visible` true, `NameOption` `generated`, names null.
- No row or no `NoticeSeenAt`, and `ConfirmNotice` is not true: 409 `NOTICE_REQUIRED`.
- An unknown profile key in `ProfileVisibility`: 404 `CAREER_PROFILE_NOT_FOUND`.
- `GoogleNameDisabledReason`: null column → "Sign out and sign in again to use your Google name."; empty → "Your Google account has no name to show."; blocked → the Choice 16 text. `EmailDisabledReason`: only the blocked text.
- `NameOption` `nickname` needs a valid nickname (sent or stored) that is not in `BlockedNicknames` (compare without case). A unique violation is 409 `NAME_TAKEN`.
- A save counts only when the name option or nickname changes. It does not count when it sets `NoticeSeenAt`. The fourth counted save inside 7 days is 429 `NAME_CHANGE_LIMIT`.
- Lock the member row (`SELECT ... FOR UPDATE`) in the update transaction, so that two saves cannot pass the limit.
- Set `NoticeSeenAt` only when it is null.
- A rejected save changes nothing.
- Add `/api/v1/leaderboard/me` to the `SingleSegmentGet` list and the PUT list in `OnboardingGate`.

- [x] **Step 1: Write the failing tests.**

```csharp
New_user_reads_defaults():           noticeSeen false, visible true, nameOption "generated", generatedName null; no row
Gate_allows_get_and_put_before_onboarding()
Save_without_confirm_is_409_NOTICE_REQUIRED()
Confirm_creates_row():               generatedName matches "^Learner \d{4}$"; noticeSeen true
Confirm_with_google_name_when_column_is_null_is_400_NAME_INVALID()
Empty_google_name_shows_generated(): nameOption stays "google_name" after the column is set to "" → displayName == generatedName, nameValueMissing true
One_field_save_leaves_the_others():  PUT {visible:false} → nickname, nameOption and profile switches unchanged
Nickname_taken_in_other_case_is_409_NAME_TAKEN()
Fourth_change_in_7_days_is_429():    and succeeds after the window start is moved 7 days back
Repeated_confirmNotice_cannot_pass_the_limit()
Unknown_profile_key_is_404()
Two_users_read_only_their_own_row()
Response_has_no_user_id_and_is_no_store()
```

- [x] **Step 2: See it fail.** Run `rtk dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*MembershipTests"`. Expected: FAIL with 404 for the routes.
- [x] **Step 3: Implement** the service and routes. Put `Cache-Control: no-store` in one endpoint filter on the group. Call `LeaderboardEndpoints.Map(app)` in `Program.cs`.
- [x] **Step 4: See it pass.** Run the same command. Expected: PASS.

### Task 6: Google name at sign-in

**Covers:** R29a
**Risk:** high — auth

**Files:**
- Modify: `src/InterviewCoach.Api/Auth/AuthSetup.cs`, `SignInDecision.cs`, `TestAuthHandler.cs`, `src/InterviewCoach.Infrastructure/Users/UserAccountService.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Infrastructure/ApiClient.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Auth/GoogleNameTests.cs`

**Interfaces:**
- Consumes: `User.GoogleName`.
- Produces: `SignInAsync(string? email, string? googleSubject, bool emailVerified, string? googleName, CancellationToken ct)`; `SignInDecision.ApplyAsync` gets the same `googleName` parameter; test header `X-Test-Google-Name`; `ApiClient.SignedInAsync(..., string? googleName = null)`.

Rules: add the `profile` scope after `openid` and `email`. Read the `name` claim in `OnTokenValidated`. Store `(googleName ?? "").Trim()`, cut to 100 characters, on each of the four success paths.

- [x] **Step 1: Write the failing tests.**

```csharp
Sign_in_stores_trimmed_name():     header "  Ada Lovelace  " → google_name == "Ada Lovelace"
Next_sign_in_updates_name()
Missing_name_stores_empty_string(): google_name == ""
Long_name_is_cut_to_100()
Scopes_include_profile():          resolve OpenIdConnectOptions → Scope is ["openid","email","profile"]
```

- [x] **Step 2: See it fail.** Run `rtk dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*GoogleNameTests"`. Expected: FAIL, `google_name` is null.
- [x] **Step 3: Implement** the rules above.
- [x] **Step 4: See it pass.** Run the same command and `--filter-namespace "InterviewCoach.IntegrationTests.Auth"`. Expected: PASS.

### Task 7: Boards, player card and score event list

**Covers:** R8, R13, R14, R15, R16, R17, R18, R20, R21, R24, R25, R26, R27, R29c, R29f, R29h, R30, R45, R47
**Risk:** high — cross-user read of personal data

**Files:**
- Create: `src/InterviewCoach.Infrastructure/Leaderboards/LeaderboardReadService.cs`
- Modify: `LeaderboardContracts.cs`, `LeaderboardEndpoints.cs`, `Program.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Leaderboards/BoardTests.cs`, `LeaderboardTestData.cs` (seed helpers)

**Interfaces:**
- Consumes: Tasks 1, 2 and 5.
- Produces:

```csharp
public sealed record LeaderboardView(string ProfileKey, string ProfileName, string Window, string Level,
    IReadOnlyList<LeaderboardRowView> Rows, LeaderboardViewerView? Viewer, string ViewerState);  // listed|hidden|not_selected|no_member
public sealed record LeaderboardRowView(int? Rank, Guid MemberId, string Name, string Tier, int Points, bool IsViewer);
public sealed record LeaderboardViewerView(LeaderboardRowView Row, bool Hidden, LeaderboardNextAbove? NextAbove);
public sealed record LeaderboardNextAbove(int Points, string Name);
public sealed record MemberCardView(Guid MemberId, string Name, string JoinedMonth /* yyyy-MM */, bool IsViewer,
    IReadOnlyList<MemberCardProfile> Profiles);
public sealed record MemberCardProfile(string ProfileKey, string DisplayName, string Tier, string? NextTier,
    int? PointsToNextTier, int CodingPasses, int Interviews, MemberCardWindow Week, MemberCardWindow All);
public sealed record MemberCardWindow(int Points, int? Rank);
public sealed record ScoreEventItem(Guid Id, string Source, string CareerProfileKey, string CareerProfileName,
    int Points, bool Counted, DateTimeOffset EarnedAt);
public sealed record ScoreEventPage(IReadOnlyList<ScoreEventItem> Items, string? NextCursor);
```
Routes: `GET /api/v1/leaderboards/{profileKey}?window=week|all&level=all|junior|mid|senior|architect` (defaults `week`, `all`), `GET /api/v1/leaderboard-members/{publicId:guid}`, `GET /api/v1/leaderboard/me/score-events?cursor=`.

Rules:
- An unknown query key or value is 400. An unknown or inactive profile is 404 `CAREER_PROFILE_NOT_FOUND`.
- `Rows` holds listed members with points above 0, at most 50. The viewer is in `Rows` when in the top 50.
- `Viewer` is set in the states `listed` and `hidden`. `NextTier` and `PointsToNextTier` are set only on the owner's card.
- A card for a member that no profile lists, or for an unknown id, is 404 `MEMBER_NOT_FOUND`. The owner's card is always readable.
- The score event list has 20 items a page, ordered by `earned_at` then id, both descending. A bad cursor is 400.
- `shortcut:` the score event list loads all of the user's events to find the counted ones. Page it in SQL when a user has thousands.

The board query. It reads other users' rows with explicit ids, so run it with `db.Database.SqlQuery<T>`:

```sql
WITH listed AS (
  SELECT m.user_id FROM leaderboard_members m
  JOIN user_career_profiles s ON s.user_id = m.user_id AND s.career_profile_id = {profileId}
  LEFT JOIN leaderboard_profile_visibility v ON v.user_id = m.user_id AND v.career_profile_key = {key}
  WHERE m.notice_seen_at IS NOT NULL AND m.visible AND COALESCE(v.visible, TRUE)
),
counted AS (
  SELECT user_id, source, points, week_start, earned_at, target_level FROM (
    SELECT e.*, row_number() OVER (PARTITION BY e.user_id, e.source, e.week_start ORDER BY e.points DESC, e.earned_at, e.id) AS n
    FROM score_events e
    WHERE e.career_profile_key = {key} AND (e.user_id = {viewerId} OR e.user_id IN (SELECT user_id FROM listed))
  ) ranked
  WHERE source <> 'interview_report' OR n <= 3
),
totals AS (
  SELECT user_id,
    COALESCE(SUM(points) FILTER (WHERE ({week}::date IS NULL OR week_start = {week}) AND ({level}::text IS NULL OR target_level = {level})), 0)::int AS points,
    MAX(earned_at) FILTER (WHERE ({week}::date IS NULL OR week_start = {week}) AND ({level}::text IS NULL OR target_level = {level})) AS reached_at,
    SUM(points)::int AS all_time_points,
    COUNT(*) FILTER (WHERE source = 'coding_pass')::int AS coding_passes,
    COUNT(*) FILTER (WHERE source = 'interview_report')::int AS interviews
  FROM counted GROUP BY user_id
)
SELECT m.user_id, m.public_id AS member_id,
  COALESCE(NULLIF(CASE m.name_option WHEN 'nickname' THEN m.nickname WHEN 'google_name' THEN u.google_name WHEN 'email' THEN u.email END, ''), m.generated_name) AS name,
  COALESCE(t.points, 0) AS points, COALESCE(t.all_time_points, 0) AS all_time_points, t.reached_at,
  (l.user_id IS NOT NULL) AS listed,
  COALESCE(t.coding_passes, 0) AS coding_passes, COALESCE(t.interviews, 0) AS interviews
FROM leaderboard_members m
JOIN users u ON u.id = m.user_id
LEFT JOIN totals t ON t.user_id = m.user_id
LEFT JOIN listed l ON l.user_id = m.user_id
WHERE m.user_id = {viewerId} OR (l.user_id IS NOT NULL AND t.user_id IS NOT NULL)
```

Map each row to a `BoardRow` record with one property for each column. Map `BoardRow` to `MemberScore`, then call `LeaderboardRules.Rank`.

The card runs the same query for each window of each profile on the card. On another member's card, include the profiles where that member is visible. On the owner's card, include each Selected Career Profile, also when hidden. Bind `{viewerId}` to the card member's user id, not to the signed-in user's id, so that a member with 0 points still has a row. Read `CodingPasses` and `Interviews` from that member's `BoardRow`.

- [x] **Step 1: Write the failing tests.**

```csharp
Board_orders_by_points_then_time_then_name(); Equal_points_and_time_share_a_rank()
Week_window_excludes_last_week(); All_window_includes_it()
Level_tab_counts_only_that_level():    senior tab excludes coding passes
Fourth_interview_of_a_week_does_not_count_on_the_board()
Viewer_below_top_50_is_in_Viewer_not_in_Rows()          // seed 51 members
Zero_point_viewer_has_null_rank_and_is_not_in_Rows()
Hidden_member_is_absent_for_others_and_sees_own_row_as_Hidden()
Profile_switch_off_and_unselected_profile_hide_the_member()
Unconfirmed_member_is_absent()
ViewerState_is_no_member_without_a_row(); ViewerState_is_not_selected()
NextAbove_gives_the_gap_and_is_null_at_rank_1()
Tier_uses_all_time_points_on_a_week_board()
Card_of_hidden_or_unknown_member_is_404()
Own_card_is_readable_when_hidden():   Profiles holds the hidden Career Profile
Card_counts_only_counted_events():   1 coding pass + 4 interviews in one week → CodingPasses 1, Interviews 3
Card_of_listed_member_with_0_points_is_200():   All.Points 0, All.Rank null
Board_and_card_never_contain_unchosen_email_google_name_user_id():
    // assert the raw response text of both routes does not contain the other user's email, google_name or user id
Unknown_query_key_is_400(); Unknown_profile_is_404()
Score_events_page_20_newest_first_with_counted_flag()
Routes_require_finished_onboarding()                    // 403 ONBOARDING_REQUIRED
Finishing_onboarding_without_the_notice_publishes_nothing()   // user has points and no row
Two_users_see_only_their_own_score_events()
```

- [x] **Step 2: See it fail.** Run `rtk dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*BoardTests"`. Expected: FAIL with 404 for the routes.
- [x] **Step 3: Implement** the service and routes.
- [x] **Step 4: See it pass.** Run the same command. Expected: PASS.

### Task 8: Report name

**Covers:** R29d, R43
**Risk:** high — concurrency and cross-user write

**Files:**
- Create: `src/InterviewCoach.Infrastructure/Leaderboards/NameReportService.cs`
- Modify: `LeaderboardContracts.cs`, `LeaderboardEndpoints.cs`, `Program.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Leaderboards/NameReportTests.cs`

**Interfaces:**
- Consumes: `LeaderboardMemberService.NewGeneratedNameAsync`, `LeaderboardNameRules.DisplayName`.
- Produces: `public sealed record NameReportInput(string? Name);`; `POST /api/v1/leaderboard-members/{publicId:guid}/report` → 204.

Rules, in order, in one transaction:
1. Lock the target member row (`FOR UPDATE`). An unknown member is 404 `MEMBER_NOT_FOUND`.
2. The target is the caller: 400 `CANNOT_REPORT_SELF`.
3. The target is not listed on any profile: 404 `MEMBER_NOT_FOUND`.
4. `Name` is not the current display name: 409 `NAME_CHANGED`.
5. Insert the report with `ON CONFLICT DO NOTHING`.
6. When 3 different reporters have this `reported_name` for the target, reset. Nickname: add its lower-case form to `blocked_nicknames` and clear the nickname. Google name: set `google_name_blocked`. Email: set `email_blocked`. Always: `name_option = 'generated'`, a new generated name, `name_reset_pending = true`. Do not change the change counter.

Count the reports of all reporters with `IgnoreQueryFilters()`. Write the other user's row with parameterized SQL and an explicit `user_id`, because `AppDbContext` rejects it.

**Ruling:** rule 6 counts the reporters of the name without regard to letter case — a member could otherwise restart the count with a change of case. The spec Decisions hold the same line.

- [x] **Step 1: Write the failing tests.**

```csharp
Report_returns_204_and_a_repeat_counts_once()
Own_name_is_400()
Changed_name_is_409_NAME_CHANGED()
Hidden_or_unknown_member_is_404()
Third_reporter_resets_and_blocks_nickname():  generated option, nameResetPending true; the nickname is 400 NAME_INVALID afterwards
Reported_google_name_disables_the_option():   googleNameDisabledReason == "Other users reported this name. You cannot select it again."
Reported_email_disables_the_option()
Two_parallel_third_reports_reset_once()
Dismiss_clears_nameResetPending():            PUT {dismissNameReset:true}
```

- [x] **Step 2: See it fail.** Run `rtk dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*NameReportTests"`. Expected: FAIL with 404 for the route.
- [x] **Step 3: Implement** the service and route.
- [x] **Step 4: See it pass.** Run the same command. Expected: PASS.

### Task 9: Export, delete and replay

**Covers:** R11, R43
**Risk:** high — data deletion

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Users/AccountExportService.cs`, `src/InterviewCoach.Infrastructure/Deletion/DeletionService.cs`, `scripts/replay-tombstones.mjs`, `scripts/replay-tombstones.test.mjs`, `web/src/components/deletion/delete-all-data.tsx`
- Test: `tests/InterviewCoach.IntegrationTests/Leaderboards/LeaderboardDataTests.cs`

**Interfaces:**
- Consumes: `LeaderboardMemberService.NewGeneratedNameAsync`.
- Produces: export key `account.googleName`. Export keys `leaderboardMember`, `leaderboardProfileVisibility`, `scoreEvents`, `codingSolutionViews` and `leaderboardNameReports`, placed after `reviewCompletions` and before `usageLedger`.

`DeleteAllAsync`, inside its transaction:
1. Before it deletes coding attempts, insert a `coding_solution_views` row for each `(profile, challenge)` with a passed attempt (`ON CONFLICT DO NOTHING`).
2. Delete the user's `score_events`. Delete name reports where the reporter is the user.
3. Keep `coding_solution_views`, `leaderboard_profile_visibility`, the member row with its blocks, reports about the user, and `users.google_name`.
4. On the member row: `name_option = 'generated'`, a new generated name, `nickname`, `name_change_window_start` and `notice_seen_at` null, `name_change_count` 0, `name_reset_pending` false.

The `all` replay does the same, but it keeps the generated name. `account` and `interview` replays need no change, because of the cascades.

Add to the delete dialog body: "It also deletes your Signal Points. The app keeps your leaderboard visibility choices, any blocked names, and the list of challenges whose reference solution you have seen."

- [x] **Step 1: Write the failing tests.**

```csharp
Export_contains_the_new_keys_for_this_user_only()      // no other user's id or name
Delete_data_removes_points_and_reports_made()
Delete_data_keeps_views_and_passed_challenge_earns_0(): then pass again → reason "solution_opened"
Delete_data_resets_member():   noticeSeen false, nameOption "generated", new generatedName, visible unchanged, blocks kept
Hidden_member_stays_hidden_after_delete_data_and_confirm()
After_3_changes_and_delete_data_a_nickname_confirm_succeeds_and_3_changes_remain()
Delete_account_removes_rows_in_all_five_tables()
Name_block_survives_delete_data():   the reported nickname is still 400 NAME_INVALID
Interview_replay_removes_points():   run the DELETE of the interview replay → zero rows
```
In `replay-tombstones.test.mjs`, assert that the `all` SQL has the `coding_solution_views` insert before `DELETE FROM coding_attempts`, deletes `score_events` and the user's reports, and updates `leaderboard_members` without `generated_name`.

- [x] **Step 2: See it fail.** Run `rtk dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*LeaderboardDataTests"` and `rtk node --test scripts/replay-tombstones.test.mjs`. Expected: FAIL.
- [x] **Step 3: Implement** the changes above.
- [x] **Step 4: See it pass.** Run both commands, then `--filter-namespace "InterviewCoach.IntegrationTests.Deletion"` and `--filter-class "*MultiUserFeatureTests"`. Expected: PASS.

### Task 10: AI Consent version and isolation copy

**Covers:** R22a, R22c
**Risk:** high — consent and external contract

**Files:**
- Modify: `src/InterviewCoach.Api/appsettings.json`, `deploy/cloudrun.env.json`, `web/src/lib/consent/notices.ts`, `web/src/app/privacy/page.tsx`, `web/src/app/signin/page.tsx`, `web/src/components/onboarding/onboarding-flow.tsx`
- Modify: each test that names `2026-12-23-report-explainer` as the current version (search for it)
- Modify: `web/e2e/foundation-smoke.spec.ts`, `web/e2e/onboarding-limited.spec.ts`
- Test: `web/src/lib/consent/notices.test.ts`, `web/src/app/signin/page.test.tsx`, `web/src/app/privacy/page.test.tsx`, `web/src/components/onboarding/onboarding-flow.test.tsx`

**Interfaces:**
- Produces: AI Consent version `2026-12-24-leaderboards`.

Copy:
- New sentence: "Your content stays private to your account. If you show yourself on leaderboards, other signed-in users see your leaderboard name and results."
- In `notices.ts`, keep every old entry. The new entry is the current one with "Each account is isolated." replaced by the new sentence.
- In `onboarding-flow.tsx`, add a `consentHighlights` branch for `2026-12-24-leaderboards`. Copy the `2026-12-23-report-explainer` branch. Set its "Your controls" text to the new sentence, then "Your key is stored encrypted at rest and never shown back." Keep the old branches, as `notices.ts` keeps old entries. Without the new branch, the step shows the full paragraphs as highlights.
- In `foundation-smoke.spec.ts` and `onboarding-limited.spec.ts`, change "Updated December 23, 2026" to "Updated December 24, 2026". Change `/Each account is isolated/` to `/Your content stays private to your account/`.
- In `privacy/page.test.tsx`, change "Updated December 23, 2026" to "Updated December 24, 2026". Keep its other assertions.
- In the sign-in page, replace "Your account and data stay isolated from other users." with the new sentence, and apply the Choice 16 workspace text.
- In `privacy/page.tsx`, set `consentVersion` to the new version and add the Choice 16 paragraph.
- Do not change the voice consent version.

- [x] **Step 1: Write the failing tests.**

```ts
const notice = getNotice("2026-12-24-leaderboards")!;
expect(notice.paragraphs[0]).toContain("Your content stays private to your account.");
expect(notice.paragraphs[0]).not.toContain("Each account is isolated");
expect(getNotice("2026-12-23-report-explainer")).toBeDefined();
// signin test
expect(screen.getByText(/content stays private to your account/)).toBeInTheDocument();
// onboarding-flow test, with currentVersion "2026-12-24-leaderboards"
expect(screen.getByText("Your content stays private to your account. If you show yourself on leaderboards, other signed-in users see your leaderboard name and results. Your key is stored encrypted at rest and never shown back.")).toBeInTheDocument();
// privacy test
expect(screen.getByText(/Other signed-in users can see these details of a leaderboard member/)).toBeInTheDocument();
expect(screen.getByText(/You can hide yourself in Settings/)).toBeInTheDocument();
```

- [x] **Step 2: See it fail.** Run `rtk npm --prefix web run test -- src/lib/consent src/app/signin src/app/privacy src/components/onboarding`. Expected: FAIL.
- [x] **Step 3: Implement** the copy and version changes.
- [x] **Step 4: See it pass.** Run `rtk npm --prefix web run test` and `rtk dotnet test InterviewCoach.slnx`. Expected: PASS.

### Task 11: Web notice at onboarding and for existing users

**Covers:** R22, R23, R28, R29a, R29b

**Files:**
- Create: `web/src/lib/leaderboards/types.ts`, `api.ts`
- Create: `web/src/components/leaderboards/name-fields.tsx`, `notice-dialog.tsx`
- Modify: `web/src/app/onboarding/page.tsx`, `web/src/components/onboarding/onboarding-flow.tsx`, `web/src/app/(app)/layout.tsx`, `web/e2e/helpers.ts`
- Test: `web/src/components/leaderboards/name-fields.test.tsx`, `notice-dialog.test.tsx`, `web/src/components/onboarding/onboarding-flow.test.tsx`

**Interfaces:**
- Consumes: the Task 5, 7 and 8 JSON (camelCase).
- Produces:

```ts
// types.ts: LeaderboardMe, LeaderboardMeUpdate, LeaderboardBoard, MemberCard, ScoreEventPage mirror the C# records.
export type NameOption = "generated" | "nickname" | "google_name" | "email";
export type NameChoice = { visible: boolean; nameOption: NameOption; nickname: string };
// api.ts (client calls through apiFetch)
getLeaderboardMe(): Promise<LeaderboardMe>; saveLeaderboardMe(update: LeaderboardMeUpdate): Promise<LeaderboardMe>;
getMemberCard(memberId: string): Promise<MemberCard>; reportMemberName(memberId: string, name: string): Promise<void>;
getScoreEvents(cursor?: string): Promise<ScoreEventPage>;
// name-fields.tsx
choiceFrom(me: LeaderboardMe): NameChoice;
<LeaderboardNameFields me={LeaderboardMe} value={NameChoice} onChange={(value) => void} onPendingChange={(pending) => void} />
```

Rules:
- Notice text: "Your Leaderboard Name and Signal Points appear on the leaderboards of your Career Profiles. Other signed-in users can see them. You can hide yourself at any time in Settings."
- The switch is `<input type="checkbox" role="switch">` with the label "Show me on leaderboards". The four options are radios: "Generated name", "Nickname", "Google name", "Email address". A disabled option shows its reason.
- To pick Google name or email, show: "Every signed-in user of the app will see your {Google name | email address} on the leaderboards and your player card. Other users could use your email address to contact you outside the app." with **Show it**. The value changes only on **Show it**. `onPendingChange(true)` while the warning is open.
- Onboarding page: get `/api/v1/leaderboard/me` with `serverApiJson`. Catch an `ApiError` with status 403 or 404 and pass `leaderboard={null}`. Rethrow other errors.
- The consent button saves `{ visible, nameOption, nickname (only for nickname), confirmNotice: true }` first, then AI Consent. If the first save fails, show the error and do not save consent. With `leaderboard` null, hide the notice and save only consent.
- Layout: get `/api/v1/leaderboard/me` with `.catch(() => null)`. Render the dialog when onboarding is complete and `noticeSeen` is false. **Continue** saves with `confirmNotice: true`. Escape or close saves nothing. Set `TourProvider autoStart` to false while the dialog is due.
- e2e helper: before the consent step, `PUT /api/v1/leaderboard/me` with `{ confirmNotice: true }`. Add the option `leaderboardNotice = true` to skip it.

- [x] **Step 1: Write the failing tests.**

```ts
// name-fields
expect(screen.getByRole("radio", { name: "Generated name" })).toBeChecked();
await user.click(screen.getByRole("radio", { name: "Email address" }));
expect(onChange).not.toHaveBeenCalled();
expect(screen.getByText(/Every signed-in user of the app will see your email address/)).toBeVisible();
await user.click(screen.getByRole("button", { name: "Show it" }));
expect(onChange).toHaveBeenCalledWith(expect.objectContaining({ nameOption: "email" }));
// disabled Google name shows its reason
// onboarding-flow
expect(screen.getByRole("switch", { name: "Show me on leaderboards" })).toBeChecked();
// a saved member with visible false renders the switch unchecked
// clicking "Accept and finish": first call PUT /leaderboard/me with confirmNotice true, then POST consent
// leaderboard={null}: no switch, one consent call
// notice-dialog
// Escape: dialog closes and saveLeaderboardMe is not called; Continue: called with confirmNotice true
```

- [x] **Step 2: See it fail.** Run `rtk npm --prefix web run test -- src/components/leaderboards src/components/onboarding`. Expected: FAIL.
- [x] **Step 3: Implement** the files above.
- [x] **Step 4: See it pass.** Run `rtk npm --prefix web run test`, `rtk npm --prefix web run lint` and `rtk npm --prefix web run build`. Expected: PASS.

### Task 12: Settings Leaderboards section

**Covers:** R22b, R26, R28, R29, R43

**Files:**
- Create: `web/src/components/settings/leaderboards-section.tsx`
- Modify: `web/src/app/(app)/settings/page.tsx`
- Test: `web/src/components/settings/leaderboards-section.test.tsx`, `web/src/components/settings/settings-page.test.tsx`

**Interfaces:**
- Consumes: `LeaderboardNameFields`, `choiceFrom`, `saveLeaderboardMe`.
- Produces: `<LeaderboardsSection initial={LeaderboardMe | null} />` in `<Card id="leaderboards">`; nav item `{ id: "leaderboards", label: "Leaderboards" }`.

Rules:
- With `noticeSeen` false: show the R22 notice and name fields with **Continue** (`confirmNotice: true`).
- Else: the main switch, one switch for each profile in `profiles`, the name fields and **Save**. Send only changed fields.
- Show the API error text for `NAME_TAKEN`, `NAME_INVALID` and `NAME_CHANGE_LIMIT`.
- With `nameValueMissing`: show "We show your generated name because this option has no value."
- With `nameResetPending`: show "Your Leaderboard Name was reset because other users reported it." and **Dismiss** (`dismissNameReset: true`).
- With `initial` null: show "Leaderboard settings could not load." and keep the rest of the page.

- [x] **Step 1: Write the failing tests.**

```ts
// unconfirmed → "Continue" button; no profile switches
// confirmed: unchecking ".NET Backend Engineer" and Save sends { profileVisibility: { "dotnet-backend-engineer": false } } only
// reset message + Dismiss sends { dismissNameReset: true } and the message goes away
// a 409 NAME_TAKEN error shows its detail text
```

- [x] **Step 2: See it fail.** Run `rtk npm --prefix web run test -- src/components/settings/leaderboards-section`. Expected: FAIL.
- [x] **Step 3: Implement** the component and add the section.
- [x] **Step 4: See it pass.** Run `rtk npm --prefix web run test`. Expected: PASS.

### Task 13: Board page, top 5 and player card

**Covers:** R9, R13, R14, R15, R16, R20, R29h, R30, R43

**Files:**
- Create: `web/src/app/(app)/career-profiles/[profileKey]/leaderboard/page.tsx`
- Create: `web/src/components/leaderboards/board-table.tsx`, `player-card.tsx`, `leaderboard-preview.tsx`
- Modify: `web/src/app/(app)/career-profiles/page.tsx`
- Test: `web/src/components/leaderboards/board-table.test.tsx`, `player-card.test.tsx`, `web/src/app/leaderboard-page.test.tsx`

**Interfaces:**
- Consumes: `LeaderboardBoard`, `MemberCard`, `getMemberCard`, `reportMemberName`.
- Produces: `<BoardTable board={LeaderboardBoard} />`, `<PlayerCard memberId={string} onClose={() => void} />`, `<LeaderboardPreview board={LeaderboardBoard | null} />`.

Rules:
- The window and tab are links with `?window=week|all&level=...`. Defaults are This week and All levels. Labels: "This week", "All time", "All levels", "Junior", "Mid-level", "Senior", "Architect".
- A table with the column headers Rank, Name, Tier, Points. Rank and tier are text. A null rank shows "—". The viewer row shows "You", with "Your row" for screen readers.
- A viewer outside `rows` gets a row below the table rows. A hidden viewer row shows "Hidden".
- A name is a button that opens the card in the existing `Dialog`. The card shows the Task 7 fields. "{N} points to {next tier}" shows only when the API sends it. Another member's card has **Report name**. The owner's card has no action.
- State texts:
  - All levels, empty: "No one has earned Signal Points on this profile this week. Pass a Coding Lab challenge or finish an Interview to be the first." On Engineering Manager the second sentence is "Finish an Interview to be the first."
  - Level tab, empty: "No one has earned Signal Points at this level this week. Finish a {level} Interview to be the first."
  - In All time, "yet" replaces "this week".
  - `hidden`: "You are hidden from leaderboards" with a link to `/settings#leaderboards`.
  - `not_selected`: "Add this Career Profile to appear here."
  - `no_member`: "You are not on leaderboards yet" with a link to `/settings#leaderboards`.
- Show the Choice 16 help text. Show the reset message with **Dismiss** as in Task 12.
- A 404 for the profile uses the app's not-found page. Another load error shows "The leaderboard could not load." with a retry link.
- `career-profiles/page.tsx`: below the explorer, show the top 5 of This week for the selected profile, with a link "View leaderboard". On error show "The leaderboard could not load."

- [ ] **Step 1: Write the failing tests.**

```ts
expect(screen.getAllByRole("columnheader").map((c) => c.textContent)).toEqual(["Rank", "Name", "Tier", "Points"]);
// viewer rank 72 not in rows → a last row with "72" and "You"
// hidden viewer → "Hidden" and the note
// each empty-state text above, one test each
// card: "Report name" for another member; not for isViewer; success shows "Report sent."; 409 shows "This name changed. Close the card and try again."
// page: tab links have the right href and aria-current
```

- [ ] **Step 2: See it fail.** Run `rtk npm --prefix web run test -- src/components/leaderboards src/app/leaderboard-page`. Expected: FAIL.
- [ ] **Step 3: Implement** the page and components.
- [ ] **Step 4: See it pass.** Run `rtk npm --prefix web run test`, `lint` and `build`. Expected: PASS.

### Task 14: Point notes in Coding Lab and report

**Covers:** R5, R29i, R46

**Files:**
- Modify: `web/src/lib/coding/types.ts`, `web/src/components/coding/coding-lab.tsx`, `web/src/lib/interviews/types.ts`, `web/src/components/interviews/report-view.tsx`
- Test: `web/src/components/coding/coding-lab.test.tsx`, `web/src/components/interviews/report-view.test.tsx`

**Interfaces:**
- Consumes: `signalPoints` from Tasks 3 and 4.
- Produces: `CodingAttemptView.signalPoints?: { earned: number; reason?: "solution_opened" | "already_earned" | null; newTier?: string | null } | null`; `InterviewReportView.signalPoints?: { earned: number; counted: boolean; newTier?: string | null } | null`.

Rules:
- Add to the reveal confirm box: "Opening the solution means this challenge can no longer earn Signal Points."
- Coding result: `earned > 0` → "+10 Signal Points". `reason === "solution_opened"` → "Points are not available for this challenge because you have already seen its reference solution."
- Report: counted → "This Interview counts for N Signal Points." Not counted → "This Interview did not add to your weekly points because three higher Interviews already count this week."
- With `newTier`, add "You reached {tier} on {Career Profile}."

- [ ] **Step 1: Write the failing tests** for each text above, and one for `signalPoints` null (no note).
- [ ] **Step 2: See it fail.** Run `rtk npm --prefix web run test -- src/components/coding src/components/interviews/report-view`. Expected: FAIL.
- [ ] **Step 3: Implement** the notes. Read the profile display name from the data the component already has.
- [ ] **Step 4: See it pass.** Run `rtk npm --prefix web run test`. Expected: PASS.

### Task 15: Dashboard rank card and Progress list

**Covers:** R29i, R45, R47, R48

**Files:**
- Create: `web/src/components/leaderboards/rank-card.tsx`, `web/src/components/progress/signal-points-list.tsx`
- Modify: `web/src/app/(app)/page.tsx`, `web/src/app/(app)/progress/page.tsx`
- Test: `web/src/components/leaderboards/rank-card.test.tsx`, `web/src/components/progress/signal-points-list.test.tsx`

**Interfaces:**
- Consumes: the board response for the Primary Career Profile (`window=week&level=all`), `getScoreEvents`.
- Produces: `<RankCard board={LeaderboardBoard | null} />`, `<SignalPointsList />`.

Rules:
- Rank card: this week's points, rank, "{points} points behind {name}", tier and a link to the board. No gap at rank 1. With 0 points: "No points this week", no rank. A hidden viewer also shows "Hidden". Render nothing for `no_member`, `not_selected` or null.
- List: heading "Signal Points", the line "A practice score.", rows with source ("Coding Lab pass" or "Interview"), Career Profile, points, date and "Counted" or "Not counted". **Show more** loads the next page. Empty: "No Signal Points yet." A load error shows "Signal Points could not load." with **Retry**.

- [ ] **Step 1: Write the failing tests** for each rule above.
- [ ] **Step 2: See it fail.** Run `rtk npm --prefix web run test -- src/components/leaderboards/rank-card src/components/progress`. Expected: FAIL.
- [ ] **Step 3: Implement** the components. Both pages must still render when the leaderboard call fails.
- [ ] **Step 4: See it pass.** Run `rtk npm --prefix web run test`, `lint` and `build`. Expected: PASS.

### Task 16: Documents and end-to-end test

**Covers:** R13, R22, R23

**Files:**
- Modify: `docs/PRODUCT_SPEC.md`, `docs/DECISION_LOG.md`, `docs/DATABASE_SCHEMA.md`, `docs/API_SPEC.md`, `docs/SECURITY_PRIVACY.md`, `GLOSSARY.md`
- Create: `docs/runbooks/leaderboard-name-reports.md`, `web/e2e/leaderboards.spec.ts`

Document changes:
- `PRODUCT_SPEC.md` §4: remove leaderboards from "Not included in MVP". Keep collaboration, answer sharing and roles there.
- `DECISION_LOG.md`: row D-134 with the owner decisions of the spec. `DATABASE_SCHEMA.md`: schema version 2.11 → 2.12, five tables, `users.google_name`.
- `API_SPEC.md`: the release 1 routes and the two `signalPoints` fields.
- `SECURITY_PRIVACY.md`: the public fields of R24, the cross-user board read, and the report write.
- `GLOSSARY.md`: **Signal Points** and **Player Tier**, both distinct from Mastery, Proficiency and Learning Activity.
**Ruling:** Task 16 also corrects `docs/API_SPEC.md`, `docs/SECURITY_PRIVACY.md` and `docs/PRODUCT_SPEC.md` where they say that the solution route writes nothing — since Task 3 it records the first open.

**Ruling:** Task 16 also updates `docs/database/schema.sql` with the Task 1 schema — earlier features kept that file current, and the Task 1 review found that no task names it.

- Runbook: this query, run read-only.

```sql
SELECT r.reported_name, m.public_id, count(*) AS reporters, max(r.created_at) AS last_report
FROM leaderboard_name_reports r
JOIN leaderboard_members m ON m.user_id = r.reported_user_id
GROUP BY r.reported_name, m.public_id
ORDER BY last_report DESC;
```

**Ruling:** also change the AI Consent version to `2026-12-24-leaderboards` in `docs/setup/foundation-setup.md`, `docs/AI_INTEGRATION.md`, `docs/PRODUCT_SPEC.md` and `docs/SECURITY_PRIVACY.md` — they give the old version as current, and a deploy that follows them would ask for the old notice.

- [ ] **Step 1: Write the failing test** `leaderboards.spec.ts`. Use `resetAppState` and `signIn` as the other specs do.

```ts
// 1. existing user (completeOnboardingViaApi with leaderboardNotice: false): dialog shows; Escape; reload → dialog shows again; Continue → gone after reload
// 2. /career-profiles/dotnet-backend-engineer/leaderboard: "No one has earned Signal Points on this profile this week." and the tabs
// 3. pass a Coding Lab challenge → "+10 Signal Points"; the board shows the row "You" with 10; Dashboard card shows 10
// 4. open the player card: no "Report name" on your own card
// 5. Settings: hide → board shows "You are hidden from leaderboards"
```

- [ ] **Step 2: Run it.** Start the API with `scripts/e2e-up.ps1`. Run `rtk npm --prefix web run e2e -- leaderboards`. Expected: PASS. Fix the product code if it fails.
- [ ] **Step 3: Write** the documents above.
- [ ] **Step 4: Check all.** Run `rtk dotnet test InterviewCoach.slnx`, `rtk npm --prefix web run test`, `lint`, `build` and `e2e`. Expected: PASS.
