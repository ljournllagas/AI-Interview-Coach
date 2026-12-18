# Adaptive Learning Loop and Depth Parity Implementation Plan

**Aligned-to:** _pending_

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to work through this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first - it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Implement real text `ai_assessed` level progression, Prep Brief drill framework grounding, per-competency practice links, snapshot study guidance, optional non-core question types, and six v3 depth files with EM mix cleanup.

**Architecture:** Deterministic `EvaluationLevelProgression` helper used by `AnswerEvaluationService`; Prep Brief drill fallback framework summary in `PracticeDrillService`; UI links in explorer; `?version=` on competencies query/endpoint and page fetch; content schema/validator relax optional question types; six immutable v3 JSON files with one added competency each and EM 3-key mix.

**Tech Stack:** .NET 10 Minimal APIs, EF Core 10, xUnit v3 + Testcontainers, Next.js/TypeScript/Vitest.

**Spec:** `docs/superpowers/specs/2026-12-18-adaptive-loop-depth-parity-design.md`
**Branch:** phase-6-career-profile-learning (from main) - final review MERGE_BASE: `git merge-base main HEAD` (if `origin/main` exists and `main` is behind it, use `origin/main`).

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says - append or strike, confirmed with the user - and commit as `spec(adaptive-loop-depth): rulings reconciled - <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with full "Rulings I made" list in commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- No AI attribution/tool names in commits/code/comments; no workflow/plan/AC references in code/comments/test names; imperative commit subjects <=72 chars; never push/deploy. Web commands from `web/`: `npx vitest run <paths>`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`; root `dotnet test -v:q`.
- R1: add `EvaluationLevelProgression` static helper at `src/InterviewCoach.Infrastructure/Interviews/EvaluationLevelProgression.cs`, namespace `InterviewCoach.Infrastructure.Interviews`, with `Next(string currentLevel, decimal? averageScore)` (non-canonical/blank level -> `mid`; levels junior/mid/senior/architect; `>= 8m` up, `<= 4m` down, null/other stay; clamp) and `AverageAssessedScore(string? scoresJson)` (returns null for null/blank/malformed JSON, null/missing `dimensions`, or no entries; parse `EvaluationScores.Dimensions`, skip null dimensions, average `Score` where `Assessed && Score is not null`, return null when no numeric scores; catch `JsonException`). In `AnswerEvaluationService.EvaluateAsync`, replace fixed `mid` for `ai_assessed` only when `interview.Channel == InterviewChannels.Text`: load latest prior `AnswerEvaluation` for same `interview.Id` where related turn `Sequence < turn.Sequence` ordered sequence desc; if none judgedLevel = `mid`; else `var average = EvaluationLevelProgression.AverageAssessedScore(prior.Scores); judgedLevel = average is null ? prior.JudgedLevel : EvaluationLevelProgression.Next(prior.JudgedLevel, average)`. Voice `ai_assessed` stays `mid`. Add unit tests for `Next` edges and `AverageAssessedScore` tolerant cases (malformed JSON, null/non-assessed/null-score dimensions, no scores); integration test in `EvaluationTests` seeds prior evaluation high/low for text interview and asserts next stored `JudgedLevel` steps, plus voice/interview-channel stays mid.
- R2: `PracticeDrillService.EvaluateLockedAsync` only for `drill.SourcePrepBriefId is not null || drill.CompetencyKey == "prep-brief"` when competency guidance row missing/null: load `ProfileCompetencies.AsNoTracking().Where(row => row.CareerProfileVersionId == drill.CareerProfileVersionId).OrderBy(row => row.SortOrder).Select(row => new { row.Competency.DisplayName, row.Competency.Description }).ToListAsync(ct)`, build `string.Join("; ", rows.Where(non-blank).Select(r => $"{r.DisplayName.Trim()}: {r.Description.Trim()}"))`, trim, then truncate locally to 1000 chars as `value.Length <= 1000 ? value : value[..999] + "."` (no existing helper in service), `levelExpectation` stays empty. Interview drills unchanged (including unmapped key -> empty). Update `PrepBriefPracticeTests` assertions at lines ~411-412 to require `Competency description:` plus the first competency displayName/description from `SortOrder` (within first 1000 chars; summary is truncated) and no `Expected at`; keep interview drill unmapped/empty behavior tests green.
- R3: `CareerProfileExplorer`: use existing `profileQuery`/`levelQuery` values to build `href={`/interviews/new?${profileQuery}&${levelQuery}&mode=learning`}`. Each Suggested learning order priority row renders `<Link href={...} aria-label={`Practice ${priority.displayName} with a learning interview`} ...>Practice</Link>`; each competency card renders `<Link href={...} aria-label={`Practice ${competency.displayName} with a learning interview`} ...>Practice</Link>` (visible text `Practice`, min-h-11 tap-link styles consistent). Tests in `career-profile-explorer.test.tsx`: priority link and competency card link href/accessible name using selected profile/level; existing tests keep passing. Page tests cover link presence.
- R4: `CareerProfileQueries.GetCompetenciesAsync(string key, int? version, CancellationToken)`: when version null keep `CurrentVersionAsync`; when non-null require active profile (`LifecycleStatus == "active"`) and version row matching profile id + `VersionNumber == version` + `Status == "published"`, else null -> endpoint 404 `CAREER_PROFILE_NOT_FOUND`. Endpoint `GET /{key}/competencies` accepts query `int? version` and passes it. `CareerProfileEndpoints` route binding invalid non-int yields framework 400 (existing behavior). Ended interview page fetch `/api/v1/career-profiles/${encodeURIComponent(interview.careerProfileKey)}/competencies?version=${interview.profileVersionNumber}`. Update `CareerProfileTests` (historical `?version=1` returns 18 competencies/v1 rubric; absent version assertions are content-driven against the loader's latest/current version so Task 4 stays green before v3; unknown version/retired version row/non-active with `?version=1` -> 404) and `interview-page.test.tsx` mock path handling/assertion for version query; keep guidance fallback tests.
- R5 schema/validator/content: `career-profile-version.schema.json` `questionTypeShares.required` = `["concept","scenarioDesign"]` (keep all properties). `CareerProfileValidator.QuestionTypes` = `["concept","scenarioDesign"]`; validate optional `diagnoseDebug`, `codeReading`, `codeWriting`, `behavioral` when present (0 <= share < 1, scale <=5, add to total; codeWriting still capability-gated); missing optional allowed. Validator tests for accepted 3-key mixed, optional ranges/sum errors, 4-key existing valid. Create six `v3.json` from v2: version 3, changeNotes non-blank, preserve v2 all fields (existing 19 competencies key/category/displayName/description/levelExpectations/skills/scenarioSeeds unchanged), subtract 0.01 from first five competency weights, append new 0.05 competency using exact existing v2 category strings (`Cloud architecture and platform foundations`, `Pipelines and orchestration`, `Technical leadership and AI-native engineering`, `Evaluation, safety, and governance`, `Reliability engineering and observability`, `Security engineering and data protection`), four non-blank level expectations and three scenario seeds covering the topic, the exact keys/displayNames/skills from spec R5, and these authored descriptions: cloud `Designing resilient multi-region AI workloads: failover, data residency, identity, capacity and testing for regional outages.`; data `Handling late, duplicate and out-of-order events: watermarks, reconciliation windows, backfills and trustworthy downstream results.`; EM `Prioritizing and governing AI investments: business cases, technical due diligence, vendor trade-offs and measurable portfolio outcomes.`; ML `Gating model and agent releases on offline and online evaluation evidence, regression thresholds, rollout controls and rollback criteria.`; SRE `Operating model gateways reliably: routing, quotas, capacity, failover, cost controls and graceful degradation across providers.`; security `Verifying model and artifact integrity: provenance, signing, scanning, access controls and monitoring across the AI supply chain.`. Keep rubricVersion `"2"` + identical v2 dimensions/weights; EM v3 mix junior concept .30/scenarioDesign .20/behavioral .50; mid .20/.25/.55; senior .15/.30/.55; architect .10/.35/.55 (no codeReading/diagnoseDebug); five non-EM keep v2 mix. Update tests: `SeedContentTests` 23 files sorted keys (six extra entries), latest v3 20 comps/new keys/preserve v2 fields, v2 19 assertions preserved, `Real_rubrics_match_R3` v2/v3 latest expected weights/EM names, `Researched...` v1 18/v2 19/v3 20, `Parity...` explicit v2 and v3 checks, EM v3 mix; `CareerProfileContentLoaderTests` 23; `PublisherTests` 23 versions/ProfileCompetencies 437/current six 3; `PublishCommandTests` v3 stdout for six; `CareerProfileTests.List` files 23/current versions six 3.
- R6 docs: update `docs/API_SPEC.md` (`?version` published-only 404; optional question-type schema/validator; text ai_assessed progression + voice fixed mid; Prep Brief drill framework description; six v3 counts/EM mix), `docs/PRODUCT_SPEC.md` (adaptive progression text-only note, Prep Brief drill grounding, per-competency practice links, snapshot study guidance, v3 topics), `docs/AI_INTEGRATION.md` (ai_assessed progression text-only/voice limitation, Prep Brief drill framework description, snapshot study guidance), `docs/AI_INTERVIEWER_GUIDELINES.md` (same), `docs/CAREER_PROFILE_FRAMEWORK.md`/`docs/CAREER_PROFILE_RESEARCH_2027.md` current v2/v3 19–20/one-or-more categories of four wording, `docs/DECISION_LOG.md` append D-087 after D-086 (no DB schema/migration/consent change; profile content schema/validator relaxed for optional question types; see spec). Full gates.

## Review Focus

1. `ai_assessed` progression threshold/fallback/voice fixed-mid and tests.
2. Prep Brief drill framework description scoping/truncation vs interview drills unchanged.
3. `?version` published-only resolution/404 and ended page snapshot fetch.
4. v3 content immutability/weights/rubrics/EM mix, schema/validator optional types, docs and full gates.

---

### Task 1: Text ai_assessed level progression

**Covers:** R1

**Files:**
- Create: `src/InterviewCoach.Infrastructure/Interviews/EvaluationLevelProgression.cs`
- Modify: `src/InterviewCoach.Infrastructure/Interviews/AnswerEvaluationService.cs`
- Create/Modify: `tests/InterviewCoach.UnitTests/Interviews/EvaluationLevelProgressionTests.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Interviews/EvaluationTests.cs`

- [ ] **Step 1: Write failing unit/integration tests** per Global Constraints R1.
- [ ] **Step 2: Implement helper and AnswerEvaluationService text progression branch** per Global Constraints R1.
- [ ] **Step 3: Run** unit `EvaluationLevelProgressionTests` and integration `EvaluationTests`.
- [ ] **Step 4: Commit:** `git add src tests && git commit -m "feat(interviews): progress ai assessed levels"`.

---

### Task 2: Prep Brief drill grounding

**Covers:** R2

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Interviews/PracticeDrillService.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/PrepBriefs/PrepBriefPracticeTests.cs`

- [ ] **Step 1: Update/add failing tests** per Global Constraints R2 (Prep Brief prompt contains framework description; no Expected at; interview drill empty guidance remains).
- [ ] **Step 2: Implement Prep Brief-only framework summary** per Global Constraints R2.
- [ ] **Step 3: Run** integration `PracticeDrillTests|PrepBriefPracticeTests`.
- [ ] **Step 4: Commit:** `git add src tests && git commit -m "feat(practice-drills): ground prep brief drills in profile framework"`.

---

### Task 3: Per-competency practice links

**Covers:** R3

**Files:**
- Modify: `web/src/components/career-profiles/career-profile-explorer.tsx`
- Modify: `web/src/components/career-profiles/career-profile-explorer.test.tsx`
- Modify: `web/src/app/(app)/career-profiles/career-profiles-page.test.tsx`

- [ ] **Step 1: Write failing component/page tests** per Global Constraints R3.
- [ ] **Step 2: Add links to priority rows and competency cards** per Global Constraints R3.
- [ ] **Step 3: Run** `npx vitest run src/components/career-profiles/career-profile-explorer.test.tsx "src/app/(app)/career-profiles/career-profiles-page.test.tsx"`.
- [ ] **Step 4: Commit:** `git add web/src && git commit -m "feat(career-profiles): add per-competency practice links"`.

---

### Task 4: Snapshot study guidance by version

**Covers:** R4

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/CareerProfiles/CareerProfileQueries.cs`
- Modify: `src/InterviewCoach.Api/Endpoints/CareerProfileEndpoints.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Endpoints/CareerProfileTests.cs`
- Modify: `web/src/app/(app)/interviews/[id]/page.tsx`
- Modify: `web/src/components/interviews/interview-page.test.tsx`

- [ ] **Step 1: Write failing backend/web tests** per Global Constraints R4.
- [ ] **Step 2: Implement version query resolution and page version fetch** per Global Constraints R4.
- [ ] **Step 3: Run** integration `CareerProfileTests` and web `interview-page.test.tsx`.
- [ ] **Step 4: Commit:** `git add src tests web/src && git commit -m "feat(career-profiles): version study guidance snapshot"`.

---

### Task 5: Optional question types and six v3 depth files

**Covers:** R5

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/CareerProfiles/career-profile-version.schema.json`
- Modify: `src/InterviewCoach.Infrastructure/CareerProfiles/CareerProfileValidator.cs`
- Modify: `tests/InterviewCoach.UnitTests/CareerProfiles/CareerProfileValidatorTests.cs`
- Create: `content/career-profiles/{cloud-solutions-architect,data-engineer,engineering-manager,ml-platform-engineer,platform-sre-engineer,security-engineer}/v3.json`
- Modify: `tests/InterviewCoach.UnitTests/CareerProfiles/SeedContentTests.cs`
- Modify: `tests/InterviewCoach.UnitTests/CareerProfiles/CareerProfileContentLoaderTests.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/CareerProfiles/PublisherTests.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/CareerProfiles/PublishCommandTests.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Endpoints/CareerProfileTests.cs`
- Modify: `tests/InterviewCoach.UnitTests/PrepBriefs/PrepBriefPromptsTests.cs` (run framework-fit test; content-driven no source change unless needed)

- [ ] **Step 1: Write failing validator/content/publisher tests** per Global Constraints R5.
- [ ] **Step 2: Implement schema/validator relaxation and six v3 files** per Global Constraints R5/spec.
- [ ] **Step 3: Run** unit `CareerProfileValidatorTests|SeedContentTests|CareerProfileContentLoaderTests|PrepBriefPromptsTests` + integration `PublisherTests|PublishCommandTests|CareerProfileTests`.
- [ ] **Step 4: Commit:** `git add src content tests && git commit -m "feat(career-profiles): add v3 depth and optional question types"`.

---

### Task 6: Documentation and full gates

**Covers:** R6

**Files:**
- Modify: `docs/API_SPEC.md`, `docs/PRODUCT_SPEC.md`, `docs/AI_INTEGRATION.md`, `docs/AI_INTERVIEWER_GUIDELINES.md`, `docs/CAREER_PROFILE_FRAMEWORK.md`, `docs/CAREER_PROFILE_RESEARCH_2027.md`, `docs/DECISION_LOG.md`

- [ ] **Step 1: Update docs** per Global Constraints R6/spec R6.
- [ ] **Step 2: Verify stale references** (19 competencies/old EM mix/no `?version`, etc.) and run full gates `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`, `dotnet test -v:q`; report 4 known skips.
- [ ] **Step 3: Commit:** `git add docs && git commit -m "docs(career-profiles): document adaptive loop and depth parity"`.
