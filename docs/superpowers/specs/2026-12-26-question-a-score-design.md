# G11: question a score

**Tier:** Full · **Status:** approved · **Branch:** feat/g11-question-a-score (from feat/interview-gaps)

Part of [the decomposition](./2026-12-26-interview-gap-features-decomposition.md). Design source: [handoff section 7B, G11](../../HANDOFF_INTERVIEW_GAP_FEATURES.md). Where this spec and the handoff disagree, this spec wins. The build starts after [G2](./2026-12-26-behavioral-round-design.md) is merged. G1 and G12 are needed too: G2 already needs G1, and G12 is merged.

## Goal

A learner cannot act when a score or a question looks wrong. Success: the learner can have one answer graded again and see both results, and can tell the owner that a piece of content is wrong.

## Terms

- **First check:** the stored evaluation of a Turn when its score check runs. The report shows that evaluation.
- **Score check:** the second grading of the same answer, with its comparison.
- **Common dimensions:** the dimensions that the first check and the score check both assessed.
- **Tolerance:** `ScoreCheckRules.OverallTolerance`.

## Requirements

### Score check

- **R1:** A new table `score_checks` must hold `id`, `user_id`, `interview_id`, `turn_id` (unique), `reason` (`too_low`, `too_high`, `not_what_i_said`, `other`), `first_scores` and `second_scores` (jsonb: dimensions, strengths, weaknesses), `first_model_id`, `first_prompt_version`, `first_overall` and `second_overall` (numeric(4,2), nullable), `agreement` (`agree`, `differ`, `not_comparable`), `model_id`, `prompt_version` and `created_at`. `user_id`, `interview_id` and `turn_id` must cascade on delete.
- **R2:** `POST /api/v1/interviews/{id}/turns/{turnId}/score-checks` with `{ reason }` must make one score check and return it. It must require a signed-in user and the antiforgery token. An Interview or Turn of another user, or an unknown one, must give 404. An unknown reason must give 400.
- **R3:** When the Interview is not ended, has no completed report, or the report has no evaluation for the Turn, the route must give 409 `SCORE_CHECK_UNAVAILABLE`.
- **R4:** When the Turn already has a score check, the route must return it and make no AI call. Two requests at the same time can each make a call. Only one result is stored, and both requests must return it.
- **R5:** The AI call must use `EvaluationPrompts.SystemInstruction`, `EvaluationPrompts.UserContent` and the evaluation schema. Every field of `EvaluationPromptInput` must be the one that `AnswerEvaluationService` builds for that Turn, which includes the mapped skills, the target level, the competency text, the hints and the follow-up flag. The rubric and the judged level must be the ones that the first check stored. When an evaluation of that Turn asks for a STAR rating, this call must ask too and drop the rating. The call must not send the first scores or the reason.
- **R6:** A missing AI key, consent or budget must give the same errors as other AI routes. A failed call or an unusable result must store nothing.
- **R7:** The overall value of each check must be the weighted mean of the common dimensions, with the weights of the rubric, rounded to 2 places with midpoints away from zero.
- **R8:** `agreement` must be `agree` when the two rounded overall values differ by less than the tolerance and no common dimension differs by 2 or more. Else it must be `differ`. With no common dimension it must be `not_comparable`, and both overall values are null.
- **R9:** The tolerance must be the larger of 1.0 and the **Noise limit** of the G1 **Baseline** (both terms as the [G1 spec](./2026-12-26-grading-check-set-design.md) defines them). It is a constant in the code, and a unit test must fail when the constant and the committed Baseline do not agree with this rule.
- **R10:** A score check must change no report, evaluation, skill assessment, mastery, Proficiency, trend, readiness, Signal Points, directive or Practice Drill.
- **R11:** The report response must hold, for each evaluation, its score check or null, and `firstCheckOutdated`: true when `first_prompt_version` or `first_model_id` of the score check differs from its `prompt_version` or `model_id`.

### Score check in the web app

