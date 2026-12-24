# Signal Points, Career Profile leaderboards and social features

**Tier:** Spec-only · **Status:** draft, for review · **Branch:** feat/leaderboards-spec (from main)

## Goal

Today each user practises alone. No user can see anything about another user.
The owner wants each user to earn a score, and wants a leaderboard for each Career Profile, so that users who chose the same career path can inspire and challenge each other.

This spec adds:

- **Signal Points:** a score that only verified results earn.
- **Leaderboards:** one board for each Career Profile, with a weekly window and an all-time window, and a tab for each Target Level.
- **Social features:** a player card, kudos, follows, Rival Challenges, block and report.

Success: a user who finishes onboarding appears on the board of each Selected Career Profile, earns points from Coding Lab passes and Interview Mode reports, and can cheer, follow and challenge other users on the same profile. A user can leave any board at any time, and is removed from it at once.

## Conflicts with existing decisions

This spec changes earlier decisions on purpose. The build must update each document named here.

- `docs/PRODUCT_SPEC.md` §4 "Not included in MVP" lists "leaderboards, social features" and "Collaboration, friend sharing". This spec removes leaderboards and the social features in R30 to R44 from that list. Collaboration on content, sharing of answers and roles stay out of scope.
- Every user-owned table is isolated today (multi-user spec 2026-12-19, R1 and R13). This spec adds the first data that other users can read. Only the public fields in R24 cross that line. No other user-owned table becomes readable by another user.
- `2026-12-21-coding-lab-learning-design.md` says that `GET /api/v1/coding-challenges/{challengeKey}/solution` writes no rows. R5 makes it write one row the first time a user opens a reference solution.
- The glossary avoids "learning score" and "streak" for Learning Activity, and "readiness score" for Mastery. Signal Points and Player Tier are new terms for `GLOSSARY.md`. It is not Mastery, Proficiency, a Learning Activity count or a hiring prediction (R48).
- The build must add a `docs/DECISION_LOG.md` row and a schema version bump, as for other features.

## Requirements

### Signal Points

- **R1:** Signal Points are whole numbers. Each point comes from one Score Event. A Score Event has a user, a Career Profile key, a source, a source key, points, the Learning Activity Week it belongs to, and the time it was earned.
- **R2:** Only these three sources earn points: `coding_pass` (R4), `interview_report` (R6) and `rival_bonus` (R40). Prep Bank ratings, Interview Drill ratings, Glossary ratings, quiz attempts, Explain It Back attempts, study lessons, review completions and Practice Drills earn no points, because the user rates them, or because they repeat graded work.
- **R3:** A Score Event is unique on `(user, career profile key, source, source key)`. A retry of the same work never earns a second event.

### Coding Lab passes

- **R4:** A user earns **10 points** for a Coding Lab challenge the first time an attempt has status `passed` and `passed_tests = total_tests`, if the user had not opened the reference solution for that challenge before the attempt was created. The source key is the challenge key. The Career Profile is the attempt's `career_profile_key`.
- **R5:** The solution endpoint must record the first time each user opens a reference solution, in `coding_solution_views` (see Data). Later opens change nothing. A pass after the first open earns no points, and the Coding Lab shows "Points are not available for this challenge because you opened the reference solution." The solution section must say this before the user opens the solution: "Opening the solution means this challenge can no longer earn Signal Points."
- The Coding Lab still unlocks the reference solution after the first test run, as it does today. Only the points change.

### Interview Mode reports

- **R6:** A user earns points for an Interview when all of these are true:
  - its Mode is Interview, not Learning;
  - it has ended, and its first report version has status `completed`;
  - at least 4 Turns have an answer and a stored evaluation.
