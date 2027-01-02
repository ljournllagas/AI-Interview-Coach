# Guided project: a loan desk API (F11, step A)

**Tier:** Full · **Status:** built · **Branch:** feat/guided-project (from main)

Source: [HANDOFF_ALL_PLANNED_FEATURES.md](../../HANDOFF_ALL_PLANNED_FEATURES.md) section F11 and section 3. Decomposition: [new graduate features](./2026-12-31-new-graduate-features-decomposition.md).

## Goal

A new graduate who can write code learns a lot in this app, but has nothing to show at the end. The app must guide them to build one real project in their own GitHub and to explain it.

Success: a learner can read eight steps, tick what is done, and practise ten interview questions about the project, with no AI key.

## Terms

- **Guided project** (or project): one content file for one Career Profile, which a learner builds in their own GitHub. _Avoid_: capstone, course, portfolio check. Step A has one, `dotnet-loan-desk`.
- **Check:** one "Done when" line of a step, with an id such as `s3-2`.
- **Offered:** `Features:GuidedProject` is on, and the project is `reviewed` or `Features:DraftProjects` is on.

## Requirements

### Content

- **R1:** `content/projects/dotnet-backend-engineer.json` must hold the project: `profileKey`, `projectKey`, `version`, `reviewStatus`, page texts, the story, the five rules, the tools, eight steps and ten questions.
- **R2:** Steps `s1` to `s8` must have the titles, "Build" text, checks and "Read first" competencies of handoff F11.5. Each step must have 2 to 5 checks and one hint.
- **R3:** The hints of `s2`, `s3`, `s5`, `s6` and `s8` must state the facts of handoff F11.5. The `s5` hint must link to the Microsoft Learn page on indexes and must not show the finished line of code.
- **R4:** The ten questions, their steps and their three points must be those of handoff F11.6.
- **R5:** The content must say the AI tools sentence above the steps and the safety sentence in step `s1`, as handoff F11.5 gives them.
- **R6:** `reviewStatus` must be `draft`.
- **R7:** Each "Read first" link must name a junior Prep Bank question that exists. The extra link after `s5` must name the mid-level `dotnet.relational-modeling` question. A test must check both.
- **R8:** `web/scripts/validate-content.mjs` must check the project files. `web/scripts/check-citations.mjs` must check their links.

### API and data

- **R9:** A new table `project_progress_items` must have the columns, check constraints and unique key of handoff F11.8. The schema version becomes 2.19. `Down` must drop the table.
- **R10:** `GET /api/v1/career-profiles/{profileKey}/project` must return the content, the ticked check ids and the answers of the signed-in user. If no project is offered for the profile, the API must return 404 `PROJECT_NOT_FOUND`. Both must hold only ids of the current content. Rows of a removed item stay. A later content version must not use an id again for another meaning.
- **R11:** `GET /api/v1/projects` must return the `profileKey` and `projectKey` of each offered project. If none is offered, the list must be empty.
- **R12:** `PUT /api/v1/projects/{projectKey}/checks/{itemId}` with `{ done }` must add or remove the tick. A repeated call must succeed and change nothing. A missing or null `done` must give 400 and write nothing.
- **R13:** `PUT /api/v1/projects/{projectKey}/answers/{itemId}` with `{ answer }` must save the trimmed answer. Empty text must remove the row. A missing or null `answer` must give 400 and write nothing. More than 2000 characters must give 400.
- **R14:** The check route must accept only a check id of the content, and the answer route only a question id. Any other id must give 400 and write nothing. A project that is not offered must give 404 on both writes.
- **R15:** All four routes must need sign-in and set `Cache-Control: no-store`. The writes must need the antiforgery token. A user must never read or change the rows of another user.
- **R16:** Two concurrent writes of different checks must keep both. Two concurrent writes of one item must not fail. A removal must use `ExecuteDeleteAsync`. An insert or an update that loses a race must try again. A test must cover add against remove, remove against remove, and an answer update against a removal.
- **R17:** The export must hold all rows. "Delete all my data", account deletion, the test reset and the tombstone replay must remove them. They must work when the settings are off.
- **R18:** A tick or an answer must not change mastery, readiness, Learning Activity, Signal Points or a certificate. The app must never log an answer.

