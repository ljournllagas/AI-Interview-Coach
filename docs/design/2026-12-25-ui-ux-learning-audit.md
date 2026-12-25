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
