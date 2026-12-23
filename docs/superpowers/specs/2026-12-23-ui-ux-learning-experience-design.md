# UI/UX learning experience

**Tier:** Spec-only · **Status:** approved · **Branch:** feat/ui-ux-learning-experience (from main)

## Goal

Learners who prepare for technical interviews meet avoidable friction between a question, their answer and the feedback. The audit in `docs/design/2026-12-23-ui-ux-audit.md` scores the application 7.2 overall and 7.0 for learning. Success means that an independent reassessment finds each requirement below met, with no regression.

## Requirements

### Drills and Prep Bank

- **R1:** In an Interview Drill, the order must be: prompt, answer field, "Reveal key points", revealed content and rating, AI answer coach.
- **R2:** In the Prep Bank, the order must be: question, answer field with its save actions, "Reveal model answer", revealed content and rating, AI answer coach.
- **R3:** When the learner reveals key points or a model answer, focus must move to the heading of the revealed content.
- **R4:** `/drills` must show one tool at a time, chosen by two links in a `nav` named "Practice type": "Practice drills" and "Prep Bank". The links must set `?view=drills` or `?view=prep-bank`, and must keep the selected Career Profile. When the learner switches view, unsaved text in both tools must survive.
- **R5:** If the URL has no `view` but has `competency` or `question`, the page must open the Prep Bank. In every other case without `view`, the page must open Practice drills. An unknown `view` counts as no `view`.
- **R6:** The Career Profile picker on `/drills` must be one labelled select at every width.
- **R7:** Prep Bank question text must never show raw backticks. The full question must render inline code as code. List rows must strip the backticks.

### Coding Lab

- **R8:** Career Profile, Challenge, Language and Difficulty must be labelled selects in one toolbar at every width. Each Challenge option must include its difficulty and its status.
- **R9:** From 1280 px, the problem must be in the left column and the editor, "Run tests" and results in the right column.
- **R10:** At 1440x900 with the sidebar expanded, the top of the editor and the whole "Run tests" button must be visible without scrolling. This applies to a learner without a key.
- **R11:** The first example must be open. The other examples must be in one closed disclosure named "More examples (n)".
- **R12:** Below 1280 px, the order must be: problem, editor, "Run tests", results.

### Glossary

- **R13:** If the URL names no profile, no search text, no practice term and no hash, the Glossary must open on the learner's primary Career Profile. The page must read the primary profile from `/api/v1/bootstrap`. If that call fails, the page must show all profiles. A hash link must still reach a term of any profile. "All profiles" must stay available in the select.
- **R14:** Each entry must show the term, definition and example. Related competencies, questions and terms must be in one closed disclosure named "Related learning".
- **R15:** While practice is open, the filters and the entry list must not render.
- **R16:** Before the reveal, practice must show "Reveal definition" as the primary button and must not show the rating buttons. After the reveal, focus must move to the definition.

### Dashboard and navigation

- **R17:** A new learner has no interview, no study workspace and no learning plan item with `evidenceCount` above zero. For a new learner, the heading must say "Welcome", not "Welcome back".
- **R18:** For a new learner whose AI is blocked, the primary hero action must open Interview Drills. Its label must be "Start your first drill", or "Continue your drills" if a drill has a rating. The unlock action must be secondary, in the hero. The separate limited-mode notice and the AI budget card must not render. The AI consent callout must stay, because it is a separate decision.
- **R19:** Each "Your first week" step must be a link to its activity. For a new learner, this card must come directly after the hero, before What's new. If AI is blocked, the interview step must link to the unlock page and must say that it needs a key or consent.
- **R20:** The study step must show "Done" if a study workspace exists. The drill step must show "Done" if an Interview Drill has a rating. The interview step must show "Done" if an interview is completed. Other steps must show no status. The dashboard may add one best-effort call for drill progress. If that call fails, the drill step must show no status.
- **R21:** For a new learner, the empty review card and the empty "Recent interviews" card must not render.
- **R22:** Navigation must have labelled groups in this order: Dashboard and Today's review without a label; "Learn" (Career Profiles, Study, Glossary); "Practice" (Interview Drills, Coding Lab, New Interview); "Track" (Interview History, Progress & Insights); "Job search" (Job Descriptions, Resume); Settings last.
- **R23:** `/review` must mark "Today's review" as the current item, not Dashboard.

