# Rubric-Band Score Explainer Implementation Plan

**Aligned-to:** _pending_

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to work through this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first - it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Explain scored rubric dimensions with the exact band anchor and next-band guidance from the profile/rubric version that produced the score: additive `?version=` rubric read, additive Practice Drill `profileVersionNumber`, one shared client score-band helper and presentational explainer, wired into report, Progress and Practice Drill without changing scores, mastery, Proficiency, scheduling, AI or persistence.

**Architecture:** `CareerProfileQueries` resolves either the current published version or an explicit published version of the active profile through one shared helper (also used by competencies); the existing rubric study query projects tolerant anchors. `PracticeDrillView` adds its version row's `profileVersionNumber`. Web adds pure `explainRubricBand` plus `RubricBandExplainer`; report/practice pages (and InterviewRoom prop pass-through) load the exact-version rubric best-effort; Progress loads the versioned rubric and only renders anchors when `rubric.rubricVersion === overview.latest?.rubricVersion`.

**Tech Stack:** .NET 10 Minimal APIs, EF Core 10 read-only queries, xUnit v3 integration tests; Next.js App Router server pages, React client components, TypeScript, Vitest + React Testing Library.

**Spec:** `docs/superpowers/specs/2026-12-22-rubric-band-explainer-design.md`
**Branch:** feat/learning-top-10-round-2 (from main) - final review MERGE_BASE: `git merge-base main HEAD` (if `origin/main` exists and `main` is behind it, use `origin/main`).

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says - append or strike, confirmed with the user - and commit as `spec(rubric-band-explainer): rulings reconciled - <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with full "Rulings I made" list in commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- No AI attribution/tool names in commits/code/comments; no workflow/plan/AC/spec references in code comments or test names; imperative commit subjects <=72 chars; never push/deploy/merge.
- Commands: from root `dotnet test -v:q`, `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~CareerProfileTests|FullyQualifiedName~PracticeDrillTests"`; from `web/` `npx vitest run <paths>`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`, Playwright `npx playwright test <spec>` (full e2e may need `RateLimiting__Fallback__PermitLimit=100000` per handoff). Never weaken tests or suppress analyzer warnings.
- No schema/migration/new persisted data/AI call/prompt/consent/budget/mastery/Proficiency/review-scheduling/Prep Brief change; no new npm/NuGet package.
- REQUIRES-HUMAN files: `src/InterviewCoach.Infrastructure/CareerProfiles/CareerProfileQueries.cs`, `src/InterviewCoach.Api/Endpoints/CareerProfileEndpoints.cs`, `src/InterviewCoach.Application/Interviews/PracticeDrillContracts.cs`, `src/InterviewCoach.Infrastructure/Interviews/PracticeDrillService.cs`, `web/src/lib/interviews/rubric-band.ts`, `web/src/components/rubric/rubric-band-explainer.tsx`, `web/src/components/interviews/report-view.tsx`, `web/src/components/interviews/interview-room.tsx`, `web/src/app/(app)/interviews/[id]/page.tsx`, `web/src/components/practice/practice-drill-room.tsx`, `web/src/app/(app)/practice/[id]/page.tsx`, `web/src/app/(app)/progress/page.tsx`, `web/src/lib/practice/types.ts`, and their tests.
- Existing behavior preserved: `GET /career-profiles/{key}/rubric` without `version` unchanged; `/competencies?version=` unchanged; rubric band order `1-2, 3-4, 5-6, 7-8, 9-10`; malformed rubric JSON -> empty dimensions with 200; missing/malformed anchors omitted; no scores/evidence/`scoreBand`/links/print/disclosure changes.

## Review Focus

