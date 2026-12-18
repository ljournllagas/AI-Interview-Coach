# Profile-Grounded Assessment and Study Guidance Implementation Plan

**Aligned-to:** _pending_

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to work through this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first - it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Feed authored Career Profile competency descriptions and level expectations into evaluation prompts, report prompts, Prep Brief prompts and the client-side study prompt; bump prompt versions (`answer-eval-5`, `report-4`, `prep-brief-5`) and keep all tests/docs consistent.

**Architecture:** Backend services read immutable `ProfileCompetencies` rows by `CareerProfileVersionId` (evaluation/report) or `ProgressProfileContext.VersionId` (Prep Brief) and pass optional guidance into prompt builders with bounded escaping/truncation. Prep Brief gains a sixth fenced untrusted framework block. The web interview page best-effort fetches the current published competencies for ended interviews and forwards bounded guidance via `InterviewRoom`/`ReportView` into `buildStudyPrompt`. No DB schema/migration or public API shape change.

**Tech Stack:** .NET 10 Minimal APIs, EF Core 10, xUnit v3 + Testcontainers, Next.js App Router, TypeScript, Vitest + React Testing Library.

**Spec:** `docs/superpowers/specs/2026-12-18-profile-grounded-assessment-design.md`
**Branch:** phase-6-career-profile-learning (from main) - final review MERGE_BASE: `git merge-base main HEAD` (if `origin/main` exists and `main` is behind it, use `origin/main`).

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says - append or strike, confirmed with the user - and commit as `spec(profile-grounded-assessment): rulings reconciled - <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with full "Rulings I made" list in commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- No AI attribution/tool names in commits/code/comments; no workflow/plan/AC references in code/comments/test names; imperative commit subjects <=72 chars; never push/deploy. Commands from `web/`: `npx vitest run <paths>`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`; root: `dotnet test -v:q` (no `--nologo`).
- Truncation convention everywhere in R1/R2/R4: after trimming, values with length <= limit are unchanged; longer values become first `limit - 1` characters + literal `.`. Do not use `InterviewPrompts.Truncate` (it appends `…`-style different behaviour); implement/prefer `PrepBriefPrompts.Truncate`-equivalent private helper.
- R1 Evaluation: Add shared helper `src/InterviewCoach.Infrastructure/Interviews/ProfileCompetencyGuidance.cs` with public static `ParseLevelExpectations(string? json): IReadOnlyDictionary<string, string?>` (null/blank/malformed JSON or non-object -> empty dictionary using web JSON options; no throw; string values kept, null/non-string values stored as null or omitted) and `ExpectationFor(IReadOnlyDictionary<string, string?>? expectations, string? level): string` (trimmed key lookup, missing/null/blank -> `""`). `EvaluationPromptInput` optional trailing `string CompetencyDescription = ""`, `string LevelExpectation = ""`. `EvaluationPrompts.UserContent` after `Competency: ...; question type: ...` line adds (when trimmed non-empty): `Competency description: {Safe(Truncate(trimmed, 1000))}` and `Expected at {JudgedLevel}: {Safe(Truncate(trimmed, 1000))}`; `Safe` keeps fence marker replacement. `EvaluationPrompts.PromptVersion = "answer-eval-5"`. `AnswerEvaluationService` loads `ProfileCompetencies` AsNoTracking for `CareerProfileVersionId == interview.CareerProfileVersionId && Competency.CompetencyKey == turn.CompetencyKey` selecting `Competency.Description`, `LevelExpectations`; missing row -> empty description + empty expectation; malformed LevelExpectations JSON -> empty expectation map via `ProfileCompetencyGuidance.ParseLevelExpectations`; `LevelExpectation = ProfileCompetencyGuidance.ExpectationFor(map, judgedLevel)`. Pass to `new EvaluationPromptInput(...)`; `PracticeDrillService` keeps defaults. Update current-step prompt version assertions from `answer-eval-4` to `answer-eval-5` (unit `EvaluationPromptsTests`, integration `EvaluationTests`, `PracticeDrillTests`, `PrepBriefPracticeTests` where evaluating now; leave historical seeded rows named `answer-eval-4` only where they represent old stored data).
- R2 Report: `ReportPromptInput` optional trailing `IReadOnlyDictionary<string, string>? CompetencyDescriptions = null`; `ReportPrompts.PromptVersion = "report-4"`; in Plan coverage loop after header line and before mapped skills: `  objective: {Safe(Truncate(trimmed, 1000))}` when `competency.Objective` trimmed non-empty; `  description: {Safe(Truncate(trimmed, 1000))}` when map has key with non-blank trimmed value. `ReportService.GenerateClaimedAsync` loads dictionary `CompetencyKey -> Competency.Description` for interview's `CareerProfileVersionId` AsNoTracking (empty dictionary on none), passes to `ReportPromptInput`. Update current `report-3` assertions to `report-4`.
- R3 Prep Brief: add `PrepBriefFrameworkCompetency(string Key, string DisplayName, string Category, decimal CoverageWeight, string Description, IReadOnlyDictionary<string, string?> LevelExpectations)` in `PrepBriefPrompts.cs`; add optional trailing `IReadOnlyList<PrepBriefFrameworkCompetency>? FrameworkCompetencies = null` to `PrepBriefPromptInput`. `ProfileCompetencyGuidance.ParseLevelExpectations` already returns `IReadOnlyDictionary<string, string?>`, so pass its result directly without conversion; absent keys and null values render as empty strings before truncation. Constants: `MaxFrameworkCharacters=6000`, `MaxFrameworkDescriptionCharacters=500`, `MaxFrameworkExpectationCharacters=300`, `MaxFrameworkDisplayNameCharacters=160`, `MaxFrameworkCategoryCharacters=120`, `MaxFrameworkKeyCharacters=120`. `PromptVersion = "prep-brief-5"`. After the existing `Progress evidence:` fenced block's `EndData` and trailing blank line, and before closing instructions, emit outside the fence `builder.AppendLine("Career Profile framework:");`, then a sixth fenced untrusted block whose body:
  - when framework null/empty: `No competency framework available.`
  - else lines `- {Safe(Truncate(Key,120))} ({Safe(Truncate(DisplayName,160))}) [{Safe(Truncate(Category,120))}] weight {CoverageWeight.ToString("0.###", InvariantCulture)}: {Safe(Truncate(Description,500))}`
    then `  junior: {Safe(Truncate(value,300))} | mid: {Safe(Truncate(value,300))} | senior: {Safe(Truncate(value,300))} | architect: {Safe(Truncate(value,300))}` where missing/null values become `""` before truncation.
  Body line endings normalized with existing `.ReplaceLineEndings("\n")`; body capped with `Safe(Truncate(rendered, 6000))`; exactly six BEGIN/END fence lines always. `PrepBriefService.LoadContextAsync` loads `ProfileCompetencies` for `profile.VersionId` ordered by `SortOrder`, selecting key/displayName/category/coverageWeight/description/levelExpectations; parse each `LevelExpectations` JSON via `ProfileCompetencyGuidance.ParseLevelExpectations` (malformed/null -> empty map, never throws) into nullable string dictionary (missing entries -> null), pass list. Update all current `prep-brief-4` version assertions to `prep-brief-5`, all fence-count assertions 5 -> 6, and test input helpers/records as needed. Leave historical decision rows/stored seed fixtures only where they represent old stored data (if GET-latest matching requires current version, update those seeds too).
