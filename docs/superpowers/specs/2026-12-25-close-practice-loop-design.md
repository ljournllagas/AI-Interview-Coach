# Close the practice loop

**Tier:** Full · **Status:** approved · **Branch:** feat/ui-ux-learning-audit (from main)

## Goal

A learner's results from the four key-free loops (Interview Drills, Prep Bank, Glossary, Coding Lab) change what the app recommends next, a solved Coding Lab challenge can come back on a date, and a miss says what to do next time. Success: the level 9 tests for learning effectiveness in `docs/design/2026-12-25-ui-ux-scoring-guide.md` pass. Study quizzes and Explain It Back are not in these four because they need a generated lesson.

The user chose this route on 25 December 2026 ("Go for 9.0"), which lifts the earlier limit of three improvement rounds.

## Requirements

"Latest attempt" means the newest attempt for one user, Career Profile and challenge, ordered by `created_at` then `id`. "Passed" means all tests passed.

Coding Lab rating and return date

- **R1** When the result shown in Coding Lab is the latest attempt and it passed, Coding Lab shows the choice `Needs practice` / `Got it`. An unrated attempt has neither pre-selected. A rated one shows its rating as pressed, also after a reload. A failed run, or an older attempt loaded from history, shows no choice.
- **R2** `PUT /api/v1/coding-attempts/{id}/rating` with `{ "rating": "needs-practice" | "got-it" }` (antiforgery, signed in) returns 200 with `{ id, rating, ratedAt, nextReviewAt }`. `nextReviewAt` has the meaning it has on a drill rating save (D-150). It returns 400 for another value, 404 for an attempt that does not exist or belongs to another user, and 409 for an attempt that is not the latest one or did not pass. A second choice overwrites the first. The attempt and history views also return `rating` and `ratedAt`.
- **R3** After a save, one line under the choice reads `Saved.` plus the return date, or that the item is in Today's review now. A failed save shows an error and keeps the choice available. The existing next-challenge controls are unchanged.
- **R4** `coding_attempts` gains nullable `rating` and `rated_at`, both null or both set, rating limited to the two values. The migration is additive; its Down drops the two columns.
- **R5** Saving a rating also writes the item's review completion (source `coding_attempt`), which holds the schedule:
  - `needs-practice`: step 0, due on the next Manila day (changed after the round 4 audit: due now left the item in the session just worked through).
  - `got-it` with no completion: step 1, due on the D-136 ladder date for step 1.
  - `got-it` when the completion is due (its next date is now or past): one step up, at most the last step, due on that step's date.
  - `got-it` when the completion is not yet due: same step, date counted from today. Rating twice in a day therefore does not climb.
- **R6** Today's review decides each item from the latest attempt:
  - not passed: the failed-attempt rule of D-124, unchanged;
  - passed and rated: due when its completion's next date is now or past;
  - passed and unrated: not due.
- **R7** For a passed and rated item, `Skip for today` returns it on the next Manila day and keeps the step. A request with no outcome keeps the step too. A rating sent to the review endpoint stays a 400.
- **R8** The review card describes a passed item as `You passed the tests and rated this Needs practice.` or `You passed the tests and rated this Got it.`

Results change recommendations

- **R9** `GET /api/v1/coding-attempts/results` returns one row per (profile, challenge, competency) of the signed-in user: `{ profileKey, challengeKey, competencyKey, rating, updatedAt }`, taken from the latest attempt. Not passed: `needs-practice`, `updatedAt` = run time. Passed and rated: the rating, `updatedAt` = `ratedAt`. Passed and unrated: `got-it`, run time. A challenge with several competency keys gives one row for each. Challenges no longer in the catalogue are skipped.
- **R10** The self-rated signal (`web/src/lib/progress/weak-spot.ts`) counts these rows and Glossary ratings as well as drill and Prep Bank ratings. A rated glossary term counts for each of its `relatedCompetencies` of the profile, dated by `ratedAt`. The web joins the glossary catalogue to the glossary progress rows.
- **R11** Dashboard, Progress, the competency hub, the Career Profile explorer and the level list use R10. Text that names the sources says `your ratings and code runs`. The weak-spot evidence line also counts coding challenges and glossary terms.
- **R12** The practice action for a weak competency opens, in this order: the weak drill, the weak Prep Bank question, the weak Coding Lab challenge (`/coding?challenge={key}#challenge-{key}`), the glossary filtered to that profile and competency.
- **R13** In the level list, a competency that is weak only because of coding or glossary results reads `Needs practice`, and its counts line names that source (`in Coding Lab`, `in the Glossary`), not `at another level`.
- **R14** If any of the four result reads or the glossary catalogue read fails, the surfaces behave as they do today for a failed read (no half counts).
- **R15** Mastery, Proficiency, the Learning Plan, points and leaderboards are unchanged.

