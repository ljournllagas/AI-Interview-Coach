# Learning Guidance Completion Implementation Plan

**Aligned-to:** _pending_

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to work through this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first - it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Raise the Prep Brief framework cap to 20000 and bump prompt version to `prep-brief-6` so every profile's 18 competencies fit; pass profile competency description/judged-level expectation into interview Practice Drill evaluations; add a dedicated Career Profile rubric study endpoint returning evidence requirements and scoring anchors and render them as scoring-guide disclosures in the Learning Map explorer.

**Architecture:** A constant/version change in `PrepBriefPrompts` with content-driven tests; `PracticeDrillService` reuses `ProfileCompetencyGuidance` and the same profile-competency query pattern as `AnswerEvaluationService`; a new read-only `GetRubricAsync` query + `GET /api/v1/career-profiles/{key}/rubric` endpoint over the existing `RubricDefinition` JSON; the explorer page fetches the rubric study payload best-effort in its parallel batch and renders native `<details>` guides under rubric weights.

**Tech Stack:** .NET 10 Minimal APIs, EF Core 10, xUnit v3 + Testcontainers, Next.js App Router, TypeScript, Vitest + React Testing Library.

**Spec:** `docs/superpowers/specs/2026-12-18-learning-guidance-completion-design.md`
**Branch:** phase-6-career-profile-learning (from main) - final review MERGE_BASE: `git merge-base main HEAD` (if `origin/main` exists and `main` is behind it, use `origin/main`).

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says - append or strike, confirmed with the user - and commit as `spec(learning-guidance-completion): rulings reconciled - <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with full "Rulings I made" list in commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- No AI attribution/tool names in commits/code/comments; no workflow/plan/AC references in code/comments/test names; imperative commit subjects <=72 chars; never push/deploy. Commands from `web/`: `npx vitest run <paths>`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`; root: `dotnet test -v:q` (no `--nologo`).
- R1: `PrepBriefPrompts.MaxFrameworkCharacters = 20000`; all other framework caps/line format unchanged. `PrepBriefPrompts.PromptVersion = "prep-brief-6"`. Update current `prep-brief-5` references representing the current prompt to `prep-brief-6`: `src/InterviewCoach.Infrastructure/PrepBriefs/PrepBriefPrompts.cs`, `tests/InterviewCoach.UnitTests/PrepBriefs/PrepBriefPromptsTests.cs` version assertion, `tests/InterviewCoach.IntegrationTests/PrepBriefs/PrepBriefTests.cs` current row assertions (all four `Assert.Equal("prep-brief-5", row.PromptVersion)` sites) and any current-version fixture needed for latest matching, `PrepBriefPracticeTests` current-version fixtures/assertions where they exercise current prompt matching, `docs/AI_INTEGRATION.md`, `docs/API_SPEC.md`. Do not rewrite historical `DECISION_LOG.md` rows (D-083) or old stored seed rows that intentionally represent historical data (`prep-brief-4` seeds read by id; do not change `CodingAttemptTests`/`TestResetEndpointTests` arbitrary seed versions unless a test fails).
- R1 tests: update `Framework_block_is_capped_at_6000_characters` to `Framework_block_is_capped_at_20000_characters` with a fixture that renders >20000 chars (e.g. 60 competencies with 400-char descriptions) and assert sixth block body length exactly `PrepBriefPrompts.MaxFrameworkCharacters` (20000) and ends `.`. Add unit test `Framework_block_renders_all_eighteen_competencies` with 18 distinct keys asserting every key appears. Add content-driven unit test `Every_published_profile_framework_fits_under_20000_characters` in `PrepBriefPromptsTests.cs` (add `using InterviewCoach.UnitTests.CareerProfiles; using InterviewCoach.Infrastructure.CareerProfiles;`): load `CareerProfileContentLoader.Load(RepoPaths.CareerProfileContent)`, group files by `ProfileKey`, take max `Version` per profile (8 profiles), build `PrepBriefPromptInput` via `Input() with { FrameworkCompetencies = ... }` mapping each `CompetencyContent` with `LevelExpectations = competency.LevelExpectations.ToDictionary(pair => pair.Key, pair => (string?)pair.Value, StringComparer.Ordinal)` so the `IReadOnlyDictionary<string,string?>` type matches without CS8619, call `PrepBriefPrompts.UserContent`, extract sixth block body with the existing fence regex, assert body length `< 20000` and every competency key from that file appears in body. Integration `PrepBriefTests`: update `Generate_prompt_includes_profile_framework_block` to assert all `dotnet-backend-engineer` current-version competency keys appear in sixth block body and `Assert.True(framework.Length > 6000)` proving the cap raised past 6000 (query all `ProfileCompetencies` keys for version ordered sort order, assert each `Assert.Contains(key, framework)`), plus update current `prep-brief-6` assertions. Keep the malformed-expectations integration test and restore pattern.
- R2: `PracticeDrillService.EvaluateLockedAsync` after rubric/mapped skills query loads drill competency row:
  `db.ProfileCompetencies.AsNoTracking().Where(row => row.CareerProfileVersionId == drill.CareerProfileVersionId && row.Competency.CompetencyKey == drill.CompetencyKey).Select(row => new { row.Competency.Description, row.LevelExpectations }).ToListAsync(ct)` (same tolerant pattern as `AnswerEvaluationService`: `FirstOrDefault`, missing row -> empty); `competencyDescription = guidance?.Description?.Trim() ?? ""`; `levelExpectation = ProfileCompetencyGuidance.ExpectationFor(ProfileCompetencyGuidance.ParseLevelExpectations(guidance?.LevelExpectations), drill.JudgedLevel)`; pass both as trailing args to existing `new EvaluationPromptInput(...)` (behavioral STAR branch unchanged). Prep Brief drills (`CompetencyKey = "prep-brief"`) get no row -> empty. Tests in `PracticeDrillTests`: add interview-drill test asserting AI call `UserContent` contains `Competency description: {expectedDescription}` and `Expected at {drill.JudgedLevel}: {expectedExpectation}` from DB row; add malformed case setting that row `LevelExpectations = "[]"` (valid jsonb, restore original in `finally` via fresh-context `ExecuteUpdateAsync`) asserting evaluation succeeds, stored `PromptVersion` remains `answer-eval-5`, prompt contains `Competency description:` but no `Expected at` line. In `PrepBriefPracticeTests`: assert a generated Prep Brief drill's evaluation call `UserContent` contains neither `Competency description:` nor `Expected at ` and row prompt version `answer-eval-5` (existing test already asserts version; add prompt assertions).