- R4 Study prompt: `web/src/lib/interviews/study-prompt.ts` exports `StudyCompetencyGuidance = { competencyKey: string; description: string; levelExpectations: Record<string, string | null | undefined> }`. `StudyPromptInput` optional `profileName?: string`, `competencyGuidance?: StudyCompetencyGuidance[]`. Study level: if `targetLevel === "ai_assessed"` use `report.assessedLevel` when in four levels else `startingLevel`; else if targetLevel in four use it, else `startingLevel`. Inside untrusted data order: existing `## Interview context` (add `- Career Profile: {safeData(profileName)}` right after Target role when substance) -> optional `## Target-level expectations` -> optional `## Rubric weights` -> `## Strengths to keep` -> rest. Expectations included only when at least one `interview.coverage` item (coverage order) joins guidance by `competencyKey === guidance.competencyKey` with non-blank description/expectation; displayName and competencyKey from coverage item; line `- **{safeData(displayName)}** ({safeData(competencyKey)}): {description}` where description = `safeData(description)` capped 500 (blank -> `Not specified.`), and `  Expected at {levelLabel(studyLevel)}: {expectation}` omitted when blank (expectation from `guidance.levelExpectations[studyLevel]`, `safeData` + cap 300). Caps: same `(cap-1)` chars + `.` after safeData/trim. Omit section when no matched entries. Rubric weights after expectations (or interview context if expectations omitted) and before Strengths; included only when `report.dimensions.length > 0`, lines `- {safeData(displayName)}: {weight}` where weight = `Math.round(weight*1000)/10` formatted `%` without `.0` (`35%`, `5.5%`). Keep single BEGIN/END fence.
  - Plumbing: `InterviewPage` imports `CareerProfileCompetencies` from `@/lib/career-profiles/types` and `StudyCompetencyGuidance` from `@/lib/interviews/study-prompt`. Keep the existing `if (interview.status !== "ready")` transcript fetch for every non-ready status; inside that branch, when `interview.status === "ended"`, fetch transcript and `serverApiJson<CareerProfileCompetencies>(\`/api/v1/career-profiles/${encodeURIComponent(interview.careerProfileKey)}/competencies\`).catch(() => null)` in one `Promise.all`; for active/paused/interrupted/abandoned/expired keep transcript-only fetch (no competencies call). Map `competencies?.competencies.map(item => ({ competencyKey: item.key, description: item.description, levelExpectations: item.levelExpectations }))`; pass existing `profileName` and new `competencyGuidance` to `InterviewRoom`. `InterviewRoom` already accepts `profileName?: string`; add optional `competencyGuidance?: StudyCompetencyGuidance[]` and forward both `profileName` and `competencyGuidance` to `ReportView`. `ReportView` props add optional `profileName?: string`, `competencyGuidance?: StudyCompetencyGuidance[]`; pass both to `buildStudyPrompt`. Existing callers/tests without props keep working.
