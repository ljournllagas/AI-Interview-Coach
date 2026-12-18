# Parity Code Writing and Hard Coding Lab Depth Implementation Plan

**Aligned-to:** _pending_

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to execute task by task. In a new session invoke /planning first.

**Goal:** Publish six v6 researched-profile content versions (Python static-review code writing for five technical profiles; one delivery-forecasting depth competency for Engineering Manager) and add five hard Python Coding Lab challenges (31 -> 36) with Prep Brief rules and LearningPlan mappings.

**Architecture:** Content-only v6 JSON files preserving v5 immutability; five new catalog entries/harnesses/references + PrepBrief rules + LearningPlanRules mappings; tests/docs.

**Tech Stack:** .NET 10, xUnit v3 + Testcontainers, C#/Python runner harnesses.

**Spec:** `docs/superpowers/specs/2026-12-18-parity-code-writing-hard-lab-design.md`
**Branch:** phase-6-career-profile-learning (from main) - final review MERGE_BASE: `git merge-base main HEAD`.

**When you write "Rulings I made":** amend spec for rulings, commit `spec(parity-code-depth): rulings reconciled - <changes|none>`, follow retarget-base if needed, fix rejected rulings test-first and list as reverted.

## Global Constraints

- No AI attribution/workflow refs; commits imperative <=72; commands root `dotnet test -v:q`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build` from `web/`.
- **REQUIRES-HUMAN business rules:** six v6 content files, CodingChallengeCatalog, PrepBriefCodingPlan, LearningPlanRules, business-rule docs (spec §3). No schema/migration/prompt-version/consent/route change.
- R1: create immutable `v6.json` for six parity profiles from v5 exactly per spec. Five technical profiles: version 6, fresh non-blank changeNotes, codingCapabilities Python static-review only `[{"language":"python","editorMode":"static-review","staticReview":true,"execution":false}]`, questionTypeMix at all levels concept -0.05, scenarioDesign -0.05, add codeWriting 0.10, keep diagnoseDebug/codeReading unchanged, sums 1.00; preserve v5 all other fields/22 competencies/rubric exactly (no weight changes). EM: version 6, fresh changeNotes, preserve all v5 fields incl empty codingCapabilities/rubric/mix, subtract 0.01 first five weights (.03/.02/.02/.02/.02 -> .02/.01/.01/.01/.01), append exact `engineering.delivery-forecasting-risk` competency per spec R1 (category `Delivery and execution`, 0.05, 4 nonblank expectations, 3 scenario seeds, skills delivery-forecasting 1.0/delivery-risk-management 1.0/agile-delivery 0.6/headcount-planning 0.6); 23 comps, categories 2-4, sum 1.
- R3 content tests/counts: files 41 (sorted keys all six parity profiles appear 6 times, AI twice, .NET three times); ProfileCompetencies 695 -> 828; current versions AI 2, .NET 3, six parity 6. Update `SeedContentTests` v1..v6 shape (v5 explicit Single; v6 Latest; technical preserve v5 exact + capability/mix assertions; EM v6 23 comps/preserve first 22 with first-five -0.01/new key expectations/scenarios/mix unchanged), `CareerProfileContentLoaderTests` 41 both, `PublisherTests` 41 published/versions, current six 6, ProfileCompetencies 828, `PublishCommandTests` v6 stdout all six, `CareerProfileTests` loaded 41. Keep rubrics v6 assertion via current weights.
- R2 catalog 31 -> 36: add 5 hard Python challenges exact contracts/test names from spec R2: cloud `plan-failover-cutover`, data `streaming-window-totals`, ml `reliability-calibration-error`, sre `merged-downtime-minutes`, security `verify-audit-chain`; each public description/starter/4-test harness/reference passing real runner, no hidden leak words, existing keys/first challenges unchanged; `ValidateCatalog` 36 unique, AI 8, .NET 8, five parity 4 each, EM absent; `LearningPlanRules.CompetencyForChallenge` mappings: cloud.resilience-dr, data.streaming-late-data-reconciliation, ml.train-evaluate, platform.slo-error-budgets, security.detection-monitoring. PrepBrief rules exact keywords/reasons from spec R2 (cloud failover cutover/..., data tumbling window/..., ml calibration error/..., sre outage interval/..., security audit chain/...), existing rules unchanged. Tests: `CodingChallengeCatalogTests` 36 arrays/counts/assertions new hard keys; `CodingRunnerTests` +5 InlineData; `CodingAttemptTests` both counts 31->36; `PrepBriefCodingPlanTests` +5 KeywordCases rows; `LearningPlanRulesTests` mapping coverage passes all 36.
- R3 docs: update `docs/API_SPEC.md` (profile capability/codeWriting lines ~146, Coding Lab list ~207 to 36, Prep Brief coding-plan lists/rules ~96), `docs/PRODUCT_SPEC.md` (lines ~49,~187,~192 counts 31->36, 16+20, five v6 Python static-review capability/profile notes), `docs/AI_INTEGRATION.md` (~40 capability, ~74 Coding Lab 36/keys/rules), `docs/AI_INTERVIEWER_GUIDELINES.md` (~21,~60 capability/editor language), `docs/CAREER_PROFILE_FRAMEWORK.md` (~66 current v6 competency counts, ~113 capability), `docs/CAREER_PROFILE_RESEARCH_2027.md` (~35 v6/EM 23/five Python capability/four challenges each), `docs/ROADMAP.md` (~76 31->36 16+20), `docs/README.md` (~50 capability wording), `docs/DECISION_LOG.md` append D-092 after D-091 ending `See docs/superpowers/specs/2026-12-18-parity-code-writing-hard-lab-design.md.` and update current `## Important technical qualifications` prose (~104) for five v6 Python profiles (leave historical rows unchanged); grep stale counts/capability wording. Full gates.

