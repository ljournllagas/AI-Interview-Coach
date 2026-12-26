# G2: behavioral round with STAR scoring

**Tier:** Full · **Status:** built · **Branch:** feat/g2-behavioral-round (from feat/interview-gaps)

Part of [the decomposition](./2026-12-26-interview-gap-features-decomposition.md). Design source: [handoff section 5](../../HANDOFF_INTERVIEW_GAP_FEATURES.md). Where this spec and the handoff disagree, this spec wins. The build starts after the G1 grading check set is merged. G12 (the sample report) is already merged into the base branch.

## Goal

Technical Career Profiles give no behavioral questions, but real Mid, Senior and Architect interviews have a behavioral round, and people speak in it. Success: a new text or voice Interview at these levels asks about common themes such as conflict and failure, starts and ends as a real interview does, and the report shows which STAR parts each theme answer had.

## Terms

- **Behavioral theme:** one of the eight fixed subjects in R1.
- **Behavioral key:** a `competency_key` that starts with `behavioral.`.
- **Theme Turn:** a primary Turn whose key is a behavioral theme.
- **Opening question:** "Tell me about yourself and why this role fits you."
- **Closing question:** "What questions do you have for me about the role or the team?"
- **Themed plan:** an Interview plan with one or more behavioral themes.
- **Voice question:** the one fixed sentence that voice uses for a behavioral theme (R1).
- **Fixed question:** the opening question, the closing question or a voice question.
- **Remaining minutes:** the remaining active minutes, as the Interview code computes them now.

## Requirements

### Themes and plan

- **R1:** `BehavioralThemes` in `InterviewCoach.Application/Interviews` must hold, in this order, `behavioral.conflict`, `behavioral.failure`, `behavioral.ownership`, `behavioral.influence`, `behavioral.pressure`, `behavioral.ambiguity`, `behavioral.feedback` and `behavioral.achievement`, each with the "asks about" text of handoff 5.3.1 and a display name `Behavioral: <word after the dot>`. It must also hold `behavioral.introduction` (display name `Introduction`) and `behavioral.your-questions` (`Your questions`). Each theme must hold this voice question:

| Theme | Voice question |
|---|---|
| conflict | Tell me about a time you disagreed with a colleague or a manager, and what you did. |
| failure | Tell me about a mistake or a failed delivery of yours, and what you changed after it. |
| ownership | Tell me about a problem you took on without being asked, and what you did. |
| influence | Tell me about a decision you changed without having authority over it, and how you did it. |
| pressure | Tell me about a time you worked under a hard deadline or during an incident, and what you did. |
| ambiguity | Tell me about work where the requirements were unclear or kept changing, and what you did. |
| feedback | Tell me about difficult feedback that you gave or received, and what happened next. |
| achievement | Tell me about the work you are most proud of, and what your part in it was. |

- **R2:** The plan JSON must hold `behavioralThemes`, a list of keys. A plan without the field must read as an empty list.
- **R3:** When the profile's `questionTypeMix` for the starting level has no `behavioral`, the planner must set the number of themes from this table. Else it must set 0.

| Starting level | Duration under 30 min | 30 min | 45 min or more |
|---|---|---|---|
| junior | 0 | 0 | 0 |
| mid | 0 | 1 | 1 |
| senior, architect | 0 | 1 | 2 |

- **R4:** `ai_assessed` must use the `mid` row.
- **R5:** The planner must choose the themes that the learner answered least recently, over all Interviews of the learner with every profile. A theme that was never answered comes first. Ties follow the order of R1.
- **R6:** For a themed plan, the planner must subtract 3 minutes for each theme and 2 minutes for the opening question before it chooses the number of competencies and their minutes. `activeMinutes` of the plan must stay as before. So a 30-minute `mid` plan has 4 competencies, and a 45-minute `senior` plan has 6, when the profile has that many.

### Text Interview

