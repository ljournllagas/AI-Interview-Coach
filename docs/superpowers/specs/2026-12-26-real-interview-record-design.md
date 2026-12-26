# G9: real interview record

**Tier:** Full · **Status:** reviewed · **Branch:** feat/g9-real-interview-record (from feat/interview-gaps)

Part of [the decomposition](./2026-12-26-interview-gap-features-decomposition.md). Design source: [handoff section 7B, G9](../../HANDOFF_INTERVIEW_GAP_FEATURES.md). Where this spec and the handoff disagree, this spec wins. It builds on [the interview date plan (G6)](./2026-12-26-interview-date-plan-design.md) and on the theme list of [the behavioral round (G2)](./2026-12-26-behavioral-round-design.md). The build starts after both are merged.

## Goal

The app learns nothing from a real interview, although real questions are the best practice material that a learner has. Success: after a real interview the learner writes down the questions, marks which answers went badly, practices them with AI feedback, and the plan for the next round of the same job starts with them.

## Terms

- **Row:** one `job_interviews` record of G6.
- **Record:** the result, the notes and the question list that the learner saves for a row.
- **Real question:** one question of a record.
- **Behavioral key:** `behavioral`, or a key that starts with `behavioral.`.
- **Due row:** a row with `interview_date` today or earlier, a `status` other than `cancelled` and no `recorded_at`. "Today" follows the G6 time zone rule.

## Requirements

### Data

- **R1:** `job_interviews` must get `result` (varchar 20, nullable: `waiting`, `next_round`, `offer`, `rejected`, `withdrew`), `notes` (varchar 2000, nullable) and `recorded_at` (timestamptz, nullable).
- **R2:** A new table `job_interview_questions` must hold `id`, `user_id`, `job_interview_id`, `sequence`, `question` (varchar 1000), `my_answer` (varchar 2000, nullable), `self_rating` (varchar 20, nullable: `went_well`, `went_badly`), `competency_key` (varchar 120, nullable), `question_type` (varchar 40), `created_at` and `updated_at`. `user_id` and `job_interview_id` must cascade on delete.
- **R3:** `practice_drills` must get `source_job_interview_question_id` (nullable, cascade). `ck_practice_drills_source` must allow exactly one of the three source shapes.
- **R4:** The migration's `Down` must delete the drills of the new source, restore the old constraint, and drop the new table and columns. A test must cover it.
- **R5:** Account export must hold the record. Deletion of the row or the job description, "Delete all data", account deletion, the tombstone replay script and the e2e test reset must remove it.

### API

