# Misconception Feedback for Retrieval Quizzes Implementation Plan

**Status:** approved

**Spec:** `docs/superpowers/specs/2026-12-23-quiz-misconceptions-design.md`

> To execute or resume this plan, invoke /planning.

**Goal:** After a wrong quiz answer, show why the selected option is wrong and why the correct option is right, in StudyQuiz, quiz history and the Today's Review recall card.

**Architecture:** The Study lesson prompt (`study-lesson-5`) and schema add `optionExplanations`, one per option. `StudyValidation.NormalizeQuiz` stores them aligned with the rotated options, or `null`. `StudyService` returns the selected and correct rationale only for a wrong check or submit, and freezes them in the attempt JSON. Three web components render two optional lines.

## Global Constraints

- No table, migration, consent, review scheduling, mastery, Proficiency or learning-activity change (R10).
- The lesson view, the workspace view and the review queue GET must never contain rationales (R4).
- Legacy lessons (`study-lesson-4` or older, `OptionExplanations` absent) must check, submit and render exactly as before (R10).
- Copy must match the spec exactly: `Why your answer is not right: {…}` and `Why the correct answer is right: {…}`.
- Do not edit `docs/DECISION_LOG.md`, `GLOSSARY.md` or `docs/HANDOFF_LEARNING_FEATURES_ROUND_3.md` (R11).
- One task, one commit, with its tests in the same commit. Commit subject: `task N: <summary>`.
- Gates before the last commit: repo root `dotnet test -v:q`; from `web/`: `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`.
- Never weaken or delete an existing test. Updating an assertion to the new contract (the new response keys, the new prompt version) is allowed and must be named in the commit body.

## Choices

- The API writes null properties (`Program.cs` adds no `DefaultIgnoreCondition`). So every check and submit result now contains `selectedOptionExplanation` and `correctOptionExplanation`, `null` when not set. The existing exact-key assertion in `StudyTests.Quiz_check_grades_without_persisting_or_leaking_keys` must list the two new keys. Reason: this is the additive contract the spec asks for.
- A `StoredStudyQuizQuestion` serialized after this change contains `"optionExplanations": null` when there are none. Reason: same serializer; readers treat `null` and absent the same.
- A shared private helper in `StudyService`, `static (string? Selected, string? Correct) OptionRationales(StoredStudyQuizQuestion question, int selected, bool correct)`, serves both check and submit. Reason: one place for the wrong-only, count-mismatch and blank rules.
- Rollback: the JSON change is additive and there is no migration. Old code ignores the unknown `optionExplanations`, `selectedOptionExplanation` and `correctOptionExplanation` members, so a revert needs no data change.
- Web: one small exported component `QuizOptionRationales({ selected, correct }: { selected?: string | null; correct?: string | null })` in `web/src/components/study/quiz-option-rationales.tsx`, used by all three components. Reason: same lines, order and omission rule in three places. It renders nothing when both are blank. Each line is `<p className="text-sm leading-relaxed text-text-secondary">`.

## Review Focus

- A rotated question must pair each rationale with its own option after rotation (Task 1).
- A correct answer must return both fields `null`, so a correct learner never sees rationale text (Task 3).
- A stored count mismatch (corrupt JSON) must return `null` and never 500 (Task 3).
- The lesson, workspace and review GETs must not contain rationale text (Task 3).
- An attempt stored before this change must read back with both fields `null` (Task 3).

### Task 1: Contracts, schema and validation

**Covers:** R2, R3
**Risk:** high — changes the stored lesson JSON shape and the AI output schema.

**Files:**
- Modify: `src/InterviewCoach.Application/Study/StudyContracts.cs`
- Modify: `src/InterviewCoach.Infrastructure/Study/StudyLesson.schema.json`
- Modify: `src/InterviewCoach.Infrastructure/Study/StudyValidation.cs`
- Test: `tests/InterviewCoach.UnitTests/Study/StudyPromptsAndValidationTests.cs`

**Interfaces:**
- Produces:
  - `StudyQuizQuestionModel(string? Prompt, IReadOnlyList<string>? Options, int? CorrectOptionIndex, string? Explanation, IReadOnlyList<string>? OptionExplanations = null)`
  - `StoredStudyQuizQuestion(string Id, string Prompt, IReadOnlyList<string> Options, int CorrectOptionIndex, string Explanation, IReadOnlyList<string>? OptionExplanations = null)`

