# "Explain It Back" Short-Answer Retrieval Implementation Plan

**Aligned-to:** _pending_

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to work through this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first - it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Add validated 1–2 "Explain it back" short-answer prompts to new Guided Study lessons (`study-lesson-4`), persist them in a new `study_lessons.explain_back jsonb NOT NULL DEFAULT '[]'::jsonb` column with schema 2.6 migration/docs/export coverage, expose tolerant `explainBack` in lesson views, and render a key-free component-only `StudyExplainBack` self-check UI (write explanation, reveal key points/reference answer/citations, self-mark key points, optional save to existing learning record endpoint), keeping legacy lessons unchanged and adding no AI call/consent/attempt/mastery/review changes.

**Architecture:** Migration/entity column first (legacy default `[]`). Backend prompt/schema/validation extend `StudyValidation.NormalizeLesson` to require 1–2 valid explain-back prompts (bounds, dedupe, optional allowed citations, fail-closed 502 when none valid), generation persists JSON, `StudyService.ReadExplainBack` returns sanitized view or `[]` on legacy/malformed data. Web adds optional `explainBack` types, defensive `StudyExplainBack` component in lesson quiz container before `StudyQuiz`, and explicit learning-record save through the existing workspace endpoint.

**Tech Stack:** .NET 10, EF Core + Npgsql migration, xUnit v3 unit/integration tests; Next.js React client component, TypeScript, Vitest + React Testing Library, existing MarkdownView/Citation copy/tokens. No new packages.

**Spec:** `docs/superpowers/specs/2026-12-22-explain-back-retrieval-design.md`
**Branch:** feat/learning-top-10-round-2 (from main) - final review MERGE_BASE: `git merge-base main HEAD` (if `origin/main` exists and `main` is behind it, use `origin/main`).

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says - append or strike, confirmed with the user - and commit as `spec(explain-back-retrieval): rulings reconciled - <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with full "Rulings I made" list in commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- No AI attribution/tool names in commits/code/comments; no workflow/plan/spec/requirement references in code comments/test names; imperative commit subjects <=72 chars; never push/deploy/merge; one task per commit with tests in same commit; never weaken existing tests or suppress analyzer warnings; no new packages.
- Backend: targeted `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~StudyPromptsAndValidationTests"`, `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~StudyTests|FullyQualifiedName~StudyMigrationTests"`, `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~AccountExport"`; full `dotnet test -v:q` from root before feature done (about 16-17 min; wait for completion notification/exit code and record real summary). Web from `web/`: `npx vitest run <paths>`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`; `node --test scripts/replay-tombstones.test.mjs` if reset/replay scripts touched (not expected beyond cascade).
- No new AI call/prompt category/consent/budget/ledger/quiz/assessment/review-scheduling/mastery/Proficiency change; single existing structured lesson call only; prompt version `study-lesson-4`; `study-reference-2` unchanged; no new content files/validation script change; no user-authored answer persistence except explicit existing POST `/api/v1/study-workspaces/{id}/learning-records`; no localStorage/sessionStorage/cookies/attempts.
- Persistence rules: migration `AddStudyLessonExplainBack` adds only `study_lessons.explain_back jsonb NOT NULL DEFAULT '[]'::jsonb` (`HasDefaultValueSql("'[]'::jsonb")`); Down drops column; update `AppDbContextModelSnapshot.cs`, `docs/database/schema.sql`, `docs/DATABASE_SCHEMA.md` schema `2.6`; legacy rows default `[]`; export includes stored JSON string; workspace/user delete, `DELETE /data`, test reset and replay cascade keep covering the table.
- Existing test expectations updated only intentionally: generated-lesson `promptVersion` assertions to `study-lesson-4` (legacy seeded rows stay `study-lesson-3`), fake `StudyLessonModel` responses gain valid `ExplainBack` (helper or explicit list), validation tests include ExplainBack; all other assertions preserved. `StudyLessonView.explainBack` is `[]` for legacy/malformed and `citations` optional.

## Review Focus

