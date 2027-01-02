# G10 with G3: design round, design checklist and design board

**Tier:** Full · **Status:** built · **Branch:** feat/g10-design-round (from feat/interview-gaps)

Part of [the decomposition](./2026-12-26-interview-gap-features-decomposition.md). Design source: handoff [section 7B, G10](../../HANDOFF_INTERVIEW_GAP_FEATURES.md) and [section 7, G3](../../HANDOFF_INTERVIEW_GAP_FEATURES.md). Where this spec and the handoff disagree, this spec wins. The build starts after [G1](./2026-12-26-grading-check-set-design.md), [G2](./2026-12-26-behavioral-round-design.md), [G6](./2026-12-26-interview-date-plan-design.md), [G11](./2026-12-26-question-a-score-design.md) and [G4](./2026-12-26-interview-readiness-design.md) are merged.

## Goal

A standard Interview gives a design question about 5 minutes, and real design interviews give one problem 35 minutes or more. Success: a learner does one reviewed problem for 30 to 60 minutes in five stages, draws the design as a board that the AI reads, and the report shows which checklist items the design covered.

## Terms

- **Design round:** an Interview with `format` `design_round`. Each other Interview is **standard**.
- **Problem:** one design problem of a content file, with its checklist.
- **Available problem:** for a profile and level, a problem that supports the level, whose competency keys are all in the published profile version, and that is reviewed, or draft while `Features:DraftDesignProblems` is true.
- **Stage:** `requirements`, `high_level`, `deep_dive`, `failure` or `summary`, in this order.
- **Board:** the nodes and links that the learner saved with one answer.
- **Newest board:** the board of the newest answered Turn. It can be none.
- **Design context:** the problem title, goal, context and constraints, and the stage of a Turn.

## Requirements

Build in three steps, in this order: the round with text answers (R1 to R18), the checklist (R19 to R26), then the board with the List tab and then the Mermaid tab (R27 to R38). R39 to R45 follow with the step that they belong to.

### Content

- **R1:** `content/design-problems/dotnet-backend-engineer.json` and `ai-engineer.json` must each hold 4 problems in the format of handoff G10.4, embedded in the API as the prep bank is. Each of `mid`, `senior` and `architect` must have at least 2 problems in each file. Each problem must have `reviewStatus` `draft`.
- **R2:** Each problem must have one lead and at least one support competency of its profile's published version, and 6 to 10 checklist items for each level that it supports. Each item must have a unique id, a text, a stage, levels and one of the problem's competency keys. Each problem must have at least one source with an absolute `https` address. The build must open each address once and report a dead one.
- **R3:** A .NET test must check R2 and the schema, and `web/scripts/validate-content.mjs` must check the files too. A problem id must never be removed or reused. To retire a problem, its `reviewStatus` changes to `draft`.
- **R4:** `Features:DraftDesignProblems` must default to false, must be true in development and in the e2e scripts (`scripts/e2e-up.ps1` and `scripts/e2e-up.sh`), and must not be set in `deploy/cloudrun.env.json`. A test must fail when the deploy file sets it.

### Setup

- **R5:** `CreateInterviewInput` must take an optional `format`: `standard` (default) or `design_round`. Any other value must give 400 on `format`.
- **R6:** A design round must need channel `text`, a duration of 30, 45 or 60 minutes (45 when the request gives none), a level of `mid`, `senior` or `architect`, and an available problem. Else the request must give 400 with a fixed message on `channel`, `durationLimitMinutes`, `targetLevel` or `format`. A design round must ignore `targetCompetencyKey`.
- **R7:** `GET /api/v1/design-availability` must return each profile key that has an available problem, with its levels. It must return no problem content and need a signed-in user.
- **R8:** The server must choose the problem in this order: keep the available problems that the learner has not done at this level, or all of them when each is done; with a job description, keep those whose lead and support competencies match the most of its skills, when at least one matches; take a problem never done before one done, then the one whose newest Interview started longest ago, then file order. A problem is **done** when an Interview with it has a Turn.
- **R9:** The new Interview page must show a "Format" choice, "Standard" or "Design round", only when R7 returns a profile. With "Design round", it must offer only the allowed channel and durations, preselect 45 minutes, and show why the choice cannot be used for the chosen profile or level. `format` is a link parameter of the page and a part of the setup draft. It counts as a link value of G4 R25: a link that gives setup values and no `format` selects Standard. So the "Edit setup" link of a ready design round must carry `format`.

### Plan and stages