- Version resolution: `?version=` accepts only active-profile published versions (current or historical), unknown/unpublished/inactive -> 404 `CAREER_PROFILE_NOT_FOUND`, non-integer -> 400, omitted unchanged; malformed anchors/JSON still tolerant.
- Score-band boundaries: `7` -> current `7-8`/next `9-10`, `6.5` -> `5-6`/`7-8`, `10` -> `9-10`/null, `0` -> null/`1-2`, malformed/duplicate anchors ignored, absent rubric empty.
- Historical accuracy: report page requests `?version=${interview.profileVersionNumber}` best-effort; Progress requests `?version=${overview.profileVersionNumber}` and hides explainers when `rubric.rubricVersion !== overview.latest?.rubricVersion`; practice page requests `?version=${drill.profileVersionNumber}` best-effort.
- Rendering: exact copy `Band {band}: {description}` and `To reach band {band}: {description}`, null when no anchors/current+next, no interactive elements, language table renders in both responsive evidence cells, unassessed dimensions show no explainer.
- No side effects: no writes, no score/delta/mastery/evidence changes; existing tests keep original assertions and full gates pass.

---

### Task 1: Version-aware rubric query and endpoint

**Covers:** R1, R2

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/CareerProfiles/CareerProfileQueries.cs`
- Modify: `src/InterviewCoach.Api/Endpoints/CareerProfileEndpoints.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Endpoints/CareerProfileTests.cs`

- [ ] **Step 1: Add failing integration assertions** in `tests/InterviewCoach.IntegrationTests/Endpoints/CareerProfileTests.cs` near `Rubric_returns_study_guidance_for_every_published_profile`:
  - Add a test `Rubric_supports_optional_published_version_and_reports_missing_versions` that (using the same seeded profile/version fixture pattern as the existing competency `?version=` tests) requests `/api/v1/career-profiles/{key}/rubric?version={olderPublishedVersion}` and asserts `200`, response `version` = that older version, `rubricVersion` and anchors/dimensions equal that version's stored rubric (when fixtures seed distinct versions; else assert the current version works with `?version=`); requests `?version=999` and an unpublished/unknown/inactive-profile version and asserts `404` with body `code == "CAREER_PROFILE_NOT_FOUND"` and detail `"Career Profile not found."`; requests `?version=abc` and asserts `400`; asserts signed-out `GET` returns `401`; and asserts omitted `?version=` still matches the existing current-version rubric response shape.
  - Keep the existing rubric/competency tests unchanged.
- [ ] **Step 2: Run failing integration filter** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~CareerProfileTests"` and confirm the new test fails because the endpoint ignores/rejects the version query.
- [ ] **Step 3: Implement** in `CareerProfileQueries.cs`:
  - Add `private async Task<CareerProfileVersion?> ResolvePublishedVersionAsync(string key, int? versionNumber, CancellationToken cancellationToken)`: when `versionNumber is null` return `await CurrentVersionAsync(key, cancellationToken)`; otherwise query `db.CareerProfileVersions.AsNoTracking().Include(version => version.CareerProfile).FirstOrDefaultAsync(version => version.CareerProfile.ProfileKey == key && version.CareerProfile.LifecycleStatus == "active" && version.VersionNumber == versionNumber.Value && version.Status == "published", cancellationToken)`.
  - Change `GetCompetenciesAsync(string key, int? versionNumber, CancellationToken cancellationToken)` to call `ResolvePublishedVersionAsync(key, versionNumber, cancellationToken)` (same result as its current branch).
  - Change `GetRubricAsync(string key, int? versionNumber, CancellationToken cancellationToken)` signature and use `ResolvePublishedVersionAsync(key, versionNumber, cancellationToken)`; keep the existing tolerant JSON projection (anchors ordered by `RubricAnchorBands`, trimmed non-empty descriptions, fallbacks, `JsonException` -> empty dimensions).
  - In `CareerProfileEndpoints.cs` add `int? version` to the `/rubric` handler parameters before `queries` and pass `await queries.GetRubricAsync(key, version, cancellationToken)`.
