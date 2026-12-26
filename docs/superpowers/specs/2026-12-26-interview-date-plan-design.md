# Interview date and plan for a job

**Tier:** Full · **Status:** draft · **Branch:** feat/g6-interview-date-plan (from feat/interview-gaps)

## Goal

A learner with a real interview date has no plan for the days before it. Let the learner save the date for a job, and show a plan from today to that date. The plan uses evidence that the app already has. Success: a learner sees what to practise this week, or today when the interview is near.

Source: section "G6: Interview date and plan for a job" in [HANDOFF_INTERVIEW_GAP_FEATURES.md](../../HANDOFF_INTERVIEW_GAP_FEATURES.md).

"Today", "week" and "date" in this spec mean Asia/Manila (UTC+8). A week runs from Monday to Sunday.

## Requirements

### Data

- R1. A new table `job_interviews` must hold one row for each real interview.
- R2. The columns must be: `id` (uuid), `user_id`, `job_description_id` (nullable), `career_profile_key` (varchar 120), `target_level` (varchar 20), `label` (varchar 80), `round_type` (varchar 20), `interview_date` (date), `hours_per_week` (int), `status` (varchar 20), `created_at`, `updated_at`.
- R3. `user_id` must reference `users` and `job_description_id` must reference `job_descriptions`, both with cascade delete.
- R4. Each learner must see and change only their own rows. A row must not point at a job description of another user.
- R5. The migration must have a `Down` method that drops the table, and a test for it.
- R6. Account export must hold the rows. "Delete all data", account deletion, the tombstone replay script and the e2e test reset must remove them.
- R7. A deletion of a job description must delete its rows.

### API

- R8. The API must serve `GET /api/v1/job-interviews`, `POST /api/v1/job-interviews`, `PUT /api/v1/job-interviews/{id}`, `DELETE /api/v1/job-interviews/{id}` and `GET /api/v1/job-interviews/{id}/plan`.
- R9. Each route must require a signed-in user. Each write route must require the antiforgery token.
- R10. The list must hold all rows of the user, ordered by `interview_date`, then `created_at`. Each item must hold the job title (or null) and whether the job is archived.
- R11. `label` must have 1 to 80 characters after trimming.
- R12. `round_type` must be `screening`, `technical`, `design`, `behavioral`, `final` or `other`.
- R13. `target_level` must be `junior`, `mid`, `senior` or `architect`.
- R14. `career_profile_key` must be a published Career Profile.
- R15. `hours_per_week` must be 1 to 40. It must default to 5.
- R16. `status` must be `planned`, `done` or `cancelled`. A new row must be `planned`.
- R17. A new date, on create or on a change, must be from today to 365 days after today. An unchanged past date must stay valid on update.
- R18. A validation error must give 400 with the field name.
- R19. An unknown job description, or one of another user, must give 404. An unknown row must give 404.
- R20. `job_description_id` must be set only on create. It may be null.
- R21. The 31st row of a user must give 409 `JOB_INTERVIEW_LIMIT_REACHED`. The limit must hold for concurrent requests.

### Competency queue

- R22. `InterviewDatePlanRules` (in `InterviewCoach.Application/Progress`) must compute each plan on read. The app must store no plan.
- R23. The queue must hold each competency of the row's profile at most once, at its first position in this order:
  1. competencies of real questions that went badly in an earlier round of the same job (this list is empty until G9 exists);
  2. competencies that match the gaps of the newest Prep Brief for the job and the same profile;
  3. competencies with a mastery score below 60;
  4. competencies with no assessed evidence;
  5. competencies that are due for review.
- R24. Group 2 must use the Prep Brief matches of kind `gap`, then of kind `requirement`, in content order.
- R25. Groups 3, 4 and 5 must order by coverage weight, highest first, then by profile order.
- R26. If all groups are empty, the queue must hold all competencies of the profile, lowest mastery score first.
- R27. The mastery score and review date of a competency must equal the values that the Learning Plan computes for it.
- R28. Self-ratings must not change the queue.

### Long plan (7 or more days away)

- R29. The plan must list weeks from the current week to the week that holds the day before the interview.
- R30. If there are more than 26 weeks, the plan must list the first 25 and the last one, and state how many weeks it does not show.
- R31. Each week except the last must list competencies from the queue: 2 for 1 to 3 hours each week, 3 for 4 to 8, and 4 for 9 or more.
- R32. The weeks must take competencies from the queue in order, and start again at the head when the queue ends.
- R33. The last week must hold no new competency. It must list the competencies of the earlier weeks, or the first ones of the queue when there is no earlier week.
- R34. Each week except the last must offer one practice interview. The last week must offer one full Interview Mode interview.

