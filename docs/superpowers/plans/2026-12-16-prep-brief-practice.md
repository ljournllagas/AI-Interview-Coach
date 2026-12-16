# Prep Brief Targeted Practice and Behavioral STAR Drills Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to work through this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first - it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Let candidates turn Prep Brief likely questions into Practice Drills without a prior ended Interview, add behavioral STAR evaluation guidance, and include evaluated drill outcomes in regenerated Prep Briefs.

**Architecture:** Extend `practice_drills` with nullable Interview source columns plus `source_prep_brief_id`/`source_question_index` guarded by a source-shape check constraint. `PracticeDrillService` snapshots a stored brief question by index, reuses the existing locked answer/evaluation pipeline, and projects brief-source fields in `PracticeDrillView`. `EvaluationPrompts` gains a behavioral-only STAR instruction; `PrepBriefPrompts` gains recent evaluated drill evidence placed first in its progress summary. The Prep Brief panel starts drills via a new POST route and navigates to the existing Practice Drill room, which renders a single-answer evaluation for brief drills.

**Tech Stack:** .NET 10 Minimal APIs, EF Core 10 + Npgsql (snake_case), xUnit v3 + Testcontainers, Next.js App Router, TypeScript, React Testing Library + Vitest.

**Spec:** `docs/superpowers/specs/2026-12-16-prep-brief-practice-design.md`
**Branch:** phase-4-enhancements (from main) - final review MERGE_BASE: `git merge-base main HEAD` (if `origin/main` exists and `main` is behind it, use `origin/main`).

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says - append or strike, confirmed with the user - and commit as `spec(prep-brief-practice): rulings reconciled - <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with the full "Rulings I made" list in the commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- Glossary terms: **Prep Brief**, **Practice Drill**, **Job Description**, **Resume**, **Career Profile**, **Progress**, **Report**, **Interview**. No new glossary rows; keep exactly one `Practice Drill` and one `Prep Brief` entry.
- No AI attribution/tool names in commits, code or comments; no workflow/plan/AC references in code, comments or test names; commit subject imperative <=72 chars; never push/deploy.
- Migration exactness (R1): alter `practice_drills` so `source_interview_id` and `source_turn_id` are nullable; add `source_prep_brief_id uuid NULL` FK to `prep_briefs(id)` ON DELETE CASCADE; add `source_question_index int NULL`; check constraint `ck_practice_drills_source` with `(source_interview_id IS NOT NULL AND source_turn_id IS NOT NULL AND source_prep_brief_id IS NULL AND source_question_index IS NULL) OR (source_interview_id IS NULL AND source_turn_id IS NULL AND source_prep_brief_id IS NOT NULL AND source_question_index IS NOT NULL)`; index `ix_practice_drills_source_prep_brief_id`. EF migration name `PrepBriefPracticeDrills`; update `docs/database/schema.sql` to match. Existing status/target_level/judged_level checks and FKs stay.
- Entities/contracts: `PracticeDrill` adds `Guid? SourcePrepBriefId` and `int? SourceQuestionIndex`; `SourceInterviewId`/`SourceTurnId` become `Guid?`. `PracticeDrillView` exact positional record: `(Guid Id, string Status, Guid? SourceInterviewId, Guid? SourceTurnId, string SourceInterviewTitle, string CareerProfileKey, string CareerProfileDisplayName, string CompetencyKey, string CompetencyDisplayName, string Question, string QuestionType, string TargetLevel, string JudgedLevel, string? Answer, Guid? AnswerId, DateTimeOffset? AnsweredAt, DateTimeOffset? EvaluatedAt, PracticeDrillEvaluationView? Evaluation, PracticeDrillOriginalView? Original, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, string SourceKind, Guid? SourcePrepBriefId, int? SourceQuestionIndex, Guid? SourceJobDescriptionId)`. `SourceKind` is `"interview"` or `"prep_brief"`.
- Brief drill creation (R2) order and errors: (1) `questionIndex` null or `< 0` -> 400 validation field `questionIndex` "Choose a likely question to practise."; (2) unknown brief -> 404 `PREP_BRIEF_NOT_FOUND` "Prep brief not found."; (3) AI consent not current -> 403 `CONSENT_REQUIRED` "AI consent is required."; (4) unreadable content (JSON exception, null result, null `likelyQuestions`, null entry, blank trimmed question, trimmed/lowercased kind not `technical`/`behavioral`) or index >= count -> 400 validation field `questionIndex` "Choose a likely question from this prep brief."; (5) no profile version -> 404 `CAREER_PROFILE_NOT_FOUND` "Career Profile not found.". New route `POST /api/v1/prep-briefs/{id:guid}/practice-drills` is authenticated and antiforgery-protected, accepts `{ questionIndex }`, returns 201 + `Location: /api/v1/practice-drills/{id}` + view, makes no AI call and writes no Interview/reservation/Progress/Prep Brief rows.
- Brief drill snapshot: `SourcePrepBriefId = brief.Id`, `SourceQuestionIndex = index`, `CareerProfileId = brief.CareerProfileId`, `CareerProfileVersionId` = current published version when present (status `published`, `VersionNumber == profile.CurrentVersionNumber`), else newest version ordered `VersionNumber` desc then `PublishedAt` desc, `Question` = trimmed stored question, `QuestionType` = trimmed/lowercased kind, `CompetencyKey = "prep-brief"`, `TargetLevel = "ai_assessed"`, `JudgedLevel = "mid"`, `Status = ready`. For brief drills view: `SourceInterviewId`, `SourceTurnId`, `Original` always null; `SourceInterviewTitle` = linked Job Description trimmed title or "Untitled job description"; `SourceJobDescriptionId` = linked JD id; `CompetencyDisplayName = "Prep brief question"`; `CareerProfileKey`/`CareerProfileDisplayName` from the brief's profile and the drill's snapshotted profile version. `ViewAsync` handles brief source before any source Interview/Turn/original lookup. Interview drills keep every existing value/behavior with `SourceKind = "interview"` and new fields null.
- Evaluation prompt (R4): `EvaluationPrompts.PromptVersion = "answer-eval-4"`; when `input.QuestionType == "behavioral"` append one line: "This is a behavioral interview question. Judge whether the answer gives a specific, believable example with the candidate's own actions and a clear result. In the improved answer, follow Situation, Task, Action, Result (STAR) structure." Non-behavioral prompts unchanged. Keep seeded fixture rows at `"answer-eval-3"`; update current-version assertions in `EvaluationPromptsTests`, `EvaluationTests`, `PracticeDrillTests`.
- Prep Brief prompt/evidence (R5): `PrepBriefPrompts.PromptVersion = "prep-brief-2"`. New record `PrepBriefDrillEvidence(string Question, string QuestionType, IReadOnlyList<string> Weaknesses, IReadOnlyList<string> DimensionScores)` placed alongside `PrepBriefPromptInput` in `src/InterviewCoach.Infrastructure/PrepBriefs/PrepBriefPrompts.cs` (namespace `InterviewCoach.Infrastructure.PrepBriefs`); `PrepBriefPromptInput` gains final parameter `IReadOnlyList<PrepBriefDrillEvidence> PracticeDrills`. Constants: `MaxPracticeDrills = 5`, `MaxDrillQuestionCharacters = 200`, `MaxDrillTypeCharacters = 40`, `MaxDrillWeaknesses = 3`, `MaxDrillWeaknessCharacters = 200`, `MaxDrillScores = 5`, `MaxDrillScoreCharacters = 80`. `PrepBriefService.LoadContextAsync` reads with `AsNoTracking()` up to 5 rows where `CareerProfileId == profile.ProfileId`, `Status == evaluated`, `Evaluation != null`, `EvaluatedAt != null`, ordered `EvaluatedAt` desc then `Id` desc; projection (question, questionType, evaluation). Deserialize `PracticeDrillEvaluationView` in try/catch (`JsonException`/`NotSupportedException` -> no weaknesses/scores, never fail); guard null deserialization results, null `Weaknesses`/`Dimensions` lists, null list entries, and null/blank dimension `DisplayName` so each contributes no weaknesses/scores without throwing (tolerant parsing or null guards); weaknesses trimmed, blank dropped, distinct ordinal, take 3; scores from dimensions where `Assessed && Score is not null` and non-blank trimmed `DisplayName`, format `$"{DisplayName.Trim()}: {Score.Value.ToString("0.0", InvariantCulture)}"`, take 5. `ProgressSummary` emits `Practice drills:` FIRST, before Career Profile/Completed reports/Dimension averages/Recurring gaps/Skills, exact format: empty -> `Practice drills: None.`; non-empty -> `Practice drills:` then per drill `- {Safe(Truncate(question.Trim(), 200))} ({Safe(Truncate(questionType.Trim(), 40))})`, `  Weaknesses: {up to 3 Safe(Truncate(w.Trim(), 200)) joined "; " or "None."}`, `  Scores: {up to 5 Safe(Truncate(s.Trim(), 80)) joined "; " or "None."}`. Whole summary still truncated to `MaxProgressCharacters = 4000`; prompt still exactly five fenced blocks. A newly evaluated drill is first and its entry is bounded well below 4000, so it always changes `UserContent`/`input_hash`.
- Content reader helper: one helper in Infrastructure.PrepBriefs catches `JsonException` and returns false for null/partial content, null `likelyQuestions`, null entry, blank trimmed question, or trimmed/lowercased kind not `technical`/`behavioral`.
- Web copy (R6/R7): panel root wrapper `id="prep-brief"` with `scroll-mt-32 xl:scroll-mt-24`; per-question button visible label `Practice this`, accessible name via `aria-label={`Practice this: ${question.question}`}`; busy visible label `Starting.`, `aria-busy="true"`, all practice buttons disabled, duplicate clicks ignored; POST body `{ questionIndex: index }`; success ``useRouter().push(`/practice/${created.id}`)``; error `userMessage(caught, "Couldn't start a practice drill. Try again.")` in `role="alert"`. Drill room back link for brief drills: `Back to prep brief` -> `/job-descriptions/{sourceJobDescriptionId}#prep-brief`; interview remains `Back to report` -> `/interviews/{sourceInterviewId}#report-questions`. Single-answer evaluated view condition is exactly `drill.original === null`: omit `Before and after`; card heading `Your answer` with `drill.answer`; card heading `Dimension scores` with list `aria-label="Dimension scores"`, each item `displayName`, `Score: {score.toFixed(1)}` when `assessed && score !== null` else `Score: Not assessed`, evidence text when non-blank; existing `What worked`, `What to improve`, `Stronger answer` remain. Whenever `drill.original !== null`, keep the existing `Before and after` comparison unchanged regardless of `sourceKind`. Brief `Try again` POSTs `/api/v1/prep-briefs/{sourcePrepBriefId}/practice-drills` with headers `Content-Type: application/json` and body `{ questionIndex: sourceQuestionIndex }`; interview route unchanged.
- Test commands: `dotnet test`; from `web/`: `npx vitest run <paths>`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`. Integration tests need Docker. Use xUnit v3 without `--nologo`.

## Review Focus

1. **Source-shape integrity and cascades.** Task 1 `Schema_accepts_prep_brief_source_and_cascades_from_brief`, `Schema_rejects_mixed_or_missing_source_shapes`; Task 4 cascade/delete tests.
2. **Validation order, readable-content boundary and zero AI writes.** Task 4 `Create_validation_order_and_unreadable_content_errors`, `Create_from_prep_brief_question_returns_ready_snapshot_without_ai_or_side_effects`.
3. **Behavioral STAR prompt only for behavioral and version bump.** Task 2 `Behavioral_prompt_includes_star_guidance_only_for_behavioral_questions`.
4. **Drill evidence survives 4000-char truncation and changes nested-GET matching.** Task 3 `Progress_summary_emits_practice_drills_first_and_bounds_entries`, integration drill-evidence test.
5. **Brief drill view and single-answer evaluation UI.** Task 4 answer/evaluate test asserting `original == null`, Task 6 room tests.

---

### Task 1: Practice Drill persistence extension and migration

**Covers:** R1

**Files:**
- Modify: `src/InterviewCoach.Domain/Interviews/PracticeDrill.cs`
- Modify: `src/InterviewCoach.Infrastructure/Persistence/Configurations/PracticeDrillConfiguration.cs`
- Create: migration `src/InterviewCoach.Infrastructure/Persistence/Migrations/<timestamp>_PrepBriefPracticeDrills.cs` (generated with Designer)
- Modify: `docs/database/schema.sql` (practice_drills block: nullable interview source columns, new columns, FK/index/check)
- Test: `tests/InterviewCoach.IntegrationTests/Persistence/PracticeDrillPersistenceTests.cs`

**Interfaces:**
- `PracticeDrill.SourceInterviewId` and `SourceTurnId` become `Guid?`; add `Guid? SourcePrepBriefId`, `int? SourceQuestionIndex`.
- Configuration: keep checks/FKs/indexes; add check `ck_practice_drills_source`; `HasIndex(drill => drill.SourcePrepBriefId)`; `HasOne<PrepBrief>().WithMany().HasForeignKey(drill => drill.SourcePrepBriefId).OnDelete(DeleteBehavior.Cascade)`.

- [ ] **Step 1: Write failing persistence tests** in `PracticeDrillPersistenceTests` (extend cleanup as needed; reuse published profile/version; seed JobDescription+Version or reuse existing test helpers from `PrepBriefPersistenceTests`):
  - `Schema_accepts_prep_brief_source_and_cascades_from_brief`: insert a Prep Brief row for a seeded Job Description/Version and the active profile; insert a `PracticeDrill` with null interview/turn, `SourcePrepBriefId = brief.Id`, `SourceQuestionIndex = 1`, `CompetencyKey = "prep-brief"`, `TargetLevel = "ai_assessed"`, `JudgedLevel = "mid"`; read it back; delete the Prep Brief via EF -> drill count 0.
  - `Schema_rejects_mixed_or_missing_source_shapes`: seed a valid Prep Brief row; on a fresh context (`ChangeTracker.Clear()` between attempts, both seeded with valid Interview/Turn and brief ids) attempt an Interview drill with `SourcePrepBriefId` set and an all-null source drill; both throw `DbUpdateException` with inner `PostgresException.SqlState == "23514"` (not FK errors).
- [ ] **Step 2: Run failing tests:** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PracticeDrillPersistenceTests"`. Expected: FAIL/compile.
- [ ] **Step 3: Implement entity/configuration/migration:** run `dotnet ef migrations add PrepBriefPracticeDrills -p src/InterviewCoach.Infrastructure -s src/InterviewCoach.Api -o Persistence/Migrations`; inspect that Up alters source columns nullable, adds columns/check/FK/index and nothing unrelated; Down drops FK/index/check/columns and restores non-null source columns. Update `docs/database/schema.sql` practice_drills definition to match exact constraint/FK/index names.
- [ ] **Step 4: Run:** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PracticeDrillPersistenceTests|FullyQualifiedName~PrepBriefPersistenceTests|FullyQualifiedName~InitialMigrationTests"`. Expected: PASS.
- [ ] **Step 5: Commit:** `git add src tests docs/database/schema.sql && git commit -m "feat(practice-drills): allow prep brief drill sources"`.

