# Misconception Feedback for Retrieval Quizzes (R3-3)

**Tier:** Full · **Status:** approved · **Branch:** feat/r3-quiz-misconceptions (from feat/learning-round-3)

**Goal:** When a learner picks a wrong option in a Study lesson quiz, the app tells them why that option is wrong and why the correct option is right. Today the learner sees only the correct option and one generic explanation. The feedback must appear in `StudyQuiz`, in quiz attempt history and in the Today's Review recall card. Lessons generated before this change must keep working with the generic explanation only.

Product and domain context: `docs/HANDOFF_LEARNING_FEATURES_ROUND_3.md` §3 R3-3 and §4; `GLOSSARY.md` (`Study Lesson`, `Today's Review`); `docs/DECISION_LOG.md` (D-098 quiz checks, D-101 review queue); `docs/API_SPEC.md` Study quiz sections; `docs/AI_INTEGRATION.md` Study lesson prompt.

**Risk (REQUIRES-HUMAN):** prompt version bump and lesson JSON schema change (`StudyPrompts.cs`, `StudyLesson.schema.json`, `StudyValidation.cs`). No table, migration, consent, review scheduling or mastery change.

**Autonomy note:** The owner ran this work autonomously and pre-approved recommended answers. The orchestrator made every Decision below, so each one is tagged `(default)`.

## Terms

- **Option rationale:** one short sentence for one quiz option. It says why that option is right or wrong. A quiz question stores one option rationale for each option, in the same order as the options.

## Requirements

**R1 — Prompt asks for option rationales.**
- `StudyPrompts.LessonPromptVersion` must be `study-lesson-5`.
- The lesson system prompt and `LessonUserContent` must ask for `optionExplanations` on every quiz item: one short reason for each option, in the same order as `options`, that says why the option is right or wrong.
- The JSON example in the prompt must include `optionExplanations` on each quiz item, with the same count as `options`.
- The prompt must keep the existing quiz rules: 2 to 4 questions, 3 or 4 options, one correct answer, an `explanation`, and varied correct positions.

**R2 — Schema requires option rationales.**
- In `StudyLesson.schema.json`, each quiz item must list `optionExplanations` in `required`.
- `optionExplanations` must be an array of strings with `minItems` 3 and `maxItems` 4.

**R3 — Validation stores aligned rationales or none.**
- `StudyQuizQuestionModel` must gain a trailing optional `IReadOnlyList<string>? OptionExplanations = null`.
- `StoredStudyQuizQuestion` must gain a trailing optional `IReadOnlyList<string>? OptionExplanations = null`.
- `StudyValidation.NormalizeQuiz` must trim each rationale and truncate it to 300 characters with the existing `PrepTruncate` rule.
- In production, `GeminiProvider` checks each response against the schema before validation. A quiz item without `optionExplanations`, or with fewer than 3 or more than 4 entries, fails that check. The existing repair-then-reject path (one repair call, then `AI_OUTPUT_INVALID`) applies to it like any other required field. This spec does not change that path.
- After the schema check, if the `optionExplanations` count differs from the normalized option count, or any entry is blank after trimming, the validator must store `OptionExplanations = null` for that question. The question itself must still be kept under the existing rules.
- If `optionExplanations` is `null` in the model (for example from `FakeAiProvider`, which skips the schema check), the validator must store `OptionExplanations = null` and keep the question.
- When the validator rotates options to vary the correct position, it must rotate the rationales by the same offset. After rotation, `OptionExplanations[i]` must describe `Options[i]`.
- In `StudyValidation`, a malformed `optionExplanations` must never reject the lesson or drop the question.

**R4 — Check and submit responses return targeted feedback after the answer only.**
- `StudyQuizAnswerResultView` must gain trailing optional `string? SelectedOptionExplanation = null, string? CorrectOptionExplanation = null`.
- If the answer is wrong and the stored question has rationales, `POST /api/v1/study-lessons/{id}/quiz-checks` and `POST /api/v1/study-lessons/{id}/quiz-attempts` must set `SelectedOptionExplanation` to the rationale of the selected option and `CorrectOptionExplanation` to the rationale of the correct option.
- If the answer is correct, or the stored question has no rationales, both fields must be `null`.
- If a stored question's `OptionExplanations` count differs from its `Options` count when the service reads it (for example corrupt JSON), the service must treat the question as having no rationales. It must not throw.
- If a single stored rationale is blank or whitespace, the service must return `null` for that field.
- `Explanation` must stay unchanged in every case.
- The lesson view (`StudyQuizQuestionView`), the workspace view and the review queue GET (`ReviewQuizQuestionView`) must never contain option rationales.
- The attempt-history GETs (`GET /api/v1/study-lessons/{id}/quiz-attempts` and the single-attempt GET) must return the frozen rationales from R5. These reads come after a submit, so they are allowed.

**R5 — Attempt history freezes the feedback.**
- `SubmitQuizAttemptAsync` must store both new fields in the attempt `Answers` JSON, as it stores `Explanation` today.
- `ReadAttemptResults` must return both fields. It must trim a non-null value and turn a blank value into `null`.
- An attempt stored before this change must read back with both fields `null` and must not fail.

**R6 — Web types accept the new fields.**
- `StudyQuizAnswerResultView` in `web/src/lib/study/types.ts` must gain `selectedOptionExplanation?: string | null` and `correctOptionExplanation?: string | null`.