- **R10:** `interviews.format` must hold the format. The plan must hold the format, the problem id and the stages with their shares only for a design round, and must hold no problem text or checklist. A standard plan must have the same JSON fields as before.
- **R11:** A design round plan must hold the lead competency with weight 0.5 and the support competencies with equal shares of 0.5, and the question type mix `scenarioDesign` only. It must have no behavioral theme, opening question, closing question or STAR request. Each competency's minutes, target Turns, objective and scenario seeds come from its weight and the profile, as in a standard plan. The room must show the stage bar in place of the "Plan coverage" card.
- **R12:** The first Turn must be a fixed text with no AI call: the title, the goal, the context and "What do you want to know before you start?" Its stage is `requirements`.
- **R13:** The stage shares of the active time (the duration minus the 3 wrap-up minutes) must be 12%, 25%, 33%, 20% and 10%. The next Turn must go to the next stage when the active time has reached the end of the current stage, or the current stage has 4 Turns. Else it must stay. No stage is skipped, and no stage comes back. `summary` has no end time: it lasts until R14 or the hard limit, and the 3 wrap-up minutes belong to it.
- **R14:** When the `summary` stage has 4 Turns and the last one has an answer, the Interview must end as at the hard limit.
- **R15:** The server, not the model, must set each Turn's stage, competency, question type and follow-up flag. `requirements`, `high_level` and `summary` use the lead competency. `deep_dive` and `failure` Turns use the support competencies in one repeating order, which `failure` continues from `deep_dive`. The first Turn of a stage is primary and each later one is a follow-up. The follow-up cap of a competency does not apply.
- **R16:** The turn prompt of a design round must hold the design context, the instruction of the stage (handoff G10.4), the newest board, the new answer and the earlier answers in full. The earlier answers have a limit of 24,000 characters in total, and the oldest whole answers are left out first. It must tell the model to stay on the problem, to ask about the candidate's design, to give no solution and to name no checklist item. In `requirements`, it must tell the model to answer a scope question from the problem and to invent no constraint. It must never hold the checklist. It must hold none of the standard lines about a directive, a follow-up cap, the follow-up flag, the question type or a closing question.
- **R17:** Each evaluation of a design round Turn (the first, a retry, a Practice Drill and the G11 second check) must get the design context. A Learning Mode hint must get the design context too. The turn, evaluation and hint prompt versions must change. The prompts of a standard Interview must keep their text.
- **R18:** Comparable Interviews must also match on `format`. The Progress overview (`ProgressRules.BuildOverview`: trend, delta, dimension averages and recurring gaps) must use standard Interviews only; the recent reports list still shows design rounds. In G4, a design round is no counted report: `interviews`, `score`, the summary state, the `score` action and `rubricChanged` use standard Interviews only. Turns of a design round and drills made from them still count as competency evidence in `coverage`, `weak_skills`, mastery and Proficiency. A design round earns Signal Points as a standard Interview does.

### Design check

- **R19:** When the report of a design round is made, one separate AI call with the prompt version `design-check-1` and the schema `DesignCheck.schema.json` must mark each checklist item of the target level as `met`, `partial` or `missing`, with evidence. Its input is the problem, the level, the items, all answers with their stage and the newest board. Answers and board go inside the untrusted data fence. The call runs at the same time as the report call, in its own database scope, with a timeout of 60 seconds. A report retry runs it again.
- **R20:** The server must keep one entry for each item of the level, drop unknown ids, cut evidence to 300 characters, and mark an item that the model left out, or gave a bad status, as `missing` with "Not checked".
- **R21:** An item whose stage has no answered Turn must be `missing` with "You ended before this stage."
- **R22:** When the call fails or times out, the report must be saved, and must show "The design check did not run."
- **R23:** The result must be stored in the report JSON with each item's text, stage and competency key, so a later content change does not change an old report. A standard report must have no such field.
- **R24:** The design check must not change a dimension score or the overall score.
- **R25:** No API response before the completed report may have a field with the checklist, the list of constraints or the review status. The interviewer's and a hint's text may state a constraint, as R16 and R17 let them.
- **R26:** The report of a design round must group the questions by stage, then show "Design checklist" with each item, its status as a word (Met, Partly met, Missing) and its evidence. A missing item must have a "Study this gap" link to the competency hub of its competency.

### Board

