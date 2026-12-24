# Leaderboards Release 2 (Social Features) Implementation Plan

**Status:** approved

**Spec:** docs/superpowers/specs/2026-12-24-leaderboards-design.md

> To execute or resume this plan, invoke /planning.

**Goal:** Members can cheer, follow, challenge and block other members from the leaderboards.

**Architecture:** Four new user-owned tables hold the social data. New services make each cross-user write with parameterized SQL, after `social:{userId}` advisory locks. The board and card reads hide blocked members and add the follow, kudos and challenge fields.

## Global Constraints

- Release 1 is deployed. Add only release 2 (spec R19, R31 to R42b, R49 to R51).
- Limits: 30 kudos for each sender each day (R33), 100 follows (R34), 5 open sent challenges (R41).
- A challenge is open for 7 days (R39). Completion gives each of the two users 5 points (R40).
- Only the first 3 `rival_bonus` events of each profile and Learning Activity Week count, by `earned_at` (R50).
- No response holds a `user_id` (R25). No response holds an email or Google name that the member did not choose (R24).
- The receiver must never learn who sent kudos (R32). A followed or blocked user is never told (R34, R42).
- The sender must never learn what the receiver passed or opened (R37, R39a).
- Do not add free text (R44). Do not add packages, AI calls or background jobs.
- Never log an email, a Google name, a Leaderboard Name, an answer or code.
- Each new route is under `/api/v1`, returns `Cache-Control: no-store`, needs antiforgery on writes, and writes no usage-ledger rows.
- Call the score "Signal Points" and a "practice score" (R48). Call a Player Tier a "tier", never a level (R29j).
- Members get no second consent notice. Do not change the AI Consent version.
- Read the guide in `web/node_modules/next/dist/docs/` before you write web code (`web/AGENTS.md`).
- Start each shell command with `rtk`. Integration tests need Docker.
- Lock order, to prevent deadlocks: `signal-points:{userId}`, then `leaderboard-member:{userId}`, then `social:{userId}` in ascending id order, then `users` rows, then other rows.

## Choices

1. An open challenge expires when a party hides, turns the profile switch off, or deselects the profile. Showing again does not restore it.
2. A kudos day is a Manila calendar day. **Take back kudos** deletes the row, so it frees one of the 30.
3. Block keeps the kudos already sent. A drop in the count would show who sent them (R32).
4. The Following filter shows each listed followed member, also below the top 50.
5. The gap to the next rank names only a member that the viewer can see.
6. "At most one challenge" (R41) means ever, for each sender, receiver and coding challenge.
7. The **Challenges** list shows all open received challenges, on each board page. The rank card counts all of them.
8. The API returns sent challenges, but the app shows no sent list. R38 asks only for the received list.
9. Block works on a hidden member. Unblock, Unfollow and kudos `DELETE` return 204 also when nothing matches.
10. A rival bonus write has its own savepoint (as R10). If it fails, the challenge stays open and the server logs the failure.
11. **Block** asks for confirmation on the card, because it removes follows.
12. The player card offers only challenges that the viewer passed and did not yet send to that member.
13. Settings shows the two lists also before the notice is confirmed, because follow and block need no member row (R49).
14. New status codes and copy:

    | Status | Code | Message |
    | --- | --- | --- |
    | 400 | `CANNOT_TARGET_SELF` | You cannot do this to yourself. |
    | 409 | `SENDER_NOT_VISIBLE` | Show yourself on this leaderboard to send kudos and challenges. |
    | 429 | `KUDOS_LIMIT` | You sent 30 kudos today. Try again tomorrow. |
    | 409 | `FOLLOW_LIMIT` | You follow 100 members. Unfollow a member to follow another. |
    | 400 | `CHALLENGE_NOT_PASSED` | Pass this challenge before you send it. |
    | 409 | `CHALLENGE_ALREADY_SENT` | You already sent this member this challenge. |
    | 409 | `CHALLENGE_LIMIT` | You have 5 open challenges. Wait for one to end. |
    | 404 | `CHALLENGE_NOT_FOUND` | This challenge is not open. Reload the page. |

    - Following filter, empty: "No one you follow has points in this view."
    - Block confirmation: "You will not see each other on leaderboards. You can unblock this member in Settings."
    - Challenge sent: "Challenge sent."
    - Settings lists, empty: "You have not blocked anyone." and "You do not follow anyone."
    - One sender: "1 person cheered you this week".
    - What's New title "Cheer, follow and challenge". Body: "On a leaderboard, open a player card to send kudos, follow a member or send a Coding Lab challenge. You can block a member at any time."
    - `/privacy` adds "and the number of kudos you received this week" to the public fields. It adds "A member that you challenge sees your Leaderboard Name and the challenge."
    - In the `DELETE /data` dialog, replace only "It also deletes your Signal Points." with "It also deletes your Signal Points, the kudos you sent, your follows, your blocks and your Rival Challenges." Keep the next sentence ("The app keeps …").
15. Follow of a member who is hidden on all profiles returns 404, as the player card does.
16. A repeat follow or repeat kudos returns 204.
17. A hidden member shows as "Hidden member" in the export and in the challenge lists (R51). A filed name report keeps its name.

## Review Focus

