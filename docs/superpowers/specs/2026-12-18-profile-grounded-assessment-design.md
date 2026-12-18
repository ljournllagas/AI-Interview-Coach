# Profile-Grounded Assessment and Study Guidance

**Aligned-to:** _pending_

**Tier:** Full · **Status:** draft · **Branch:** phase-6-career-profile-learning (from main)

**Goal:** Make the authored Career Profile framework drive assessment and learning output: evaluation prompts receive competency descriptions and the judged-level expectation, report prompts receive competency descriptions and plan objectives, Prep Brief prompts receive the profile competency framework, and the client-side study prompt receives the Career Profile name, target-level expectations and rubric weights.

Product and domain context: `docs/CAREER_PROFILE_FRAMEWORK.md`, `docs/PRODUCT_SPEC.md` §7, `docs/AI_INTEGRATION.md`, `GLOSSARY.md`, `docs/DECISION_LOG.md` (D-065, D-071, D-082). No database schema change.

## 1. Requirements

**R1 - Evaluation prompt level guidance.** Extend `EvaluationPromptInput` (`src/InterviewCoach.Infrastructure/Interviews/EvaluationPrompts.cs`) with optional trailing parameters `string CompetencyDescription = ""` and `string LevelExpectation = ""`. `EvaluationPrompts.UserContent` inserts, immediately after the existing `Competency: {key}; question type: {type}.` line and before `Rubric dimensions:`:
- when trimmed `CompetencyDescription` is non-empty: `Competency description: {Safe(Truncate(trimmed, 1000))}`;
- when trimmed `LevelExpectation` is non-empty: `Expected at {JudgedLevel}: {Safe(Truncate(trimmed, 1000))}`.
Empty/whitespace values omit the corresponding line. `Truncate` uses the existing `(limit - 1) + "."` behaviour (surrogate-safe not required beyond existing prompt helper convention; add a private local helper consistent with `InterviewPrompts.Truncate`) and `Safe` keeps the existing untrusted-fence marker replacement. Bump `EvaluationPrompts.PromptVersion` to `answer-eval-5`. `AnswerEvaluationService.EvaluateAsync` loads, for `interview.CareerProfileVersionId` and `turn.CompetencyKey`, the `ProfileCompetencies` row's `Competency.Description` and `LevelExpectations` JSON (AsNoTracking; missing row or malformed JSON yields empty values, never fails evaluation), deserializes the level-expectation map with the existing web JSON options, selects the key equal to `judgedLevel` (trimmed; empty when absent/missing), and passes both strings. `PracticeDrillService` keeps the default empty strings (no profile lookup added). Update all stored/asserted prompt version expectations from `answer-eval-4` to `answer-eval-5`.

**R2 - Report prompt level guidance.** Bump `ReportPrompts.PromptVersion` to `report-4`. Extend `ReportPromptInput` with optional trailing `IReadOnlyDictionary<string, string>? CompetencyDescriptions = null`. In `ReportPrompts.UserContent`, under each `Plan coverage:` competency line (`- {key} ({displayName}): weight ..., targetTurns ...`) and before its `mapped skills:` line, add:
- when trimmed `competency.Objective` is non-empty: `  objective: {Safe(Truncate(trimmed, 1000))}`;
- when `CompetencyDescriptions` has a matching key with non-blank trimmed value: `  description: {Safe(Truncate(trimmed, 1000))}`.
Existing plan-coverage and mapped-skills lines keep their current format. `ReportService.GenerateClaimedAsync` loads a dictionary of `ProfileCompetencies` for the interview's `CareerProfileVersionId`: competency key to `Competency.Description` (AsNoTracking; missing/empty yields empty dictionary, never fails report generation), and passes it. Update all asserted prompt versions from `report-3` to `report-4`.