- R3 backend: add records to `src/InterviewCoach.Application/CareerProfiles/CareerProfileViews.cs`:
  `public sealed record RubricAnchorView(string Band, string Description);`
  `public sealed record RubricStudyDimensionView(string Key, string DisplayName, decimal Weight, string EvidenceRequirement, IReadOnlyList<RubricAnchorView> Anchors);`
  `public sealed record CareerProfileRubricStudy(string Key, int Version, string RubricVersion, IReadOnlyList<RubricStudyDimensionView> Dimensions);`
  Add `CareerProfileQueries.GetRubricAsync(string key, CancellationToken)` using `CurrentVersionAsync`; null if absent; parse `version.RubricDefinition` with `JsonDocument.Parse` try/catch `JsonException` -> empty dimensions; non-object root or missing/non-array `dimensions` -> empty; iterate array elements: skip non-object; get `key` trimmed non-blank string else skip; `displayName` trimmed string fallback trimmed key; `weight` `TryGetDecimal` else 0m; `evidenceRequirement` trimmed string else `""`; `anchors` if object iterate fixed bands `["1-2","3-4","5-6","7-8","9-10"]`, if string property non-blank trimmed add `new RubricAnchorView(band, value)` (non-string/null/missing omit); non-object/null/missing anchors -> empty. Return record with profile key, version number, rubric version. Add endpoint in `CareerProfileEndpoints`: `group.MapGet("/{key}/rubric", async (string key, CareerProfileQueries queries, CancellationToken cancellationToken) => await queries.GetRubricAsync(key, cancellationToken) is { } rubric ? Results.Ok(rubric) : NotFound());`. Integration `CareerProfileTests`: add `Rubric_returns_study_guidance_for_every_published_profile` iterating latest files by profile: call endpoint, assert response property names exactly `["dimensions","key","rubricVersion","version"]`, key/version/rubricVersion, dimensions array length/order equals `file.Rubric.Dimensions`, each dimension property names exactly `["anchors","displayName","evidenceRequirement","key","weight"]`, values (`key`, `displayName`, `weight`, `evidenceRequirement`) equal the content file, and anchors derived from the content file's `RubricDimension.Anchors` ordered by fixed bands `["1-2","3-4","5-6","7-8","9-10"]` (assert band order and each band's description equal the content file values, not hardcoded descriptions); assert existing `/competencies` responses still contain none of `HiddenFields` (existing test already covers all keys). Extend existing `Unknown_key_is_404` paths with `/api/v1/career-profiles/no-such-profile/rubric`, `Signed_out_is_401` paths with `/api/v1/career-profiles/ai-engineer/rubric`, and `Non_active_profile_is_404` with rubric path.
