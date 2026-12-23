# UI/UX and learning audit, 2026-12-23

Independent audit of `origin/main` at `95d0dc1`. The auditor did not implement the fixes.
This audit replaces the 10.0/10.0 claim in `2026-12-20-ui-ux-10-10-audit.md`, which the screens do not support.

## Method

- Three test accounts: a .NET engineer with interview history and AI enabled, a new .NET engineer without a Gemini key, and a new Engineering Manager without a Gemini key.
- Full-page captures of 17 or more routes per account at 1440, 820 and 390 px, plus dark mode at 1440 px.
- axe-core (WCAG 2.0 to 2.2 A and AA) on 13 routes for the first account and 11 for the second, in light and dark themes.
- Keyboard walk of the main drill loop, glossary practice, and the Impeccable detector.
- Reference: Apple Human Interface Guidelines pages for onboarding, sidebars, layout, typography and buttons. No Dribbble MCP was available.

This is an expert review of a seeded local build. It includes no testing with real learners and no measured learning outcomes.

## Baseline scores (round 0)

| Criterion | Score | Main evidence |
|---|---|---|
| Learning effectiveness | 7.0 | Strong retrieval, rating and review features. Glossary practice shows the answer below the prompt. An AI upsell sits between a drill answer and its key points. The report labels good learner content "Removed". |
| Career-specific UX | 7.0 | Eight tracks with real content. The Glossary opens with all 221 terms for every track. |
| Readability | 6.5 | Instructions in 12 px text on many screens. Raw backticks in Prep Bank questions. Very wide lines in the hub. |
| Visual hierarchy | 6.0 | Coding Lab puts Run tests about 2,050 px down. The newcomer dashboard leads with "Add Gemini API key". Progress puts activity counts above the learning plan. |
| Consistency | 8.0 | One token system and one component set. The profile picker differs between Coding Lab and Drills on phones. |
| Alignment | 8.0 | Sound grid. Some helper lines are detached from their buttons. |
| Responsiveness | 8.0 | No horizontal overflow at 1440 or 390 px. Phone pages are very long: Glossary 166 screens, report 10 to 12. |
| Accessibility | 8.0 | axe reports one contrast failure (Settings). Revealing key points drops keyboard focus to `body`. |
| Usability | 6.5 | Two tools share the Drills page. Today's Review has no navigation entry. First-week steps look like actions but are not links. |
| **Overall** | **7.2** | Mean of the nine criteria, rounded |

## Findings by priority

### P1: harms learning or blocks the main loop

1. Glossary practice lists the definition of the term under recall directly below the prompt.
2. The AI coach panel and a full limited-mode notice sit between the drill answer and "Reveal key points".
3. Revealing key points removes the focused button, so focus moves to `body`.
4. Coding Lab stacks all examples above the editor. The problem and the editor are never visible together.
5. The report shows "Removed" on correct learner content when the stronger answer is only a short addition.
6. The report's primary action is "Start another interview", not work on the weakest area.
7. The newcomer dashboard sells the API key first, although key-free practice is ready.

### P2: slows the learner

8. The Glossary is not scoped to the learner's track: 22,503 words and 999 controls.
9. Interview Drills and the Prep Bank share one long page.
10. Navigation is 11 flat items plus Settings. Today's Review is missing.
11. Progress shows activity counts, mostly zero, above the learning plan.
12. The limited-mode notice repeats in full on most pages.
13. The Study empty state offers no starting topic. Completed lessons stay fully open.
14. The competency hub shows cards that only say that nothing is linked.

### P3: polish

15. Instructions in 12 px text.
16. Raw backticks in Prep Bank questions.
17. Contrast failure on the key link in Settings.
18. The score change reads +1.4 on the report and +1.5 on Progress.

## Round 1 reassessment

Same accounts, sizes and tools. The orchestrator scored the screens. The workers did not.
Evidence: 33 of 33 acceptance checks pass, axe reports no violation on 26 page and theme pairs for two accounts, and no captured page overflows.