- **R27:** An answer may carry a board (handoff 7.3.2). The server must accept it only for a design round with channel `text`, else 400 on `board`.
- **R28:** The server must reject a board with more than 30 nodes or 60 links, a node label outside 1 to 60 characters, a link label over 60, a note over 200, a node id that is not unique or does not match `^n[0-9]{1,3}$`, an unknown kind or mode, a `mermaidText` over 4,000 characters, or a serialized board over 8,000 characters without `mermaidText`. The error messages must hold no user text. For the 8,000 limit the message is "The board is too large. Shorten labels or notes." After a 400 on `board`, the room must show the message of the field and keep the answer and the board editable, and the next submit sends both again.
- **R29:** The server must trim labels and notes, replace line breaks in them with a space, drop links to unknown ids and repeated links, and store a board with no node as null. An answer still needs at least 1 character of text.
- **R30:** The board must be stored in `interview_turns.answer_board` with its Turn, returned in the Turn, transcript and report views, and held in the account export.
- **R31:** The board text of handoff 7.3.4 must go into the evaluation of its Turn (also a retry and the G11 second check), and the newest board into the turn prompt, the report prompt and the design check, always inside the untrusted data fence. `mermaidText` must go into no prompt. The report prompt version must change. The evaluation of a Practice Drill from a design round Turn must get the source board, marked as the board of the original answer.
- **R32:** When the new answer has a board, the turn prompt must tell the model that a follow-up asks about one named component or link.
- **R33:** From the `high_level` stage on, the Interview room must show the board under the answer box. It must be kept in the local answer draft, also while the answer text is empty, and each new Turn must start with the newest board.
- **R34:** The List tab must add, edit and remove components (with their notes) and links with the keyboard and labelled controls, show a preview with `MermaidDiagram` and show the node and link counts against the limits. The preview must show a label that holds HTML or Mermaid syntax as plain text.
- **R35:** The Mermaid tab must accept the flowchart subset of handoff 7.3.8 with its mapping, after a 400 ms pause. An unsupported or bad line must show "Line {n}: …" and keep the last good board. The tab must show the supported subset with one example. An answer sends the last good board; text that still waits for the pause is read first. It sends `mermaidText` only when that text gave that board with no error.
- **R36:** A kind set and a note written in the List tab must stay while the Mermaid id of the node stays. Opening the Mermaid tab must keep the learner's text when the List tab changed nothing. A List tab change makes the text old: the answer then sends no `mermaidText`, and the Mermaid tab writes the board as Mermaid, after a confirmation when the old text has comments. When the learner declines, the tab keeps the old text, says "This text is older than the list." and changes the board only after the learner edits it.
- **R37:** A diagram made in the Mermaid tab and the same diagram made in the List tab must give the same board.
- **R38:** The review and the report must show each board read-only, with a text list of its components and links.

### Views

- **R39:** The Interview room of a design round must show the problem title, goal and context, and a stage bar with the current stage and its time left. The time left of a stage is never below 0:00, and `summary` shows the time left of the Interview. A stage change must be announced to screen readers.
- **R40:** Each list and header that names an Interview by its profile (history, Interview page, report, Progress, dashboard) must show "Design round" for one.
- **R41:** A Practice Drill from a design round Turn must show the problem title and goal above the question, and the source board read-only when there is one. The drill answer is text only.
- **R42:** Each view must work for a Turn, report or plan with no format, stage, board or design check, and at 390 and 1440 pixels in both themes without horizontal overflow or color-only meaning.

### Grading check

- **R43:** `tests/grading-checks/design-check.json` must hold, for each problem, a `strong`, an `adequate` and a `weak` round for one of its levels, with its round id, profile key, problem id, level, answers by stage, an optional board and `expectedChecklist`, all with `labelStatus` `draft`. It has its own schema, `schema/design-check.schema.json`. The G1 rules for profile check files (schema, profile version, competencies, minimum samples) do not apply to it. A unit test must check the file against its schema, and that each `expectedChecklist` names each item of the round's level.
- **R44:** The G1 runner must have a `--design-check` option that runs only these rounds with the design check prompt and writes its own result file, in `tests/grading-checks/results/design-check/`: the design check prompt version, the model, the repeats, each round id and hash, the valid output and one overall **checklist agreement**, the share of expected statuses that the calls matched (a failed call matches none). The round hash is the SHA-256 of the round's profile key, problem id, level, answers, board and `expectedChecklist`, and of the problem statement, constraints and checklist items of that level. A run with agreement below 0.8 exits with code 1. `--accept` and the G1 gate test must refuse a design check result when a round id is absent, a hash differs, the repeats are under 3, the valid output is below 95% or the agreement is below 0.8. The gate test must also fail when no accepted design check result has the current prompt version and the current model. The evaluation result and its gate stay as G1 defines them.
- ~~**R45:** The build must commit an accepted result for the new evaluation prompt version and `design-check-1` from a real run, as two runs, each within the G1 cost limit, `acceptedBy` as G1 R26. When checklist agreement is below 0.8, the build can improve the prompt or correct a wrong expected status and run again, three runs at most. If it stays below 0.8, G10 must not merge, and the build reports it.~~ (waived, see Decisions)