- [ ] **Step 4: Run tests** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~CareerProfileTests"` (all pass) and `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~CareerProfile"` if present.
- [ ] **Step 5: Commit** `git add src/InterviewCoach.Infrastructure/CareerProfiles/CareerProfileQueries.cs src/InterviewCoach.Api/Endpoints/CareerProfileEndpoints.cs tests/InterviewCoach.IntegrationTests/Endpoints/CareerProfileTests.cs && git commit -m "feat(rubric): support versioned rubric read"`.

---

### Task 2: Practice Drill view profile version

**Covers:** R3

**Files:**
- Modify: `src/InterviewCoach.Application/Interviews/PracticeDrillContracts.cs`
- Modify: `src/InterviewCoach.Infrastructure/Interviews/PracticeDrillService.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Interviews/PracticeDrillTests.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/PrepBriefs/PrepBriefPracticeTests.cs`
- Modify: `web/src/lib/practice/types.ts`
- Modify: existing web practice fixtures that construct `PracticeDrillView` (`web/src/components/practice/practice-drill-room.test.tsx`, `web/src/app/(app)/practice/practice-page.test.tsx`; confirm with `rg -l "PracticeDrillView" web/src` and fix any remaining fixture reported by `npx tsc --noEmit`)

- [ ] **Step 1: Extend the integration tests**:
  - In `tests/InterviewCoach.IntegrationTests/Interviews/PracticeDrillTests.cs`, in the existing create/read drill test(s), assert `profileVersionNumber` equals the source interview's/profile version's version number for an interview-sourced drill, and assert the field exists in the read response JSON.
  - In `tests/InterviewCoach.IntegrationTests/PrepBriefs/PrepBriefPracticeTests.cs`, assert `profileVersionNumber` in `Create_from_prep_brief_question_returns_ready_snapshot_without_ai_or_side_effects` equals the resolved profile version (existing fixture version) and in the "Version Two" resolved-version test equals `2`.
- [ ] **Step 2: Run the focused tests** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PracticeDrillTests|FullyQualifiedName~PrepBriefPracticeTests"` and confirm failure/missing JSON property.
- [ ] **Step 3: Implement**:
  - Add `int ProfileVersionNumber` to `PracticeDrillView` immediately after `string CareerProfileDisplayName` in `src/InterviewCoach.Application/Interviews/PracticeDrillContracts.cs`.
  - In `PracticeDrillService.ViewAsync`, replace the display-name-only `CareerProfileVersions` query with a projection selecting `DisplayName` and `VersionNumber` for `row.Id == drill.CareerProfileVersionId`; set `careerProfileDisplayName` and `profileVersionNumber` (default `0` if no row). Pass `profileVersionNumber` in the `PracticeDrillView` constructor argument position matching the contract.
  - Add `profileVersionNumber: number` to `web/src/lib/practice/types.ts` after `careerProfileDisplayName`, and add the field to the `PracticeDrillView` fixtures in `practice-drill-room.test.tsx` and `practice-page.test.tsx` (use the profile version matching each fixture, e.g. `2`). Fix any further fixture reported by `npx tsc --noEmit`.
- [ ] **Step 4: Run tests**: `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PracticeDrillTests|FullyQualifiedName~PrepBriefPracticeTests"` and from `web/` `npx tsc --noEmit` (fix every missing fixture field).
- [ ] **Step 5: Commit** `git add src/InterviewCoach.Application/Interviews/PracticeDrillContracts.cs src/InterviewCoach.Infrastructure/Interviews/PracticeDrillService.cs tests/InterviewCoach.IntegrationTests/Interviews/PracticeDrillTests.cs tests/InterviewCoach.IntegrationTests/PrepBriefs/PrepBriefPracticeTests.cs web/src/lib/practice/types.ts web/src/components/practice/practice-drill-room.test.tsx "web/src/app/(app)/practice/practice-page.test.tsx"` (plus any other fixture reported by tsc) `&& git commit -m "feat(practice): expose drill profile version"`.

---

### Task 3: Shared rubric score-band helper and explainer component

**Covers:** R4, R5

