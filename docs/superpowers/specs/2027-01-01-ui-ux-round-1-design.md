# UI/UX round 1: teach more after a mistake, show the next step first

**Tier:** Spec-only · **Status:** built · **Branch:** feat/ui-ux-continuous-improvement (from main)

Source: an independent audit on 2027-01-01 with the [scoring guide](../../design/2026-12-25-ui-ux-scoring-guide.md). Scores before this work: overall 7.8, learning effectiveness 8.0. F1 to F13 are the audit findings.

## Goal

A learner who makes a mistake often gets no useful explanation, and the next step is often below the first screen. This work fixes 12 of the 13 findings. The evaluator must check F12 again, because the code does not confirm it. Success: the same evaluator checks each finding again with the same guide and finds F1 to F11 and F13 fixed, with no lost function. A score is a measurement, not a requirement.

The user changed the goal on 2027-01-01: the 9.5 target is dropped. The question is now whether the UI is good enough for a first version.

## Requirements

### Coding Lab: show why a run failed (F1)

- **R1:** When a run has status `failed`, the runner must run the learner's code against the public examples of the challenge. This run must use a new folder and a new process. That folder must hold only the learner's code and the example harness, never the hidden harness.
- **R2:** The run result must have a list `examples`, in catalog order. Each item has `input`, `expected`, `actual` and `passed`. `input` and `expected` are the public example text. The harness must set `actual` as follows:
  - For a passed example, `actual` equals `expected`.
  - For a failed example that returns, `actual` is the returned value as JSON, in the compact form of `expected`: no added spaces, and non-ASCII text not escaped.
  - For a failed example that raises, `actual` is `throws <ExceptionType>`, with no exception message.
  - If the returned value has no JSON form, `actual` is its type name in angle brackets, for example `<set>`. A C# dictionary shows as a JSON object.
  - If `actual` has more than 300 characters, the harness must keep the first 299 and add `…`.
- **R3:** The example run must not change the status, counts or hidden test results of the attempt. Its time limit is the configured limit of one run. If the example run times out, crashes or cannot start, `examples` must be empty and the attempt must be saved as before. A cancelled request must still cancel.
- **R4:** For each other status, including `passed`, the runner must not run the examples, and `examples` must be empty.
- **R5:** The attempt must store `examples` in its result JSON. The attempt view and the history view must return it. An attempt stored before this change must return an empty list.
- **R6:** The app must not write hidden test inputs, hidden expected values, harness source or hidden exception messages to `examples`. Code that stores its inputs in memory during the hidden run must not be able to return them in an example. The fixed message of a hidden test stays as it is.
- **R7:** When `examples` has a failed item, Coding Lab must show "Compare with the examples" under the test results. Each failed example shows three labelled code values: "Input", "Expected" and "Your result". One line gives the count in each case, for example "2 of 3 examples pass." or "0 of 3 examples pass."
- **R8:** When all examples pass and hidden tests fail, Coding Lab must show: "All the examples pass, so the problem is in a case they do not show. Read the failed test names, then check the rules and edge cases again." This text must replace the `codingFailureGuidance` line. The debug checklist must leave out its first item, "Compare your output with each visible example."
- **R9:** When `examples` is empty, Coding Lab must show what it shows today. When `examples` has a failed item, the guidance line and the checklist stay as today.

### Coding Lab: reach the work sooner (F9)

- **R10:** The brief must show as up to three groups with headings: "Task", "Rules" and "Errors and edge cases". A pure function must build the groups:
  - A sentence ends at a full stop that is followed by a space and then any letter, uppercase or lowercase.
  - The first sentence is the Task.
  - A later sentence goes to "Errors and edge cases" in two cases. It starts with "Raise", "Also raise", "Throw", "Empty", "Null", "None", "Missing" or "Duplicate", or it contains "must throw".
  - Each other sentence goes to "Rules".
  - Each sentence shows once, unchanged, in its original order inside its group. A group with no sentence must not show.
- **R11:** Inside the brief, the entry-point call, `snake_case` and `camelCase` names, exception names, and `[]`, `None` and `null` must show in the inline code style.
- **R12:** Below `xl`, when a challenge is open, the four selects must be inside a closed disclosure with the label "Change challenge". From `xl`, they must show as today. When no challenge matches the filters, or the profile has no challenge, the disclosure must be open.
- **R13:** At 390 × 844 and 820 × 1180, the challenge title, "Skip to editor" and the first line of the brief must be in the first screen after the page loads, for a learner with no Limited Mode notice and no job context.

### After a practice rating (F2)

- **R14:** When the learner rates an item `Needs practice` and ticked no point, the note must say "Start with these, then add the rest next time:" and list the first two points. An item with one or two points must say "Next time, add:" and list each point. An item with no points keeps the text of today.
- **R15:** The live region text must have the same content as the visible note. The other two forms of the note must not change.

