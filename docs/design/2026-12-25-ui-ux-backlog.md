# UI/UX backlog (P3), learning audit 2026-12-25

Fix only if cheap and low-risk. Source: [2026-12-25-ui-ux-learning-audit.md](2026-12-25-ui-ux-learning-audit.md).

| # | Item | Status |
|---|---|---|
| 1 | Arrow keys on the drill rating save each option passed through | Open |
| 2 | Many tab stops from page load to the main control at 1440 (drill 33, Prep Bank 49, glossary 25, review 21) | Open |
| 3 | Onboarding: step 2 is about 3,200 px at 390, the suggested profile is not preselected, the URL `step` lags | Open |
| 4 | "Show me on leaderboards" is pre-checked in onboarding | Open, needs an owner decision (privacy default) |
| 5 | Glossary is one narrow column at 1440 and very long; competency names appear as terms | Open |
| 6 | Selected filter chips are solid on Leaderboard and My Answers, subtle on Drills | Open |
| 7 | Job description created without a key shows "Analysis failed... usually temporary" (UI path unverified) | Open |
| 8 | Switching Career Profile drops unsaved Prep Bank drafts without a warning (older than this work) | Open |
| 9 | A glossary card shows both "Practice question" and "Practice term" | Fixed in round 5 |
| 10 | On desktop, drills paint the narrow layout (folded pickers and drill list) for a moment before switching to the wide one | Open |
| 11 | A second "Next step" card competes with the drill finish block, which only offers drills | Fixed |
| 12 | Today's review: an open item has no solid primary; "showing 5" never updates; glossary cards say both "question" and "term" | Open (the question/term wording is fixed) |
| 13 | Prep Bank shows two AI blocks and two key links after reveal | Fixed in round 5 |
| 14 | "Reset progress" sits above the task on phones | Fixed |
| 15 | Dashboard due previews all open `/review` | Open |
| 16 | A rule line runs through the rating heading | Open |
| 17 | Ordinary words that are also glossary terms can link in the wrong sense (Expectation, Prior, Trace, Closure) | Open |
| 18 | Lowercase acronyms ("llm", "ci/cd") no longer link, a side effect of fixing wrong links | Open |
| 19 | Primary key and foreign key are not glossary terms, so the junior relational drill leaves them unlinked | Open |
| 20 | Coding Lab has no self-rating or return date; adding one needs a schema change | Built (D-152) |

## Not a defect: content gap

The product has no certification content (for example AI-103 exam objectives), so certification readiness cannot be practised or measured. This needs a product decision, not a UI fix.
