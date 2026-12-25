# UI/UX scoring guide (fixed for every round)

Written 25 December 2026, before the running app was inspected. Later rounds use these anchors, personas and tasks unchanged. A change to this file makes scores incomparable; record it in the audit if it ever happens.

## Scoring rules

- Nine criteria, each 0-10 in 0.5 steps. **Overall = plain mean of the nine, one decimal.**
- Score only what was observed in a real browser. A claim read from code is "unverified" and cannot raise a score.
- A score needs every test at its level to hold. One failed test at level N means the score is below N.
- Below 6: a core flow of that criterion is broken or absent for a whole persona or viewport.
- Severity: **P1** harms learning or blocks a loop. **P2** slows or confuses the learner. **P3** polish.
- Screens in scope: every route under `web/src/app`, at 1440x900, 820x1180 and 390x844, light theme, with dark-mode spot checks.
- A **learning loop** is: prompt, attempt, reveal, self-check, rating, schedule, next item. Loops: Interview Drills, Prep Bank, Today's review, glossary practice, Coding Lab, Study, Interview (needs a Gemini key).

## Counting steps in persona tasks

- One click or tap = 1 step. Enter or Space that activates something = 1. Opening a native `select` and choosing = 2.
- Typing and scrolling are not steps. Scrolling needed to find the next control is noted.
- "From X": the count starts with X loaded and nothing open.
- "Without leaving the page": the route pathname does not change.
- PASS needs the bar met by the path a first-time learner would reasonably find from visible labels. A path that only the auditor knows from the code is a FAIL, noted.

## Criteria

### 1. Learning effectiveness (retention, progression, interview readiness)

| Score | Observable tests |
|---|---|
| 6 | Practice with answers and self-rating exists. Some loops end with no next action. Weak areas are hard to find. Schedule is invisible. |
| 8 | Every key-free loop has attempt before reveal, a self-check against explicit criteria, a rating, and a next item in one step. A spaced review queue exists and shows when items return. The learner can find a weak area from the Dashboard. |
| 9 | All of 8, plus: the app names the weakest area with its evidence and starts practice on it; ratings from every loop change what is recommended next; the learner sees progress against the target level per competency, from key-free practice too; feedback after a miss says what to do differently. |
| 10 | All of 9, plus: interleaved and level-progressive sequencing that the learner can see; a readiness statement that is honest about evidence and lists the gaps to close; no loop has a dead end; first session reaches a completed loop with no setup detour. |

**Task link (caps, applied after the anchors).** "Learning tasks" are tasks marked [L].
- Any [L] task FAIL: at most 8.0.
- Two or more [L] tasks FAIL, or any persona fails all its tasks: at most 7.0.
- Any reproduced P1 that blocks a key-free loop: at most 6.0.
- 9.0 or more requires every [L] task PASS. 10 requires every task PASS.

### 2. Career-specific UX (adapts to profile and level)

| Score | Observable tests |
|---|---|
| 6 | Profile changes the content list. Level is stored but mostly not reflected. |
| 8 | Profile and level set the defaults in Dashboard, Drills, Prep Bank, Coding Lab, Progress and Glossary. The current profile and level are visible where they filter content. Switching is at most 2 steps. |
| 9 | All of 8, plus: no screen shows another profile's content or wording by default; level changes expectations shown (not only filtering); a profile with no coding or no content at a level says so and offers the right alternative. |
| 10 | All of 9, plus: each profile has a recognisably different practice path (formats that fit the role, for example design trade-offs for architects, people scenarios for managers) and readiness is judged against that role and level. |

### 3. Readability

| Score | Observable tests |
|---|---|
| 6 | Readable, but long walls of text, small muted text or wide lines appear on core screens. |
| 8 | Sentences 14px or larger; body lines about 45-85 characters; prompts and answers are structured (headings, lists, code blocks); no raw Markdown; jargon explained or linked. |
| 9 | All of 8, plus: every core screen can be scanned in about 5 seconds for "what is this, what do I do"; no repeated or redundant copy on the same screen; long reference content is chunked. |
| 10 | All of 9 on every screen and viewport, with no copy a first-time learner would need to reread. |

### 4. Visual hierarchy

| Score | Observable tests |
|---|---|
| 6 | Several screens have competing primaries or no obvious start point. |
| 8 | One solid primary per viewport; the task content is the largest thing in the first viewport on learning screens; secondary actions are visibly secondary. |
| 9 | All of 8, plus: at all three widths the primary task and primary action are in the first viewport on core screens; chrome, filters and notices never outrank the task. |
| 10 | All of 9, and a squint test of every screen finds the same first, second and third element the screen intends. |

### 5. Consistency with the design system

| Score | Observable tests |
|---|---|
| 6 | Visible drift: ad hoc colours, radii, button styles or vocabulary. |
| 8 | Tokens, components, rating vocabulary and state patterns match `docs/DESIGN_SYSTEM.md` on core screens; at most a few small departures. |
| 9 | At most 2 minor departures found anywhere; empty, loading and error states use the shared patterns. |
| 10 | No departure found. |

### 6. Alignment

| Score | Observable tests |
|---|---|
| 6 | Several visibly ragged grids, uneven gutters or misaligned controls. |
| 8 | Consistent left edges and gutters; controls in a row share height and baseline on core screens. |
| 9 | At most 2 minor misalignments at any audited width. |
| 10 | None found at any width, including wrapped states. |