---

### Task 2: Behavioral STAR evaluation guidance

**Covers:** R4

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Interviews/EvaluationPrompts.cs`
- Test: `tests/InterviewCoach.UnitTests/Interviews/EvaluationPromptsTests.cs`
- Update assertions: `tests/InterviewCoach.IntegrationTests/Interviews/EvaluationTests.cs`, `tests/InterviewCoach.IntegrationTests/Interviews/PracticeDrillTests.cs` (current-version assertions only; keep seeded source fixture `"answer-eval-3"`)

**Interfaces:**
- `EvaluationPrompts.PromptVersion = "answer-eval-4"`.
- After the static-review conditional in `UserContent`, if `input.QuestionType == "behavioral"` append the exact STAR instruction from Global Constraints. Non-behavioral output unchanged.

- [ ] **Step 1: Write failing unit tests:** update version test to `answer-eval-4`; add `Behavioral_prompt_includes_star_guidance_only_for_behavioral_questions` asserting a behavioral input contains the exact instruction/`STAR`/`Situation, Task, Action, Result`, and `concept`/`live_voice` inputs do not contain that behavioral instruction.
- [ ] **Step 2: Run failing tests:** `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~EvaluationPromptsTests"`. Expected: FAIL.
- [ ] **Step 3: Implement** version bump + conditional instruction; update the two integration current-version assertions to `answer-eval-4`.
- [ ] **Step 4: Run:** `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~EvaluationPromptsTests"` and targeted integration `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~EvaluationTests|FullyQualifiedName~PracticeDrillTests"`. Expected: PASS.
- [ ] **Step 5: Commit:** `git add src tests && git commit -m "feat(eval): add behavioral STAR guidance to evaluation prompt"`.