**Files:**
- Add: `web/src/lib/interviews/rubric-band.ts`
- Add: `web/src/components/rubric/rubric-band-explainer.tsx`
- Add: `web/src/lib/interviews/rubric-band.test.ts`
- Add: `web/src/components/rubric/rubric-band-explainer.test.tsx`

- [ ] **Step 1: Write failing tests**:
  - `rubric-band.test.ts`: use `CareerProfileRubricStudy` fixture with dimensions key `technical_accuracy` and anchors `[{ band: "1-2", description: "Basic." }, { band: "3-4", description: "Developing." }, { band: "5-6", description: "Solid." }, { band: "7-8", description: "Strong." }, { band: "9-10", description: "Exceptional." }]`. Assert: score `7` -> current `{band:"7-8", description:"Strong."}`, next `{band:"9-10", description:"Exceptional."}`; `6.5` -> current `5-6`, next `7-8`; `10` -> current `9-10`, next null; `0` -> current null, next `1-2`; `4` -> current `3-4`, next `5-6`; `2.9` -> current `1-2`, next `3-4`; null/undefined/NaN/Infinity/-0.1/10.1 -> both null; unknown dimensionKey, null/undefined rubric, `dimensions: []` -> both null; anchors `[]` -> both null; malformed bands (`"abc"`, `"10-2"`, `"7-8"` with blank description) ignored; duplicate band keeps first valid occurrence; non-standard valid bands (`"8-9"` before `"1-3"`) sort by low ascending (trim band/description in output); runtime-malformed shapes (`dimensions` non-array/null, a `null` dimension entry, null anchor entries/non-string band/description) return empty/ignore without throwing.
  - `rubric-band-explainer.test.tsx`: render component with rubric fixture: current+next shows exact texts `Band 5-6: Solid.` and `To reach band 7-8: Strong.` inside `section[aria-label="Rubric guidance for Technical accuracy"]`; top band shows only `Band 9-10: Exceptional.` and no `To reach band`; score 0 shows only `To reach band 1-2: Basic.`; null rubric or missing dimension renders empty container (`container.querySelector("section") === null`).
- [ ] **Step 2: Run failing tests** `cd web && npx vitest run src/lib/interviews/rubric-band.test.ts src/components/rubric/rubric-band-explainer.test.tsx`.
- [ ] **Step 3: Implement helper** `web/src/lib/interviews/rubric-band.ts`:
  - Import `type { CareerProfileRubricStudy } from "@/lib/career-profiles/types"`.
  - Export `type RubricBandAnchor = { band: string; description: string }`, `type RubricBandExplanation = { current: RubricBandAnchor | null; next: RubricBandAnchor | null }`, and `explainRubricBand(rubric: Pick<CareerProfileRubricStudy, "dimensions"> | null | undefined, dimensionKey: string, score: number | null | undefined): RubricBandExplanation`.
  - Validation/algorithm exactly per R4: guard runtime-malformed input first (`if (!rubric || !Array.isArray(rubric.dimensions)) return empty`, find only non-null dimension objects with `dimension.key === dimensionKey`, treat missing/non-array anchors as empty, skip null/non-object anchor entries or non-string band/description fields); score must be finite number `0 <= score <= 10`; parse trimmed `band` with `/^(\d+(?:\.\d+)?)-(\d+(?:\.\d+)?)$/`, require finite parsed `low <= high` and non-empty trimmed description; ignore duplicates/malformed; sort ascending by `low` then original index; current = last anchor with `low <= score`; if none current null and next = first; else next = following anchor or null; no valid anchors -> both null.
