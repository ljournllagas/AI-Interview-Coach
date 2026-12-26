# Signal Points, Career Profile leaderboards and social features

**Tier:** Full · **Status:** built · **Branch:** feat/leaderboards-release-2 (from main)

## Goal

Today each user practises alone. No user can see anything about another user.
The owner wants each user to earn a score, and wants a leaderboard for each Career Profile, so that users who chose the same career path can inspire and challenge each other.

This spec adds:

- **Signal Points:** a practice score that only server-graded results earn.
- **Leaderboards:** one board for each Career Profile, with a weekly window and an all-time window, and a tab for each Target Level.
- **Social features:** a player card, kudos, follows, Rival Challenges, block and report.

Success for release 1: a user who confirms the leaderboard notice appears, once they have points, on the board of each Selected Career Profile. Coding Lab passes and Interview Mode reports earn the points. A user can leave any board at any time, and is removed from it at once.

Success for release 2: a user can cheer, follow and challenge other users on the same profile.

## Releases

| Release | Contents |
| --- | --- |
| 1 | Signal Points, boards, level tabs, membership, names, tiers, the player card with **Report name**, the Dashboard rank card, the Progress list. |
| 2 | Kudos, follows and the Following filter, Rival Challenges and the `rival_bonus` source, block, and the Settings lists (R19, R31 to R42b, R49 to R51). |

Release 1 must not show copy, fields, routes or tables that belong to release 2. Release 2 is announced in What's New; members get no second consent notice.

## Conflicts with existing decisions

This spec changes earlier decisions on purpose. The build must update each document named here.

- `docs/PRODUCT_SPEC.md` §4 "Not included in MVP" lists "leaderboards, social features" and "Collaboration, friend sharing". Release 1 removes leaderboards from that list. Release 2 removes the social features in R31 to R42b. Collaboration on content, sharing of answers and roles stay out of scope.
- Every user-owned table is isolated today (multi-user spec 2026-12-19, R1 and R13). This spec adds the first data that other users can read. Only the public fields in R24 cross that line. No other user-owned table becomes readable by another user.
- `2026-12-21-coding-lab-learning-design.md` says that `GET /api/v1/coding-challenges/{challengeKey}/solution` writes no rows. R5 makes it write one row the first time a user opens a reference solution.
- The glossary avoids "learning score" and "streak" for Learning Activity, and "readiness score" for Mastery. Signal Points and Player Tier are new terms for `GLOSSARY.md`. Signal Points is not Mastery, Proficiency, a Learning Activity count or a hiring prediction (R48).
- The build must add a `docs/DECISION_LOG.md` row and a schema version bump, as for other features.
- `docs/SECURITY_PRIVACY.md` says each user is isolated and that an export holds only the current user's data. The build must record the public fields (R24), the cross-user board read and, in release 2, the other member's name in exports.
- The public `/privacy` page says nothing about other users. R22a adds that text.
- The AI Consent notice, the onboarding text and the sign-in page say that each account is isolated. R22c changes them.

## Requirements

### Signal Points

- **R1:** Signal Points are whole numbers. Each point comes from one Score Event. A Score Event has a user, a Career Profile key, a source, a source key, points, the Learning Activity Week it belongs to, and the time it was earned (`earned_at`). `earned_at` is the attempt's creation time for `coding_pass`, the Interview's end time for `interview_report`, and the completion time for `rival_bonus`. An `interview_report` event also has the Interview id and Target Level.
- **R2:** Only these sources earn points: `coding_pass` (R4), `interview_report` (R6) and, from release 2, `rival_bonus` (R40). Prep Bank ratings, Interview Drill ratings, Glossary ratings, quiz attempts, Explain It Back attempts, study lessons, review completions and Practice Drills earn no points, because the user rates them, or because they repeat graded work.
- **R3:** A Score Event is unique on `(user, career profile key, source, source key)`. A retry of the same work never earns a second event.

### Coding Lab passes

- **R4:** A user earns **10 points** for a Coding Lab challenge the first time an attempt has status `passed` and `passed_tests = total_tests`, if the user had not opened the reference solution for that challenge before the attempt was created. The source key is the challenge key. The Career Profile is the attempt's `career_profile_key`. Each challenge pays once, so coding is a bonus that tops out at 80 points on a profile (90 on .NET, none on Engineering Manager, which has no challenges). Interviews are the main source of points.
- **R5:** When a user with no passed attempt for a challenge opens its reference solution, the server must record the first open in `coding_solution_views` (see Data). Later opens change nothing. A user who already has a passed attempt gets no record, because the Coding Lab loads the solution for them without a click. A pass after a recorded open earns no points, and the Coding Lab shows "Points are not available for this challenge because you have already seen its reference solution." The confirm step of **Reveal reference solution** must say: "Opening the solution means this challenge can no longer earn Signal Points."
- The Coding Lab still unlocks the reference solution after the first test run, as it does today. Only the points change.