---

### Task 3: Prep Brief drill evidence in prompts

**Covers:** R5

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/PrepBriefs/PrepBriefPrompts.cs` (add `PrepBriefDrillEvidence` record alongside `PrepBriefPromptInput`)
- Modify: `src/InterviewCoach.Infrastructure/PrepBriefs/PrepBriefService.cs`
- Test: `tests/InterviewCoach.UnitTests/PrepBriefs/PrepBriefPromptsTests.cs`
- Test: `tests/InterviewCoach.IntegrationTests/PrepBriefs/PrepBriefTests.cs`

**Interfaces:**
- `PrepBriefDrillEvidence(string Question, string QuestionType, IReadOnlyList<string> Weaknesses, IReadOnlyList<string> DimensionScores)` alongside `PrepBriefPromptInput` in `PrepBriefPrompts.cs`; `PrepBriefPromptInput` gains final `IReadOnlyList<PrepBriefDrillEvidence> PracticeDrills` parameter per Global Constraints.
- `PrepBriefPrompts.PromptVersion = "prep-brief-2"`; constants and `ProgressSummary` order/format per Global Constraints.
- `PrepBriefService.LoadContextAsync` populates `PracticeDrills` with the deterministic query/tolerant mapping per Global Constraints and passes it into `PrepBriefPromptInput`.

- [ ] **Step 1: Write failing unit tests** in `PrepBriefPromptsTests` (update `Input()` helper with `PracticeDrills: []`):
  - `Prompt_uses_prep_brief_2_and_emits_no_drills_line`: version `prep-brief-2`; progress block starts with `Practice drills: None.` followed by `Career Profile:`.
  - `Progress_summary_emits_practice_drills_first_and_bounds_entries`: construct 6 drills (to exercise max 5), first with empty weaknesses/scores and second with 4 weaknesses + 6 score strings and long values/markers; assert exact prefix ordering, exact `- question (behavioral)` / `  Weaknesses: ...; ...` / `  Scores: ...` formatting, max 5 drills, max 3 weaknesses, max 5 score strings, each 200/40/200/80 cap, marker escaping; still exactly five BEGIN/END fences.
  - Add `User_content_with_practice_drill_changes_hash_when_other_progress_is_oversized`: use the oversized 60-dimension `Input()` fixture, compute SHA-256 of `UserContent` with `PracticeDrills: []` and with a drill whose question/weaknesses/scores fill the entry; assert hashes differ and the progress block length still equals 4000 ending with `.` and contains the drill question/weakness/score (proves drill evidence survives truncation and changes the hash).
  - Update `User_content_truncates_oversized_progress_summary_and_includes_prompt_fields`: pass a drill and assert progress still ends at 4000 with `.` and contains the drill question.
- [ ] **Step 2: Write failing integration test** in `PrepBriefTests` (update prompt-version assertion `prep-brief-2`):
  - `Generate_includes_evaluated_practice_drills_and_invalidates_nested_get`: seed inputs and generate a brief (no drills) -> `oldId`; `GET /prep-briefs/{oldId}` and nested GET both 200. Insert 6 direct `practice_drills` rows for the profile with status `evaluated`, non-null `EvaluatedAt`, fixed questions `Q1`..`Q6` and fixed ids `0004`/`0005` for the shared-timestamp pair, sourced via a seeded brief, in exact order:
    - `Q1` newest (`t+5`), questionType `behavioral`, valid evaluation JSON with weaknesses `["  ", "Start with the result.", "  Start with the result.  ", "Explain the trade-off.", "Show the impact."]` and 9 dimensions in order: 6 valid assessed-true non-null-score non-blank-display entries (`Technical Accuracy: 8`, `Depth: 7`, `Communication: 9`, `Confidence: 6`, `Practical Application: 8`, `Problem Solving: 7`), then `Unassessed: 9` with `assessed:false`, `Null Score: 8` with `score:null`, and `  ` display name with `assessed:true, score:8`;
    - `Q2` (`t+4`) wrong-shape JSON `{"dimensions":"x","weaknesses":7}`;
    - `Q3` (`t+3`) stored JSON `null`;
    - `Q5` (`t+2`, id `...0005`) and `Q4` (`t+2`, id `...0004`) valid JSON with null lists `{"weaknesses":null,"dimensions":null}` and partial `{"dimensions":[{"assessed":true,"score":8}]}`;
    - `Q6` oldest (`t+1`) normal valid question/type, excluded by the 5-drill cap.
    Assert generation does not fail on any shape. Nested GET now 404 because the hash changed; POST generate -> 201 with new id and stored `PromptVersion == "prep-brief-2"`; parse the progress block of the last AI request `UserContent` and assert `Practice drills:` contains only the newest 5 entries in this exact order: `- Q1 (behavioral)`, `- Q2 (...)`, `- Q3 (...)`, `- Q5 (...)`, `- Q4 (...)` (exercises EvaluatedAt desc then Id desc), and does NOT contain `Q6`. For `Q1` assert exact lines `  Weaknesses: Start with the result.; Explain the trade-off.; Show the impact.` and `  Scores: Technical Accuracy: 8.0; Depth: 7.0; Communication: 9.0; Confidence: 6.0; Practical Application: 8.0` (no `Problem Solving`, `Unassessed`, `Null Score`, or blank-name score). For each of `Q2`, `Q3`, `Q5`, `Q4` assert its question line is present followed by `  Weaknesses: None.` and `  Scores: None.` with none of its raw JSON text in the prompt. `GET /prep-briefs/{oldId}` still 200 with the same view/id and unchanged stored row; assert no Interview/reservation rows created by generation.
- [ ] **Step 3: Run failing tests:** unit filter `PrepBriefPromptsTests`, integration filter `PrepBriefTests`. Expected: FAIL.
- [ ] **Step 4: Implement** prompt constants/record/summary/helper and service query/mapping per Global Constraints; keep total summary cap behavior.
- [ ] **Step 5: Run:** `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~PrepBriefPromptsTests"` and `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PrepBriefTests"`. Expected: PASS.
- [ ] **Step 6: Commit:** `git add src tests && git commit -m "feat(prep-briefs): include practice drill evidence in prompt"`.

---

### Task 4: Brief drill creation, view shape and API

**Covers:** R1 (entity wiring), R2, R3

**Files:**
- Create: `src/InterviewCoach.Infrastructure/PrepBriefs/PrepBriefContentReader.cs`
- Modify: `src/InterviewCoach.Application/Interviews/PracticeDrillContracts.cs` (add `PrepBriefDrillInput(int? QuestionIndex)` and extend `PracticeDrillView`)
- Modify: `src/InterviewCoach.Infrastructure/Interviews/PracticeDrillService.cs` (`CreateFromPrepBriefAsync`, `ViewAsync`, constructor uses existing deps only)
- Modify: `src/InterviewCoach.Api/Endpoints/PracticeDrillEndpoints.cs` (register POST route under `/api/v1/prep-briefs` with auth + antiforgery)
- Test: create `tests/InterviewCoach.IntegrationTests/PrepBriefs/PrepBriefPracticeTests.cs`

**Interfaces:**
- `PrepBriefContentReader.TryReadQuestion(string? content, int index, out string question, out string kind)` -> bool; returns false for `index < 0 || index >= likelyQuestions.Count`; catches `JsonException`; rejects null/partial content/list/entry, blank trimmed question, invalid trimmed/lowercased kind; on true returns normalized `question = entry.Question.Trim()` and `kind = entry.Kind.Trim().ToLowerInvariant()`; uses `JsonSerializerDefaults.Web`.
- `PracticeDrillService.CreateFromPrepBriefAsync(Guid briefId, PrepBriefDrillInput input, CancellationToken ct)` returns `Task<DocumentOutcome<PracticeDrillView>>`; validation order/errors/snapshot per Global Constraints. Profile version resolution: load profile by `brief.CareerProfileId` (missing profile or no version -> `ProgressErrors.CareerProfileNotFound`); find current published version where `CareerProfileId == brief.CareerProfileId && Status == "published" && VersionNumber == profile.CurrentVersionNumber`; fallback newest `CareerProfileVersion` ordered `VersionNumber` desc then `PublishedAt` desc; none -> `ProgressErrors.CareerProfileNotFound`.
- `ViewAsync` per Global Constraints; brief source short-circuits `SourceInterviewId`/`SourceTurnId`/`Original` as null before source lookups, resolves job title/id through `PrepBriefs -> JobDescriptionVersions -> JobDescriptions`, competency display "Prep brief question"; interview source unchanged.
- Route: `app.MapGroup("/api/v1/prep-briefs").RequireAuthorization()` POST `/{id:guid}/practice-drills` with `AntiforgerySetup.Filter`; handler calls `service.CreateFromPrepBriefAsync(id, input, ct)` and returns `DocumentResults.ToHttp(outcome, view => TypedResults.Created($"/api/v1/practice-drills/{view.Id}", view))`.

- [ ] **Step 1: Write failing integration tests** in `PrepBriefPracticeTests(ApiFactory factory) : IAsyncLifetime` with `[Collection("api")]`; cleanup in PrepBriefTests order (`prep_briefs`, `practice_drills`, then learning/skills/turns/interviews/documents/ledger/audit as needed) and reset app settings/developer profile consent. Seed helpers for a completed JD version, a Resume+ResumeVersion (resume document + version 1 for cascade tests), a Prep Brief row (content with technical + behavioral likely questions; optional `ResumeVersionId` for the resume case), and published active profile/version. Tests:
  - `Create_from_prep_brief_question_returns_ready_snapshot_without_ai_or_side_effects`: POST `{questionIndex = 1}` -> 201, Location, view sourceKind `prep_brief`, sourcePrepBriefId, sourceQuestionIndex 1, sourceJobDescriptionId, sourceInterviewTitle "Backend Engineer", sourceInterviewId/sourceTurnId/original null, careerProfileKey/displayName, competencyKey `prep-brief`, competencyDisplayName "Prep brief question", question "Tell me about a conflict.", questionType `behavioral`, targetLevel `ai_assessed`, judgedLevel `mid`, status ready; zero AI calls; GET `/practice-drills/{id}` same; DB no interviews/reservation/skill assessments; prep brief row unchanged.
  - `Create_validation_order_and_unreadable_content_errors`: isolated cases missing `{}` / negative index -> 400 field `questionIndex` "Choose a likely question to practise."; unknown brief -> 404 `PREP_BRIEF_NOT_FOUND`; consent outdated -> 403 `CONSENT_REQUIRED`; out-of-range, `not-json`, `{"summary":"x"}`, null/blank question, invalid kind -> 400 field `questionIndex` "Choose a likely question from this prep brief."; missing-profile-version fixture (insert career profile with no versions + brief row; in a `finally`/at test end delete the dependent Prep Brief row first, then the temp profile so the restrict FK never masks an assertion) -> 404 `CAREER_PROFILE_NOT_FOUND`; malformed JSON body -> 400; anonymous -> 401; signed-in missing antiforgery -> 400/antiforgery rejection as existing pattern. Add order cross-cases: `{}` + unknown brief -> 400 step 1; unknown brief + revoked consent -> 404 step 2; unreadable content + revoked consent -> 403 step 3; unreadable content + profile with no versions -> 400 step 4. After each failure assert drill count unchanged and zero AI calls.
  - `Answer_and_evaluate_brief_drill_uses_behavioral_prompt_and_no_original`: create behavioral brief drill; fake AI returns valid EvaluationModel; POST `/practice-drills/{id}/answers` `{answerId, text}` -> 200 evaluated, original null, evaluation normalized; AI call `UserContent` contains behavioral STAR instruction and "No mapped skills are defined"; DB drill `PromptVersion == "answer-eval-4"`; GET returns evaluated view; answer replay/409 behavior remains via existing tests; optionally retry after AI failure leaves answered.
  - `Try_again_and_cascades_remove_brief_drills`: create same index twice -> distinct ids; delete Prep Brief via SQL -> drills 0; recreate Prep Brief + drill then delete its `JobDescriptionVersion` (cascade Job Description -> version -> brief -> drill) and separately a Resume-attached brief/drill then delete its `ResumeVersion`; assert brief/drill counts 0 in both. Recreate brief+drill, sign in, call `ApiClient.SendAsync(client, HttpMethod.Delete, "/api/v1/data", token, new { confirm = "DELETE" })`, assert 204 and zero `prep_briefs`/`practice_drills` rows.
- [ ] **Step 2: Run failing tests:** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PrepBriefPracticeTests"`. Expected: FAIL.
- [ ] **Step 3: Implement** reader/contracts/service/view/endpoint per Global Constraints; update `ViewAsync` original guard and interview-source nullable checks.
- [ ] **Step 4: Run:** targeted `PrepBriefPracticeTests|PracticeDrillTests|PrepBriefTests|PracticeDrillPersistenceTests`. Expected: PASS.
- [ ] **Step 5: Commit:** `git add src tests && git commit -m "feat(prep-briefs): add targeted practice drills from questions"`.