- **R7:** The points are `round(overall × 10)`, from the server-computed `overall` (1.0 to 10.0) of the first completed report version, so an Interview earns 10 to 100 points. A report retry that gives a higher `overall` never changes the points. The source key is the Interview id.
- **R8:** In each Learning Activity Week, only the user's three highest `interview_report` events for each Career Profile count. Other events in that week are stored with `counted = false` and add nothing to the weekly or all-time total. If a later event in the same week is higher, the counted set is recalculated for that week.
- **R9:** Limited Mode users can earn coding points but not interview points, because an Interview needs a Gemini API Key. The leaderboard help text says so.

### Writing Score Events

- **R10:** The server writes a Score Event in the same transaction as the record that earns it: the coding attempt insert for R4, and the first completed report for R6. If the Score Event write fails, the attempt or report is still saved and the failure is logged without content. A repair job is out of scope; a later pass of the same challenge cannot earn points twice because of R3.
- **R11:** Deleting an Interview deletes its Score Event. Deleting coding attempts (through `DELETE /data`) deletes all of the user's Score Events. Points then go down, and the board changes on the next read.
- **R12:** No backfill. Every user starts at zero when the feature ships, because the app has no record of past solution opens.

### Leaderboards

- **R13:** Each active Career Profile has one leaderboard at `/career-profiles/{profileKey}/leaderboard`, and a Leaderboard section with the top 5 on the Career Profile page.
- **R14:** A board has two windows: **This week** (the current Learning Activity Week, Monday 00:00 Asia/Manila) and **All time**. This week is the default.
- **R15:** A board has the tabs **All levels**, **Junior**, **Mid-level**, **Senior** and **Architect**. A user appears on the tab of the default target level in their Developer Profile, and on All levels. The board opens on the viewer's own level. Changing the default target level moves the user's row to the new tab with all their points. Points never depend on the level.
- **R16:** A row shows the rank, the Leaderboard Name, the points in the window, and the number of kudos received this week. The viewer's own row is always shown, below the top 50 when the viewer is not in the top 50, and is marked "You".
- **R17:** Rank order is: points (highest first), then the time the user reached that total (earliest first), then Leaderboard Name. Users with equal points and equal times share a rank.
- **R18:** A board lists only members who are visible on that profile (R26). A user with zero points in the window is not listed, except the viewer's own row.
- **R19:** A board can be filtered to **Following** (R36): the viewer and the users they follow.
- **R20:** Any signed-in user who finished onboarding can view the board of any active Career Profile. Only Selected Career Profiles put the user on a board.

### Membership and privacy

- **R21:** Leaderboards are **on by default** (owner decision). When a user finishes onboarding, the user becomes a visible member of the board of each Selected Career Profile.
- **R22:** The Privacy step of Onboarding must show, before the user continues: "Your Leaderboard Name and Signal Points appear on the leaderboards of your Career Profiles. Other signed-in users can see them, cheer you and challenge you. You can hide yourself at any time in Settings." with a switch **Show me on leaderboards**, on by default.
- **R23:** Users who finished onboarding before the feature ships see this same notice once, as a dialog on their next visit, with the same switch on by default. They do not appear on any board until they close the dialog. The time is stored in `notice_seen_at`.
- **R24:** Other users can see only these fields of a member: Leaderboard Name (which is the Google name or email only when the member chose that in R28), public member id, Career Profiles where the member is visible, points and rank for each window, the board level tab, counts of counted coding passes and counted interviews, kudos received this week, and the month the member joined. Unless the member chose them as the Leaderboard Name, other users can never see the member's email or Google name. Other users can never see the member's Developer Profile, answers, code, report scores, dimension scores, Target Levels of single Interviews, Proficiency, Mastery, Learning Plan, documents or any other user-owned data.
- **R25:** The API identifies members to other users only by a random public member id. It never returns a `user_id`.
- **R26:** Settings gets a Leaderboards section: **Show me on leaderboards** (all boards), one switch for each Selected Career Profile, and the Leaderboard Name editor. Hiding takes effect on the next read of any board. A hidden user still earns points and sees their own total and the rank they would have.
- **R27:** A hidden user is also hidden from player cards, Following filters and Rival Challenge search, and cannot be sent kudos or challenges. Open challenges to a hidden user expire.