### Interview Mode reports

- **R6:** A user earns points for an Interview when all of these are true:
  - its Mode is Interview, not Learning;
  - it has ended, and a report version has status `completed`;
  - at least 3 Turns have a non-empty answer when that report completes. Stored evaluations do not affect points.
- **R7:** The points are `round(overall × 10)`, from the server-computed `overall` (1.0 to 10.0) of the first completed report version, so an Interview earns 10 to 100 points. A failed first report does not lose the points. The length of the Interview does not change them. The source key is the Interview id. The event belongs to the Learning Activity Week in which the Interview ended, not the week in which the report completed.
- **R8:** In each Learning Activity Week, only the user's three highest `interview_report` events for each Career Profile count, across all Target Levels. When two events have equal points, the event with the earlier `earned_at` counts. The server must compute which events count on each read and must not store it, so deleting a counted Interview promotes the next-highest one.
- **R9:** Limited Mode users can earn coding points but not interview points, because an Interview needs a Gemini API Key. On Engineering Manager they can earn nothing. The leaderboard help text says so.

### Writing Score Events

- **R10:** The server writes a Score Event in the same transaction as the record that earns it: the coding attempt insert for R4, and the first completed report for R6. If the Score Event write fails, the server must roll back only that write (a savepoint), save the attempt or report, and log the failure without content. A repair job is out of scope; a later pass of the same challenge cannot earn points twice because of R3.
- **R11:** Deleting an Interview must delete its Score Event, through a cascading foreign key. Deleting coding attempts (through `DELETE /data`) deletes all of the user's Score Events. Points then go down, and the board changes on the next read.
- **R12:** No backfill. Every user starts at zero when the feature ships. A challenge attempted before launch can still earn points on a later pass, even if the user saw its solution then, because the app has no record of past solution opens.

### Leaderboards

- **R13:** Each active Career Profile has one leaderboard at `/career-profiles/{profileKey}/leaderboard`, and a Leaderboard section with the top 5 on `/career-profiles?profile={profileKey}`.
- **R14:** A board has two windows: **This week** (the current Learning Activity Week, Monday 00:00 Asia/Manila) and **All time**. This week is the default.
- **R15:** A board has the tabs **All levels**, **Junior**, **Mid-level**, **Senior** and **Architect**, and opens on **All levels**.
  - **All levels** counts every counted Score Event.
  - A level tab counts only counted `interview_report` events whose Interview had that Target Level.
  - Coding passes, Rival Challenge bonuses and AI-assessed Interviews count on **All levels** only.
  - The default target level in the Developer Profile has no effect on boards.
- **R16:** A row shows the rank, the Leaderboard Name, the tier and the points in the window and tab. On a Selected Career Profile, the viewer's own row is always shown, below the top 50 when the viewer is not in the top 50, and is marked "You". A viewer row with zero points shows no rank. A viewer without a member row (R21) has no row. Release 2 adds the number of kudos received this week.
- **R17:** Rank order is: points (highest first), then the time the user reached that total (earliest first), then Leaderboard Name. The time of a total is the latest `earned_at` of the counted events in that window and tab. Users with equal points and equal times share a rank.
- **R18:** A board lists only members who are visible on that profile (R26). A user with zero points in the window and tab is not listed, except the viewer's own row.
- **R19 (release 2):** A board can be filtered to **Following** (R36): the viewer and the users they follow. A row always shows the member's real board rank, so rank numbers can skip in this filter and where blocked members are hidden.
- **R20:** Any signed-in user who finished onboarding can view the board of any active Career Profile. Only Selected Career Profiles put the user on a board.

### Membership and privacy

- **R21:** Leaderboards are **off by default** (owner decision of 2026-12-27, D-166; release 1 shipped with them on). A user gets a member row only by confirming the notice (R22 or R23), so finishing onboarding alone never publishes a user. A member is visible on a profile's board when all of these are true:
  - `notice_seen_at` is set;
  - **Show me on leaderboards** is on;
  - the switch for that profile is not off;
  - the profile is a Selected Career Profile of the member.
  Users earn Score Events whether or not they are visible.
