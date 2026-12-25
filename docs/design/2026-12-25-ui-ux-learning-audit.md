# UI/UX and learning audit

Scored against [2026-12-25-ui-ux-scoring-guide.md](2026-12-25-ui-ux-scoring-guide.md). Branch `feat/ui-ux-learning-audit`, 25 December 2026.

## Round 0 (baseline)

**Overall: 7.2 / 10. Learning effectiveness: 5.5 / 10.** Persona tasks: 9 of 15 pass; 6 of 12 learning tasks fail.

### Scores

| Criterion | Score | Main evidence |
|---|---|---|
| Learning effectiveness | **5.5** | Re-practising a drill with the same result saves nothing. Profile "Practice" ends at a key prompt. No screen names a weak topic from key-free ratings. Prep Bank ends with no next step. Persona A fails all three tasks, so a core learning flow is absent for a whole persona (below 6). Today's review is the one complete loop. |
| Career-specific UX | **7.0** | Drills and Prep Bank default to profile and level; hub shows the level expectation. The hub opens a Junior question for an Architect. Search ignores the profile. Dashboard and Progress do not show or use the level. |
| Readability | **7.5** | Prompts and answers are well structured, no raw Markdown seen. Prep Bank intro runs about 150 characters a line at 1440; key notices and "Needs a Gemini key" repeat on one screen; Coding Lab spec is one dense block; Glossary is 18,000 to 21,000 px long. |
| Visual hierarchy | **7.0** | Desktop drills and Coding Lab put the task and primary action first. At 390 filters and profile cards fill the first screen; "Hide practice" becomes the solid primary on review; the 11-profile chooser outranks the selected profile. |
| Consistency with design system | **7.5** | Tokens, type and controls are consistent in light and dark. Dashboard shows three "Add Gemini API key" calls (the design system asks for one compact row); 390 drill prompt is not in the first screen; "Practice question" and "Practice term" both appear on a glossary card. |
| Alignment | **8.0** | Consistent left edges and gutters. Minor: "Show all levels" indented at 390; fieldset rule runs from the rating heading; drilled counter wraps awkwardly at 820; stacked New Interview buttons have ragged widths. |
| Responsiveness | **8.0** | No horizontal overflow on any audited route at 1440, 820 or 390. All tasks completable. Only undersized target is an inline glossary term (inline exception). Not 9: loop prompts and actions fall below the first screen at 390. |
| Accessibility | **8.0** | axe: 0 violations (23 routes x 3 widths light, 8 routes x 3 widths dark, onboarding step 1 at 1440/820). One H1 per page. Drill, Prep Bank, review and glossary loops completed by keyboard with visible focus. Not 9: focus drops to `body` after Prep Bank rating, glossary rating and onboarding step changes. |
| Usability | **6.5** | 60% of tasks pass (cap 7.5). Typed drafts are lost silently on in-app navigation. Profile "Practice" is a dead end without a key. |

### Persona tasks

| Task | Result | Steps | What happened |
|---|---|---|---|
| A1 Jun: find weakest topic, drill it | FAIL | n/a | Nothing on Dashboard or Progress names a weak topic. Progress suggests Async and concurrency, which Jun rated Solid. Due previews are not links. |
| A2 Jun: Prep Bank answer, rate, next | FAIL | n/a | After "Got it": no Next, no return date. Learner scrolls back and picks from the list. |
| A3 Jun: look up a term mid-drill | FAIL | n/a | No term is linked before reveal; Search has no glossary results; going to Glossary empties the draft without warning. |
| B1 Sam: today's review | PASS | 1 to open, 21 for 5 items | All recalled and rated in place, return dates shown, end offers the next items. |
| B2 Sam: coding challenge, run tests | PASS | 2 | Profile preselected; tests ran (0 of 4 on starter code). |
| B3 Sam: practice on "caching" | PASS | 2 | Search then first result. That result is an AI Engineer question, not Sam's profile. |
| C1 Ari: architecture prompt | PASS | 1 | Drills open at Architect with prompt and Reveal in the first screen at 820. |
| C2 Ari: level expectation, then practise | FAIL | dead end at 2 | Expectation visible at step 1; "Practice" opens New Interview "Unlock with a Gemini key". The hub route takes 3 to 4 steps and opens a Junior question. |
| C3 Ari: practised vs not | FAIL | n/a | Progress says "0 of 5 linked skills assessed" although 6 drills and 5 questions are rated. |
| D1 Kit: RAG practice | PASS | 1 | Open Interview Drills; RAG drill is first. |
| D2 Kit: mark weak, see return | FAIL | n/a | Stored rating is pre-checked, choosing it sends no request, no return date. |
| D3 Kit: official study resource | PASS | 4 | Profile, competency, hub, resource (Weaviate, Cohere, Ragas docs). |
| E1 Mo: onboard on phone, first prompt | PASS | 10 taps | No dead end. Lands mid-Dashboard after the tour. |
| E2 Mo: drill, rate, next | PASS | 1 tap to drill, 1 to next | Prompt needs scrolling at 390; Next is just below the screen after rating. |
| E3 Mo: progress and next action | PASS | 2 taps | Menu, Progress; "Open Interview Drills" is startable. Progress itself says little. |

### Findings: P1

**P1-1. Re-practice with the same result is not recorded** (`/drills`)
- Saw: on a rated drill, reveal pre-checks the old rating and shows "Next drill" at once. Choosing that rating, also after "Replay drill", sends no `PUT`.
- Why: repeat practice is the retention loop. It is not saved or rescheduled, and the screen's own "replay the drill and rate it again" cannot be done.
- Smallest fix: the radios reflect only this attempt; show the old value as "Last time: Needs practice". Confirm the API refreshes the rating time on an identical rating (unverified).
- Files: `web/src/components/drills/drill-deck.tsx` (`replay`, `rate`, rating radios).

**P1-2. Career Profile "Practice" is a dead end without a key** (`/career-profiles`)
- Saw: every learning-map and suggested-order "Practice" opens `/interviews/new`, which asks for a Gemini key and drops the competency.
- Why: the main route from "what is expected" to practising it is blocked, though Prep Bank questions exist for it.
- Smallest fix: when AI is blocked, link "Practice" to the Prep Bank for that competency at the learner's level (the hub already has an `aiBlocked` branch).
- Files: `web/src/components/career-profiles/career-profile-explorer.tsx`.

**P1-3. Weak areas are invisible without AI reports** (`/`, `/progress`, competency hub)
- Saw: drill, Prep Bank and glossary "Needs practice" ratings change nothing shown. Suggested priorities follow coverage weight only; hub says "Not started. No evidence yet". The hub copy also says "practice drill" counts but "Interview Drills" do not.
- Why: the learner cannot tell where to work.
- Smallest fix: a separate "self-rated" signal (keep mastery rules as they are): "Weakest: {competency} · 1 drill, 2 questions Needs practice · Practice" on Dashboard and Progress, and the same counts on the hub.
- Files: `web/src/app/(app)/page.tsx`, `web/src/components/progress/learning-plan-panel.tsx`, `web/src/components/career-profiles/competency-hub.tsx`.

**P1-4. Prep Bank loop has no ending** (`/drills?view=prep-bank`)
- Saw: after rating there is no next action or return date and focus falls to `body`. Rating sits below the rubric list, a disabled "Explain this" block and sources.
- Why: the learner must navigate by hand between every question.
- Smallest fix: after rating, show the same Next button drills use plus when it returns, and focus it.
- Files: `web/src/components/drills/prep-bank-panel.tsx`.

### Findings: P2