---

### Task 5: Prep Brief panel practice action and anchor

**Covers:** R6

**Files:**
- Modify: `web/src/components/prep-briefs/prep-brief-panel.tsx`
- Test: `web/src/components/prep-briefs/prep-brief-panel.test.tsx`
- Check/update router mocks if needed: `web/src/components/documents/job-description-detail.test.tsx`, `web/src/components/documents/job-description-detail-panel.test.tsx`, `web/src/app/(app)/job-descriptions/job-description-detail-page.test.tsx`

**Interfaces:**
- Panel imports `useRouter` from `next/navigation`, `PracticeDrillView` from practice types; wrapper root `id="prep-brief"` + `scroll-mt-32 xl:scroll-mt-24`; state `practicingIndex: number | null`; per-question button per Global Constraints; POST `/api/v1/prep-briefs/${brief.id}/practice-drills` body `{ questionIndex: index }` (`Content-Type: application/json`), success ``router.push(`/practice/${created.id}`)``, error alert fallback `Couldn't start a practice drill. Try again.`, all practice buttons disabled and active `aria-busy="true"`/visible `Starting.` while in flight, duplicate click guard in handler.

- [ ] **Step 1: Write failing tests** in `prep-brief-panel.test.tsx`: add hoisted `push` and `vi.mock("next/navigation", () => ({ useRouter: () => ({ push, replace: vi.fn(), refresh: vi.fn() }) }))`; reset `push` in `beforeEach`. Add:
  - `renders_practice_action_per_question_and_starts_selected_question`: render loaded brief; assert button accessible names `Practice this: How do you handle retries?` and `Practice this: Tell me about a conflict.`; assert panel root `id="prep-brief"`/scroll classes; mock POST resolves `{ id: "drill-1" }`; click behavioral; assert POST path/body/headers and `push("/practice/drill-1")`.
  - `practice_action_disables_all_buttons_and_shows_starting`: deferred POST; click first; assert both buttons disabled, active button `aria-busy="true"` and text contains `Starting.`, accessible name unchanged; second click doesn't add another call; resolve; wait for `push`.
  - `practice_failure_shows_alert_and_re_enables`: POST rejects with network/ApiError; click; alert fallback; both practice buttons enabled; push not called.