- **R6:** `GET /api/v1/job-interviews/{id}/record` must work for every row of the user. It must return the row's `interview_date`, `status`, job description id, profile key, target level, result, notes, `recorded_at`, and the questions in order, and for each question whether it has a practice drill.
- **R7:** `PUT /api/v1/job-interviews/{id}/record` must take the result, the notes, the full question list and the `recordedAt` value that the client loaded (null for no record). It must save them, set a new `recorded_at` and return the saved record in the R6 shape. All fields except the question text are optional, and the list can be empty. When `recordedAt` differs from the stored value, it must give 409 `JOB_INTERVIEW_RECORD_CHANGED` and change nothing. The response must hold `recorded_at` as the database stored it, so a second save with that value succeeds, also when the server clock has more precision than the column. A test must cover two saves in a row.
- **R8:** An item with the id of a stored question of that row must update it. An item with no id must add one. A stored question that the list does not hold must be deleted, with its drills. An unknown id must give 400.
- **R9:** A list of more than 30 questions, a question of 0 or more than 1,000 characters after trimming, an answer or notes of more than 2,000 characters, or an unknown `result`, `self_rating` or `question_type` must give 400 with the field name. `question_type` is `technical` (default), `design`, `behavioral` or `coding`.
- **R10:** A `PUT` for a row with `interview_date` after today must give 409 `JOB_INTERVIEW_NOT_YET`. A `PUT` for a `cancelled` row must give 409 `JOB_INTERVIEW_CANCELLED`. The GET route and the drill route have no such limit.
- **R11:** A `behavioral` question must store the G2 theme key that the client sends, or `behavioral` when it sends none or a key that is not a theme. The server must not run the competency matcher for it.
- **R12:** For another type, a behavioral key from the client counts as no key, also when it equals the stored key. With no key, the server must store the `PrepBriefCompetencyMatcher` match, or null. A given key must be a competency of the row's profile or equal the stored key of that question, also after a new profile version or when the profile is inactive. Any other key must give 400.
- **R13:** A save of a record must set the row's status to `done`.
- **R14:** `POST /api/v1/job-interviews/{id}/questions/{questionId}/practice-drills` must make a Practice Drill with the question text, the competency key (or `prep-brief` when null), the row's profile, the row's `target_level` as both target level and judged level, and the type `behavioral`, `scenarioDesign` (from `design`) or `concept` (from `coding` and `technical`). It must make no AI call, must require current AI consent as the Prep Brief drill does, and must not copy `my_answer`. When the newest drill of the question is not evaluated and has the same question text, type and competency key that a new drill would get, the route must return that drill and make none.
- **R15:** The record and drill routes must require a signed-in user, the write routes the antiforgery token, and a record, question or drill of another user must give 404.

### Effect on other features

- **R16:** The G6 competency queue must start with the competencies of the `went_badly` questions of earlier rows of the same job (an earlier `interview_date`, not `cancelled`), newest round first, then in question order. A competency must leave this group when its mastery score is 60 or more and its newest evidence is after the date of the round where it went badly. A row with no job has no earlier rounds.
- **R17:** A drill from a real question must have no original answer, and `my_answer`, the notes and the result must never reach a prompt, the Prep Brief included.
- **R18:** The self-rating and the result must change no mastery, Proficiency or Signal Points. An evaluated drill with a competency key must count as other Practice Drills do.
- **R19:** A drill of the new source must have the source kind `job_interview` and the source title "Real interview question". Its "back" link must open the record page, and "Try again" must call the R14 route again. Today's Review must treat all drills of one real question as tries of one item. The Practice page, Today's Review, My Answers, the progress activity and account export must show it. On such a drill a `prep-brief` key must show "Real interview question" as the competency name, and `behavioral` must show "Behavioral".
- **R20:** No log, search result, leaderboard or usage row can hold a real question, an answer, a note or a result.

### Web

- **R21:** A new page `/job-interviews/{id}/record` must show the record form: the result, the notes, and the question list with, for each, a type, a competency or theme, the learner's answer and "Went well" or "Went badly". The plan page `/job-interviews/{id}` must link to it when the row has a record, or when its date is today or earlier and it is not `cancelled`. For a `cancelled` row the record page must say "This interview is cancelled, so its record cannot change.", show a saved record as read-only text with its practice actions, and show no form.
- **R22:** The form must have one box labelled "Write one question on each line" and an "Add questions" button. The button must turn each line that is not blank into an unsaved question, which the learner can rate before "Save". Lines beyond 30 questions must stay in the box, and the page must say "{n} lines were not added. A record holds 30 questions." A line of more than 1,000 characters must stay in the box with an error.
- **R23:** A saved question with "Went badly" must show "Practice this question" as its main action. Other saved questions must show it as a secondary action. The action must call the R14 route and open the drill that it returns.
- **R24:** Removing a question that has a practice drill must ask for confirmation.
- **R25:** For a due row, the G6 card and the plan page must show "How did it go?" with a link to the record page and a "Skip" action. Skip must save an empty record with `recordedAt` null, so it cannot replace a saved record. This replaces the G6 passed-date question.
- **R26:** The dashboard must show "How did it go?" with a link to the record page of the newest due row whose job is not archived, in addition to the G6 line for an upcoming row.
- **R27:** The "How did it go?" area of the card and the plan page must still offer "change the date" and "mark as cancelled".
- **R28:** With result `next_round`, the page must offer "Add the next round": the add form with the job, the profile and the level filled in. A profile that is no longer selected must not be filled in.
- **R29:** With result `rejected`, the page must say "This result does not change your progress here." and offer the "Went badly" questions for practice.
- **R30:** Above the form the page must say "Do not write names of people, or anything that you agreed to keep secret. Some companies ask you not to share their questions."
- **R31:** The record page and the form must work without a Gemini key. The new page and states must have no horizontal overflow at 390 and 1440 pixels, in the light and the dark theme.
- **R32:** A failed load or save must keep the typed text and show an error with "Try again". For `JOB_INTERVIEW_RECORD_CHANGED` the page must say "This record changed in another place. Reload to see the newest one." and keep the typed text. For `JOB_INTERVIEW_CANCELLED` and `JOB_INTERVIEW_NOT_YET` it must keep the typed text and say "This interview is cancelled, so its record cannot change." or "The record opens on the interview date." An unknown row must show "This interview date was not found." with a link to Progress.

