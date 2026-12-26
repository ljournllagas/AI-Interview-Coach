# Interview date and plan for a job

**Tier:** Full · **Status:** approved · **Branch:** feat/g6-interview-date-plan (from feat/interview-gaps)

## Goal

A learner with a real interview date has no plan for the days before it. Let the learner save the date for a job, and show a plan from today to that date. The plan uses evidence that the app already has. Success: a learner sees what to practise this week, or today when the interview is near.

Source: section "G6: Interview date and plan for a job" in [HANDOFF_INTERVIEW_GAP_FEATURES.md](../../HANDOFF_INTERVIEW_GAP_FEATURES.md).

"Today", "week" and "date" in this spec mean Asia/Manila (UTC+8). A week runs from Monday to Sunday.

## Terms

- **Upcoming row:** a `planned` row with a date of today or later.
- **Plan weeks** and **days:** what the learner must still do. **Past weeks:** what the learner did before the current week.
- **Weekly count:** 2 competencies for 1 to 3 hours each week, 3 for 4 to 8, and 4 for 9 or more.
- **Study days:** in the short plan, all days from today to the interview date except the last 2 (the last day before the interview, and the interview day). When only 1 day is before the interview, that day is the study day.

## Requirements

### Data

- **R1:** A new table `job_interviews` must hold one row for each real interview.
- **R2:** The columns must be: `id` (uuid), `user_id`, `job_description_id` (nullable), `career_profile_key` (varchar 120), `target_level` (varchar 20), `label` (varchar 80), `round_type` (varchar 20), `interview_date` (date), `hours_per_week` (int), `status` (varchar 20), `created_at`, `updated_at`.
- **R3:** `user_id` must reference `users` and `job_description_id` must reference `job_descriptions`, both with cascade delete.
- **R4:** Each learner must see and change only their own rows. A row must not point at a job description of another user.
- **R5:** The migration must have a `Down` method that drops the table, and a test for it.
- **R6:** Account export must hold the rows. "Delete all data", account deletion, the tombstone replay script and the e2e test reset must remove them.
- **R7:** A deletion of a job description must delete its rows.

### API

- **R8:** The API must serve `GET /api/v1/job-interviews`, `POST /api/v1/job-interviews`, `PUT /api/v1/job-interviews/{id}`, `DELETE /api/v1/job-interviews/{id}` and `GET /api/v1/job-interviews/{id}/plan`.
- **R9:** Each route must require a signed-in user. Each write route must require the antiforgery token.
- **R10:** The list must hold all rows of the user, ordered by `interview_date`, then `created_at`. Each item must hold the job title (or null) and whether the job is archived.
- **R11:** `label` must have 1 to 80 characters after trimming.
- **R12:** `round_type` must be `screening`, `technical`, `design`, `behavioral`, `final` or `other`.
- **R13:** `target_level` must be `junior`, `mid`, `senior` or `architect`.
- **R14:** On create or on a change, `career_profile_key` must be a Selected Career Profile of the learner. An unchanged key must stay valid on update.
- **R15:** `hours_per_week` must be 1 to 40. It must default to 5.
- **R16:** `status` must be `planned`, `done` or `cancelled`. A new row must be `planned`.
- **R17:** A new date, on create or on a change, must be from today to 365 days after today. An unchanged past date must stay valid on update.
- **R18:** A validation error must give 400 with the field name.
- **R19:** An unknown job description, or one of another user, must give 404. An unknown row must give 404.
- **R20:** `job_description_id` must be set only on create, and it may be null. The update route must ignore it.
- **R21:** The 31st row of a user must give 409 `JOB_INTERVIEW_LIMIT_REACHED`. The limit must hold for concurrent requests.

### Competency queue