- [ ] **Step 2: Run failing tests:** from `web/`: `npx vitest run src/components/prep-briefs/prep-brief-panel.test.tsx`. Expected: FAIL.
- [ ] **Step 3: Implement** panel button/state/anchor per Global Constraints; keep existing load/generate/error/disabled behavior and existing tests green.
- [ ] **Step 4: Run:** `npx vitest run src/components/prep-briefs/prep-brief-panel.test.tsx src/components/documents/job-description-detail.test.tsx src/components/documents/job-description-detail-panel.test.tsx "src/app/(app)/job-descriptions/job-description-detail-page.test.tsx"`; `npx tsc --noEmit`; `npm run lint`. Expected: PASS.
- [ ] **Step 5: Commit:** `git add web/src && git commit -m "feat(web): start prep brief practice drills from questions"`.

---

### Task 6: Practice Drill room brief-source rendering

**Covers:** R7

**Files:**
- Modify: `web/src/lib/practice/types.ts`
- Modify: `web/src/components/practice/practice-drill-room.tsx`
- Test: `web/src/components/practice/practice-drill-room.test.tsx`
- Update fixtures/types in: `web/src/app/(app)/practice/practice-page.test.tsx`, any other `PracticeDrillView` literals found by `npx tsc --noEmit`

**Interfaces:**
- Client `PracticeDrillView`: `sourceKind: "interview" | "prep_brief"`, nullable `sourceInterviewId`/`sourceTurnId`, `sourcePrepBriefId: string | null`, `sourceQuestionIndex: number | null`, `sourceJobDescriptionId: string | null`.
- Room: back link/try-again/rendering per Global Constraints; branch single-answer evaluated cards on `drill.original === null` (render `Your answer` and `Dimension scores` with list aria-label, no `Before and after`); when `drill.original !== null` keep existing before/after comparison unchanged regardless of `sourceKind`. Keep existing `router.replace` for Try again; brief Try again uses JSON header/body per Global Constraints.