**R7 — StudyQuiz shows targeted feedback.**
- In `web/src/components/study/study-quiz.tsx`, if the feedback is wrong and `selectedOptionExplanation` is a non-blank string, the feedback block must show `Why your answer is not right: {selectedOptionExplanation}`.
- If the feedback is wrong and `correctOptionExplanation` is a non-blank string, the feedback block must show `Why the correct answer is right: {correctOptionExplanation}`.
- These two lines must appear after the existing `Correct answer: …` line and before the existing explanation.
- If either field is missing, null or blank, the block must omit that line and keep today's output.
- Feedback after a single check and after a full submit must both follow this rule.

**R8 — Quiz history shows targeted feedback.**
- `web/src/components/study/study-quiz-history.tsx` must show the same two lines, with the same order and the same omission rule, for each wrong answer in an expanded attempt.

**R9 — Review recall card shows targeted feedback.**
- The quiz recall in `web/src/components/review/review-recall-card.tsx` must show the same two lines, with the same order and the same omission rule, after `Correct answer: …` and before the explanation.

**R10 — No other behaviour changes.**
- Quiz attempt scoring, `MissedQuestionIds`, quiz-check persistence (none), review scheduling, `Mark reviewed`, mastery, Proficiency and learning activity must not change.
- Lessons with prompt version `study-lesson-4` or older must render, check and submit as before.
- The app must not regenerate or backfill existing lessons.

**R11 — Docs.**
- `docs/AI_INTEGRATION.md` must name `study-lesson-5` and describe option rationales.
- `docs/API_SPEC.md` must document the two new result fields and state that they appear only after a check or submit.
- `docs/PRODUCT_SPEC.md` must describe the targeted feedback and the legacy fallback.
- `docs/SECURITY_PRIVACY.md` (the Today's Review recall line) must state that `quiz-checks` returns the selected and correct option rationales after a check, and that the review GET still never returns them.
- The worker must not edit `docs/DECISION_LOG.md`, `GLOSSARY.md` or the handoff. The integrator adds those entries.

## Decisions

- Store one rationale per option, aligned to `options`, not only rationales for wrong options. Reason: rotation stays a simple index shift, and the correct option gets its own "why right" line. (default)
- The schema requires `optionExplanations`, so a missing field follows the existing repair-then-reject path. Reason: structured output then asks the model for the field every time, which gives the feature real coverage. (default)
- A count mismatch or blank rationale after the schema check becomes `null` instead of rejecting the lesson. Reason: the schema cannot compare two array lengths, and the generic explanation is a safe fallback for one question. (default)
- Return rationales only for a wrong answer. Reason: the handoff says a correct answer keeps the existing explanation; this also keeps the response small. (default)
- Freeze the rationales into the attempt JSON at submit time. Reason: `Explanation` is frozen the same way today, and history must not change if the lesson JSON changes. (default)
- Do not show rationales for the other wrong options. Reason: the handoff makes this optional; the smallest useful change is selected plus correct. (default)
- No AI consent version bump. Reason: the inputs to lesson generation do not change; only the output shape grows inside the same Study lesson category. A human must confirm this at review. (default)
- 300-character cap per rationale. Reason: it matches `MaxQuizPrompt` and keeps the stored lesson small. (default)
- Wave 1 workers do not edit `DECISION_LOG.md` or `GLOSSARY.md`. Reason: parallel branches would conflict on entry numbers; the integrator adds them once. (default)

## Out of scope

- Rationales for wrong options the learner did not pick.
- Backfilling or regenerating `study-lesson-4` lessons.
- Any change to Study reference documents, Explain-it-back or the grounded explainer.
- A new review source, table or migration.
- An AI consent notice change.

## Implementation notes

Tasks in order (each a commit with its tests):

1. **Contracts and validation (R2, R3).** `StudyContracts.cs`, `StudyLesson.schema.json`, `StudyValidation.cs`. Unit tests in `tests/InterviewCoach.UnitTests/Study/StudyPromptsAndValidationTests.cs`: aligned rationales stored; rotation keeps alignment for each correct position; count mismatch, `null` and blank entries give `null` and keep the question; truncation at 300 characters; the schema (evaluated as `GeminiProvider` evaluates it) rejects a quiz item without the field.
2. **Prompt (R1).** `StudyPrompts.cs`. Unit tests assert the version string, the prompt text and that the example JSON parses with matching counts. Update tests and fixtures that assert `study-lesson-4` as the current version; leave fixtures that model a legacy lesson.
3. **Service responses and history (R4, R5).** `StudyService.cs`. Integration tests in `tests/InterviewCoach.IntegrationTests/Study/StudyTests.cs`: wrong check returns both rationales; correct check returns `null`; legacy lesson returns `null`; a stored count mismatch returns `null` without error; submit stores and history returns the fields; a pre-change attempt JSON reads back; lesson GET, workspace GET and review GET contain no `optionExplanations` or rationale text.
4. **Web types and StudyQuiz (R6, R7).** Vitest in `study-quiz.test.tsx` for check and submit paths, the omission rule and the line order.
5. **History and recall card (R8, R9).** Vitest in `study-quiz-history.test.tsx` and the review recall card test file.
6. **Docs (R11)** and the full gates.