- **R12:** Each question of the per-question review that has an evaluation and no score check must have a quiet "Check this score again" action that asks for the reason: "The score is too low", "The score is too high", "This is not what I said" or "Another reason". When the question has a score check, the result of R14 must take the place of the action.
- **R13:** For "This is not what I said", the page must show the stored answer, say "The score uses this text." and ask for a second click before it sends.
- **R14:** A stored score check must show one table with both scores of each dimension, the new strengths and weaknesses, "Not assessed" where a check did not assess a dimension, and "Both checks agree.", "The two checks do not agree. Trust this score less." or "These checks cannot be compared."
- **R15:** When `firstCheckOutdated` is true, the first score must show "The first check used an older version."
- **R16:** A report with scores must show "An AI gives these scores. It can be wrong."
- **R17:** Without a Gemini key, the action must be disabled with the usual settings link. A failed request must keep the chosen reason and show the existing error state with "Try again".
- **R18:** The sample report must show the R16 line and no score check action.

### Content reports

- **R19:** A new table `content_reports` must hold `id`, `user_id` (cascade), `content_type` (`prep_bank`, `interview_drill`, `coding_challenge`, `glossary_term`), `content_id` (varchar 200), `reason` (`wrong`, `unclear`, `out_of_date`, `broken_link`), `note` (varchar 500, nullable) and `created_at`, unique on `(user_id, content_type, content_id)`.
- **R20:** `PUT /api/v1/content-reports` must store a report and make no AI call. It must require a signed-in user and the antiforgery token. A second report for the same item must replace reason, note and `created_at`.
- **R21:** `content_id` must be `{profileKey}:{questionId}` for `prep_bank`, `{profileKey}:{drillId}` for `interview_drill`, the challenge key for `coding_challenge` and the term id for `glossary_term`. An item that does not exist must give 404. An unknown type or reason, or a note over 500 characters, must give 400 with the field name.
- **R22:** A request that would make more than 20 reports of one user with `created_at` on the current UTC day must give 429 `CONTENT_REPORT_LIMIT`. The limit must hold for concurrent requests.
- **R23:** A "Report a problem" action must show on the revealed answer of a Prep Bank question and of an Interview Drill on `/drills`, on a challenge on `/coding` and on a term on `/glossary`. Its form must say "The app owner reads this note. Do not write private details." It must confirm a sent report, and keep the input after a failure.
- **R24:** `docs/runbooks/content-reports.md` must give a read-only query for the reports that shows no user id.

### Data and docs

- **R25:** Account export must hold both tables. Account deletion, "Delete all data", Interview deletion (score checks), the tombstone replay script and the e2e test reset must remove them.
- **R26:** No log, search result, leaderboard or usage row can hold a note, an answer or a score check result.
- **R27:** `docs/DECISION_LOG.md` (D-164), `docs/API_SPEC.md`, `docs/PRODUCT_SPEC.md`, `docs/AI_INTEGRATION.md`, `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, `docs/SECURITY_PRIVACY.md` and `GLOSSARY.md` (**Score check**, **Content report**) must describe both.

## Decisions

- (user) The handoff's design applies.
- (default) Q11.1: a score check changes nothing, so a learner cannot ask again until a score goes up.
- (default) One score check for each Turn keeps the cost small.
- (default) The first check is the stored evaluation that the report shows, because the learner disputes what they see.
- (default) STAR ratings are not compared and not shown in a score check. The check is about scores.
- (default) The first scores are copied into the row, so a later re-evaluation does not change the comparison.

## States and quality needs

| State | Behaviour |
|---|---|
| Report pending or failed | No action on the page. The route gives 409 (R3) |
| Turn skipped or not evaluated | No action for it |
| The second check assesses other dimensions | Only common dimensions are compared (R7, R8) |
| Two tabs ask at once | One stored result (R4) |
| Prompt or model changed | R15 |
| Reported item removed from content later | The report row stays |
| Offline or failed request | R17, R23 |

- **Deploy and rollback:** an additive migration. Deploy the migration, then the API, then the web app. A rollback drops the two tables, which deletes the stored score checks and content reports.
- **Cost:** at most one reasoning call for each Turn.
- **Privacy:** notes can hold personal data. Only the owner reads them, and they are in export and deletion.
- **Performance and observability:** not applicable.

## Out of scope

- A score check of a Practice Drill, an Answer Coach result or a voice recording.
- A change of the report or of progress from a score check.
- An admin page for content reports.
- Reports on lessons, reference documents and Career Profiles.
- A report action on `/review`, on the competency hub and in search results.
