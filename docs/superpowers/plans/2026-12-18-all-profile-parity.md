# All-Profile Parity Refresh Implementation Plan

**Aligned-to:** _pending_

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to work through this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first - it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Publish v2 content/rubrics for the six remaining Career Profiles, add optional `behavioral` interviewing with an Engineering Manager role-native rubric, and add one role-linked Coding Lab challenge for each of the five technical profiles.

**Architecture:** Immutable v2 content files add one new competency and tune rubric weights (EM gets role-native dimension text and a behavioral-heavy mix); validator/schema allow optional `behavioral`; `InterviewPrompts` adds behavioral guidance and bumps `interview-turn-6`; Coding Lab adds five Python harness/reference entries and Prep Brief keyword rules.

**Tech Stack:** .NET 10 Minimal APIs, EF Core 10, xUnit v3 + Testcontainers, Next.js/TypeScript/Vitest (docs only in web).

**Spec:** `docs/superpowers/specs/2026-12-18-all-profile-parity-design.md`
**Branch:** phase-6-career-profile-learning (from main) - final review MERGE_BASE: `git merge-base main HEAD` (if `origin/main` exists and `main` is behind it, use `origin/main`).

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says - append or strike, confirmed with the user - and commit as `spec(all-profile-parity): rulings reconciled - <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with full "Rulings I made" list in commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- No AI attribution/tool names in commits/code/comments; no workflow/plan/AC references in code/comments/test names; imperative commit subjects <=72 chars; never push/deploy. Commands from `web/`: `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`; root: `dotnet test -v:q`.
- R2 behavioral contract: `career-profile-version.schema.json` `questionTypeShares.properties` adds `"behavioral": { "type": "number" }`. `CareerProfileValidator`: `QuestionTypes` remains the four required types; add `BehavioralQuestionType = "behavioral"` handled like optional `codeWriting` but without a capability requirement: if present require `0 <= share < 1` and `share.Scale <= 5` and add to level total. Unit tests in `CareerProfileValidatorTests`: behavioral mix accepted when sum 1, rejected when share invalid/sum wrong, profiles without behavioral still valid.
- R1 content: create `content/career-profiles/{cloud-solutions-architect,data-engineer,engineering-manager,ml-platform-engineer,platform-sre-engineer,security-engineer}/v2.json` with `version: 2`, same displayName/description/codingCapabilities `[]` from v1, non-blank `changeNotes`, all existing 18 competencies keep exact v1 key/category/displayName/description/levelExpectations/skills/scenarioSeeds; add one competency (coverageWeight 0.05, all four non-blank level expectations, 3 non-blank scenario seeds, exact key/category/displayName/description/skills from spec R1): `cloud.ai-agent-landing-zone`, `data.data-contracts-mesh`, `engineering.ai-augmented-org-design`, `ml.agent-runtime-platform`, `platform.ai-agent-operations`, `security.ai-agent-supply-chain`. Reduce coverageWeight by 0.01 on the first five existing competencies in v1 order; sum 1. Keep v1 `questionTypeMix` for all except EM. Rubric: `rubricVersion: "2"`; non-EM keep v1 dimension keys/displayName/evidenceRequirement/anchors, weights cloud `[0.30,0.30,0.15,0.05,0.20]`, data `[0.30,0.25,0.15,0.05,0.25]`, ml `[0.30,0.30,0.15,0.05,0.20]`, sre `[0.35,0.25,0.15,0.05,0.20]`, security `[0.35,0.25,0.15,0.05,0.20]`; EM role-native displayNames `Technical & Product Judgment`, `Depth of Reasoning`, `Communication & Stakeholder Influence`, `Decisiveness & Accountability`, `People & Delivery Outcomes` (keys unchanged), weights `[0.15,0.15,0.25,0.10,0.35]`, evidence/anchors rewritten for EM leadership/product/delivery per spec. EM `questionTypeMix`: junior concept 0.25 / scenarioDesign 0.20 / diagnoseDebug 0.10 / codeReading 0.05 / behavioral 0.40; mid 0.15/0.25/0.10/0.05/0.45; senior 0.10/0.30/0.10/0.05/0.45; architect 0.05/0.35/0.10/0.05/0.45.
- R1 tests: `SeedContentTests` counts 17 files and sorted profile keys adding one extra entry for each of the six; `Real_rubrics_match_R3` baseline rubricVersion `"1"`/`[0.35,0.25,0.20,0.10,0.10]` for all v1/legacy versions, v2 expected `"2"` + weights per profile, EM role-native displayName/evidence keys; add assertions for new competencies, weights sum, preserved existing fields, non-blank changeNotes, five non-EM mix unchanged; `Real_coding_capabilities_match_R3` all six v2 still empty; `Researched_2027_profiles_have_complete_18_competency_shape` checks v1 files (18 comps, 6 cats ×3, sum1) and v2 files (19 comps, 6 cats with counts 2-4, sum1); `CareerProfileContentLoaderTests` counts 17; `PublisherTests` published/version counts 17, current versions (dotnet3, ai2, six=2), ProfileCompetencies 317; `PublishCommandTests` asserts each six `v2`; `CareerProfileTests` loaded files 17, list currentVersion for six profiles 2; `PrepBriefPromptsTests` framework fit under 20000 still passes.
- R2 prompt: `InterviewPrompts.UserContent` when `plan.QuestionTypeMix.ContainsKey("behavioral")` appends a guidance line instructing a specific, believable past example with Situation/Task/Action/Result and probing the candidate's own decisions and measurable outcome. `InterviewPlanner.PromptVersion = "interview-turn-6"`; update `InterviewPromptsTests` behavioral guidance presence/absence + existing test strings, `InterviewPlannerTests` version test, `InterviewCreateTests` version assertion, `InterviewTurnTests` EM prompt test (create `engineering-manager` interview -> prompt contains behavioral guidance; .NET prompt does not). Update `InterviewTurnTests` current `.NET`/AI tests still pass (`interview-turn-5` references in tests/docs become `interview-turn-6`; historical specs untouched).
- R3 catalog: add five Python challenges per spec R3 exact keys/titles/profile display names/difficulty/signatures/validation/test names/reference data: `allocate-cost` (Cloud & Solutions Architect, medium), `partition-late-events` (Data Engineer, medium), `normalize-features` (ML & AI Platform Engineer, easy), `error-budget-minutes` (Platform & Site Reliability Engineer, easy), `redact-query-secrets` (Security Engineer, medium). `ValidateCatalog`: 17 unique entries; track counts exact (`ai-engineer` 6, `dotnet-backend-engineer` 6, each five new profile keys exactly 1 with its named key, no other profile keys); 4 test names; non-blank starter/source/reference; difficulty easy/medium/hard. PublicViews sorted profile key then key (AI 6, Cloud allocate-cost, Data partition-late-events, .NET 6, ML normalize-features, SRE error-budget-minutes, Security redact-query-secrets). PrepBrief rules exact keywords/reasons from spec R3. Tests: `CodingChallengeCatalogTests` 17 expected order/display/language/difficulty + new entry starter/entryPoint/harness names; `CodingRunnerTests` theory executes five new reference solutions (4/4); `CodingAttemptTests` challenge count 17 (both assertions); `PrepBriefCodingPlanTests` keyword cases for every new keyword/reason + coverage test remains; existing fallback/precedence tests unchanged.
- R4 docs: `docs/API_SPEC.md` (six v2 profile/rubric/behavioral mix + `interview-turn-6`; Coding Lab 17 challenges order/difficulty + Prep Brief rules/keywords/reasons; voice-plan wording excludes `codeWriting` but keeps `behavioral`); `docs/PRODUCT_SPEC.md` (published profile topics/EM behavioral/role-native rubric; evaluation rubric table current weights for all 8 profiles incl. EM role-native displayNames; §8 behavioral questions for EM + question-type list; Coding Lab 17 challenges/tracks); `docs/AI_INTEGRATION.md` (`interview-turn-6`, behavioral question guidance, voice-plan "remaining shares" wording, Coding Lab 17); `docs/AI_INTERVIEWER_GUIDELINES.md` (behavioral guidance for EM, latest rubric weights, non-coding-mix wording, expanded coding); `docs/CAREER_PROFILE_FRAMEWORK.md` line ~66 current 18/19 competencies wording; `docs/ROADMAP.md` lines ~76-77 update twelve-challenge/2027-profile-tracks delivered wording; `docs/CAREER_PROFILE_RESEARCH_2027.md` current v2 parity note; `docs/DECISION_LOG.md` append D-086 after D-085 (six v2 profiles/role-tuned & EM rubric/behavioral optional + `interview-turn-6`/five Python Coding Lab challenges + Prep Brief rules/no schema/migration/consent change, see spec). Run stale-reference grep and full gates `dotnet test -v:q`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`.