- [ ] **Step 4: Implement component** `web/src/components/rubric/rubric-band-explainer.tsx`: no `"use client"` needed; import helper; props `{ rubric: Pick<CareerProfileRubricStudy, "dimensions"> | null | undefined; dimensionKey: string; displayName: string; score: number | null | undefined }`; compute explanation; return `null` when both null; otherwise `<section aria-label={\`Rubric guidance for ${displayName}\`} className="flex flex-col gap-1 text-xs leading-relaxed text-text-secondary">` with paragraphs `Band {current.band}: {current.description}` and `To reach band {next.band}: {next.description}` (plain text, no links/buttons).
- [ ] **Step 5: Run tests** `cd web && npx vitest run src/lib/interviews/rubric-band.test.ts src/components/rubric/rubric-band-explainer.test.tsx`.
- [ ] **Step 6: Commit** `git add web/src/lib/interviews/rubric-band.ts web/src/components/rubric/rubric-band-explainer.tsx web/src/lib/interviews/rubric-band.test.ts web/src/components/rubric/rubric-band-explainer.test.tsx && git commit -m "feat(rubric): add score band explainer helper"`.

---

### Task 4: Report integration (exact rubric version)

**Covers:** R6

**Files:**
- Modify: `web/src/app/(app)/interviews/[id]/page.tsx`
- Modify: `web/src/components/interviews/interview-room.tsx`
- Modify: `web/src/components/interviews/report-view.tsx`
- Modify: `web/src/components/interviews/interview-page.test.tsx`
- Modify: `web/src/components/interviews/interview-room.test.tsx`
- Modify: `web/src/components/interviews/report-view.test.tsx`

- [ ] **Step 1: Write failing assertions**:
  - `interview-page.test.tsx`: extend the `InterviewRoom` mock props to capture `rubric` (e.g. `data-rubric`) and add rubric handling to the strict `serverApiJsonMock` for the ended-interview tests: `"/api/v1/career-profiles/${key}/rubric?version=${interview.profileVersionNumber}"` returns a `CareerProfileRubricStudy` fixture (or add `failRubric` option throwing to prove fallback). Add an ended-interview assertion that the mock was called with the exact versioned URL and `data-rubric` is populated; add/adapt a failure case (`failRubric: true`) asserting the report page still renders the room with `data-rubric` null/empty. Keep ready/active tests succeeding with no rubric fetch (fetch only for ended interview as part of existing ended-interview `Promise.all`/after transcript load).
  - `interview-room.test.tsx`: verify `InterviewRoom` accepts/passes `rubric` to `ReportView` (render ended state with a rubric fixture and assert explainer text, or assert `ReportView` receives prop via existing mocked children setup as the file allows).
  - `report-view.test.tsx`: extend `renderReport` options with `rubric?: CareerProfileRubricStudy | null` and add: technical dimension with score `7` and rubric anchors shows `Band 7-8: ...` and `To reach band 9-10: ...` (`section[aria-label="Rubric guidance for Technical accuracy"]`); per-question dimension row with score 7 shows its explainer; language-dimension table (dimension key/displayName containing `communication`/`grammar`) shows the explainer in both responsive cell copies (assert count 2 in DOM); unassessed dimension shows no explainer; `rubric={null}`/omitted renders existing report unchanged with zero rubric sections; existing print/score/evidence/disclosure tests unchanged.
- [ ] **Step 2: Run failing tests** `cd web && npx vitest run src/components/interviews/report-view.test.tsx src/components/interviews/interview-room.test.tsx src/components/interviews/interview-page.test.tsx`.
- [ ] **Step 3: Implement page fetch**: in `web/src/app/(app)/interviews/[id]/page.tsx`, add `let rubric: CareerProfileRubricStudy | null = null;` and `import type { CareerProfileRubricStudy } from "@/lib/career-profiles/types";`. In the ended-interview branch add `serverApiJson<CareerProfileRubricStudy>(\`/api/v1/career-profiles/${encodeURIComponent(interview.careerProfileKey)}/rubric?version=${interview.profileVersionNumber}\`).catch(() => null)` to the existing ended-interview `Promise.all`, assign `rubric`, and pass `rubric={rubric}` to `<InterviewRoom>`. (Auth/NotReady still flow to the outer catch for the main interview/transcript fetches; the rubric fetch is explicitly best-effort `.catch(() => null)` so any failure yields null.)
- [ ] **Step 4: Implement prop threading**: `InterviewRoom` props add optional `rubric?: CareerProfileRubricStudy | null` (import type) and pass `rubric={rubric}` to `<ReportView>`. `ReportView` props add optional `rubric?: CareerProfileRubricStudy | null` and import `RubricBandExplainer`. Render:
  - In `#report-dimensions` technical dimension row after the evidence paragraph: `{dimension.assessed && dimension.score !== null && <RubricBandExplainer rubric={rubric} dimensionKey={dimension.key} displayName={dimension.displayName} score={dimension.score} />}`.
  - In `#report-language` each dimension's desktop evidence `<td>` and `md:hidden` secondary evidence `<td>`: append the same explainer conditionally with that dimension's key/displayName/score.
  - In each per-question evaluation dimension `<li>` after the evidence paragraph: same conditional using `evaluation.dimensions` dimension key/displayName/score.