- Migration/schema: `explain_back` jsonb not null default `'[]'::jsonb`, config default SQL + designer/snapshot, Down drops only column, raw-SQL insert omitting column gets `[]`, schema docs version 2.6/DDL match, export stores JSON string.
- Prompt/validation: `study-lesson-4`/`study-reference-2`, schema required 1–2 `explainBack` items (prompt/keyPoints 2–5/modelAnswer/optional citations), bounds trimming/truncation surrogate-safe/dedupe/optional citation filtering, null/invalid all -> 502 with no row/workspace touch/extra usage.
- Service/view: tolerant `ReadExplainBack` returns sanitized summaries or `[]` on null/malformed JSON/inner nulls/wrong shapes; new lessons include exact ids `e1`/`e2` and safe fields only; legacy/malformed lesson GET/workspace render unchanged.
- Web component: filter-then-cap validation (invalid before valid, max 2) no throws; exact labels/copy/DOM order (ExplainBack before StudyQuiz, plain `<p>` labels, no heading skips); reveal hides key points/reference before click; key-point self-check summary plain text; save title clipped ≤200 UTF-16 units (surrogate-safe) and trimmed answer; loading/success/error/stale/independent prompts; no non-record endpoints.
- Integration/legacy/tests/docs: workspace renders ExplainBack for new lesson/no DOM for legacy; existing quiz/completion/learning-record flows intact; tests/docs/DECISION_LOG D-112 v2.22.0/ROADMAP Phase 24/handoff real count accuracy; no schema/AI/consent surprises beyond planned migration.

---

### Task 1: Persistence foundation for `study_lessons.explain_back`

**Covers:** R3 (storage/migration), R6 (migration/storage tests)

**Files:**
- Modify: `src/InterviewCoach.Domain/Study/StudyLesson.cs`
- Modify: `src/InterviewCoach.Infrastructure/Persistence/Configurations/StudyLessonConfiguration.cs`
- Generate: `src/InterviewCoach.Infrastructure/Persistence/Migrations/<timestamp>_AddStudyLessonExplainBack.cs` (+ `.Designer.cs`) and update `AppDbContextModelSnapshot.cs`
- Modify: `docs/database/schema.sql`
- Modify: `docs/DATABASE_SCHEMA.md`
- Modify: `tests/InterviewCoach.IntegrationTests/Persistence/StudyMigrationTests.cs`

- [ ] **Step 1: Write failing migration/column assertions** in `tests/InterviewCoach.IntegrationTests/Persistence/StudyMigrationTests.cs`: add `"study_lessons.explain_back"` to the existing columns assertion at line ~31; add a test/assertions that:
  - metadata shows `study_lessons.explain_back` type `jsonb`, nullable false, default `'[]'::jsonb` (query `information_schema.columns` / `pg_attrdef` or use existing `Columns()` helper pattern in this file; inspect it and pin exact default expression normalized).
  - raw SQL insert into `study_lessons` omitting `explain_back` (provide all other required columns in the insert, use a test user/workspace/resource or existing seeded fixture pattern in the file; follow its cleanup/unique constraints) yields a row whose `explain_back` read back via EF entity property is `"[]"`; clean up or rely existing fixture cleanup; also update round-trip insert/read with a JSON value to assert jsonb persistence if a round trip test exists.
  - existing tables/checks/indexes/FKs assertions unchanged.
- [ ] **Step 2: Run failing migration test** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~StudyMigrationTests"` (missing column).
- [ ] **Step 3: Implement persistence**:
  - `StudyLesson.cs`: add `public string ExplainBack { get; set; } = "[]";` after `Quiz`.
  - `StudyLessonConfiguration.cs`: `builder.Property(lesson => lesson.ExplainBack).HasColumnType("jsonb").HasDefaultValueSql("'[]'::jsonb");`.
  - Generate migration: from repo root `dotnet ef migrations add AddStudyLessonExplainBack -p src/InterviewCoach.Infrastructure -s src/InterviewCoach.Api -o Persistence/Migrations`; inspect it: `Up` adds `migrationBuilder.AddColumn<string>(name: "explain_back", table: "study_lessons", type: "jsonb", nullable: false, defaultValueSql: "'[]'::jsonb")`; `Down` drops column; nothing else. If EF generates an empty/no default or nullable true, fix the configuration and regenerate or adjust before commit; ensure Designer/Snapshot records default SQL and jsonb.
  - Update `docs/database/schema.sql` study_lessons DDL add `explain_back jsonb DEFAULT '[]'::jsonb NOT NULL` matching generated migration/DB naming; update `docs/DATABASE_SCHEMA.md` header `**Schema version:** 2.5` -> `2.6` and `study_lessons` description add `explain_back jsonb not null default '[]'` (generated explain-back prompts; legacy rows default empty array; cascade/deletion unchanged).