### Leaderboard Name

- **R28:** The member chooses how their Leaderboard Name is shown, from four options (owner decision). Settings and the R22/R23 notice both show the choice, with **Generated name** selected by default:
  - **Generated name:** the server gives a name of the form `Learner 4821` (4 random digits, retried until unique). It is never derived from the email or the Google name.
  - **Nickname:** a name the member types, under the rules in R29.
  - **Google name:** the `name` claim of the member's Google account, as described in R29a.
  - **Email address:** the member's full sign-in email, exactly as stored on `users.email`.
- **R29:** A nickname must be 3 to 24 characters after trimming, use only letters, digits, spaces, `-` and `_`, contain no email address or URL pattern, not match the blocked-word list in `content/leaderboard/blocked-names.json`, and be unique without regard to case among nicknames and generated names. A member can change the name option or the nickname at most 3 times in 7 days. Errors: `NAME_TAKEN`, `NAME_INVALID`, `NAME_CHANGE_LIMIT`.
- **R29a:** The app does not store the Google name today. At each verified Google sign-in, the server must store the ID token's `name` claim, trimmed to 100 characters, in a new column `users.google_name`. If the claim is missing or empty, the **Google name** option is disabled with "Your Google account has no name to show." A Google name is shown as Google gives it: it is not unique and is not checked against the blocked-word list.
- **R29b:** Before a member saves **Google name** or **Email address**, the app must show: "Every signed-in user of the app will see your {Google name | email address} on the leaderboards and your player card. Other users could use your email address to contact you outside the app." The member must select **Show it** to save. The text is shown each time the member picks one of these two options.
- **R29c:** Board rows show which kind of name a member uses only through the text itself. Rows with the same Google name are told apart by the public member id on the player card, not by the row.
- **R29d:** A report on a Google name or email address (R43) does not reset it, because the member chose their real identity. After 3 reports, the server switches that member to **Generated name** and shows the R43 message.

### Player tiers

- **R29e:** Each member has a **Player Tier** for each Career Profile, from their counted all-time Signal Points on that profile (owner decision):

  | Tier | All-time points on the profile |
  | --- | --- |
  | Bronze | 0 to 199 |
  | Silver | 200 to 599 |
  | Gold | 600 to 1,499 |
  | Platinum | 1,500 to 2,999 |
  | Diamond | 3,000 or more |

- **R29f:** The tier is computed on read from the same total as the All time board. It is never stored. Tiers have no effect on points, ranks, the level tabs or Rival Challenges.
- **R29g:** A tier can go down when points go down (R11, for example after an Interview is deleted). The app shows no message when a tier goes down.
- **R29h:** Board rows and the player card show the tier as a text badge ("Gold"), never as colour only. The player card also shows "{N} points to {next tier}" to its owner only. A Diamond member sees no next tier.
- **R29i:** When a Score Event moves a member into a higher tier, the R46 note adds "You reached {tier} on {Career Profile}." The Dashboard rank card shows the tier for the Primary Career Profile.
- **R29j:** All copy uses the word "tier". It never calls a tier a level, because Target Level and Assessed Level already use that word, and it never presents a tier as a skill or hiring signal (R48).

### Social features