- R5 Docs: `docs/AI_INTEGRATION.md` update prompt versions/context (`answer-eval-5`, `report-4`, `prep-brief-5`, study prompt profile/expectations/rubric); `docs/API_SPEC.md` update current `answer-eval-4`→`answer-eval-5`, `report-3`→`report-4`, Prep Brief paragraph to `prep-brief-5` + six fenced blocks + framework block and any current version refs, leaving historical decision rows untouched; `docs/SECURITY_PRIVACY.md` AI-data inputs mention competency descriptions/level expectations/framework; `docs/PRODUCT_SPEC.md` §7 assessment/learning text; append `docs/DECISION_LOG.md` D-083; `GLOSSARY.md` unchanged (single existing terms).

## Review Focus

1. Evaluation guidance loading/deserialization fallback, prompt line format/escaping/1000 truncation, `answer-eval-5` propagation across tests.
2. Report objective/description lines, escaping/truncation, `report-4` propagation.
3. Prep Brief sixth fence, exact line format/caps/null handling, `prep-brief-5` and 5→6 fence-count updates.
4. Study prompt study-level selection, section order, caps, escaping, omitted sections; InterviewPage/InterviewRoom/ReportView prop plumbing and ended-only fetch failure tolerance.
5. Docs stale prompt-version/fence/security-input updates, full gates.

---

### Task 1: Evaluation prompt guidance and service loading

**Covers:** R1