1. A blocks B: neither sees the other on a board or card, and B's kudos, follow and challenge return 404. Tests: Tasks 3, 4, 5 and 6.
2. A user challenges a receiver who opened the solution: the send succeeds, and the sender's data shows no reason. Test: Task 6.
3. A blocks a member who sent kudos: A's kudos count does not change. Test: Task 5.
4. A rival bonus write fails: the attempt and the `coding_pass` event are still saved. Test: Task 7.
5. Two parallel sends at 4 open challenges: exactly one succeeds. Test: Task 6.

---

### Task 1: Schema

**Covers:** R1, R2, R31, R34, R39, R42
**Risk:** high — schema

**Files:**
- Modify: `src/InterviewCoach.Domain/Leaderboards/LeaderboardEntities.cs`
- Modify: `src/InterviewCoach.Infrastructure/Persistence/Configurations/LeaderboardConfigurations.cs`, `src/InterviewCoach.Infrastructure/Persistence/AppDbContext.cs`
- Create: migration `AddLeaderboardSocial` in `src/InterviewCoach.Infrastructure/Persistence/Migrations/`
- Modify: `src/InterviewCoach.Api/Endpoints/TestResetEndpoints.cs`, `tests/InterviewCoach.IntegrationTests/Interviews/InterviewTestBase.cs`, `tests/InterviewCoach.IntegrationTests/Persistence/InitialMigrationTests.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Persistence/LeaderboardSocialMigrationTests.cs`

**Interfaces:**
- Produces: entities, all `IUserOwned`. `UserId` is the user who acts.

```csharp
LeaderboardKudos { Guid UserId /* giver_user_id */; Guid ReceiverUserId; string CareerProfileKey; DateOnly WeekStart; DateTimeOffset CreatedAt }
LeaderboardFollow { Guid UserId /* follower_user_id */; Guid FollowedUserId; DateTimeOffset CreatedAt }
LeaderboardBlock { Guid UserId /* blocker_user_id */; Guid BlockedUserId; DateTimeOffset CreatedAt }
RivalChallenge { Guid Id; Guid UserId /* sender_user_id */; Guid ReceiverUserId; string CareerProfileKey; string ChallengeKey;
  string Status; DateTimeOffset CreatedAt; DateTimeOffset ExpiresAt; DateTimeOffset? ResolvedAt }
```
- Produces: `DbSet`s `LeaderboardKudos`, `LeaderboardFollows`, `LeaderboardBlocks`, `RivalChallenges`.

| Table | Key and constraints |
| --- | --- |
| `leaderboard_kudos` | PK `(giver_user_id, receiver_user_id, career_profile_key, week_start)`. Index `(receiver_user_id, career_profile_key, week_start)`. Index `(giver_user_id, created_at)`. |
| `leaderboard_follows` | PK `(follower_user_id, followed_user_id)`. |
| `leaderboard_blocks` | PK `(blocker_user_id, blocked_user_id)`. Index `(blocked_user_id)`. |
| `rival_challenges` | PK `id`. Unique `ux_rival_challenges_once` `(sender_user_id, receiver_user_id, challenge_key)`. Index `(receiver_user_id, status)`. Check `ck_rival_challenges_status` in `open`, `completed`, `declined`, `expired`. |

Each second-user column is a cascading FK to `users`. Map each `UserId` column as `LeaderboardNameReport` does. Change `ck_score_events_source` to `coding_pass`, `interview_report`, `rival_bonus`. `ck_score_events_interview` needs no change.

The `Down` method must delete `rival_bonus` rows before it restores the old check:

```sql
DELETE FROM score_events WHERE source = 'rival_bonus';
```

- [x] **Step 1: Write the failing test** `LeaderboardSocialMigrationTests`. Follow `LeaderboardsMigrationTests`.

```csharp
// one fact each:
Creates_the_four_tables();
Duplicate_kudos_for_the_same_week_throws("23505");
Duplicate_challenge_for_the_same_pair_and_key_throws("23505");
Unknown_challenge_status_throws("23514");
Rival_bonus_score_event_without_interview_saves();
Deleting_either_user_deletes_the_rows_in_all_four_tables();
Migrating_down_with_a_rival_bonus_row_succeeds();   // target "20261224094010_AddLeaderboards"
```

Add the four table names to the sorted list in `InitialMigrationTests.Creates_exactly_expected_tables`.

- [x] **Step 2: See it fail.** Run `rtk proxy dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*LeaderboardSocialMigrationTests"`. Expected: FAIL, the types do not exist.
- [x] **Step 3: Implement.** Run `rtk dotnet ef migrations add AddLeaderboardSocial --project src/InterviewCoach.Infrastructure --startup-project src/InterviewCoach.Api`. Add the four tables to the `TRUNCATE` list and to `InterviewTestBase.InitializeAsync`.
- [x] **Step 4: See it pass.** Run the same command, then with `"*InitialMigrationTests"`, `"*LeaderboardsMigrationTests"` and `"*TestResetEndpointTests"`. Expected: PASS.

### Task 2: Rival bonus counting

**Covers:** R2, R15, R40, R50

**Files:**
- Modify: `src/InterviewCoach.Application/Leaderboards/LeaderboardRules.cs`
- Modify: `src/InterviewCoach.Infrastructure/Leaderboards/LeaderboardReadService.cs` (`RankAsync` SQL)
- Test: `tests/InterviewCoach.UnitTests/Leaderboards/LeaderboardRulesTests.cs`, `tests/InterviewCoach.IntegrationTests/Leaderboards/BoardTests.cs`