**R3 - Prep Brief profile framework.** Add record `PrepBriefFrameworkCompetency(string Key, string DisplayName, string Category, decimal CoverageWeight, string Description, IReadOnlyDictionary<string, string> LevelExpectations)` in `PrepBriefPrompts.cs`; add optional trailing `IReadOnlyList<PrepBriefFrameworkCompetency>? FrameworkCompetencies = null` to `PrepBriefPromptInput`. Bump `PrepBriefPrompts.PromptVersion` to `prep-brief-5`. Add `MaxFrameworkCharacters = 6000`, `MaxFrameworkDescriptionCharacters = 500`, `MaxFrameworkExpectationCharacters = 300`, `MaxFrameworkDisplayNameCharacters = 160`, `MaxFrameworkCategoryCharacters = 120`, `MaxFrameworkKeyCharacters = 120`. After the existing `Progress evidence:` fenced block and before the closing instructions in `PrepBriefPrompts.UserContent`, emit a sixth fenced untrusted block:
```
Career Profile framework:
<lines or "No competency framework available.">
```
Lines per framework competency in supplied order: `- {Safe(Truncate(Key, 120))} ({Safe(Truncate(DisplayName, 160))}) [{Safe(Truncate(Category, 120))}] weight {weight formatted with "0.###" invariant}: {Safe(Truncate(Description, 500))}` followed by `  junior: {Safe(Truncate(value, 300))} | mid: ... | senior: ... | architect: ...` taking each expectation value from `LevelExpectations` (missing/null as empty string before truncation). The block's body is `Safe(Truncate(renderedLines, MaxFrameworkCharacters))`; when `FrameworkCompetencies` is null/empty the body is `No competency framework available.` The prompt has exactly six BEGIN and six END fence lines in all cases. `PrepBriefService.LoadContextAsync` loads `ProfileCompetencies` for `profile.VersionId` ordered by `SortOrder`, projecting `Competency.CompetencyKey`, `Competency.DisplayName`, `Competency.Category`, `CoverageWeight`, `Competency.Description`, `LevelExpectations`; deserialize each `LevelExpectations` JSON with web JSON options (malformed -> empty dictionary, never fails generation) and pass the list. Update all asserted prompt versions from `prep-brief-4` to `prep-brief-5` and fence-count assertions from 5 to 6.

**R4 - Study prompt profile, expectations and rubric.** In `web/src/lib/interviews/study-prompt.ts`:
- Export `StudyCompetencyGuidance = { competencyKey: string; description: string; levelExpectations: Record<string, string | null | undefined> }`. Extend `StudyPromptInput` with optional `profileName?: string` and `competencyGuidance?: StudyCompetencyGuidance[]` (default missing/empty).
- Study level selection: `interview.targetLevel === "ai_assessed"` uses `report.assessedLevel` when it is one of `junior|mid|senior|architect`, else `interview.startingLevel`; any other `targetLevel` that is one of the four uses it, else `interview.startingLevel`.
- Inside the untrusted `## Interview context` block, immediately after `- Target role: ...` add `- Career Profile: {safeData(profileName)}` only when `profileName` has substance; omit otherwise. After the Interview context block and before `## Strengths to keep`, include `## Target-level expectations` only when at least one coverage competency (`interview.coverage` in coverage order) matches a guidance entry with non-blank description or non-blank expectation at the study level: lines `- **{safeData(displayName)}** ({safeData(competencyKey)}): {safeData(description)}` (description rendered as `Not specified.` when blank) and `  Expected at {levelLabel(studyLevel)}: {safeData(expectation)}` (omitted when blank). Expectation lookup uses `levelExpectations[studyLevel]`. All values pass through `safeData`. When no entries match, omit the section.
- After the Interview context block, include `## Rubric weights` only when `report.dimensions` is non-empty: lines `- {safeData(displayName)}: {weight%}` where weight percentage uses `Math.round(weight * 1000) / 10` formatted without trailing `.0` (`35%`, `5.5%`). Keep the existing marker scrub and single untrusted fence.
- Plumbing: `InterviewPage` (`web/src/app/(app)/interviews/[id]/page.tsx`) when `interview.status === "ended"` fetches `/api/v1/career-profiles/${encodeURIComponent(interview.careerProfileKey)}/competencies` in parallel with the transcript, tolerating any failure as `undefined`; maps `competencies` to `StudyCompetencyGuidance[]` (`competencyKey = key`, `description`, `levelExpectations`) and passes them plus `profileName` through `InterviewRoom` to `ReportView`; `InterviewRoom` and `ReportView` accept optional `profileName?: string` and `competencyGuidance?: StudyCompetencyGuidance[]` and forward them to `buildStudyPrompt`. Existing callers omit them and keep working.

