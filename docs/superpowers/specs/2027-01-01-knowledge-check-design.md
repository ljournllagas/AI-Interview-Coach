# Knowledge Check certificate and Certificates page

**Tier:** Full · **Status:** built · **Branch:** feat/knowledge-check (from main)

## Goal

Only a learner who passes a Coding Lab track can get a certificate. Engineering Manager has no track, so its learners can get none.

Success:

- A learner with no Gemini key answers 30 multiple-choice questions for a Career Profile and gets 24 or more right.
- That learner creates a "Certificate of practice" that shows the score.
- All certificates and both ways to earn them are on one page.

## Terms

- **Knowledge Check:** the multiple-choice test of one Career Profile. It is not the **Ready Check** at `/ready`.
- **Bank:** all questions of one Knowledge Check.
- **Attempt:** one learner's 30 questions from one bank, with the learner's answers.
- **Pass:** a submitted attempt with 24 or more correct answers.
- **Offered:** R9 is true for the Career Profile.

## Requirements

### Question banks

- **R1:** The repo must hold one bank for each profile at `content/knowledge-checks/{profileKey}.json`, embedded in `InterviewCoach.Infrastructure` like `content/projects`.
- **R2:** A bank must have `profileKey`, `version`, `reviewStatus` (`draft` or `reviewed`) and `questions`.
- **R3:** A question must have `id`, `competencyKey`, `text`, 4 `options`, `correctIndex`, `explanation` and `source` (`title`, `publisher`, `url`).
- **R4:** The repo must hold a bank for each of the 11 Career Profiles in `content/career-profiles`.
- **R5:** A bank must hold 95 or more questions.
- **R6:** A bank must hold 3 or more questions for each competency of the latest version of its profile.
- **R7:** The 4 options of a question must differ. Question ids must be unique across all banks.
- **R8:** The `source.url` of a question must be a URL in `content/interview-prep/{profileKey}.json`.
- **R50:** In each bank, the correct option must be the single longest option in 40% of the questions or fewer.
- **R68:** No option or explanation may refer to the order or letter of the options, for example "All of the above" or "Option C".
- **R51:** A unit test must check R2 to R8, R50 and R68. For R68, it rejects "of the above", "both A and" and the word "option" before a single capital letter A to D.
- **R52:** `node scripts/knowledge-check-review.mjs` must write one Markdown file for each bank to `artifacts/knowledge-check-review/`. Each question must show its id, competency, text, options with the correct one marked, explanation and source link.

### Offer

- **R9:** A Knowledge Check is offered when `Features:KnowledgeChecks` is on and the bank is `reviewed`. `Features:DraftKnowledgeChecks` also offers a `draft` bank.
- **R10:** Both settings must be `false` in `appsettings.json`. Both must be `true` in `appsettings.Development.json`, `scripts/e2e-up.sh` and `scripts/e2e-up.ps1`.
- ~~**R53:** `deploy/cloudrun.env.json` must not set either setting. The server must read both on each request.~~ Replaced by R80.
- **R80:** `deploy/cloudrun.env.json` must set `Features__KnowledgeChecks` to `"true"` and must not set `Features__DraftKnowledgeChecks`. The server must read both on each request.

### Attempt