**Files:**
- Create: `src/InterviewCoach.Infrastructure/Interviews/ProfileCompetencyGuidance.cs`
- Modify: `src/InterviewCoach.Infrastructure/Interviews/EvaluationPrompts.cs`
- Modify: `src/InterviewCoach.Infrastructure/Interviews/AnswerEvaluationService.cs`
- Modify: `tests/InterviewCoach.UnitTests/Interviews/EvaluationPromptsTests.cs`
- Create: `tests/InterviewCoach.UnitTests/Interviews/ProfileCompetencyGuidanceTests.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Interviews/EvaluationTests.cs`, `PracticeDrillTests.cs`, `PrepBriefPracticeTests.cs` (current prompt-version assertions only)

**Interfaces:** per Global Constraints R1. `EvaluationPrompts.Truncate` private helper semantics `(limit-1)` chars + `.` after trim; `Safe` unchanged. `ProfileCompetencyGuidance.ParseLevelExpectations`/`ExpectationFor` are public static and unit-tested directly.

- [ ] **Step 1: Write failing unit tests**:
  - `ProfileCompetencyGuidanceTests`: `ParseLevelExpectations` returns empty for null/blank/malformed JSON/JSON array/number; parses valid object with string values; null/non-string values skipped/empty; `ExpectationFor` trims level key, returns `""` for null map, missing key, null/blank value, and returns value for `"mid"` etc.
  - `EvaluationPromptsTests`: `Input` helper gains optional trailing `description = ""`, `expectation = ""` (existing tests unaffected; new tests pass explicit values).
  - `Prompt_includes_competency_description_and_level_expectation`: content contains `Competency description: ...` and `Expected at mid: ...`, both before `Rubric dimensions:`; version `answer-eval-5` (update existing assertion).
  - `Prompt_omits_blank_guidance_lines`: whitespace description/expectation -> no `Competency description:`/`Expected at` lines.
  - `Guidance_escapes_fence_markers_and_truncates_at_1000`: description containing END/BEGIN markers -> content has one BEGIN and one END, `[data marker removed]`; 1000-char value unchanged; 1001-char value replaced by 999 chars + `.` (assert exact length/prefix/suffix).
- [ ] **Step 2: Write failing integration tests** in `EvaluationTests`:
  - Update existing stored-row `PromptVersion` assertion at line 34 from `answer-eval-4` to `answer-eval-5`.
  - Add `Evaluate_includes_profile_guidance_in_prompt`: seed interview explicitly with `profileKey: "dotnet-backend-engineer"` (the `SeedInterviewAsync` default `null` picks `ai-engineer`, which has no `dotnet.*` competency) and a turn whose competency exists in that profile; assert evaluation call `UserContent` contains `Competency description: {expectedDescription}` and `Expected at {judgedLevel}: {expectedExpectation}` loaded from the DB competency row.
  - Add `Evaluate_ignores_malformed_level_expectations`: with a dotnet interview/turn, read the original `ProfileCompetencies.LevelExpectations` string for that competency, set it to `"{not json"` in DB, evaluate inside `try`, and restore the original string in `finally` (fresh context `ExecuteUpdateAsync`); request succeeds, stored version `answer-eval-5`, prompt contains `Competency description:` but no `Expected at` line.
  - Update current `answer-eval-4` assertions in `PracticeDrillTests` (evaluation row prompt version) and `PrepBriefPracticeTests` (drill evaluation prompt version) to `answer-eval-5`; leave seeded historical rows unchanged unless they assert new evaluation.
- [ ] **Step 3: Implement** `ProfileCompetencyGuidance`, `EvaluationPrompts`, `AnswerEvaluationService` per Global Constraints; run `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~EvaluationPromptsTests|FullyQualifiedName~ProfileCompetencyGuidanceTests"` and `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~EvaluationTests|FullyQualifiedName~PracticeDrillTests|FullyQualifiedName~PrepBriefPracticeTests"`.
- [ ] **Step 4: Commit:** `git add src tests && git commit -m "feat(evaluation): include profile level guidance in prompts"`.

