# Sample report

**Tier:** Spec-only · **Status:** reviewed · **Branch:** feat/g12-sample-report (from feat/interview-gaps)

## Goal

A visitor or a new learner cannot see an interview report before they sign in and add a Gemini key. Show a full sample report to them. Success: a person opens `/sample-report` without a session and reads the same report layout that a real interview gives.

Source: section "G12: Sample report" in [HANDOFF_INTERVIEW_GAP_FEATURES.md](../../HANDOFF_INTERVIEW_GAP_FEATURES.md).

## Requirements

### Page

- R1. The app must serve a page at `/sample-report`, in `web/src/app/sample-report/`, outside the `(app)` route group.
- R2. The page must load without a session cookie and without a Gemini key.
- R3. The page and its components must not send a request to the API. The theme read in the root layout for a signed-in learner stays as it is.
- R4. The page must show the report through the same `ReportView` component that a real report uses.
- R34. At 1280 pixels and wider, the page must show the report column and the `ReportRailNav` aside, as the real report page does.
- R5. The page must show this label above the report, on screen and in print: "Sample report. The person and the answers are not real." The label must not be inside a `header`, `aside`, `nav` or `[data-print-hide]` element.
- R6. The page must have one `h1` with the text "Sample report" and heading levels without gaps.
- R7. The page must have a sticky top bar, as high as the app header, with the brand lockup as a link to `/`. The page shell must not use `overflow-hidden`, so that the report section links stay sticky.

### Sample data

- R8. `web/src/lib/sample-report/sample.ts` must hold one fixed `InterviewDetail`, `TurnView[]` and `InterviewReportView`, typed with `web/src/lib/interviews/types.ts`.
- R36. The sample report must have `coveragePartial` `true`, an empty `comparable` list and `signalPoints` `null`. Each covered or missed competency key must be in the sample interview's `coverage` list. A competency that a sample turn answers must be covered, not missed.
- R9. The sample must be a 30-minute Senior `.NET Backend Engineer` interview in Interview Mode with a completed report.
- R10. The sample must have 8 to 10 turns, and each turn must have an answer and an evaluation.
- R11. At least one evaluation must have a mean dimension score of 4.0 or less. At least one evaluation must have a mean dimension score of 8.0 or more.
- R12. One turn must answer a behavioral question.
- R13. The report overall score must be the weighted mean of the assessed report dimensions, rounded to one decimal.
- R14. Each dimension key must be a key of the `.NET Backend Engineer` rubric, and each competency key must be a competency of that profile.
- R35. The sample must use profile version 3, rubric version "2" and the five dimensions of that version, with its names and weights. Each dimension score must be a whole number from 1 to 10.
- R15. The sample must name no real person, company or product result.
- R16. At least one report weakness must state a gap, and at least one competency must be in "Not covered".

### Sample mode of `ReportView`

- R17. `ReportView` must accept an optional `sample` property. Its default is off, and a real report must not change.
- R18. In sample mode, `ReportView` must not render these items: the retry button, "Start another interview", "Re-answer this question", each "Explain this" control, each "Study this gap" link, and the "All interviews" link.
- R19. In sample mode, `ReportNav` and `ReportRailNav` must not list "Transcript".
- R20. In sample mode, `ReportView` must keep these local actions: the jump links, "Work on your weakest answer", "Print report", and the study prompt.
- R21. In sample mode, `ReportView` must not poll or call the API.
- R22. The actions in R18 must be absent from the DOM, not hidden with CSS.

### End action

- R23. The page must end with one primary action.
- R24. Without a session cookie, the action must be "Continue with Google" and go to `/signin`.
- R25. With a session cookie and the query `from=key`, the action must be "Add Gemini API key". It must go to the onboarding key step when the query also has `step=onboarding`, else to `/settings#gemini-key`.
- R26. With a session cookie and no `from=key` query, the action must be "Start an interview" and go to `/interviews/new`.

### Links to the page

Each link in R27 to R30 and R33 must have the text "See a sample report".

- R27. The sign-in page must link to `/sample-report`.
- R28. The onboarding Gemini key step must link to the sample report in a new tab, so that the onboarding state stays. When the learner needs a key, the link must be `/sample-report?from=key&step=onboarding`, else `/sample-report`.
- R37. When the onboarding page is in edit mode (`mode=edit`), the link of R28 must not have `step=onboarding`.
- R29. When the learner needs a key, these notices must link to `/sample-report?from=key`. They are the full AI notice for `interview` or `report`, and the compact notice for `report`.
- R33. The new interview form must show the same link in its limited-mode block, where only the key is missing.
- R30. The "Your first week" card on the dashboard must link to `/sample-report`. A learner who needs a key must get `?from=key` on this link.

### Quality

- R31. The page must have no horizontal overflow at 390 and 1440 pixels, in the light and the dark theme.
- R32. The page must log no console error and no page error.

## Decisions

- (default) The sample is for `.NET Backend Engineer`, Senior (handoff Q12.2).
- (default) Visitors who are not signed in can see the page (handoff Q12.1).
- (default) The page reads only whether the session cookie exists. A query parameter carries the key case. Reason: an API call to read the key state breaks R3.
- (default) A signed-in learner without `from=key` gets "Start an interview". The handoff does not name an action for a learner who has a key.
- (default) The sample has no rubric band guidance, because the guidance comes from the published profile through the API.
- (default) The study prompt stays, because it runs in the browser and needs no account.
- (default) The technical content is written and checked by AI agents. An owner review stays open, and the delivery status must say so.
- (default) The behavioral answer is a plain turn. G2 adds its STAR ratings to the sample. G2 ships in the same release, so the sample does not show a kind of turn that the app lacks.
- (default) An onboarding learner who follows "Add Gemini API key" lands on their current onboarding step. The existing onboarding redirects decide that step.

## Out of scope

- A sample for another Career Profile or level.
- A sample transcript section.
- A sample of the design round, the checklist or "Check this score again". G10 and G11 decide about their own sample content.
- Search engine work such as a sitemap.

## Implementation notes

Order: data, then `ReportView`, then page, then links.

1. `web/src/lib/sample-report/sample.ts` and `sample.test.ts` (R8–R16, R35, R36). The test computes the weighted mean and reads the v3 profile JSON for the keys and weights. Choose scores whose weighted mean does not end exactly in 5 at the second decimal.
2. `web/src/components/interviews/report-view.tsx` and `report-nav.tsx`: the `sample` property (R17–R22). Test in `report-view.test.tsx`: the actions are absent and `apiFetch` is never called.
3. `web/src/components/sample-report/sample-report.tsx`: a client component that supplies the required `onRetry`, `onReload` and `onUpdated` properties and renders the column and the aside (R4, R34).
4. `web/src/app/sample-report/page.tsx` and its test (R1–R3, R5–R7, R23–R26).
5. Links, each with a web test: `web/src/app/signin/page.tsx`, `web/src/components/onboarding/onboarding-flow.tsx`, `web/src/components/ai/ai-unavailable-notice.tsx`, `web/src/components/interviews/new-interview-form.tsx`, `web/src/app/(app)/page.tsx` (R27–R30, R33, R37).
6. e2e: open the page from `/signin` with no session. Check overflow and headings at 390 and 1440 pixels in both themes, and that the label shows in print media (R2, R5, R31, R32).
7. Docs: `docs/DECISION_LOG.md` D-165, and one line in the handoff that each report change must also update the sample.

No schema, API, AI or consent change.
