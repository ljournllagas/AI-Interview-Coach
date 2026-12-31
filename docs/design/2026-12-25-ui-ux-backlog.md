# UI/UX backlog (P3), learning audit 2026-12-25

Fix only if cheap and low-risk. Source: [2026-12-25-ui-ux-learning-audit.md](2026-12-25-ui-ux-learning-audit.md).

| # | Item | Status |
|---|---|---|
| 1 | Arrow keys on the drill rating save each option passed through | Fixed (D-170): arrow keys only choose; Enter, Space or Tab saves |
| 2 | Many tab stops from page load to the main control at 1440 (drill 33, Prep Bank 49, glossary 25, review 21) | Open (drill at 1440: 30 tabs from the skip link to Reveal; the other screens not re-counted) |
| 3 | Onboarding: step 2 is about 3,200 px at 390, the suggested profile is not preselected, the URL `step` lags | Open (not re-checked) |
| 4 | "Show me on leaderboards" is pre-checked in onboarding | Open, needs an owner decision (privacy default; not re-checked) |
| 5 | Glossary is one narrow column at 1440 and very long; competency names appear as terms | Open |
| 6 | Selected filter chips are solid on Leaderboard and My Answers, subtle on Drills | Open |
| 7 | Job description created without a key shows "Analysis failed... usually temporary" (UI path unverified) | Fixed (D-170): repeated on a job description; both pages share the panel |
| 8 | Switching Career Profile drops unsaved Prep Bank drafts without a warning (older than this work) | Fixed (the draft is still there after switching profile and back) |
| 9 | A glossary card shows both "Practice question" and "Practice term" | Fixed in round 5 |
| 10 | On desktop, drills paint the narrow layout (folded pickers and drill list) for a moment before switching to the wide one | Open (not re-checked) |
| 11 | A second "Next step" card competes with the drill finish block, which only offers drills | Fixed |
| 12 | Today's review: an open item has no solid primary; "showing 5" never updates; glossary cards say both "question" and "term" | Open (the question/term wording is fixed; "showing 5" not re-checked) |
| 13 | Prep Bank shows two AI blocks and two key links after reveal | Fixed in round 5 |
| 14 | "Reset progress" sits above the task on phones | Fixed |
| 15 | Dashboard due previews all open `/review` | Open |
| 16 | A rule line runs through the rating heading | Open |
| 17 | Ordinary words that are also glossary terms can link in the wrong sense (Expectation, Prior, Trace, Closure) | Open (not re-checked) |
| 18 | Lowercase acronyms ("llm", "ci/cd") no longer link, a side effect of fixing wrong links | Open (not re-checked) |
| 19 | Primary key and foreign key are not glossary terms, so the junior relational drill leaves them unlinked | Open (not re-checked) |
| 20 | Coding Lab has no self-rating or return date; adding one needs a schema change | Built (D-152) |
| 21 | At 1440 the sticky Reveal row covers part of the answer box on 8 of 41 drills, and long Prep questions (large bold type) run under it on arrival | Open |
| 22 | At 390 the "Skip to answer" hit area overlaps about 12 px of the first line of a Prep question | Open |
| 23 | At 390 drill meta separators ("·") start or end a wrapped line | Open |
| 24 | Some Prep rubric points start lowercase and speak to the interviewer ("the candidate sizes…") | Open |
| 25 | Study notes sit in a narrow side column at 1440, so code and tables scroll sideways | Open |
| 26 | Today's review "n of 5 handled" restarts after leaving the page | Open |
| 27 | Source link titles and a few one-line notes pass 85 characters a line | Partly fixed after the final audit (source link titles capped); notes not re-checked |
| 28 | P2 (FA-2): in Today's review, rate an item, open the question or drill, press Back: the item shows as not done until reload (the same client state is on `main`) | Fixed (D-170) for items handled in Today's review. An item rated on the drill page still shows as due after Back |

## Not a defect: content gap

The product has no certification content (for example AI-103 exam objectives), so certification readiness cannot be practised or measured. This needs a product decision, not a UI fix.