---

### Task 2: Report prompt guidance and service loading

**Covers:** R2

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Interviews/ReportPrompts.cs`
- Modify: `src/InterviewCoach.Infrastructure/Interviews/ReportService.cs`
- Modify: `tests/InterviewCoach.UnitTests/Interviews/ReportPromptsTests.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Interviews/ReportTests.cs`

**Interfaces:** per Global Constraints R2. `ReportPrompts.Truncate` private helper same convention; `ReportService` description dictionary query AsNoTracking.

- [ ] **Step 1: Write failing unit tests** in `ReportPromptsTests`: `Input` helper gains optional descriptions dictionary (default null); add a blank-objective `Plan()` variant (e.g. `Plan(string? objective = "objective text")` with `"other objective"` for second competency or optional second objective) so blank-objective tests can be built. Add:
  - `Prompt_includes_plan_objective_and_competency_description`: objective and description lines appear under `- c0 (C Zero): ...` before `mapped skills: async-await, cancellation`; `ReportPrompts.PromptVersion == "report-4"`.
  - `Prompt_omits_blank_objective_and_description`: blank objective/empty map omit lines; existing version assertion updated to `report-4`.
  - `Objective_and_description_escape_markers_and_truncate_at_1000`: marker escaping and 1000/1001 truncation exact as R1.
- [ ] **Step 2: Write failing integration test** in `ReportTests`: generated row `PromptVersion` `report-4` (update existing assertion); generated report call `UserContent` contains `objective:` for a covered plan competency with non-empty objective and `description:` matching that profile version competency's Description from DB. Add a degradation case: read the original `CareerCompetencies.Description` for that competency, set it to `""` in DB, generate in `try`, restore the original description in `finally` (fresh context `ExecuteUpdateAsync`); generation still succeeds with `report-4` and omits `description:` line for it. Existing `report-3` assertions updated.
- [ ] **Step 3: Implement** `ReportPrompts` + `ReportService`; run `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~ReportPromptsTests"` and `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~ReportTests"`.
- [ ] **Step 4: Commit:** `git add src tests && git commit -m "feat(reports): include competency descriptions in report prompt"`.

---

### Task 3: Prep Brief profile framework block

**Covers:** R3

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/PrepBriefs/PrepBriefPrompts.cs`
- Modify: `src/InterviewCoach.Infrastructure/PrepBriefs/PrepBriefService.cs`
- Modify: `tests/InterviewCoach.UnitTests/PrepBriefs/PrepBriefPromptsTests.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/PrepBriefs/PrepBriefTests.cs`, `PrepBriefPracticeTests.cs` (current `prep-brief-4`/fence assertions when generating current prompts; keep historical seeds where applicable)