**Interfaces:**
- Produces: `ScoreSources.RivalBonus = "rival_bonus"`, `LeaderboardRules.RivalBonusPoints = 5`, `LeaderboardRules.CountedRivalBonusesPerWeek = 3`.

`CountedIds` takes the first 3 `rival_bonus` events of each week, ordered by `EarnedAt`, then `Id`. The SQL uses the same order:

```sql
row_number() OVER (PARTITION BY e.user_id, e.source, e.week_start
  ORDER BY CASE WHEN e.source = 'interview_report' THEN e.points END DESC, e.earned_at, e.id) AS n
...
WHERE source NOT IN ('interview_report', 'rival_bonus') OR n <= 3
```

- [x] **Step 1: Write the failing tests.**

```csharp
// unit: four rival_bonus events in one week, one more in the next week
Assert.Equal(20, LeaderboardRules.Total(events, null, null).Points);   // 3 + 1, times 5
Assert.DoesNotContain(fourthByEarnedAt.Id, LeaderboardRules.CountedIds(events));
Assert.Equal(0, LeaderboardRules.Total(events, null, "senior").Points); // R15
// integration: seed four rival_bonus events this week for one member
Assert.Equal(15, board.GetProperty("rows")[0].GetProperty("points").GetInt32());
```

- [x] **Step 2: See it fail.** Run `rtk proxy dotnet test --project tests/InterviewCoach.UnitTests --filter-class "*LeaderboardRulesTests"`. Expected: FAIL, `RivalBonus` does not exist.
- [x] **Step 3: Implement** the rule and the SQL.
- [x] **Step 4: See it pass.** Run the same command, then `rtk proxy dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*BoardTests"`. Expected: PASS.

### Task 3: Follow, block and the Settings lists

**Covers:** R25, R34, R35, R42, R42a, R42b
**Risk:** high — cross-user writes and privacy

**Files:**
- Create: `src/InterviewCoach.Infrastructure/Leaderboards/SocialLocks.cs`, `SocialService.cs`
- Modify: `src/InterviewCoach.Infrastructure/Leaderboards/LeaderboardReadService.cs`, `LeaderboardMemberService.cs`
- Modify: `src/InterviewCoach.Application/Leaderboards/LeaderboardContracts.cs`, `LeaderboardRules.cs`
- Modify: `src/InterviewCoach.Api/Endpoints/LeaderboardEndpoints.cs`, `src/InterviewCoach.Api/Program.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Leaderboards/SocialTests.cs`

**Interfaces:**
- Produces:

```csharp
public sealed record MemberRef(Guid MemberId, string Name);
// LeaderboardMeView gains, last: IReadOnlyList<MemberRef> Blocked, IReadOnlyList<MemberRef> Following
public const int LeaderboardRules.MaxFollows = 100;

internal static class SocialLocks
{
    // pg_advisory_xact_lock on "social:{userId}".
    public static Task LockAsync(AppDbContext db, Guid userId, CancellationToken ct);
    // Finds the member of publicId. Takes both advisory locks in ascending id order, then
    // FOR KEY SHARE on both users rows, then reads the member again. Null when there is no member.
    public static Task<LeaderboardMember?> LockPairAsync(AppDbContext db, Guid publicId, CancellationToken ct);
}

// LeaderboardReadService
public Task<HashSet<Guid>> BlockedPairsAsync(Guid userId, CancellationToken ct);  // blocked by userId, or blocking userId
// One query. Name is "Hidden member" when the member has no profile that shows them (R21).
// A user without a member row has no entry. Callers show "Hidden member" and Guid.Empty.
public Task<Dictionary<Guid, MemberRef>> OtherMembersAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct);

public sealed class SocialService(AppDbContext db, LeaderboardReadService reads, TimeProvider clock)
{
    public Task<DocumentOutcome<bool>> FollowAsync(Guid publicId, CancellationToken ct);
    public Task UnfollowAsync(Guid publicId, CancellationToken ct);
    public Task<DocumentOutcome<bool>> BlockAsync(Guid publicId, CancellationToken ct);
    public Task UnblockAsync(Guid publicId, CancellationToken ct);
}
```
- Routes: `PUT` / `DELETE /api/v1/leaderboard-members/{publicId:guid}/follow` and `/block`. Success is 204.

Follow needs a member that the viewer can see: visible on at least one profile and not in `BlockedPairsAsync`. If not, return 404 `MEMBER_NOT_FOUND`. A repeat follow returns 204. Follow or Block of the caller's own member returns 400 `CANNOT_TARGET_SELF`. Block needs only a member row of another user. In one transaction, Block inserts the row, deletes follows in both directions, and sets open challenges between the two to `expired`. Unfollow and Unblock delete only the caller's row.

- [x] **Step 1: Write the failing tests** `SocialTests : LeaderboardTestData`.

```csharp
Follow_then_read_me_lists_the_member();                 // following[0] = { memberId, name }
Followed_member_sees_nothing();                         // their /leaderboard/me: following empty, blocked empty
Follow_of_self_returns_400("CANNOT_TARGET_SELF");
Block_of_self_returns_400("CANNOT_TARGET_SELF");
Follow_of_hidden_or_unknown_member_returns_404("MEMBER_NOT_FOUND");
The_101st_follow_returns_409("FOLLOW_LIMIT");
Block_removes_follows_in_both_directions_and_expires_open_challenges();  // seed a RivalChallenge row
Blocked_member_cannot_follow_the_blocker_404();
Unblock_and_unfollow_of_a_hidden_member_return_204_and_remove_the_row();
Hidden_followed_member_is_listed_as("Hidden member");
Unblock_of_another_users_block_leaves_it();             // isolation
Me_response_holds_no_user_id_and_no_email();
Follow_without_antiforgery_token_returns_400();
```