- [ ] **Step 1: Write failing tests** in `practice-drill-room.test.tsx` (update `drill()` fixture defaults with `sourceKind: "interview"`, new null fields):
  - `prep_brief_drill_shows_brief_back_link_and_ready_context`: brief drill ready (nullable interview ids, sourcePrepBriefId `brief-1`, sourceQuestionIndex 1, sourceJobDescriptionId `job-1`, sourceInterviewTitle "Backend Engineer", competencyName "Prep brief question", target `ai_assessed`, judged `mid`); assert link `Back to prep brief` href `/job-descriptions/job-1#prep-brief`, no `Back to report`, `Target: AI-assessed`, `Judged at: Mid-level`, question/answer form visible, no original/improved content.
  - `evaluated_drill_without_original_shows_single_answer_feedback_without_before_after`: status evaluated with answer and evaluation containing assessed dimension (score 8, evidence "Clear example.") and unassessed dimension (`assessed false`, score null, blank evidence), `original: null`, sourceKind `interview` with non-null sourceInterviewId/sourceTurnId (proves the trigger is `original === null`, independent of `sourceKind`); assert no `Before and after`, heading `Your answer` + answer text, heading `Dimension scores` + list aria-label, `Score: 8.0`, `Score: Not assessed`, evidence visible; `What worked`, `What to improve`, `Stronger answer` visible.
  - `prep_brief_try_again_posts_brief_question_route`: evaluated brief drill click Try again; assert POST `/api/v1/prep-briefs/brief-1/practice-drills` body `{questionIndex: 1}` headers `Content-Type: application/json`; `replace("/practice/drill-2")`; also keep existing interview Try again route test green and an interview drill with non-null original still showing `Before and after`.