**Interfaces:** per Global Constraints R3. Tests update existing `5` fence counts to `6` where asserting `PrepBriefPrompts.UserContent` output; add tests:
- `Prompt_uses_prep_brief_5_and_emits_empty_framework_block`: Input() default no framework -> version `prep-brief-5`, label `Career Profile framework:` present after Progress evidence block and before sixth fence, 6 fence pairs, block body `No competency framework available.`, block order after progress evidence before closing instructions.
- `Framework_block_formats_caps_escapes_and_handles_null_expectations`: fixture framework with key/display/category/description/expectations including null and oversized values; assert exact format line/weight `0.###`, expectation ` | ` separators, null/missing -> empty between separators, caps 120/160/500/300 truncation with `.` at cap, marker escaping, total body length <= 6000 and truncation when many entries.
- `Framework_block_shows_empty_expectation_slots_for_empty_dictionary`: framework competency with `LevelExpectations = new Dictionary<string, string?>()` renders line `  junior:  | mid:  | senior:  | architect: ` (empty values; malformed JSON parsing itself is covered by `ProfileCompetencyGuidanceTests` and the integration malformed case).
- `PrepBriefPromptInput` helper updated if needed; existing tests that assert `PrepBriefPrompts.UserContent` fence count `Assert.Equal(5...)` updated to 6.
- Integration `PrepBriefTests`: generated brief row PromptVersion `prep-brief-5` (update all current assertions), `ai.Calls` UserContent contains label `Career Profile framework:` and sixth block with real `dotnet.csharp-type-system` key and its description/expectation substring; expected hash remains derived from call.UserContent; update seeded fixture rows that must match current `PrepBriefPrompts.PromptVersion` in GET-latest tests from `prep-brief-4` to `prep-brief-5`. Add malformed-expectations integration case: read the original `ProfileCompetencies.LevelExpectations` for the first dotnet competency, set it to `"{not json"` in DB, generate in `try`, restore the original in `finally` (fresh context `ExecuteUpdateAsync`); generation still succeeds, version `prep-brief-5`, framework line shows empty expectation slots for that competency. Update `PrepBriefPracticeTests` current version seeds/assertions for latest reads to `prep-brief-5` where they exercise matching prompt version; update `PrepBriefPromptsTests` version assertion.
- [ ] **Step 1: Write failing unit/integration tests** as above, update fence/version assertions.
- [ ] **Step 2: Implement** prompt block/service loading per Global Constraints; run `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~PrepBriefPromptsTests"` and `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PrepBriefTests|FullyQualifiedName~PrepBriefPracticeTests"`.
- [ ] **Step 3: Commit:** `git add src tests && git commit -m "feat(prep-briefs): include profile framework in brief prompt"`.

---

### Task 4: Study prompt guidance and web plumbing

**Covers:** R4

**Files:**
- Modify: `web/src/lib/interviews/study-prompt.ts`
- Modify: `web/src/lib/interviews/study-prompt.test.ts`
- Modify: `web/src/app/(app)/interviews/[id]/page.tsx`
- Modify: `web/src/components/interviews/interview-page.test.tsx`
- Modify: `web/src/components/interviews/interview-room.tsx`
- Modify: `web/src/components/interviews/report-view.tsx`
- Test: `web/src/components/interviews/report-view.test.tsx` (or `interview-room.test.tsx` for pass-through)

**Interfaces:** per Global Constraints R4. Exact test additions:
- `study-prompt.test.ts`: extend interview helper to allow profileName? It picks from InterviewDetail keys; `buildStudyPrompt` accepts extra top-level props, not interview. Add tests:
  - `includes_profile_name_expectations_and_rubric_weights_in_order`: call with `profileName: "AI Engineer"`, coverage `[coverage()]`, guidance `[{ competencyKey: "docker.containers", description: "Containers description.", levelExpectations: { senior: "Senior expectation.", mid: "Mid expectation." } }]`, report dimensions `[dimension({ displayName: "Technical accuracy", weight: 0.35 }), dimension({ displayName: "Depth", weight: 0.055 })]`; assert prompt contains `- Career Profile: AI Engineer`, `## Target-level expectations`, `- **Docker and containers** (docker.containers): Containers description.`, `  Expected at Senior: Senior expectation.`, `## Rubric weights`, `- Technical accuracy: 35%`, `- Depth: 5.5%`; assert index order interview context < target-level expectations < rubric weights < strengths.
  - `uses_assessed_level_for_ai_assessed_guidance`: targetLevel `ai_assessed`, startingLevel `senior`, report.assessedLevel `architect` -> expectation architect used and label Architect; invalid assessedLevel -> startingLevel fallback.
  - `omits_guidance_and_rubric_sections_when_missing`: no profileName/guidance/report dimensions -> no Career Profile/expectations/rubric sections.
  - `handles_blank_description_expectation_and_caps_and_marker_scrub`: blank description renders `Not specified.`, blank expectation omits expected line; oversized description/expectation capped at 500/300 with `.`; guidance containing END marker scrubbed to `[removed marker]` with one fence; only coverage items joined (non-coverage guidance ignored).
