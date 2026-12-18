# Role-Grounded Coding Lab Depth Implementation Plan

**Aligned-to:** _pending_

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to execute task by task. In a new session invoke /planning first.

**Goal:** Expand the Coding Lab from 17 to 31 role-grounded challenges with Prep Brief rules and verified reference solutions, without API/schema/prompt changes.

**Architecture:** Add 14 static catalog entries (public metadata, starter code, 4-test harness, reference solution) to `CodingChallengeCatalog.cs`; add profile-scoped keyword rules in `PrepBriefCodingPlan.cs`; update tests and current docs.

**Tech Stack:** .NET 10, C# and Python challenge harnesses run by `ProcessCodeExecutionRunner`, xUnit v3.

**Spec:** `docs/superpowers/specs/2026-12-18-coding-lab-depth-design.md`
**Branch:** phase-6-career-profile-learning (from main) - final review MERGE_BASE: `git merge-base main HEAD`.

**When you write "Rulings I made":** amend spec for rulings, commit `spec(coding-lab-depth): rulings reconciled - <changes|none>`, follow retarget-base if needed, fix rejected rulings test-first and list as reverted.

## Global Constraints

- No AI attribution/workflow refs; commits imperative <=72; commands root `dotnet test -v:q`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build` from `web/`.
- No API route/DTO, DB schema/migration, consent, prompt version or web code change (web fetches catalog dynamically; no fixture count).
- Existing 17 challenge keys/metadata/harnesses/reference solutions unchanged; existing public-order first challenge per profile unchanged (cloud `allocate-cost`, .NET `chunk-by-size`, AI `cosine-similarity`, data `partition-late-events`, ML `normalize-features`, SRE `error-budget-minutes`, security `redact-query-secrets`).
- R1: implement all 14 new challenges exactly per spec R1 contracts, starter signatures, descriptions (must not contain `harness`, `referenceSolution` or `entryPoint`; description states validation/bounds), harness test names exactly as listed, 4 tests each, reference solution passing all 4. New keys/profile/language/difficulty:
  - `.NET` csharp: `keyset-page-filter` medium, `outbox-dispatch-plan` hard.
  - `AI` python: `eval-pass-at-k` hard, `tool-loop-budget` medium.
  - cloud python: `select-standby-region` medium, `untagged-resources` medium.
  - data python: `schema-drift-fields` medium, `upsert-latest-rows` medium.
  - ML python: `probability-log-loss` medium, `prune-stale-versions` medium.
  - SRE python: `rollout-canary-decision` medium, `slo-window-burn` medium.
  - security python: `required-scope-gaps` easy, `rotate-due-keys` medium.
  - `ValidateCatalog`: 31 unique, `.NET` 8, `AI` 8, five technical parity 3 each, Engineering Manager 0; keep 4-test/non-empty checks and invalid-profile failure.
- R2: `PrepBriefCodingPlan.Rules` adds exact 14 rules/keywords/reasons from spec R2 (`outbox` keywords `outbox`, `dead letter`, `due messages`; SRE burn `burn rate`, `burn-rate`, `burn alert`); existing rules unchanged. `PrepBriefCodingPlanTests.KeywordCases` gains at least one row per new challenge profile/slug/reason; all existing tests remain green.
- R3 tests: `CodingChallengeCatalogTests` updates counts/lists to 31 with exact sorted display names, languages, difficulties (`ai-engineer` 8, `dotnet` 8, each technical parity 3); retains existing per-challenge assertions and adds assertions for new hard `.NET` `outbox-dispatch-plan`, hard AI `eval-pass-at-k`, and representative parity challenge (`rollout-canary-decision`). `CodingRunnerTests` runs reference solutions of all 14 new keys (add `[InlineData]` rows to `Added_reference_solutions_pass_all_tests`), asserting passed/4 of 4. `CodingAttemptTests` two challenge-array count assertions 17 -> 31.
- R4 docs: update `docs/API_SPEC.md` Coding Lab list (~line 207) to all 31 keys/profile/difficulty in public order and Prep Brief coding-plan section (~line 96) with new profile challenge lists/rules/keywords/reasons and public-order precedence; `docs/PRODUCT_SPEC.md` lines ~49/~190 to 31 challenges (16 priority-profile + 15 role-linked technical-profile) with unchanged `.NET` C#/AI Python static-review interview capability; `docs/AI_INTEGRATION.md` ~line 74 to 31 challenges/counts/keys and Prep Brief matching for all 31; `docs/ROADMAP.md` ~line 76 to 31-challenge library; `docs/CAREER_PROFILE_RESEARCH_2027.md` ~line 35 to three role-linked Coding Lab challenges each (five technical parity profiles; EM none); append `docs/DECISION_LOG.md` D-090 after D-089 (14 new challenges, 31 total, no schema/migration/consent/prompt change, ending `See docs/superpowers/specs/2026-12-18-coding-lab-depth-design.md.`); grep stale current-doc counts and update any found (historical decision rows unchanged).

## Review Focus

1. All 14 contracts/harnesses/reference solutions correct and executable; catalog 31 counts/order and no hidden-field leakage.
2. Prep Brief rules/keywords/reasons exact, no shadowing regressions, KeywordCases coverage.
3. Docs accurate, D-090 placement, full gates green.

### Task 1: Add 14 coding challenges and catalog/runner/integration tests

**Covers:** R1, R3

**Files:** `src/InterviewCoach.Application/Coding/CodingChallengeCatalog.cs`, `tests/InterviewCoach.UnitTests/Coding/CodingChallengeCatalogTests.cs`, `tests/InterviewCoach.UnitTests/Coding/CodingRunnerTests.cs`, `tests/InterviewCoach.IntegrationTests/Coding/CodingAttemptTests.cs`.

- [ ] Add 14 catalog entries in alphabetical-per-profile public order (AI: `eval-pass-at-k` after `cosine-similarity`, before `merge-intervals`; `tool-loop-budget` after `token-f1`, before `top-k-tokens`; cloud: `select-standby-region`, `untagged-resources` after `allocate-cost`; data: `schema-drift-fields`, `upsert-latest-rows` after `partition-late-events`; .NET: `keyset-page-filter`, `outbox-dispatch-plan` after `group-totals`, before `paginate-window`; ML: `probability-log-loss`, `prune-stale-versions` after `normalize-features`; SRE: `rollout-canary-decision`, `slo-window-burn` after `error-budget-minutes`; security: `required-scope-gaps`, then `rotate-due-keys`, after `redact-query-secrets`). Harness sources reference the matching `Solution`/Python function signatures from the spec.
- [ ] Update `ValidateCatalog` count/profile checks; update `CodingChallengeCatalogTests` expected 31 key/display/language/difficulty arrays and per-profile counts with new assertions; add 14 `[InlineData]` rows to `CodingRunnerTests.Added_reference_solutions_pass_all_tests`; update both `CodingAttemptTests` count assertions to 31.
- [ ] Run `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~CodingChallengeCatalogTests|FullyQualifiedName~CodingRunnerTests"` and `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~CodingAttemptTests"`.
- [ ] Commit: `git add src/InterviewCoach.Application/Coding/CodingChallengeCatalog.cs tests/InterviewCoach.UnitTests/Coding tests/InterviewCoach.IntegrationTests/Coding && git commit -m "feat(coding): add 14 role-grounded lab challenges"`.

### Task 2: Prep Brief coding rules for new challenges

**Covers:** R2

**Files:** `src/InterviewCoach.Application/PrepBriefs/PrepBriefCodingPlan.cs`, `tests/InterviewCoach.UnitTests/PrepBriefs/PrepBriefCodingPlanTests.cs`.

- [ ] Add the 14 exact `TopicRule` entries from spec R2 (keywords/reasons/profile/challenge key); add at least one `KeywordCases` row per new challenge and assert new rules through the existing keyword theory/coverage test.
- [ ] Run `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~PrepBriefCodingPlanTests"` and `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PrepBriefTests"`.
- [ ] Commit: `git add src/InterviewCoach.Application/PrepBriefs/PrepBriefCodingPlan.cs tests/InterviewCoach.UnitTests/PrepBriefs/PrepBriefCodingPlanTests.cs && git commit -m "feat(prep-briefs): map new coding challenges to gaps"`.

### Task 3: Current docs and full gates

**Covers:** R4

**Files:** `docs/API_SPEC.md`, `docs/PRODUCT_SPEC.md`, `docs/AI_INTEGRATION.md`, `docs/ROADMAP.md`, `docs/CAREER_PROFILE_RESEARCH_2027.md`, `docs/DECISION_LOG.md`.

- [ ] Update docs per R4; grep `seventeen|17 role|17-challenge|17 challenges|one role-linked|Coding Lab` in `docs/*.md` and fix stale current statements (leave historical D-xxx rows).
- [ ] Append D-090 immediately after D-089 with required `See ...` suffix.
- [ ] Run full gates: root `dotnet test -v:q`; from `web/` `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`.
- [ ] Commit: `git add docs && git commit -m "docs(coding): document expanded role-grounded lab"`.