### Page `/career-profiles/{profileKey}/project`

- **R19:** The page must show the title, the two lines of handoff F11.7, the story, the rules, the tools and the eight steps. If no project is offered, the page must show the app's not-found page.
- **R20:** Each step must be a `details` with a heading. Its summary must read "Step {n} · {title} · {done} of {total}", or "· Done" when all checks are ticked. The first step that is not done must be open at the start.
- **R21:** Each check must be a real checkbox with its text as the label. A saved tick must say "Saved" in a status line. A failed save must put the tick back and say why. While a save runs, its checkbox must have `aria-disabled` and ignore a second press. Focus must stay on the checkbox.
- **R22:** Each step must show the hint closed under "I am stuck, show me a hint", and each "Read first: {competency name}" link. After the last tick of `s5`, the page must also offer the extra mid-level link. If the competencies request fails, the steps must still show, and each link text must be "Read first, question {n}", numbered within its step.
- **R23:** Until all checks of `s5` are ticked, the page must show "These open when step 5 is done. You need something to talk about first." A saved answer must stay readable, with its question. A question with an unsaved change, also an emptied box, must stay open until the learner saves it.
- **R24:** When the questions are open, each must show "Say it out loud first. You can write notes here. Only you can see them.", a text box and a "Save notes" button. A failed save must keep the text and say why. The open section must start with "Explain your project. Ten questions that an interviewer can ask."
- **R25:** "Show what a strong answer covers" must show the three points as checkboxes. After a tick the page must show "You covered {n} of 3.", or "You covered all three. Now say it again without your notes." The app must not save these ticks. The text "Tick each point your answer covered." must stand above the three points. Before the first tick, the status line must be empty.
- **R26:** Questions 7 to 10 must name the step that they need.
- **R27:** When all eight steps are done, the page must show "You built it, and you can explain it. Put the link on your CV." and the button "Copy a line for your CV". The button must copy the line of the content file, with its brackets. If the copy fails, the page must say so and show the line.
- **R28:** If the learner leaves with unsaved notes, the app must ask first.
- **R29:** The page must work at 320 px wide with no horizontal scroll of the page. Links to other sites must open in a new tab and say "(opens in a new tab)".
- **R30:** No text on the page, card, line or copied line must say that the app checked the code. "Verified", "completed course" and the words that handoff F9.5 lists must not appear. "Passed" must not appear as a claim about the work of the learner.

### Entries

- **R31:** The Career Profiles page must show one card under the practice list when a project is offered for the profile and the level is Junior or Mid-level. The card has the title, three states, lines and buttons of handoff F11.7, with an `outline` button. Started means at least one ticked check.
- **R32:** The Coding Lab page must show "Ready for something bigger? Build a real project." when a project is offered for the shown profile. The line must link to the project page.
- **R33:** If the project request fails, the Career Profiles page and the Coding Lab page must work without the card and the line.

### Settings and documents

