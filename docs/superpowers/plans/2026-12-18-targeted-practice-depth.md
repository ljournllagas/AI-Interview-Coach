# Targeted Practice and Final Depth Parity Implementation Plan

**Aligned-to:** _pending_

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to work through this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first - it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Guarantee the selected competency in practice interview plans, map Prep Brief drills to the best-matching competency with level guidance, and publish v4 depth for the six parity profiles.

**Architecture:** Add optional `TargetCompetencyKey`/`PreferredCompetencyKey` through create contract and planner selection; add pure `PrepBriefCompetencyMatcher` used by `PracticeDrillService`; publish six immutable v4 files adding one 0.05 competency; update docs/tests/gates.

**Tech Stack:** .NET 10 Minimal APIs, EF Core 10, xUnit v3 + Testcontainers, Next.js/TypeScript/Vitest.

**Spec:** `docs/superpowers/specs/2026-12-18-targeted-practice-depth-design.md`
**Branch:** phase-6-career-profile-learning (from main) - final review MERGE_BASE: `git merge-base main HEAD`.

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says, commit as `spec(targeted-practice-depth): rulings reconciled - <changes, or "none change the spec">` (`--allow-empty` if none) with the full list in the body. Follow retarget-base if base isn't default. Rejected Ruling = defect: fix test-first, review with BASE_SHA before fix, list as reverted.

## Global Constraints