## Review Focus

1. Six v2 content immutability/weights/rubrics and updated content/publisher/endpoint tests.
2. Behavioral validator/schema support, prompt version `interview-turn-6`, EM prompt guidance tests.
3. Five Coding Lab challenge contracts/harnesses/reference execution, catalog 17 validation/order, Prep Brief exact rules.
4. Documentation current statements (rubric weights, behavioral, 17 challenges, voice wording) and full gates.

---

### Task 1: Behavioral question-type contract

**Covers:** R2

**Consumes:** existing validator/schema/question-type mix tests.
**Produces:** optional `behavioral` allowed in schema and validator.

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/CareerProfiles/career-profile-version.schema.json`
- Modify: `src/InterviewCoach.Infrastructure/CareerProfiles/CareerProfileValidator.cs`
- Modify: `tests/InterviewCoach.UnitTests/CareerProfiles/CareerProfileValidatorTests.cs`

- [ ] **Step 1: Add failing validator tests** per Global Constraints R2 (behavioral mix accepted/sum validation/invalid share; existing profiles remain valid).
- [ ] **Step 2: Implement schema property and validator optional behavioral handling** per Global Constraints R2.
- [ ] **Step 3: Run** `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~CareerProfileValidatorTests"`.
- [ ] **Step 4: Commit:** `git add src tests && git commit -m "feat(career-profiles): allow behavioral question type"`.