### Search (F3)

- **R16:** Search must also match word forms of a one-word query of five or more letters:
  - The endings are `ing`, `ies`, `es`, `ed`, `s`, `e` and `y`, in this order.
  - The stem is the query without the first ending that leaves four or more letters. If no ending does, the query has no word forms.
  - A word is a word form if it is the stem, or the stem plus one of these endings.
  - Thus "caching" finds "cache" and "cached", "state" finds "states" but not "status", and "string" has no word forms.
- **R17:** The order of results by Career Profile stays as today and comes first. Inside one profile rank and one result type, exact matches must come before word-form matches. An exact match is each match that search finds today, and these keep the order of today. Word forms apply to the built-in content, not to the learner's own study content and reports.
- **R18:** Search must have a new type `glossary_term` with the label "Glossary terms", after `competency` in the order. It matches the term and its other names, not the definition. Each result shows the term and its definition, cut by the snippet rule of today (160 characters), and opens `/glossary#<id>`. It has no profile and no level. It ranks as other results with no profile do today. A filter of one profile or one level must leave it out. A glossary result that the learner opens on `/glossary` must close practice or the end card and show the entry.
- **R19:** A search for "caching" with all profiles must return at least one result for the primary profile `dotnet-backend-engineer`. It must not show the notice for the whole list, "Nothing for your Career Profile; showing other profiles." The notices for single result types stay as today.

### Glossary practice (F4)

- **R20:** After the last term of a practice session, the page must show an end card with the heading "Practice done", and the heading must get the focus. While the card shows, the page must hide the filters, the "Practice terms" button and the term list, as it does during practice. "Exit practice" works as today.
- **R21:** The card must say how many terms the learner rated "Got it" and "Needs practice" in this session, and how many are "not rated". A term with no saved rating in this session counts as "not rated". The card must list each "Needs practice" term as a link. The link must close the card and open the entry as `/glossary#<id>` does today.
- **R22:** When the session has "Needs practice" terms, the solid button must be "Practice these again" and start a session with only these terms. When it has none, the solid button must be "Open Interview Drills". "Back to the glossary" must close the card and move the focus to the practice button.

### Focus (F5)

- **R23:** In the interview room, in text mode, the focus must move to the question text in these cases:
  - The learner created the interview and the app opened the room. If the first question is not ready, the focus moves when the question shows.
  - The learner sent an answer and the next question shows.
  The focus must not move when the learner opens the room from a link or reloads it, when a voice session is active, or when the learner focused another control while they waited.
- **R24:** When the learner ends the interview and the report shows on the same page, the focus must move to the report heading. If the report is in progress or failed to load, the focus must move to that status message. When the status message has the focus and the report replaces it, the focus must move to the report heading. In each other case, polling and an automatic reload must not move the focus.
- **R25:** After "Create my certificate", the certificate page must move the focus to the certificate heading. A direct visit or a reload must not.

### Progress page (F6)

- **R26:** The self-rated practice section must come directly after the Career Profile choice, before readiness, certificates and the real-interviews card.
- **R27:** When readiness has the state `not_enough_evidence`, its requirements and level links must be in a closed disclosure with the label "See the requirements". The title, the summary line, the description and the line about a changed rubric stay visible.
- **R28:** The compact AI access notice must come after the self-rated practice section.
- **R29:** At 1440 × 900, 820 × 1180 and 390 × 844, "Practice next" must be in the first screen for the learners that the audit script `seed.cjs` makes with at least one rating.

### Dashboard (F7)

- **R30:** When a review is due and the hero button is "Start today's review", the hero sentence must be: "You have N items due for review today." For one item: "You have 1 item due for review today."
- **R31:** When the hero button is "Start today's review", the "Due for review" card must not show. In each other state, it shows as today.
- **R32:** The Dashboard must hide these cards:
  - "Your first week", when the learner has a rating in drills, Prep Bank, coding or glossary.
  - The leaderboard card, when that learner has no points this week, no open challenge and no cheers.
  - "Recent interviews", when that learner has no interview.
  A learner with no rating sees the cards of today. If the ratings fail to load, the Dashboard must show the cards of today. The page for a new interview shows the sample report link as today.
- **R33:** When a hidden card leaves one column empty, the other cards must use the full width.

### Start on the right item (F8)

- **R34:** When Interview Drills opens, it must select the first match in this order, among the drills that the level filter shows:
  1. The drill that the URL names.
  2. A drill with an unsaved answer.
  3. The first drill rated `needs-practice`.
  4. The first drill with no rating.
  5. The first drill.
  This rule applies one time after the progress loads, and after a profile change. After a level change that hides the open drill, it applies from 2. After a reset, the page opens the first drill as today.