- [x] **Step 2: See it fail.** Run `rtk proxy dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*SocialTests"`. Expected: FAIL with 404 for the routes.
- [x] **Step 3: Implement.** Register `SocialService` beside `LeaderboardReadService` in `Program.cs`.
- [x] **Step 4: See it pass.** Run the same command, then with `"*MembershipTests"`. Expected: PASS.

### Task 4: Kudos

**Covers:** R31, R32, R33, R49
**Risk:** high — cross-user writes

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Leaderboards/SocialService.cs`, `src/InterviewCoach.Application/Leaderboards/LeaderboardRules.cs`, `src/InterviewCoach.Api/Endpoints/LeaderboardEndpoints.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Leaderboards/KudosTests.cs`

**Interfaces:**
- Consumes: `SocialLocks.LockPairAsync`, `LeaderboardReadService.BlockedPairsAsync`, `ProfilesOfAsync(member, own: false, ct)`.
- Produces: `LeaderboardRules.KudosPerDay = 30`, and:

```csharp
public Task<DocumentOutcome<bool>> SendKudosAsync(Guid publicId, string profileKey, CancellationToken ct);
public Task TakeBackKudosAsync(Guid publicId, string profileKey, CancellationToken ct);
```
- Routes: `POST` / `DELETE /api/v1/leaderboard-members/{publicId:guid}/kudos?profile={key}`. Success is 204. A missing `profile`, or another query key, returns 400 `INVALID_QUERY`.

`POST` checks in this order:

1. Unknown member: 404 `MEMBER_NOT_FOUND`.
2. Own member: 400 `CANNOT_TARGET_SELF`.
3. Blocked pair, or the receiver is not visible on `profile`: 404 `MEMBER_NOT_FOUND`.
4. The sender is not visible on `profile`: 409 `SENDER_NOT_VISIBLE`.
5. The row for this week exists: 204.
6. The sender created 30 rows since Manila midnight: 429 `KUDOS_LIMIT`.
7. Insert the row.

`DELETE` removes only the caller's row for the current week.

- [x] **Step 1: Write the failing tests** `KudosTests : LeaderboardTestData`.

```csharp
Send_twice_stores_one_row();
Kudos_earn_no_points();                                  // score_events count stays 0
Sender_hidden_on_the_profile_gets_409("SENDER_NOT_VISIBLE");
Sender_without_member_row_gets_409("SENDER_NOT_VISIBLE");
Receiver_hidden_on_the_profile_gets_404("MEMBER_NOT_FOUND");
Blocked_pair_gets_404_in_both_directions();
The_31st_kudos_of_a_Manila_day_returns_429("KUDOS_LIMIT");  // seed 30 rows; a row from yesterday does not count
Take_back_removes_only_the_own_row_and_returns_204_twice();
```

- [x] **Step 2: See it fail.** Run `rtk proxy dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*KudosTests"`. Expected: FAIL with 404 for the route.
- [x] **Step 3: Implement.** Compute Manila midnight with `ProgressActivityRules.ManilaOffset`.
- [x] **Step 4: See it pass.** Run the same command. Expected: PASS.

### Task 5: Board and player card reads

**Covers:** R16, R19, R24, R27, R36, R42
**Risk:** high — privacy of cross-user reads

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Leaderboards/LeaderboardReadService.cs`
- Modify: `src/InterviewCoach.Application/Leaderboards/LeaderboardContracts.cs`
- Modify: `src/InterviewCoach.Api/Endpoints/LeaderboardEndpoints.cs` (`ReadBoard`)
- Test: `tests/InterviewCoach.IntegrationTests/Leaderboards/SocialBoardTests.cs`

**Interfaces:**
- Consumes: `BlockedPairsAsync`, the `LeaderboardKudos` and `LeaderboardFollows` sets.
- Produces:

```csharp
BoardAsync(string profileKey, string window, string level, string filter, CancellationToken ct)  // filter: all|following
// LeaderboardRowView gains, last: int Kudos          (kudos of this week on this profile)
// MemberCardView gains, last: bool Following
// MemberCardProfile gains, last: int Kudos, bool KudosSent
```

Rank all listed members first. Then remove blocked members from the rows and from `nextAbove`. For `filter=following`, keep the followed members and the viewer, without the limit of 50. `ReadBoard` accepts the query key `filter` with `all` or `following`. A card of a blocked pair returns 404 `MEMBER_NOT_FOUND`. The own card has `Following` false and `KudosSent` false.

**Ruling:** `NameReportService` also returns 404 for a blocked pair — the report is a player card action, and the review found it open.

- [x] **Step 1: Write the failing tests** `SocialBoardTests : LeaderboardTestData`.

```csharp
// members A(30) B(20) C(10); viewer D(5)
Block_hides_each_from_the_other_on_board_and_card();     // both directions
Blocked_member_keeps_their_rank_so_numbers_skip();       // viewer blocks B: ranks 1, 3, 4
NextAbove_skips_a_blocked_member();                      // viewer D blocks C: nextAbove.name = B
Following_filter_shows_viewer_and_followed_with_board_ranks();  // follow C: ranks 3, 4
Following_filter_shows_a_followed_member_below_rank_50();
Rows_and_card_show_kudos_of_this_week_only();
Kudos_count_stays_after_a_block();
Card_shows_Following_and_KudosSent_for_the_viewer();
Unknown_filter_value_returns_400("INVALID_QUERY");
Board_and_card_hold_no_user_id_email_or_google_name();
```

- [x] **Step 2: See it fail.** Run `rtk proxy dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*SocialBoardTests"`. Expected: FAIL, `kudos` is missing.
- [x] **Step 3: Implement.** Read kudos counts with one grouped query on the profile and week.
- [x] **Step 4: See it pass.** Run the same command, then with `"*BoardTests"` and `"*NameReportTests"`. Expected: PASS.