### Short plan (0 to 6 days away)

- R35. The plan must list one entry for each day from today to the interview date.
- R36. Today's entry must start with the Prep Brief of the job: "Read" when one exists, else "Make". A row without a job must have no Prep Brief item.
- R37. The plan must spread the first 3 queue competencies, in order and round-robin, over the days before the interview except the last of those days. With one such day, that day holds all of them.
- R38. A day before the interview with no new competency must list the earlier ones for review.
- R39. With 2 or more days before the interview, the last of those days must offer one short practice interview.
- R40. The interview day must list only the Prep Brief (if the row has a job) and the competencies with a mastery score below 60. It must offer no practice.
- R41. When the interview is today, the plan must hold only the interview day.

### Practice and history

- R42. A round type of `behavioral` or `final` must give each offered interview 30 minutes or more. Other round types must give the short practice interview 15 minutes and the weekly one 30 minutes. The full interview must have 45 minutes.
- R43. An offered interview must open `/interviews/new` with the profile, level, duration, mode and job description already selected. The full interview must use Interview Mode, and the others Learning Mode.
- R44. For each past week since the row's creation, at most the latest 8, the plan must show the Learning Activity total and the ended interview count. The counting rules must be those of `GET /api/v1/progress/activity`.
- R45. The plan must not show "missed" or a streak.
- R46. A row with status `done` or `cancelled` must have no weeks and no days in its plan.
- R47. A `planned` row with a past date must have no weeks and no days, and the plan must state that the date has passed.

### Web

- R48. The job description page must show a "Real interviews" card: the rows of the job, "Add an interview date", edit and delete, and for the nearest planned row the competencies of the current week or of today, with a link to the plan.
- R49. The Progress page must show the same card for all rows, nearest planned date first. A row added there may have no job.
- R50. The plan must have its own page at `/job-interviews/{id}`.
- R51. On the plan page, each competency must link to its Competency Hub ("Study this gap") and to the first practice item that `level-practice.ts` picks for the profile and level, when there is one.
- R52. The plan page must show this line: "This plan is a suggestion. It is not a hiring prediction."
- R53. The card and the plan page must, for a passed date, ask "How did it go?" and offer: mark as done, change the date, or mark as cancelled.
- R54. The dashboard must show one line for the nearest `planned` row whose date is today or later and whose job is not archived: "{label} for {job title} in {n} days". It must say "today" or "tomorrow" for 0 and 1, and leave out "for {job title}" when there is no job. It must link to the plan.
- R55. With no row, the dashboard must show no line.
- R56. A failed load of rows must not break the job page, Progress or the dashboard. The card must show an error with "Try again".
- R57. The delete action must ask for confirmation.

### Quality and docs

- R58. The plan, the card and the dashboard line must make no AI call.
- R59. The label and the round type must come only from the learner's input. The app must not copy them from a job description.
- R60. The new pages and cards must have no horizontal overflow at 390 and 1440 pixels, in the light and the dark theme.
- R61. `docs/DECISION_LOG.md` (D-161), `GLOSSARY.md`, `docs/DATABASE_SCHEMA.md` and `docs/database/schema.sql` must describe the feature.

## Decisions

- (default) One practice interview each week, and a full one in the last week (handoff Q6.1).
- (default) The dashboard shows the nearest date as one line (Q6.2).
- (default) A row may have no job description (Q6.3).
- (default) The plan has its own page, and the cards link to it. Reason: the practice links need server data, and one page serves all three entry points.
- (default) The last week is the week of the day before the interview. Reason: an interview on a Monday leaves no day in its own week.
- (default) A delete of one row writes no tombstone and needs no recent sign-in, as other single learner rows do.
- (default) The job description of a row does not change after create.
- (default) Past weeks show at most the latest 8. Reason: the cost of the read.
- (default) An interview date is a goal that the app stores. D-161 records this. Learning Activity stays free of goals and streaks.
- (default) A `design` round offers a normal practice interview until G10 exists. G10 changes it.
- (default) "How did it go?" changes the status only. G9 adds the record of questions.

## Out of scope

- Reminders, email, push messages and calendar files.
- The record of real questions and results (G9).
- The design round (G10).
- Readiness (G4).
- More than one plan style, or a plan that the learner edits.