- **R22:** `InterviewDatePlanRules` (in `InterviewCoach.Application/Progress`) must compute each plan on read. The app must store no plan.
- **R23:** The queue must hold each competency of the row's profile at most once, at its first position in this order:
  1. competencies of real questions that went badly in an earlier round of the same job (this list is empty until G9 exists);
  2. competencies that match the gaps of the newest Prep Brief for the job and the same profile;
  3. competencies with a mastery score below 60;
  4. competencies with no mastery score;
  5. competencies that are due for review.
- **R24:** Group 2 must use the Prep Brief matches of kind `gap`, then of kind `requirement`, in content order. "Newest" means the latest created brief, of any job version and resume.
- **R62:** Group 2 must leave out a competency that has a mastery score of 60 or more and is not due for review.
- **R25:** Groups 3, 4 and 5 must order by coverage weight, highest first, then by profile order.
- **R26:** If all groups are empty, the queue must hold all competencies of the profile, lowest mastery score first.
- **R27:** The mastery score and review date of each competency must follow the rules of the Competency Hub, which covers every competency.
- **R28:** Self-ratings must not change the queue.

### Long plan (7 or more days away)

- **R29:** The plan must list plan weeks from the current week to the week that holds the day before the interview.
- **R30:** If there are more than 26 plan weeks, the plan must list the first 25 and the last one, and state how many weeks it does not show.
- **R31:** Each plan week except the last must list the weekly count of competencies from the queue.
- **R32:** With weekly count `n`, the current week must take the first `n` queue competencies. Each later week except the last must take the next `n`, and wrap at the end of the queue.
- **R33:** The last plan week must list the first competencies of the queue, up to the weekly count, for review. A queue shorter than the count must not repeat a competency in one week.
- **R34:** Each plan week except the last must offer one practice interview. The last week must offer one full Interview Mode interview.

### Short plan (0 to 6 days away)

- **R35:** The plan must list one entry for each day from today to the interview date.
- **R36:** For a row with an active job, today's entry must start with a "Prep Brief" link. The link must open the job page at its Prep Brief panel, with the row's profile selected.
- **R37:** The first 3 queue competencies must be dealt to the study days in order, one at a time and each one time. With `k` study days, the competency at position `p` (from 0) goes to study day `p mod k`.
- **R38:** Each day before the interview that R37 gives no competency must list the first 3 queue competencies for review.
- **R39:** With 2 or more days before the interview, the last of those days must offer one short practice interview.
- **R69:** When the interview is 3 to 6 days away, today's entry must also offer the full Interview Mode interview.
- **R40:** The interview day must list only the Prep Brief link of R36 and at most 3 competencies with a mastery score below 60, lowest first, then in the order of R25. It must offer no interview, and each competency must link to its Competency Hub only.
- **R63:** An interview day with no item must show "Nothing new today. Good luck."
- **R41:** When the interview is today, the plan must hold only the interview day.

### Practice and history

- **R42:** For round type `behavioral` or `final`, the short and the weekly practice interview must each have 30 minutes. For other round types they must have 15 and 30 minutes. The full interview must have 45 minutes.
- **R43:** An offered interview must open `/interviews/new` with the profile, level, duration, mode and job description already selected. The full interview must use Interview Mode, and the others Learning Mode.
- **R70:** An interview link from the plan must carry `from=plan`. With `from=plan`, `/interviews/new` must not restore a saved setup draft. It must not delete that draft while the learner has changed no field.
- **R64:** For an archived job, the interview link must leave out the job description, and the plan must show no Prep Brief link.
- **R65:** When the row's profile is not selected, the plan must offer no interview and no practice item. It must say "Select this Career Profile to practise it."
- **R66:** When the row's profile is not active, the plan must have no plan weeks and no days. It must say "This Career Profile is no longer available."
- **R44:** The plan must show the Learning Activity total and the ended interview count for past weeks. Past weeks run from the creation week, are before the current week and are not after the interview week. The plan shows at most the latest 8. The counting rules must be those of `GET /api/v1/progress/activity`.
- **R45:** The plan must not show "missed" or a streak.
- **R46:** A row with status `done` or `cancelled` must have no plan weeks and no days. It must still show past weeks.
- **R47:** A `planned` row with a past date must have no plan weeks and no days, and must still show past weeks. The plan must state that the date has passed.