- **R34:** `Features:GuidedProject` and `Features:DraftProjects` must be `false` in `appsettings.json` and `true` in `appsettings.Development.json`, `scripts/e2e-up.sh` and `scripts/e2e-up.ps1`. The server must read them on each request.
- **R35:** `/privacy` and `docs/SECURITY_PRIVACY.md` must name the project ticks and notes. `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, `GLOSSARY.md`, `docs/PRODUCT_SPEC.md`, `docs/DESIGN_SYSTEM.md`, `docs/API_SPEC.md`, `docs/CONTENT_VALIDATION.md` and `docs/DECISION_LOG.md` must record the feature.

### The brief

- **R36:** Before the pull request, an AI agent must build the project from an empty local folder. Its only input is the brief: the text of the content file as one Markdown file (handoff F11.3). Its solution must stay outside this repository and must not be published. The agent cannot do checks `s7-1`, `s7-2` and `s8-1`, and it must not make the repository of step `s1` public. The pull request must list these four as not tried. Each place where the agent had to guess must be fixed in the content, or listed in the pull request.

### Coverage

- **R37:** Acceptance criteria 1 to 12 of handoff F11.10 and the tests of F11.11 must hold. This includes a test of the migration `Down` and the e2e flow. It includes the page in `accessibility-responsive.spec.ts`. It includes one solid button on the Career Profiles page, with and without the card.
- **R38:** `KeyPointsChecklist` must accept an optional `summary` text. It takes the place of the rating text in every state, also before the first tick. Its other users must not change.
- **R39:** An unsaved note must survive a new load of the page in the same browser tab. Only the same account must see it. After a save, the tab must drop it.

## Decisions

- (user) The gate of handoff F11.3 does not block the build. The content stays `draft` and `Features:GuidedProject` stays off in production. A new graduate tries the brief before the owner turns the feature on.
- (user, 2027-01-02) On in production before a new graduate tried the brief (D-181). This replaces the line above and R6: `reviewStatus` is `released`, and `deploy/cloudrun.env.json` sets `Features__GuidedProject`. The default in `appsettings.json` stays off.
- (user) F11-Q1: the loan desk, .NET only. F11-Q2: the tester writes a function, has no job and is not a colleague. F11-Q3: the finished solution stays out of this public repository. F11-Q4: ticks and notes are stored on the account.
- (user) Stop at the pull request.
- (user) The page refreshes its cached copy after a save, so Back does not show old notes. A failed refresh must not lose an unsaved note, so the tab keeps it in the draft store that other forms use.
- (default) A fourth route, `GET /api/v1/projects`. The Coding Lab page changes the profile in the browser, so it needs the list of profiles with a project. A fixed key in the web code would break "a second project is content only".
- (default) The Career Profiles page reads the project route of the shown profile. Card state comes from the content and the ticks.
- (default) Hints for `s1`, `s4` and `s7`, which the handoff does not give. `s1`: the `dotnet new` commands and `.gitignore`. `s4`: pass the time in or use `TimeProvider`. `s7`: the two setup actions and `ILogger` with named values. The test build of R36 checks them.
- (default) The content holds the question id of each "Read first" link. The web page takes the competency name from the existing competencies route.
- (default) A locked question section shows only the questions that have a saved answer, read-only. The exception is a question with an unsaved change (R23), which stays open and editable.
- (default) Notes save with a button, as drill drafts do. The text box has a limit of 2000 characters.
- (default) The end block of R27 depends on the eight steps only, because the app does not save the point ticks.
- (default) The project content follows the banned-word rules of `validate-content.mjs`, with at most 25 words in a sentence. `checkReadability` does not run on it, because it rejects passive voice that handoff F11.6 uses.
- (default) No What's New entry now. The feature is off in production, so an entry would announce what no user can open. Add it when the owner turns the feature on.
- (default) The decision log row is D-172, because the F12 pull request uses D-171.

## Out of scope

- A second project, or a project for another Career Profile.
- Reading GitHub, a repository address field, an upload, a score or a certificate.
- Any AI call, and a new AI consent version.
- A DELETE route, a new tombstone type, a menu item, a What's New entry before the feature is on.
- Teaching programming from zero.
- The owner's review, the graduate trial, `reviewed` status and turning the setting on.

## Deploy and rollback

The weekly backup has never succeeded. Add `BACKUP_R2_ACCESS_KEY_ID` and `BACKUP_R2_SECRET_ACCESS_KEY`, and get one green backup, before the deploy that carries the migration.

Rollback: turn `Features:GuidedProject` off and deploy. The table stays.