| # | Route | Saw | Why it hurts | Smallest fix | Files |
|---|---|---|---|---|---|
| P2-1 | `/drills`, `/drills?view=prep-bank` | Typed answer is gone after using the sidebar and going back. No warning. Switching drills inside the page keeps it. | Loses the learner's attempt. | Call the existing `useUnsavedChanges` while the draft differs from the saved one. | `drill-deck.tsx`, `prep-bank-panel.tsx`, `web/src/lib/use-unsaved-changes.ts` |
| P2-2 | `/drills`, `/glossary` | No return date after rating. A miss is due at once by design, but nothing says so. Glossary practice shows no selected rating or confirmation and drops focus to `body`. | The schedule is invisible; unsure it saved. | One line "Saved. Back {date or 'now in Today's review'}", pressed state, focus on Next. | `drill-deck.tsx`, `web/src/components/glossary/glossary-browser.tsx` |
| P2-3 | `/drills`, Search | No term links before reveal (6 drills checked); after reveal only 2 of 6 had one. Search has no glossary results. | Looking up a term means leaving the task. | Link terms in prompts with the existing glossary rendering, or add glossary to Search (fit of either is unverified). | `drill-deck.tsx`, `web/src/components/search/global-search.tsx`, `web/src/components/markdown/markdown-view.tsx` |
| P2-4 | Competency hub | "Open Prep Bank question" and "Review questions" open the Junior question for an Architect. | Practice starts at the wrong level. | Pick the first question at the learner's level, else the first. | `competency-hub.tsx`, `web/src/components/career-profiles/guided-path.tsx` |
| P2-5 | `/` | Three "Add Gemini API key" calls; "Due for review" previews are not links. | Upsell outranks learning; due items look clickable. | One compact row; link each preview. | `web/src/app/(app)/page.tsx` |
| P2-6 | `/drills`, `/coding` at 390 | Drill prompt text is below the first screen; Prep prompt starts near the bottom; after reveal the rating is about 3,000 px further down; Coding editor is far below. | Heavy scrolling per question; contradicts the design system's 390 rule. | Fold profile and level into one closed disclosure below `xl`; drop the page description on phones. | `drill-deck.tsx`, `prep-bank-panel.tsx`, `web/src/app/(app)/drills/page.tsx` |
| P2-7 | `/` after onboarding, 390 | Tour scrolls down and leaves the page there after Skip; "Start your first drill" is off screen. | A new learner misses the first action. | Scroll to top when the tour ends or is skipped. | `web/src/components/tour/tour-player.tsx` |
| P2-8 | Search | "caching" lists another profile first; "retrieval-augmented generation" finds nothing in AI Engineer ("RAG" does). | Wrong-role practice, or looks like no content. | Rank the learner's profile first; match common acronyms both ways. | `global-search.tsx`, `src/InterviewCoach.Api/Endpoints/SearchEndpoints.cs` |
| P2-9 | `/review` | After opening an item, "Hide practice" is the solid primary; finished cards stay expanded; "due today" count does not drop. | Primary points backwards; long page. | Make Hide a quiet button, collapse finished cards, update the count. | `web/src/components/review/review-queue-card.tsx`, `review-queue-board.tsx` |
| P2-10 | `/career-profiles` | The 11-card chooser sits above the selected profile (over one screen at 820 and 390). | Returning learners scroll past it every visit. | Collapse the chooser once a profile is selected. | `career-profile-explorer.tsx` |
| P2-11 | `/study/[id]` limited mode | Disabled generators and repeated "Needs a Gemini key" come first; Resources are collapsed below. | The usable part is hidden. | When AI is off, put Resources first and open, with one notice. | `web/src/components/study/study-workspace.tsx` |

Paths without a folder are under `web/src/components/drills/` or `web/src/components/career-profiles/`.

### Findings: P3

- Arrow keys on the drill rating save each option passed through.
- Tabs from page load to the main control at 1440: drill answer 33, Prep Bank reveal 49, glossary practice 25, review 21.
- Onboarding: step 2 is about 3,200 px at 390, the suggested profile is not preselected, and the URL `step` value lags the visible step. "Show me on leaderboards" is pre-checked.
- Glossary uses one narrow column at 1440 and very long pages; competency names appear as terms.
- Selected filter chips are solid on Leaderboard and My Answers but subtle on Drills.
- A job description created without a key shows "Analysis failed... usually temporary" (created through the API here; the UI path is unverified).

### Signature moment

1. **Fix my weak spot (recommended).** Dashboard names the weakest topic with its evidence, one tap starts practice at the learner's level, rating shows when it returns, one tap goes to the next weak item. Covers P1-3, P1-4, P2-2 and tasks A1, A2, C3, D2.
2. **One finish block for every loop.** Rate, return date, next; same on drills, Prep Bank and glossary. Smaller, but does not tell the learner where to start.
3. **Today's review as a one-card session.** Already passes its task; lowest learning gain.

P1-1 and P1-2 are bugs to fix whichever is chosen.

### Limitations

- No Gemini key: interview room, reports, `/practice/[id]`, AI coach, lessons, quizzes and Explain It Back were not audited. `/interviews/[id]` and `/resumes/[id]` were not reached.
- The product has no certification content, so AI-103 readiness cannot be tested.
- Next dev server with test sign-in; performance not judged. Screen reader output, reduced motion and keyboard walks of Coding Lab and Study not checked.
- Seeding: rating timestamps were moved back 4 days in the local test database. Study workspaces got curated resources but no manual one (a deviation from the guide). Task runs changed some ratings.
- The full-route sweep used one persona (Jun); dark mode covered 8 routes.

## Round 1 (after "Fix my weak spot", changed screens)

**Overall: 7.8 / 10 (was 7.2). Learning effectiveness: 7.5 / 10 (was 5.5).** Persona tasks: 14 of 15 pass (was 9); 1 of 12 learning tasks fails (was 6). No P1 found.

### Scores

| Criterion | R0 | R1 | Evidence and what blocks the next level |
|---|---|---|---|
| Learning effectiveness | 5.5 | **7.5** | Weak spot named with evidence on Dashboard, Progress and hub; drills, Prep Bank, review and glossary now end with a return date and a next item. Not 8: Coding Lab has no rating and no next challenge (round 0 did not call this out). A3 alone would cap at 8.0. |
| Career-specific UX | 7.0 | **7.5** | Hub opens the question at the learner's level; Glossary and Coding Lab default to the profile; search matches acronyms. Not 8: explorer "Practice" opens a Junior question for an Architect. |
| Readability | 7.5 | **7.5** | Prompts link some terms. Not 8: "did" and "unknown" are linked as jargon, many real terms are not linked, Prep Bank intro runs about 105 characters a line. |
| Visual hierarchy | 7.0 | **8.0** | At 1440 the task and primary action lead; review no longer makes "Hide" the primary; profile chooser is collapsed. Not 9: at 390 "Reveal key points" is below the first screen and "Reset progress" sits above the task. |
| Consistency with design system | 7.5 | **8.0** | One key link on Dashboard, compact limited-mode row in Study. Small departures: a second "Next step" card beside the finish block, two key links in Prep Bank after reveal, rule line through the rating heading, "Practice question" beside "Practice term". |
| Alignment | 8.0 | **8.0** | Minor: the rule line above; ragged hero button widths at 390. |
| Responsiveness | 8.0 | **8.5** | No overflow on screens checked at 390 and 820; drill and Prep prompts now start in the first screen; after rating the next button is focused and in view. Not 9: first action below the fold at 390. |
| Accessibility | 8.0 | **7.5** | axe on 11 changed views (1440 light and dark, 390 light): clean except the competency hub, `label-content-name-mismatch` (serious) on Coding Lab links. The code predates round 1, so round 0's 8.0 was 0.5 too high. Focus now moves correctly after rating; still drops to `body` between onboarding steps. |
| Usability | 6.5 | **7.5** | 93% of tasks pass; sidebar and browser navigation now warn about drafts. Not 8: switching Career Profile still drops a typed draft silently. |

### Persona tasks

| Task | R0 | R1 | Steps | What happened |
|---|---|---|---|---|
| A1 Jun: find weakest topic, drill it | FAIL | PASS | 1 | Dashboard "Practice it" lands on the weak drill. |
| A2 Jun: Prep Bank answer, rate, next | FAIL | PASS | 1 after rating | "Saved. Back in Today's review on Dec 28" and focused "Next weak question". |
| A3 Jun: look up a term mid-drill | FAIL | **FAIL** | n/a | Lookup works where a term is linked (2 steps, draft intact). Jun's weak drill has none ("singleton", "scoped" unlinked); 5 of 19 .NET drill prompts have a link; Search has no glossary results. |
| B1 Sam: today's review | PASS | PASS | 1 to open, 21 for 5 | Done cards collapse, due count drops, end offers the next items. |
| B2 Sam: coding challenge, run tests | PASS | PASS | 2 | Tests ran. |
| B3 Sam: practice on "caching" | PASS | PASS | 2 | Still another profile's question: Full-Stack has no "caching" content, and Search does not say so. |
| C1 Ari: architecture prompt | PASS | PASS | 1 | Cloud & Solutions Architect, "starting at your target level: Architect". |
| C2 Ari: level expectation, then practise | FAIL | PASS | 2 (4 to reach Architect) | Passes narrowly: "Practice" opens a Junior question. The hub route takes 3 and lands on Architect. |
| C3 Ari: practised vs not | FAIL | PASS | 1 | Progress "Self-rated practice" with per-competency counts and "Not practiced yet (15)". |
| D1 Kit: RAG practice | PASS | PASS | 1 | Dashboard "Practice it". |
| D2 Kit: mark weak, see return | FAIL | PASS | in place | "Last time: Needs practice", same rating saves again, "It's in Today's review now." |
| D3 Kit: official study resource | PASS | PASS | 4 | Explorer, competency, hub, resource. |
| E1 Mo: onboard on phone, first prompt | PASS | PASS | 11 taps | Tour no longer leaves the page scrolled. Round 0 said 10; that was a miscount of the same flow. |
| E2 Mo: drill, rate, next | PASS | PASS | 1 to drill, 1 to next | Prompt in the first screen. |
| E3 Mo: progress and next action | PASS | PASS | 2 taps | "Practice it" startable on Progress. |