- **R22:** The Privacy step of Onboarding must show, before the user continues: "Leaderboards are optional. If you turn this on, other signed-in users can see your Leaderboard Name, Career Profiles, points, tier, rank, number of coding passes and interviews, the month you joined and your weekly kudos. Your points can reveal an interview score and its target level. You can turn this off at any time in Settings." with a switch **Show me on leaderboards** and the name choice (R28). Without a member row, the switch is off and **Generated name** is selected. With a member row, both show the saved values, but the switch is off for a member whose `notice_seen_at` is empty. The step's existing button (**Accept and finish**, or **Save consent** in edit mode) saves the choice with `PUT /api/v1/leaderboard/me` and `confirmNotice: true`, then saves AI Consent. If `GET /api/v1/leaderboard/me` returns 403 or 404, as an older API does, the step hides the notice and switch and saves only AI Consent. The onboarding gate must allow `GET` and `PUT` on that route for unfinished users.
- **R22a:** The `/privacy` page must say that leaderboards are optional, that other signed-in users see the R24 fields, that points can reveal an interview score and its target level, and that Settings hides a member.
- **R22b:** `PUT /api/v1/leaderboard/me` must receive `confirmNotice: true` to create a member row or to set `notice_seen_at`. For a user with no confirmed notice, any other save returns 409 `NOTICE_REQUIRED`. A confirming save without `visible: true` leaves the member hidden. For that user, the Settings Leaderboards section shows the R22 notice with **Continue**.
- **R22c:** Release 1 must publish a new AI Consent version (owner decision). Its notice must replace "Each account is isolated." with "Your content stays private to your account. If you show yourself on leaderboards, other signed-in users see your leaderboard name and results." The release must also change the same claim in `onboarding-flow.tsx` and on the sign-in page. The voice consent version does not change.
- **R23:** An onboarded user without a confirmed notice sees this same notice as a dialog on their next visit, with the switch off. **Continue** saves the choice, so it joins them only when they turned the switch on. The `LeaderboardOptIn` migration clears `notice_seen_at` and the switch of each member who was listed under the old default, so they choose again. Their name, points, profile switches, kudos, follows and blocks stay. Their open Rival Challenges expire (R27). Members who had hidden themselves are not asked again. Escape or any other way of closing it leaves them off, and the dialog shows again on their next visit. The server stores the time of **Continue** in `notice_seen_at`.
- **R24:** Other users can see only these fields of a member: Leaderboard Name (which is the Google name or email only when the member chose that in R28), public member id, Career Profiles where the member is visible, points, tier and rank for each window, counts of counted coding passes and counted interviews, the month the member joined, and, from release 2, kudos received this week. Unless the member chose them as the Leaderboard Name, other users can never see the member's email or Google name. Other users can never see the member's Developer Profile, answers, code, report scores, dimension scores, Target Levels of single Interviews, Proficiency, Mastery, Learning Plan, documents or any other user-owned data.
  - Points are a known exception in effect: an Interview earns its overall score times 10 (R7), so the points of a member with one counted Interview show that score, and a level tab shows its Target Level. The R22 notice and `/privacy` say so (D-166).
- **R25:** The API identifies members to other users only by a random public member id. It never returns a `user_id`.
- **R26:** Settings gets a Leaderboards section: **Show me on leaderboards** (all boards), one switch for each Selected Career Profile, and the Leaderboard Name editor. Hiding takes effect on the next read of any board. A hidden user still earns points. Their own row shows their total, the rank they would have, and the label "Hidden".
- **R27:** A hidden user is also hidden from player cards. From release 2, a hidden user is hidden from Following filters and Rival Challenge search, cannot be sent kudos or challenges, and their open challenges expire.

### Leaderboard Name

- **R28:** The member chooses how their Leaderboard Name is shown, from four options (owner decision). Settings and the R22/R23 notice both show the choice, with **Generated name** selected by default:
  - **Generated name:** the server gives a name of the form `Learner 4821` (4 random digits, retried until unique; after 10 collisions the server uses 6 digits). It is never derived from the email or the Google name.
  - **Nickname:** a name the member types, under the rules in R29.
  - **Google name:** the `name` claim of the member's Google account, as described in R29a.
  - **Email address:** the member's full sign-in email, exactly as stored on `users.email`.
- **R29:** A nickname must be 3 to 24 characters after trimming, use only letters, digits, spaces, `-` and `_`, contain no email address or URL pattern, not match the blocked-word list in `content/leaderboard/blocked-names.json`, and be unique without regard to case among nicknames and generated names. A nickname must not be `Learner` followed by digits, which is reserved for generated names. A member can change the name option or the nickname at most 3 times in 7 days. A save counts only when it changes the saved name option or nickname. `confirmNotice: true` sets `notice_seen_at` only when it is empty. The save that sets it, an R43 reset and `DELETE /data` do not count and are never refused by this limit. Errors: `NAME_TAKEN`, `NAME_INVALID`, `NAME_CHANGE_LIMIT`.
- **R29a:** The app does not store the Google name today. At each verified Google sign-in, the server must store the ID token's `name` claim, trimmed to 100 characters, in a new column `users.google_name`. The server must add the `profile` scope to the Google sign-in request, which asks only for `openid` and `email` today. If the claim is missing or empty, the server stores an empty string, and the **Google name** option is disabled with "Your Google account has no name to show." For a user who has not signed in since the release, the column is null: the option is disabled with "Sign out and sign in again to use your Google name." A Google name is shown as Google gives it: it is not unique and is not checked against the blocked-word list. When a member's selected name option has no value, every surface must show the generated name, and the name editor says that it does.
- **R29b:** Before a member saves **Google name** or **Email address**, the app must show: "Every signed-in user of the app will see your {Google name | email address} on the leaderboards and your player card. Other users could use your email address to contact you outside the app." The member must select **Show it** to save. The text is shown each time the member picks one of these two options.
- **R29c:** Board rows show which kind of name a member uses only through the text itself. Rows with the same Google name are told apart by the public member id on the player card, not by the row.
- **R29d:** Reports (R43) apply to Google names and email addresses too.