### Progress, report, hub and Study

- **R24:** The Learning plan must come before Learning activity on Progress.
- **R25:** Learning activity must list only counts above zero. The visible text must not contain "Asia/Manila".
- **R26:** The score change on Progress must be the difference between the two scores as displayed, to one decimal place.
- **R27:** If a question in the report has at least one assessed dimension score, the primary action must be "Work on your weakest answer". It must open and focus the question with the lowest mean dimension score on the same page. If two questions tie, the earlier one wins. "Start another interview" must be secondary. If no question has an assessed score, "Start another interview" must stay primary.
- **R28:** The answer comparison must not use the word "Removed" or a danger colour. A sentence that only the learner wrote must read "Only in your answer". A changed pair must read "Your answer" and "Stronger answer", without strikethrough. If the practice drill room compares two answers by the learner, the labels must be "First answer", "New answer" and "Only in your first answer". The full comparison must be in a closed disclosure. The added points must stay visible.
- **R29:** On the report, each rubric band explanation must be closed by default.
- **R30:** The competency hub must not render a card whose list is empty, even if the card holds a general link. If the hub has no resources, no link to `#hub-resources` must render.
- **R31:** The Study empty state must offer up to three topics from the learner's Career Profile. The topics must be the first learning plan items that are not proficient. If the plan has none, they must be the competencies with the highest coverage weight. Each topic must open the existing workspace form, prefilled, also when the learner is already on `/study`. Without a primary profile, the current empty state must stay.
- **R32:** When a study workspace loads, only the first lesson that is not complete must be open. If all lessons are complete, all must be closed. When the learner marks a lesson complete, that lesson must stay open. A lesson that the learner generates must open. A link to a lesson must open that lesson.

### Across the application

- **R33:** The limited-mode notice must be one compact row with a short message and one link. If both key and consent are missing, the link must go to `/settings#gemini-key`. If only consent is missing, the link must go to `/settings#privacy`. The compact row must always show this link, also where the caller hides actions today. Settings, onboarding, New Interview, and the interview and voice rooms must keep the full notice.
- **R34:** Instructions and explanations that are full sentences must be at least 14 px. Labels, counts, pills, dates and metadata may stay at 12 px.
- **R35:** axe must report no WCAG 2.2 AA violation in light and dark themes on `/`, `/career-profiles`, `/interviews/new`, `/coding`, `/drills?view=drills`, `/drills?view=prep-bank`, `/study`, one study workspace, `/glossary`, `/review`, `/progress`, `/answers`, `/settings` and one report. The orchestrator runs this check with the axe-core copy that `eslint-config-next` already installs.
- **R36:** Every existing deep link must still reach its target, including links that the API builds.
- **R37:** Unit tests, type check, lint, production build and the Playwright suite must pass.
- **R38:** If a returning learner has no AI access, the primary dashboard action must need no key. It must be "Start today's review" if a review is due, else "Practice an interview drill". The key or consent link must be secondary.
- **R39:** At 1440 × 900, the selected Prep Bank question must be fully visible without scrolling, and the Drills view must show the question, the answer box and "Reveal key points".
- **R40:** Answer boxes for drills and the Prep Bank must be at least 96 px high.
- **R41:** On a phone (390 × 844), the drill or Prep Bank question must start within the first screen. The question list, and the Prep Bank filters, must be in closed disclosures below the `xl` breakpoint. When the learner picks a question, the list must close and focus must move to that question.

### Round 2: defects that the first reassessment found

