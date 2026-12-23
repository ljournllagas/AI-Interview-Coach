# Architect questions in the Prep Bank

**Tier:** Spec-only · **Status:** reviewed · **Branch:** feat/three-career-profiles (from main)

## Goal

A user can choose Architect as a target level, and each competency has an architect expectation. The Prep Bank stops at senior, so that user has no practice questions at the target level. Success: when a Career Profile has architect questions, the user can find, filter, answer, rate and review them like other questions.

This work delivers the level support in code and the first content set: 22 questions for `cloud-solutions-architect`. The other 10 profiles are later batches, and each batch must meet R2 and R12 to R16.

## Requirements

### Level support

- **R1:** The Prep Bank must accept `architect` as a fourth item level, after `junior`, `mid` and `senior`.
- **R2:** A Career Profile must have either no architect questions, or at least one for each competency. A unit test must fail for any other state.
- **R3:** The coverage test must still require at least one question for each competency at junior, mid and senior in every profile.
- **R4:** The review queue must accept the item key `<profile>:<competency>:architect:<n>`, in the same way as the other three levels.
- **R5:** The search endpoint must accept `level=architect` and return only architect items. Search must sort architect after senior and before items with no level.
- **R6:** The Competency Hub must list architect questions after senior questions, with the label "Architect".
- **R7:** The Prep Bank level filter must show "Architect" with its count only if the loaded profile has architect questions.
- **R8:** When a user changes the profile, the level filter must return to "All levels", as it does now for each level.
- **R9:** The Prep Bank introduction must name architect only if the loaded profile has architect questions.
- **R10:** The search level filter must always show "Architect", because one search covers all profiles.
- **R11:** The glossary must show a related architect question with the label "Architect".

### Content

- **R12:** Each architect question must test a decision across teams, systems or years, and must name its trade-offs. A question that a senior engineer answers inside one system does not qualify.
- **R13:** Unchecked items must stay outside `content/`. Each architect item must pass `web/scripts/validate-content.mjs`, `verify-snippets.mjs` and `check-citations.mjs`.
- **R14:** Someone other than the author must check each architect item against its source for accuracy and level fit. An AI worker that did not write the item counts.
- **R15:** If the text of an item changes after the check in R14, someone other than the editor must check the item again. The final script run must use the checked text.
- **R16:** `docs/CONTENT_VALIDATION.md` must record the number of items checked, the failures, and who checked them.
- **R17:** The code and the first content set must merge together. The level support must not ship with no architect questions.

## Decisions

- One question for each competency (default). This matches the present minimum of the other levels, and it gives 240 questions for 11 profiles.
- All or nothing for each profile (default). A partial set would show an Architect filter that has gaps with no explanation.
- The Prep Bank filter hides an empty level, and the search filter does not (default). The Prep Bank knows the counts for its profile. Search does not know them before the query.
- No new shared level type on the web side (default). `LearningLevel` in `web/src/lib/career-profiles/types.ts` already has the four values, so the three narrow types become aliases of it.
- The first profile is `cloud-solutions-architect`, because its readers are the most likely to target this level (default). The order of later profiles is open, because the app has no count of users for each target level.
- No profile version change (default). Prep Bank files are not versioned profile content, and they must keep the version of the latest profile.

## States and quality

- **Old web client with the new API:** the glossary drops a related question whose level it does not know. Search shows the item without a level badge. The Prep Bank shows the raw text `architect`. Nothing fails.
- **New web client with the old API:** the search filter sends `level=architect`, and the old API rejects it. The search then shows its error state. The API must therefore deploy first, as `deploy.yml` does now.
- **Rollback:** run Deploy with the earlier SHA. The API deploys first, so the architect search filter shows an error until the web app deploys. This short error is acceptable. Progress rows for architect questions stay in the database. The Prep Bank ignores a row whose question it does not hold. No migration exists, so there is nothing to reverse.
- **Database:** no change. The columns that hold a level already allow `architect`, and `prep_bank_progress` has no level column.
- **AI answer coach:** no change. It already accepts `architect` as a target and judged level.
- **Security and cost:** not applicable. The change adds no input, no AI call and no personal data.

## Out of scope

- Architect challenges in the Coding Lab.
- Interview Drills for architects, because a drill has no level field.
- New entries or new related questions in the in-app glossary. This cut does not cover the domain file `GLOSSARY.md`, which must change.
- Architect sets for the other 10 profiles.
- A default filter that follows the user's target level.

## Implementation notes

Order:

1. Write and check the content set in a staging folder. Put the staged file in a copy of the repository that has the test changes from step 2. There, run the content scripts and `InterviewPrepBankTests` before the last R14 check.
2. Write the tests that use fixtures, then the API code, then the web code.
3. Move the checked set into `content/`, then add the tests that need real content.

Tests that use fixtures: R2, R4, R5, and all web tests. For R2, put the coverage rule in a test helper that takes a list of items. Prove that the helper fails for a partial set.

Tests that need the first content set: R6 in `CompetencyHubTests.cs`, and the count tests. No API test can cover R11 until a glossary entry cites an architect question, so `filter.test.ts` and `types.test.ts` cover R11.

| Requirement | Change | Test |
|---|---|---|
| R1, R2, R3 | none in the catalog, which does not check levels | `tests/InterviewCoach.UnitTests/PrepBank/InterviewPrepBankTests.cs`, `tests/InterviewCoach.IntegrationTests/PrepBank/PrepBankTests.cs` |
| R4 | `IsPrepBankKeySyntax` in `src/InterviewCoach.Application/Progress/ReviewQueueRules.cs` | the unit tests for `ReviewQueueRules` |
| R5 | `Levels` and `LevelRank` in `src/InterviewCoach.Application/Search/SearchRules.cs` | the unit tests for `SearchRules` |
| R6 | `LevelOrder` in `src/InterviewCoach.Infrastructure/CareerProfiles/CompetencyHubService.cs`; `prepLevelLabels` in `web/src/components/career-profiles/competency-hub.tsx` | `CompetencyHubTests.cs`, `competency-hub.test.tsx` |
| R7, R8, R9 | `web/src/components/drills/prep-bank-panel.tsx`, `web/src/lib/prep-bank/types.ts` | `prep-bank-panel.test.tsx`; `drill-deck.test.tsx` for R8, because `drill-deck.tsx` resets the panel by its `key` |
| R10 | `web/src/lib/search/types.ts`, `web/src/components/search/global-search.tsx` | the tests beside them |
| R11 | `web/src/lib/glossary/types.ts`, `web/src/lib/glossary/filter.ts` | `filter.test.ts` and `types.test.ts` beside them |
| R12 to R17 | `content/interview-prep/cloud-solutions-architect.json` | the three content scripts and an independent review |

Update these documents, which state that the Prep Bank has three levels:

- `GLOSSARY.md`: Interview Prep Bank and Interview Prep Question.
- `docs/API_SPEC.md`: each list of Prep Bank, search and glossary levels.
- `docs/PRODUCT_SPEC.md`: the Prep Bank description.
- `docs/CONTENT_VALIDATION.md`: the item totals.