### Player tiers

- **R29e:** Each member has a **Player Tier** for each Career Profile, from their counted all-time Signal Points on that profile (owner decision):

  | Tier | All-time points on the profile |
  | --- | --- |
  | Bronze | 0 to 79 |
  | Silver | 80 to 599 |
  | Gold | 600 to 1,499 |
  | Platinum | 1,500 to 2,999 |
  | Diamond | 3,000 or more |

  Silver starts at 80 so that a member who earns only coding points can leave Bronze.
- **R29f:** The tier is computed on read from the same total as the All time board on **All levels**, also on level tabs. It is never stored. Tiers have no effect on points, ranks, the level tabs or Rival Challenges.
- **R29g:** A tier can go down when points go down (R11, for example after an Interview is deleted). The app shows no message when a tier goes down.
- **R29h:** Board rows and the player card show the tier as a text badge ("Gold"), never as colour only. The player card also shows "{N} points to {next tier}" to its owner only. A Diamond member sees no next tier.
- **R29i:** When a Score Event moves a member into a higher tier, the R46 note adds "You reached {tier} on {Career Profile}." The server derives this on read: it compares the profile total up to the event's `earned_at`, with and without the event. The Dashboard rank card shows the tier for the Primary Career Profile.
  - **(default) Decision:** The total without the event also leaves out the Rival Challenge bonuses that have the same `earned_at`. The event gave them, so the note must count them.
- **R29j:** All copy uses the word "tier". It never calls a tier a level, because Target Level and Assessed Level already use that word, and it never presents a tier as a skill or hiring signal (R48).

### Player card and reports

- **R30 Player card:** Selecting a name on a board opens a player card with the R24 fields. In release 1 its only action is **Report name**. Release 2 adds **Send kudos**, **Follow** or **Unfollow**, **Challenge** and **Block**. The viewer's own card has no actions.
- **R43 Report name:** A user can report each Leaderboard Name of a member once. A repeat report returns 204 and counts once. A user cannot report their own name (400). The request must send the name that the reporter saw. If the member's name has changed since, the API returns 409 `NAME_CHANGED`. When 3 different users report the same name, the server switches the member to a new generated name and sets `name_reset_pending`. While it is set, the leaderboard page and the Settings Leaderboards section show "Your Leaderboard Name was reset because other users reported it." with a **Dismiss** button that clears it. The member can never select the reported nickname again. If the reported name was the Google name or the email address, that option is disabled for the member. These blocks survive `DELETE /data`. Reports are stored for the owner to read with the runbook query in `docs/runbooks/`.
- **R44:** There are no free-text messages, comments, chat or profile bios. The app has no tools to moderate them.

### Social features (release 2)