### Docs

- **R33:** `docs/DECISION_LOG.md` (D-162), `docs/API_SPEC.md`, `docs/PRODUCT_SPEC.md`, `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, `docs/SECURITY_PRIVACY.md` and `GLOSSARY.md` (**Real interview record**) must describe the record.
- **R34:** The G6 update route must give 409 `JOB_INTERVIEW_RECORDED` when it gets a new `interview_date` for a row with a record. The page must say "This interview has a record, so its date cannot change. Add the next round instead." A new `interview_date` of today or later on a `done` row without a record must set its status to `planned`, whatever status the request sends.

## Decisions

- (user) The handoff's design applies.
- (default) Skip saves an empty record, so no extra column is needed.
- (default) A record or Skip sets the status to `done`, because the learner answered the question about that interview.
- (default) A went-badly competency stays at the front until practice after that round lifts its score, because the real interview is stronger evidence than earlier practice. This overrides G6 R68 for that group.
- (default) The save updates questions by id, so a second save does not delete practice drills.
- (default) `recorded_at` is the version of a record, so an old tab cannot delete questions or drills.
- (default) The date of a recorded row cannot change. A new date is a new round.
- (default) The record route gets its own GET, because G6 has no single-row read.
- (default) The consent notice does not change. It names user answers and context. The owner's check is pending (REQUIRES-HUMAN).

## States and quality needs

| State | Behaviour |
|---|---|
| No record yet | An empty form |
| Future date | The page says that the record opens on the interview date, and shows no form (R10) |
| Cancelled row | A saved record is read-only and can be practiced. With no record, only the cancelled message shows (R21) |
| No Gemini key | The record works. The drill can be made. Its evaluation shows the existing no-key state |
| No consent | "Practice this question" shows the existing consent message |
| Row without a job | The record works. No "earlier round" effect |
| Profile no longer selected | The record and drills still work |
| Profile with no published version | The drill gives the existing profile-not-found error |
| Two identical questions | Allowed |
| Two tabs save, or an old Skip | The second save gets 409 and changes nothing (R7) |

- **Privacy:** records can hold real company and person details. They are private to the account and never app content. A drill's question reaches the AI when the learner asks for the evaluation, and the questions of the newest evaluated drills also reach the Prep Brief prompt as evidence, as other drills do.
- **Deploy and rollback:** an additive migration. Rollback runs `Down` (R4), which deletes the drills of the new source.
- **Performance:** at most 30 rows and 30 questions for each row. **Observability:** not applicable.

## Out of scope

- Sharing, searching or reusing real questions.
- AI summaries of a record.
- A review source of its own: evaluated drills already feed Today's Review.
- Reminders by email or push.