- **R30 Player card:** Selecting a name on a board opens a player card with the R24 fields and these actions: **Send kudos**, **Follow** or **Unfollow**, **Challenge**, **Block**, **Report name**. The viewer's own card has no actions.
- **R31 Kudos:** A user can send one kudos to another member for each Career Profile and each Learning Activity Week. Kudos earn no points. The receiver sees "N people cheered you this week" on their row and on the Dashboard rank card.
- **R32:** The receiver does not see who sent kudos, so kudos cannot be used to contact someone.
- **R33:** Kudos are limited to 30 for each sender each day.
- **R34 Follows:** A user can follow up to 100 members. Following is private to the follower: the followed user is not told and no follower count is shown.
- **R35:** Unfollowing deletes the row.
- **R36:** A user's followed members are the Following filter in R19.
- **R37 Rival Challenges:** A user can challenge a visible member on the same Career Profile to pass one Coding Lab challenge of that profile. The sender must have earned the `coding_pass` event for that challenge. The receiver must not have it yet.
- **R38:** The receiver sees open challenges in a **Challenges** list on the leaderboard page and a count on the Dashboard rank card: "Learner 4821 challenged you to pass {challenge title}." The receiver can open the challenge in the Coding Lab or decline it.
- **R39:** A challenge is `open` for 7 days, then `expired`. It becomes `completed` when the receiver earns the `coding_pass` event for that challenge while it is open, and `declined` when the receiver declines it.
- **R40:** When a challenge completes, the receiver and the sender each get a `rival_bonus` Score Event of **5 points**. The source key is the challenge id. Each user can get at most 3 `rival_bonus` events in each Learning Activity Week; later bonuses are stored with `counted = false`.
- **R41:** A user can have at most 5 open sent challenges, and can send at most one challenge to the same receiver for the same coding challenge.
- **R42 Block:** Blocking a member hides that member from the blocker's boards and cards, stops kudos and challenges in both directions, removes follows in both directions, and expires open challenges between them. The blocked user is not told.
- **R43 Report name:** A user can report a member's Leaderboard Name once. When 3 different users report the same name, the server replaces it with a new generated name and the member sees "Your Leaderboard Name was reset because other users reported it." Reports are stored for the owner to read with the runbook query in `docs/runbooks/`.
- **R44:** There are no free-text messages, comments, chat or profile bios. The app has no tools to moderate them.

### Where scores appear

- **R45:** The Dashboard gets a rank card for the Primary Career Profile: this week's points, rank on the user's level tab, the gap to the next rank ("12 points behind Learner 0193"), kudos this week, open challenges, and a link to the board.
- **R46:** After a run that earns a `coding_pass` event, the Coding Lab result shows "+10 Signal Points". After a report earns an `interview_report` event, the report shows "+N Signal Points", or "This Interview did not add to your weekly points because three higher Interviews already count this week." when `counted = false`.
- **R47:** Progress gets a **Signal Points** list of the user's own Score Events, newest first, 20 at a time, with source, Career Profile, points and counted state.
- **R48:** All copy calls Signal Points a practice score. It never calls them a readiness, hiring or skill score, and never compares them with Mastery or Proficiency. Signal Points never change Mastery, Proficiency, Learning Plan evidence, Prep Briefs, Today's Review or Learning Activity.

## Data

New tables, all with `users` cascade FKs and user-scoped `IUserOwned` access except where noted. One EF migration, `AddLeaderboards`.