- **R11:** `POST /api/v1/knowledge-checks/{profileKey}/attempts` must create an attempt with 30 different questions and return 201.
- **R12:** The attempt must hold 1 question for each competency of the profile.
- **R54:** The server must give 1 more question to each of the competencies with the highest `coverageWeight`, until the attempt holds 30. Equal weights go in the order of the competency key.
- **R13:** Within a competency, the server must pick the questions that this learner's attempts have held the fewest times. It must pick at random among equals.
- **R14:** The server must shuffle the 4 options of each question when it creates the attempt.
- **R15:** The attempt must store a copy of its questions, each with its competency name. A later change to the bank must not change the attempt.
- **R16:** A learner must have at most 1 open attempt for each profile. A start while one is open must return it with 200.
- **R17:** Before the submit, no response must hold a correct option or an explanation.
- **R18:** `PUT /api/v1/knowledge-check-attempts/{id}/answers/{questionId}` with `{ option }` must save one answer. A later save for the same question replaces it.
- **R55:** Two saves at the same time must keep both answers.
- **R56:** A save after the submit must return 409 `KNOWLEDGE_CHECK_SUBMITTED`. An unknown question or an option outside 0 to 3 must return 400.
- **R19:** `POST /api/v1/knowledge-check-attempts/{id}/submit` with `{ answers: [{ questionId, option }] }`, one entry for each question, must store those answers and grade them on the server.
- **R69:** A submit of a submitted attempt must return the stored result and ignore its body, also while the check is not offered.
- **R57:** A submit with no answer for one or more questions must return 409 `KNOWLEDGE_CHECK_INCOMPLETE`.
- **R76:** A submit with a repeated or unknown question id, or an option outside 0 to 3, must return 400.
- **R79:** A save and a submit must check in this order: the attempt (404), an earlier submit (R56 or R69), the offer (R26), the input (R56 or R76), then for a submit the missing answers (R57).
- **R20:** An attempt with 24 or more correct answers must be a pass.
- **R21:** A start less than 24 hours after the submit of a failed attempt must return 409 `KNOWLEDGE_CHECK_WAIT` with the time of the next start.
- **R22:** A start after a pass must return 409 `KNOWLEDGE_CHECK_PASSED`.
- **R23:** `GET /api/v1/knowledge-check-attempts/{id}` of a submitted attempt must return the correct count, the pass result and the count for each competency.
- **R58:** That response must also hold each wrong question with the chosen option, the correct option, the explanation and the source.
- **R24:** A Knowledge Check must work with no Gemini key and no AI consent. It must make no AI call.
- **R25:** All routes must need sign-in, sit behind the onboarding gate and set `Cache-Control: no-store`. Writes must need the antiforgery token. A learner must get 404 for the attempt of another learner.
- **R26:** If the check is not offered, start, save and the first submit must return 409 `KNOWLEDGE_CHECK_NOT_OFFERED`. A submitted attempt must stay readable.
- **R59:** `GET /api/v1/knowledge-checks/{profileKey}` must return `offered`, `state`, the open attempt id with its answered count, the last submitted attempt and `nextAttemptAt`.
- **R60:** `state` must be the first that applies: `created` (a certificate exists), `passed`, `in_progress`, `waiting`, `not_started`.
- **R70:** The GET of R59 and the start must return 404 for an unknown `profileKey`. A profile does not need to be one of the learner's selections.
- **R71:** `GET /api/v1/knowledge-check-attempts/{id}` of an open attempt must return `offered`, the 30 questions and the saved answers, within R17.

### Certificate

- **R27:** `certificates.kind` must also allow `knowledge_check`, and `POST /api/v1/certificates` must accept it.
- **R61:** For that kind, the POST must check in this order: the input (400), an existing certificate (200), the offer (409 `CERTIFICATE_NOT_OFFERED`), a pass (409 `CERTIFICATE_NOT_EARNED`). Then it must return 201.
- **R62:** The name rule, the code, the lock and the routes to read, rename and delete must be those of the coding certificate.
- **R28:** The facts must hold the profile name, the question count, the correct count and the submit time of the pass. A later change must not change them.
- **R29:** The `facts` object in a certificate response must have the fields of its `kind`.
- **R30:** The certificate must say "answered {correct} of 30 multiple-choice questions correctly in the **{profile name}** Knowledge Check."
- **R63:** Its facts line must say "The pass mark is 24 of 30. Passed on {date}." The heading, the code line and the box "What this does not say" must be those of the coding certificate.
- **R64:** The foot of both kinds must say "How this is earned: see Certificates in the app."
- **R31:** "Copy a line for your CV" must give "Certificate of practice, Knowledge Check, {profile name}, AI Interview Coach, {month year}".
- **R32:** The list of certificates must show "Certificate of practice, {profile name} Knowledge Check, {date}" with a link "Open".
- **R33:** The word list of the coding certificate applies to all new texts. Only the certificate itself, the Knowledge Check part and the attempt page may show a score. The list does not apply to bank content.
- **R65:** After the learner deletes a Knowledge Check certificate, the learner must be able to create it again with the same facts.
- **R72:** On a `knowledge_check` certificate page, "How this is earned" must state R12, R20 and R21 in plain words.
- **R73:** Its delete dialog must say "This removes the certificate, your name on it and its code. Your Knowledge Check result stays."