### Task 6: Rival Challenges

**Covers:** R27, R37, R38, R39, R39a, R41, R45, R49, R51
**Risk:** high — cross-user writes, concurrency and privacy

**Files:**
- Create: `src/InterviewCoach.Infrastructure/Leaderboards/RivalChallengeService.cs`
- Create: `src/InterviewCoach.Api/Endpoints/RivalChallengeEndpoints.cs`
- Modify: `LeaderboardReadService.cs`, `LeaderboardMemberService.cs`, `src/InterviewCoach.Infrastructure/CareerProfiles/CareerProfileSelectionService.cs`
- Modify: `LeaderboardContracts.cs`, `LeaderboardRules.cs`, `src/InterviewCoach.Api/Program.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Leaderboards/RivalChallengeTests.cs`, `LeaderboardTestData.cs`

**Interfaces:**
- Consumes: `SocialLocks`, `BlockedPairsAsync`, `OtherMembersAsync`, `CodingChallengeCatalog.Find(key)`.
- Produces: `LeaderboardRules.MaxOpenChallenges = 5`, `LeaderboardRules.ChallengeLifetime = TimeSpan.FromDays(7)`, and:

```csharp
public sealed record ChallengeOption(string Key, string Title);
public sealed record RivalChallengeInput(Guid MemberId, string? ProfileKey, string? ChallengeKey);
public sealed record ReceivedChallenge(Guid Id, string From, string ProfileName, string ChallengeKey, string ChallengeTitle,
    DateTimeOffset ExpiresAt, string? CannotCount);   // null|already_passed|solution_opened
public sealed record SentChallenge(Guid Id, string To, string ProfileName, string ChallengeTitle, string Status, DateTimeOffset ExpiresAt);
public sealed record RivalChallengesView(IReadOnlyList<ReceivedChallenge> Received, IReadOnlyList<SentChallenge> Sent);
// MemberCardProfile gains, last: IReadOnlyList<ChallengeOption> Challenges
// LeaderboardViewerView gains, last: int OpenChallenges

public sealed class RivalChallengeService(AppDbContext db, LeaderboardReadService reads, TimeProvider clock)
{
    public Task<RivalChallengesView> ListAsync(CancellationToken ct);
    public Task<DocumentOutcome<bool>> SendAsync(RivalChallengeInput input, CancellationToken ct);
    public Task<DocumentOutcome<bool>> DeclineAsync(Guid id, CancellationToken ct);
    // Expires each open challenge of userId whose profile no longer shows userId (R21).
    internal static Task ExpireHiddenAsync(AppDbContext db, Guid userId, DateTimeOffset now, CancellationToken ct);
}
```
- Routes: `GET` / `POST /api/v1/rival-challenges`, `POST /api/v1/rival-challenges/{id:guid}/decline`. Writes return 204.

`SendAsync` checks in this order:

1. Unknown member: 404 `MEMBER_NOT_FOUND`.
2. Own member: 400 `CANNOT_TARGET_SELF`.
3. Blocked pair, or the receiver is not visible on the profile: 404 `MEMBER_NOT_FOUND`.
4. The sender is not visible on the profile: 409 `SENDER_NOT_VISIBLE`.
5. The challenge is not of the profile, or the sender has no `coding_pass` event for it: 400 `CHALLENGE_NOT_PASSED`.
6. A row for (sender, receiver, challenge) exists in any status: 409 `CHALLENGE_ALREADY_SENT`.
7. The sender has 5 rows with `open` and `ExpiresAt > now`: 409 `CHALLENGE_LIMIT`.
8. Insert with `ExpiresAt = now + 7 days`.

Do not check what the receiver passed or opened. A row with `open` and `ExpiresAt <= now` reads as `expired`. `Received` holds only open rows. `Sent` holds each row, newest first. `CannotCount` is `already_passed` when the receiver has the `coding_pass` event, else `solution_opened` when a view row exists. A name of a blocked pair is "Hidden member". So is the name of a hidden member (R51). Decline works only for the receiver on an open row; else 404 `CHALLENGE_NOT_FOUND`.

`LeaderboardMemberService.UpdateAsync` must call `SocialLocks.LockAsync` after its `leaderboard-member` lock and before `FOR UPDATE`. It calls `ExpireHiddenAsync` after it saves. `CareerProfileSelectionService` must do the same in its transaction.

- [x] **Step 1: Write the failing tests** `RivalChallengeTests : LeaderboardTestData`. Add `SeedPassAsync(Guid userId, string challengeKey)` to `LeaderboardTestData`.