| Table | Key columns | Notes |
| --- | --- | --- |
| `leaderboard_members` | `user_id` PK, `public_id uuid` unique, `name_option` check `generated`/`nickname`/`google_name`/`email`, `generated_name varchar(24)` unique, `nickname varchar(24)` with a partial unique index on its normalized form, `name_is_generated`, `visible boolean default true`, `notice_seen_at`, `name_change_count` and `name_change_window_start` for R29, timestamps | One row for each user who finished onboarding. Created on onboarding completion and by the R23 dialog. |
| `leaderboard_profile_visibility` | `(user_id, career_profile_key)` PK, `visible boolean` | Missing row means visible. |
| `score_events` | `id`, `user_id`, `career_profile_key varchar(80)`, `source` check `coding_pass`/`interview_report`/`rival_bonus`, `source_key varchar(200)`, `points int > 0`, `counted boolean`, `week_start date`, `earned_at` | Unique `(user_id, career_profile_key, source, source_key)`. Index `(career_profile_key, week_start, counted)` for weekly boards and `(career_profile_key, counted)` for all-time boards. No FK to content, as for other content keys. |
| `coding_solution_views` | `(user_id, career_profile_key, challenge_key)` PK, `first_viewed_at` | Written by R5. |
| `leaderboard_kudos` | `giver_user_id`, `receiver_user_id`, `career_profile_key`, `week_start`, `created_at` | Unique `(giver, receiver, profile, week_start)`. Cascade on either user. |
| `users` (changed) | new nullable `google_name varchar(100)` | Written at each verified Google sign-in (R29a). Included in export and cleared by account deletion. |
| `leaderboard_follows` | `(follower_user_id, followed_user_id)` PK, `created_at` | Cascade on either user. |
| `leaderboard_blocks` | `(blocker_user_id, blocked_user_id)` PK, `created_at` | Cascade on either user. |
| `rival_challenges` | `id`, `sender_user_id`, `receiver_user_id`, `career_profile_key`, `challenge_key`, `status` check `open`/`completed`/`declined`/`expired`, `created_at`, `expires_at`, `resolved_at` | Expiry is applied on read; no background job. |
| `leaderboard_name_reports` | `(reporter_user_id, reported_user_id, reported_name)` PK, `created_at` | Kept for the owner's runbook. |

Board totals are computed on read with one grouped query over `score_events` joined to visible members, limited to the top 50 plus the viewer. No materialized table in this cut. If a board read takes more than 300 ms at p95, a later cut adds a summary table.

## API

All routes are under `/api/v1`, need sign-in and finished onboarding (401, 403 `ONBOARDING_REQUIRED`), return `Cache-Control: no-store`, use the existing fallback rate limiter, need antiforgery on writes, need no AI key or consent, and write no usage-ledger rows.

| Method | Route | Purpose |
| --- | --- | --- |
| GET | `/leaderboards/{profileKey}?window=week\|all&level=all\|junior\|mid\|senior\|architect&filter=all\|following` | Board rows (R16 to R19) and the viewer's row. Unknown query keys or values → 400. Unknown profile → 404 `CAREER_PROFILE_NOT_FOUND`. |
| GET | `/leaderboard-members/{publicId}` | Player card (R24, R30). Hidden, blocked or unknown → 404 `MEMBER_NOT_FOUND`, so the response does not show whether the member exists. |
| GET / PUT | `/leaderboard/me` | Own name, visibility, per-profile visibility, notice state, this week's totals. |
| GET | `/leaderboard/me/score-events?cursor=` | R47 list. |
| POST / DELETE | `/leaderboard-members/{publicId}/kudos?profile=` | R31 to R33. |
| PUT / DELETE | `/leaderboard-members/{publicId}/follow` | R34 to R36. |
| PUT / DELETE | `/leaderboard-members/{publicId}/block` | R42. |
| POST | `/leaderboard-members/{publicId}/report` | R43. |
| GET / POST | `/rival-challenges` | Sent and received lists; create (R37, R41). |
| POST | `/rival-challenges/{id}/decline` | R39. |

Existing responses change additively: the coding attempt response gains `signalPoints: { earned: int, reason?: "solution_opened" | "already_earned" }`, and the report view gains `signalPoints: { earned: int, counted: boolean } | null`.

## Account data

- `GET /api/v1/account/export` adds `leaderboardMember`, `leaderboardProfileVisibility`, `scoreEvents`, `codingSolutionViews`, kudos sent (not received, because they are anonymous), follows, blocks, rival challenges sent and received with the other member's current Leaderboard Name only, and name reports made.
- `DELETE /api/v1/account` cascades every table above. The user disappears from every board at once.
- `DELETE /data` deletes the user's Score Events, solution views, kudos sent, follows, blocks and challenges, keeps the `leaderboard_members` row with a new generated name, and sets the visibility back to the default.
- Deletion Tombstone replay after restore must cover the new tables, as for `prep_bank_progress`.

