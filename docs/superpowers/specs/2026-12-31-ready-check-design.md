# Ready check (F12)

**Tier:** Spec-only · **Status:** approved · **Branch:** feat/ready-check (from main)

Piece 1 of [new graduate features](2026-12-31-new-graduate-features-decomposition.md). Design source: [handoff section F12](../../HANDOFF_ALL_PLANNED_FEATURES.md). The mockup is `mockup-13-ready-check.png`.

## Goal

The app starts above the level of a person who is new to programming. Such a person can choose a profile, understand little, and think that the fault is theirs. In two or three minutes, that person must learn whether to start in the app or with a free course. Success: a person who is new to programming opens `/ready` and can say what to do next.

## Requirements

- **R1:** `/ready` must work with no cookies. The page must send no request to `/api` or `/auth`. Each link to `/career-profiles` and the brand link must use `prefetch={false}`, because a prefetch runs server code that calls the API.
- **R2:** The page must first ask "Which language do you know best?" with four choices: C#, Python, JavaScript and "None of them yet".
- **R3:** After a language choice, the page must show five questions, one at a time, with the code in that language. The questions, the answers and the reasons come from handoff F12.3. The reason of question 3 is "The first call gives 30 and the second gives 0.", because the function name differs by language. Each question has four answers and "I am not sure". The page must show no clock and no right or wrong mark before the result.
- **R4:** A test must run the code of all five questions in all three languages. The test adds lines after the shown code that print the result. The run must prove the right answer of each question, and that each other answer is wrong.
- **R5:** After "None of them yet", the page must show the "Start with a free course" result and the courses, with no question.
- **R6:** The result must show the title, text, main button and link of the table in handoff F12.4, for 4 or 5, 2 or 3, and 0 or 1 right answers. "I am not sure" counts as not right. "See free courses" must move to the course list on the same page, and focus must move to the heading of the list.
- **R7:** Each result must show "This page saved nothing." and "Came here from the setup? Close this tab to go back to it." Only after the five questions, the result must also show "Five questions cannot measure you. This is only a suggestion."
- **R8:** After the five questions, the result must list each question with its code, the answer of the learner, the right answer and one line that says why.
- **R9:** The result must list the free courses of handoff F12.5, with "These sites are not part of this app." and "The course is free. The certificate from edX is not." For a chosen language: that course, then CS50x. After "None of them yet": CS50x, then the three other courses.
- **R10:** Each course link must open in a new tab and say "(opens in a new tab)".
- **R11:** "Choose a Career Profile", "Start in the app anyway" and "Look around the app anyway" must open `/career-profiles` with one press, also after 0 right answers.
- **R12:** No text on the page may have a percent, "failed", "beginner", or a promise about a job.
- **R13:** After a reload, the page must show the first question of R2 again. The page must not store or send an answer.
- **R14:** The second onboarding step, "Choose your Career Profiles", must show "New to programming? Try five short questions first." The link must open `/ready` in a new tab. The link must tell a screen reader "(opens in a new tab)".
- **R15:** The Career Profiles page must show the same line and link under the profile picker when the level that the page shows is Junior, or when the learner saved no level. Otherwise the line must not show.
- **R16:** The page must work at 320 px wide with no horizontal scroll of the page.
- **R17:** When the page moves to the next question or to the result, focus must move to the new heading. Each question is a `fieldset` with radio buttons.
- **R18:** `web/scripts/check-citations.mjs` must check the four course addresses.
- **R19:** What's New must have an entry for the check, with a link to `/ready`.

## Decisions

- (user) Build five questions and link the four courses of handoff F12.5 (F12-Q1, F12-Q2).
- (user) Stop at a pull request.
- (default) One pull request holds the page and both entry lines. The owner reads the page on a local build before the merge. Handoff F12.8 suggested two releases.
- (default) The data of question 4 is part of the shown code in each language: anonymous objects in C#, dictionaries in Python, objects in JavaScript. The test then runs the data that the learner reads.
- (default) The answers have a fixed order, and the right one is not always in the same place. No shuffle: it would need state for no gain.
- (default) A question is a form with `required` radio buttons and a "Next" button. The browser then says what is missing, with no code of ours.
- (default) The test of R4 runs `dotnet`, `python` and `node`. The `web` job in CI gets `actions/setup-dotnet` and `actions/setup-python`, so the test does not depend on the runner image.
- (default) The entry line opens a new tab in both places, so there is one link component.
- (default) No setting. Rollback removes the two lines and the page.

## Out of scope

- A "Back" button or "Start over". A reload starts again.
- A saved result, a level, or a choice of a Career Profile from the result.
- A link on `/signin`, on the Help page or on `/try`. The last two do not exist.
- Teaching programming.
- A change to the consent, the privacy page, the API or the database.

## Implementation notes

Files, in build order:

| File | Change | Tested by |
|---|---|---|
| `web/src/lib/ready-check/questions.ts` | New. Questions, answers, reasons, code per language, courses. No imports, so the citation script can load it. | R4: `questions.test.ts`, node environment |
| `web/src/lib/ready-check/result.ts` | New. Score 0 to 5 to title, text and actions; course order. | R6, R9, R12: `result.test.ts` |
| `web/src/components/ready-check/ready-check.tsx` | New client component. State only in memory. | R2, R3, R5 to R13, R17: `ready-check.test.tsx` |
| `web/src/components/ready-check/ready-check-link.tsx` | New. The entry line. | R14, R15 |
| `web/src/app/ready/page.tsx` | New, outside `(app)`. Header as `/sample-report`. | R1: `web/e2e/ready-check.spec.ts` |
| `web/src/components/onboarding/onboarding-flow.tsx` | Add the line. | R14: `onboarding-flow.test.tsx` |
| `web/src/app/(app)/career-profiles/page.tsx`, `career-profile-explorer.tsx` | Pass and use `showReadyCheck`. | R15: their tests |
| `web/scripts/check-citations.mjs` | Add the courses. | R18: run the script |
| `.github/workflows/ci.yml` | Add `actions/setup-dotnet` and `actions/setup-python` to the `web` job. | R4 in CI |
| `web/src/lib/whats-new/updates.ts` | Add the entry. | R19: `updates.test.ts` |
| `GLOSSARY.md`, `docs/PRODUCT_SPEC.md`, `docs/DESIGN_SYSTEM.md`, `docs/DECISION_LOG.md`, the handoff section 15 | Record the feature. | Read |

R16 is tested by the e2e spec at 320 px.

The owner opens the four course pages before the merge (F12-Q2).