- **R31 Kudos:** A user can send one kudos to another member for each Career Profile and each Learning Activity Week. Kudos earn no points. The receiver sees "N people cheered you this week" on their row and on the Dashboard rank card.
- **R32:** The receiver does not see who sent kudos, so kudos cannot be used to contact someone.
- **R33:** Kudos are limited to 30 for each sender each day.
- **R34 Follows:** A user can follow up to 100 members. Following is private to the follower: the followed user is not told and no follower count is shown.
- **R35:** Unfollowing deletes the row.
- **R36:** A user's followed members are the Following filter in R19.
- **R37 Rival Challenges:** A user can challenge a visible member on the same Career Profile to pass one Coding Lab challenge of that profile. The sender must have earned the `coding_pass` event for that challenge. The send succeeds even if the receiver already has it, so the sender learns nothing about the receiver.
- **R38:** The receiver sees open challenges in a **Challenges** list on the leaderboard page and a count on the Dashboard rank card: "Learner 4821 challenged you to pass {challenge title}." The receiver can open the challenge in the Coding Lab or decline it.
- **R39:** A challenge is `open` for 7 days, then `expired`. It becomes `completed` when the receiver earns the `coding_pass` event for that challenge while it is open, and `declined` when the receiver declines it.
- **R39a:** A receiver who cannot earn the pass can only decline the challenge. The receiver sees "This challenge cannot count because you have already seen its reference solution." or "This challenge cannot count because you already passed it." The sender is not told why.
- **R40:** When a challenge completes, the receiver and the sender each get a `rival_bonus` Score Event of **5 points**. The source key is the challenge id. ~~Only a user's first 3 `rival_bonus` events of each Learning Activity Week count, by `earned_at`.~~ R50 states the limit. The server computes this on read, as in R8.
- **R41:** A user can have at most 5 open sent challenges, and can send at most one challenge to the same receiver for the same coding challenge.
- **R42 Block:** Blocking a member hides each of the two from the other on boards and player cards, stops kudos and challenges in both directions, removes follows in both directions, and expires open challenges between them. The blocked user is not told.
- **R42a:** Settings lists **Blocked members**, each with **Unblock**, and **Following**, each with **Unfollow**. Each row shows the member's current Leaderboard Name, or "Hidden member" when that member is hidden.
- **R42b:** Unblock and Unfollow work even when the other member is hidden.
- **R49:** A user can send kudos (R31) or a Rival Challenge (R37) only while they are visible on that Career Profile (R21). Otherwise the API returns 409 `SENDER_NOT_VISIBLE`, and the app shows "Show yourself on this leaderboard to send kudos and challenges." Following (R34) and blocking (R42) need no member row.
- **R50:** For each Career Profile and Learning Activity Week, only a user's first 3 `rival_bonus` events count, by `earned_at`. The server computes this on read, as in R8.
  - **(default) Decision:** The leaderboard help text also says "A completed Rival Challenge gives both members 5 points. Your first 3 of these bonuses each week count." Without it, a user cannot know why a bonus does not count.
- **R51:** When another member is hidden, the export and the challenge lists must show "Hidden member" instead of their name. A name report keeps the name that the reporter filed.
  - **(default) Decision:** In a blocked pair, the export shows "Hidden member" for kudos sent and for challenges in both directions. The challenge list does the same, so the export cannot tell a user about a block (R42). The export's block list keeps the name.

### Where scores appear

- **R45:** The Dashboard gets a rank card for the Primary Career Profile: this week's points, rank on **All levels**, the gap to the next rank ("12 points behind Learner 0193"), the tier, and a link to the board. At rank 1 it shows no gap. With zero points it shows "No points this week" and no rank. A hidden user sees the R26 row values. Without a member row, the card is not shown. Release 2 adds kudos this week and open challenges.
- **R46:** After a run that earns a `coding_pass` event, the Coding Lab result shows "+10 Signal Points". After a report earns an `interview_report` event, the report shows "This Interview counts for N Signal Points." when the event counts. Otherwise it shows "This Interview did not add to your weekly points because three higher Interviews already count this week."
- **R47:** Progress gets a **Signal Points** list of the user's own Score Events, newest first, 20 at a time, with source, Career Profile, points and counted state.
- **R48:** All copy calls Signal Points a practice score. It never calls them a readiness, hiring or skill score, and never compares them with Mastery or Proficiency. Signal Points never change Mastery, Proficiency, Learning Plan evidence, Prep Briefs, Today's Review or Learning Activity.

## Known limits

The board is a friendly practice game (owner decision). The build closes cheap holes only.

- A Coding Lab pass can be forged: submitted code runs in the same process that writes the test result, and can read the check token from its arguments.
- Interview answers can be written by another AI and pasted in.
- Any verified Google account can sign up, so one person can hold several accounts. A second account, or account deletion and a new sign-up, also avoids the solution-view record and the R43 name blocks.

## Data

New tables, all with `users` cascade FKs and user-scoped `IUserOwned` access except where noted. Release 1 has one EF migration, `AddLeaderboards`. Release 2 adds its own for its tables and the `rival_bonus` source.