- No AI attribution/tool names/workflow-plan references in commits/code/tests; imperative subjects <=72 chars; never push. Web from `web/`: `npx vitest run <paths>`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`; root `dotnet test -v:q`.
- R1 backend: `CreateInterviewInput` adds trailing `string? TargetCompetencyKey = null`; `PlanInput` adds trailing `string? PreferredCompetencyKey = null`; all construction sites updated (`InterviewProfileSnapshot.BuildPlan`, `InterviewPlannerTests` helper). `InterviewService`/`InterviewProfileSnapshot` passes `TargetCompetencyKey` into `PlanInput.PreferredCompetencyKey`. `InterviewPlanner.Build` selection: normalize key trim; if non-blank matches an input competency key, start selected with that competency, then add other competencies in existing order (`latestAnsweredAt → weight desc → SortOrder`) until `Math.Max(1, activeMinutes / MinutesPerSlot)`, then order selected by `SortOrder` before weights/minutes (existing weight math unchanged); blank/unknown key ignored. Tests `InterviewPlannerTests`: preferred competency guaranteed when otherwise lower priority/excluded, unknown/blank ignored with same plan as no key, plan count unchanged; integration `InterviewCreateTests`: POST body with `targetCompetencyKey` includes it in `coverage` and stored plan, omission/invalid key unchanged; `InterviewCreateInput` endpoint binding passes field.
- R1 web: `/interviews/new` searchParams adds `competency?: string`; passes `initial.competencyKey` to `NewInterviewForm` (extend `initial` type to include optional `competencyKey` without adding to persisted `InterviewSetupDraft` or draft storage); on create, body includes `targetCompetencyKey` trimmed when non-blank (omit or null when absent; cap 120 not enforced client beyond trim). Existing form tests/page tests updated to assert query propagation and create body. `CareerProfileExplorer`: Practice hrefs append `&competency=${encodeURIComponent(priority.competencyKey)}` / `competency.key`; component/page tests exact hrefs updated to include competency.
- R2: create `src/InterviewCoach.Infrastructure/Interviews/PrepBriefCompetencyMatcher.cs` with records `PrepBriefCompetencyOption(string Key, string DisplayName, string Description, string LevelExpectations, int SortOrder)` and static `Match(string question, IReadOnlyList<PrepBriefCompetencyOption> options) -> PrepBriefCompetencyOption?`: null on empty options; tokenize question and each option `DisplayName + " " + Description` via regex `[a-z0-9]+` lowercase, length >= 4, excluding stop words (`with`, `that`, `this`, `from`, `have`, `your`, `about`, `when`, `what`, `which`, `into`, `over`, `under`, `their`, `there`, `where`, `would`, `should`, `could`); score = number of question token set intersect option token set; highest score wins, ties by lower SortOrder, zero hits -> first option by SortOrder. Unit tests cover exact overlap scoring, tie, zero match, stop words/short tokens, empty options null. In `PracticeDrillService.EvaluateLockedAsync`, for Prep Brief drills (`SourcePrepBriefId is not null || CompetencyKey == "prep-brief"`) when `competencyGuidance is null`, load profile-version `ProfileCompetencies` ordered SortOrder projecting `Competency.CompetencyKey`, `Competency.DisplayName`, `Competency.Description`, `LevelExpectations`; call matcher with drill.Question; if matched set `competencyDescription = matched.Description.Trim()` (or `matched.DisplayName.Trim()` fallback if description blank) and `levelExpectation = ProfileCompetencyGuidance.ExpectationFor(ParseLevelExpectations(matched.LevelExpectations), drill.JudgedLevel)`; if null leave both empty; remove prior joined-summary branch. Interview drills unchanged (including unmapped key empty). Update `PrepBriefPracticeTests` assertions: existing “Tell me about a conflict.” maps to first `dotnet.csharp-type-system` -> assert `Competency description: Value and reference types` prefix + `Expected at mid:` and no joined summary `; ` style `C# type system and language features: Value and reference...`; add a matched-question test (e.g. question about "retry backoff" or "garbage collection" matching a competency) asserting matched displayName/description and level expectation, keeping behavioral STAR assertion.
- R3 content/tests: create six `v4.json` from v3: `version:4`, fresh non-blank `changeNotes`, preserve v3 displayName/description/codingCapabilities/competencies (20) key/category/displayName/description/levelExpectations/skills/scenarioSeeds/questionTypeMix/rubric unchanged, subtract 0.01 from first five weights, append one 0.05 competency with exact key/category/displayName/description/skills from spec R3 and authored 4 non-blank expectations + 3 scenarios on topic; keep rubricVersion `"2"`/identical dimensions/weights; mix unchanged (EM 3-key). Update `SeedContentTests`: 29 files sorted keys (six extra), `Real_rubrics` current detection for six uses Version >=2 weights (v4 same), `Researched_2027_profiles_have_complete_18_competency_shape` selects explicit v1/v2/v3/v4 and asserts 18/19/20/21 counts + 6 categories 2-4 + sum1, `Parity_profiles_v2_add_competencies_and_preserve_v1_fields` selects v1/v2/v3/v4 explicitly and preserves v2->v3 (20) and v3->v4 (21) with new keys from both rounds + EM v3 mix unchanged in v4; `CareerProfileContentLoaderTests` 29; `PublisherTests` 29 published/versions, current six 4, ProfileCompetencies 563; `PublishCommandTests` v3+v4 stdout; `CareerProfileTests` loaded 29; `PrepBriefPromptsTests` framework-fit remains green.
- R4 docs: update `API_SPEC.md` (`POST /interviews` optional `targetCompetencyKey` trim/unknown ignored + plan inclusion; Prep Brief drills matched competency description/judged expectation; v4 counts), `PRODUCT_SPEC.md` (targeted Practice links include competency, Prep Brief mapping, v4 sixth new competency topics/21 comps), `AI_INTEGRATION.md` (preferred competency planning, Prep Brief matched competency guidance), `AI_INTERVIEWER_GUIDELINES.md` §7 (Prep Brief drills receive matched competency description and judged-level expectation), `CAREER_PROFILE_FRAMEWORK.md`/`CAREER_PROFILE_RESEARCH_2027.md` v4 20→21 wording, `DECISION_LOG.md` D-088 after D-087 (targeted preferred competency, Prep Brief matcher/no summary fallback, six v4 files, no DB schema/migration/consent change; see spec). Full gates.

## Review Focus

1. Preferred competency planner inclusion/count/unknown handling and create API/web propagation.
2. PrepBriefCompetencyMatcher token/tie/zero/empty and service integration (no summary fallback).
3. v4 immutability/weights/rubrics/mixes and updated explicit v1..v4 tests/counts.
4. Docs current statements and full gates.

---

### Task 1: Competency-targeted practice links

**Covers:** R1

