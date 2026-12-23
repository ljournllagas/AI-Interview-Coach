# Handoff: Round 3 Selected Learning Features + Parallel Implementation Guide

**Created:** 2026-12-23
**Baseline:** `main` at `22b51340f6cf3fd199df00d842c325c429f3ee22` (`docs: update design system to 4.9.0 and test upload`)
**Status:** Assessment and selected scope only. No code, schema, content or doc changes from the assessment itself.
**Purpose:** Implement the six features we actually need next (four now, two next), using parallel agents where safe, without redoing the assessment or repeating delivered Round 1/Round 2 features.

---

## 1. Scope and baseline

### 1.1 Confirmed state on `main`

- Working tree was switched to `main`, synced with `origin/main`, clean at `22b5134`.
- A prior checkout's uncommitted work on `feat/product-tour-whats-new` was preserved in `stash@{0}`; **do not drop/pop/alter that stash** in this workstream.
- Content at baseline (validated): 8 Career Profiles, 522 Interview Prep Bank questions, 41 Interview Drills, 221 glossary entries, 36 Coding Lab challenges.
- Current schema version: 2.8 (latest migration `20261222020934_AddAnswerCoachEvaluations`).
- Current AI consent: `2026-12-22-grounded-explainer`; voice consent `2026-12-19-user-keys`.
- Relevant current prompt versions: `explainer-1`, `study-lesson-4`, `study-reference-2`, `prep-brief-6`, `answer-eval-6`.

### 1.2 Already delivered — do not re-implement

All 10 Round 1 features and all 10 Round 2 features are merged on `main` (rubric-band explainer, answer diff, review recall cards, guided path, Explain-it-back, glossary recall, AI answer coach, answer library, learning activity timeline, grounded explainer), plus post-Round-2 content/UI updates (41 drills, expanded glossary, editable document titles, etc.).

Use the deferred notes in `docs/HANDOFF_TOP_10_LEARNING_FEATURES_ROUND_2.md` and `docs/DECISION_LOG.md` as evidence, not as work to redo.

### 1.3 Selected Round 3 scope