- [ ] **Step 4: Run tests** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~StudyMigrationTests|FullyQualifiedName~InitialMigrationTests"` and `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~StudyTests"` (behavior unchanged).
- [ ] **Step 5: Commit** `git add src/InterviewCoach.Domain/Study/StudyLesson.cs src/InterviewCoach.Infrastructure/Persistence/Configurations/StudyLessonConfiguration.cs src/InterviewCoach.Infrastructure/Persistence/Migrations/* src/InterviewCoach.Infrastructure/Persistence/Migrations/AppDbContextModelSnapshot.cs docs/database/schema.sql docs/DATABASE_SCHEMA.md tests/InterviewCoach.IntegrationTests/Persistence/StudyMigrationTests.cs && git commit -m "feat(study): add explain-back lesson storage"`.

---

### Task 2: Prompt `study-lesson-4`, schema, validation, generation and tolerant lesson view

**Covers:** R1, R2, R3 (generation/service/export), R6 (backend unit/integration tests)

**Files:**
- Modify: `src/InterviewCoach.Application/Study/StudyContracts.cs`
- Modify: `src/InterviewCoach.Infrastructure/Study/StudyPrompts.cs`
- Modify: `src/InterviewCoach.Infrastructure/Study/StudyLesson.schema.json`
- Modify: `src/InterviewCoach.Infrastructure/Study/StudyValidation.cs`
- Modify: `src/InterviewCoach.Infrastructure/Study/StudyGenerationService.cs`
- Modify: `src/InterviewCoach.Infrastructure/Study/StudyService.cs`
- Modify: `tests/InterviewCoach.UnitTests/Study/StudyPromptsAndValidationTests.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Study/StudyTests.cs`
- Modify/add export tests: `tests/InterviewCoach.IntegrationTests/Users/*AccountExport*` (find exact via `rg --files tests | rg -i "account.*export|export.*account"`; inspect existing study export assertions and add the explainBack string assertion; no `AccountExportService.cs` code change expected because entity `.ToList()` serializes `ExplainBack`).

- [ ] **Step 1: Write failing unit tests** in `StudyPromptsAndValidationTests.cs`:
  - Update `Prompts_are_versioned...`: assert `LessonPromptVersion == "study-lesson-4"`, `ReferencePromptVersion == "study-reference-2"`; schema contains `"explainBack"`, `"keyPoints"`, `"modelAnswer"`, `"minItems": 1`/`2` patterns; system/user instructions mention 1 to 2 Explain it back prompts tied to one win/mission/supplied resources, 2 to 5 key points, reference answer, optional allowed citations, outside-source/tutor restriction; example output JSON includes `explainBack` array 1–2 items each with `prompt`, `keyPoints` length 2–5, `modelAnswer`, citations using allowed example source id.
  - Update existing `NormalizeLesson_bounds_text...` valid model to include a valid `ExplainBack` list (e.g. one `StudyExplainBackPromptModel("Explain ...", ["Point one", "Point two"], "Reference.", [new StudyCitationModel(ResourceId.ToString("D"))])`); add assertions for normalized `ExplainBack`: id `e1`, prompt/modelAnswer trimmed/truncated bounds (prompt max 400, modelAnswer max 1200), keyPoints trimmed/truncated 200, blank/dedupe case-insensitive order, max 5, citations allowed filter/dedupe/order/max 8, missing/null citations -> `[]`; quiz balancing/length assertions unchanged.
  - New tests: `NormalizeLesson` returns null when ExplainBack null/empty/all invalid (null prompt/modelAnswer, keyPoints null/<2 after trim+dedupe); mixed list `[invalid, null, valid1, valid2, valid3]` keeps valid1/valid2 as `e1`/`e2`; invalid entries skipped; citation unknown/invalid skipped without failing valid prompt; optional citations null/missing -> `[]`; surrogate-pair truncation (emoji) safe for prompt/keypoint/modelAnswer; no correct/selected quiz fields appear in ExplainBack.
  - Test `ReadExplainBack` via StudyService? Internal method in Infrastructure; if InternalsVisibleTo tests? If not, cover through integration StudyTests GET; unit tests for `NormalizeLesson` only.
- [ ] **Step 2: Run failing unit tests** `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~StudyPromptsAndValidationTests"`.
- [ ] **Step 3: Implement contracts/prompt/schema**:
  - `StudyContracts.cs`: add `StoredStudyExplainBackPrompt(string Id, string Prompt, IReadOnlyList<string> KeyPoints, string ModelAnswer, IReadOnlyList<StudyCitation> Citations)`; `StudyExplainBackPromptView(string Id, string Prompt, IReadOnlyList<string> KeyPoints, string ModelAnswer, IReadOnlyList<StudyCitation> Citations)`; `StudyExplainBackPromptModel(string? Prompt, IReadOnlyList<string>? KeyPoints, string? ModelAnswer, IReadOnlyList<StudyCitationModel>? Citations)`; `StudyLessonModel` trailing optional parameter `IReadOnlyList<StudyExplainBackPromptModel>? ExplainBack = null`; `StudyLessonView` add `IReadOnlyList<StudyExplainBackPromptView> ExplainBack` immediately after `Quiz`.
  - `StudyPrompts.cs`: `LessonPromptVersion = "study-lesson-4"` (reference unchanged); update `LessonSystemInstruction`/`LessonUserContent` lines to require `explainBack` 1–2 items with prompt/keyPoints (2–5)/modelAnswer/optional citations grounded in supplied sources/mission/oneWin, plain language, no outside facts/tutor, return JSON includes explainBack; update `LessonExampleJson` to include valid `explainBack` example 1–2 items with 2–5 keyPoints, modelAnswer, citations using exampleSourceId; keep other example shape/citations valid.
  - `StudyLesson.schema.json`: add `"explainBack"` to `required`; add property `explainBack` type array `minItems:1`,`maxItems:2`, items object `additionalProperties:false`, required `["prompt","keyPoints","modelAnswer"]`, properties `prompt` string description, `keyPoints` array minItems 2 maxItems 5 items string, `modelAnswer` string description grounded/plain language, optional `citations` array items object `additionalProperties:false` required `sourceId` string; descriptions pinned to grounding/optional citations/plain-language/no outside sources.
- [ ] **Step 4: Implement validation** in `StudyValidation.cs`: add constants (`MaxExplainBack = 2`, `MinExplainBack = 1`, `MaxExplainBackPrompt = 400`, `MaxExplainBackAnswer = 1200`, `MaxExplainBackKeyPoints = 5`, `MinExplainBackKeyPoints = 2`, `MaxExplainBackKeyPoint = 200`); add field `IReadOnlyList<StoredStudyExplainBackPrompt> ExplainBack` to `NormalizedStudyLesson` (trailing parameter; update constructor call); in `NormalizeLesson` call `NormalizeExplainBack(model.ExplainBack, allowedSources)` and return null if result null; implementation: if raw null -> null; iterate raw items, skip null/invalid items; per item require prompt `Required(..., MaxExplainBackPrompt)` and modelAnswer `Required(..., MaxExplainBackAnswer)` non-null, keyPoints non-null array -> iterate strings trim + `PrepTruncate(..., MaxExplainBackKeyPoint)`, drop blanks, dedupe case-insensitive preserving first order, require count >=2, take first 5; citations = OptionalCitations(item.Citations, allowedSources): null -> `[]`, else iterate non-null entries sourceId trim, allowedSources lookup, dedupe, cap 8 skipping invalid; assign id `$"e{normalized.Count+1}"`; stop once 2 normalized; if normalized.Count == 0/null -> null; return list.
- [ ] **Step 5: Implement persistence/view**:
  - `StudyGenerationService.GenerateLessonAsync`: set `ExplainBack = JsonSerializer.Serialize(normalized.ExplainBack, JsonOptions)` on new `StudyLesson` (same single AI call/prompt version; no extra calls/ledger).
  - `StudyService.cs`: add tolerant `internal static IReadOnlyList<StudyExplainBackPromptView> ReadExplainBack(string? json)`: try `JsonSerializer.Deserialize<List<StoredStudyExplainBackPrompt?>>(json ?? "[]", JsonOptions)` catch `JsonException`/`NotSupportedException` -> `[]`; null -> `[]`; for each non-null item with non-empty trimmed id/prompt/modelAnswer and non-null keyPoints/citations arrays (filter null/blank keyPoints trimmed, filter non-null citations with non-empty kind/sourceId/label strings trimmed), cap keyPoints 5/citations 8, build view; if JSON is object/scalar/null literal deserialization throws/not list -> `[]`; never throw on inner nulls/non-list (e.g. `{"citations":[null]}` is wrong root -> `[]`; nested null in valid array handled). In `BuildLessonView` compute `var explainBack = ReadExplainBack(lesson.ExplainBack);` and pass after `quiz` in `StudyLessonView` constructor. Ensure all other constructors compile.
  - Verify `AccountExportService` needs no code change; add export test assertion as below.
- [ ] **Step 6: Update existing integration fixtures/assertions** in `StudyTests.cs`:
  - Search all `new StudyLessonModel(` in the file and add a valid `ExplainBack` list (trailing arg; e.g. one prompt with 2 keyPoints/modelAnswer/citations using allowed source id; inspect each context's allowed resource/source ids and use a valid supplied resource id or empty citations where optional) — a shared helper `ExplainBackFixture()` in test class can keep additions concise; do not omit in generation paths where output must validate.
  - Update assertions for generated lessons `promptVersion` from `study-lesson-3` to `study-lesson-4` (lines ~658, 1356, 1385, 1424, 1470 — verify each is a newly generated lesson vs intentionally seeded legacy row; keep legacy seeded `PromptVersion = "study-lesson-3"` and its `study-lesson-3` assertion at ~1605/other explicit legacy tests unchanged). Keep reference prompt version assertions unchanged.
  - Add integration assertions/tests: generated lesson response `explainBack` array contains expected `{ id:"e1", prompt, keyPoints, modelAnswer, citations }` (no quiz correctOptionIndex/explanation); stored entity `ExplainBack` JSON contains it; workspace view lesson includes it; `GET /study-lessons/{id}` returns it; promptVersion `study-lesson-4` + modelId unchanged; single provider call/operation id same pattern; invalid AI output where `ExplainBack = null` or all invalid returns 502 `AI_OUTPUT_INVALID` with no study lesson row/workspace timestamp change (follow existing invalid AI output tests); seeded legacy lesson (`PromptVersion="study-lesson-3"`, ExplainBack default `[]`) returns `explainBack: []` and all existing fields; lesson with malformed stored `ExplainBack` (SQL update to `"{}"`, `"null"`, or array containing null/invalid entries like `[null,{"id":"x","prompt":"","keyPoints":null,"citations":[null]}]`) returns 200 with `explainBack: []`/sanitized valid entries without 500 (place valid minimal object arrays as needed for jsonb).
  - Update/create export test: export `studyWorkspaces[].lessons` for a generated lesson includes `explainBack` property as JSON **string** containing stored JSON (assert `JsonValueKind.String` and parse/contains prompt text), and existing deletion/test-reset tests still remove the lesson (add explicit assertion generated explainBack no longer present after workspace delete/DELETE /data if helpful).
- [ ] **Step 7: Run tests** `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~StudyPromptsAndValidationTests"`, `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~StudyTests|FullyQualifiedName~StudyMigrationTests"`, and export filter from file discovery; confirm all pass.
- [ ] **Step 8: Commit** `git add` the listed src/tests files `&& git commit -m "feat(study): generate guidance-grounded explain-back prompts"`.

---

### Task 3: Web study types and `StudyExplainBack` component

**Covers:** R4, R6 (component tests)

**Files:**
- Modify: `web/src/lib/study/types.ts`
- Add: `web/src/components/study/study-explain-back.tsx`
- Add: `web/src/components/study/study-explain-back.test.tsx`
- Modify fixtures only if needed by tsc: search `explainBack`/`StudyLessonView` fixtures; optional field should avoid churn.

- [ ] **Step 1: Write failing tests** in `study-explain-back.test.tsx` (`// @vitest-environment jsdom`, mock `@/lib/api/client` `apiFetch`; `cleanup` afterEach):
  - Null/empty/undefined `prompts`, invalid prompts, `[invalid, valid]`, >2 valid prompts: renders nothing for no valid; `[invalid, valid]` renders one `Prompt 1`; 3 valid renders only first two `Prompt 1`/`Prompt 2`; malformed inner arrays (`keyPoints: null`, `[null, "A"]`, non-array citations, `citations: [null, { kind:"resource", sourceId:"s", label:"L" }]`) sanitize/no throw; keyPoints <2 invalid dropped.
  - Valid prompt(s): root `region`/section `aria-label="Explain it back"`; intro copy exact; plain label `Prompt 1`; prompt text; label `Your explanation`/textarea `aria-label="Your explanation for prompt 1"` maxLength=2000; reveal button `aria-label="Reveal key points for prompt 1"` (`aria-expanded=false`); key points/reference answer/citations not in DOM before reveal; clicking reveals `Key points` plain label + checkboxes per key point, `Reference answer` text (MarkdownView rendered), `Citations` labels; button aria-expanded true/aria-label Hide; hiding removes content; checking key points toggles checkboxes and updates exact plain text `1 of 3 key points checked` etc per prompt independent; second prompt controls independent.
  - Save: button disabled when answer blank/whitespace; typing answer enables `Save as learning record` (`aria-label="Save as learning record for prompt 1"`); clicking POST exact URL `/api/v1/study-workspaces/ws-1/learning-records`, method POST, Content-Type application/json, body `{ title: "Explain it back: <prompt>", bodyMarkdown: trimmedAnswer }`; long prompt/emoji title assertion: UTF-16 length <=200, contains no lone surrogate (`title.isWellFormed?.()` or iterate code units ensuring no unpaired high/low surrogate), ends with `…` when clipped; pending shows `Saving…`, button disabled; success shows `role=status` `Saved as learning record.`, button label `Saved as learning record` disabled, `onSaved` called once; editing answer re-enables `Save as learning record` and clears saved state/status? (spec says editing clears saved state; status may remain? assert button enabled/pressed state; define status cleared when answer edits or keep? assert no stale disabled); failure rejects -> `role=alert` `Couldn't save the learning record. Try again.`, answer preserved, `onSaved` not called, button re-enabled; unmount/stale response ignored; assert `apiFetchMock` never called with quiz-attempts/quiz-checks/review endpoints; independent prompt saves.
- [ ] **Step 2: Run failing test** `npx vitest run src/components/study/study-explain-back.test.tsx`.
- [ ] **Step 3: Implement types** in `web/src/lib/study/types.ts`: add `StudyExplainBackPromptView = { id: string; prompt: string; keyPoints: string[]; modelAnswer: string; citations: StudyCitation[] }` and `explainBack?: StudyExplainBackPromptView[]` to `StudyLessonView` after `quiz` (optional for legacy/API fixtures).
- [ ] **Step 4: Implement component** `study-explain-back.tsx`:
  - `"use client"`; imports `useId, useRef, useState`; `Button`; `MarkdownView`; `apiFetch`; `userMessage`; type `StudyExplainBackPromptView from "@/lib/study/types"`.
  - Helper `sanitizePrompts(prompts)` filter valid first then `.slice(0,2)` exactly; helper `clipTitleUtf16(text)` implements 200 UTF-16 code unit bound: if `text.length <= 200` return text; set `limit=199`; if last kept unit (`text.charCodeAt(limit - 1)`) is high surrogate `0xD800-0xDBFF`, decrement limit; return `text.slice(0, limit) + "…"` (length <=200; never splits pair).
  - `StudyExplainBack` top-level: compute valid prompts; if none return null; render `<section aria-label="Explain it back" className="flex flex-col gap-3">` with plain title/intro `<p>` labels; map valid prompts to private `ExplainBackPrompt({ workspaceId, prompt, index, onSaved })` with key prompt.id or index.
  - Private `ExplainBackPrompt`: `answer`, `revealed`, `checked: Record<number, boolean>`, `saved`, `saving`, `error`, `savedAnswer: string | null`, `saveEpochRef`, `mountedRef` (effect cleanup only refs); textarea controlled maxLength 2000 rows 3; label/htmlFor via useId; reveal button `<Button type="button" variant="outline" size="sm" className="min-h-11">` with `aria-expanded`, `aria-controls={revealId}` and aria-label exact; content conditional when revealed inside wrapper `id={revealId}`; checkboxes native id `${checkboxBase}-${k}` labels key point text, checked state; summary plain `<p>`; Reference answer `<MarkdownView markdown={prompt.modelAnswer} />`; citations plain `<ul aria-label=...>` `<li>{citation.label}</li>`; Save button disabled `trimmed.length===0 || saving || saved`; label `saving ? "Saving…" : saved ? "Saved as learning record" : "Save as learning record"`; onClick `save()`: guard; increment epoch; setSaving true/error null; `apiFetch<StudyLearningRecordView>(\`/api/v1/study-workspaces/${encodeURIComponent(workspaceId)}/learning-records\`, { method:"POST", headers:{"Content-Type":"application/json"}, body: JSON.stringify({ title: clipTitleUtf16(`Explain it back: ${prompt.prompt}`), bodyMarkdown: trimmed }) })`; on current/mounted setSaved(true), setSavedAnswer(trimmed), `onSaved?.()`; catch set error `userMessage(caught, "Couldn't save the learning record. Try again.")`; finally clear saving if mounted/current. Answer onChange sets answer, clears error/status; if savedAnswer !== null and new trim !== savedAnswer setSaved(false)/setSavedAnswer(null) (editing re-enables). Render error `<p role="alert" className="text-sm text-danger">`; success status when saved `role="status" className="text-xs text-success">Saved as learning record.`? Pin one status element when saved.
  - No other imports/API/storage; no headings `<h*>`.
- [ ] **Step 5: Run tests** `npx vitest run src/components/study/study-explain-back.test.tsx` and `npx tsc --noEmit`.
- [ ] **Step 6: Commit** `git add web/src/lib/study/types.ts web/src/components/study/study-explain-back.tsx web/src/components/study/study-explain-back.test.tsx && git commit -m "feat(study): add explain-back self-check component"`.

---

### Task 4: Lesson workspace integration and tests

**Covers:** R5, R6 (workspace tests)

**Files:**
- Modify: `web/src/components/study/study-workspace.tsx`
- Modify: `web/src/components/study/study-workspace.test.tsx`

- [ ] **Step 1: Write failing workspace tests** in `study-workspace.test.tsx`:
  - Find existing lesson fixture helper(s) (`lesson(...)`/workspace fixture) and add an `explainBack` fixture array with 1 prompt (id `e1`, prompt, 2 key points, modelAnswer, citations) to a new/updated lesson fixture; existing fixtures remain without field (optional) to prove legacy.
  - Add test new lesson renders `Explain it back` section with prompt and textarea before `Retrieval quiz` in DOM order (`compareDocumentPosition` or querySelector order); legacy lesson without `explainBack` renders no `Explain it back` section/`Your explanation`, existing quiz/lesson content unchanged.
  - Add test saving explain-back answer posts existing learning-records endpoint with title/body and triggers workspace reload (mock apiFetch; existing reload likely makes GET `/api/v1/study-workspaces/{id}`; assert call and updated workspace/record list or onSaved reload behavior via test pattern used for quiz `onAttempt`/record add). Ensure existing quiz/completion/learning-record tests still pass.
- [ ] **Step 2: Run failing test** `npx vitest run src/components/study/study-workspace.test.tsx`.
- [ ] **Step 3: Implement** in `study-workspace.tsx`: import `StudyExplainBack`; inside lesson card existing `<div className="flex flex-col gap-3 rounded-tile border border-border bg-background/50 p-3.5">` insert `<StudyExplainBack workspaceId={workspace.id} prompts={lesson.explainBack} onSaved={() => void reload().catch(() => undefined)} />` immediately before `<StudyQuiz ... />`. Keep rest unchanged.
- [ ] **Step 4: Run tests** `npx vitest run src/components/study/study-workspace.test.tsx src/components/study/study-explain-back.test.tsx src/components/study/study-quiz.test.tsx` and `npx tsc --noEmit`.
- [ ] **Step 5: Commit** `git add web/src/components/study/study-workspace.tsx web/src/components/study/study-workspace.test.tsx && git commit -m "feat(study): show explain-back prompts in lessons"`.

---

### Task 5: Docs, decision log, handoff row and full gates

**Covers:** R7, all requirements verification

**Files:**
- Modify: `docs/API_SPEC.md`
- Modify: `docs/AI_INTEGRATION.md`
- Modify: `docs/CONTENT_VALIDATION.md`
- Modify: `docs/PRODUCT_SPEC.md`
- Modify: `docs/DESIGN_SYSTEM.md`
- Modify: `docs/SECURITY_PRIVACY.md`
- Modify: `GLOSSARY.md`
- Modify: `docs/DECISION_LOG.md`
- Modify: `docs/ROADMAP.md`
- Modify: `docs/HANDOFF_TOP_10_LEARNING_FEATURES_ROUND_2.md`

- [ ] **Step 1: Update docs**:
  - `docs/API_SPEC.md`: Guided Study lesson response adds `explainBack: [{ id, prompt, keyPoints, modelAnswer, citations }]` (1–2 for `study-lesson-4` lessons, `[]` legacy/malformed; no quiz keys/answers; optional citations allowed-source); prompt version `study-lesson-4`; §10 grounded-generation normalization paragraph includes explain-back bounds/rules/no new AI call/consent; save-learning-record uses existing POST; attempts not persisted/no new endpoints; reference version stays `study-reference-2`.
  - `docs/AI_INTEGRATION.md` & `docs/CONTENT_VALIDATION.md`: update study prompt version references `study-lesson-3` -> `study-lesson-4`, add `explainBack` normalization/shape and note schema migration 2.6 (replace any "No schema or migration change" claim for Study prompt update accurately).
  - `docs/DATABASE_SCHEMA.md`/`docs/database/schema.sql` already updated Task 1 — verify final wording matches actual generated migration/default and schema version 2.6; adjust if needed.
  - `docs/PRODUCT_SPEC.md`: Guided Study lesson description includes key-free Explain it back short-answer prompts/self-check/save to learning record, attempts client-only/not mastery.
  - `docs/DESIGN_SYSTEM.md`: Study section explain-back UI per spec (root section/plain labels, prompt/textareas 2000, hidden until reveal key points/reference/citations, key-point checkboxes/plain summary, save-as-learning-record loading/success/error/disabled state, legacy hidden, placement before retrieval quiz).
  - `docs/SECURITY_PRIVACY.md`: `study_lessons.explain_back` generated JSON exported as stored JSON string; prompt input categories unchanged/consent unchanged/no new logs/AI call; learner explain-back answers not persisted unless explicit existing learning-record save; deletion/export coverage unchanged.
  - `GLOSSARY.md`: add `**Explain It Back**` term after Guided Study Lesson (definition/avoid synonyms); update Guided Study Lesson definition to mention 1–2 explain-back prompts with key points/reference answer/optional citations; no mastery/Proficiency/review evidence.
  - `docs/DECISION_LOG.md`: append `| D-112 | "Explain it back" short-answer retrieval | ... |` after D-111 summarizing `study-lesson-4`, schema 2.6 `study_lessons.explain_back jsonb not null default '[]'`, validation bounds/optional citations/fail-closed 502, tolerant reads/legacy, client-only component/learning-record save, no consent/quiz/mastery/review change, REQUIRES-HUMAN files; bump header `**Version:** 2.21.0 | **Date:** 22 December 2026` -> `2.22.0 | 22 December 2026`.
  - `docs/ROADMAP.md`: add `## Phase 24 - "Explain it back" short-answer retrieval (Done)` after Phase 23 before `## Later (not MVP)` with checked bullets.
  - `docs/HANDOFF_TOP_10_LEARNING_FEATURES_ROUND_2.md`: add Order 5 / #4 row with real spec/plan review rounds read from git log (do not guess), actual commits, code review pending placeholder? Do not invent; mark pending then lead follow-up updates review result; real test counts.
- [ ] **Step 2: Run full gates**:
  - Root `dotnet test -v:q` (~16–17 min; if backgrounds, wait for notification and copy exact summary/exit code; never claim without output). Targeted `StudyMigrationTests`/`StudyTests`/`StudyPromptsAndValidationTests`/export tests re-run after final edits if touched.
  - From `web/`: `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`.
  - `node --test scripts/replay-tombstones.test.mjs` if any deletion/reset/replay code/docs touched (none expected; run if changed).
  - Verify `rg -n "study-lesson-3" docs src tests --glob "!docs/HANDOFF*" --glob "!docs/DECISION_LOG.md"` remaining references are intentional legacy/fixtures; `rg -n "explain_back" docs/database/schema.sql src/InterviewCoach.Infrastructure/Persistence/Migrations/*AddStudyLessonExplainBack*` match; migration diff only adds column/default; no new AI call/ledger paths; no package changes.
- [ ] **Step 3: Commit** `git add` listed docs files `&& git commit -m "docs(study): document explain-back retrieval"`; add a small `docs:` follow-up if the handoff row needs its own docs commit hash.