- `interview-page.test.tsx`: mock `@/components/interviews/interview-room` as a probe component exposing `data-profile` and `data-guidance` (JSON) so existing tests still render; add `endedInterview` fixture and tests:
  - `ended_interview_requests_competencies_and_passes_guidance`: mock `/career-profiles/{key}/competencies` response with key/description/levelExpectations; assert requested path and probe guidance contains `competencyKey`/`description`/`levelExpectations`, and profileName passed when `/career-profiles` returns matching display name.
  - `ended_interview_tolerates_competencies_failure`: competencies path rejects; page renders and probe receives undefined/absent guidance; ready/active tests assert competencies path not requested.
- `report-view.test.tsx`: extend `renderReport` options with `profileName?`, `competencyGuidance?`; add one test rendering completed report with coverage `[ { competencyKey: "system-design", displayName: "System design", weight: .25, minutes: 10 } ]`, report details, `profileName: "AI Engineer"`, guidance with description/expectation; assert study preview `#report-study pre` text includes Career Profile/expectations/rubric.
- `interview-room.test.tsx`: add one test rendering ended room directly (not via `renderRoom`) as `<InterviewRoom transcript={transcriptOf("ended", [turn(...)], { coverage: [{ competencyKey: "system-design", displayName: "System design", weight: 0.25, minutes: 10 }] })} profileName="AI Engineer" competencyGuidance={[{ competencyKey: "system-design", description: "Design description.", levelExpectations: { senior: "Senior design expectation." } }]} />` with existing ended `apiFetch` mock setup returning completed `reportView()`; wait for `#report-study pre` and assert preview text contains `- Career Profile: AI Engineer`, `Senior design expectation.` (study level is `senior` from transcript detail/report assessedLevel), and a rubric weight; this verifies InterviewRoom forwards existing `profileName` and new `competencyGuidance` to ReportView.
- [ ] **Step 1: Write failing web tests** as above.
- [ ] **Step 2: Implement** `study-prompt.ts` helpers/formatting and props; `InterviewPage` ended fetch/mapping; `InterviewRoom`/`ReportView` props forwarding.
- [ ] **Step 3: Run** `npx vitest run src/lib/interviews/study-prompt.test.ts src/components/interviews/interview-page.test.tsx src/components/interviews/report-view.test.tsx src/components/interviews/interview-room.test.tsx` from `web/`; fix until green.
- [ ] **Step 4: Commit:** `git add web/src && git commit -m "feat(reports): ground study prompt in profile expectations"`.

---

### Task 5: Documentation and full gates

**Covers:** R5

**Files:**
- Modify: `docs/AI_INTEGRATION.md`, `docs/API_SPEC.md`, `docs/SECURITY_PRIVACY.md`, `docs/PRODUCT_SPEC.md`, `docs/DECISION_LOG.md`; do not modify `GLOSSARY.md`.

- [ ] **Step 1: Update docs** per Global Constraints R5. Grep current-version refs (`answer-eval-4`, `report-3`, `prep-brief-4`) in those docs and update only current references (keep historical rows/decision-log history). In `API_SPEC.md` Prep Brief paragraph update `prep-brief-4`/five-block wording to `prep-brief-5`/six blocks incl. framework block and confirm hash/body ordering wording; Interviews/Practice Drills current prompt versions updated. Append D-083 summarizing prompt changes, caps/fallbacks, study plumbing, current-version study limitation, no schema/API shape/consent change, see `docs/superpowers/specs/2026-12-18-profile-grounded-assessment-design.md`.
- [ ] **Step 2: Verify** `rg -n "answer-eval-4|report-3|prep-brief-4" src docs` has no current prompt references (only historical decision rows/old fixtures if intentional; list any remaining in report) and exactly six fences in Prep Brief prompt unit tests pass.
- [ ] **Step 3: Run full gates** from `web/`: `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`; from root: `dotnet test -v:q`. All must pass (report existing 4 skipped tests as skips).
- [ ] **Step 4: Commit:** `git add docs && git commit -m "docs(assessment): document profile-grounded prompts and study guidance"`.