**Really need now (Wave 1):**
- **R3-1 Report-item grounded explainer** (prior rank #1)
- **R3-2 Prep Brief gaps → linked study path and Learning Plan** (prior rank #4)
- **R3-3 Misconception feedback for retrieval quizzes** (prior rank #5)
- **R3-4 Coding Lab reference-solution diff and guided debugging** (prior rank #6)

**Worth doing next (Waves 2–3):**
- **R3-5 Persisted Explain-it-back attempts and recall review** (prior rank #3)
- **R3-6 Weak-evidence review for Coding Lab and Practice Drills** (prior rank #7)

**Explicitly out of scope this round (do not build unless owner re-scopes):** STAR story bank, answer-coach/practice-drill history over time, weekly goals/planner/reminders, persisted guided-path progress. They are conditional or lower-priority; do not blend them into these specs.

### 1.4 Shared constraints

- Keep per-user data isolation. New persistence must be user-scoped and covered by account export, deletion, `DELETE /data`, account delete, test reset, backup replay/tombstone tests, and schema/API/privacy docs.
- Schema changes need EF migrations, updated `docs/DATABASE_SCHEMA.md` / `docs/database/schema.sql` / snapshot, and isolated Down-migration tests where applicable. Flag `REQUIRES-HUMAN`.
- AI changes stay behind backend `IGenerativeAIProvider`, versioned prompts, explicit user consent, budget/ledger handling, bounded/fenced untrusted input, and no content/PII/answer/code logs. Any new AI input/output category needs a consent notice version bump and human review.
- Study, Prep Bank, Interview Drills, glossary, Coding Lab and review scheduling never change mastery/Proficiency/evidence unless explicitly stated. Do not blur those boundaries.
- No general chat tutor; R3-1 remains an explicit-click, bounded grounded explainer.
- Follow `.editorconfig`, analyzer rules, existing component/accessibility/test patterns. Never weaken tests or suppress warnings without justification.
- One feature per spec/plan/implementation; one task per commit with tests in the same commit; use `fixup!` for post-commit review fixes; never `--amend`; do not merge/deploy to production.

---

## 2. Feature summary and parallelization map

| R3 ID | Prior # | Feature | Priority | Effort | AI key | New persistence | Parallel group | Blocked on |
|---|---|---|---|---|---|---|---|---|
| R3-1 | 1 | Report-item grounded explainer | Need now | M | Yes | No | Wave 1 — parallel A | — |
| R3-2 | 4 | Prep Brief gaps → linked study path + Learning Plan | Need now | M | Optional | No (reuse existing plan table) | Wave 1 — parallel B | — |
| R3-3 | 5 | Misconception feedback for retrieval quizzes | Need now | S–M | No | No (lesson quiz JSON) | Wave 1 — parallel C | — |
| R3-4 | 6 | Coding Lab reference-solution diff and guided debugging | Need now | S–M | No | No | Wave 1 — parallel D | — |
| R3-5 | 3 | Persisted Explain-it-back attempts + recall review | Next | M | No | Yes | Wave 2 — sequential | R3-3 merged |
| R3-6 | 7 | Weak-evidence review for Coding Lab and Practice Drills | Next | M | No | Yes (migration/check constraint) | Wave 3 — sequential | R3-5 merged |

**Parallel summary:** Start **R3-1, R3-2, R3-3 and R3-4 concurrently** in four separate worktrees. Once R3-3 is integrated, start **R3-5** (it can run while Wave 1 features are still finishing because it does not share code with R3-1/R3-2/R3-4). Once R3-5 is integrated, start **R3-6**. R3-5 and R3-6 must not run concurrently with R3-3 or each other because they share Study/Review files and the review-completion migration constraint.

---

## 3. Detailed recommendations

### R3-1 — Report-item grounded explainer (really need now)

**Problem / evidence**
- The grounded explainer currently supports only Study lesson whole/section, Study reference documents and revealed Prep Bank answers (`ExplainerSources`: `lesson`, `reference`, `prep_bank` in `ExplainerContracts.cs`; `ExplainerService.cs`; `GroundedExplainer` in `grounded-explainer.tsx`).
- Report-item explainers were explicitly deferred in D-117 / `PRODUCT_SPEC.md` because reports contain frozen evaluations, weaknesses, evidence and rubric snapshots plus directive-adjacent data and need a safe snapshot contract.
- `report-view.tsx` renders `RubricBandExplainer` and `AnswerDiffView` per dimension/question, but there is no explainer for dimension evidence, `What to improve` items, or the `Stronger answer` block.

**Proposed feature**
- Add explicit-click grounded explainer actions to report items:
  - dimension evidence (technical and language/delivery dimensions where assessed);
  - each priority weakness / `What to improve` item;
  - the `Stronger answer` block;
  - optionally per-question `What worked` / `What to improve` sections.
- Resolve a **frozen, safe report snapshot** server-side from the user-owned ended interview/latest completed report attempt: no hidden interview plan, directives, raw rubric instructions/system prompts, other users' data, or unrelated turns. Include only allowlisted fields needed for the selected item (question summary if needed, dimension name/score/band/evidence, weakness text, stronger answer, frozen profile/rubric version metadata).
- Reuse the three fixed modes (`Explain this simply`, `Give another example`, `Why does this matter?`), plain-text cited response, bounded caps, explicit-request-only, current AI consent/key/budget, no persistence beyond the existing usage ledger, and limited-mode notice.
- Add safe citation labels pointing to the report section/dimension/weakness (no raw internal ids or hidden data).
- Review and bump AI consent notice/privacy/onboarding/e2e fixtures if report evidence/improved answers become an explicit explainer input category; verify whether the current `2026-12-22-grounded-explainer` notice covers it or needs a new version.

**Why it helps**
- Reports are the core learning output. Explaining the exact weakness or evidence in plain language at the moment the learner reads it closes the biggest remaining comprehension gap.

**Where it plugs in**
- Backend: `src/InterviewCoach.Application/Explainer/ExplainerContracts.cs`, `ExplainerRules.cs`; `src/InterviewCoach.Infrastructure/Explainer/ExplainerPrompts.cs`, `ExplainerValidation.cs`, `ExplainerService.cs`, `Explainer.schema.json`; `src/InterviewCoach.Api/Endpoints/ExplainerEndpoints.cs`, `Program.cs`.
- Report data/snapshot: `src/InterviewCoach.Infrastructure/Interviews/InterviewDetailReader.cs`, `ReportService.cs`, report/evaluation read contracts, `InterviewEndpoints.cs` if a report item lookup route is needed.
- Web: `web/src/components/interviews/report-view.tsx`, `web/src/components/explainer/grounded-explainer.tsx`, `web/src/lib/explainer/*`, report tests.
- Consent/docs if version changes: `web/src/lib/consent/notices.ts`, privacy page, onboarding, server `appsettings.json`, `deploy/cloudrun.env.json`, e2e fixtures, `AI_INTEGRATION.md`, `API_SPEC.md`, `SECURITY_PRIVACY.md`, `DECISION_LOG.md`.

**Dependencies / risks**
- AI key + current consent + budget; likely consent version bump/review; `REQUIRES-HUMAN` for prompt, consent, frozen report snapshot boundary, citation rules and no-hidden-data tests.
- Historical reports must use their frozen profile/rubric version, not current published content.
- Do not send hidden plan/rubric/directive/other-turn data; test prompt-input allowlist and marker escaping.
- One explicit request per click; no chat history/follow-up/free-form input; bounded response and caps.
- **Parallel note:** own consent-notice files exclusively in Wave 1; no other Wave 1 feature touches them.

**Acceptance checks**
- Report dimension/weakness/stronger-answer items expose explainer only on explicit mode click; no AI call on report load.
- Request/response is user-scoped; another user or deleted interview gets 404; deleted/abandoned/no-report states fail gracefully.
- Prompt inputs contain only the allowlisted frozen snapshot; hidden plan/directives/rubric instructions/other turns are absent (tests).
- Output validates citations and length, records one usage-ledger row, persists nothing else, writes no mastery/Proficiency/report changes.
- Limited-mode/outdated-consent/key-missing states show accurate settings links; accessibility/responsive/print report behavior remains valid.

**Effort:** M.

---

### R3-2 — Prep Brief gaps → linked study path and Learning Plan (really need now)

**Problem / evidence**
- Prep Brief views contain `Requirements`, `Gaps`, `LikelyQuestions` and `StudyActions` as free text (`PrepBriefContracts.cs`), and `prep-brief-panel.tsx` renders rows and plain-text `Study actions` bullets with no links to Competency Hub, guided path, Prep Bank, glossary or Learning Plan.
- Existing assets already connect elsewhere: `PrepBriefCompetencyMatcher` maps likely questions to profile-version competencies for Practice Drill evaluation; `PrepBriefCodingPlan` maps gaps/requirements to coding challenges; `PrepBriefService.ViewAsync` composes the view; the Competency Hub and learning-plan endpoints exist.
- “Study this gap” links exist on reports/Progress/explorer, but not on Prep Brief gaps/study actions.

**Proposed feature**
- Add a read-only, additive **study path mapping** to Prep Brief views:
  - map gaps, requirements with status `gap`/`partial`, and study actions to current published Career Profile competencies using deterministic high-confidence matching; expose only confident matches; no guessed links;
  - for each mapped item render “Study this gap” links to the Competency Hub, guided path, filtered Prep Bank questions, glossary (if related) and optionally linked Coding Lab challenges; reuse `career-profiles/links` helpers where possible;
  - add an explicit **Add to Learning Plan** action for a mapped competency, reusing the existing learning-plan save/sync behavior (user must confirm; no automatic enrollment);
  - show existing mastery/review timing if cheaply available (reuse Hub/plan read services), with copy that Prep Brief and study do not change mastery unless evidence rules say so.
- Recommended MVP: derive mappings additively in the Prep Brief view/service layer using existing profile-version competencies and a stricter deterministic matcher, avoiding a prompt/input-hash change. If matching quality is insufficient, spec an opt-in prompt bump (`prep-brief-7` with validated competency keys) and handle legacy briefs/input-hash regeneration; do not silently regenerate existing briefs.
- Ensure legacy/frozen briefs remain readable without links when no high-confidence mapping exists.

**Why it helps**
- Job-specific gap analysis becomes an actual learning route inside the app instead of a dead-end text list, connecting what the role needs to existing curated content and practice.

**Where it plugs in**
- `src/InterviewCoach.Application/PrepBriefs/PrepBriefContracts.cs`; `src/InterviewCoach.Infrastructure/PrepBriefs/PrepBriefService.cs` (`ViewAsync`), `PrepBriefContentReader.cs`, `PrepBriefValidation.cs`, `PrepBriefPrompts.cs` only if prompt mapping is chosen; `PrepBriefCompetencyMatcher.cs` (extend/reuse with confidence threshold tests).
- `src/InterviewCoach.Api/Endpoints/PrepBriefEndpoints.cs` if view adds fields/routes.
- `web/src/components/prep-briefs/prep-brief-panel.tsx`, `web/src/lib/prep-briefs/types.ts`, `web/src/lib/career-profiles/links.ts`, `web/src/components/career-profiles/...`, learning plan client/panel reuse if adding plan action.
- Docs if prompt/view contract changes: `API_SPEC.md`, `AI_INTEGRATION.md`, `PRODUCT_SPEC.md`, `GLOSSARY.md` if new term; `DECISION_LOG.md` for mapping rule.

**Dependencies / risks**
- No new schema/migration for the read-only mapping/links; Add to Learning Plan uses existing user-owned learning plan table/endpoint. If prompt change is chosen: prompt version bump, validation tests, consent notice review (same inputs, new output fields likely no new category; confirm), existing briefs keep old views.
- No AI key needed for link rendering/plan saving; deterministic matching must avoid false/guessed links and handle profile version mismatch/stale keys.
- Do not alter Prep Brief input hash/prompt unless explicitly in spec; nested GET regeneration semantics must remain tested.
- `REQUIRES-HUMAN` for mapping/threshold business rules and any prompt/consent change.
- **Parallel note:** owns PrepBrief files + `prep-brief-panel.tsx`; avoid editing shared Career Profile files beyond read-only imports; no overlap with R3-1/R3-3/R3-4.

**Acceptance checks**
- Prep Brief panel links mapped gaps/actions to correct current published profile/competency hub, Prep Bank filtered question view, guided path, and other mapped destinations; validation/responsive/keyboard/screen-reader tests pass.
- Unmatched/legacy/stale competency content renders honestly with no guessed link; unknown profile/competency keys never 500.
- Add to Learning Plan prompts/acts only on explicit click, calls existing idempotent plan flow, requires auth/antiforgery, and is user-scoped; no automatic enrollment or mastery write.
- Existing Prep Brief generation/cache/input-hash, coding recommendation, likely-question practice and prep-brief tests remain green.
- No new persistence if MVP; if prompt added, version bump/validation/legacy tests pass.

**Effort:** M.

---

### R3-3 — Misconception feedback for retrieval quizzes (really need now)

**Problem / evidence**
- Generated lesson quizzes store `prompt`, `options`, `correctOptionIndex` and one generic `explanation` (`StudyLesson.schema.json`, `StudyValidation.cs`).
- `StudyQuiz` shows the correct answer and generic explanation after check/submit; `ReviewRecallCard` calls the same non-persisting `quiz-checks` endpoint and shows the same single explanation (`StudyQuizAnswerResultView` has `Explanation` only).
- `StudyPrompts.LessonPromptVersion` is `study-lesson-4` and asks only for “one correct answer and an explanation”; no distractor-specific rationale exists.

**Proposed feature**
- Extend generated lesson quiz questions with per-option rationales (or a bounded “why this is wrong” note per wrong option, e.g. `optionExplanations` aligned to options). Show:
  - after checking/submitting a wrong answer: why the selected option is wrong + why the correct option is right;
  - after a correct answer: the existing explanation (optionally why distractors are wrong on reveal);
  - same targeted feedback in quiz history (`study-quiz-history.tsx`) and Today’s Review recall card.
- Keep legacy lessons/questions without per-option rationales fully functional using the existing explanation only.
- Ensure quiz-check/submit responses remain safe: never expose rationales before an answer is checked, and never leak correct indexes in pre-attempt GETs.
- Bump lesson prompt version (e.g. `study-lesson-5`) and update schema/validation/normalization (bounds, option count alignment, optional field/legacy fallback). References/consent categories unchanged; confirm no AI consent bump is needed (prompt output shape only), but `REQUIRES-HUMAN` for prompt/schema change.

**Why it helps**
- Learners learn from why their chosen answer was wrong, not only that another answer was right; directly improves understanding during quizzes and spaced review.

**Where it plugs in**
- Backend: `src/InterviewCoach.Infrastructure/Study/StudyPrompts.cs`, `StudyLesson.schema.json`, `StudyValidation.cs`, `StudyService.cs`, `src/InterviewCoach.Application/Study/StudyContracts.cs`, `StudyEndpoints.cs` quiz-check/attempt responses.
- Web: `web/src/lib/study/types.ts`, `web/src/components/study/study-quiz.tsx`, `study-quiz-history.tsx`, `web/src/components/review/review-recall-card.tsx`, `web/src/lib/review/types.ts` if review recall shapes change.
- Docs: `AI_INTEGRATION.md`, `API_SPEC.md`, `PRODUCT_SPEC.md`, `DECISION_LOG.md`.

**Dependencies / risks**
- **No AI key at runtime** (explanations are generated with the lesson; lesson generation still needs key/current consent); no new table/migration (quiz stored in lesson JSON); existing lessons stay old prompt version and fall back.
- Prompt/validation changes require normalization tests, bounds and rejection/failure policy; avoid storing malformed/overlong rationales.
- Do not modify answer leak protections in review queue read models; rationales are returned only after a check/submit.
- **Parallel note:** owns Study quiz prompt/validation/service and quiz/review-recall UI; no overlap with R3-1/R3-2/R3-4. **Must be merged before R3-5** because R3-5 rebases onto its Study contract/validation changes.

**Acceptance checks**
- New lessons include validated per-option rationales or wrong-option explanations; malformed output rejected/handled safely; existing balanced-answer/quiz rules unchanged.
- Wrong selection displays selected-option rationale and correct-answer explanation in StudyQuiz, quiz checks, attempt history and review recall; legacy questions still display the existing explanation.
- No answer keys or rationales leak in GET review/workspace payloads before a check; quiz attempts remain persisted as before; no mastery/Proficiency/review scheduling changes.
- Prompt version records `study-lesson-5` (or chosen version) on new lessons; old lessons keep old version; tests updated.

**Effort:** S–M.

---

### R3-4 — Coding Lab reference-solution diff and guided debugging (really need now)

**Problem / evidence**
- Coding Lab has examples, three progressive hints, attempt-gated reference solution with explanation/time/space complexity, attempt history and static failure guidance (`coding-lab.tsx`, `coding/learning.ts`, `CodingLearningCatalog`, `CodingAttemptService`).
- It does not compare the learner’s attempt code with the unlocked reference solution or provide structured debugging guidance beyond a single status-keyed failure sentence.
- Attempts already store/return trimmed candidate code in history; the solution endpoint returns reference solution/explanation/complexity after an attempt exists.

**Proposed feature**
- After an attempt is available and the reference solution is unlocked, add **Compare with reference**:
  - accessible line/word diff between the latest attempt code and the reference solution (or select a history attempt);
  - clear labels for changed/added/removed lines, no colour-only meaning; mobile/overflow-safe;
  - optional short structural notes using existing explanation/time/space complexity (no new AI call; no hidden test leakage).
- Add **Debugging checklist** based on attempt status (`compile_error`, `runtime_error`, `timeout`, `failed`) and visible examples:
  - e.g. compile error → check syntax and entry point signature; runtime error → bounds/null/empty inputs; timeout → loop/recursion/complexity; failed tests → compare with examples and edge cases.
  - Never reveal hidden test names, expected outputs, harness source or reference solution before it is unlocked.
- Keep reference solution reveal state machine/attempt gating intact; compare only when solution view exists and candidate code is present.

**Why it helps**
- Comparing a learner’s attempt with a working solution and following a concrete debugging checklist teaches transferable debugging and code-reading skills instead of only showing a final answer.

**Where it plugs in**
- `web/src/components/coding/coding-lab.tsx` (solution content/attempt history areas), `web/src/lib/coding/learning.ts` and new pure diff/debug helpers + tests, `web/src/lib/coding/types.ts` if display helpers need types.
- No backend or schema change expected if solution + attempt code already available; if any extra read field is needed, make it additive and user-scoped/attempt-gated.
- Docs: `PRODUCT_SPEC.md`, `DESIGN_SYSTEM.md` if new diff pattern, `DECISION_LOG.md` if guardrails change; `REQUIRES-HUMAN` for hidden-test/non-leakage review.

**Dependencies / risks**
- **No AI key**, no persistence/migration/consent change.
- Hidden-test/solution leakage is the key risk; tests must prove no hidden test content appears and reference solution stays locked before any attempt.
- Large code diff rendering performance/accessibility; avoid mislabeling whitespace-only changes; handle no-attempt/preview/error states.
- **Parallel note:** frontend-only, no overlap with other Wave 1 features.

**Acceptance checks**
- With an attempt and unlocked solution, Compare view renders a readable accessible diff against the latest (and optionally selected) attempt; no compare before attempt/unlock.
- Status-specific debugging checklist renders only public guidance and never leaks hidden tests/source/expected outputs.
- Existing run tests, hints, examples, history restore, AI feedback and limited-mode/key-free flows remain green; mobile/print/screen-reader behavior passes.
- No AI call, no new persistence, no API/schema change needed.

**Effort:** S–M.

---

### R3-5 — Persisted Explain-it-back attempts and recall review (worth doing next)

**Problem / evidence**
- Lessons have key-free Explain-it-back prompts (`StudyLesson.explainBack`, migration `AddStudyLessonExplainBack`, `study-explain-back.tsx`), but textarea text, revealed key points and checked boxes stay in component memory only; only a manual “Save as learning record” persists a note (`PRODUCT_SPEC.md`; D-112).
- Today’s Review supports five sources: `learning_plan`, `quiz_miss`, `drill`, `prep_bank`, `glossary` (`ReviewQueueRules.cs`, `ReviewQueueContracts.cs`; check constraint widened by `AddGlossaryTermProgress`). Explain-back misses/self-rated weak prompts never become due review items.
- Reloading/navigating loses all practice state, and there is no attempt history to show whether explanations improve.

**Proposed feature**
- Persist Explain-it-back attempts per user/lesson/prompt:
  - store learner explanation text (bounded, trimmed as existing 2000-char cap), checked key point ids/text or count, self-assessment/reveal state needed for history, timestamps; title/prompt identity must be stable across lesson regenerations? Lessons are immutable once generated except column; use lesson id + prompt index/id.
  - Save on explicit action (e.g. “Finish check”/“Save attempt” or checkbox check) with loading/error/retry states; preserve existing “Save as learning record” behavior; allow deleting attempts or deleting via workspace cascade? Include lifecycle.
  - Show attempt history in `StudyExplainBack` (latest score/key-point coverage, previous attempts, expand/collapse) with honest “not mastery” copy.
- Add missed/self-rated weak prompts to **Today’s Review** as a new source (e.g. `explain_back`):
  - canonical item key (lesson id + prompt id) validated; due from a failed/weak saved attempt; 2-day fixed weak-item interval/ suppression after review completion; review completion is timing-only and never changes saved attempt text/checks or mastery;
  - Review item/recall card shows the prompt, lets the learner write/reveal/re-check in place or deep-links to the lesson anchor, and `Mark reviewed` schedules next date;
  - cap/round-robin ordering/counts updated and covered by tests.
- New table + migration; extend `ck_review_completions_source` (widening with new value and safe Down); cover export `AccountExportService`, `DELETE /data`, account deletion, `TestResetEndpoints`, `scripts/replay-tombstones.mjs`/tests, docs schema/API/privacy.
- Key-free; **no AI call** (lesson already contains prompts/key points/reference answer).

**Why it helps**
- Turns a one-off self-check into retrieval practice with history and spaced follow-up; learners can see improvement and weak concepts resurface automatically.

**Where it plugs in**
- Backend: `src/InterviewCoach.Domain/Study/StudyLesson.cs` or new domain entity, `AppDbContext.cs` + configuration/migration, `src/InterviewCoach.Application/Study/StudyContracts.cs`, `StudyService.cs`, `StudyEndpoints.cs`; `ReviewQueueRules.cs`, `ReviewQueueContracts.cs`, `ReviewQueueService.cs`; export/deletion/test reset/replay.
- Web: `web/src/components/study/study-explain-back.tsx`, `study-workspace.tsx`, `web/src/lib/study/types.ts`; `web/src/components/review/review-recall-card.tsx`/`review-queue-board.tsx`, `web/src/lib/review/types.ts`.
- Docs: `DATABASE_SCHEMA.md`, `database/schema.sql`, `API_SPEC.md`, `PRODUCT_SPEC.md`, `SECURITY_PRIVACY.md`, `GLOSSARY.md`/`DECISION_LOG.md`, handoff follow-up.

**Dependencies / risks**
- **Blocked on R3-3 merged** (shared Study prompt/validation/contracts/types and review recall UI); rebase from integration branch containing R3-3.
- New persisted user free text + lesson answer data + migration + review source check constraint; `REQUIRES-HUMAN` for free text/PII, migration, date-sensitive scheduling, export/deletion/reset/replay.
- Legacy lessons without `explainBack` prompts render unchanged; deleted workspace/lesson cascade or review orphans handled; stale keys rejected/ignored.
- Attempt save validation/idempotency and retry; avoid overwriting history accidentally; bounded retention (define in spec).
- **Sequential note:** must merge before R3-6 because R3-6 widens/reuses the same Review files/check constraint and migration chain.

**Acceptance checks**
- Explanations/key-point checks persist across reloads/devices for the signed-in user, are invisible to other users, and show attempt history correctly; “Save as learning record” still works.
- Editing/clearing/saving an attempt handles validation, loading, errors and retries; legacy/malformed prompt data doesn't crash.
- Weak/missed Explain-it-back prompts appear in Today’s Review only when due (Asia/Manila rules), with a valid deep link/in-place recall; `Mark reviewed` updates timing only and suppresses until next interval; counts/round-robin stay within cap.
- `DELETE /data`, account deletion, workspace/lesson deletion, test reset, backup replay and export cover new rows; migration Up/Down tests pass.
- No AI call, no mastery/Proficiency changes; all existing review/study tests remain green.

**Effort:** M.

---

### R3-6 — Weak-evidence review for Coding Lab and Practice Drills (worth doing next)

**Problem / evidence**
- Today’s Review has five sources only (`learning_plan`, `quiz_miss`, `drill`, `prep_bank`, `glossary`); `ReviewQueueRules.SelectSession` and counts reflect those sources.
- Coding Lab persists `coding_attempts` with status/result and feeds mastery evidence, but failed/partial attempts never resurface for review.
- Practice Drills store evaluated answers/dimensions (`practice_drills`) and are separate from reports/trends; below-target evaluations do not feed Today’s Review.
- Answer-coach evaluations also do not feed review, but there is no objective “weak” rule without an owner decision; keep that out of this MVP unless the spec explicitly adds a manual flag later.

**Proposed feature**
- Add user-scoped weak-evidence review sources for:
  - **Coding Lab:** latest attempt per `(profile, challenge)` whose status is not `passed` (e.g. `failed`, `compile_error`, `runtime_error`, `timeout`), with profile/challenge display metadata and deep link to `/coding?challenge=...`; fixed weak-item interval (2 days matching existing pattern) suppressed after `Mark reviewed` until next attempt/due; new pass clears the due item.
  - **Practice Drills:** latest evaluated drill with a documented deterministic weak condition based on stored rubric/dimension results (define exact threshold and target in spec; use existing evaluated dimension scores/target level, not guessed mastery). Deep-link `/practice/{id}` and source report/prep brief where valid.
- Preserve existing review contracts/UI behavior; add new source count fields/labels/actions, round-robin order, max-5 selection, in-place/deep-link behavior; `Mark reviewed` remains timing-only and never changes coding attempts, practice drill evaluations, mastery or Proficiency.
- Widen `ck_review_completions_source` via new migration after R3-5; cover export/deletion/test-reset/backup replay/docs and isolated Down test.
- Keep stale/removed catalog keys and malformed evaluation JSON tolerant; no content/PII logs; no AI calls.

**Why it helps**
- Failed coding attempts and below-target practice-drill answers return as spaced practice instead of being buried in history, closing the loop between evidence and improvement.

**Where it plugs in**
- `src/InterviewCoach.Application/Progress/ReviewQueueRules.cs`, `ReviewQueueContracts.cs`, `src/InterviewCoach.Infrastructure/Progress/ReviewQueueService.cs`, `ReviewEndpoints.cs`.
- Read-only projections from `CodingAttemptService`/`CodingAttempts` and `PracticeDrillService`/`PracticeDrills` (user-scoped `AsNoTracking`); no writes to those tables.
- Web: `web/src/lib/review/types.ts`, `web/src/components/review/review-queue-board.tsx`, `review-queue-card.tsx`, recall/detail components if adding in-place view; deep links.
- Lifecycle/docs: export `AccountExportService.cs`, `DeletionService.cs`, `TestResetEndpoints.cs`, `scripts/replay-tombstones.mjs`/tests, migration/snapshot, schema/API/privacy/product docs.

**Dependencies / risks**
- **Blocked on R3-5 merged** (same Review queue rules/contracts/service, migration constraint chain, lifecycle/docs); rebase from integration branch containing R3-5.
- **New migration + check-constraint change**; `REQUIRES-HUMAN` for date-sensitive scheduling, weak-condition threshold/business rules, migration Down path and lifecycle coverage.
- Avoid repeated due items: only latest attempt/evaluation per item; completion suppresses for fixed interval; a new failing attempt or new weaker evaluation can re-due after rule; a later pass/strong evaluation clears the item.
- Review queue item keys must be canonical/validated; stale practice drill sources with missing source interview/prep brief degrade gracefully.
- No AI key, no mastery/Proficiency/report/Prep Brief changes.

**Acceptance checks**
- Failed/partial Coding Lab latest attempts and weak Practice Drills appear as due items only for the signed-in user and only under documented rules; passed/strong/latest-improved items are absent.
- Counts, previews, round-robin cap, labels, deep links and `Mark reviewed` scheduling work; completion is timing-only and idempotent; stale/malformed rows do not 500.
- Export/deletion/test-reset/backup replay include new review completion values; migration Up/Down test passes; existing five review sources/tests remain green.
- No writes to coding attempts/practice drills/mastery/Proficiency; no AI calls; accessibility/responsive/e2e review flows pass.

**Effort:** M.

---

## 4. Parallel implementation guide for AI agents

### 4.1 Worktree and branch plan

Start from clean `main` at `22b5134` or, preferably, create an **integration branch** (never merge to `main`) containing this handoff file first:

```powershell
# Coordinator (from repo root; preserve the existing stash — do not touch it)
git switch main
git pull --ff-only
git switch -c feat/learning-round-3
# commit this handoff doc on the integration branch if it is still untracked
```

Create one worktree/branch per Wave 1 feature from the integration branch/`main` (do not run two agents in the same worktree):

```powershell
git worktree add ..\ai-interview-coach-r3-1 -b feat/r3-report-explainer main
git worktree add ..\ai-interview-coach-r3-2 -b feat/r3-prep-brief-paths main
git worktree add ..\ai-interview-coach-r3-3 -b feat/r3-quiz-misconceptions main
git worktree add ..\ai-interview-coach-r3-4 -b feat/r3-coding-diff main
```

After **R3-3** is merged into the integration branch:

```powershell
git worktree add ..\ai-interview-coach-r3-5 -b feat/r3-explain-back-persistence feat/learning-round-3
```

After **R3-5** is merged into the integration branch:

```powershell
git worktree add ..\ai-interview-coach-r3-6 -b feat/r3-weak-review feat/learning-round-3
```

If this handoff file is untracked when creating worktrees, copy it into each worktree at `docs/HANDOFF_LEARNING_FEATURES_ROUND_3.md` (or commit it first) so every agent reads the same source.

### 4.2 Parallel waves and dependency reasons

| Wave | Agents running concurrently | Why safe / why sequential |
|---|---|---|
| **Wave 1** | R3-1, R3-2, R3-3, R3-4 (max 4 agents) | Disjoint code areas: R3-1 = Explainer/report/consent; R3-2 = PrepBrief; R3-3 = Study quiz/review recall; R3-4 = Coding Lab UI/helpers. None requires another Wave 1 feature. |
| **Wave 2** | R3-5 (can start after R3-3 merged; may overlap with Wave 1 features still finishing) | Shares Study contracts/service/types and review recall UI with R3-3; not safe before R3-3 is integrated. No code overlap with R3-1/R3-2/R3-4. |
| **Wave 3** | R3-6 (after R3-5 merged) | Shares `ReviewQueueRules/Contracts/Service`, review read models, check-constraint migration chain and lifecycle/replay docs with R3-5; must be sequential after R3-5. |

**Do not run R3-5 and R3-6 together** — both alter the review-completion source constraint/migration, `ReviewQueueRules`/service/contracts, and the same export/deletion/test-reset/replay/docs files. Sequential migration chains are required.

### 4.3 Shared-file edit rules (to avoid merge conflicts)

Each feature branch may edit its own feature files and its own spec/plan/status notes. To keep parallel work conflict-free:

- **R3-1 owns:** Explainer backend + report UI + `web/src/lib/explainer/*`, plus consent notice version/config/privacy/onboarding/e2e fixtures **only if it bumps the consent version**. No other Wave 1 feature touches consent files.
- **R3-2 owns:** PrepBrief backend contracts/service/matcher/validation/prompts (only if prompt path chosen) + `prep-brief-panel.tsx` + PrepBrief types/client tests.
- **R3-3 owns:** Study quiz prompt/schema/validation/service/contracts + `study-quiz*.tsx` + `review-recall-card.tsx` + study/review recall types.
- **R3-4 owns:** `coding-lab.tsx`, `web/src/lib/coding/*` diff/debug helpers/types/tests.
- **R3-5 and R3-6 run sequentially** and each owns its migration/snapshot, review rules/contracts/service, export/deletion/test-reset/replay, schema/API/privacy docs, and handoff review-status update. R3-6 must rebase on R3-5 before editing shared review/lifecycle files.
- **Shared docs conflict zone** (`DECISION_LOG.md`, `API_SPEC.md`, `PRODUCT_SPEC.md`, `SECURITY_PRIVACY.md`, `GLOSSARY.md`, `DESIGN_SYSTEM.md`, `ROADMAP.md`, `docs/HANDOFF_LEARNING_FEATURES_ROUND_3.md`, `docs/database/schema.sql`, `docs/DATABASE_SCHEMA.md`, `web/src/lib/consent/*`, onboarding/privacy/e2e fixtures): keep parallel agents' edits to these minimal or defer to the coordinator/integrator. Each agent should list exact required shared-doc updates and `REQUIRES-HUMAN` files in its final report so the coordinator applies them once at integration. The sequential R3-5/R3-6 branches may update their own schema/lifecycle docs, then the coordinator reconciles with Wave 1 doc needs.
- **Never** have two agents edit the same file simultaneously; if a rebase shows an unexpected shared-file touch, coordinate at integration rather than overwriting.

### 4.4 Integration order and gates

1. Integrate **R3-3** first (smallest, unblocks Study/review chain). Re-run gates on the integration branch.
2. Start/merge **R3-5** from that state; run gates (including replay/migration tests). Then start/merge **R3-6**; run gates.
3. Merge **R3-1**, **R3-2**, **R3-4** in any order as they pass review. Resolve shared docs/consent conflicts once in the integrator branch.
4. After all six are integrated: run the full verification suite, update the Round 3 status table, apply consolidated shared docs/decision log entries, and report `REQUIRES-HUMAN` files/risks. **Do not merge to `main` or deploy.**

### 4.5 Per-feature agent workflow (every agent)

For the assigned R3 feature:

1. Read `AGENTS.md`, `GLOSSARY.md`, `docs/DECISION_LOG.md`, this handoff (feature section + parallel rules), and relevant existing code/tests. Do not re-implement Round 1/2 features or excluded features.
2. Run `/speccing` from the handoff feature section; auto-select recommended/smallest-scope answers and record decisions in the spec. Add a `DECISION_LOG.md` entry only if a boundary/architecture decision requires it (record required entry in final report if shared docs are deferred to integrator).
3. Spawn `spec-reviewer` and fix every BLOCKER/SHOULD FIX; re-review to **0 blockers / 0 should-fix**; apply cheap NITs. Budget: max 4 fix iterations; every iteration must reduce findings or stop and report STUCK.
4. Run `/planning` from the approved spec; auto-select/record decisions; spawn `plan-reviewer`; fix and re-review to **0/0** (same budget/STUCK rule).
5. Spawn a dedicated implementer subagent: task-by-task, one-task-one-commit with tests in the same commit, minimal change, risk rules, `fixup!` for post-commit review fixes, never `--amend`. Keep changes scoped.
6. Spawn a separate `code-reviewer` per task/commit diff (never the implementer; reviewer never edits code). It runs relevant checks and reports BLOCKER / SHOULD FIX / NIT. Fix and re-review/re-test to **0 blockers / 0 should-fix**, all checks green, no regressions. Same 4-iteration budget; build/test fixes use repo default max 3 iterations per failing gate; every iteration must reduce findings or stop STUCK.
7. Verification before done: targeted tests during loops, then full gates required by the handoff/repo: `dotnet test -v:q`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`; `node web/scripts/validate-content.mjs` if content changes; `node --test scripts/replay-tombstones.test.mjs` for R3-5/R3-6; relevant Playwright e2e for changed flows/full suite where feasible (if 429 rate limiter, report exact command and rerun with `RateLimiting__Fallback__PermitLimit=100000`).
8. Return: spec/plan review iterations, implementer/reviewer rounds, commit hashes, test commands/results, exact shared-doc updates required, `REQUIRES-HUMAN` files, remaining risks/notes. Do not claim done while any blocker/should-fix or failing gate remains.

### 4.6 Agent prompt template

Use this per worktree/agent:

> You own **R3-X [feature name]** in worktree `[path]`, branch `[branch]`. Read `docs/HANDOFF_LEARNING_FEATURES_ROUND_3.md` section **R3-X**, plus `AGENTS.md`, `GLOSSARY.md`, `docs/DECISION_LOG.md`. Follow the handoff's per-feature agent workflow: `/speccing` → spec-reviewer to 0/0 → `/planning` → plan-reviewer to 0/0 → dedicated implementer task-by-task (one-task-one-commit, tests same commit, minimal change, fixup! for fixes, never amend) → separate code-reviewer per diff to 0/0 with all gates green. Respect the parallel rules and edit only your owned files; do not touch other features, `stash@{0}`, `main`, or deploy. Auto-select recommended answers; never wait for user input unless an unrecoverable product decision blocks you. Return the required status report and exact shared-doc/REQUIRES-HUMAN notes.

### 4.7 Coordinator checklist

- [ ] Create/commit handoff on integration branch; create Wave 1 worktrees; confirm 4 agents.
- [ ] Track R3-1/R3-2/R3-3/R3-4; review completed branches; integrate R3-3 first.
- [ ] Create R3-5 worktree from integration; track/integrate to green.
- [ ] Create R3-6 worktree from integration; track/integrate to green.
- [ ] Integrate R3-1/R3-2/R3-4; resolve shared docs/decision log/consent conflicts.
- [ ] Run full final gates; update Round 3 delivery status table; apply all docs; report REQUIRES-HUMAN files/risks. No merge to main/deploy.
- [ ] Leave `stash@{0}` untouched and report its existence to the owner.

---

## 5. Delivery status (Round 3)

| R3 ID | Feature | Status | Spec / Plan | Commits | Review + gates |
|---|---|---|---|---|---|
| R3-1 | Report-item grounded explainer | Merged to `feat/learning-round-3` | `specs/2026-12-23-report-item-explainer-design.md` (3 review rounds) / `plans/2026-12-23-report-item-explainer.md` (4 rounds) | `93bea3d..ba18546` | Separate DeepSeek review clean (3 NITs); D-119 |
| R3-2 | Prep Brief gaps → linked study path + Learning Plan | Merged to `feat/learning-round-3` | `specs/2026-12-23-prep-brief-study-paths-design.md` (3) / `plans/2026-12-23-prep-brief-study-paths.md` (3) | `2052e84..0b8560a` | Separate DeepSeek review clean (3 NITs); D-120 |
| R3-3 | Misconception feedback for retrieval quizzes | Merged to `feat/learning-round-3` | `specs/2026-12-23-quiz-misconceptions-design.md` (2) / `plans/2026-12-23-quiz-misconceptions.md` (3) | `1fa592c..52383c4` | Separate DeepSeek review clean (1 NIT); D-121 |
| R3-4 | Coding Lab reference-solution diff and guided debugging | Merged to `feat/learning-round-3` | `specs/2026-12-23-coding-reference-diff-design.md` (2) / `plans/2026-12-23-coding-reference-diff.md` (2) | `2336184..32627e0` | Separate DeepSeek review clean (3 NITs); D-122 |
| R3-5 | Persisted Explain-it-back attempts + recall review | Merged to `feat/learning-round-3` | `specs/2026-12-23-explain-back-persistence-design.md` (4) / `plans/2026-12-23-explain-back-persistence.md` (2) | `4024fc4..6c7510f` | Separate DeepSeek review round 1: 0 blockers, 1 should-fix rejected (trailer removal); round 2 clean (0/0, 4 test NITs); D-123 |
| R3-6 | Weak-evidence review for Coding Lab and Practice Drills | Merged to `feat/learning-round-3` | `specs/2026-12-23-weak-evidence-review-design.md` (3) / `plans/2026-12-23-weak-evidence-review.md` (3) | `bf1af97..c665b0a`, fixups `0b3c80e`, `4bf7930` | Separate DeepSeek review round 1: 0 blockers, 2 test should-fix fixed, 1 rejected (trailer removal); round 2 clean (0/0, 2 NITs); D-124 |

---

## 6. Assessment caveats

- Based on code/docs/content on clean `main@22b5134`; no full test suites or live Gemini/voice flows were run during this assessment. Content counts confirmed via `validate-content.mjs` (522 Prep Bank items, 41 drills, 221 glossary entries, 8 profiles); 36 Coding Lab challenges are per `PRODUCT_SPEC.md`/catalog.
- Effort estimates are rough and exclude spec/plan review rounds. Parallelism assumes the four Wave 1 feature branches remain disjoint as listed; a scope change that crosses ownership (for example adding persistence to R3-1/R3-2 or changing shared consent files in another Wave 1 feature) requires re-checking the parallel plan.
- All prompt/consent/schema/persistence/business-rule changes need `REQUIRES-HUMAN` review, migrations/Down tests where applicable, export/deletion/test-reset/replay coverage, and updated schema/API/privacy/design docs.
- If `main` moves past `22b5134`, re-check relevant files (especially Study/Review/Explainer/PrepBrief/consent) before creating worktrees or speccing.