- [ ] **Step 1: Write the failing tests.** Build lessons with the same `StudyLessonModel` / `StudyValidation.NormalizeLesson(model, allowed, new HashSet<Guid> { ResourceId })` pattern as the existing test around line 305 (copy its title, body, resource and citation arguments, and include one valid explain-back prompt; without one `NormalizeLesson` returns `null`. `Valid()` near line 349 is a local function inside `NormalizeLesson_rejects_unusable_output`, so copy its body into a class-level helper that takes the quiz list, and use it in the new tests). Tests:
  - `Quiz_option_explanations_are_stored_aligned_after_rotation`: quiz `[Q1 ["A","B","C"] correct 0 rationales ["ra","rb","rc"], Q2 ["A","B","C"] correct 0 rationales ["ra","rb","rc"]]`. Q1 (index 0) keeps `Options == ["A","B","C"]`, `OptionExplanations == ["ra","rb","rc"]`. Q2 (index 1, rotated by delta 2) has `Options == ["C","A","B"]`, `CorrectOptionIndex == 1`, `OptionExplanations == ["rc","ra","rb"]`. Add a 4-option question at index 2 with correct 3 and assert each `OptionExplanations[i]` is the rationale of `Options[i]` (use rationales `"why " + option`).
  - `Quiz_option_explanations_become_null_and_keep_the_question` (`[Theory]`): rationales `null`; `["ra","rb"]` for 3 options; `["ra","  ","rc"]`; `["ra", null, "rc"]` (a `null` entry inside the list). Each: the question is kept (same prompt, options, explanation) and `OptionExplanations` is `null`.
  - `Quiz_option_explanations_are_trimmed_and_truncated`: rationales `["  ra  ", new string('x', 450), "rc"]` → `["ra", new string('x', 299) + ".", "rc"]` (the `PrepTruncate` rule, as the explain-back prompt test asserts `new string('p', 399) + "."` for limit 400).
  - `Lesson_schema_requires_option_explanations`: `var schema = JsonSchema.FromText(StudyPrompts.LessonSchemaJson);` (as `HintPromptsTests` does). Build a minimal valid lesson JSON that satisfies every required top-level field of the schema (read the schema's `required` list and the existing prompt example JSON in `StudyPrompts.cs` around line 199 for the shape), with 2 quiz items that each have `optionExplanations` of the same length as `options`. Assert `IsValid`. Remove `optionExplanations` from one item → not valid. Give one item 2 entries → not valid. Give one item 5 entries → not valid.
- [ ] **Step 2: See it fail.** `dotnet test tests/InterviewCoach.UnitTests -v:q --filter "FullyQualifiedName~StudyPromptsAndValidationTests"`. Expected: FAIL to compile (no `OptionExplanations` parameter).
- [ ] **Step 3: Implement.**
  - Add the trailing optional parameters to both records.
  - Schema: in the quiz `items`, add `"optionExplanations"` to `required` and to `properties` as `{ "type": "array", "minItems": 3, "maxItems": 4, "items": { "type": "string" } }`.
  - `NormalizeQuiz`: add `List<string>? Rationales` to the tuple. Build it after the options loop: `null` if `question.OptionExplanations` is `null`, its count differs from `options.Count`, or any entry is `string.IsNullOrWhiteSpace(entry)` (check this before calling `Trim()`, so a `null` entry never throws); otherwise each entry is `PrepTruncate(entry.Trim(), MaxOptionExplanation)` with a new `private const int MaxOptionExplanation = 300;`. A bad rationale list must never `continue` or set `valid = false`. When rotating, rotate the rationales with the same `Skip(delta).Concat(Take(delta))` and pass them as the sixth argument.
- [ ] **Step 4: See it pass.** Same command, then `dotnet test tests/InterviewCoach.UnitTests -v:q`. Expected: PASS.

### Task 2: Prompt version and wording

**Covers:** R1
**Risk:** high — AI prompt version bump.

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Study/StudyPrompts.cs`
- Modify tests that assert the current version: `tests/InterviewCoach.UnitTests/Study/StudyPromptsAndValidationTests.cs:38` and all five `tests/InterviewCoach.IntegrationTests/Study/StudyTests.cs` lines 677, 1438, 1467, 1506, 1552 (each checks a lesson the test run generates) change to `study-lesson-5`. Leave `PromptVersion = "study-lesson-4"` seeds in `AllDataDeletionTests.cs`, `TestResetEndpointTests.cs`, `ExplainerTests.cs` unchanged (they model stored legacy rows).

- [ ] **Step 1: Update and add tests.**
  - `Assert.Equal("study-lesson-5", StudyPrompts.LessonPromptVersion);`
  - `Lesson_prompt_asks_for_option_explanations`: the system prompt and `LessonUserContent(...)` output (build input as the existing prompt tests do) contain `optionExplanations` and the phrase `in the same order as options`.
  - `Lesson_prompt_example_has_aligned_option_explanations`: read the example JSON line from `LessonUserContent(PromptInput())` exactly as the existing test `Example_outputs_are_valid_json_with_supplied_ids_and_two_to_four_quiz_items` does (`StudyPromptsAndValidationTests.cs` about lines 203–206), parse it with `JsonDocument`, and assert each quiz item has `optionExplanations` with the same array length as `options`. Do not add a new constant: `LessonExampleJson` is already a private method that takes `StudyPromptInput` (`StudyPrompts.cs` about line 188); edit the JSON it returns.
- [ ] **Step 2: See it fail.** `dotnet test tests/InterviewCoach.UnitTests -v:q --filter "FullyQualifiedName~StudyPromptsAndValidationTests"`. Expected: FAIL (`study-lesson-4` ≠ `study-lesson-5`).
- [ ] **Step 3: Implement.** Set `LessonPromptVersion = "study-lesson-5"`. In the line at about 122, after `correctOptionIndex and explanation`, add: `Each quiz item also has optionExplanations: one short sentence for each option, in the same order as options, that says why that option is right or wrong.` Add the same instruction to the system prompt's quiz rules. Add `optionExplanations` to both example quiz items with matching counts (3 and 4 entries). Keep every existing quiz rule.
- [ ] **Step 4: See it pass.** `dotnet test tests/InterviewCoach.UnitTests -v:q` and `dotnet test tests/InterviewCoach.IntegrationTests -v:q --filter "FullyQualifiedName~Study"`. Expected: PASS.

### Task 3: Service responses and attempt history

**Covers:** R4, R5, R10
**Risk:** high — external API contract and persisted attempt JSON.

**Files:**
- Modify: `src/InterviewCoach.Application/Study/StudyContracts.cs`
- Modify: `src/InterviewCoach.Infrastructure/Study/StudyService.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Study/StudyTests.cs`

**Interfaces:**
- Consumes: `StoredStudyQuizQuestion.OptionExplanations` (Task 1).
- Produces: `StudyQuizAnswerResultView(string QuestionId, int SelectedOptionIndex, int CorrectOptionIndex, bool Correct, string Explanation, string? SelectedOptionExplanation = null, string? CorrectOptionExplanation = null)`.

- [ ] **Step 1: Write the failing tests.** Seed with the existing `SeedQuizLessonAsync(string? quizJson = null)` helper, passing `JsonSerializer.Serialize(new[] { new StoredStudyQuizQuestion("q1", "What does at-least-once mean?", ["Possible duplicates", "Never delivered", "Exactly once"], 0, "It can retry deliveries.", ["Retries can repeat a message.", "Delivery still happens.", "Duplicates stay possible."]), new StoredStudyQuizQuestion("q2", ..., 1, "...") })` (copy q2 from the helper's default quiz; give it no rationales).
  - Update `Quiz_check_grades_without_persisting_or_leaking_keys`: the exact key list becomes `["questionId", "selectedOptionIndex", "correctOptionIndex", "correct", "explanation", "selectedOptionExplanation", "correctOptionExplanation"]`; the correct check has both `JsonValueKind.Null`.
  - `Quiz_check_returns_option_rationales_only_for_a_wrong_answer`: q1 option 2 → `selectedOptionExplanation == "Duplicates stay possible."`, `correctOptionExplanation == "Retries can repeat a message."`, `explanation` unchanged. q1 option 0 → both null. q2 (no rationales) option 0 → both null.
  - `Quiz_check_treats_a_stored_rationale_count_mismatch_as_none`: seed raw JSON where q1 has 3 options and 2 `optionExplanations`; a wrong check returns 200 with both null. Seed q1 with one whitespace rationale for the selected option; the selected field is null and the correct field is set.
  - `Quiz_attempt_freezes_option_rationales_in_history`: submit `[{ q1: 2 }, { q2: 0 }]` to `quiz-attempts`; the response's q1 result has both rationales; `GET /api/v1/study-lessons/{id}/quiz-attempts` and the single-attempt GET `GET /api/v1/study-quiz-attempts/{attemptId}` return the same values; then overwrite the lesson's `Quiz` JSON in the DB with no rationales and read history again: values are unchanged.
  - `Quiz_attempt_written_before_rationales_reads_back`: insert a `StudyQuizAttempt` row whose `Answers` is `[{"questionId":"q1","selectedOptionIndex":2,"correctOptionIndex":0,"correct":false,"explanation":"Old."}]` (follow an existing test that inserts attempts directly, or submit then overwrite `Answers`); history returns both fields `null`.
  - `Quiz_rationales_never_appear_in_lesson_workspace_or_review_views`: with the rationale lesson seeded, first submit a `quiz-attempts` with q1 answered wrong (option 2), because the review queue lists a quiz recall only after the latest attempt has a wrong answer (`ReviewQueueService.cs` about lines 232–237). Then GET the lesson, `GET /api/v1/study-workspaces/{workspaceId}` and `GET /api/v1/review`. Assert the review response has an item with `studyLessonId == lessonId` and a `quizQuestion`. Assert each raw response text contains neither `optionExplanations` nor `Retries can repeat a message.`.
- [ ] **Step 2: See it fail.** `dotnet test tests/InterviewCoach.IntegrationTests -v:q --filter "FullyQualifiedName~StudyTests"`. Expected: FAIL (missing keys / null rationales).
- [ ] **Step 3: Implement.**
  - Add the two trailing optional parameters to `StudyQuizAnswerResultView`.
  - Add `OptionRationales` (see Choices): if `correct` or `question.OptionExplanations is null` or its count ≠ `question.Options.Count`, return `(null, null)`; else return each value trimmed, with `string.IsNullOrWhiteSpace` → `null` (check before `Trim()`, so a `null` entry in corrupt JSON never throws). Guard the index (`selected`/`CorrectOptionIndex` outside the list → `null`).
  - `CheckQuizAnswerAsync` (about line 562) and `SubmitQuizAttemptAsync` (about line 504): pass the two values as the last arguments. The submit path already serializes `results`, so the frozen fields are stored.
  - `ReadAttemptResults` (about line 1110): in the `with` expression also set `SelectedOptionExplanation = Clean(item.SelectedOptionExplanation), CorrectOptionExplanation = Clean(item.CorrectOptionExplanation)` where `Clean` returns `null` for null or whitespace and the trimmed value otherwise.
  - Do not touch `ReadQuiz`, the `StudyQuizQuestionView` projection (about line 774) or `ReviewQueueService`.
- [ ] **Step 4: See it pass.** `dotnet test tests/InterviewCoach.IntegrationTests -v:q --filter "FullyQualifiedName~Study|FullyQualifiedName~Review"`. Expected: PASS.

### Task 4: Web types, shared lines and StudyQuiz

**Covers:** R6, R7

**Files:**
- Modify: `web/src/lib/study/types.ts`
- Create: `web/src/components/study/quiz-option-rationales.tsx`
- Modify: `web/src/components/study/study-quiz.tsx`
- Test: `web/src/components/study/study-quiz.test.tsx`

**Interfaces:**
- Produces: `selectedOptionExplanation?: string | null; correctOptionExplanation?: string | null` on `StudyQuizAnswerResultView`; `export function QuizOptionRationales({ selected, correct }: { selected?: string | null; correct?: string | null })`.

- [ ] **Step 1: Write the failing tests** in `study-quiz.test.tsx`, using its `quiz`, `attempt` and `apiFetchMock` helpers:
  - `"shows why the selected answer is wrong and why the correct one is right after a check"`: the check mock returns `{ questionId: "q1", selectedOptionIndex: 1, correctOptionIndex: 0, correct: false, explanation: "Retries can duplicate.", selectedOptionExplanation: "This ignores retries.", correctOptionExplanation: "Retries can repeat delivery." }`. Expect `Why your answer is not right: This ignores retries.` and `Why the correct answer is right: Retries can repeat delivery.`. Expect DOM order: the `Correct answer: …` paragraph, then the two lines, then `Retries can duplicate.` (use `compareDocumentPosition` or the paragraph order inside the feedback block).
  - `"shows targeted feedback after a full submit"`: same values in the submit `attempt(...)` results.
  - `"omits rationale lines when they are missing, null or blank"`: one result with fields absent, one with `null`, one with `"  "`; expect `queryByText(/Why your answer is not right/)` and `queryByText(/Why the correct answer is right/)` to be `null`, and the existing `Correct answer:` and explanation still shown. Also a result with only `correctOptionExplanation` set shows only that line.
- [ ] **Step 2: See it fail.** From `web/`: `npx vitest run src/components/study/study-quiz.test.tsx`. Expected: FAIL (text not found).
- [ ] **Step 3: Implement.** Add the two optional fields to the type. `QuizOptionRationales` trims each value and renders `<p className="text-sm leading-relaxed text-text-secondary">{`Why your answer is not right: ${selected}`}</p>` and `{`Why the correct answer is right: ${correct}`}` only for non-blank strings (check `typeof value === "string"`). In `study-quiz.tsx`, inside the `!feedback.correct` branch, render it right after the `Correct answer:` `<p>` and before the explanation `<p>`.
- [ ] **Step 4: See it pass.** Same command. Expected: PASS, including all existing tests.

### Task 5: Quiz history and review recall card

**Covers:** R8, R9

**Files:**
- Modify: `web/src/components/study/study-quiz-history.tsx` (about line 154)
- Modify: `web/src/components/review/review-recall-card.tsx` (about line 270)
- Test: `web/src/components/study/study-quiz-history.test.tsx`, `web/src/components/review/review-recall-card.test.tsx`

**Interfaces:**
- Consumes: `QuizOptionRationales` (Task 4).

- [ ] **Step 1: Write the failing tests.**
  - History: `"shows frozen rationale lines for a wrong answer in an expanded attempt"`: an `attempt(...)` whose wrong result has both fields; open history; expect both lines between `Correct answer: …` and the explanation. A correct result with both fields `null` shows neither line. A wrong result with blank values shows neither line.
  - Recall card: `"shows rationale lines after a wrong quiz check"`: use `quizItem()` and `openQuiz()`; the `quiz-checks` mock returns a wrong result with both fields; expect both lines after `Correct answer: …` and before the explanation. A wrong result without the fields keeps today's output.
- [ ] **Step 2: See it fail.** `npx vitest run src/components/study/study-quiz-history.test.tsx src/components/review/review-recall-card.test.tsx`. Expected: FAIL.
- [ ] **Step 3: Implement.** In history, render `<QuizOptionRationales selected={entry.selectedOptionExplanation} correct={entry.correctOptionExplanation} />` after the `Correct answer:` `<p>` only when `!entry.correct`. In the recall card, render `<QuizOptionRationales selected={result.selectedOptionExplanation} correct={result.correctOptionExplanation} />` after the `Correct answer:` `<p>` only when `!result.correct`.
- [ ] **Step 4: See it pass.** Same command. Expected: PASS.

### Task 6: Docs and gates

**Covers:** R11

**Files:**
- Modify: `docs/AI_INTEGRATION.md`, `docs/API_SPEC.md`, `docs/PRODUCT_SPEC.md`, `docs/SECURITY_PRIVACY.md`, `docs/CONTENT_VALIDATION.md`

- [ ] **Step 1:** `AI_INTEGRATION.md`: in the Guided Study bullet (about line 87), change "Lesson prompt `study-lesson-4`" and "`prompt_version` stores `study-lesson-4`" to `study-lesson-5`, keep "`study-lesson-4` additionally requires…" as history, and add one sentence: each quiz item has `optionExplanations`, one short reason per option in option order; a count mismatch or blank entry stores no rationales for that question.
- [ ] **Step 2:** `API_SPEC.md`: change the lines that name `study-lesson-4` as the current lesson prompt version (about lines 425–426) to `study-lesson-5`, keeping any sentence that describes what `study-lesson-4` introduced. In the quiz-checks and quiz-attempts result shapes (the table row at about line 414 and the shape at about line 425; update both), add `selectedOptionExplanation` and `correctOptionExplanation` (string or null). State that they are set only for a wrong answer on a lesson with rationales, appear only in check and submit responses and the attempt-history reads, and never in the lesson, workspace or review GETs.
- [ ] **Step 3:** `PRODUCT_SPEC.md`: change the current-version mention at about line 198 to `study-lesson-5` (keep history sentences). In the Study quiz section, describe the two lines and that lessons generated before `study-lesson-5` show only the generic explanation.
- [ ] **Step 4:** `SECURITY_PRIVACY.md`: keep the existing `study-lesson-4` history sentence at about line 49 unchanged and add after it: "Lesson prompt `study-lesson-5` adds only generated per-option rationales to the output, with no new input category or consent version bump." In the line about Today's Review recall (`quiz-checks`, about line 75): add that `quiz-checks` returns the selected and correct option rationales after a check, and that the review GET still never returns them.
- [ ] **Step 4b:** `CONTENT_VALIDATION.md`: in the "Guided Study prompts and rendering" paragraph (about line 177), change "lesson prompt `study-lesson-4`" to `study-lesson-5`.
- [ ] **Step 5: Run the gates.** Repo root `dotnet test -v:q`; from `web/`: `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`. Expected: all pass. Commit `task 6: document option rationales`.