## Review Focus

1. v6 immutability/exact mixes/capabilities/EM competency and tests counts 41/828/current 6.
2. Five hard challenge contracts/harnesses/references runnable, rules non-shadowed, LearningPlan mapping coverage, catalog 36 order/fallbacks.
3. Docs accuracy, D-092 placement/prose, full gates green.

### Task 1: Six v6 content versions and content tests

**Covers:** R1, R3 content tests

**Files:** six `content/career-profiles/*/v6.json`, `tests/InterviewCoach.UnitTests/CareerProfiles/SeedContentTests.cs`, `CareerProfileContentLoaderTests.cs`, `tests/InterviewCoach.IntegrationTests/CareerProfiles/PublisherTests.cs`, `PublishCommandTests.cs`, `tests/InterviewCoach.IntegrationTests/Endpoints/CareerProfileTests.cs`.

- [ ] Generate six v6 files from v5 with exact per-spec changes; verify v5->v6 differences only allowed fields, technical competencies/rubric deep-equal, EM first-five weights/new competency, sums 1.
- [ ] Update content/lookup/publisher/command/API tests per Global Constraints counts and explicit v6 assertions.
- [ ] Run `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~SeedContentTests|FullyQualifiedName~CareerProfileContentLoaderTests"` and `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PublisherTests|FullyQualifiedName~PublishCommandTests|FullyQualifiedName~CareerProfileTests"`.
- [ ] Commit: `git add content tests && git commit -m "feat(career-profiles): add parity v6 code writing and EM depth"`.

### Task 2: Five hard Coding Lab challenges, Prep Brief rules and LearningPlan mappings

**Covers:** R2, R3 catalog tests

**Files:** `src/InterviewCoach.Application/Coding/CodingChallengeCatalog.cs`, `src/InterviewCoach.Application/PrepBriefs/PrepBriefCodingPlan.cs`, `src/InterviewCoach.Application/Progress/LearningPlanRules.cs`, `tests/InterviewCoach.UnitTests/Coding/CodingChallengeCatalogTests.cs`, `tests/InterviewCoach.UnitTests/Coding/CodingRunnerTests.cs`, `tests/InterviewCoach.IntegrationTests/Coding/CodingAttemptTests.cs`, `tests/InterviewCoach.UnitTests/PrepBriefs/PrepBriefCodingPlanTests.cs`, `tests/InterviewCoach.UnitTests/Progress/LearningPlanRulesTests.cs` (only if assertion adjustments needed; mapping loop already covers catalog).

- [ ] Add five catalog entries/harnesses/reference solutions exact per spec R2; update `ValidateCatalog` counts (36, five parity 4) and `LearningPlanRules` mappings; add Prep Brief rules exact keywords/reasons.
- [ ] Update CodingChallengeCatalogTests 36 arrays/counts/new hard assertions, CodingRunnerTests +5 InlineData, CodingAttemptTests 31->36, PrepBriefCodingPlanTests +5 KeywordCases.
- [ ] Run `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~CodingChallengeCatalogTests|FullyQualifiedName~CodingRunnerTests|FullyQualifiedName~PrepBriefCodingPlanTests|FullyQualifiedName~LearningPlanRulesTests"` and `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~CodingAttemptTests|FullyQualifiedName~PrepBriefTests"`.
- [ ] Commit: `git add src tests && git commit -m "feat(coding): add hard parity challenges and rules"`.

### Task 3: Documentation and full gates

**Covers:** R3 docs/gates

**Files:** `docs/API_SPEC.md`, `docs/PRODUCT_SPEC.md`, `docs/AI_INTEGRATION.md`, `docs/AI_INTERVIEWER_GUIDELINES.md`, `docs/CAREER_PROFILE_FRAMEWORK.md`, `docs/CAREER_PROFILE_RESEARCH_2027.md`, `docs/ROADMAP.md`, `docs/README.md`, `docs/DECISION_LOG.md`.

- [ ] Update docs per Global Constraints R3; append D-092 directly after D-091 and update current Important technical qualifications prose; grep stale 31-challenge/capability wording.
- [ ] Run full gates: root `dotnet test -v:q`; from `web/` `npm test -- --reporter=dot`, `npx tsc --noEmit`, `npm run lint`, `npm run build`.
- [ ] Commit: `git add docs && git commit -m "docs(career-profiles): document v6 code writing and hard lab depth"`.