- R4 web: add types `RubricAnchorView { band; description }`, `RubricStudyDimensionView { key; displayName; weight; evidenceRequirement; anchors }`, `CareerProfileRubricStudy { key; version; rubricVersion; dimensions }` to `web/src/lib/career-profiles/types.ts`. `/career-profiles` page adds `serverApiJson<CareerProfileRubricStudy>(`/api/v1/career-profiles/${key}/rubric`).catch(() => null)` to the `Promise.all` batch and passes required `rubricStudy` prop to `CareerProfileExplorer`. Component prop adds `rubricStudy: CareerProfileRubricStudy | null`; `renderExplorer` helper default `rubricStudy: null`. In Rubric dimensions card change each `<li>` to `className="flex flex-col gap-2 border-t border-border pt-2 text-sm first:border-t-0 first:pt-0"`, wrapping displayName + weight in inner `<div className="flex items-center justify-between gap-3">`; when `rubricStudy?.dimensions.find(d => d.key === dimension.key)` exists render `<details className="text-xs text-text-secondary"><summary className="min-h-11 cursor-pointer py-1 text-sm font-medium text-primary">Scoring guide for {dimension.displayName}</summary>...` containing `Evidence: {trimmed evidenceRequirement}` `<p>` only when non-blank, and `<ul>` of `{anchor.band}: {anchor.description}` when anchors exist; omit details when both evidence blank and anchors empty; omit guide entirely when rubricStudy null or no matching dimension. Tests: explorer component tests for details/summary/evidence/anchors in API order, blank evidence omitted while anchors render, blank anchors omitted while evidence renders, both empty omits details, null/missing dimension omits guide; keep existing rubric tests green (weights still visible). Page tests: extend `ApiOptions`/`setupApi` to route `/api/v1/career-profiles/{key}/rubric` returning a fixture rubric study keyed by the resolved profile using dimension key `technical_accuracy` (matching `competenciesFor(profile).rubricDimensions[0].key`) with non-blank evidenceRequirement and all five anchors, and add `failRubricStudy?: boolean`; existing page tests get the route automatically; add `renders_selected_profile_scoring_guide` (details/summary/evidence/anchors visible for selected profile) and `tolerates_rubric_study_failure` (map renders weights without scoring guide, no failure).
- R5 docs: `docs/AI_INTEGRATION.md`: `prep-brief-6`; framework cap 20000; update hidden-rubric bullet (`Progress and learning-recommendation APIs ... hidden rubric text ... never returned`) to clarify dedicated study rubric endpoint returns evidence requirements/scoring anchors while progress/recommendation APIs never return raw prompts/model output/directive notes; evaluation bullet notes interview Practice Drill evaluations also receive profile competency description/judged-level expectation while Prep Brief drills receive none. `docs/API_SPEC.md`: §1 convention line 14 reframed as do not return internal prompt text/API keys/provider credentials/hidden rubric instructions except deliberate study rubric endpoint (`GET /career-profiles/{key}/rubric`) returning evidence requirements/scoring anchors; Career Profiles section table/paragraph add `GET /career-profiles/{key}/rubric` shape/behaviour/404; Prep Brief current refs `prep-brief-6`, cap 20000; Practice Drills paragraph line 199 note interview drills receive profile competency description/judged-level expectation (Prep Brief drills none), still `answer-eval-5`. `docs/PRODUCT_SPEC.md` §7 explorer paragraph explicitly reframe hidden blueprint fields (no scenario seeds/question-type mix/plan fields) and mention rubric evidence requirements/scoring anchors returned only by study rubric endpoint and shown in scoring guide disclosures. `docs/SECURITY_PRIVACY.md` only if stale (server-owned rubric is non-sensitive study guidance; consent unchanged). Append `docs/DECISION_LOG.md` D-084 after D-083. `GLOSSARY.md` unchanged.

## Review Focus

1. `prep-brief-6` version propagation, 20000 cap behavior, all-profile fit test, all-18-keys integration assertion.
2. Practice Drill guidance query/fallback, malformed expectations DB restore, Prep Brief drills empty guidance.
3. Rubric study records/query tolerant parsing/anchor order, endpoint auth/404/property shapes, hidden-field contract preserved on `/competencies`.
4. Explorer rubric types/prop/fetch fallback/vertical list markup/details content omission rules and tests.
5. Docs current version/cap/hidden-rubric reframing/practice-drill contract and full gates.

---

### Task 1: Prep Brief framework cap and prompt version