| Table | Release | Key columns | Notes |
| --- | --- | --- | --- |
| `leaderboard_members` | 1 | `user_id` PK, `public_id uuid` unique, `name_option` check `generated`/`nickname`/`google_name`/`email`, `generated_name varchar(24)` unique, `nickname varchar(24)` with a partial unique index on its normalized form, `visible boolean default false` (true until `LeaderboardOptIn`), `notice_seen_at` (nullable), `name_change_count` and `name_change_window_start` for R29, `blocked_nicknames`, `google_name_blocked`, `email_blocked` and `name_reset_pending` for R43, timestamps | One row for each user who confirmed the notice. Created by the first `PUT /leaderboard/me`. |
| `leaderboard_profile_visibility` | 1 | `(user_id, career_profile_key)` PK, `visible boolean` | Missing row means visible. |
| `score_events` | 1 | `id`, `user_id`, `career_profile_key varchar(80)`, `source` check `coding_pass`/`interview_report` (release 2 adds `rival_bonus`), `source_key varchar(200)`, `interview_id` and `target_level` (both null except for `interview_report`), `points int > 0`, `week_start date`, `earned_at` | Unique `(user_id, career_profile_key, source, source_key)`. Index `(career_profile_key, week_start)`. `interview_id` has a cascading FK to `interviews`. No FK to content, as for other content keys. |
| `coding_solution_views` | 1 | `(user_id, career_profile_key, challenge_key)` PK, `first_viewed_at` | Written by R5. |
| `users` (changed) | 1 | new nullable `google_name varchar(100)` | Written at each verified Google sign-in (R29a). Included in export and cleared by account deletion. |
| `leaderboard_name_reports` | 1 | `(reporter_user_id, reported_user_id, reported_name)` PK, `created_at` | Kept for the owner's runbook. |
| `leaderboard_kudos` | 2 | `giver_user_id`, `receiver_user_id`, `career_profile_key`, `week_start`, `created_at` | Unique `(giver, receiver, profile, week_start)`. Cascade on either user. |
| `leaderboard_follows` | 2 | `(follower_user_id, followed_user_id)` PK, `created_at` | Cascade on either user. |
| `leaderboard_blocks` | 2 | `(blocker_user_id, blocked_user_id)` PK, `created_at` | Cascade on either user. |
| `rival_challenges` | 2 | `id`, `sender_user_id`, `receiver_user_id`, `career_profile_key`, `challenge_key`, `status` check `open`/`completed`/`declined`/`expired`, `created_at`, `expires_at`, `resolved_at` | Expiry is applied on read; no background job. |

Some operations touch another user's rows. These are the only exceptions to user-scoped access:

- board and card reads (R15 to R18, R30), which read only `leaderboard_members`, `leaderboard_profile_visibility`, the selected Career Profiles, `score_events`, and the `users` name column that a member chose to show;
- the R43 report count and name reset;
- in release 2, kudos, follows, blocks, challenges and the sender's `rival_bonus` (R40).

A cross-user read must ignore the query filter and use explicit user ids. A cross-user write must use parameterized SQL with an explicit `user_id`, in the same transaction, because `AppDbContext` rejects rows that another user owns.

Board totals are computed on read with one grouped query over `score_events` joined to visible members, limited to the top 50 plus the viewer. No materialized table in this cut. If a board read takes more than 300 ms at p95, a later cut adds a summary table.

## API

All routes are under `/api/v1`, need sign-in and finished onboarding (401, 403 `ONBOARDING_REQUIRED`; `GET` and `PUT /leaderboard/me` are the exception, R22), return `Cache-Control: no-store`, use the existing fallback rate limiter, need antiforgery on writes, need no AI key or consent, and write no usage-ledger rows.

| Release | Method | Route | Purpose |
| --- | --- | --- | --- |
| 1 | GET | `/leaderboards/{profileKey}?window=week\|all&level=all\|junior\|mid\|senior\|architect` | Board rows (R15 to R18) and the viewer's row, which carries the gap to the next rank (`nextAbove: { points, name } | null`). Release 2 adds `filter=all\|following`. Unknown query keys or values → 400. Unknown profile → 404 `CAREER_PROFILE_NOT_FOUND`. |
| 1 | GET | `/leaderboard-members/{publicId}` | Player card (R24, R30): one entry for each visible profile, with All levels points, tier and rank for each window. The viewer's own card is always readable. Hidden, blocked or unknown → 404 `MEMBER_NOT_FOUND`, so the response does not show whether the member exists. |
| 1 | GET / PUT | `/leaderboard/me` | Own name, visibility, per-profile visibility, notice state, reset message, this week's totals. `PUT` changes only the fields that the request sends. A profile whose switch the request does not send keeps its saved switch. `PUT` accepts `confirmNotice` (R22b) and `dismissNameReset` (R43). Release 2 adds the R42a lists. |
| 1 | GET | `/leaderboard/me/score-events?cursor=` | R47 list. |
| 1 | POST | `/leaderboard-members/{publicId}/report` | R43. Body `{ name }`. |
| 2 | POST / DELETE | `/leaderboard-members/{publicId}/kudos?profile=` | R31 to R33. |
| 2 | PUT / DELETE | `/leaderboard-members/{publicId}/follow` | R34 to R36, R42b. |
| 2 | PUT / DELETE | `/leaderboard-members/{publicId}/block` | R42, R42b. |
| 2 | GET / POST | `/rival-challenges` | Sent and received lists; create (R37, R41). |
| 2 | POST | `/rival-challenges/{id}/decline` | R39. |

Existing responses change additively: the coding attempt response gains `signalPoints: { earned: int, reason?: "solution_opened" | "already_earned", newTier?: string }`, and the report view gains `signalPoints: { earned: int, counted: boolean, newTier?: string } | null`.

## Account data