Guidance after a miss

- **R16** When a learner rates `Needs practice` on a drill, a Prep Bank question or a glossary term (practice or Today's review), the result shows a `Next time` note:
  - some check points ticked: `Next time, add:` and the unticked points;
  - every point ticked: `You ticked every point. Next time, say them all before you reveal the answer.`;
  - no point ticked, or no checklist: `Next time, say your answer out loud first, then tick what you covered.`
- **R17** After `Needs practice` on a passed Coding Lab run the note reads `Next time, write it again from a blank editor without hints.` A failed run keeps the D-122 checklist and gets no new note.
- **R18** The note is absent after `Solid`, `Strong` or `Got it`. Quiz-miss guidance (D-121) stays.

### Added after the round 3 audit

- **R19** A challenge opened from Today's review (`from=review`), or by link while its latest run is rated `Needs practice`, starts from the starter code. The earlier result, rating, attempt history and reference solution stay hidden until the learner runs the tests. After the learner saves a rating, a `Back to today's review` link shows and takes focus. (Default: recall comes before the answer.)

## Decisions

- The rating is stored on the attempt, not in a new table, because the review queue already reads the latest attempt per challenge. (default)
- Only a passed run can be rated, so D-136 still holds: a failed challenge leaves the queue only through a passing attempt or stronger evaluation. (default)
- A failed run counts as `needs-practice` in recommendations without a rating, so that results, not only clicks, change what is recommended. (default)
- Coding uses `Needs practice` / `Got it`, the D-139 vocabulary for non-drill items. (default)
- Because the rating happens in Coding Lab and not in Today's review, the rating itself moves the ladder, and only when the item was due. This amends D-124 and D-136. (default)
- The signal stays separate from Mastery, as D-150 and D-151 say. (default)
- Guidance is built from the learner's own unticked points: no AI call and no new content. (default)
- Spec approval, a second review round and a separate implementation plan are skipped for speed, on the user's instruction to work autonomously and favour local progress. (default)

## Out of scope

- Study quizzes and Explain It Back in the self-rated signal.
- New glossary links or content.
- Coding challenges or glossary terms in the level list's item counts.
- Deployment and merge.

## Implementation notes

Order: API first, then web. The contracts above are the interface.

1. API (R2, R4–R9): domain, configuration, migration, `CodingAttemptService`, `CodingEndpoints`, `ReviewQueueService`, `ReviewQueueRules`, `docs/API_SPEC.md`, `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, `GLOSSARY.md`, decision D-152. Check that a completion written by a rating does not count twice in Learning activity. Tests: unit for the R5 and R6 rules, integration for R2, R6, R7, R9 and the migration up and down.
2. Coding Lab UI (R1, R3, R17): `web/src/components/coding/coding-lab.tsx`. Vitest.
3. Signal (R10–R14): `weak-spot.ts`, `level-practice.ts`, Dashboard, Progress, hub, `career-profiles/page.tsx`, `weak-spot.tsx`, `hub-self-rated.tsx`, level list. Vitest.
4. Guidance (R16, R18): one `MissNote` component used by `drill-deck.tsx`, `prep-bank-panel.tsx`, `glossary-browser.tsx`, `review-recall-card.tsx`. Vitest.

Account export already writes whole attempt rows. Deploy order: migration, API, web. Rollback: deploy the previous web and API; the added columns can stay.

Security: user-owned rows only, through the existing query filters. Performance: R9 reads the learner's own attempts. Observability: not applicable.