- **R42:** No screen may show a raw backtick from a Prep Bank question. Where a question is a list item, a heading or a paragraph, code must render as inline code. Where only plain text is possible, the backticks must be removed. In the competency hub, each Prep Bank question must link to that question in the Prep Bank.
- **R43:** In a study workspace that has a lesson, the lessons must come before the controls that generate a lesson. If a lesson is not complete, "Generate next lesson" must be an outline button. The separate "Lesson outline" must render only for four or more lessons, because the lesson headings already show the same status.
- **R44:** A lesson quiz must have one clear way to finish. The button for the whole quiz must be named "Finish quiz". If the quiz has one question, the "Check answer" button for that question must not render.
- **R45:** If the points that the stronger answer adds are together the whole stronger answer, "What the stronger answer adds" must not render, because it repeats the text above it.
- **R46:** A learning plan item must not offer "Study" and "Study this gap" together. The link to the hub must be named "Open competency hub". If AI is blocked, the first action of each item must be "Practice questions", which opens the Prep Bank for that competency, and the item must not repeat the key or consent link.
- **R47:** If AI is blocked, the primary action on Career Profiles and in the competency hub must need no key. The key or consent link must be secondary.
- **R48:** On the dashboard, "Due for review" must show its topics in columns from 1024 px, and "Open today's review" must be a button in the card header area.
- **R49:** Glossary practice must offer specific terms before topic areas of the same rating. A topic area is an entry whose name equals the name of one of its competencies, without regard to case. After the learner rates a term, "Next term" must be the primary button. If the list shows more than one letter, a row of letter links must let the learner jump to a letter.
- **R50:** On the report, the text of the study prompt must be in a closed disclosure, and "Copy prompt" must be an outline button. If the copy fails, the disclosure must open.
- **R51:** If only consent is missing, the interview link in the Coding Lab must ask for consent, not for a key.

### Round 3: defects that the second reassessment found

- **R52:** In a lesson, "Mark lesson complete" must come after the recall prompts and the quiz. If the primary source is also the only citation, the lesson must name it one time.
- **R53:** From 640 px, the study workspace header must show the profile, the competency, the hub link and "Rename workspace" in one row that can wrap. "Delete this workspace" must be at the end of the page, not in the header.
- **R54:** The report must show its sections in this order: score, strengths and priority improvements, per-question review, dimensions, language and delivery, recommended practice, study prompt. The page navigation must use the same order.
- **R55:** On the report, the question that is open at first must be the weakest answer. If there is no weakest answer, it must be the first question. The scores of a question must use the full card width below the answer and the feedback. "Explain this" must look like a text disclosure, not an outline button.
- **R56:** On Progress, the rubric guidance and "See evidence" of a dimension must share one row when the guidance is closed. A recurring gap must not have an empty line before "See evidence". A learning plan item must show mastery, evidence and the last practice date in one line that can wrap.
- **R57:** If a review is due and no interview is open, the primary dashboard action must be "Start today's review", also when AI is available. "Start interview" must then be the second action, and "Progress & insights" must not render in the hero. From 1280 px, "AI budget" must be below "Recent interviews".
- **R58:** In Today's review, if AI is blocked, the first action of a learning plan item must be "Practice questions", which opens the Prep Bank for that competency. The item must not repeat the key or consent link. The first action of the first item must be the only solid button, for each type of item.
- **R59:** From 1024 px, each step of the guided path in the competency hub must be one row: the step on the left and its links on the right. On Career Profiles, a closed competency must be at most 72 px high, and its hub link must be named "Open competency hub".
- **R60:** A Prep Bank list item must show a practice status only after the learner rates the question. In the Coding Lab, the limited-mode notice must be below the challenge, because the tests need no key. If the profile has no challenge, the notice must keep its current position.
- **R61:** Backticks in a report question, a lesson quiz or a recall prompt must render as inline code.

### Round 4: defects found in the third reassessment

- **R62:** An evidence link inside a sentence must not change the line spacing of that sentence. Its touch target must stay at least 44 px high. This applies to the report dimensions, the report language section and the recurring gaps.
- **R63:** All facts in a learning-plan metadata line must use one text size.
- **R64:** When the report shows "Work on your weakest answer", it must not also show "See evidence". Both actions go to the same section.
- **R65:** From `sm`, the recall actions must be in one row at their natural width. The study danger zone must be as wide as the page content.
- **R66:** On Career Profiles, a linked skill with no evidence must not show "Evidence details". The coding capability pill must be as wide as its text.
- **R67:** A message that explains why an AI feature is off must name the missing item. When only the AI consent is missing, it must not ask for a Gemini API key.

## Decisions