### Certificates page

- **R34:** `/certificates` must show the learner's certificates, a Career Profile choice, the Coding Lab part and the Knowledge Check part. `?profile={key}` selects the profile; the default is the primary profile.
- **R66:** The Coding Lab part must keep the states, texts and buttons of the current card on `/progress`. It is offered, and shows, only when `Features:CodingCertificates` is on and the profile has a coding track.
- **R35:** The menu group "Track" must have an item "Certificates" that opens `/certificates`.
- **R36:** `/progress` must show a link "Certificates" in place of the card.
- **R37:** Each current link to `/progress#certificates` must open `/certificates`, with `?profile={key}` where the link knows the profile. A delete of a certificate must open `/certificates`.
- **R38:** If the page has no certificate and neither part is offered, it must say "No certificate is offered right now."
- **R39:** The Knowledge Check part must show these texts and buttons. A closed part "How this is earned" must state R12, R20 and R21 in plain words.

| State | Text | Button |
|---|---|---|
| `not_started` | Answer 30 questions. Get 24 right to earn a certificate. You do not need an AI key. | Start the Knowledge Check |
| `in_progress` | {n} of 30 answered. | Continue |
| `waiting` | You got {c} of 30. You can try again after {date and time}. | See your answers |
| `waiting`, 24 hours over | You got {c} of 30. | Try again, See your answers |
| `passed` | You passed with {c} of 30. | Create my certificate, See your answers |
| `created` | No text, because the list holds the certificate. | See your answers |

- **R74:** While the check is not offered, the part must show only "See your answers", and only if a submitted attempt exists. With none, the part must not show.

- **R40:** `/certificates/attempts/{id}` must show an open attempt as 30 groups of radio buttons on one page, with "{n} of 30 answered". The count is the choices on the page.
- **R67:** The page must save each choice when the learner makes it. If a save fails for a reason outside R77, it must say "Your answer was not saved. Submit still sends it." and keep the choice.
- **R77:** When a save or a submit returns 409 `KNOWLEDGE_CHECK_SUBMITTED` or `KNOWLEDGE_CHECK_NOT_OFFERED`, the page must load the attempt again and show its state. Choices that the server does not hold are lost.
- **R78:** When a submit fails for another reason, the page must keep the choices and say "Your answers were not submitted. Try again."
- **R41:** While fewer than 30 questions have a choice, the page must say "Answer {n} more to submit." and must not submit.
- **R42:** For a submitted attempt, the page must show the result of R23 and R58, and a link to the competency page for each competency with a wrong answer. A competency that the latest profile version does not have shows its name with no link.
- **R75:** For an open attempt that is not offered, the page must say "The Knowledge Check is not available right now. Answers that were saved stay." and show no questions.
- **R43:** Both pages must work at 320 px with no horizontal scroll, work by keyboard and pass axe in `accessibility-responsive.spec.ts`.

### Personal data, documents and tests