- **R35:** When Prep Bank opens, it must select the first match in this order, among the questions that the filters show: the question that the URL names, the question with the last typed answer as today, the first question rated `needs-practice`, the first with no rating, the first question. A later filter change works as today. A link with `?competency=` applies its filter before this rule.
- **R36:** While the progress loads, R34 and R35 must not change the item if the learner already selected an item, opened the answer, or typed in the answer box. A later profile change, or a level change that hides the open drill, starts the rule of R34 again. If progress fails to load, the rule skips the two steps that need a rating.
- **R37:** On the level practice list, when the linked drill is not written for the learner's level and a question at that level exists, "Practice next" and "Practice" must open that question. The drill becomes the second link, with the label "Open the drill". The sentence about the levels of the drill stays.

### Consistency and alignment (F10, F11)

- **R38:** The selected chip on the leaderboard and on My Answers must use the tinted style of the profile chips on Progress (`border-primary bg-primary-subtle text-primary`).
- **R39:** These disclosures must use the chevron pattern of `level-practice-list.tsx` and not the native triangle: the two in `career-profile-explorer.tsx` at "Scoring guide for" and the plain one near line 595, "All level expectations" on the competency hub, "How this is earned", and "Not practiced yet" on Progress.
- **R40:** The leaderboard text must show "In Limited Mode, this profile earns nothing." only on Engineering Manager. On that profile, the text must be: "Interview Mode reports earn Signal Points, a practice score. Your 3 highest Interviews each week count. A completed Rival Challenge gives both members 5 points. Your first 3 of these bonuses each week count. An Interview needs a Gemini API Key. In Limited Mode, this profile earns nothing." The other profiles keep the text of today without its last sentence.
- **R41:** The Certificates card must not show when the profile has no coding track and the learner has no certificate.
- **R42:** On the competency hub, the only solid button must be one action of the "Next step" that the guided path names. The other actions of that step stay text links. "Practice" and "Review questions" must be outline buttons. When all steps are checked, no button is solid. The solid action is:
  - Know the target: "Read target expectation".
  - Learn: the Prep Bank link.
  - Check terms: the glossary link.
  - Recall practice: the first link that the step shows.
  - Prove it: "Start learning interview", or "Open Study" when AI is not available.
- **R43:** In the interview room, the question text must not overlap the signal graphic at 1440 and 820. On the Dashboard, the graphic must not be behind the greeting at 390.
- **R44:** The text of "Report a problem" must start at the left edge of its column. The meta line of a drill must not end or start with a "·" when it wraps.

### Mixed signals (F13)

- **R45:** On the competency hub, with no scored evidence, the card must say "No scored evidence yet" and "Interviews, report drills and Coding Lab runs add scored evidence." It must not say "Not started".
- **R46:** On Interview History, in Limited Mode with no open interview, the button must be an outline button with the label of the missing step ("Add Gemini API key" or "Review AI consent").
- **R47:** The report must show "Lowest:" and not "Needs work:" when the lowest score is 7.5 or more.
- **R48:** On a real-interview plan, the heading of the week that contains today (Asia/Manila) must start with "This week · ". The only solid practice action must be the first one of that week, or of today in a short plan. The order is: the "Practice" links of the competencies, then the interview buttons. If there is no such action, or the learner did not select the profile, no practice action is solid. When "How did it go?" shows its solid button "Add the record", no practice action is solid.

### Quality

- **R49:** Each changed screen must have no axe violation in light and dark, no horizontal page scroll at 320, 390, 820 and 1440, and targets of 44 px or more.

## Decisions

- (default) The user asked for a loop without questions, so each decision below is the recommended option.
- (default) Examples run in a separate process after a failure. Hidden tests in the same process could leak: the learner's code can store each input it receives and return it in an example. The cost is a second build for a failed C# run.
- (default) Code can read files of the same user, and Coding Lab has no file isolation. `docs/SECURITY_PRIVACY.md` accepts this risk. R6 covers what the app writes and what stays in memory, not a program that copies the harness to disk.
- (default) The input for AI feedback does not change: `examples` are not sent to Gemini.
- (default) Hidden tests do not report an exception type. A class name can carry hidden data.
- (default) `examples` is a new optional field in stored JSON, so no migration is needed. An old client ignores it. A rollback ignores it in stored rows.
- (default) The web app builds the brief groups from the sentences. Rewriting 81 descriptions risks a wrong rule, and tests check the sentences.
- (default) One spec covers all findings, because the same evaluator checks them together. Each group is a separate commit and can be reverted alone.
- (default) Word forms use the ending rule in R16, not a search library.
- (default) 7.5 is the limit in R47, because `scoreBand` calls 7.5 a "Strong performance".
- (default) F12 is not built. `prep-bank-panel.tsx` has the H2 at 390, hidden only visually. The evaluator must check it again.
- (default) For R12, a disclosure that opened because no challenge matched stays open after a challenge matches, until the learner closes it. Closing it alone hid the select in use and lost the focus.
- (default) For R23, the interview review page sets the arrival path, not `new-interview-form.tsx`. A new interview opens its review first, and "Start interview" there opens the room.
- (default) For R24, the report heading is "Overall score", now an `h2`. The report had no heading of its own.
- (default) For R24, focus on a control in the status message ("Refresh now", "Try again") counts as focus on the message, because the control goes away with it.