- Put the AI coach after self-rating content, because the key-free loop must work without interruption. (default)
- Use links with `?view=` instead of tabs, because each tool then has an address and works with the back button. (default)
- Add only Today's review to the navigation. My Answers stays on Progress, because more items would push Settings below the fold. (default)
- Replace the Coding Lab challenge list with a select. The list took 18rem that the editor needs. Status stays visible in each option. (default)
- Change the presentation of the answer comparison and keep its algorithm. The algorithm is correct; the label is misleading. (default)
- Reverse the design-system rules that `/review` has no navigation entry and that navigation has twelve items. The spaced review is the core of the learning loop. (default)
- Reverse these `docs/DESIGN_SYSTEM.md` rules too: unlock as the primary newcomer action, What's new directly below the hero, empty copy in hub sections, Coding Lab profile tabs, the AI coach before the reveal, the limited-mode status and first-week card without actions, disabled glossary rating buttons before the reveal, the "Removed" label with its danger tint, and Learning activity before the Learning plan with all nine counts. (default)
- Accept one test failure in this checkout: `build-tokens.test.ts` compares LF text with a file that Git checked out as CRLF. The committed file is correct. (default)
- The goal owner asked for an autonomous run, so the orchestrator approves the gates. (user)
- Add R38 to R51 after measurement and reassessment of the first round. The orchestrator approved them under the autonomous run. (default)
- Add R52 to R61 after the second reassessment. The orchestrator approved them under the autonomous run. (default)
- Add R62 to R66 after the third reassessment. The orchestrator approved them under the autonomous run. (default)
- When a review is due, R57 applies before R18 for a new learner too, and the "Due for review" card shows. R21 hides only an empty card. (default)
- Navigation inside the app to `/drills` must follow R5 like a first load. Unsaved drafts must survive it, as R4 says. (default)
- Add R67 after the final code review. The orchestrator approved it under the autonomous run. (default)
- Lead the dashboard with the due review for every learner, because recall at the due time has more learning value than a new interview. (default)
- Put feedback before the rubric on the report, because the learner acts on feedback. The rubric explains the score. (default)
- Find topic areas by name, because the glossary data has no type field and stored content is out of scope. (default)

## Out of scope

- API, database, consent and stored-data changes.
- A saved checklist in the competency hub.
- New visual identity, new tokens and new dependencies.
- New lesson, question or glossary content.
- Interview room and voice screens.
- Report links from a rubric dimension to a competency hub. No data maps one to the other.

## Implementation notes

OpenCode workers implement. The orchestrator reviews and reassesses.

| Package | Requirements | Main files under `web/src` |
|---|---|---|
| A | R1–R7, R13–R16, the compact variant for R33 | `components/ai/ai-unavailable-notice.tsx`, `components/drills/*`, `components/answer-coach/*`, `components/glossary/*`, `app/(app)/drills`, `app/(app)/glossary`, `lib/glossary/*` |
| B | R8–R12, R17–R23 | `components/coding/*`, `app/(app)/page.tsx`, `components/app-shell/*` |
| C | R24–R32 | `app/(app)/progress`, `app/(app)/study`, `components/progress/*`, `components/interviews/*`, `components/career-profiles/*`, `components/study/*`, `components/practice/*` |
| D (last) | R33 call sites, R34, R35, `docs/DESIGN_SYSTEM.md`, Playwright | Every remaining file, including Settings, explainer, documents and review |
| E (round 2) | R42, R47 in the hub, R49 | `components/drills/*`, `components/glossary/*`, `lib/glossary/*`, `components/career-profiles/competency-hub.tsx`, search and answers |
| F (round 2) | R43–R46, R50 | `components/study/*`, `components/interviews/*`, `components/progress/*` |
| G (round 2) | R47 on Career Profiles, R48, R51 | `components/career-profiles/career-profile-explorer.tsx`, `components/review/review-queue-card.tsx`, `components/coding/*` |
| H (round 3) | R59 in the hub, R60 in the Prep Bank | `components/career-profiles/guided-path.tsx`, `components/drills/*` |
| I (round 3) | R52–R56, R61 | `components/study/*`, `components/interviews/*`, `components/progress/*`, `app/(app)/progress` |
| J (round 3) | R57, R58, R59 on Career Profiles, R60 in the Coding Lab | `app/(app)/page.tsx`, `components/review/*`, `components/coding/*`, `components/career-profiles/career-profile-explorer.tsx` |
| K (round 4) | R62–R66 | The files of package I, `components/career-profiles/career-profile-explorer.tsx` |

Packages A to C also apply R34 to their own files.
Component tests cover each requirement. Playwright and the audit probe cover R9, R10, R12, R35 and R36.