---

### Task 2: Six-profile v2 content and rubric refresh

**Covers:** R1

**Consumes:** Task 1 behavioral validator support (EM v2 mix uses behavioral).
**Produces:** six v2 content files; updated content/publisher/endpoint tests.

**Files:**
- Create: `content/career-profiles/cloud-solutions-architect/v2.json`
- Create: `content/career-profiles/data-engineer/v2.json`
- Create: `content/career-profiles/engineering-manager/v2.json`
- Create: `content/career-profiles/ml-platform-engineer/v2.json`
- Create: `content/career-profiles/platform-sre-engineer/v2.json`
- Create: `content/career-profiles/security-engineer/v2.json`
- Modify: `tests/InterviewCoach.UnitTests/CareerProfiles/SeedContentTests.cs`
- Modify: `tests/InterviewCoach.UnitTests/CareerProfiles/CareerProfileContentLoaderTests.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/CareerProfiles/PublisherTests.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/CareerProfiles/PublishCommandTests.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Endpoints/CareerProfileTests.cs`

- [ ] **Step 1: Write failing content/publisher tests** per Global Constraints R1 (17 files, six v2 shapes/rubrics/mix/preservation, counts 17/317, stdout, current versions 2).
- [ ] **Step 2: Implement six v2 files** per Global Constraints R1/spec R1 exact new competency keys/categories/displayNames/descriptions/skills, level expectations/scenarios matching spec topics, weights/rubrics/mix rules.
- [ ] **Step 3: Run** from root: `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~SeedContentTests|FullyQualifiedName~CareerProfileContentLoaderTests|FullyQualifiedName~CareerProfileValidatorTests|FullyQualifiedName~PrepBriefPromptsTests"` and `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PublisherTests|FullyQualifiedName~PublishCommandTests|FullyQualifiedName~CareerProfileTests"`.
- [ ] **Step 4: Commit:** `git add content tests && git commit -m "feat(career-profiles): refresh remaining profile content versions"`.

---

### Task 3: Behavioral interview prompt guidance and prompt version

**Covers:** R2