**Files:** `src/InterviewCoach.Application/Interviews/InterviewContracts.cs`, `PlanInput.cs`, `InterviewPlanner.cs`, `src/InterviewCoach.Infrastructure/Interviews/InterviewService.cs`, `InterviewProfileSnapshot.cs`, `tests/InterviewCoach.UnitTests/Interviews/InterviewPlannerTests.cs`, `tests/InterviewCoach.IntegrationTests/Interviews/InterviewCreateTests.cs`, `web/src/app/(app)/interviews/new/page.tsx`, `web/src/components/interviews/new-interview-form.tsx`, `web/src/components/interviews/new-interview-form.test.tsx` (or existing form/page tests), `web/src/app/(app)/interviews/interviews-pages.test.tsx`, `web/src/components/career-profiles/career-profile-explorer.tsx`, `career-profile-explorer.test.tsx`, `web/src/app/(app)/career-profiles/career-profiles-page.test.tsx`.

- [ ] **Step 1: Write failing planner/create/web tests** per Global Constraints R1.
- [ ] **Step 2: Implement backend contract/planner/persistence and web query/form/link changes** per Global Constraints R1.
- [ ] **Step 3: Run** planner unit, `InterviewCreateTests`, web form/page/explorer tests.
- [ ] **Step 4: Commit:** `git add src tests web/src && git commit -m "feat(interviews): target preferred practice competency"`.

### Task 2: Prep Brief drill competency mapping

**Covers:** R2

**Files:** `src/InterviewCoach.Infrastructure/Interviews/PrepBriefCompetencyMatcher.cs` (new), `PracticeDrillService.cs`, `tests/InterviewCoach.UnitTests/Interviews/PrepBriefCompetencyMatcherTests.cs` (new), `tests/InterviewCoach.IntegrationTests/PrepBriefs/PrepBriefPracticeTests.cs`.

- [ ] **Step 1: Write failing matcher/service tests** per Global Constraints R2.
- [ ] **Step 2: Implement matcher and replace Prep Brief summary fallback** per Global Constraints R2.
- [ ] **Step 3: Run** matcher unit + `PrepBriefPracticeTests|PracticeDrillTests`.
- [ ] **Step 4: Commit:** `git add src tests && git commit -m "feat(practice-drills): map prep brief drills to competency"`.

### Task 3: Six-profile v4 depth

**Covers:** R3

**Files:** create `content/career-profiles/{cloud-solutions-architect,data-engineer,engineering-manager,ml-platform-engineer,platform-sre-engineer,security-engineer}/v4.json`; modify `SeedContentTests.cs`, `CareerProfileContentLoaderTests.cs`, `PublisherTests.cs`, `PublishCommandTests.cs`, `CareerProfileTests.cs`.

- [ ] **Step 1: Write failing content/publisher tests** per Global Constraints R3 (29 files/563/current six 4/v4 preservation/new keys/v3 assertions retained).
- [ ] **Step 2: Create six v4 files** per Global Constraints R3/spec R3 exact categories/descriptions/skills/keys and authored expectations/scenarios.
- [ ] **Step 3: Run** unit content/validator/Prompt fit tests and integration publisher/publish-command/CareerProfile tests.
- [ ] **Step 4: Commit:** `git add content tests && git commit -m "feat(career-profiles): add v4 depth competencies"`.

### Task 4: Documentation and full gates

**Covers:** R4

**Files:** `docs/API_SPEC.md`, `PRODUCT_SPEC.md`, `AI_INTEGRATION.md`, `AI_INTERVIEWER_GUIDELINES.md`, `CAREER_PROFILE_FRAMEWORK.md`, `CAREER_PROFILE_RESEARCH_2027.md`, `DECISION_LOG.md`.

- [ ] **Step 1: Update docs** per Global Constraints R4.
- [ ] **Step 2: Grep stale current-doc statements** (`v3`/`20 competencies`, old Prep Brief summary wording, `Practice` hrefs missing competency, `targetCompetencyKey` absence, etc.).
- [ ] **Step 3: Run full gates** `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`, `dotnet test -v:q`; report 4 skips.
- [ ] **Step 4: Commit:** `git add docs && git commit -m "docs(career-profiles): document targeted practice and v4 depth"`.