- [ ] **Step 2: Run failing tests:** `npx vitest run src/components/practice/practice-drill-room.test.tsx`. Expected: FAIL.
- [ ] **Step 3: Implement** types, back link, try-again branch, single-answer evaluated cards per Global Constraints; update any other `PracticeDrillView` fixtures.
- [ ] **Step 4: Run:** `npx vitest run src/components/practice/practice-drill-room.test.tsx "src/app/(app)/practice/practice-page.test.tsx" src/components/interviews/report-view.test.tsx`; `npx tsc --noEmit`; `npm run lint`. Expected: PASS.
- [ ] **Step 5: Commit:** `git add web/src && git commit -m "feat(web): support prep brief drills in practice room"`.

---

### Task 7: Documentation updates and feature gates

**Covers:** R8

**Files:**
- Modify: `docs/API_SPEC.md`:
  - Interviews section (around line 141): update current evaluation prompt version to `answer-eval-4` and mention behavioral STAR guidance; keep voice/turn/report versions accurate.
  - Prep Briefs section (around lines 88-89): update nested-GET matching/prompt bullets to `prep-brief-2`, exact `Practice drills:` first section format/caps/trimming, malformed-evaluation tolerance and hash/nested-GET 404 implication; by-id read unchanged.
  - Practice Drills section (around lines 184-197): update intro/route table (five authenticated routes including `POST /api/v1/prep-briefs/{id}/practice-drills`), view bullets/new source fields/nullability/`sourceKind`, `competency_key = 'prep-brief'`, target/judged levels, `original` null for brief drills, brief creation validation order/errors/snapshot/no-AI, and behavioral STAR/evaluation `answer-eval-4`.
