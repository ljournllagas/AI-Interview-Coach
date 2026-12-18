# Fail-Safe Prep Brief Matching and Final Depth Implementation Plan

**Aligned-to:** _pending_

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to execute task by task. In a new session invoke /planning first.

**Goal:** Return no Prep Brief drill guidance on zero overlap and publish v5 depth (22 competencies) for the six parity profiles; report judged-level display verified only.

**Architecture:** One matcher condition/doc/test updates; six immutable v5 files adding one 0.05 competency and test count updates.

**Tech Stack:** .NET 10, xUnit v3 + Testcontainers.

**Spec:** `docs/superpowers/specs/2026-12-18-failsafe-parity-design.md`
**Branch:** phase-6-career-profile-learning (from main) - final review MERGE_BASE: `git merge-base main HEAD`.

**When you write "Rulings I made":** amend spec for rulings, commit `spec(failsafe-parity): rulings reconciled - <changes|none>`, follow retarget-base if needed, fix rejected rulings test-first and list as reverted.

## Global Constraints

- No AI attribution/workflow refs; commits imperative <=72; commands root `dotnet test -v:q`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build` from `web/`.
- R1: `PrepBriefCompetencyMatcher.Match` returns null when best overlap score is 0 (empty options null too); tie/positive unchanged. Update `PrepBriefCompetencyMatcherTests`: zero/stopword/noise returns null, positive tie retains lower SortOrder. Update `PrepBriefPracticeTests`: behavioral conflict drill now asserts no `Competency description:` and no `Expected at `; async matched question test keeps matched description/`Expected at mid:`. Update docs zero-overlap wording in `API_SPEC.md`, `PRODUCT_SPEC.md` (~line 180), `AI_INTEGRATION.md`, `AI_INTERVIEWER_GUIDELINES.md` (~line 89): zero-overlap leaves guidance empty.
- R2: create six `v5.json` from v4: version 5, fresh non-blank changeNotes, preserve v4 all fields/21 competencies/mix/rubric, subtract 0.01 first five weights, append one 0.05 competency with exact key/category/displayName/description/skills from spec R2 and authored concise 4 non-blank expectations + 3 scenarios on topic; keep rubricVersion `"2"` identical dimensions/weights and v4 mixes. Update tests: `SeedContentTests` 35 files sorted keys (six extra), explicit v1..v5 shapes (v4 21, v5 22/categories 2-4/sum1), v4->v5 preservation/weight shift/new keys/mix, `Researched...` and `Parity...` explicit v4/v5 assertions; `CareerProfileContentLoaderTests` 35 (both), `PublisherTests` 35 published/versions, current six 5, ProfileCompetencies 695 = 563+6×22; `PublishCommandTests` v5 stdout; `CareerProfileTests` loaded 35; `PrepBriefPromptsTests` framework-fit <20000 (shorten authored text if needed, do not raise cap).
- R3: verify existing report-view judged-level display test `formats_the_judged_level_and_dimension_scores_in_the_question_header` stays green; no code change/duplicate label.
- R4 docs: update `API_SPEC.md` (zero-overlap; v5 counts; EM behavioral mix v2/v3/v4/v5), `PRODUCT_SPEC.md` (zero-overlap; v5 sixth new topics/22 comps; EM mix v3/v4/v5), `AI_INTEGRATION.md` (zero-overlap), `AI_INTERVIEWER_GUIDELINES.md` (zero-overlap; EM mix v2/v3/v4/v5), `CAREER_PROFILE_FRAMEWORK.md`/`CAREER_PROFILE_RESEARCH_2027.md` v5 21→22 wording, `DECISION_LOG.md` append D-089 after D-088 (fail-safe zero-overlap guidance empty; six v5 files/22 comps; verified existing report judged-level display; no DB schema/migration/consent change; see spec). Full gates.

## Review Focus

1. Matcher zero-overlap null + updated unit/integration tests.
2. v5 content immutability/weights/rubrics/mixes/counts 35/695/current 5 and framework fit.
3. Docs current accuracy and full gates including existing report-view judged-level test.

### Task 1: Fail-safe Prep Brief matcher and docs/tests

**Covers:** R1, R3

**Files:** `src/InterviewCoach.Infrastructure/Interviews/PrepBriefCompetencyMatcher.cs`, `tests/InterviewCoach.UnitTests/Interviews/PrepBriefCompetencyMatcherTests.cs`, `tests/InterviewCoach.IntegrationTests/PrepBriefs/PrepBriefPracticeTests.cs`, `docs/API_SPEC.md`, `docs/PRODUCT_SPEC.md`, `docs/AI_INTEGRATION.md`, `docs/AI_INTERVIEWER_GUIDELINES.md`.

- [ ] Update matcher/tests and Prep Brief drill assertions per R1; docs zero-overlap wording.
- [ ] Run from root `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~PrepBriefCompetencyMatcherTests"` and `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PrepBriefPracticeTests|FullyQualifiedName~PracticeDrillTests"`; from `web/` run `npx vitest run src/components/interviews/report-view.test.tsx`.
- [ ] Commit: `git add src tests docs && git commit -m "fix(practice-drills): leave guidance empty on zero overlap"`.

### Task 2: Six-profile v5 depth

**Covers:** R2

**Files:** six `content/career-profiles/*/v5.json`, `tests/InterviewCoach.UnitTests/CareerProfiles/SeedContentTests.cs`, `CareerProfileContentLoaderTests.cs`, `tests/InterviewCoach.IntegrationTests/CareerProfiles/PublisherTests.cs`, `PublishCommandTests.cs`, `Endpoints/CareerProfileTests.cs`.

- [ ] Write/update tests per R2; create six v5 files per R2; run unit content/validator/Prompt fit + integration publisher/command/CareerProfile tests.
- [ ] Commit: `git add content tests && git commit -m "feat(career-profiles): add v5 depth competencies"`.

### Task 3: Final docs and gates

**Covers:** R4

**Files:** `docs/API_SPEC.md`, `PRODUCT_SPEC.md`, `AI_INTEGRATION.md`, `AI_INTERVIEWER_GUIDELINES.md`, `CAREER_PROFILE_FRAMEWORK.md`, `CAREER_PROFILE_RESEARCH_2027.md`, `DECISION_LOG.md`.

- [ ] Update docs per R4; grep stale v4/21 wording; full gates `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`, `dotnet test -v:q`; commit: `git add docs && git commit -m "docs(career-profiles): document fail-safe matching and v5 depth"`.