- [ ] **Step 5: Run tests** `cd web && npx vitest run src/components/interviews/report-view.test.tsx src/components/interviews/interview-room.test.tsx src/components/interviews/interview-page.test.tsx` and `npx tsc --noEmit`.
- [ ] **Step 6: Commit** `git add web/src/app/\(app\)/interviews/\[id\]/page.tsx web/src/components/interviews/interview-room.tsx web/src/components/interviews/report-view.tsx web/src/components/interviews/interview-page.test.tsx web/src/components/interviews/interview-room.test.tsx web/src/components/interviews/report-view.test.tsx && git commit -m "feat(report): explain rubric bands from exact version"`.

---

### Task 5: Progress integration with rubric-version gate

**Covers:** R7

**Files:**
- Modify: `web/src/app/(app)/progress/page.tsx`
- Modify: `web/src/app/(app)/progress/progress-page.test.tsx`

- [ ] **Step 1: Write failing page tests** in `progress-page.test.tsx`:
  - Update the `serverApiJson` mock handling used by tests that render dimension breakdown to answer `/api/v1/career-profiles/{selectedKey}/rubric?version=${overview.profileVersionNumber}` with a rubric fixture whose `rubricVersion` matches `overview.latest.rubricVersion` (use the existing dimension keys in the overview fixture or add keys matching the rubric fixture). Add assertion that the versioned URL was fetched and the breakdown displays `Band ...` / `To reach band ...` for the dimension row.
  - Add a mismatch case: rubric response has `rubricVersion: "old"` while `overview.latest.rubricVersion` is `"1"` (dimensions non-empty) -> no `Rubric guidance` section/`Band ` text renders and scores remain.
  - Add rubric fetch failure case (`.catch`/null) -> page renders scores normally with no rubric guidance; auth/not-ready tests keep redirect/connecting behavior.
- [ ] **Step 2: Run failing tests** `cd web && npx vitest run "src/app/(app)/progress/progress-page.test.tsx"`.
- [ ] **Step 3: Implement**: in `progress/page.tsx`, add `let rubric: CareerProfileRubricStudy | null = null;` and import type; after the existing overview/skills load inside the `try` (when `selected`/`overview` exist) fetch `serverApiJson<CareerProfileRubricStudy>(\`/api/v1/career-profiles/${encodeURIComponent(selected.key)}/rubric?version=${overview.profileVersionNumber}\`).catch(() => null)`; compute `const showRubric = rubric !== null && overview.latest !== null && rubric.rubricVersion === overview.latest.rubricVersion;` (or equivalent null check). In the `Dimension breakdown` row, after `<ScoreBar value={dimension.score} />`, conditionally render `<RubricBandExplainer rubric={showRubric ? rubric : null} dimensionKey={dimension.key} displayName={dimension.displayName} score={dimension.score} />` (imports from `@/components/rubric/rubric-band-explainer`, `@/lib/career-profiles/types`).
- [ ] **Step 4: Run tests** `cd web && npx vitest run "src/app/(app)/progress/progress-page.test.tsx"` and `npx tsc --noEmit`.
- [ ] **Step 5: Commit** `git add "web/src/app/(app)/progress/page.tsx" "web/src/app/(app)/progress/progress-page.test.tsx" && git commit -m "feat(progress): explain rubric bands on dimension breakdown"`.