Round 0 findings: P1-1 to P1-4 are fixed (P1-2 keeps a level defect). P2-2, P2-4 to P2-7 and P2-9 to P2-11 are fixed; acronym search (P2-8) is fixed. P2-1 (drafts) and P2-3 (term lookup) are partly fixed.

### Findings: P2

| # | Seen | Smallest fix | Files (under `web/src/`) |
|---|---|---|---|
| R1-1 | Switching Career Profile and back empties a typed draft in drills and Prep Bank, with no warning. | Confirm before switching, or keep drafts above the per-profile remount. | `components/drills/drill-deck.tsx` (`PrepBankPanel key={activeProfileKey}`; drill-side cause not traced), `prep-bank-panel.tsx` |
| R1-2 | After rating with an unsaved typed answer the block says "Saved.", but only the rating was stored. | Save the draft with the rating, or say "Rating saved. Draft not saved." | `components/drills/finish-block.tsx`, `drill-deck.tsx`, `prep-bank-panel.tsx` |
| R1-3 | "How **did** you handle it?" links "did" to Difference-in-differences (Mo's first drill); "unknown" links to the TypeScript type. | Match short all-caps aliases case-sensitively; skip common words. | `lib/glossary/match.ts`, `components/drills/glossary-text.tsx` |
| R1-4 | Term links are too sparse for A3. | Add aliases (singleton, scoped, DI lifetime) to glossary content, or add glossary results to Search. | glossary content, `components/search/global-search.tsx` |
| R1-5 | Explorer "Practice" drops the level (`/drills?view=prep-bank&competency=...`). | Link the question at the learner's level, as the hub now does. | `components/career-profiles/career-profile-explorer.tsx` |
| R1-6 | "Learning plan / Suggested priorities" and "Suggested learning order" ignore self-ratings, so two "what next" lists disagree (weak FinOps above, Data architecture below). | See signature moment. | `components/progress/learning-plan-panel.tsx`, `career-profile-explorer.tsx` |
| R1-7 | Coding Lab after a run: hints and a checklist, but no rating, no return, no next challenge. | One "Next challenge" button, then the shared finish block. | `components/coding/coding-lab.tsx` |

### Findings: P3

- Hub Coding Lab links: `aria-label="Practice: {title}"` does not contain the visible text. One line; restores Accessibility to 8.5. (`competency-hub.tsx`)
- Drill finish block sits above a second "Next step" card. It only picks drills, so weak Prep Bank questions are reached from the Dashboard. (`drill-deck.tsx`, `finish-block.tsx`)
- An open review item has no solid primary ("Reveal key points" looks like "Open drill"); header keeps "showing 5"; glossary card shows both "Practice question" and "Practice term". (`review-queue-card.tsx`)
- Prep Bank after reveal: two AI blocks and two "Add Gemini API key" links.
- "Reset progress" sits above the task at 390 and 820.
- Dashboard due previews all open `/review`, not the item.
- Rule line through "How did that answer compare?"; arrow keys still save each rating passed through; onboarding step focus and no preselected profile (see the backlog).

### Signature moment for round 2

**Readiness at my level.** One ranked list per competency at the target level (not practised, needs practice, solid), from key-free self-ratings, clearly labelled as self-rated, with one "Practice next" button. It replaces the competing suggested list when there are no reports, fixes R1-6 and is the main missing piece for Learning effectiveness 9. Mastery rules stay unchanged.

### Limitations

- Scores cover changed screens. Unchanged screens spot-checked at 1440 and 390 (Settings, Interview History, Job Descriptions, My Answers): no overflow, console errors or axe violations.
- Another process reset and used the test database during the run. I waited for it to stop and re-seeded; checks made before the reset (A1, A2, B1, C2, C3, D1, D2, finish blocks, draft guard, 820 blocks) were not repeated.
- No Gemini key; no certification content; Next dev server with test sign-in; performance not judged.
- Not checked: screen reader output, reduced motion, dark mode by eye (axe only), keyboard-only walks of Prep Bank, glossary, review, Study and Coding Lab (drill rating only), Leaderboard.

## Round 2 (after "Practice for {level}", changed screens)

**Overall: 7.8 / 10 (R0 7.2, R1 7.8). Learning effectiveness: 7.5 / 10 (R0 5.5, R1 7.5).** Persona tasks: 15 of 15 pass (R0 9, R1 14); all were re-run after a fresh reset. No P1 found.

The overall score did not move although the changed features work. This round also checked things earlier rounds did not (typed text on review and Coding Lab, Tab after a term preview), and those defects are older than this round. R1 should have found them.

### Scores

| Criterion | R0 | R1 | R2 | Evidence and what blocks the next level |
|---|---|---|---|---|
| Learning effectiveness | 5.5 | 7.5 | **7.5** | Ranked level list with one "Practice next"; Coding Lab offers the next challenge. Not 8: Coding Lab still has no rating or return date. |
| Career-specific UX | 7.0 | 7.5 | **8.0** | List and card "Practice" links open the question at the learner's level. Not 9: Search ignores the profile ("caching" offers an AI Engineer question first to a Full-Stack learner). |
| Readability | 7.5 | 7.5 | **7.5** | "did" and "unknown" no longer link; DI terms link. Not 8: Prep Bank intro is still about 105 characters a line or more; many prompt terms are not linked. |
| Visual hierarchy | 7.0 | 8.0 | **8.0** | Progress has one clear primary, in the first screen at all three widths. Not 9: at 390 "Reveal key points" is below the first screen and "Reset progress" sits above the task. |
| Consistency with design system | 7.5 | 8.0 | **8.0** | Not 9: more than two small departures remain (backlog 9, 11, 13, 16). |
| Alignment | 8.0 | 8.0 | **8.0** | Level rows align at all widths. Not 9: rule line, ragged explorer hero buttons at 390, "Add Gemini API key" spilling over its pill. |
| Responsiveness | 8.0 | 8.5 | **8.5** | No page overflow at 390 or 820; every control in the level list is 44px high. The pill spill (3px, nothing cut off) is treated as cosmetic. Not 9: first action below the fold at 390. |
| Accessibility | 8.0 | 7.5 | **7.5** | axe clean on 11 views in 1440 light, 1440 dark and 390 light (hub fixed). Keyboard rating works. Not 8: with a term preview open, Tab drops focus to `body`, so no focus is visible. |
| Usability | 6.5 | 7.5 | **7.5** | All tasks pass; drill and Prep Bank drafts survive a profile switch and still trigger the leave warning. Not 8: typed text is lost with no warning in Today's review and Coding Lab. |

### Persona tasks

| Task | R1 | R2 | Steps | What happened |
|---|---|---|---|---|
| A1 | PASS | PASS | 1 | Dashboard "Practice it". |
| A2 | PASS | PASS | 1 after rating | "Rating saved. ... Changes to your answer aren't saved yet: use Save draft." |
| A3 | FAIL | **PASS** | 2 | "singleton" and "scoped" link; popover, Escape; same page, draft intact. |
| B1 | PASS | PASS | 1 to open, 21 for 5 | Unchanged. |
| B2 | PASS | PASS | 2 | Tests ran; next challenge button appears and focuses the new title. |
| B3 | PASS | PASS | 2 | First result is still another profile's question. |
| C1 | PASS | PASS | 1 | Profile and Architect level shown. |
| C2 | PASS (narrow) | PASS | 2 | Level list "Practice next". The weak drill it opens is a Mid-level/Senior one. |
| C3 | PASS | PASS | 2 (was 1) | Practised ("Solid so far") rows sit behind "17 more competencies". Drill ratings count. |
| D1 | PASS | PASS | 1 | |
| D2 | PASS | PASS | in place | |
| D3 | PASS | PASS | 4 | Explorer, competency, hub, resource. |
| E1 | PASS | PASS | 11 taps | |
| E2 | PASS | PASS | 1 to drill, 1 to next | |
| E3 | PASS | PASS | 2 taps | "Practice next" is in the first screen and opens the drill. |

Level list at 390 and 820: no overflow; "Practice next" 119x44, "Practice" 86x44, "Study" 94x44. On Progress it starts in the first screen. On the explorer it starts about 1,500px down at 390 and 1,100px at 820, after the Learning Map.

Spot check, unchanged screens (Settings, Interview History, Job Descriptions, My Answers at 1440 and 390): no overflow, console errors or axe violations.

### Findings: P2

| # | Seen | Smallest fix | Files (under `web/src/`) |
|---|---|---|---|
| R2-1 | Today's review: a typed answer is lost on sidebar navigation with no warning (drill and Prep Bank items). The helper line discloses that it is not saved yet. | Use the existing unsaved-changes hook. | `components/review/review-recall-card.tsx`, `lib/use-unsaved-changes.ts` |
| R2-2 | Coding Lab: edited code is lost on leaving the page or reload, with no warning. It does survive switching challenge. | Same hook while the code differs from the starter; keeping it in the browser would also cover reload. | `components/coding/coding-lab.tsx` |
| R2-3 | Tab with a glossary preview open lands on `body` for one press. | Let Tab move to the next control when closing the preview. | `components/glossary/glossary-term.tsx` |
| R2-4 | "0 of 1 item practiced · 3 need practice" contradicts itself: the first count is for the level, the second for all levels. A competency rated "Got it" at Junior and Mid shows "Not practiced" at Architect. | Say "at this level" and "need practice at any level". | `components/progress/level-practice-list.tsx`, `lib/progress/level-practice.ts` |
| R2-5 | Search offers another profile's content first. | Rank the learner's profile first. | `components/search/global-search.tsx`, `src/InterviewCoach.Api/Endpoints/SearchEndpoints.cs` |
| R2-6 | Coding Lab has no self-rating or return date (backlog 20). | Product decision, then schema change. | `components/coding/coding-lab.tsx`, API |
| R2-7 | Term links are still sparse: 3 to 6 of each persona's drill prompts have one. | Glossary aliases and terms. | glossary content |

### Findings: P3

- Prep Bank intro line length: add a prose width. (`prep-bank-panel.tsx`)
- Explorer at 390: "Add Gemini API key" spills over its button. (`career-profile-explorer.tsx`)
- After Enter on a term, Tab stays on "Open in glossary" until Escape. (`glossary-term.tsx`)
- "Skip to next challenge" is below the fold after a run at 1440.
- Onboarding steps still drop focus to `body` (backlog 3).
- Backlog item 8 is fixed but still marked Open.

### Why not 9.0

**Learning effectiveness (7.5)**

- Fixable in one more low-risk round: nothing that raises the score. The one failed level-8 test is the missing Coding Lab rating.
- Needs a product decision, schema or content work: Coding Lab rating and return date (reaches 8). For 9: glossary and coding results must also change what is recommended next, and a miss must say what to do differently.
- Cannot be verified here: AI answer coach feedback, interview loop, lessons and quizzes (no Gemini key); certification readiness (no certification content).

**Overall (7.8)**

- Fixable in one more low-risk round: R2-1 and R2-2 (Usability to 8.5), R2-3 (Accessibility to 8.5), intro width and count copy (Readability, possibly 8), search ranking (Career, up to 9), the small consistency and alignment items (8.5 to 9), first action in the first screen at 390 (Hierarchy and Responsiveness to 9).
- Needs a product decision, schema or content work: Learning effectiveness as above; term coverage.
- Cannot be verified here: AI screens and certification content.
- Arithmetic: with Learning effectiveness at 7.5, even 9.0 on all eight other criteria gives 8.8. Overall 9.0 needs the Coding Lab decision.

### Limitations

- No Gemini key; no certification content; Next dev server with test sign-in; performance not judged.
- Not checked: screen reader output, reduced motion, dark mode by eye (axe only), Study keyboard walk, Leaderboard, what a profile with no coding challenges shows in Coding Lab, Coding Lab code across a profile switch.
- Seeding as in round 1. Task runs changed some ratings and added the persona `mo`.
- The rule line, second "Next step" card and "question"/"term" wording (Consistency, Alignment) were carried over from round 1 and the backlog, not looked at again.

## Round 3 (after "close the practice loop", full audit)

**Overall: 7.9 / 10 (R0 7.2, R1 7.8, R2 7.8). Learning effectiveness: 7.5 / 10 (R0 5.5, R1 7.5, R2 7.5).** Persona tasks: 15 of 15 pass (R2 15). One P1, introduced with the Coding Lab rating. Full audit at 1440, 820 and 390 after a fresh reset and seed. The user lifted the three-round cap.

### Scores

| Criterion | R0 | R1 | R2 | R3 | Evidence and what blocks the next level |
|---|---|---|---|---|---|
| Learning effectiveness | 5.5 | 7.5 | 7.5 | **7.5** | Passed runs can be rated, get a return date and enter Today's review; coding and glossary ratings change the weakest signal; misses get a "Next time" note. Not 8: a coding item opened from review shows the old solution, so there is no attempt before reveal (R3-1). |
| Career-specific UX | 7.0 | 7.5 | 8.0 | **8.0** | Search ranks the selected profile first inside each group. A profile with no coding says so and offers Drills. Not 9: a query with no match for the profile shows other profiles with no notice (R3-4); an Architect is sent to a Mid-level/Senior drill with no notice (R3-5). |
| Readability | 7.5 | 7.5 | 7.5 | **7.5** | Not 8: Prep Bank intro is one line of about 150 characters at 1440, glossary rows about 96 to 100, several coding statements are one dense paragraph. |
| Visual hierarchy | 7.0 | 8.0 | 8.0 | **8.0** | The prompt is in the first screen and is the largest thing there. Not 9: first action below the fold (R3-7). |
| Consistency with design system | 7.5 | 8.0 | 8.0 | **8.0** | Not 9: more than two small departures (second "Next step" card, note order in glossary, "question"/"term" wording; backlog 9, 11, 13, 16). |
| Alignment | 8.0 | 8.0 | 8.0 | **8.0** | Not 9: explorer pill overflow at 390 measured again (154px in 151px); rule line and ragged hero buttons carried, not looked at again. |
| Responsiveness | 8.0 | 8.5 | 8.5 | **8.5** | No horizontal overflow on 24 routes at three widths. The "Next time" note and the next button are visible at 390 on every surface. Not 9: first action below the fold (R3-7). |
| Accessibility | 8.0 | 7.5 | 7.5 | **8.0** | Term Tab fixed. axe: no violations on any swept view, light and dark spot checks. Loops complete by keyboard with visible rings. Not 9: focus is on `body` during and after Run tests, and on onboarding steps. Announcements not verified. |
| Usability | 6.5 | 7.5 | 7.5 | **8.0** | All tasks pass; review, Prep, drill and Coding Lab warn before typed work is lost. Not 9: no way back to review from a coding item; "Next step: Replay drill" competes with "Next drill". R2 projected 8.5 and 9 is not met on these two. |

### Persona tasks

| Task | R2 | R3 | Steps | What happened |
|---|---|---|---|---|
| A1 | PASS | PASS | 1 | Dashboard "Practice it", Junior drills. |
| A2 | PASS | PASS | 1 after rating | Focus lands on "Next weak question". |
| A3 | PASS | PASS | 2 | Popover, Escape; same page, draft intact, focus back on the term. |
| B1 | PASS | PASS | 1 to open, 21 taps for 5 | End says what comes next. Passes on the seeded state only: a queued coding item offers "Open challenge" or "Skip", so it cannot be rated in place. |
| B2 | PASS | PASS | 2 | Tests ran; next challenge focuses the new title. |
| B3 | PASS | PASS | 2 | First result is still another profile's question (R3-4). |
| C1 | PASS | PASS | 1 | Profile and Architect level shown. |
| C2 | PASS | PASS | 2 | "Practice next" opens a Mid-level/Senior drill (R3-5). |
| C3 | PASS | PASS | 1 to 2 | Level counts now refer to one level. |
| D1 | PASS | PASS | 1 | |
| D2 | PASS | PASS | in place | "Saved. It's in Today's review now." |
| D3 | PASS | PASS | 4 | Explorer, competency, hub, resource. |
| E1 | PASS | PASS | 11 taps | |
| E2 | PASS | PASS | 1 to drill, 1 to next | |
| E3 | PASS | PASS | 2 taps | |

### Coding Lab rating, end to end

No choice before a run, after a failed run or on an older attempt. After a passing run "Needs practice" gives "Saved. It's in Today's review now.", the note, and focus on "Next challenge"; "Got it" gives a return date. A failed save shows "Couldn't save your rating. Try again." The review card, "Skip for today" and the session count work. The return date is not shown after a reload.

### Change from round 2

R2-1, R2-2, R2-3 and R2-4 are fixed. R2-6 is built, with the defect in R3-1. R2-5 is partly fixed (R3-4).

### Findings: P1

| # | Seen | Why it hurts | Smallest fix | Files (under `web/src/`) |
|---|---|---|---|---|
| R3-1 | `/review` → "Open challenge" → `/coding?challenge=…`: the editor is pre-filled with the previous passing solution, the old "All tests passed" and rating are shown, and "Got it" was accepted with no edit and no run ("Saved. Back in Today's review on Dec 28, 2026."). Seen for two personas. | The spaced coding review has no recall, the schedule moves without practice, and it contradicts "write it again from a blank editor". | Mark the review link; on that entry start from the starter code and hide the old result and rating until a new run. "Load attempt" stays for looking back. | `components/review/review-queue-board.tsx`, `components/coding/coding-lab.tsx` (draft defaults to the latest attempt's code) |

### Findings: P2

| # | Seen | Smallest fix | Files (under `web/src/` unless shown) |
|---|---|---|---|
| R3-2 | A challenge opened from review offers "Next challenge" but no way back to review. | "Back to today's review" after rating. | `components/coding/coding-lab.tsx` |
| R3-3 | Dashboard "Practice it" for a glossary weakness opens the filtered list with definitions showing; practice needs "Practice terms". | Open Practice mode directly. | `components/progress/weak-spot.tsx`, `components/glossary/glossary-browser.tsx` |
| R3-4 | Search. Sam types "caching": all three groups (Prep Bank questions, Interview Drills, Competencies) show only other profiles, first an AI Engineer question, with no notice. There are no Full-Stack matches for that word, although "cache" finds Full-Stack's competency and three questions. For "API" the Drills and Coding Lab groups show other profiles for the same reason. Ranking works wherever the profile has a match. | Match word stems, or say "Nothing for your profile; showing others". | `components/search/global-search.tsx`, `src/InterviewCoach.Api/Endpoints/SearchEndpoints.cs` |
| R3-5 | Architect, "Practice next": the drill is marked Mid-level, Senior and nothing says there is no Architect one. | One line saying so. | `components/progress/level-practice-list.tsx`, `components/drills/drill-deck.tsx` |
| R3-6 | After a passing run the rating choice is below the fold (top at 1056 of 900 at 1440, 883 of 844 at 390) and focus is on `body`. | Focus the result block when the run finishes. | `components/coding/coding-lab.tsx` |
| R3-7 | First action below the fold: at 390 drill textarea 891, Prep textarea 974 (screen 844); at 1440 Prep textarea 915 (screen 900). "Reset progress" sits above the drill task. | Tighten intro and filter rows; move "Reset progress" below. | `components/drills/drill-deck.tsx`, `components/drills/prep-bank-panel.tsx` |
| R3-8 | After a missed drill: the "Next time" note, then a "Next step" card repeating "re-read the key points" with "Replay drill". | Drop the card when the note shows. | `components/drills/drill-deck.tsx` |
| R3-9 | Term links are sparse (R2-7, carried, not recounted). | Glossary content. | glossary content |

### Findings: P3

- Competency hub: "Developing, Mastery 100/100" from one easy passed run sits beside "1 needs practice". (Mastery was left unchanged by the spec.)
- A failed coding run appears as "Self-rated: 1 coding challenge Needs practice"; the learner did not rate it.
- Glossary practice puts the "Next time" note below "Next term"; other surfaces put it above the next button.
- Prep Bank intro line length (R2, open).
- Explorer at 390: "Add Gemini API key" spills over its button; the level list starts about 1,500px down (1,100 at 820, 985 at 1440).
- Onboarding steps drop focus to `body`.

### Why not 9.0

9.0 needs 81 points across the nine; this round has 71.5. So every criterion has to reach 9, or some have to pass it.

**Fixable here, low risk**

- Learning effectiveness: R3-1 (to 8), then R3-3 and a re-check of every level-9 test.
- Career: R3-4 and R3-5.
- Hierarchy and Responsiveness: R3-7.
- Accessibility: R3-6 and onboarding focus, then verify announcements.
- Usability: R3-2 and R3-8.
- Readability: intro and row widths, remove the repeated guidance.
- Consistency and Alignment: R3-8, note order, explorer pill, hero buttons, rule line.

**Needs a product decision or content**

- Term links on prompts; Architect-level drills; structure in coding statements.
- Whether mastery should read 100/100 from one easy challenge.
- One word for "question" and "term"; whether coding items should be rated inside Today's review.
- Certification content (recorded limitation, no deduction).

**Cannot be verified here**

- AI answer coach, interview and practice screens, generated lessons and quizzes (no Gemini key).
- Screen reader output, real touch devices, whether real learners understand the copy, spacing over real days (timestamps were back-dated).

### Limitations

- No Gemini key; Next dev server with test sign-in; performance not judged.
- Not checked: reduced motion, dark mode by eye (axe only), Study keyboard walk, "Open in glossary" Escape behaviour, the two key links in Prep Bank after reveal.
- Seeding as in round 1. Task runs changed some ratings, added coding attempts and the persona `mo`.

## Round 4 (re-score after `c886a510`, changed screens)

**Overall: 8.3 / 10 (R0 7.2, R1 7.8, R2 7.8, R3 7.9). Learning effectiveness: 9.0 / 10 (R0 5.5, R1 7.5, R2 7.5, R3 7.5).** Persona tasks: 15 of 15 pass. No P1. One new fault from this commit lowers Visual hierarchy (R4-1). 1440 on changed screens, 390 and 820 where a finding was about them, after a fresh reset and seed. Settings was the unchanged spot-check: axe clean, no overflow, no visible regression.

### Scores

| Criterion | R0 | R1 | R2 | R3 | R4 | Evidence and what blocks the next level |
|---|---|---|---|---|---|---|
| Learning effectiveness | 5.5 | 7.5 | 7.5 | 7.5 | **9.0** | Coding review starts from starter code with result, rating, history and reference hidden. Weakest area shows its evidence and opens practice (drill, Prep, glossary Practice mode, coding). Misses say what to add. Holds on the seeded state; see R4-2 for a learner with a queued coding item. |
| Career-specific UX | 7.0 | 7.5 | 8.0 | 8.0 | **8.5** | Search and missing drill levels now say so. Not 9: the gap notice does not offer the Architect Prep Bank question that exists (R4-3). |
| Readability | 7.5 | 7.5 | 7.5 | 7.5 | **7.5** | Prep intro fixed. Not 8: glossary rows run 100 to 109 characters a line at 1440 (91 of 114 text blocks over 85); explorer intro 107; Settings 105 to 109. |
| Visual hierarchy | 7.0 | 8.0 | 8.0 | 8.0 | **7.5** | Not 8: a coding item rated from review shows two solid primaries in one viewport, "Run tests" and "Back to today's review" (R4-1). |
| Consistency with design system | 7.5 | 8.0 | 8.0 | 8.0 | **8.0** | Next step card and note order fixed. Not 9: more than two departures (R4-1; two key links after Prep reveal, backlog 13; glossary card says "Practice question", backlog 9). |
| Alignment | 8.0 | 8.0 | 8.0 | 8.0 | **9.0** | Explorer pill fixed; hero buttons form an even grid. Two minor left: rule line through the drill rating heading; "Show all levels" is inset about 14px when it wraps at 820. Unchanged screens carried from the R3 sweep. |
| Responsiveness | 8.0 | 8.5 | 8.5 | 8.5 | **8.5** | No overflow; next action visible after rating at 390. Not 9: at 390 the answer box starts below the fold on 14 of 19 .NET drills (up to 1241px of 844) (R4-4). |
| Accessibility | 8.0 | 7.5 | 7.5 | 8.0 | **8.5** | axe: no violations on changed views at 1440 and 390 light and dark, and 820 light; one H1, no heading skips. Run, rate, reveal and next move focus well. Not 9: focus drops to `body` on four buttons and search results are not announced (R4-5). |
| Usability | 6.5 | 7.5 | 7.5 | 8.0 | **8.5** | Back to review works; drafts still warn. Not 9: a glossary card in review offers "Practice question" and "Practice term", two near-identical routes (backlog 9); see also R4-2. |

### Level 9 and 10 tests

| Criterion | Level 9 | Level 10 (not met) |
|---|---|---|
| Learning effectiveness | All four hold | No visible level-progressive order; no readiness statement listing gaps; dead ends remain (R4-2, R4-3). Interleaving is visible, first loop needs no detour. |
| Career | Fails "offers the right alternative" | Same practice formats for every profile; no readiness judged against role and level. |
| Readability | Not reached (fails 8 on line length); also two key links after Prep reveal | Not met. |
| Hierarchy | Fails 8; also "Reveal" is below the fold on drill and Prep at 390, and on Prep at 1440 | Not met. |
| Consistency | More than two departures | Departures exist. |
| Alignment | Holds | Two found. |
| Responsiveness | Fails "prompt and first action in first screen" | Not met. |
| Accessibility | Fails focus and announcements | Skip link exists; after it, 18 tabs to "Reveal key points" and 32 to Prep reveal (bar about 10). Reduced motion not checked. |
| Usability | Fails on the duplicate glossary buttons | Hesitation points remain. |

### Persona tasks

| Task | R3 | R4 | Steps | What happened |
|---|---|---|---|---|
| A1 | PASS | PASS | 1 | "Practice it" opens the weak drill. |
| A2 | PASS | PASS | 1 after rating | At 1440 and 390; focus on "Next weak question". |
| A3 | PASS | PASS | 2 | Draft intact, focus back on the term. |
| B1 | PASS | PASS | 1 to open, 21 taps for 5 | Seeded state only: a queued coding item still cannot be rated in place. |
| B2 | PASS | PASS | 2 | |
| B3 | PASS | PASS | 2 | First result is another profile's, now with the notice. |
| C1 | PASS | PASS | 1 | "Open Interview Drills": "Architect", levels Senior, Architect. |
| C2 | PASS | PASS | 2 | Carried; explorer unchanged apart from a button. |
| C3 | PASS | PASS | 1 to 2 | |
| D1 | PASS | PASS | 1 | |
| D2 | PASS | PASS | in place | |
| D3 | PASS | PASS | 4 | |
| E1 | PASS | PASS | 11 taps | Onboarding steps now keep focus. |
| E2 | PASS | PASS | 1 to drill, 1 to next | |
| E3 | PASS | PASS | 2 taps | |

### Round 3 findings

Fixed: R3-1, R3-2, R3-3, R3-6, R3-8, onboarding focus, glossary note order, explorer pill, Prep intro width, "Self-rated" wording for code runs. R3-4: notice added; "caching" still misses Full-Stack's "cache" content. R3-5: notice added; see R4-3. R3-7: intro and Reset moved, short drills now show the answer box; see R4-4. R3-9: unchanged.

### Findings: P2

| # | Seen | Why it hurts | Smallest fix | Files (under `web/src/` unless shown) |
|---|---|---|---|---|
| R4-1 | Coding opened from review, passed and rated: "Run tests" and "Back to today's review" are both solid, at all three widths. New in this commit. | Two competing primaries. | Make "Run tests" outline once the shown run has passed. | `components/coding/coding-lab.tsx` |
| R4-2 | Rate a coding item "Needs practice" from review and go back: it is still due, and "1 of 5 handled" reads "0 of 5 handled". Drill and Prep items rated the same way in review move to tomorrow. | The session looks unrecorded and repeats the item at once. | Date it for tomorrow. Due-now is written on purpose, so check D-152 first. | `src/InterviewCoach.Application/Progress/ReviewQueueRules.cs` (`ScheduleCodingRating`) |
| R4-3 | Architect, FinOps: "no Architect drill" with no link to the Architect Prep Bank question. After rating that drill "Strong", "Practice next" opens a Junior question (a weak one) with no note; the row stays "0 of 1 Architect-level item practiced". | The learner cannot move the target-level count from the recommended action. | Add an "Architect question" link beside the notice and on a row whose next item is another level. | `components/progress/level-practice-list.tsx`, `lib/progress/level-practice.ts`, `components/drills/drill-deck.tsx` |
| R4-4 | At 390 long drill prompts push the answer box and "Reveal key points" below the fold. | The first action is not visible on arrival. | A "Skip to answer" link above the prompt, as Coding Lab has "Skip to editor". Prompts this long cannot fit with the box. | `components/drills/drill-deck.tsx` |
| R4-5 | Focus goes to `body` after Prep "Save draft", "Bookmark", "Clear rating" and glossary "Save term". Search announces "Searching…" but not the results or the no-match notice. | Keyboard users lose their place; screen reader users do not learn what came back. | `aria-disabled` while saving; focus a rating button after clearing; put the result count and notice in the status region. | `components/drills/prep-bank-panel.tsx`, `components/glossary/glossary-browser.tsx`, `components/search/global-search.tsx` |

### Findings: P3

- Coding recall: the picker still reads "All tests passed"; at 390 the "write it again" note is below the first screen.
- Glossary review card: "Practice question" on a term (backlog 9; blocks Usability 9).
- Two "Add Gemini API key" links after Prep reveal (backlog 13).
- "Show all levels" inset when wrapped at 820; rule line through the rating heading (backlog 16).
- Carried: hub "Mastery 100/100" beside "needs practice"; explorer level list starts far down; sparse term links.

### Why not 9.0

9.0 needs 81 points; this round has 75.

- **Fixable here:** R4-1 (Hierarchy to 8, one variant); glossary card button name (Usability 9); R4-5 (Accessibility 9); R4-3 link (Career 9); row widths in glossary, explorer and Settings (Readability 8).
- **Then, for Hierarchy and Responsiveness 9:** R4-4, including "Reveal" in the first screen, which long prompts may not allow without a sticky action. Needs a design decision.
- **Needs a decision or content:** R4-2 scheduling; term links; structure in coding statements; Architect-level drills.
- **Cannot be verified here:** AI answer coach, interviews, generated lessons and quizzes (no Gemini key); screen reader output; real touch devices; spacing over real days.

### Limitations

- Changed screens only, plus Settings; other scores and screens are carried from the R3 full audit.
- Next dev server with test sign-in; performance, reduced motion, Study keyboard walk and dark mode by eye (beyond a few phone views) not judged.
- Line lengths measured at 1440 only. The drill fold count covers .NET drills only.
- Timestamps back-dated. Task runs changed ratings, bookmarks, coding attempts and added test personas in the local database.

## Round 5 (re-score after `5b3afdde`, changed screens)

**Overall: 8.5 / 10 (R0 7.2, R1 7.8, R2 7.8, R3 7.9, R4 8.3). Learning effectiveness: 9.0 / 10 (R0 5.5, R1 7.5, R2 7.5, R3 7.5, R4 9.0).** Persona tasks: 15 of 15 pass. No P1. All five R4 findings are addressed. Accessibility drops because of a fault this auditor missed in R0 to R4 (R5-1), present before this commit. Fresh database, seeded as before. 390, 820 and 1440 on changed screens; Study, Resume, Interview History, review, glossary and new interview spot-checked (axe clean, no overflow).

### Scores

| Criterion | R0 | R1 | R2 | R3 | R4 | R5 | Evidence and what blocks the next level |
|---|---|---|---|---|---|---|---|
| Learning effectiveness | 5.5 | 7.5 | 7.5 | 7.5 | 9.0 | **9.0** | "Needs practice" on coding now returns tomorrow and leaves the due queue. Not 10: no visible level-progressive order, no readiness statement listing gaps. |
| Career-specific UX | 7.0 | 7.5 | 8.0 | 8.0 | 8.5 | **9.0** | A missing level now offers the Prep Bank question at that level (drill, Progress, explorer), and rating it moves the count to 1 of 1. Not 10: same practice formats for every profile; no readiness judged against role and level. |
| Readability | 7.5 | 7.5 | 7.5 | 7.5 | 7.5 | **7.5** | Glossary (0 of 114 blocks over 85, was 91), Settings and explorer intro fixed. Not 8: at 1440 a long drill prompt runs about 96 characters a line over 9 lines, revealed Prep model answers 93 to 102, revealed drill outlines 100 to 106 (R5-4). Revealed content was not measured in R4. |
| Visual hierarchy | 7.0 | 8.0 | 8.0 | 8.0 | 7.5 | **8.0** | One solid primary per viewport again. Not 9: on arrival the Reveal row covers the answer box at 1440 (R5-3); at 390 title, tabs, pickers, notes and links push the prompt to about 710 of 844 px on a long drill (R5-2). |
| Consistency with design system | 7.5 | 8.0 | 8.0 | 8.0 | 8.0 | **9.0** | Three of the four listed departures are fixed. Two minor remain: rule line through the rating heading; the drill layout (sticky row, Skip link, level link) is not in `DESIGN_SYSTEM.md`, and its 1440x900 line about the whole answer field showing is not true on long drills. No new full sweep. |
| Alignment | 8.0 | 8.0 | 8.0 | 8.0 | 9.0 | **9.0** | Not 10: rule line through the rating heading; "Show all levels" inset (carried, not re-checked). |
| Responsiveness | 8.0 | 8.5 | 8.5 | 8.5 | 8.5 | **8.5** | No overflow; Reveal and "Skip to answer" are in the first screen. Not 9: at 390 fewer than 3 prompt lines show on 18 of 41 drills (8 of 19 .NET, 10 of 22 Architect) (R5-2). |
| Accessibility | 8.0 | 7.5 | 7.5 | 8.0 | 8.5 | **7.5** | R4-5 fixed: focus stays on Save, Bookmark, Clear rating and Save term; search announces its outcome. axe: no violations on 60 views; one H1, no heading skips. Not 8: at 390, Shift+Tab leaves focused controls wholly under the sticky header, so no focus is visible (R5-1). |
| Usability | 6.5 | 7.5 | 7.5 | 8.0 | 8.5 | **9.0** | All tasks pass; glossary card now offers "Practice term" (in place) and "Open in glossary". Not 10: hesitation points remain. |

Sum 76.5. With R5-1 fixed (one CSS rule) Accessibility would be 9.0 and the overall 8.7.

### Level 9 and 10 tests

| Criterion | Level 9 | Level 10 (not met) |
|---|---|---|
| Learning effectiveness | All four hold | As above. |
| Career | All hold | Same formats per profile; no role and level readiness. |
| Readability | Not reached (fails 8 on line length) | Not met. |
| Hierarchy | Fails "task and action in the first viewport, chrome never outranks the task" | Not met. |
| Consistency | Holds, with no margin | Two departures. |
| Alignment | Holds | Two found. |
| Responsiveness | Fails "prompt in the first screen" | Not met. |
| Accessibility | Fails 8 (visible focus); axe, focus moves, announcements and headings hold | Also: 18 tabs to "Reveal key points" after the skip link and 32 to Prep reveal (R4 count, not repeated). |
| Usability | All hold | Hesitation points remain. |

Rule used for the 390 test, stated because a long prompt cannot fit with the answer box: Reveal or "Skip to answer" counts as the first action, provided the prompt is readably on screen.

### Persona tasks

| Task | R4 | R5 | Steps | What happened |
|---|---|---|---|---|
| A1 | PASS | PASS | 1 | "Practice it" opens the weak drill. |
| A2 | PASS | PASS | 1 after rating | Focus on "Next weak question". |
| A3 | PASS | PASS | 2 | Draft intact, focus back on the term. |
| B1 | PASS | PASS | 1 to open, 21 taps for 5 | A queued coding item still cannot be rated in place. |
| B2 | PASS | PASS | 2 | |
| B3 | PASS | PASS | 2 | |
| C1 | PASS | PASS | 1 | Architect profile and levels shown. |
| C2 | PASS | PASS | 2 to 3 | "Architect question" link. |
| C3 | PASS | PASS | 1 | Drill ratings counted. |
| D1 | PASS | PASS | 1 | |
| D2 | PASS | PASS | in place | Return shown. |
| D3 | PASS | PASS | 4 | |
| E1 | PASS | PASS | 11 taps | First drill at 390: prompt at 610, sticky Reveal at 792, answer box at 825. |
| E2 | PASS | PASS | 1 to drill, 1 to next | |
| E3 | PASS | PASS | 2 taps | |

### Round 4 findings

R4-1 fixed. R4-2 fixed (residual below). R4-3 fixed; the draft survives the jump and Back. R4-4: Reveal is on screen and "Skip to answer" works at all three widths, with the costs in R5-2 and R5-3. R4-5 fixed. One key link after Prep reveal. Backlog 9, 11 and 13 are fixed but still marked Open.

### The sticky Reveal row

Keep it. It puts Reveal on screen everywhere, turns static when something in the card has keyboard focus (so it never hides a focused control), and the glossary popover renders above it. 820: no drill overlap (7 px on one Prep question). 1440: covers part of the empty answer box on arrival on 8 of 19 .NET and 8 of 22 Architect drills, up to 60 px (the load balancer drill shows a 4 px sliver), and on the default .NET Prep question. 390: it has no top edge, so prompt text is cut mid-line by a white band; together with two new 44 px link rows the long-drill prompt fell from about 9 visible lines to 3, and the answer box is below the fold on 41 of 41 drills (R4: 14 of 19 .NET).

### Findings: P2

| # | Seen | Why it hurts | Smallest fix | Files (under `web/src/`) |
|---|---|---|---|---|
| R5-1 | At 390, Shift+Tab puts "Save term", "Related learning", "Skip to answer" and explorer controls wholly under the 64 px header. App-wide, older than this commit except the Skip link. | A keyboard user cannot see where they are (WCAG 2.4.11). | `html { scroll-padding-top: 5rem }`. Injected in the browser: no hidden control left on drills, glossary and explorer. Then check the textarea's `scroll-mt-32`, which adds to it. | `app/globals.css` |
| R5-2 | At 390 the level link and "Skip to answer" each take their own row above the prompt. | The prompt, the thing to read, barely shows. | Put the level link inside the level note and "Skip to answer" on the "Interview prompt" label line (about 110 px back). | `components/drills/drill-deck.tsx`, `prep-bank-panel.tsx`, `answer-first.tsx` |
| R5-3 | At 1440 the stuck row covers the empty answer box. | The box looks clipped, under a solid button that reveals the answer. | R5-2's level-link move recovers about 55 px; add `border-t` so the row reads as a bar. | same |
| R5-4 | Prompts and revealed answers at 93 to 106 characters a line at 1440. | The learning content is the widest text in the app. | Cap the measure on Markdown paragraphs and the drill prompt; the leaderboard empty sentence (126) too. | the Markdown view, `components/drills/drill-deck.tsx`, `prep-bank-panel.tsx` |

### Findings: P3

- Review "n of 5 handled" reads 0 of 5 after leaving for a coding challenge and returning.
- `DESIGN_SYSTEM.md` does not describe the sticky row, Skip link or level link; its 1440x900 "answer field shows without scrolling" line is now wrong on long drills.
- Rule line through the rating heading; "Show all levels" inset at 820.
- Carried: hub "Mastery 100/100" beside "needs practice"; explorer level list starts far down; sparse term links.

### Is 9.0 reachable without product decisions or new content?

Yes on paper, with little margin. 9.0 needs 81 points; this round has 76.5.

- R5-1: Accessibility 9.0 (+1.5).
- R5-2 and R5-3, plus less chrome above the prompt on phones: Hierarchy 9.0 (+1) and Responsiveness 9.0 (+0.5). The chrome change is layout work that may want a design call.
- R5-4: Readability 8.0 (+0.5).
- One of: Alignment 10 (rule line and inset fixed, a full sweep finds nothing) or Consistency 10 (also document the drill layout), +1. Readability 9.0 (+1 more) is the other route, and needs coding statements and long prompts broken into chunks, which is content editing.

Level 10 elsewhere needs product decisions (practice formats per role, readiness judgement, level-progressive sequencing).

### Limitations

- Changed screens plus the spot-checks; other scores carry from the R3 full audit and R4.
- No Gemini key, screen reader, real touch device or reduced-motion check. R5-1 was checked with headless Chromium, on a sample of pages.
- Timestamps back-dated; task runs changed local test data and added a persona.

## Final audit (`17f6d53b`, all screens)

**Overall: 8.6 / 10 (initial 7.2; R1 7.8, R2 7.8, R3 7.9, R4 8.3, R5 8.5). Learning effectiveness: 9.0 / 10 (initial 5.5).** Persona tasks: 15 of 15 pass. No P1. Five P2 (one found only now, although it is older than this work). Nine-criterion sum: 77.0.

Method: fresh database, seeded through the public API, timestamps moved back. Every route that works without a Gemini key at 1440, 820 and 390 (junior .NET account), Architect account on the learning screens, dark-mode sweep at 1440 and 390, axe on route arrival and on revealed, rated and opened states, Tab and Shift+Tab focus tests, all 41 .NET and Architect drills measured on arrival.

### Scores

| Criterion | R0 | R1 | R2 | R3 | R4 | R5 | Final | Evidence and what blocks the next level |
|---|---|---|---|---|---|---|---|---|
| Learning effectiveness | 5.5 | 7.5 | 7.5 | 7.5 | 9.0 | 9.0 | **9.0** | Weakest area named with evidence and startable; loops show return dates; a miss says what to do next time. Not 10: no visible level-progressive order, no readiness statement listing gaps. |
| Career-specific UX | 7.0 | 7.5 | 8.0 | 8.0 | 8.5 | 9.0 | **9.0** | Profile and level set the defaults and are shown; a missing level is said and an alternative offered. Not 10: same practice formats for every profile; no readiness against role and level. |
| Readability | 7.5 | 7.5 | 7.5 | 7.5 | 7.5 | 7.5 | **7.5** | Drill prompts, Prep answers and drill outlines are now within the measure. Not 8: the coding statement is one paragraph of about 99 characters a line at 820 (FA-4); the drill prompt inside Today's review runs about 160 at 1440 (FA-3). |
| Visual hierarchy | 7.0 | 8.0 | 8.0 | 8.0 | 7.5 | 8.0 | **8.0** | One solid action per viewport on learning screens. Not 9: "Run tests" is far below the first screen at 820 and 390; on phones titles, tabs and pickers take about 550 to 620 px before a drill prompt; the sticky row covers part of the answer box on 8 of 41 drills at 1440. |
| Consistency with design system | 7.5 | 8.0 | 8.0 | 8.0 | 8.0 | 9.0 | **9.0** | Answer-first layout is now documented. One departure seen (rule line through the rating heading); filled filter chips on Leaderboard are a judgement call, not a written rule. Not 10. |
| Alignment | 8.0 | 8.0 | 8.0 | 8.0 | 9.0 | 9.0 | **9.0** | Two minor: the rule line, and drill meta separators that start or end a wrapped line at 390. |
| Responsiveness | 8.0 | 8.5 | 8.5 | 8.5 | 8.5 | 8.5 | **9.0** | No horizontal overflow on any screen. At 390 all 41 drills show at least 4 prompt lines with Reveal and "Skip to answer" in view; review, glossary and Prep loops start and continue inside the screen. Not 10: phone layouts are reflowed rather than designed (coding filters fill the first screen). |
| Accessibility | 8.0 | 7.5 | 7.5 | 8.0 | 8.5 | 7.5 | **7.5** | R5-1 fixed. Not 8: axe reports a serious `scrollable-region-focusable` on code blocks in revealed drill outlines, Prep answers and study notes (FA-1). |
| Usability | 6.5 | 7.5 | 7.5 | 8.0 | 8.5 | 9.0 | **9.0** | All tasks pass, location always shown, Prep drafts survive a profile switch. Weakest point: the review queue is stale after Back (FA-2). Not 10. |

Accessibility was also below 8 in earlier rounds because of FA-1: the code predates this work, and my R0 to R5 sweeps did not reach a revealed answer with a wide code block. R3 (8.0) and R4 (8.5) were too high for this criterion.

With FA-1 fixed (one attribute) Accessibility would be 9.0 and the overall 8.7. With FA-3 and FA-4 also fixed, Readability could reach 8.0 and the overall 8.8. A 9.0 overall needs 81 points.

### Level 9 and 10 tests

| Criterion | Level 9 | Level 10 (not met) |
|---|---|---|
| Learning effectiveness | All four hold | No visible progression order; no readiness statement. |
| Career | All hold | Same formats per profile; no role and level readiness. |
| Readability | Not reached (fails 8) | Not met. |
| Hierarchy | Fails "primary task and action in the first viewport" (Coding Lab at 820 and 390) | Not met. |
| Consistency | Holds | One departure. |
| Alignment | Holds | Two found. |
| Responsiveness | All hold ("Skip to answer" or "Skip to editor" counts as the first action) | Not designed per width. |
| Accessibility | Fails 8 (axe serious); focus after reveal, rate and next, announcements and headings hold | 30 tabs from the skip link to "Reveal key points"; reduced motion not checked. |
| Usability | All hold | Hesitation points remain. |

### Persona tasks

| Task | R0 | Final | Steps | What happened |
|---|---|---|---|---|
| A1 | FAIL | PASS | 1 | Dashboard names the weak competency; "Practice it" opens its drill. |
| A2 | FAIL | PASS | 1 after rating | Return date shown, focus on "Next weak question". |
| A3 | FAIL | PASS | 2 | Popover, Escape; same page, draft intact, focus back on the term. |
| B1 | PASS | PASS | 1 to open | Items rated in place, end offers the next items. Seeded state only: a coding item queued by B2 offers "Open challenge" or "Skip". |
| B2 | PASS | PASS | 2 | Tests ran. |
| B3 | PASS | PASS | 2 | First result is another profile's question, with a notice. |
| C1 | PASS | PASS | 1 | Profile and Architect level shown. |
| C2 | FAIL | PASS | 3 | Explorer, competency, "Architect question" or "Practice next". |
| C3 | FAIL | PASS | 1 | Progress lists practised and not practised at Architect level. |
| D1 | PASS | PASS | 1 | |
| D2 | FAIL | PASS | in place | "Saved. It's in Today's review now." |
| D3 | PASS | PASS | 4 | Explorer, competency, hub, resource. |
| E1 | PASS | PASS | 11 taps | |
| E2 | PASS | PASS | 1 to drill, 1 to next | |
| E3 | PASS | PASS | 2 taps | |

### Round 5 findings, checked in the browser

| Finding | Result |
|---|---|
| R5-1 focus under the header | **Fixed.** Shift+Tab on 7 routes and Tab on 3, each at 390, 820 and 1440: no control wholly hidden. Settings and Prep Bank deep links land below the header. |
| R5-2 prompt barely shows at 390 | **Fixed.** At least 4 prompt lines on all 41 drills (was under 3 on 18); only 4 drills show under 5. |
| R5-3 sticky row over the answer box | **Partly.** 1440: 8 of 41 drills (was 16), worst leaves 28 px of the box; the default .NET Prep question has 61 px covered. 11 of 22 Architect Prep questions run under the row on arrival (at least 5 lines show). 820: none. The row now has a top edge. |
| R5-4 long lines | **Partly.** Drill prompts, Prep questions, revealed Prep answers and drill outlines are fixed. Left: FA-3, coding statement (FA-4), source link titles (about 100). |

"Skip to answer" scrolls to and focuses the answer field at all three widths, and Reveal then focuses "Key points".

**60ch cap on Markdown: no regression found.** A saved note with a nested list, a long code line inside a list item, a four-column table and a quote renders without page overflow at 390, 820 and 1440; code and table scroll in their own boxes. Text is now narrower than diagrams and code in the same card, which is cosmetic.

### Findings: P2

| # | Seen | Why it hurts | Smallest fix | Files (under `web/src/`) |
|---|---|---|---|---|
| FA-1 | Revealed drill outlines with a scrolling code block (10 of 19 .NET drills at 1440, 17 of 19 at 390, 1 to 3 of 22 Architect), Prep answers at 390, study notes. axe: serious `scrollable-region-focusable`. | Chromium lets Tab reach the block; browsers without that behaviour leave a keyboard user unable to scroll the code. | `tabIndex={0}` and a visible focus ring on the `pre`. | `components/markdown/markdown-view.tsx` (`CodeBlock`) |
| FA-2 | Today's review: rate an item, open "Open question" or "Open drill", press Back. The page shows the old count and offers the rated item as not done; reload corrects it. | The learner can rate the same item twice and cannot trust the queue. | Refetch the queue when the page is restored (not tried). | `components/review/review-queue-board.tsx` |
| FA-3 | The drill prompt in a review card runs about 160 characters a line at 1440. | The task to recall from is the widest text in the app. | `max-w-[60ch]` on `RecallPrompt`. | `components/review/review-recall-card.tsx` |
| FA-4 | Coding statement: one unbroken paragraph, about 18 lines and 99 characters a line at 820. | The hardest text to act on has no structure. | `max-w-[60ch]` now; paragraphs or a rule list in the challenge content later. | `components/coding/coding-lab.tsx`, challenge content |
| FA-5 (backlog 7) | Job description and resume saved without a key show "Analysis failed... That is usually temporary" beside "AI features need your own Gemini API key", with a disabled Retry. | It says to wait, when the fix is to add a key. | Without a key, show "Not analysed yet" and the key link only. | job description and resume detail views |

### Findings: P3

Kept in [the backlog](2026-12-25-ui-ux-backlog.md), items 1 to 27. New in this audit: 21 to 27.

### Limitations

- No real Gemini key: Interview and practice session screens, AI coach, explainer, lessons, quizzes, prep brief and successful document analysis are unverified.
- Headless Chromium only. No screen reader, real touch device, Safari or Firefox, or reduced-motion check.
- Keyboard completion of every loop was not repeated end to end; it rests on the focus and Tab tests here and on earlier rounds.
- Tab counts re-taken for drills only. Some P3 items were not re-checked (marked in the backlog).
- Timestamps were back-dated, and task runs added test accounts, ratings, a note and a resume to the local database.

### After the final audit

Changed after the scores above and not re-scored: FA-1 (Markdown code blocks take keyboard focus), FA-3 and FA-4 (60ch cap on the review-card prompt and coding statement) and Prep Bank source link titles.
Left open: FA-2 (backlog 28) and FA-5 (backlog 7), both older than this branch, and the rest of R5-3 (backlog 21).