- **R7:** The first question of a themed plan must be the opening question, with key `behavioral.introduction`, type `behavioral` and no AI call.
- **R8:** `InterviewPlanner.RequiredTheme` must return the first plan theme that has no Turn when the remaining minutes are at most 3 + 3 × (number of plan themes with no Turn). Else it must return null.
- **R9:** When a theme is required and R11 does not apply, the next question must have the theme key and type `behavioral`, and must not be a follow-up. The prompt must ask for one behavioral question about the theme text, and must say that the candidate can use a work, project or study example.
- **R10:** For a required theme or a theme follow-up, turn validation must accept only the type `behavioral`. After a second wrong type, the fallback Turn must have the theme key and type `behavioral`. It is a follow-up only when a theme follow-up was asked for.
- **R11:** When the plan is themed, the remaining minutes are at most 3, the closing question was not asked and at least one theme Turn exists, the next question must be the closing question, with key `behavioral.your-questions`, type `behavioral` and no AI call. With no theme Turn yet, the theme of R9 comes first and the closing question follows.
- **R12:** After the learner answers the closing question, the Interview must end as it does at the hard limit: no further question, and the report starts. No path of the text channel can add a Turn then: "continue in text" (also after a voice closing answer) and a repeated answer request must end the Interview the same way. While the Interview stays in voice, it ends as it does now.
- **R13:** A theme Turn can have at most one follow-up, only when no theme is required and R11 does not apply. The follow-up keeps the theme key and type `behavioral`. The opening question must have no follow-up. In text and voice, the competency choice and the follow-up counts for competencies must ignore Turns with a behavioral key.

### Voice Interview

- **R14:** For a themed plan, the voice system instruction must tell the model to: ask the opening question first; then ask the voice question of each plan theme, in plan order; say each fixed question word for word; say that a work, project or study example is fine; ask no follow-up on these questions; then continue with the technical topics; and, before the completion sentence, ask the closing question once, wait for the answer and not answer the candidate's questions. When the Interview already has Turns, the instruction must not ask for the opening question or for a theme that a Turn already has, except as R16 says. `VoicePrompts.PromptVersion` must be `voice-live-3`, and the instruction must stay within 8,000 characters.
- **R15:** In a themed voice Interview, a Turn whose question contains a fixed question of the plan must get its behavioral key. The comparison ignores case and punctuation, as the completion sentence check does. When a question contains more than one, the one that comes last in the question wins. Other Turns get their key as they do now.
- **R16:** When a voice session of a themed plan starts and the last Turn has no answer, the instruction must tell the model to ask the question of that Turn again first, and to ask the closing question only after the candidate has answered it. This wins over the wrap-up rule of R17, also when that question is a theme. For a Turn with a behavioral key, the question is the fixed question of the key. For another Turn, it is the stored question, fenced as untrusted data.
- **R17:** For a themed plan, the app must send no steering note while a plan theme has no Turn, except the wrap-up note. While no Turn has the key `behavioral.your-questions`, the wrap-up note and the instruction of a session that starts with `WrapUpMinutes` or less left must say: ask no theme (R16 is the one exception); if you have not asked the closing question yet, ask it once, word for word; after the candidate answers it, say the completion sentence. After that Turn exists, both are as they are now.
- **R18:** A Turn that voice makes with a behavioral key must have type `behavioral`. Other voice Turns stay `live_voice`.
- **R19:** A voice session that starts after the closing question has an answer must not tell the model to ask it again.
- **R20:** When the plan's `questionTypeMix` has `behavioral`, the voice system instruction must include a behavioral instruction.

### STAR scoring

- **R21:** The evaluation must ask for `star` only when the question type is `behavioral`, the Turn is not a follow-up and the key is not `behavioral.introduction` or `behavioral.your-questions`. This also applies to Practice Drills. A drill is a follow-up when its source Turn is one. A drill with no source Turn counts as primary.
- **R22:** `Evaluation.schema.json` must hold the optional `star` object of handoff 5.3.5. The prompt must tell the model to rate each part from the answer only, to leave `star` out when the question is not behavioral, and to put a short quote or paraphrase in `evidence`. `EvaluationPrompts.PromptVersion` must be `answer-eval-7`.
- **R23:** `EvaluationValidation.Normalize` must drop `star` when R21 did not ask for it. It must drop the whole object when a part is absent or its rating is not `missing`, `weak` or `clear`. It must cut `evidence` to 300 characters. It must leave out an `ownership` that is not `own`, `mixed` or `team`.
- **R24:** A stored `star` must hold `completeness`, computed by the server as clear parts + 0.5 × weak parts.
- **R25:** `star` must be stored in the existing `scores` JSON, with no migration. An evaluation without it must read as before.
- **R26:** The report response, the Practice Drill response and the original evaluation in the drill response must return `star` or null.
- **R27:** The overall score and the dimension scores must be the same with and without `star`.
- **R28:** The evaluation prompt for the opening answer must judge relevance to the role and length. For the closing answer it must judge whether the questions are specific and useful. Neither prompt can ask for a past example or STAR order. Theme answers keep the current behavioral lines.