| Criterion | Round 0 | Round 1 | What still limits the score |
|---|---|---|---|
| Learning effectiveness | 7.0 | 8.5 | A lesson starts below its generator form. Glossary practice starts with topic areas, not terms. |
| Career-specific UX | 7.0 | 8.0 | Career Profiles still leads with the key. A plan item without a key offers no practice on its own topic. |
| Readability | 6.5 | 8.0 | Raw backticks remain in the competency hub. The report prints the raw study prompt. |
| Visual hierarchy | 6.0 | 8.0 | "Due for review" is a wide card that is mostly empty. The report has two solid primary buttons. |
| Consistency | 8.0 | 8.5 | "Study" and "Study this gap" sit side by side and open different pages. |
| Alignment | 8.0 | 8.5 | Unequal column ends on the dashboard and the report. |
| Responsiveness | 8.0 | 9.0 | The report and the profile-scoped Glossary are still long on phones. |
| Accessibility | 8.0 | 9.0 | No test with a screen reader user. |
| Usability | 6.5 | 8.0 | A one-question quiz shows "Check answer" and "Check answers". The Glossary has no letter index. |
| **Overall** | **7.2** | **8.4** | Mean of the nine criteria, rounded |

Requirements R42 to R51 cover the defects that code can fix.

## Round 2 reassessment

Same accounts, sizes and tools. The orchestrator scored the screens. The workers did not.
Evidence: 33 of 33 acceptance checks pass, axe reports no violation on 26 page and theme pairs, and no captured page overflows.

| Criterion | Round 0 | Round 1 | Round 2 | What still limits the score |
|---|---|---|---|---|
| Learning effectiveness | 7.0 | 8.5 | 9.0 | "Mark lesson complete" comes before the recall practice. The dashboard does not lead with a due review. |
| Career-specific UX | 7.0 | 8.0 | 8.5 | Without a key, Today's review offers the key link on each item, not practice. |
| Readability | 6.5 | 8.0 | 8.5 | Plan items use six lines of metadata. |
| Visual hierarchy | 6.0 | 8.0 | 8.5 | The report shows the rubric before the improvements. "Delete this workspace" is in the study header. |
| Consistency | 8.0 | 8.5 | 9.0 | The hub link has two names. |
| Alignment | 8.0 | 8.5 | 8.5 | Empty half column in the question review. Unequal column ends on the dashboard. |
| Responsiveness | 8.0 | 9.0 | 9.0 | The report and Career Profiles are long. |
| Accessibility | 8.0 | 9.0 | 9.0 | No test with a screen reader user. |
| Usability | 6.5 | 8.0 | 8.5 | The report repeats a large "Explain this" button for each item. |
| **Overall** | **7.2** | **8.4** | **8.7** | Mean of the nine criteria, rounded |

Requirements R52 to R61 cover the defects that code can fix.

## Round 3 and 4 reassessment

Same accounts, sizes and tools. The orchestrator scored the screens. The workers did not.
Round 4 (R62 to R66) corrected the small defects that the round 3 screens showed.
Evidence after round 4: 61 of 61 acceptance checks pass, axe reports no violation, and no captured page overflows.

| Criterion | Round 0 | Round 1 | Round 2 | Round 4 | What still limits the score |
|---|---|---|---|---|---|
| Learning effectiveness | 7.0 | 8.5 | 9.0 | 9.0 | There is no certification path: no exam blueprint, objectives or timed exam. No learner data shows that the changes improve results. |
| Career-specific UX | 7.0 | 8.0 | 8.5 | 9.0 | The Glossary has only topic areas for Engineering Manager. |
| Readability | 6.5 | 8.0 | 8.5 | 9.0 | Coding Lab instructions hold code names without code formatting in the stored content. |
| Visual hierarchy | 6.0 | 8.0 | 8.5 | 9.0 | Each report dimension still has two disclosures below it. |
| Consistency | 8.0 | 8.5 | 9.0 | 9.0 | Evidence links have two names: "View evidence" on the report and "See evidence" on Progress. |
| Alignment | 8.0 | 8.5 | 8.5 | 9.0 | Some paired cards still end at different heights. |
| Responsiveness | 8.0 | 9.0 | 9.0 | 9.0 | The report is 7,000 px or more long on a phone. |
| Accessibility | 8.0 | 9.0 | 9.0 | 9.0 | No test with a screen reader user. |
| Usability | 6.5 | 8.0 | 8.5 | 9.0 | The competency hub checklist is not saved. No test with learners. |
| **Overall** | **7.2** | **8.4** | **8.7** | **9.0** | Mean of the nine criteria, rounded |

### Plateau

The target was 10 of 10. The result is 9.0. The gains were 1.2, 0.3 and 0.3.
More layout changes would raise the score only on paper. The remaining limits need a decision or data that this work does not have:

- **Certification preparation:** needs new content and probably new stored data.
- **Learner evidence:** needs sessions with real learners, and with at least one person who uses a screen reader.
- **Content gaps:** Engineering Manager glossary terms and code formatting in Coding Lab instructions.
- **Saved checklist:** needs a database and API change.