```csharp
Send_shows_in_receivers_list_with_title_and_from_name();
Send_to_a_receiver_who_passed_or_opened_succeeds_and_sent_item_has_no_reason();
Receiver_sees_CannotCount("already_passed");  Receiver_sees_CannotCount("solution_opened");
Send_without_own_pass_returns_400("CHALLENGE_NOT_PASSED");
Send_twice_returns_409("CHALLENGE_ALREADY_SENT");
The_sixth_open_challenge_returns_409("CHALLENGE_LIMIT");
Two_parallel_sends_at_four_open_give_one_204_and_one_409();
Sender_not_visible_returns_409("SENDER_NOT_VISIBLE");  Blocked_receiver_returns_404();
Send_to_a_hidden_receiver_returns_404("MEMBER_NOT_FOUND");
After_seven_days_the_challenge_reads_expired_and_leaves_Received();
Decline_sets_declined_and_a_second_decline_returns_404("CHALLENGE_NOT_FOUND");
Decline_by_sender_or_third_user_returns_404();
Hiding_all_boards_expires_the_challenge_and_showing_again_keeps_it_expired();
Profile_switch_off_expires_it();  Deselecting_the_profile_expires_it();
Card_offers_passed_challenges_not_yet_sent_to_that_member();
Board_viewer_has_OpenChallenges(2);
Responses_hold_no_user_id_email_or_google_name();
Sent_item_of_a_hidden_receiver_is_named("Hidden member");
```

- [x] **Step 2: See it fail.** Run `rtk proxy dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*RivalChallengeTests"`. Expected: FAIL with 404 for the routes.
- [x] **Step 3: Implement.** Register the service and call `RivalChallengeEndpoints.Map(app)`. Reuse the `Group` helper of `LeaderboardEndpoints` (make it `internal`).
- [x] **Step 4: See it pass.** Run the same command, then with `"*SocialBoardTests"`, `"*MembershipTests"`, `"*MultiUserFeatureTests"` and `"*TenantIsolationTests"`. Expected: PASS.

### Task 7: Challenge completion and the rival bonus

**Covers:** R1, R10, R39, R40
**Risk:** high — concurrency and persisted points

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Leaderboards/ScoreEventWriter.cs`, `src/InterviewCoach.Infrastructure/Coding/CodingAttemptService.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Leaderboards/RivalCompletionTests.cs`

**Interfaces:**
- Produces:

```csharp
// now returns true when it inserted a row
public Task<bool> TryRecordAsync(IDbContextTransaction transaction, ScoreEvent scoreEvent, CancellationToken ct);
public Task CompleteRivalChallengesAsync(IDbContextTransaction transaction, CodingAttempt attempt, CancellationToken ct);
```

`CodingAttemptService` calls `CompleteRivalChallengesAsync` only when `TryRecordAsync` returns true. The method works inside savepoint `rival_challenge`:

1. Match rows: `receiver_user_id` is the attempt's user, the profile and challenge key match, `status = 'open'`, `created_at <= attempt.CreatedAt < expires_at`.
2. Lock the sender `users` rows of the matches with `ORDER BY id FOR KEY SHARE`, so that account deletion cannot deadlock.
3. Set the matches to `completed` with `resolved_at = attempt.CreatedAt`, and return their ids and senders.
4. For each, insert one `rival_bonus` event for the sender and one for the receiver: source key = challenge row id, 5 points, week and `earned_at` of the attempt, `ON CONFLICT ... DO NOTHING`.

On `DbException`, roll back to the savepoint and log only `SqlState`.

- [x] **Step 1: Write the failing tests** `RivalCompletionTests : LeaderboardTestData`. Submit a real passing attempt, as `CodingPointsTests` does.

```csharp
Passing_completes_the_challenge_and_gives_both_users_5_points();
Two_senders_of_one_challenge_both_complete();            // receiver: 2 bonus events
Receiver_who_opened_the_solution_cannot_complete();      // status stays open, no rival_bonus
Receiver_who_already_passed_cannot_complete();
Declined_or_expired_challenge_does_not_complete();
A_second_passing_attempt_adds_no_bonus();
Sender_points_show_on_the_board_and_in_score_events();   // source "rival_bonus"
Failed_bonus_write_keeps_the_attempt_and_the_coding_pass_event();
```

For the last test, add a trigger that raises on a `rival_bonus` insert. Drop it at the end of the test.

- [x] **Step 2: See it fail.** Run `rtk proxy dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*RivalCompletionTests"`. Expected: FAIL, the challenge stays `open`.
- [x] **Step 3: Implement** both signatures.
- [x] **Step 4: See it pass.** Run the same command, then with `"*CodingPointsTests"` and `"*InterviewPointsTests"`. Expected: PASS.

### Task 8: Account data