**Covers:** R1

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/PrepBriefs/PrepBriefPrompts.cs`
- Modify: `tests/InterviewCoach.UnitTests/PrepBriefs/PrepBriefPromptsTests.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/PrepBriefs/PrepBriefTests.cs` (and `PrepBriefPracticeTests.cs`/other current-version fixtures only if failing)

- [ ] **Step 1: Update failing tests** per Global Constraints R1: rename/replace cap test to `Framework_block_is_capped_at_20000_characters` with >20000 fixture; add `Framework_block_renders_all_eighteen_competencies`; add `Every_published_profile_framework_fits_under_20000_characters`; update version assertion to `prep-brief-6`; update `PrepBriefTests` all-four `prep-brief-6` assertions and all-competency-keys framework assertion.
- [ ] **Step 2: Implement** constant 20000 and PromptVersion `prep-brief-6` in `PrepBriefPrompts.cs`; update any current-version seeds required by tests.
- [ ] **Step 3: Run** `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~PrepBriefPromptsTests"` and `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PrepBriefTests|FullyQualifiedName~PrepBriefPracticeTests"`.
- [ ] **Step 4: Commit:** `git add src tests && git commit -m "feat(prep-briefs): fit full profile framework in prompt"`.

---

### Task 2: Practice Drill evaluation guidance

**Covers:** R2

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Interviews/PracticeDrillService.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Interviews/PracticeDrillTests.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/PrepBriefs/PrepBriefPracticeTests.cs`

- [ ] **Step 1: Write failing integration tests** per Global Constraints R2 in `PracticeDrillTests` (interview drill guidance lines, malformed expectations restore in finally) and `PrepBriefPracticeTests` (prompt omits guidance lines).
- [ ] **Step 2: Implement** query + helper usage + trailing `EvaluationPromptInput` args in `PracticeDrillService.EvaluateLockedAsync`.
- [ ] **Step 3: Run** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PracticeDrillTests|FullyQualifiedName~PrepBriefPracticeTests"`.
- [ ] **Step 4: Commit:** `git add src tests && git commit -m "feat(practice-drills): ground drill evaluation in profile guidance"`.

---

### Task 3: Rubric study endpoint

**Covers:** R3

**Files:**
- Modify: `src/InterviewCoach.Application/CareerProfiles/CareerProfileViews.cs`
- Modify: `src/InterviewCoach.Infrastructure/CareerProfiles/CareerProfileQueries.cs`
- Modify: `src/InterviewCoach.Api/Endpoints/CareerProfileEndpoints.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Endpoints/CareerProfileTests.cs`

- [ ] **Step 1: Write failing integration tests** per Global Constraints R3: all-profile rubric shape/content/band order; unknown/retired/signed-out route cases; competency hidden-field test remains.
- [ ] **Step 2: Implement** records, `GetRubricAsync` tolerant parsing, endpoint route.
- [ ] **Step 3: Run** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~CareerProfileTests"`.
- [ ] **Step 4: Commit:** `git add src tests && git commit -m "feat(career-profiles): expose rubric study guidance endpoint"`.

---

### Task 4: Explorer scoring guide, docs and full gates

**Covers:** R4, R5

**Files:**
- Modify: `web/src/lib/career-profiles/types.ts`
- Modify: `web/src/components/career-profiles/career-profile-explorer.tsx`
- Modify: `web/src/components/career-profiles/career-profile-explorer.test.tsx`
- Modify: `web/src/app/(app)/career-profiles/page.tsx`
- Modify: `web/src/app/(app)/career-profiles/career-profiles-page.test.tsx`
- Modify: `docs/AI_INTEGRATION.md`, `docs/API_SPEC.md`, `docs/PRODUCT_SPEC.md`, `docs/DECISION_LOG.md` (and `docs/SECURITY_PRIVACY.md` only if stale)

- [ ] **Step 1: Write failing web tests** per Global Constraints R4 (component scoring guide cases, page fixture route/success/failure).
- [ ] **Step 2: Implement** types, page fetch/prop, component details rendering.
- [ ] **Step 3: Update docs** per Global Constraints R5; verify `rg -n "prep-brief-5|6000|hidden rubric" src docs/*.md` current references reflect `prep-brief-6`, 20000, and reframed hidden-rubric wording (historical decision rows/plans excluded/kept).
- [ ] **Step 4: Run web tests** `npx vitest run src/components/career-profiles/career-profile-explorer.test.tsx "src/app/(app)/career-profiles/career-profiles-page.test.tsx"` from `web/`.
- [ ] **Step 5: Run full gates** from `web/`: `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`; from root: `dotnet test -v:q`. All must pass (report existing 4 skipped tests as skips).
- [ ] **Step 6: Commit:** `git add web/src && git commit -m "feat(career-profiles): add rubric scoring guide to explorer"` then `git add docs && git commit -m "docs(career-profiles): document rubric study guide and full framework"`.