## States and quality

- **Empty board:** "No one has earned Signal Points on this profile this week. Pass a Coding Lab challenge or finish an Interview to be the first."
- **Viewer hidden:** the board shows a note "You are hidden from leaderboards" with a link to Settings, and the viewer's row shows "Hidden".
- **Profile not selected:** the board is read-only for the viewer, with "Add this Career Profile to appear here."
- **Retired profile:** its board returns 404. Score Events stay for export.
- **Old web client with the new API:** additive fields are ignored. Nothing fails.
- **New web client with the old API:** board routes return 404 and the web app shows the board's error state. The API deploys first, as `deploy.yml` does now.
- **Rollback:** the migration `Down` drops the new tables and loses all points and social data. Before launch this is acceptable. After launch, use forward fixes.
- **Cost:** no AI calls, no new packages, no background jobs.
- **Security:** board and card queries read only `leaderboard_members` public fields and `score_events`. Tests must prove that no board, card or challenge response contains an email, user id, answer, code or report score.
- **Accessibility:** the board is a table with column headers, rank as text, and the "You" row marked for screen readers. Kudos and follow buttons have text labels.

## Decisions

- **(owner)** Leaderboards are on by default, with a notice and a switch at onboarding and for existing users (R21 to R23).
- **(owner)** Social features are in scope. The set in R30 to R44 is a default; changes are welcome in review.
- **(default)** Only verified results earn points: coding passes before the solution is opened, Interview Mode reports and Rival Challenge bonuses. Self-ratings earn nothing.
- **(default)** No points bonus for higher levels, because a bonus rewards choosing Architect to farm points. Level tabs keep the comparison fair instead.
- **(owner)** The member can show a generated name, a nickname, their Google name or their full email address (R28). **(default)** Generated name is selected first, and the Google name and email options need the R29b warning, so a user's real identity is never shown without their own choice.
- **(default)** Weekly window on Manila time, the same week as Learning Activity, plus all time.
- **(default)** At most 3 counted Interviews and 3 Rival Challenge bonuses for each profile and week, so heavy AI use does not decide the board.
- **(default)** Kudos and follows are anonymous to the receiver, and there is no free text, because the app has no moderation tools and no admin dashboard.
- **(default)** The score is called Signal Points, to match the planned Signalroom name. If the rename does not happen, use "Practice Points".
- **(owner)** Player tiers from all-time points on each profile (R29e). **(default)** The five tier names and thresholds; they need a check with the point values in Open items.
- **(default)** No backfill (R12).
- **(default)** Totals are computed on read; no summary table in this cut.

## Open items for review

- **Privacy law:** boards that are on by default show users to each other before they act. I did not check the Philippine Data Privacy Act or other laws for this. The R22 and R23 notice and switch are the mitigation; a legal check is recommended before launch.
- **Minimum Turns:** R6 uses 4 answered Turns. This number needs a check against real Interview lengths for each Duration.
- **Point values and tiers:** 10 for a pass, 10 to 100 for an Interview, 5 for a Rival Challenge bonus, and the tier thresholds in R29e. As a guide, Gold needs about 10 good Interviews or 60 coding passes. These need a check after the first weeks of real data.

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

## Tests the build must add

- Unit: point rules (R4, R6 to R8, R40), tier thresholds at each boundary and tier drop (R29e to R29g), weekly cap recalculation, rank ties (R17), name validation (R29), week boundary at Monday 00:00 Manila.
- Integration: solution-open then pass earns 0; pass then open keeps 10; report retry keeps first points; fourth Interview in a week stored uncounted; hidden user absent from boards, cards, Following and challenges; block effects both ways; three reports reset a name; two-user isolation of every new route; export, `DELETE /data` and account deletion of every new table.
- Web and e2e: onboarding notice and switch, existing-user dialog, board windows and tabs, own row below top 50, player card actions, Dashboard rank card, "+N Signal Points" notes.