**Covers:** R11, R42a, R51
**Risk:** high — deletion and export of user data

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Deletion/DeletionService.cs`, `src/InterviewCoach.Infrastructure/Users/AccountExportService.cs`, `scripts/replay-tombstones.mjs`
- Test: `tests/InterviewCoach.IntegrationTests/Leaderboards/LeaderboardDataTests.cs`, `scripts/replay-tombstones.test.mjs`

**Interfaces:**
- Consumes: `SocialLocks.LockAsync`, `OtherMembersAsync`.
- Produces: export keys `leaderboardKudosSent`, `leaderboardFollows`, `leaderboardBlocks`, `rivalChallenges`.

Do not change `leaderboardNameReports`: a report keeps the name that the reporter filed (R51).

Export items:

- Kudos sent: `careerProfileKey`, `weekStart`, `createdAt`, `name`.
- Follows and blocks: `createdAt`, `name`.
- Challenges: `direction` (`sent` or `received`), `name`, `careerProfileKey`, `challengeKey`, `status`, `createdAt`, `expiresAt`, `resolvedAt`.

In the export, add the four keys after `leaderboardNameReports` and before `usageLedger`. Update the key order assertion in `LeaderboardDataTests` to match.

`name` is the other member's name from `OtherMembersAsync`. A received challenge of a blocked pair has the name "Hidden member".

**Ruling:** every kudos and challenge of a blocked pair has the name "Hidden member", not only a received challenge — a real name on a sent one tells the user about the block (R42). The export also reads an open challenge past its time as `expired` (R39).

`DeleteAllAsync` takes `SocialLocks.LockAsync` after the `signal-points` lock. It deletes challenges (sent and received), kudos sent, follows and blocks. The challenge delete must run **before** the Score Event delete, so that a completion in progress cannot leave a bonus. It keeps kudos received, follows of the user and blocks against the user. `buildAllResetSql` deletes the same rows in the same order. Account deletion needs no code: the cascades cover it.

- [x] **Step 1: Write the failing tests.** Add to `LeaderboardDataTests`:

```csharp
Export_holds_kudos_sent_follows_blocks_and_challenges_without_user_ids();
Export_does_not_hold_kudos_received();
Export_names_a_hidden_member("Hidden member");
Delete_data_removes_own_social_rows_and_keeps_rows_of_others();
Delete_account_removes_the_user_from_others_lists();
```

In `replay-tombstones.test.mjs`, assert that the `all` SQL deletes from the four tables, and that `rival_challenges` comes before `score_events`.

- [x] **Step 2: See it fail.** Run `rtk proxy dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*LeaderboardDataTests"` and `rtk node --test scripts/replay-tombstones.test.mjs`. Expected: FAIL.
- [x] **Step 3: Implement** the three changes.
- [x] **Step 4: See it pass.** Run both commands again. Expected: PASS.

### Task 9: Player card actions

**Covers:** R30, R31, R34, R37, R42, R49

**Files:**
- Modify: `web/src/lib/leaderboards/types.ts`, `api.ts`, `test-data.ts`
- Modify: `web/src/components/leaderboards/player-card.tsx`, `board-table.tsx`
- Test: `web/src/components/leaderboards/player-card.test.tsx`, `board-table.test.tsx`, `web/src/app/leaderboard-page.test.tsx`

**Interfaces:**
- Produces: `types.ts` mirrors the new contract fields. Make each new response field optional, so an older API does not break a page.
- Produces: `api.ts` functions `sendKudos(memberId, profileKey)`, `takeBackKudos(memberId, profileKey)`, `follow(memberId)`, `unfollow(memberId)`, `block(memberId)`, `unblock(memberId)`, `sendChallenge(memberId, profileKey, challengeKey)`, `declineChallenge(id)`.
- Produces: `PlayerCard({ memberId, onClose, onChanged })`. `BoardTable` passes `router.refresh` as `onChanged`.

Card layout, only when `!card.isViewer`:

- Each profile section: **Send kudos** or **Take back kudos**. A labelled challenge `select` and **Challenge**, only when `challenges` has items.
- Card foot: **Follow** or **Unfollow**, **Block**, **Report name**.
- **Block** shows the confirmation text and **Block member**. After success, close the card.

Each profile section also shows "Kudos this week" with the count. After an action, load the card again and call `onChanged`. Show API errors with `userMessage`. Disable the buttons while a request runs.

- [x] **Step 1: Write the failing tests.**

```tsx
it("offers no actions on your own card");
it("sends kudos and shows Take back kudos");           // sendKudos called with ("m-1", "dotnet-backend-engineer")
it("shows the SENDER_NOT_VISIBLE message");            // exact spec text
it("sends the chosen challenge and shows Challenge sent.");
it("asks before it blocks, then closes the card");
it("toggles Follow and Unfollow");
```

- [x] **Step 2: See it fail.** Run `rtk npm --prefix web run test -- src/components/leaderboards`. Expected: FAIL.
- [x] **Step 3: Implement.** Add `useRouter` to the `next/navigation` mock in the board-table and leaderboard page tests.
- [x] **Step 4: See it pass.** Run `rtk npm --prefix web run test -- src/components/leaderboards src/app/leaderboard-page`. Expected: PASS.

### Task 10: Board page, Challenges list, rank card and Progress

**Covers:** R16, R19, R31, R38, R39a, R45, R47

**Files:**
- Create: `web/src/components/leaderboards/challenge-list.tsx`, `challenge-list.test.tsx`
- Modify: `web/src/app/(app)/career-profiles/[profileKey]/leaderboard/page.tsx`, `web/src/components/leaderboards/board-table.tsx`, `rank-card.tsx`, `web/src/components/progress/signal-points-list.tsx`
- Test: `web/src/app/leaderboard-page.test.tsx`, the rank card and Signal Points list tests

**Interfaces:**
- Consumes: `RivalChallengesView` types, `declineChallenge`, `codingChallengeHref(challengeKey)`.
- Produces: `ChallengeList({ challenges })`, `BoardTable({ board, following })`.