---

### Task 6: Practice Drill integration

**Covers:** R8

**Files:**
- Modify: `web/src/app/(app)/practice/[id]/page.tsx`
- Modify: `web/src/components/practice/practice-drill-room.tsx`
- Modify: `web/src/app/(app)/practice/practice-page.test.tsx`
- Modify: `web/src/components/practice/practice-drill-room.test.tsx`

- [ ] **Step 1: Write failing tests**:
  - `practice-drill-room.test.tsx`: extend the drill fixture(s) with a `rubric` prop helper; render `PracticeDrillRoom` with optional `rubric` fixture (dimensions `technical_accuracy` score 8 anchors etc.). Assert in `comparedDrill` before/after view: rubric guidance appears for new dimension `technical_accuracy` (`Band 7-8...`/`To reach band 9-10...`) using new score 8, appears for `depth_of_knowledge` score 4, does not appear for unassessed `leadership` or for `delivery` (only in original); in standalone evaluated drill without original, each assessed dimension row shows its explainer and unassessed shows none; rendering without `rubric` prop/`rubric={null}` keeps all existing content and adds no rubric sections; existing tests keep their assertions.
  - `practice-page.test.tsx`: update `serverApiJsonMock` to a path-based implementation (or add rubric responses to every case) so `/api/v1/practice-drills/{id}` returns the drill and `/api/v1/career-profiles/{key}/rubric?version=${drill.profileVersionNumber}` returns rubric fixture/null. Assert the versioned rubric URL is requested and the room shows guidance; assert a failing rubric fetch still renders the drill room (fallback null); keep redirect/not-ready/404/remount tests passing with updated mocks.
- [ ] **Step 2: Run failing tests** `cd web && npx vitest run src/components/practice/practice-drill-room.test.tsx "src/app/(app)/practice/practice-page.test.tsx"`.
- [ ] **Step 3: Implement page**: in `web/src/app/(app)/practice/[id]/page.tsx` after `drill = await serverApiJson<PracticeDrillView>(...)` inside the `try`, add `const rubric = await serverApiJson<CareerProfileRubricStudy>(\`/api/v1/career-profiles/${encodeURIComponent(drill.careerProfileKey)}/rubric?version=${drill.profileVersionNumber}\`).catch(() => null);` (import `CareerProfileRubricStudy`), and render `<PracticeDrillRoom key={drill.id} initialDrill={drill} rubric={rubric} />`.
- [ ] **Step 4: Implement room**: `PracticeDrillRoom` props add optional `rubric?: CareerProfileRubricStudy | null` (default absent). Import `RubricBandExplainer`. In `Before and after` comparison `<li>` after the metrics line (or inside it below), render the explainer for `next` when `next?.assessed && next.score !== null`, using `next.key`, `next.displayName`, `next.score` (once per row; none when next missing/unassessed). In the standalone `Dimension scores` `<li>` after evidence text, render the explainer when `dimension.assessed && dimension.score !== null`.
- [ ] **Step 5: Run tests** `cd web && npx vitest run src/components/practice/practice-drill-room.test.tsx "src/app/(app)/practice/practice-page.test.tsx"` and `npx tsc --noEmit`.
- [ ] **Step 6: Commit** `git add "web/src/app/(app)/practice/[id]/page.tsx" web/src/components/practice/practice-drill-room.tsx "web/src/app/(app)/practice/practice-page.test.tsx" web/src/components/practice/practice-drill-room.test.tsx && git commit -m "feat(practice): explain rubric bands on drill scores"`.

---

### Task 7: Documentation, decision log, handoff row and full gates

**Covers:** R10