### Effect on other data

- **R29:** A Turn with a behavioral key must change no mastery and no Proficiency.
- **R30:** The evaluation of a behavioral-key Turn must store the directive of type `none`, so that later questions use no older directive. The judged level of an `ai_assessed` Interview must ignore behavioral-key evaluations. The report's "Work on your weakest answer" action must not choose the opening or closing answer.
- **R31:** A hint and an explanation on a behavioral-key Turn must give a result, not an error.

### UI

- **R32:** For an evaluation with `star`, the report must show a "STAR structure" row with four labelled chips (Situation, Task, Action, Result), each with the word `Missing`, `Weak` or `Clear` and its evidence. It must not use color alone. Without `star` there is no row.
- **R33:** The row must show "Your own actions: Clear" (`own`), "Your own actions: Partly. Say what you did yourself." (`mixed`) or "Your own actions: Not shown. Say what you did yourself." (`team`), and "Measurable result: Yes" or "Measurable result: No. Give a number or a concrete outcome." An absent value shows no line.
- **R34:** Each evaluation that the Practice Drill page shows with `star` must show the same row.
- **R35:** Each view that shows a competency name for a Turn, a drill or an evaluation must show the R1 display name for a behavioral key, never the raw key.
- **R36:** The text answer box for a `behavioral` Turn, and for a `behavioral` Practice Drill, must show "Do not use names of real people or companies."
- **R37:** The sample report must show a themed interview as the planner makes it: the opening question, one theme question (`behavioral.conflict`) with a STAR row, the closing question and at most 4 competencies over 22 minutes. Behavioral keys are exempt from the G12 rules that each competency key is a competency of the profile (G12 R14) and is in the covered list (G12 R36), and they stay out of the sample's coverage.

### Grading check

- **R38:** `dotnet-backend-engineer.json` must hold 6 more samples: 2 theme questions, each with a `strong`, an `adequate` and a `weak` answer, each with `expectedStar` (a rating for each of the four parts) and `labelStatus` `draft`.
- **R39:** The check schema and runner must accept a behavioral theme as `competencyKey`, with no mapped skills, competency description or level expectation.
- **R40:** The result must give the step 1 metric **STAR agreement**: the share of expected part ratings that the calls matched, over the samples with `expectedStar`. A call without `star` matches none. Its threshold is 0.7. The sample hash must include `expectedStar` when a sample has it.
- ~~**R41:** The build must commit an accepted result for `answer-eval-7` from a real run, and the G1 gate test must pass. `acceptedBy` follows G1 R26. When STAR agreement is below 0.7, the build can improve the prompt or correct a wrong expected rating, and run again, three runs at most within the G1 cost limit. If it stays below 0.7, G2 must not merge, and the build reports it.~~ (waived, see Decisions)

### Docs

- **R42:** These files must describe the behavior: `docs/AI_INTERVIEWER_GUIDELINES.md`, `docs/AI_INTEGRATION.md` (also that Interviews before and after this change have a different mix of questions), `docs/PRODUCT_SPEC.md`, `docs/API_SPEC.md`, `docs/DESIGN_SYSTEM.md`, `docs/DECISION_LOG.md` (D-155) and `GLOSSARY.md` (**Behavioral round**, **Behavioral theme**, **STAR structure**). The **AI Answer Coach** entry of `GLOSSARY.md` must name the new prompt version, and **Behavioral round** must say that it is part of one Interview and is not a word for a Turn.
- **R43:** `InterviewPlanner.PromptVersion` must be `interview-turn-7`.