- With `following`, show the Following empty text when no row except the viewer's exists. Do not show the normal empty text.
- The page adds tabs labelled "Members": **All members** and **Following**. The page query parameter is `filter=following`, and the page sends it to the API only for Following. All three tab rows and the **Retry** link keep `window`, `level` and `filter`.
- The page reads `GET /api/v1/rival-challenges` on the server. If the read fails, show no list.
- The **Challenges** list shows "{from} challenged you to pass {title}.", the profile name, **Open in Coding Lab** and **Decline**.
- With `cannotCount`, show the R39a text and **Decline** only.
- The table adds a **Kudos** column between **Tier** and **Points**, so **Points** stays last. The viewer's row adds "{N} people cheered you this week" when N is 1 or more.
- The rank card adds the same text, and "{N} open challenges" ("1 open challenge") when N is 1 or more.
- The Progress list labels `rival_bonus` as "Rival Challenge bonus".

- [x] **Step 1: Write the failing tests.**

```tsx
it("asks the API for filter=following and marks the tab");
it("shows the Following empty text");
it("lists a challenge with its Coding Lab link and declines it");
it("shows the reason and no link when the challenge cannot count");
it("shows kudos in the row and the rank card");       // "1 person cheered you this week"
it("labels a rival_bonus event Rival Challenge bonus");
```

- [x] **Step 2: See it fail.** Run `rtk npm --prefix web run test -- src/components/leaderboards src/components/progress src/app/leaderboard-page`. Expected: FAIL.
- [x] **Step 3: Implement.** Call `router.refresh()` after a decline.
- [x] **Step 4: See it pass.** Run the same command. Expected: PASS.

### Task 11: Settings lists and copy

**Covers:** R22a, R24, R42a, R42b

**Files:**
- Modify: `web/src/components/settings/leaderboards-section.tsx`, `web/src/app/privacy/page.tsx`, `web/src/components/deletion/delete-all-data.tsx`, `web/src/lib/whats-new/updates.ts`
- Test: the `leaderboards-section`, `privacy` and `delete-all-data` tests, `web/src/lib/whats-new/updates.test.ts`

**Interfaces:**
- Consumes: `LeaderboardMe.blocked`, `LeaderboardMe.following`, `unblock`, `unfollow`.

Add **Blocked members** (each with **Unblock**) and **Following** (each with **Unfollow**) below the form and below the notice. Remove a row from the screen after its request succeeds. Each button has an accessible name with the member name. Use the copy of Choice 14. The What's New entry is first, with id `2026-12-rivals`, `publishedAt` the build time in UTC, and link `/career-profiles` ("Open Career Profiles").

- [x] **Step 1: Write the failing tests.**

```tsx
it("lists blocked and followed members and removes one on Unblock");
it("shows the lists before the notice is confirmed");
// privacy: "the number of kudos you received this week"; dialog: "your follows, your blocks and your Rival Challenges"
// updates: updates[0].id === "2026-12-rivals"
```

In `delete-all-data.test.tsx`, the expected string holds two sentences. Change only the first, as Choice 14 says.

- [x] **Step 2: See it fail.** Run `rtk npm --prefix web run test -- src/components/settings src/components/deletion src/app/privacy src/lib/whats-new`. Expected: FAIL.
- [x] **Step 3: Implement** the lists and the copy.
- [x] **Step 4: See it pass.** Run the same command. Expected: PASS.

### Task 12: Documents and browser test

**Covers:** R19, R31, R37, R42a

**Files:**
- Modify: `docs/PRODUCT_SPEC.md`, `docs/SECURITY_PRIVACY.md`, `docs/API_SPEC.md`, `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, `docs/DECISION_LOG.md`, `docs/DESIGN_SYSTEM.md`, `GLOSSARY.md`, `web/e2e/leaderboards.spec.ts`

- [ ] **Step 1: Update the documents.**
  - `PRODUCT_SPEC.md` §4: remove the social features of R31 to R42b from "Not included in MVP".
  - `SECURITY_PRIVACY.md`: record the cross-user writes, the kudos count and the other member's name in exports.
  - `API_SPEC.md`: the routes, fields and error codes of Tasks 3 to 6.
  - `DATABASE_SCHEMA.md` and `schema.sql`: the four tables and the `rival_bonus` source. Set schema version 2.13.
  - `DECISION_LOG.md`: add one row with the next free `D-` number.
  - `GLOSSARY.md`: add **Kudos**, **Follow**, **Block** and **Rival Challenge**.
  - `DESIGN_SYSTEM.md`: the card actions and the Challenges list.
- [ ] **Step 2: Write the browser test** `two members can follow, cheer, challenge and block`. The second user is a new context with the header `X-Test-Email: rival@example.test`.

```ts
// 1. The first user passes "distinct-in-order". The second user joins and passes another .NET challenge.
// 2. The second user opens the first user's card, follows and sends kudos.
// 3. The first user sees "1 person cheered you this week".
// 4. The first user sends "distinct-in-order" from the second user's card.
// 5. The second user sees "challenged you to pass Distinct values in order." and passes it.
// 6. The first user's row shows 15 points.
// 7. The first user blocks the second user. The second row is gone. Settings shows Unblock.
```

- [ ] **Step 3: Run it.** Start the API with `scripts/e2e-up.ps1`. Run `rtk npm --prefix web run e2e -- leaderboards`. Expected: PASS. Fix the product code if it fails.
- [ ] **Step 4: Check the web build.** Run `rtk npm --prefix web run lint` and `rtk npm --prefix web run build`. Expected: PASS.