**Files:**
- Modify: `docs/API_SPEC.md`
- Modify: `docs/DESIGN_SYSTEM.md`
- Modify: `docs/DECISION_LOG.md`
- Modify: `docs/ROADMAP.md`
- Modify: `docs/HANDOFF_TOP_10_LEARNING_FEATURES_ROUND_2.md`

- [ ] **Step 1: Update docs**:
  - `docs/API_SPEC.md`: change the `GET /career-profiles/{profileKey}/rubric` route row/description to note optional `?version={n}` for a published historical version of the active profile (unknown/inactive/unpublished -> 404 `CAREER_PROFILE_NOT_FOUND`, non-integer -> 400, omitted = current published version unchanged, same response shape/tolerant anchors); add `profileVersionNumber` to the `PracticeDrillView` documentation in the practice drill section (near the existing `PracticeDrillView`/`careerProfileDisplayName` docs). Note no score/mastery/AI change.
  - `docs/DESIGN_SYSTEM.md`: add the report/Progress/Practice Drill rubric-band guidance wording (`Band {band}: {description}` / `To reach band {band}: {description}`, muted small text `text-xs text-text-secondary`, presentational section `aria-label="Rubric guidance for {dimension}"`, non-interactive, text labels not colour-only, print-visible, absent data renders nothing; Progress shows only when cohort rubric version matches).
  - `docs/DECISION_LOG.md`: append row `| D-108 | Rubric-band score explainer | ... |` after D-107 summarizing additive `?version=` rubric read, additive `PracticeDrillView.ProfileVersionNumber`, shared `explainRubricBand`/`RubricBandExplainer`, exact-version report/practice fetches, Progress `rubricVersion === latest.rubricVersion` gate, no score/mastery/Proficiency/AI/consent/schema/persistence change, REQUIRES-HUMAN files; bump header to `**Version:** 2.18.0 | **Date:** 22 December 2026`.
  - `docs/ROADMAP.md`: add `## Phase 20 - Rubric-band score explainer (Done)` after Phase 19 and before `## Later (not MVP)` with checked bullets for versioned rubric read, shared explainer on report/Progress/Practice Drill, tests and docs.
  - `docs/HANDOFF_TOP_10_LEARNING_FEATURES_ROUND_2.md`: add a `## 9. Delivery status (Round 2)` section with the table header `| Order | # | Feature | Status | Spec / Plan | Commits | Review + gates |` and the row for this feature filled with real values, no literal placeholders: Spec / Plan cell `docs/superpowers/specs/2026-12-22-rubric-band-explainer-design.md (2 rounds, 0/0) • docs/superpowers/plans/2026-12-22-rubric-band-explainer.md (<actual plan round count/ext>/3, 0/0)`, Commits cell actual short hashes for Tasks 1–7 (obtained after the docs commit with a follow-up `docs:` commit or by listing implemented task hashes plus a placeholder-free docs note), Review + gates cell actual code review result and applied test commands/counts (leave sibling feature rows to be added by later features). Record the real verification results, never invented numbers.
- [ ] **Step 2: Run full gates**:
  - Root: `dotnet test -v:q`.
  - `web/`: `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`.
  - Confirm `git log --stat main..HEAD` contains no migration files and `rg -n "rubric\?version" web/src` matches only expected report/progress/practice fetches; `rg -n "INSERT|UPDATE|DELETE" src/InterviewCoach.Infrastructure/CareerProfiles/CareerProfileQueries.cs src/InterviewCoach.Infrastructure/Interviews/PracticeDrillService.cs` shows no new write statements.
  - Optionally run relevant Playwright specs if the environment stack is up; otherwise note the pre-existing rate-limit caveat.
- [ ] **Step 3: Commit** `git add docs/API_SPEC.md docs/DESIGN_SYSTEM.md docs/DECISION_LOG.md docs/ROADMAP.md docs/HANDOFF_TOP_10_LEARNING_FEATURES_ROUND_2.md && git commit -m "docs(rubric): document rubric band explainer"` (amend only the handoff row commit hash if needed via a follow-up `docs:` commit; never `--amend`).