- Modify: `docs/AI_INTEGRATION.md`: update `answer-eval-3` reference to `answer-eval-4` and add a Prep Brief prompt bullet naming `prep-brief-2`, its five fenced blocks, Progress evidence `Practice drills:` section ordering/format/caps, and hash matching.
- Modify: `docs/DATABASE_SCHEMA.md` (schema version `1.7`; practice_drills source columns/FK/index/check constraint description)
- Modify: `docs/SECURITY_PRIVACY.md` §5 (Practice Drill derived evidence included in Prep Brief generations under existing AI Consent data categories; version `2026-12-10` unchanged)
- Modify: `docs/DECISION_LOG.md` (append D-071: source-shape constraint, brief-drill snapshot/competency/levels, prompt versions `answer-eval-4`/`prep-brief-2`, hash/nested-GET implications, unchanged consent version `2026-12-10`)
- Modify: `GLOSSARY.md` (single `Practice Drill` entry definition covers Prep Brief likely questions; verify exactly one `Practice Drill` and one `Prep Brief`)
- Verify: `docs/database/schema.sql` matches generated migration/schema docs; no stale `answer-eval-3`/`prep-brief-1` current-version references remain in the updated API/AI docs (historical prompt-version notes for stored rows are allowed if clearly marked).

- [ ] **Step 1: Update docs** per Global Constraints/spec R8 and the file bullets above; verify `Select-String -Path GLOSSARY.md -Pattern '^\*\*Practice Drill\*\*:','^\*\*Prep Brief\*\*:'` returns one each; `rg -n "answer-eval-3|prep-brief-1" docs/API_SPEC.md docs/AI_INTEGRATION.md` shows no stale current references.
- [ ] **Step 2: Run full gates:** `dotnet test`; from `web/`: `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`. Expected: all pass (4 live Gemini tests skipped).
- [ ] **Step 3: Commit:** `git add docs GLOSSARY.md && git commit -m "docs(prep-brief-practice): document targeted drills and STAR"`.