- `GET /api/v1/account/export` adds `leaderboardMember` (with the R43 name blocks), `leaderboardProfileVisibility`, `scoreEvents`, `codingSolutionViews` and name reports made. Release 2 adds kudos sent (not received, because they are anonymous), follows, blocks, and rival challenges sent and received with the other member's current Leaderboard Name only (R51 covers a hidden member).
- `DELETE /api/v1/account` cascades every table above. The user disappears from every board at once.
- `DELETE /data` deletes the user's Score Events, and in release 2 kudos sent, follows, blocks and challenges. Before it deletes coding attempts, it writes a `coding_solution_views` row for each challenge with a passed attempt. It keeps all those rows, so seen solutions cannot earn again. The `DELETE /data` dialog (`delete-all-data.tsx`) must also say that Signal Points are deleted, and that the app keeps the user's leaderboard visibility choices, any blocked names and the list of challenges whose reference solution the user has seen. It keeps the `leaderboard_members` row, its R43 name blocks and the visibility choices. It sets `name_option` to `generated` with a new generated name, clears the nickname, clears `name_change_count`, `name_change_window_start` and `name_reset_pending`, and clears `notice_seen_at`, so the user is not listed until they confirm the notice again. It deletes name reports that the user made and keeps reports about the user. It keeps `users.google_name`, as it keeps the email.
- Deletion Tombstone replay (`scripts/replay-tombstones.mjs`) must match: an `all` replay writes, deletes and resets what `DELETE /data` does, except that it keeps the generated name. `account` and `interview` replays rely on the cascades.
- Test reset must truncate every new table.

## States and quality

- **Empty board, All levels:** "No one has earned Signal Points on this profile this week. Pass a Coding Lab challenge or finish an Interview to be the first." On Engineering Manager the second sentence is "Finish an Interview to be the first."
- **Empty board, level tab:** "No one has earned Signal Points at this level this week. Finish a {level} Interview to be the first." The All time window says "yet" in place of "this week".
- **Viewer hidden:** the board shows a note "You are hidden from leaderboards" with a link to Settings, and the viewer's row shows "Hidden".
- **Profile not selected:** the board is read-only for the viewer, with "Add this Career Profile to appear here." It shows no viewer row.
- **No member row:** the board shows "You are not on leaderboards yet" with a link to Settings.
- **Retired profile:** its board returns 404. Score Events stay for export.
- **Old web client with the new API:** additive fields are ignored. The new consent version (R22c) has one gap. Between the API deploy and the Worker deploy, every user's consent is outdated and the old web app has no text for the new notice. AI features and onboarding pause until the Worker deploys.
- **New web client with the old API:** board routes return 404 and the web app shows the board's error state. Onboarding still finishes (R22). The API deploys first, as `deploy.yml` does now.
- **Rollback:** the migration `Down` drops the new tables and loses all points and social data. Before launch this is acceptable. After launch, use forward fixes. An API rollback also makes each acceptance of the new consent version outdated, so those users accept again.
- **Cost:** no AI calls, no new packages, no background jobs.
- **Security:** board and card queries read only the data named under Data. Tests must prove that no board, card or challenge response contains an email or Google name the member did not choose to show, a user id, an answer, code or a report score.
- **Accessibility:** the board is a table with column headers, rank as text, and the "You" row marked for screen readers. All buttons have text labels.

## Decisions

- **(owner)** Two releases: points and boards first, social features second (see Releases).
- **(owner)** Leaderboards are off by default, with a notice and a switch at onboarding and for existing users (R21 to R23). This replaces the first decision, on by default, after the privacy check of 2026-12-27 (D-166).
- **(owner)** The board is a friendly practice game (see Known limits).
- **(owner)** The member can show a generated name, a nickname, their Google name or their full email address (R28). **(default)** Generated name is selected first, and the Google name and email options need the R29b warning, so a user's real identity is never shown without their own choice.
- **(owner)** Release 1 publishes a new AI Consent version, although every user must then accept it again (R22c).
- **(owner)** Sending a Rival Challenge never reveals what the receiver passed or opened (R37, R39a).
- **(default)** Reports of names that differ only in letter case count as reports of one name, so a change of case does not restart the count (R43).
- **(default)** Counted events are computed on read, so no stored flag can drift after a deletion, a restore or two reports at once.
- **(default)** Google sign-in adds the `profile` scope, which the Google name option needs.
- **(default)** A save that sends the stored name option again does not select it, so it succeeds when that option has lost its value (R29a).
- **(owner)** A report reset blocks the reported choice for that member (R43).
- **(owner)** Level tabs count only Interview points earned at that level. Coding and AI-assessed points are on All levels only, and All levels is the default (R15, R45).
- **(owner)** Each coding challenge pays once, and Silver starts at 80.
- **(owner)** An Interview needs 3 answered Turns and earns the same points at any length.
- **(owner)** The score is called Signal Points, whether or not the Signalroom rename happens.
- **(owner)** Player tiers from all-time points on each profile (R29e). **(default)** The five tier names and the other thresholds.
- **(owner)** Block hides both users from each other; Settings lists blocked and followed members; ranks shown are always real board ranks; a receiver who opened the solution can only decline a challenge.
- **(default)** No points bonus for higher levels, because a bonus rewards choosing Architect to farm points.
- **(default)** Weekly window on Manila time, the same week as Learning Activity, plus all time.
- **(default)** At most 3 counted Interviews and 3 Rival Challenge bonuses for each profile and week, so heavy AI use does not decide the board.
- **(default)** Kudos and follows are anonymous to the receiver, and there is no free text, because the app has no moderation tools and no admin dashboard.
- **(default)** No backfill (R12).
- **(default)** Totals are computed on read; no summary table in this cut.
- **(default)** The empty level tab says "Finish an Architect Interview", not "a Architect".
- **(user)** Release 1 was built and deployed on 2026-12-24. Release 2 is built on `feat/leaderboards-release-2`.
- **(user)** Only a user who is visible on a profile can send kudos or a challenge there (R49).
- **(user)** The limit of 3 Rival Challenge bonuses is for each profile and week (R50).
- **(user)** A hidden member's name leaves other users' exports and challenge lists (R51). A filed name report keeps its name.
- **(default)** A name report between the two users of a block returns 404 `MEMBER_NOT_FOUND`, as the player card does (R42).
- **(default)** When the only points on a board are those of the hidden viewer, the board and the top 5 show the viewer's row and no "No one has earned" text, which would be false (R26).
- **(user)** When the only points on a board belong to the other member of a block and the viewer has none, the board keeps the empty-board text. The text is then not true. The case is rare, and a different text could tell the blocked user about the block (R42).