## Out of scope

- Feedback after each answer in Learning Mode. This is a product choice for the user.
- New content: a coding track for Engineering Manager, Junior versions of drills, certification content.
- Readiness without AI interviews.
- The Dashboard "weakest topic" link for a drill of another level. The drill page already names the gap and links a question.
- Examples for a `timeout`, `runtime_error` or `compile_error` run. These show their own error text.
- Word forms in the learner's own content: that search runs in the database.

## Implementation notes

Work test first, one commit for each group, with the `R`s in the message. Read `web/AGENTS.md` and `docs/DESIGN_SYSTEM.md` before web work.

1. **R1 to R6.** Move the example harness builder of `CodingLearningContentTests.cs` to a production class next to `ProcessCodeExecutionRunner.cs`, and make the tests use it. Its `ToJson` must change for unknown objects and dictionaries, as R2 says. A failed example writes `actual` in `message`. The harness itself does the cut of R2, because `CodingDiagnostics.TruncateMessage` ends a cut with `.`. `RunAsync` calls `ExecuteAsync` with a synthetic `CatalogEntry`, as `RunHarnessForTestAsync` does. Add `CodeExampleResult` to `CodingContracts.cs`. Extend `CodingAttemptService.cs` (store, parse, both views). Tests: wrong code in C# and Python gives input, expected and actual; code that returns its stored inputs shows no hidden input; a hanging example keeps status `failed`; an old row gives an empty list. All shipped examples must still pass with the reference solutions.
2. **R7 to R13.** `web/src/components/coding/coding-lab.tsx`, `web/src/lib/coding/`. The brief splitter is a pure function with a test on at least five real descriptions, including `cvss-base-score`, `restricted-pod-controls` and the one with "malformed entry. priority must be an integer".
3. **R14, R15.** `web/src/components/drills/miss-note.tsx` and its tests.
4. **R16 to R19.** `SearchRules.cs`, `SearchService.cs`, `web/src/lib/search/types.ts`, `global-search.tsx`, `glossary-browser.tsx`. The Next router fires no `hashchange`, so the glossary must also listen to `SEARCH_NAVIGATE_EVENT`, as `report-nav.tsx` does. Unit tests for the stem rule, integration tests for "caching" and a glossary term.
5. **R20 to R22.** `web/src/components/glossary/glossary-browser.tsx`.
6. **R23 to R25.** `interview-room.tsx`, `report-view.tsx`, `new-interview-form.tsx`, `certificates-card.tsx`, the certificate page. A module variable holds the arrival path for R23 and R25. Client navigation keeps the variable, a reload clears it, and the target page reads it one time.
7. **R26 to R33.** `web/src/app/(app)/progress/page.tsx`, `readiness-card.tsx`, `web/src/app/(app)/page.tsx`.
8. **R34 to R37.** `drill-deck.tsx`, `prep-bank-panel.tsx`, `level-practice.ts`, `level-practice-list.tsx`. One pure function selects the item for both pages. For R37, the row must carry the drill id in its own field, because `level-practice-list.tsx` now reads it from `href`.
9. **R38 to R48.** The files that the requirements name, `leaderboard/page.tsx`, `answer-library-browser.tsx`, `competency-hub.tsx`, `guided-path.tsx`, `report-problem.tsx`, `interviews/page.tsx`, `plan-view.tsx`.
10. **Documents.** Update `GLOSSARY.md` (Coding Lab learning material, Global Search), `docs/API_SPEC.md` section 11 and the coding attempt section, the dialog texts of `global-search.tsx` that list what search covers, `docs/DECISION_LOG.md`, `docs/DESIGN_SYSTEM.md` where a pattern changes, and What's New if the repo rule asks for it.

These existing tests state the old behaviour and must change: `leaderboard-page.test.tsx`, `certificates-card.test.tsx`, `competency-hub.test.tsx`, `coding-lab.test.tsx`, `key-points-checklist.test.tsx`, `glossary-browser.test.tsx`. Check also `prep-bank-panel.test.tsx` and `review-recall-card.test.tsx` for the note of R14. Change only the assertions that a requirement changes.

R13, R29, R33, R43, R44 and R49 need a check in a real browser at the named sizes.