**R5 - Tests, documentation and gates.** Unit tests: `EvaluationPromptsTests` (description/expectation lines present when supplied, omitted when blank, fence marker escaped, truncation at 1000, `answer-eval-5`); `ReportPromptsTests` (objective line, description line from map, omitted when blank/missing, fence marker escaping, `report-4`); `PrepBriefPromptsTests` (`prep-brief-5`, sixth fence block present/empty fallback, line caps/truncation, marker escaping, total `MaxFrameworkCharacters` cap, malformed/missing expectations compact empty values). Integration tests: `EvaluationTests` stored prompt version `answer-eval-5` and prompt contains the dotnet competency description and judged-level expectation; `ReportTests` stored prompt version `report-4` and prompt contains plan objective and competency description; `PrepBriefTests` stored prompt version `prep-brief-5` and generated UserContent contains framework block with a real dotnet competency key/description/expectation; update `PracticeDrillTests`/`PrepBriefPracticeTests` stored `answer-eval-4` expectations to `answer-eval-5`; ensure existing hashes/regeneration assertions stay valid. Web tests: `study-prompt.test.ts` for profile name line, target-level expectations (normal level and ai_assessed assessedLevel fallback), missing guidance omits section, blank description/expectation handling, rubric weights formatting and omitted when empty, marker scrubbing; `report-view.test.tsx` or `interview-room.test.tsx` pass-through/rendered study prompt includes guidance; `interview-page.test.tsx` ended interview requests competencies endpoint and tolerates failure (ready/active do not request it). Docs: update `docs/AI_INTEGRATION.md` prompt versions and prompt-context descriptions (`answer-eval-5`, `report-4`, `prep-brief-5`, study prompt profile/expectations/rubric), `docs/API_SPEC.md` Prep Brief prompt-version references to `prep-brief-5`, `docs/PRODUCT_SPEC.md` §7 assessment/learning text, append `docs/DECISION_LOG.md` D-083; `GLOSSARY.md` keeps existing terms, no new term required. Full gates: `dotnet test`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`.

## 2. Design

- Backend context remains snapshotted by referencing the interview's immutable `CareerProfileVersionId`; report/evaluation read the profile version's competency rows (never the mutable current profile) so historical interviews stay consistent. Deserialization failures degrade to empty guidance rather than failing evaluations/reports.
- Prompt versions bump because prompt text changes (`answer-eval-5`, `report-4`, `prep-brief-5`), following existing `PromptVersion` conventions; stored rows keep old versions.
- Prep Brief gains one additional fenced untrusted block so the existing five-block structure and marker-safety discipline stay explicit; tests update fence counts.
- The study prompt stays client-side and deterministic; the report page/server fetches the existing competencies endpoint (best-effort) and passes bounded guidance props, preserving the single untrusted-data fence in the generated prompt.
- No API payload shape change, no database/schema/migration change, no consent version change (competency descriptions/expectations are server-owned Career Profile content; existing AI consent notice covers Career Profile context).

## 3. Decisions

- Read competency descriptions/expectations from the interview's `CareerProfileVersionId` at evaluation/report time instead of changing the stored plan JSON. (default)
- Missing or malformed profile competency guidance degrades to empty strings/maps; never fail evaluation/report generation. (default)
- Evaluation guidance uses `judgedLevel` expectation; report guidance prints existing plan `Objective` plus competency description. (default)
- Prep Brief framework block is a new sixth untrusted fence capped at 6000 chars with per-field caps; absent framework emits the fixed fallback line. (default)
- Study prompt includes Career Profile name, target-level expectations (matching coverage order) and rubric weights only when supplied/non-empty; uses `assessedLevel` for `ai_assessed` when valid, else `startingLevel`. (default)
- Interview page fetches competencies only for ended interviews, in parallel with transcript, any failure ignored. (default)

## 4. Out of scope

- Database schema/migration changes; storing guidance snapshots in `interviews`/`reports`.
- Exposing rubric anchors/evidence requirements or hidden plan fields in public APIs.
- Changing `ai_assessed` fixed-`mid` planning/judging behavior, adding behavioral question types, or profile-specific rubric weights (later enhancements).
- Changing study prompt UI layout, clipboard/download behavior, or report schema.
- Adding profile guidance to practice drills (uses default empty guidance).

## 5. Verification approach

- Unit tests listed in R5 for the three prompt builders and the study prompt; integration tests assert stored versions and prompt content for evaluation/report/Prep Brief plus updated fence/version assertions.
- Web tests for study prompt, report view/interview room pass-through and interview page ended interview fetch/tolerance.
- Gates: full `dotnet test`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`; verify no remaining `answer-eval-4`/`report-3`/`prep-brief-4` current prompt references in `src` and docs except historical decision rows.