### Docs

- **R46:** `docs/API_SPEC.md`, `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, `docs/AI_INTEGRATION.md`, `docs/AI_INTERVIEWER_GUIDELINES.md`, `docs/SECURITY_PRIVACY.md`, `docs/PRODUCT_SPEC.md`, `docs/DESIGN_SYSTEM.md`, `docs/CONTENT_VALIDATION.md`, `docs/COST_MODEL.md`, `docs/DECISION_LOG.md` (D-157 board and checklist, D-163 design round) and `GLOSSARY.md` (**Design round**, **Design board**, **Design checklist**, and the changed entries **Comparable Interviews** and **AI Answer Coach**) must describe the feature.

### Interview date plan

- **R47:** For round type `design` in the G6 interview date plan, when the plan's profile and level have an available problem (R7), the weekly and the full practice interview must link to a design round, with the G6 durations of 30 and 45 minutes. The short practice interview stays a normal practice Interview of 15 minutes. With no available problem, all three stay normal.

## Decisions

- (user, 2026-12-26) R45 is waived: there are no Gemini credits. G10 ships with `answer-eval-8` and `design-check-1`, both with `gemini-4-hydrogen`, not measured. For these two pairs only, the waiver suspends the R44 sentence that the gate test must fail with no accepted result, and the same rule of G1 R23 that R44 keeps for the evaluation. The gate tests skip with that reason until a result for each pair is committed. A later prompt version or model must pass the gate.
- (default) When checklist agreement is below 0.8, a better prompt or a corrected expected status can be tried, three runs at most. Prompt changes stay uncommitted until a run passes, because a new prompt version is not waived. If no run passes, the code stays on `design-check-1`, set every problem to `draft`, so production offers no design round, and record the failed run in `docs/DECISION_LOG.md`. `--accept` refuses such a result, so the gate test keeps showing NOT MEASURED and that log row is the record.
- (user) The handoff's design applies.
- (default) Q3.1: a list editor, no drag and drop canvas. Q3.2 and Q3.3: no photo upload and no `subgraph`. Q3.4: the checklist shows only in the report. Q3.5: standard Interviews get no board and no checklist.
- (default) Q10.1: reviewed problems only. Q10.2: the lengths and shares of the handoff. Q10.3: no voice. Q10.4: Signal Points as for a standard Interview.
- (default) All 8 problems ship as `draft`, because only a person can approve them. Production offers no design round until then, so the Format choice does not show there.
- (user, 2027-01-02) On in production before a person reviewed the problems (D-182). This replaces the line above and the last sentence of R1: each problem is `released`. In R3, R9 and "Available problem", `released` counts as `reviewed`.
- (default) `Features:DraftDesignProblems` lets development and the tests use draft problems.
- (default) There is no What's New entry and no sample report change in this release, because learners cannot use a design round yet. Both follow the owner's review.
- (default) The plan holds only the problem id, so no response that returns the plan can leak the checklist.
- (default) The 4 Turn cap also applies to `summary`, so a round has at most 20 Turns.
- (default) The consent notice already covers "your answers", so its version does not change. The owner checks this.

## States and quality needs

| State | Behaviour |
|---|---|
| No available problem | No Format choice, or 400 (R6, R9) |
| Problem retired while its Interview is open | The Interview continues, because it loads by id |
| Pause, resume, budget stop, 7-day recovery | As for a standard Interview; stage time is active time |
| Ended early | The check runs, and R21 applies |
| Ended with no answer | The report fails as today, with no design check |
| Design check fails | R22, and there is no retry of the check alone |
| Old Interview | Standard, with no stage, board or check (R42) |

- **Data:** one additive migration (`interviews.format` with default `standard` and a check, `interview_turns.design_stage` and `answer_board`), with a Down test. Deletion removes the columns with their rows. Tombstones do not change.
- **Deploy and rollback:** additive, in the order migration, API, web. A rollback of the migration deletes the stored boards and formats. An old web client sends no format. A new web client with an old API shows no Format choice.
- **Security:** board text is untrusted data and is never logged. Mermaid keeps `securityLevel: "strict"`.
- **Cost:** a round has at most 20 Turns plus one design check call. The grading check grows by 72 calls.
- **Tests:** unit, integration and web tests as in handoff 7.5 and G10.6, and one e2e design round with a board.

## Out of scope

- Voice design rounds, a drag and drop canvas, photo upload, Mermaid groups and other diagram types.
- A board or a checklist in standard Interviews.
- Problems for other profiles.
- Approving the problems, and what follows from it in production.