**Consumes:** EM v2 behavioral mix from Task 2; existing `InterviewPrompts`/`InterviewPlanner`.
**Produces:** behavioral guidance line in turn prompts; `InterviewPlanner.PromptVersion = "interview-turn-6"`.

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Interviews/InterviewPrompts.cs`
- Modify: `src/InterviewCoach.Application/Interviews/InterviewPlanner.cs`
- Modify: `tests/InterviewCoach.UnitTests/Interviews/InterviewPromptsTests.cs`
- Modify: `tests/InterviewCoach.UnitTests/Interviews/InterviewPlannerTests.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Interviews/InterviewCreateTests.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Interviews/InterviewTurnTests.cs`

- [ ] **Step 1: Write failing tests** per Global Constraints R2: InterviewPrompts behavioral mix guidance presence/absence, version `interview-turn-6` in planner/create tests, EM prompt includes behavioral guidance, .NET does not.
- [ ] **Step 2: Implement behavioral guidance branch and prompt version bump** per Global Constraints R2.
- [ ] **Step 3: Run** unit tests `CodingExerciseTemplatesTests|InterviewPromptsTests|InterviewPlannerTests` and integration `InterviewTurnTests|InterviewCreateTests`.
- [ ] **Step 4: Commit:** `git add src tests && git commit -m "feat(interviews): add behavioral question guidance"`.

---

### Task 4: Role-linked Coding Lab challenges and Prep Brief rules

**Covers:** R3

**Consumes:** existing `CodingChallengeCatalog`, `PrepBriefCodingPlan`, runner tests.
**Produces:** five Python challenges (`allocate-cost`, `partition-late-events`, `normalize-features`, `error-budget-minutes`, `redact-query-secrets`), catalog validation 17, Prep Brief rules.

**Files:**
- Modify: `src/InterviewCoach.Application/Coding/CodingChallengeCatalog.cs`
- Modify: `src/InterviewCoach.Application/PrepBriefs/PrepBriefCodingPlan.cs`
- Modify: `tests/InterviewCoach.UnitTests/Coding/CodingChallengeCatalogTests.cs`
- Modify: `tests/InterviewCoach.UnitTests/Coding/CodingRunnerTests.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Coding/CodingAttemptTests.cs`
- Modify: `tests/InterviewCoach.UnitTests/PrepBriefs/PrepBriefCodingPlanTests.cs`

- [ ] **Step 1: Write failing catalog/Prep Brief tests** per Global Constraints R3 (order/count 17/new metadata/test names/harness/reference execution; keyword cases).
- [ ] **Step 2: Implement five entries/harnesses/references, ValidateCatalog 17 rules, PrepBrief rules** per Global Constraints R3/spec R3.
- [ ] **Step 3: Run** unit `CodingChallengeCatalogTests|CodingRunnerTests|PrepBriefCodingPlanTests` and integration `CodingAttemptTests`.
- [ ] **Step 4: Commit:** `git add src tests && git commit -m "feat(coding): add role-linked practice challenges"`.

---

### Task 5: Documentation and full gates

**Covers:** R4

**Consumes:** Tasks 1-4.
**Produces:** updated docs + D-086; full gates green; docs commit.

**Files:**
- Modify: `docs/API_SPEC.md`
- Modify: `docs/PRODUCT_SPEC.md`
- Modify: `docs/AI_INTEGRATION.md`
- Modify: `docs/AI_INTERVIEWER_GUIDELINES.md`
- Modify: `docs/CAREER_PROFILE_FRAMEWORK.md`
- Modify: `docs/ROADMAP.md`
- Modify: `docs/CAREER_PROFILE_RESEARCH_2027.md`
- Modify: `docs/DECISION_LOG.md`

- [ ] **Step 1: Update docs** per Global Constraints R4/spec R4.
- [ ] **Step 2: Verify stale references** with grep for old rubric weights, `interview-turn-5`, twelve/12 challenges, 18-competency wording, four non-coding types/remaining four shares; only historical specs/plans/old DECISION_LOG rows may retain old wording.
- [ ] **Step 3: Run full gates** `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build` from `web/`; `dotnet test -v:q` from root. Report known 4 skips.
- [ ] **Step 4: Commit:** `git add docs && git commit -m "docs(career-profiles): document all-profile parity refresh"`.