## Decisions

- (user) The handoff's design applies.
- (user, 2026-12-26) R41 is waived: there are no Gemini credits. G2 ships with `answer-eval-7` not measured: neither the scores, for technical or behavioral answers, nor STAR agreement. This is an exception to G1 R23: for a waived prompt and model, the gate test skips with that reason until a result for the pair is committed. `answer-eval-8` (G10) has since replaced `answer-eval-7`, so an accepted `answer-eval-8` result closes this. Run the check as `tests/grading-checks/README.md` says when credits are back.
- (default) When STAR agreement is below 0.7, a better prompt or a corrected expected rating can be tried, three runs at most. Prompt changes stay uncommitted until a run passes, because a new prompt version is not waived. If no run passes, the code stays on `answer-eval-8`, do not commit the result, record the failed run in `docs/DECISION_LOG.md`, and the owner decides whether to revert the STAR prompt change. The gate test keeps showing NOT MEASURED, so that log row is the record.
- (default) Q2.1: the theme counts of R3.
- (default) Q2.2: the eight themes of R1. Q2.4: ratings only, no other STAR number on screen.
- (default) Q2.3: voice is in scope, because real behavioral rounds are spoken.
- (default) Q2.5: opening and closing questions apply exactly to themed plans. A `junior` candidate gets no behavioral question, and the opening is one.
- (default) The Interview ends after the closing answer, because a real interview ends there.
- (default) In voice, each theme has a fixed question, and its text gives the Turn its key, because Turn order breaks on a repeat request, a follow-up or a restart. The themes come right after the opening question, because a steering note takes effect one Turn late (ADR 0002). Text keeps the themes near the end.
- (default) STAR applies to primary Turns only. A follow-up answer rarely repeats the whole story, so its rating would be unfair.
- (default) In text, a required theme comes before a follow-up, so the round stays inside its reserved time.
- (default) In the last 3 minutes the closing question comes first, unless no theme was asked.
- (default) `engineering-manager` and `forward-deployed-ai-engineer` keep their mix. Their text behavioral answers also get `star`.
- (default) The STAR agreement threshold is 0.7, to allow for neighbouring ratings.
- (default) The consent notice does not change, because it already names answers. The owner's check of it is pending (REQUIRES-HUMAN).
- (default) The name warning is on text answer boxes only. Voice has no answer box.

## States and quality needs

| State | Behaviour |
|---|---|
| Plan from before this change | No themes, no opening or closing question (R2) |
| Pause and resume | `RequiredTheme` uses remaining active minutes, so it still applies (R8) |
| Learner ends early | The round may not happen. The report shows nothing for it |
| Voice continues in text | The plan already holds the themes, so R9 to R13 apply |
| Voice model asks a follow-up on a themed question despite the instruction | Its text differs, so it gets a technical key. No other key moves |
| Voice model changes the words of a fixed question, also on a "say it simpler" request | The Turn gets a technical key and no STAR. Accepted limit |
| Voice model repeats a fixed question on request | One more Turn with the same key, as for any voice question today. The first of the two holds only the request, so its STAR row shows Missing. Accepted limit |
| Voice model skips or rewords a theme | No "next topic" note for the rest of the Interview. The wrap-up note still comes. Accepted limit |
| Long last answer passes the hard limit | The Interview ends without the closing question |
| Model returns a bad `star` | The object is dropped and the evaluation stays (R23) |

- **Existing data:** no migration and no new Career Profile version. Rollback leaves extra JSON fields that old code ignores.
- **Security and privacy:** learners can name real colleagues, so R36 warns them. Theme text and voice questions are fixed, so they add no prompt injection path.
- **Cost:** the opening and closing questions make no AI call. The grading check grows by 6 samples.
- **Performance and observability:** not applicable.

## Out of scope

- A STAR story bank (G5) and a STAR screen for stories (G7).
- A STAR row in the Answer Coach and in My Answers.
- A theme choice by the learner.
- The interviewer answering the learner's questions.
- A change to the overall score or rubric weights.
- A change to the two profiles that have behavioral competencies.