### Web

- **R48:** The job description page must show a "Real interviews" card: the rows of the job, "Add an interview date", edit and delete. For the nearest upcoming row it must show the competencies of the current week or of today, with a link to the plan.
- **R49:** The Progress page must show the same card for all rows. It must list upcoming rows by date, then passed `planned` rows, then closed rows, both newest date first. A row added there may have no job.
- **R50:** The plan must have its own page at `/job-interviews/{id}`.
- **R51:** On the plan page, each competency must link to its Competency Hub ("Study this gap") and to the first practice item that `level-practice.ts` picks for the profile and level, when there is one.
- **R52:** The plan page must show this line: "This plan is a suggestion. It is not a hiring prediction."
- **R53:** The card and the plan page must, for a passed date, ask "How did it go?" and offer: mark as done, change the date, or mark as cancelled.
- **R54:** The dashboard must show one line for the nearest upcoming row whose job is not archived: "{label} for {job title} in {n} days". It must say "today" or "tomorrow" for 0 and 1, and leave out "for {job title}" when there is no job. It must link to the plan.
- **R55:** With no such row, the dashboard must show no line.
- **R56:** A failed load of rows or of a plan must not break the job page, Progress, the dashboard or the plan page. The card and the plan page must show an error with "Try again". The dashboard must show no line.
- **R71:** For an unknown row, the plan page must show "This interview date was not found." with a link to Progress.
- **R57:** The delete action must ask for confirmation.

### Quality and docs

- **R58:** The plan, the card and the dashboard line must make no AI call.
- **R59:** The label and the round type must come only from the learner's input. The app must not copy them from a job description.
- **R60:** The new pages and cards must have no horizontal overflow at 390 and 1440 pixels, in the light and the dark theme.
- **R61:** `docs/DECISION_LOG.md` (D-161), `GLOSSARY.md`, `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, `docs/API_SPEC.md`, `docs/PRODUCT_SPEC.md` and `docs/SECURITY_PRIVACY.md` must describe the feature.
- **R67:** Logs must never hold the label or the interview date.
- **R68:** Tests must show that a competency whose mastery score reaches 60 leaves the current week and today, and that the next one takes its place. They must show that the current week and the study days hold the first queue competencies, with no gap in queue order.

## Decisions

- (default) One practice interview each week, and a full one in the last week (handoff Q6.1).
- (default) The dashboard shows the nearest date as one line (Q6.2).
- (default) A row may have no job description (Q6.3).
- (default) The plan has its own page, and the cards link to it. Reason: the practice links need server data, and one page serves all three entry points.
- (default) The last week is the week of the day before the interview. Reason: an interview on a Monday leaves no day in its own week.
- (default) Each read deals from the head of the live queue. Reason: a date-based position skips weak competencies when practised ones leave the queue. With no new evidence, the top priorities stay, because they are still the top priorities.
- (default) The Prep Brief item is one link. Reason: whether a brief is current depends on the resume and newer evidence, and the panel already shows that.
- (default) A delete of one row writes no tombstone and needs no recent sign-in, as other single learner rows do.
- (default) The job description of a row does not change after create.
- (default) Past weeks show at most the latest 8. Reason: the cost of the read.
- (default) A past count can go down, because a new rating of a drill replaces its old date. This drops handoff criterion "Past weeks do not change".
- (default) An interview date is a goal that the app stores. D-161 records this. Learning Activity stays free of goals and streaks.
- (default) A `design` round offers a normal practice interview until G10 exists. G10 changes it.
- (default) "How did it go?" changes the status only. G9 adds the record of questions.

## Out of scope

- Reminders, email, push messages and calendar files.
- The record of real questions and results (G9).
- The design round (G10).
- Readiness (G4).
- More than one plan style, or a plan that the learner edits.