### 7. Responsiveness (1440, 820, 390)

| Score | Observable tests |
|---|---|
| 6 | Horizontal overflow, clipped controls or a core task that is painful at one width. |
| 8 | No overflow or clipping; every task can be completed at all three widths; targets 44px. |
| 9 | All of 8, plus: at 390 the prompt and first action of each loop are in the first screen; after reveal and rating the next action is reachable without hunting; 820 uses the width sensibly. |
| 10 | All of 9, with layouts that feel designed for each width, not only reflowed. |

### 8. Accessibility

| Score | Observable tests |
|---|---|
| 6 | Some controls unreachable by keyboard, invisible focus, or contrast failures on core screens. |
| 8 | No serious or critical axe violations on audited routes; full keyboard completion of each loop; visible focus; AA contrast in light and dark. |
| 9 | All of 8, plus: no axe violations at all; focus moves to the new content after reveal, rate and next and is never lost to `body`; state changes are announced; one H1 and ordered headings. |
| 10 | All of 9, plus: keyboard efficiency (skip links, few tabs to the primary action, at most about 10) on every core screen, and reduced motion respected. |

### 9. Usability (steps, cognitive load, navigation)

| Score | Observable tests |
|---|---|
| 6 | Persona tasks often exceed their bars; navigation labels are ambiguous; state is lost. |
| 8 | At least 80% of persona tasks PASS; the current location is always shown; unsaved text survives or warns. |
| 9 | All tasks PASS; no duplicate or competing routes to the same goal that confuse; every screen offers the next step. |
| 10 | All tasks PASS with steps to spare and no observed hesitation point. |

Task caps: under 80% of all persona tasks PASS caps Usability at 7.5; under 60% caps it at 6.5.

## Personas and tasks (reuse unchanged)

Each persona is its own test account (test auth accepts the `X-Test-Email` header). Level and profile are set at onboarding.

### A. Jun: junior .NET developer (`dotnet-backend-engineer`, Junior), 1440

- **A1 [L]** From Dashboard: find my weakest topic and start a drill on it. Bar: 3 steps or fewer, and the app (not memory) tells me the topic is weak.
- **A2 [L]** From the Prep Bank: answer a question, rate it, and see what to do or review next. Bar: without leaving the page, next question in 1 step after rating.
- **A3 [L]** While on a drill with a typed draft: look up a technical term and come back. Bar: 2 steps or fewer, without leaving the page, draft intact.

### B. Sam: senior full-stack engineer (`full-stack-product-engineer`, Senior), 1440

- **B1 [L]** From Dashboard: work through today's review. Bar: review opens in 1 step; every item is recalled and rated without leaving the page; the end says what comes next.
- **B2** From Dashboard: open a coding challenge for my profile and run tests. Bar: 3 steps or fewer to the run.
- **B3 [L]** From Dashboard: find practice on a named topic ("caching") and reach a question on it. Bar: 3 steps or fewer.

### C. Ari: Cloud Solutions Architect candidate (`cloud-solutions-architect`, Architect), 820

- **C1 [L]** From Dashboard: reach an architecture-level practice prompt for my role. Bar: 2 steps or fewer, and the screen shows the profile and level.
- **C2 [L]** From Dashboard: find what is expected at my level for one competency and start practice on it. Bar: 4 steps or fewer.
- **C3 [L]** From Dashboard: see which competencies I have and have not practised. Bar: 2 steps or fewer, with drill ratings counted.

### D. Kit: AI-103 certification taker (`ai-engineer`, Mid-level), 1440

The product has no certification content; this is a recorded product limitation, not a score deduction by itself.

- **D1 [L]** From Dashboard: find practice on retrieval-augmented generation and start it. Bar: 3 steps or fewer.
- **D2 [L]** Answer it, mark it weak, and confirm when it comes back. Bar: without leaving the page, the return date or queue placement is shown.
- **D3** From Dashboard: reach a curated official study resource for that area. Bar: 4 steps or fewer.

### E. Mo: new mobile-only engineering manager (`engineering-manager`, Senior), 390

- **E1 [L]** From the sign-in page as a new account: finish onboarding in limited mode and reach the first practice prompt. Bar: 12 taps or fewer, no dead end.
- **E2 [L]** From Dashboard: drill a question, rate it, go to the next. Bar: prompt within 2 taps; next prompt 1 tap after rating.
- **E3** From Dashboard: see my progress and what to do next. Bar: 2 taps or fewer, and the next action is startable from that screen.

## Seeded state (before the tasks)

For A to D, through the public API of the test stack (no Gemini key):

- Drill ratings across at least 6 drills with a deliberate weak cluster: the drills of one competency rated `Needs practice`, others `Solid` or `Strong`.
- At least 4 Prep Bank ratings (mixed) and one saved draft; 2 glossary term ratings.
- One study workspace with one manual resource.
- Rating timestamps moved back several days in the local test database, so that items are due today.
- E starts empty.

## Round report format

Overall, learning effectiveness, nine criterion scores with evidence, persona table (PASS/FAIL, steps, what happened), findings by severity (route, seen, why it hurts, smallest fix, files), and limitations.