- **R44:** The account export must hold the attempts. For an open attempt, it must hold no correct option and no explanation.
- **R45:** "Delete all my data", account deletion, the test reset and the delete-all SQL of `scripts/replay-tombstones.mjs` must remove the attempts.
- **R46:** The "Delete all data" dialog, `/privacy` and `docs/SECURITY_PRIVACY.md` must name Knowledge Check attempts.
- **R47:** `GLOSSARY.md`, `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, `docs/API_SPEC.md`, `docs/PRODUCT_SPEC.md`, `docs/DESIGN_SYSTEM.md`, `docs/DEPLOYMENT_OPERATIONS.md`, `docs/runbooks/restore-drill.md` and `docs/DECISION_LOG.md` (D-176) must record the feature.
- **R48:** A migration must add the table `knowledge_check_attempts` and widen the kind check. The schema version becomes 2.21. `Down` must drop the table and delete `knowledge_check` certificates.
- **R49:** An end-to-end test must go from the start of an attempt to the certificate page, with no AI call.

## Design

New table `knowledge_check_attempts`: `id`, `user_id` (cascade, user filter), `career_profile_key varchar(80)`, `questions jsonb`, `answers jsonb`, `correct_count int null`, `started_at`, `submitted_at null`. A unique index on `(user_id, career_profile_key)` where `submitted_at` is null enforces R16.

Start, save and submit take the per-user lock `ScoreEventWriter.LockAsync`. One pure rules class picks the questions and grades them.

## States

| Case | Behaviour |
|---|---|
| Two tabs start | One attempt (R16). |
| Two tabs answer | Both answers stay (R55); the last save of one question wins. Submit grades the answers of the tab that submits (R19). |
| Bank changes while an attempt is open | The attempt keeps its copy (R15). |
| Setting turned off while an attempt is open | R26. The attempt continues when the setting is on again. |
| Profile version changes | New attempts use the new competencies. A certificate stays (R28). |
| Request fails on `/certificates` | The failed part says that it did not load, and offers "Try again". The other parts work. |

## Security, performance, observability

- The correct answers are in the public repo. The user accepts this.
- The server grades. The browser never gets a correct option before the submit (R17).
- Performance: banks are about 1,100 questions, loaded once in memory. One attempt is about 30 KB.
- Observability: no new logging. No log holds a holder name.

## Deploy and rollback

- Get one green weekly backup before the deploy that carries the migration. The last three runs failed, the latest on 2026-12-27. The user waived this for the first release (D-177).
- ~~Deploy with `Features:KnowledgeChecks` off. Turn it on only after all 11 banks are `reviewed`.~~ All 11 banks are `reviewed`, and the first deploy turns it on (R80, D-177).
- Rollback: turn the setting off. After a `knowledge_check` certificate exists, do not deploy a release older than this one, because it cannot read that certificate.
- On an older release, "Delete all my data" leaves the attempts. Delete that user's `knowledge_check_attempts` rows by hand.
- The new replay script fails on a database without the new table, so a restore applies the migrations first.

## Decisions

- (user) More certificates of our own, not study for vendor exams.
- (user) The certificate gives a learner a finish line.
- (user) No Gemini key and no AI call.
- (user) A multiple-choice Knowledge Check, separate from the Coding Lab certificate.
- (user) One certificate for each Career Profile, with no level.
- (user) All 11 profiles, released at the same time, after the user reviews every question.
- (user) Claude drafts the questions; the user reviews one document for each profile.
- (user) 30 questions, 80% to pass, a new try 24 hours after a failed submit.
- (user) After a submit: weak areas, explanations for wrong answers and study links. No practice mode.
- (user) Untimed and resumable.
- (user) The certificate shows the score of the first pass. No retake after a pass. The CV line has no score.
- (user) A menu item "Certificates", with a page that replaces the card on Progress.
- (user) The public repo may hold the answers.
- (user) Turn on the Coding Lab certificate first, as separate work before this spec.
- (default) Questions are at Junior to Mid-level depth.
- (default) A bank has at least 95 questions and 3 for each competency, so that a second try can use other questions.
- (default) Each competency appears in each attempt. The user asked for questions "spread across competencies".
- (default) Claude drafts questions from its knowledge and the model answers of the prep bank. It does not open each source page. The source link is for the reviewer to check.
- (default) R50 exists because drafted questions often make the correct option the longest.
- (default) The attempt page shows all 30 questions on one page. This is simple, and a learner can scroll back.
- (default) The menu item always shows. The page says when nothing is offered.
- (default) The pass result shows the same explanations as a fail.
- (default) "Delete all my data" removes attempts, so the 24-hour wait resets. An anti-cheat record would outlive the delete.
- (default) The foot of the coding certificate changes with the move (R64).

## Out of scope

- Practice mode, levels, time limits.
- Interview or design-round certificates, and the public check page.
- Signal Points, the activity calendar, Today's review and search.
- A What's New entry for the Knowledge Check. Add it when the user turns the setting on.
- Anti-cheat measures.
- A review screen inside the app.
- Turning on the Coding Lab certificate.