## Open items for review

- **Privacy law:** checked on 2026-12-27 against the Philippine Data Privacy Act and the issuances of the National Privacy Commission (research, not legal advice). It led to the off default (D-166). Still open: the `/privacy` page does not name who runs the app, a contact, the retention period or the user's rights; the app does not ask for age; and it is unclear whether AI interview scoring is profiling that needs registration with the Commission.
- **Point values and tiers:** 10 for a pass, 10 to 100 for an Interview, 5 for a Rival Challenge bonus, and the tier thresholds in R29e. As a guide, Gold needs about 8 Interviews that score 7.5, over at least 3 weeks. These need a check after the first weeks of real data.

## Out of scope

- Badges, achievements and streaks.
- Messages, comments, chat, bios or avatars.
- Email or push notifications. All social signals are in-app.
- Public pages that people who are not signed in can see.
- Team, company or friend-group boards.
- Prizes or rewards.
- An admin dashboard for reports. The owner uses the runbook query.
- Points for Prep Bank, Interview Drills, Glossary, quizzes, study lessons, Practice Drills or review.
- A summary table or cache for board totals.
- Hardening the code runner against forged test results.

## Tests the build must add

Release 1:

- Unit: point rules (R4, R6 to R8), the 3-Turn boundary, tier thresholds at each boundary and tier drop (R29e to R29g), the weekly cap computed on read, including a delete that promotes an event, level tab counting (R15), rank ties (R17), name validation (R29), week boundary at Monday 00:00 Manila, and an Interview that ends before the boundary with a report after it.
- Integration: solution-open then pass earns 0; pass then open keeps 10; a failed report then a successful retry earns once; 3 answers without evaluations earn; a passed user's automatic solution load records no view; a report of a changed name returns 409; a save without `confirmNotice` returns 409 `NOTICE_REQUIRED`; an `interview` tombstone replay removes the points; a fourth Interview in a week does not count; hidden user absent from boards and cards; three reports reset a name and block that choice, also after `DELETE /data`; `DELETE /data` keeps solution views, and a passed challenge earns 0 after it; a member whose Google name is empty shows the generated name; a save with one field leaves the others unchanged; after 3 name changes and `DELETE /data`, a confirmation with a nickname succeeds and 3 changes remain; a repeated `confirmNotice: true` cannot pass the name change limit; two-user isolation of every new route; export, `DELETE /data` and account deletion of every new table.
- Integration also: finishing onboarding without the notice publishes nothing; the gate allows `/leaderboard/me` before completion; a hidden member stays hidden after `DELETE /data` and onboarding again.
- Web and e2e: onboarding notice and switch, which shows saved values; the new AI Consent version; existing-user dialog, where Escape does not join; board windows and tabs; own row below top 50; player card; Dashboard rank card; "+N Signal Points" notes.

Release 2:

- Unit: `rival_bonus` rules (R40).
- Integration: block effects both ways, including mutual hiding; Unblock and Unfollow of a hidden member; real ranks in the Following filter; a receiver who opened the solution cannot complete a challenge; isolation, export and deletion for the new routes and tables.
- Web and e2e: player card actions, Following filter, Challenges list, Settings lists.
