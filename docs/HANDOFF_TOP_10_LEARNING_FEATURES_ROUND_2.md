# Handoff: Top 10 Learning & Comprehension Enhancements — Round 2

**Created:** 2026-12-22
**Baseline:** `main` at `f29715a2377fa1721b33338eab7b39f67cb8fd94` (`docs: update glossary full web test count`)
**Status:** Assessment and recommendations only. No code, schema, content, prompt or config was changed.
**Purpose:** Give a separate session enough context to turn these proposals into specs, plans and implementation tasks without redoing the app assessment.

> **Important:** The previous round of 10 learning features is already merged on `main`. Do not re-implement those. See `docs/HANDOFF_TOP_10_LEARNING_FEATURES.md` for delivery status and notes. This document covers the **next** layer of learning and comprehension improvements.

---

## 1. How to use this handoff in a new session

1. Confirm the working tree and baseline:
   - `git status --short --branch` should show clean `main` synced with `origin/main`.
   - Record the current `HEAD`; if it has moved past `f29715a`, check whether any listed files or rules changed before writing specs.
2. Read the existing product and engineering context:
   - `AGENTS.md` and root `GLOSSARY.md` (canonical domain language; avoid introducing conflicting terms).
   - `docs/DECISION_LOG.md` (especially AI, scope, mastery, consent, review and schema decisions).
   - `docs/HANDOFF_TOP_10_LEARNING_FEATURES.md` (round 1 delivery status, resolved open questions and known NITs).
   - `docs/TECHNICAL_ARCHITECTURE.md`, `docs/API_SPEC.md`, `docs/DATABASE_SCHEMA.md` as needed.
3. Pick one feature and follow the repository's spec → review → plan → review → implementation → verification flow. Do not bundle unrelated features into one spec.
4. Before implementation, decide the open questions in section 9 with the product owner.
5. Use `REQUIRES-HUMAN` flags for any change touching consent, prompts, migrations, new persisted user data, business rules (mastery/Proficiency/review scheduling), security or PII.

---

## 2. App snapshot at baseline

AI Interview Coach is a multi-user .NET 10 + Next.js practice app covering eight published Career Profiles.

**Existing domain/content assets**

- Eight published, versioned Career Profiles with competencies, level expectations, rubric dimensions/weights/anchors, skills and scenario seeds (`content/career-profiles/`, `src/InterviewCoach.Infrastructure/CareerProfiles/`).
- Curated study resources for every latest-published competency (`StudyResourceCatalog.cs`).
- Source-validated Interview Prep Bank: 522 questions across 8 profiles and junior/mid/senior levels (`content/interview-prep/*.json`, `PrepBankCatalog.cs`, `PrepBankQueries.cs`, `PrepBankEndpoints.cs`). Each item has a prompt, markdown model answer, rubric signal, level and citation.
- Curated glossary: 174 entries with definitions, examples, aliases and related competency/question links (`content/glossary/glossary.json`, `GlossaryCatalog.cs`, `GlossaryQueries.cs`, `GlossaryEndpoints.cs`).
- 25 curated Interview Drills with self-ratings (`web/src/lib/drills/interview-drills.ts`, `InterviewDrillProgressService.cs`).
- 36 executable Coding Lab challenges with examples, hints, attempt-gated reference solutions, attempt history and optional key-gated AI feedback (`CodingChallengeCatalog.cs`, `CodingLearningCatalog.cs`, `coding-lab.tsx`).

**Learning features delivered in round 1 (already on `main`)**

1. Quiz upgrade: per-question checks, retry missed, attempt history (`study-quiz.tsx`, `StudyEndpoints.cs`).
2. Server-persisted Interview Drill progress (`interview_drill_progress`, feature ratings).
3. Study workspace syllabus, focused lesson generation and cleanup (prompt `study-lesson-3`, AI consent `2026-12-21-study-focus`).
4. Spaced-review queue — Today's Review (`review_completions`, `ReviewQueueService.cs`, `ReviewQueueRules.cs`; sources: `learning_plan`, `quiz_miss`, `drill`, `prep_bank`).
5. Text Learning Mode hints and explanations (`interview_turn_hints`, `LearningHintService.cs`, prompts `interview-hint-1`, `answer-eval-6`).
6. Competency Learning Hub and “Study this gap” links (`CompetencyHubService.cs`, `competency-hub.tsx`, `CompetencyHubContracts.cs`).
7. Prep Bank active practice: optional draft, post-reveal self-rating and bookmark (`prep_bank_progress`, `PrepBankProgressService.cs`, `prep-bank-panel.tsx`).
8. Coding Lab learning layer: examples, progressive hints, attempt-gated reference solution, attempt history and static failure guidance (`CodingLearningCatalog.cs`, `coding-lab.tsx`).
9. Global search / command palette (`SearchEndpoints.cs`, `global-search.tsx`).
10. Inline glossary and term explainers (`/glossary`, `GlossaryProvider`, `remark-glossary.ts`, `glossary-term.tsx`).

**Current constraints to respect**

- Keep per-user data isolation. All new persistence must be user-scoped and covered by account export, deletion, test reset and backup replay/tombstone tests.
- Schema changes need EF migrations, updated `docs/DATABASE_SCHEMA.md` / `docs/database/schema.sql` where applicable, and deletion/reset coverage; flag `REQUIRES-HUMAN`.
- AI calls must stay behind backend application services (`IGenerativeAIProvider`), with versioned prompts in code/config, explicit user consent, budget reservation/usage ledger and bounded, fenced/marker-escaped untrusted inputs. Never log transcripts, answers, code, keys or PII.
- Current AI consent version at baseline: `2026-12-21-study-focus` (voice consent `2026-12-19-user-keys`). Check `web/src/lib/consent/notices.ts` and the server consent constant before changing any notice; a new data category or prompt input requires a consent version bump and human review.
- A general chat tutor and large course library are deliberately out of scope today. Feature 2 is a scoped explainer and needs an explicit decision-log entry if pursued.
- Study, curated resources, Prep Bank, Interview Drills, glossary and Coding Lab tests never change mastery, Proficiency, Learning Plan evidence, assessments or Prep Briefs. Only interviews/Practice Drills/Coding Lab attempts contribute to mastery evidence. Do not blur that boundary.
- Today's Review is in-app only, key-free, and never mastery/Proficiency evidence. Review completions are timing data only.
- Existing prompt versions at baseline include `study-lesson-3`, `study-reference-1`, `answer-eval-6`, `report-4`, `prep-brief-6`, `coding-review-2`, `interview-hint-1`, `interview-turn-6`, `voice-live-2`. Confirm exact values in code before editing.
- Follow `.editorconfig` / analyzer rules and existing component/accessibility/test patterns. Do not weaken tests or suppress warnings.

---

## 3. Feature summary

| # | Feature | Effort | Primary payoff | Key existing pieces | AI key | New persistence |
|---|---|---|---|---|---|---|
| 1 | Rubric-band score explainer (“Why this score?”) | S–M | Understand scoring and the next level | Report evidence, rubric anchors, Progress dimensions, Practice Drill scores | No | No |
| 2 | Grounded “Ask about this” explainer | L | Unblock comprehension on demand | Lessons, Prep Bank answers, reports, glossary; AI provider/budget/consent | Yes | Possibly bounded thread/eval records; decide |
| 3 | AI answer coach for Prep Bank & Interview Drill answers | M–L | Feedback on your own answer | Prep Bank drafts, `practice_drills`, `answer-eval-6` evaluation pipeline | Yes | Yes (new source/table or equivalent) |
| 4 | “Explain it back” short-answer recall in lessons | M | Stronger retrieval and self-explanation | Study lesson generation/validation/quiz/schema | Optional | Configurable (attempts); MVP can avoid |
| 5 | Active-recall cards inside Today's Review | M | Review becomes practice, not navigation | `ReviewItemView`, `quiz-checks` endpoint, Prep Bank/drill endpoints | No | No (details/read API only) |
| 6 | Glossary recall mode and saved terms | M | Durable terminology understanding | 174 glossary entries, `/glossary`, `review_completions` | No | Yes (`glossary_*` table + review source) |
| 7 | Guided competency learning path / session | S–M | Coherent start-to-finish path | Competency Hub data, Prep Bank, drills, coding, resources | No | Session-local first; optional migration |
| 8 | “What the stronger answer adds” diff | S–M | Makes model answers teach explicitly | Report `improvedAnswer`, Practice Drill before/after | No | No |
| 9 | Personal answer library and attempt history | M | Revisit, revise and compare own answers | Prep Bank drafts, practice-drill answers, interview answers, coding attempts | No | No for read-only MVP; yes for Prep Bank history |
| 10 | Learning activity timeline and weekly goals | S–M | Visibility, habit, spaced-review follow-through | Existing review/study/drill/prep-bank/coding timestamps | No | No for derived timeline; yes for goals/streak |

Effort is relative: **S** = 1–2 days, **M** = several days to a week, **L** = more than a week plus review/content work.

---

## 4. Detailed recommendations

### 1. Rubric-band score explainer — “Why this score, and what earns the next band?”

**Problem / evidence**
- Report dimensions show score, weight, target and evidence, but not what the rubric band means. `report-view.tsx` shows `Weight`, score vs target and `evidence`; it does not load rubric anchors.
- `GET /api/v1/career-profiles/{key}/rubric` returns `evidenceRequirement` and band `anchors` (`1-2` … `9-10`), but only the Career Profiles explorer renders them, inside a `<details>` disclosure.
- Progress dimension breakdown and Practice Drill dimension scores also show numbers without band definitions.
- Historical reports are tied to a frozen profile/rubric version; the current rubric endpoint resolves the current active published version only (D-084). A historical report can show a different rubric than the profile's current one.

**Proposed feature**
- For each dimension on the report, show:
  - the rubric band matching the score (e.g. score 6.5 → `5-6` or exact defined band), its anchor description and the user's `evidence`;
  - “To reach the next band” guidance from the next anchor (when one exists), with a concise link to relevant study content (Competency Hub / related Prep Bank questions / skill guidance).
- Surface the same explanation on Progress dimension breakdown and Practice Drill evaluation scores without changing any score or recomputing mastery.
- Resolve the rubric for the exact interview/profile version for reports. Either add a version-aware read (for example `?version=`) or load the frozen rubric snapshot attached to the interview. Keep the current endpoint backward compatible.
- Keep missing/malformed anchors tolerant: show only available data, never fail the whole report.

**Where it plugs in**
- `web/src/components/interviews/report-view.tsx` (dimension cards and per-question dimension list)
- `web/src/components/practice/practice-drill-room.tsx`
- `web/src/app/(app)/progress/page.tsx` and Progress services/contracts
- `src/InterviewCoach.Api/Endpoints/CareerProfileEndpoints.cs` / `CareerProfileQueries.cs` / rubric view contracts
- `src/InterviewCoach.Infrastructure/Interviews/RubricSnapshot.cs`, `ReportService.cs`, `InterviewProfileSnapshot.cs` for exact-version snapshots
- `web/src/lib/progress/types.ts`, `web/src/lib/practice/types.ts`

**Dependencies / risks**
- No new persistence, AI call, consent change or schema change for the client-side/read-only version.
- For historical accuracy, verify what the report/interview detail already exposes for profile version/rubric snapshot; avoid silently mapping old scores to the current rubric.
- Treat anchors as guidance, not a promise of a score or hiring prediction.
- REQUIRES-HUMAN for any change to report/rubric-scoring presentation semantics and version resolution.

**Acceptance checks**
- A report dimension with score 7.0 displays the exact band for that profile version, evidence and next-band guidance.
- Historical reports use their frozen profile/rubric version, not the latest published version.
- Missing/unknown anchors render gracefully; no report 500s.
- Progress/Practice Drill explainers use the same mapping helper and styling.
- Keyboard, screen-reader and print layouts remain valid; no existing report/dimension assertions break.

**Effort:** S–M.

---

### 2. Grounded “Ask about this” explainer on lessons, Prep Bank answers and reports

**Problem / evidence**
- Generated lessons, reference docs, Prep Bank model answers and reports are static; when a sentence does not click, users must reread or leave the app.
- A general tutor is explicitly out of scope today (see prior handoff open questions and `GLOSSARY.md` Guided Study Workspace/Terminology exclusions).
- The app has strong AI infrastructure to keep this safe and bounded: backend `IGenerativeAIProvider`, budget reservation/ledger, fenced untrusted input prompts, prompt versioning, consent state and Prose plain-language rules.

**Proposed feature**
- A scoped explainer action attached to a specific piece of content, not a general chat:
  - on a lesson section or reference doc: “Explain this simply”, “Give another example”, “Why does this matter?”;
  - on a Prep Bank model answer or rubric signal: explain a highlighted concept or ask for a concrete example;
  - optionally on a report item: explain a rubric term or weakness without revealing hidden plan/instructions.
- Every response must be grounded only in the selected content plus its supplied resource context; include citations/source anchors back to the lesson resource, Prep Bank item or report section.
- Keep the interaction bounded: a small number of short exchanges per piece of content (or a bounded single-response explainer), no free-form persistent chat history visible across unrelated content, no outside knowledge/browsing, no chain-of-thought.
- Key/consent/budget gated; show the existing key/consent unlock paths; limited-mode users can still read all static content.
- Add a decision-log entry explicitly narrowing the tutor exclusion to “grounded per-content explainer”, and review whether the existing AI consent notice covers the new input/output category. If not, bump the consent version and update notice/privacy/onboarding/e2e copy.

**Where it plugs in**
- New application/infrastructure explainer service and prompt/schema/validation (for example `ExplainPrompts.cs`, `ExplainValidation.cs`, contracts)
- `src/InterviewCoach.Api/Endpoints/` — new endpoint(s) or additions to existing Study/PrepBank/Interview endpoints
- Budget/ledger/consent: existing AI service abstractions, `IGenerativeAIProvider`, reservation/usage code, `SettingsService`
- `web/src/components/study/lesson` rendering / `MarkdownView` action hooks, `prep-bank-panel.tsx`, `report-view.tsx`
- `web/src/lib/consent/notices.ts`, privacy/AI notice copy and tests

**Dependencies / risks**
- Largest scope item: model choice, cost caps, rate limits, abuse, prompt-injection handling and citations need a spec before code.
- REQUIRES-HUMAN: AI consent notice/version, prompt construction, user-authored content sent to Gemini, PII, budget and logging rules.
- Do not let the feature become a general chat tutor or expose hidden interview plan/rubric/directive prompt data.
- No raw lesson/answer content in logs; bound request/response lengths and number of calls.

**Acceptance checks**
- Explainer action is available only on supported content and only when key + current consent exist; blockers show accurate settings links.
- Output is validated/normalized (bounded length, required response shape), cites the supplied source(s) and rejects unusable output without persisting a broken row.
- Budget reservation/ledger row is recorded and released/reconciled per existing patterns; no other Progress/Proficiency/report records are written.
- Prompt-injection attempts inside lesson/Prep Bank text cannot change the task; hidden plan/rubric data never enters the prompt.
- Consent notice, privacy page, onboarding copy and e2e tests match the new behavior if consent changes.

**Effort:** L.

---

### 3. AI answer coach for Prep Bank and Interview Drill answers

**Problem / evidence**
- Prep Bank active practice supports a saved draft, bookmark and post-reveal self-rating only; there is no AI feedback or comparison against a rubric.
- Interview Drills have reveal, key points, model outline and self-rating, but no answer draft at all.
- Practice Drills evaluate a user's answer and show before/after, but creation is limited to:
  - a turn from an ended Interview, or
  - a likely question from a saved Prep Brief.
  `practice_drills` has a check constraint allowing only those two source shapes (`PracticeDrillConfiguration.cs`).
- The existing `answer-eval-6` evaluation pipeline, `PracticeDrillService`, budget handling and per-user practice-drill pages already implement much of the needed behavior.

**Proposed feature**
- Add “Get AI feedback on my answer” to:
  - a saved Prep Bank draft (optional draft already exists, max 2000 chars), and
  - an optional answer draft on an Interview Drill card.
- Reuse the Practice Drill evaluation path where possible: snapshot question, competency, target/judged level, rubric and answer; return normalized strengths, weaknesses, improved/stronger answer and dimension evidence against the profile rubric.
- Keep these evaluations separate from Interview reports, comparable trends, mastery/Proficiency, Learning Plan evidence and Prep Briefs (matching existing Practice Drill isolation). If later the owner wants them as mastery evidence, treat that as a separate business-rule decision.
- Key/consent/budget gated; key-free Prep Bank/Interview Drill practice remains unchanged and fully usable.
- Store the snapshot/evaluation under the user so it survives reloads and can be revisited (see feature 9); deleting all data/account must remove it.

**Where it plugs in**
- `src/InterviewCoach.Infrastructure/Interviews/PracticeDrillService.cs` and `PracticeDrillContracts.cs`
- `src/InterviewCoach.Infrastructure/Persistence/Configurations/PracticeDrillConfiguration.cs` and `AppDbContext.cs` (if extending `practice_drills` sources)
- `src/InterviewCoach.Api/Endpoints/PracticeDrillEndpoints.cs`, `PrepBankEndpoints.cs`, `PrepBankProgressEndpoints.cs`, `InterviewDrillProgressEndpoints.cs` (or a dedicated evaluation endpoint)
- `web/src/components/drills/prep-bank-panel.tsx`, `drill-deck.tsx`, `web/src/components/practice/practice-drill-room.tsx`
- `web/src/lib/practice/types.ts`, `web/src/lib/prep-bank/types.ts`
- `EvaluationPrompts.cs` / `EvaluationValidation.cs` if prompt or normalization changes
- Export/deletion/test-reset/backup replay coverage in `AccountExportService.cs`, `DeletionService.cs`, `TestResetEndpoints.cs`, scripts/tests.

**Dependencies / risks**
- Likely needs an EF migration (new source shape/check constraint and/or new table) and updated schema/snapshot docs; flag REQUIRES-HUMAN.
- Confirm current AI consent covers answer text + question/competency context sent on explicit request; bump/notice review if not.
- Rate/cost: consider requiring an explicit click per answer, using the existing reasoning/economy model aliases, and showing budget impact; no automatic calls on typing.
- Prep Bank draft is bounded at 2000 chars; Interview Drill answers need the same validation bounds, idempotency and canonical text normalization as Practice Drills.
- Do not overwrite existing Prep Bank draft/rating when saving an evaluation unless the user explicitly does so.

**Acceptance checks**
- A user can write/save a Prep Bank draft or Interview Drill answer, request feedback, see strengths/weaknesses/stronger answer and reload the saved result for the same user.
- Another user cannot read or request feedback for it; account export, deletion, test reset and backup replay remove it.
- No mastery, Proficiency, Learning Plan, report, comparable trend or Prep Brief rows are written; no Prep Bank rating changes automatically.
- Missing key/consent/budget, unusable AI output and deleted source content each produce clear, non-destructive error states.
- Prompt version/model id are stored with the evaluation; legacy Practice Drill behavior and tests remain intact.

**Effort:** M–L.

---

### 4. “Explain it back” short-answer retrieval mode in lessons

**Problem / evidence**
- Generated lessons include 2–4 retrieval multiple-choice questions with explanations; attempt history and retry-missed exist, but all retrieval is recognition-based.
- Study learning records are freeform notes with no prompt or self-check.
- Education research supports short-answer recall and self-explanation over recognition alone; this is the natural next step after the round-1 quiz upgrade.

**Proposed feature**
- Extend lesson generation to include 1–2 short-answer “Explain it back” prompts with:
  - a learner-facing prompt tied to the lesson's one-win/mission;
  - key points to mention (a concise checklist);
  - a short model explanation or reference answer, grounded in the lesson's supplied resources;
  - optional citations to resources/app evidence.
- In the lesson UI, show the prompt before/alongside the quiz: learner writes 2–3 sentences from memory, submits/toggles reveal, compares against key points, and self-marks each key point or rates confidence.
- Keep the first release key-free once a lesson exists (the prompts are generated with the lesson). Optionally add a later key-gated AI critique of the learner's short answer, with its own prompt version, consent review and budget handling.
- Decide whether short-answer attempts are persisted:
  - **Recommended MVP:** client-side/component state only; no schema change; allow “Copy to learning record” or “Save as learning record” if the learner wants to keep it.
  - **Later:** persist attempts and feed missed key points into Today's Review (requires a new table and review source logic).
- Legacy lessons generated with `study-lesson-3` (and earlier) must render normally without short-answer prompts.

**Where it plugs in**
- `src/InterviewCoach.Infrastructure/Study/StudyPrompts.cs` (bump lesson prompt version, e.g. `study-lesson-4`)
- `StudyLesson.schema.json`, `StudyValidation.cs`, `StudyGenerationService.cs`, lesson domain/entity JSON shape
- `src/InterviewCoach.Api/Endpoints/StudyEndpoints.cs` and study contracts
- `web/src/components/study/study-workspace.tsx`, `web/src/lib/study/types.ts` and tests
- A new prompt/validation path only if optional AI critique is added.

**Dependencies / risks**
- Prompt change requires version bump and validation/normalization tests; check AI consent/notice impact (lesson generation already sends resources/records, but confirm whether any new input/output category is introduced).
- Normalize/bound number of prompts, key points and answer lengths; reject malformed generated output without losing the whole lesson if possible, or follow existing validation/fail-closed behavior.
- Do not auto-create learning records or change mastery/Proficiency; no existing quiz attempt/result semantics change.
- REQUIRES-HUMAN for prompt change, any new persisted learner text, and optional AI critique behavior.

**Acceptance checks**
- New lessons include 1–2 validated short-answer prompts with key points and grounded explanation; generated lesson schema tests cover valid/invalid cases and balanced quiz behavior stays intact.
- Learners can answer, reveal, self-check and optionally save to a learning record; legacy lessons render unchanged.
- Existing quiz checks, retry missed, attempt history and lesson completion continue to pass.
- Prompt version and model id are stored with new lessons; old lessons keep their original versions.
- No mastery/Proficiency/report side effects.

**Effort:** M.

---

### 5. Active-recall cards inside Today's Review

**Problem / evidence**
- `ReviewItemView` exposes source/item key/IDs/title/description/due date and source-specific IDs (`DrillId`, `StudyWorkspaceId`, `StudyLessonId`, `QuizQuestionId`), but the `/review` page and Dashboard card only navigate away to the lesson/drill/Prep Bank question.
- A `quiz_miss` review item links to the lesson (`Open lesson`) even though the missed question, options and explanation already exist server-side and the per-question `POST /api/v1/study-lessons/{id}/quiz-checks` endpoint exists.
- Review actions are only `Mark reviewed`; users leave the queue to actually retrieve the answer.

**Proposed feature**
- Add an in-place recall interaction per review item (progressive enhancement; deep links remain):
  - **Quiz miss:** show the missed question prompt and options in the review item (never expose `correctOptionIndex` before submission), submit the choice through the existing quiz-check endpoint, reveal correct answer and explanation, offer “Try again” and reflect result; `Mark reviewed` remains timing-only.
  - **Prep Bank:** show the question prompt in place; let the learner reveal the model answer/rubric signal/source after an optional recall attempt, then rate/bookmark via existing progress endpoints; show saved state if present.
  - **Interview Drill:** show the drill prompt and key points/model outline progressively after reveal; reuse existing reading/rating controls or link to the full drill when the full deck experience is needed.
  - **Learning plan:** keep the existing practice/study links; optionally show target-level expectation/next action context.
- Load details lazily per expanded item or in the queue read model; keep request payloads bounded and user-scoped.
- Do not change the review scheduling rules, max-5 session selection, or `Mark reviewed` contract in this feature; only enrichment/interaction.

**Where it plugs in**
- `src/InterviewCoach.Application/Progress/ReviewQueueContracts.cs` (`ReviewItemView` currently lacks question prompt/options or Prep Bank/drill model content)
- `src/InterviewCoach.Infrastructure/Progress/ReviewQueueService.cs` and new read queries/contracts if adding item details
- `src/InterviewCoach.Api/Endpoints/ReviewEndpoints.cs`, `StudyEndpoints.cs` (`quiz-checks`), `PrepBankEndpoints.cs`, `PrepBankProgressEndpoints.cs`, `InterviewDrillProgressEndpoints.cs`
- `web/src/components/review/review-queue-board.tsx`, `review-queue-card.tsx`, `web/src/lib/review/types.ts`
- Existing `StudyQuiz`/Prep Bank/drill UI pieces should be reused rather than duplicating logic.

**Dependencies / risks**
- No schema/migration if detail data can be derived/loaded via existing endpoints; adding quiz prompt/options to the queue read model is a contract change only (keep no answer key in GET).
- Never expose the correct option index before a check/submit; do not let GET responses leak quiz answer keys.
- Prep Bank/drill content is static/versioned; keep question IDs/profile keys stable.
- Preserve keyboard/focus/ARIA status behavior and avoid a much heavier dashboard card; consider keeping the full interactive experience on `/review` and a concise count/summary card on the Dashboard.
- REQUIRES-HUMAN for review-scheduling semantics only if timing rules change; otherwise none for read/UI enrichment, still verify user isolation and no-logging posture.

**Acceptance checks**
- Expanding a quiz-miss item shows prompt/options, can check one answer, reveals correct answer + explanation, and never leaks the answer in the initial payload.
- Prep Bank/Interview Drill items reveal content and persist rating/bookmark through existing endpoints; `Mark reviewed` still updates only review completion timing.
- All item interactions remain scoped to the signed-in user; another user cannot fetch details by tampering with IDs.
- Dashboard card remains compact and accessible; `/review` handles loading, error, empty and keyboard states.
- Existing review API tests, Manila date rules, drill/prep-bank progress tests and e2e flows pass.

**Effort:** M.

---

### 6. Glossary recall mode and saved terms

**Problem / evidence**
- The glossary is read-only: `/glossary` supports search, letter/profile/competency filters and links to terms, competencies and Prep Bank questions; inline term popovers show definitions/examples.
- There is no bookmark/save feature, no self-testing, and no review scheduling for glossary terms.
- `content/glossary/glossary.json` has 174 entries with `term`, `aliases`, `definition`, `example`, `relatedTermIds`, `relatedCompetencies`, `sourceQuestionIds` — enough for a key-free recall deck.
- `review_completions` supports only `learning_plan`, `quiz_miss`, `drill`, `prep_bank` (extended by migration `AddPrepBankProgress`); adding a glossary source needs a check-constraint change.

**Proposed feature**
- Add per-user glossary progress:
  - save/bookmark a term;
  - self-rating after revealing a definition (`needs-practice` / `got-it`, optional confidence or simply binary), with `rated_at` timestamps;
  - optional “last practiced” metadata.
- Add a “Practice terms” mode on `/glossary` (or a focused sub-route) with:
  - term card showing term + aliases, definition/example hidden;
  - reveal, then self-rate;
  - filters by profile/competency/letter/saved status, and a short mixed session (e.g. 5–10 terms) similar to Today's Review.
- Feed `Needs practice` glossary terms into Today's Review as a new review source (`glossary`), using a fixed weak-item interval (2 days, matching quiz/drill/prep-bank pattern pending owner confirmation). Bookmark alone or `Got it` is never due. Mark reviewed from Today's Review should not alter the term rating; consider a direct “Practice” deep-link to the glossary term.
- Show term progress/saved status inline on the glossary page; optionally add save/explain actions in inline term popovers without breaking raw Markdown/a11y behavior.

**Where it plugs in**
- New domain entity/configuration/migration, e.g. `glossary_term_progress` with unique `(user_id, term_id)`, nullable rating + paired rating date, bookmark flag, cascade user FK; no content FK because the glossary is embedded/versioned content.
- New endpoints under `GlossaryEndpoints.cs` or a new `GlossaryProgressEndpoints.cs`; reuse `GlossaryCatalog`/`GlossaryQueries` validation for term IDs.
- `ReviewQueueRules.cs` (new source constant/canonicalization/2-day interval), `ReviewQueueContracts.cs` (`ReviewSourceCounts`), `ReviewQueueService.cs`, review migration check constraint.
- `AccountExportService.cs`, `DeletionService.cs`, `TestResetEndpoints.cs`, backup replay/tombstone script/tests, `docs/DATABASE_SCHEMA.md`, `docs/API_SPEC.md`.
- `web/src/components/glossary/glossary-browser.tsx`, `glossary-term.tsx`, `glossary-provider.tsx` if adding save/test actions; new practice component/tests; `web/src/lib/glossary/client.ts`/`types.ts`.

**Dependencies / risks**
- New persisted user-authored data + migration + altered check constraint: REQUIRES-HUMAN. Must cover export/deletion/reset/backup replay and privacy/schema docs.
- Ratings are not mastery/Proficiency/Prep Brief evidence, consistent with Prep Bank/Interview Drill ratings.
- Review scheduling uses Asia/Manila dates and existing 2-day weak-item rules; do not feed glossary terms into interview mastery.
- Term count is static; validate term IDs against catalog and tolerate removed/renamed entries defensively.
- Inline popovers must keep keyboard/touch/screen-reader behavior and must not wrap code blocks, links or headings (existing `remark-glossary` rules).

**Acceptance checks**
- Saved terms and ratings persist across reloads/devices for the signed-in user and are invisible to other users.
- Practice mode hides definitions until reveal, rates correctly, and filters by saved/profile/competency.
- `Needs practice` terms appear in Today's Review as `glossary` items only when due in Manila date; bookmark/`Got it` are never due; `Mark reviewed` schedules next timing without changing the rating.
- Reset progress/delete all data/account deletion/test reset/backup replay remove glossary progress; export includes it.
- Glossary page and inline explainers remain accessible and existing tests pass.

**Effort:** M.

---

### 7. Guided competency learning path / “Start here” session

**Problem / evidence**
- The Competency Hub (`CompetencyHubService.cs`, `competency-hub.tsx`) is a strong read-only hub, but presents parallel cards: profile link, title, target-level expectation, mastery, study workspaces, Practice/Study/Review actions, curated resources, Prep Bank previews, Interview Drills and Coding Lab links.
- Key-free users cannot generate lessons/references (`study-lesson-*` / `study-reference-*` require a Gemini key and resources); they must link-hop across resources, Prep Bank answers, drills and coding.
- Dashboard gives a “next step” but not a structured sequence for working through one competency; the Learning Map has suggested order and priority but no per-topic path progress.

**Proposed feature**
- Add a “Start here” / “Learn this competency” guided path on the Competency Hub (and deep-link from Dashboard/Progress/Learning Map):
  1. **Know the target:** read the selected-level expectation and, if present, “what good looks like” (can borrow rubric/primer context from feature 1 when available).
  2. **Learn:** curated study resources + progressively reveal key Prep Bank model answers (filter by selected level/competency; inline glossary works in markdown).
  3. **Check terms:** related glossary terms (link/filter to `/glossary`).
  4. **Recall/practice:** answer a Prep Bank question with draft/reveal/rating, or open the linked Interview Drill; run a tagged Coding Lab challenge when available.
  5. **Prove it:** optional AI-key-gated learning interview (“Practice”) and/or study workspace creation.
- Offer a compact 10/20/30-minute “Start a session” mode that shows the ordered steps with checkboxes/step state and keeps the learner on one page (or clear deep links); show “Next step” when returning.
- Keep step completion honest: self-marked reading steps are not mastery/Proficiency/Prep Brief evidence; if persisted for cross-device checklist, store only path-step completion metadata, not scores, and include in export/deletion/reset.
- **Recommended MVP:** session-local/client checklist or derived progress from existing activity (e.g. prep-bank rated, drill rated, coding attempted exists); avoid a new table unless owner wants persistent checkmarks.

**Where it plugs in**
- `src/InterviewCoach.Infrastructure/CareerProfiles/CompetencyHubService.cs`, `CompetencyHubContracts.cs`, `CareerProfileEndpoints.cs`
- `web/src/app/(app)/career-profiles/[profileKey]/competencies/[competencyKey]/page.tsx` and `web/src/components/career-profiles/competency-hub.tsx`
- `web/src/components/drills/prep-bank-panel.tsx` (progressive reveal/prefill already supported via query params), `drill-deck.tsx`, `coding-lab.tsx`, `glossary`
- Dashboard/Progress links (`web/src/app/(app)/page.tsx`, `progress/page.tsx`, `career-profile-explorer.tsx`)
- If persisted: new user-scoped table/migration/endpoints + export/deletion/test-reset/replay/docs.

**Dependencies / risks**
- Hub currently is read-only and writes no new persisted data; keep the expectation that reading/hub actions never change mastery/Proficiency/evidence.
- No new AI calls or consent changes for the key-free path; optional learning interview stays key/consent gated with the existing blocker UI.
- Prep Bank questions are read-only and filterable by profile/competency/level; make sure deep-link prefill and reveal behavior stay intact.
- If persisting step completion, treat it as new user data with privacy/deletion coverage; do not call it mastery.
- Required content tags for coding challenges already exist (`competencyKeys` in `CodingChallengeCatalog`/`CodingLearningCatalog`); some competencies may have no drill or coding challenge — show honest empty states and fall back to Prep Bank/study.

**Acceptance checks**
- From any competency hub, a key-free user can follow the ordered path end-to-end using existing curated resources, Prep Bank answers, drills/glossary and, where available, coding challenges.
- Every step link resolves to the correct profile/competency and preserves filters/accessibility; unknown/archived competency keys degrade safely.
- Session step state does not claim mastery or write evidence; limited mode shows accurate key-free copy and unlock path for AI practice.
- Existing hub read-only/no-writes guarantees and tests remain valid; responsive, keyboard and screen-reader behavior pass.

**Effort:** S–M (session-local/derived MVP); M if persisted.

---

### 8. “What the stronger answer adds” diff

**Problem / evidence**
- Report per-question review shows `Your answer` and `Stronger answer` in separate columns/blocks, with `What worked` / `What to improve` elsewhere. There is no diff or explicit mapping between weaknesses and the stronger answer.
- Practice Drill “Before and after” shows original/new answers side by side and dimension deltas, but no sentence-level difference; users must manually infer what changed.
- Report and practice-drill data already contain the original answer, improved answer and weaknesses; no AI change is required for a useful MVP.

**Proposed feature**
- In report per-question review and Practice Drill before/after cards, render:
  - a sentence/paragraph-level diff of original vs stronger/new answer, visually marking added, removed and changed text with text labels (not colour alone);
  - a short “What the stronger answer adds” list derived from the diff and mapped to the evaluation's weaknesses where possible (e.g. added tradeoff, concrete example, quantified impact, failure mode, validation step). Keep sourcing deterministic/client-side for MVP; if adding AI-generated annotations later, treat as prompt/schema/business-rule change with review.
- Keep the full original and stronger answers accessible (diff toggle / expand) and print-friendly for reports.
- Handle empty/very long answers safely, avoid HTML injection and preserve code blocks/inline formatting as text where needed.

**Where it plugs in**
- `web/src/components/interviews/report-view.tsx` (per-question review: `answer`, `evaluation.improvedAnswer`, `evaluation.weaknesses`)
- `web/src/components/practice/practice-drill-room.tsx` (original/new answer sections and dimension comparison)
- New shared web helper/component for text diff/annotations and tests
- Optional `EvaluationPrompts.cs` / `Evaluation.schema.json` / report prompts only if AI-structured change notes are later desired.

**Dependencies / risks**
- No backend/schema/AI/consent change for the client-side diff; keep performance reasonable on long answers (bounded answer sizes already exist).
- Accessibility: do not rely on colour alone; provide accessible labels/summary; maintain mobile stacking.
- Avoid misleading diffs from whitespace/reflow; normalize line endings/whitespace and cap rendering cost for very long text.
- If adding AI "what changed" notes, REQUIRES-HUMAN for prompt/evaluation schema and potential report regeneration/versioning.

**Acceptance checks**
- Report and Practice Drill show a diff with clearly labelled additions/removals/changes and a readable summary; original and stronger answers remain readable and copyable.
- Empty/malformed/missing improved answers fall back cleanly to existing display.
- Print layout of report remains legible; keyboard and screen readers can understand the comparison.
- Existing report-view and practice-drill-room tests keep passing with new assertions.

**Effort:** S–M.

---

### 9. Personal answer library and attempt history

**Problem / evidence**
- User-authored answers are siloed:
  - Prep Bank progress stores one current draft/rating/bookmark per question (no history),
  - Practice Drills store answers/evaluations per drill,
  - Interviews store turn answers and evaluations,
  - Coding Lab stores attempt code/results/history.
- There is no single place to revisit “what I wrote”, compare earlier and later answers for the same question/competency, or practice again from saved answers.
- Global search allows finding content/reports but is not an answer library.

**Proposed feature**
- Add a “My Answers” view (e.g. `/answers` or a section under Progress/Study) with tabs/filters for:
  - **Prep Bank:** saved drafts, ratings, bookmarks by profile/competency/status, with “Open question” / “Practice again”;
  - **Practice Drills:** attempts with source question, before/after delta, stronger answer, link to report/Prep Brief;
  - **Interviews:** per-question answers with report links (avoid duplicating full transcripts);
  - **Coding Lab:** existing attempt history links (or reuse Coding Lab history rather than duplicating code by default).
- Allow sorting by recently updated and filtering by competency; show a bounded preview and link to the full source.
- **Recommended MVP:** read-only aggregation using existing APIs/tables, no schema change. Do not store raw interview transcripts in a new copy; fetch from existing user-scoped endpoints. Prep Bank draft revision history can be a later follow-up if owner wants it (new table/retention/export coverage).
- Reuse existing search/user-ownership patterns; never log answer text or include other users' content; snippets bounded.

**Where it plugs in**
- New web route/page + nav entry if approved (`web/src/app/(app)/...`, app shell nav/sidebar/mobile drawer)
- New read-only endpoint(s) or query service under `src/InterviewCoach.Api/Endpoints/` and `Application`/`Infrastructure` (user-scoped EF queries; reuse `IUserOwned` filters)
- Existing contracts/endpoints for `prep-bank-progress`, `practice-drills`, interviews/turns, coding attempts
- If adding Prep Bank draft history: schema/migration + export/deletion/test-reset/backup replay docs and tests.

**Dependencies / risks**
- Read-only MVP avoids new persisted data/consent/schema, but query performance/privacy/user isolation must be tested; avoid returning hidden or irrelevant fields (e.g. full transcript/evaluation payloads beyond what the view needs).
- Prep Bank drafts are bounded user free text; account export already covers them. Do not send answer text to AI in this view.
- If history is added later, REQUIRES-HUMAN for migration, user data retention, export/deletion and potential PII.
- Navigation changes affect the 11-destination rail/drawer and mobile a11y tests; consider linking from an existing surface first (e.g. Progress or Study) if nav space is tight.

**Acceptance checks**
- Signed-in user sees only their own answers; filters/search work and distinguishing empty/loading/error states are present.
- Links open the exact Prep Bank question/practice drill/report/coding attempt; no hidden answer keys or other users' rows leak.
- Practice Drill before/after and report links remain accurate; no mastery/Proficiency/report records are modified.
- Keyboard/screen-reader/mobile navigation and existing shell tests pass; no answer text is logged.

**Effort:** M (read-only MVP); more with history persistence.

---

### 10. Learning activity timeline, weekly goals and review nudges

**Problem / evidence**
- Progress is interview-centric: latest comparable score, dimension breakdown, recurring gaps, recent reports, Learning recommendations and skill catalogue. Non-interview learning activity is not summarized.
- Activity data already exists with timestamps across:
  - `review_completions` (completed_at, next_review_at, source),
  - study lessons (`completed_at`), quiz attempts (`created_at`), study workspaces (`updated_at`),
  - Interview Drill progress (`rated_at`), Prep Bank progress (`rated_at`, updated),
  - coding attempts (`created_at`),
  - practice drills (`created_at`), ended interviews (`closed_at`).
- Today's Review shows due items but is in-app only; there is no weekly summary, streak or goal, and no reminder outside visiting the page.
- Progress empty states for key-free users point to drills/study/coding but don't show what they have done there.

**Proposed feature**
- Add a **Learning activity** section (Progress page, optionally a Dashboard summary card) with:
  - this week's summary in Asia/Manila: reviews completed, lessons completed, quizzes taken (with attempts/misses), drills/prep-bank questions rated, coding attempts, study workspace updates; avoid double-counting where a single event appears in multiple stores;
  - a lightweight chronological activity timeline (last N events) with links to the source item;
  - optional lightweight weekly goal or streak based on learning actions (not scores), clearly framed positively and not shame-based.
- Read-only derived queries on existing timestamps for MVP; no schema change. Persisted goals/streaks only if owner wants them (new user-scoped table/migration + export/deletion/test-reset coverage).
- Optional in-app “review due tomorrow” nudge near Today's Review; **do not** add email/push delivery unless a notification provider and privacy/deployment design are explicitly approved.
- Make clear that activity summary is not mastery/Proficiency evidence and does not change review scheduling.

**Where it plugs in**
- `web/src/app/(app)/progress/page.tsx`, possibly Dashboard `page.tsx` and `web/src/components/progress/...`
- New read-only progress activity query/endpoint or service in `src/InterviewCoach.Infrastructure/Progress/` / `ProgressEndpoints.cs` / contracts
- Existing timestamp tables in `AppDbContext` and user-scoped query patterns
- If persisted: migration/config/entities, `AccountExportService.cs`, `DeletionService.cs`, `TestResetEndpoints.cs`, replay scripts/tests, schema/API docs.
- `web/src/lib/progress/types.ts`, Manila date helpers (`web/src/lib/dates.ts`), tests.

**Dependencies / risks**
- Derived data can be computed on demand; verify query counts/indexes and avoid loading large transcripts/code in the summary query.
- Asia/Manila week boundary must be explicit and tested around UTC day boundaries.
- Do not imply that activity count equals learning quality or mastery; do not create a readiness/hiring score (D-049).
- Goals/streak persistence or notifications are scope expansions requiring user data/deletion or new infra; flag REQUIRES-HUMAN if pursued.
- If adding a nav/dashboard element, keep the shell's accessibility and responsive tests passing.

**Acceptance checks**
- Summary counts match underlying user-scoped records (including timezone boundary tests) and exclude other users.
- Timeline items link to the exact source and handle deleted/missing sources gracefully.
- No AI calls, no writes, no mastery/Proficiency changes; no sensitive content logged.
- Empty/loading/error states work for new and key-free users; progress tests, tsc/lint/build and a11y checks pass.
- If goals persist, export/delete/reset/tombstone replay and schema docs cover them.

**Effort:** S–M (derived MVP); M+ with persisted goals/reminders.

---

## 5. Suggested delivery order

**Wave 1 — low-risk comprehension wins (1–2 sprints)**
1. **#1 Rubric-band score explainer** — read-only, no AI/schema, immediately explains reports.
2. **#8 Stronger-answer diff** — client-side, no backend risk, visibly improves every report/practice drill.
3. **#5 Active-recall cards in Today's Review** — reuses quiz-check/progress APIs; makes the round-1 review feature effective.
4. **#7 Guided competency path** — mostly frontend/read-only composition; key-free learners benefit immediately.

**Wave 2 — core learning upgrades**
5. **#4 “Explain it back”** — prompt/schema/validation change; key-free once generated.
6. **#6 Glossary recall mode** — first new persistence/migration in this round; extends Today's Review.
7. **#3 AI answer coach** — extends Practice Drill evaluation to Prep Bank/Interview Drills; needs migration/consent/business-rule review.

**Wave 3 — discovery, scope and insight**
8. **#9 Personal answer library** — read-only first, mostly composition of existing data.
9. **#10 Learning activity timeline** — derived queries, optional goals later.
10. **#2 Grounded “Ask about this” explainer** — largest scope/consent/cost item; only after explicit decision-log approval.

**Sequencing dependencies**
- #1 should land before #7 if the guided path wants to show “what good looks like”; not strictly blocking.
- #5 and #6 both extend Today's Review; #5 first avoids changing the review schema until UI patterns are proven.
- #3 and #9 share saved-answer feedback data; decide storage source in the #3 spec so #9 can read it.
- #4 and #6 can both feed future review sources; do not add them ad hoc without extending `ReviewQueueRules`/check constraints deliberately.
- #2 should reuse the AI safety/consent/budget patterns established in #3 and existing Study/Coding AI endpoints.

---

## 6. Verification expectations for each implementation task

- **Tests first / alongside code:** unit/integration tests for new endpoints, validation, user isolation, deletion/export/reset coverage, and any new React components; bug fixes include regression tests.
- **Schema changes:** EF migration, updated `docs/DATABASE_SCHEMA.md` and `docs/database/schema.sql`, updated snapshot, deletion/reset/export/backup-replay tests, migration up/down review; `REQUIRES-HUMAN` flag naming every affected file.
- **AI / prompt changes:** versioned prompt/schema, validation/normalization tests, consent notice/version check, budget reservation/ledger tests, fenced untrusted input/cap tests, no content logging; `REQUIRES-HUMAN` for prompt, consent/PII and business-rule semantics.
- **Web changes:** component tests, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`; verify keyboard, screen reader labels, focus restore, responsive layouts, print where relevant; update Playwright e2e for changed critical flows. Note: full Playwright runs may hit the pre-existing 600/min fallback rate limiter in unrelated sign-in tests unless `RateLimiting__Fallback__PermitLimit=100000` is supplied to `e2e-up.ps1` (documented in prior handoff).
- **Content changes:** extend validation (`node web/scripts/validate-content.mjs`, `verify-snippets.mjs` where relevant), update counts/coverage tests.
- **Business rules:** never silently change mastery/Proficiency/review scheduling semantics; any change requires explicit spec approval and `REQUIRES-HUMAN` review.
- **No weakening tests, no suppressed analyzer warnings without justification, no AI attribution in commits/code, no workflow/spec references inside code comments/test names.**

---

## 7. Open questions for product/owner before implementation

1. **Scoped explainer scope:** Is a grounded per-content explainer approved as a narrow exception to the “no general chat tutor” boundary? What per-content call cap, model alias and budget ceiling are acceptable? (Recommended: bounded single/multi-turn explainer tied to a lesson/answer/report item, citations mandatory, no free-form tutor.)
2. **AI answer coach evidence boundary:** Should Prep Bank/Interview Drill AI feedback remain isolated like Practice Drills (recommended), or count toward mastery/Proficiency? If isolated, should it still appear in Prep Brief evidence later?
3. **Glossary review scheduling:** Should `Needs practice` glossary terms use the same fixed 2-day weak-item interval as quiz misses/drills/Prep Bank, and do saved/bookmarked terms ever become due? (Recommended: 2-day weak-item interval; bookmark alone never due.)
4. **Guided path persistence:** Session-local/derived step checklist for MVP, or cross-device persisted step completion? (Recommended: session-local/derived first; persist only if users need it.)
5. **Short-answer persistence:** Keep “Explain it back” attempts client-side/learning-record only, or persist them and feed missed key points into Today's Review? (Recommended: client-side/self-check first; optional future table.)
6. **Answer library history:** Read-only aggregation of current answers for MVP, or add Prep Bank draft revision history? (Recommended: read-only first.)
7. **Activity goals/reminders:** Derived weekly summary only, persisted weekly goal/streak, or email/push reminders? (Recommended: derived summary first; no notification infrastructure without a separate design.)
8. **Rubric version surface:** Should the version-aware rubric endpoint be public under `/career-profiles/{key}/rubric?version=` or embedded in report detail? (Recommended: additive optional version query with existing default behavior unchanged.)

---

## 8. Assessment caveats

- Based on repository code, docs, content and existing delivery records on `main@f29715a`; live Gemini-dependent and live voice flows were not re-run during this assessment.
- Counts (8 profiles, 522 Prep Bank items, 174 glossary entries, 25 Interview Drills, 36 Coding Lab challenges) and round-1 delivery details come from the current content/catalog and `docs/HANDOFF_TOP_10_LEARNING_FEATURES.md`; re-verify with catalog tests/scripts if content changed since baseline.
- Effort estimates are rough, assume one experienced developer familiar with the codebase, and exclude spec/plan/review rounds.
- All new user-authored data (glossary progress, standalone AI answer feedback, persisted path progress, answer history, goals) must be added to account export, deletion, test reset, backup replay and privacy/schema docs before shipping.
- If `main` has moved since `f29715a`, re-check whether round-1 files (especially review, study, practice-drill, consent and rubric code) changed before turning these proposals into specs.

---

## 9. Delivery status (Round 2)

Delivery branch: `feat/learning-top-10-round-2` (from `main`). Each feature follows spec -> spec review -> plan -> plan review -> implementer -> code review, with full gates per feature.

| Order | # | Feature | Status | Spec / Plan | Commits | Review + gates |
|---|---|---|---|---|---|---|
| 1 | 1 | Rubric-band score explainer | Done | `docs/superpowers/specs/2026-12-22-rubric-band-explainer-design.md` (2 rounds, 0/0) · `docs/superpowers/plans/2026-12-22-rubric-band-explainer.md` (2 rounds, 0/0) | `2a196cc`, `b85b1f3`, `3b90311`, `68a0367`, `5b410e1`, `44a9581`, `114a909` (fixups: `7752c00` review NIT, `522ed78` review NIT, handoff review-fix follow-up) | Code review: 0 blockers / 0 should-fix after 1 fix round (initial review: 1 should-fix — handoff gate counts now confirmed by an isolated full re-run — and 3 NITs: 2 fixed in `7752c00`/`522ed78`, 1 deferred sequential rubric fetch). Full gates: `dotnet test -v:q`: 1843 total, 1839 passed, 4 pre-existing skipped, 0 failed (15m15s, exit 0); `npm test`: 125 files, 1134 passed; `npx tsc --noEmit`, `npm run lint`, `npm run build` pass. No schema/migration/new persisted data/AI/package/write change. REQUIRES-HUMAN: rubric version resolution and presentation files listed in spec/D-108. |
| 2 | 8 | "What the stronger answer adds" diff | Done | `docs/superpowers/specs/2026-12-22-answer-diff-design.md` (3 rounds, 0/0) · `docs/superpowers/plans/2026-12-22-answer-diff.md` (2 rounds, 0/0) | `b5b884a`, `9f7da3a`, `af0e82d`, `dbf4bbb`, `a6f87f3`, `2fbbd1a` (docs follow-up) | Code review: 0 blockers / 0 should-fix after 1 review round (1 NIT: handoff review status updated in the docs follow-up). Gates: `npm test`: 127 files, 1157 passed; `npx tsc --noEmit`, `npm run lint`, `npm run build` pass; targeted Vitest 4 files/93 passed re-run in review. .NET backend unchanged since the green full-suite run (1843 total / 1839 passed / 4 skipped / 0 failed) and no schema/API/AI/consent/package change. REQUIRES-HUMAN: none (client-side presentation only). Risks: diff is sentence/line-level; identical, missing, blank, punctuation-only or over-limit answers show no diff. |
| 3 | 5 | Today's Review active-recall cards | Done | `docs/superpowers/specs/2026-12-22-review-recall-cards-design.md` (2 rounds, 0/0) · `docs/superpowers/plans/2026-12-22-review-recall-cards.md` (2 rounds, 0/0) | `523867c`, `3090098`, `13b476e`, `de7a5a9`, `ad8855d`, `b501768`, `0fafed3`, `57beed4` (docs/handoff; review status updated in follow-up) | Code review: 0 blockers / 0 should-fix after 1 review round (1 NIT deferred: additional stale/unmount tests for Prep Bank and Drill panels; implementation mounted/epoch guards were verified; review targeted Vitest 4 files/53 passed). Gates: `dotnet test -v:q`: 1844 total, 1840 passed, 4 pre-existing skipped, 0 failed (16m44s, Test run summary: Passed!); `npm test`: 129 files, 1187 passed; `npx tsc --noEmit`, `npm run lint`, `npm run build` pass. Targeted: `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~ReviewQueueTests"`: 28 passed; recall/board/types Vitest: 62 passed across 5 files. No schema/migration/new endpoint/new persisted data/AI/consent/package change. REQUIRES-HUMAN: none. Risks: Prep Bank/drill rating changes refetch the review queue and remove no-longer-due items; quiz checks never create attempts or completions; recall content is read-only user-scoped and omits answer keys/explanations/drafts/saved flags; unknown catalog drills or invalid/missing content render no toggle. |
| 4 | 7 | Guided competency learning path ("Start here") | Done | `docs/superpowers/specs/2026-12-22-guided-competency-path-design.md` (2 rounds, 0/0) · `docs/superpowers/plans/2026-12-22-guided-competency-path.md` (3 rounds, 0/0) | `f5c7e55`, `ebede38`, `e43a62e`, `9531abd`, `e3f4d17` (docs/handoff; fixups `3359de1` labels, `2a0ffe4` doc wording, handoff review-status follow-up) | Code review: 0 blockers / 0 should-fix after 1 review round (3 NITs: 2 fixed in `3359de1`/`2a0ffe4`, 1 deferred - prefilter is reset if the initial glossary fetch fails and Retry later loads entries; reviewer targeted Vitest 6 files/65 passed, tsc clean). Gates: `npm test`: 130 files, 1216 passed; `npx tsc --noEmit`, `npm run lint`, `npm run build` pass. Targeted Vitest: links 15 passed; glossary page/browser 28 passed; hub/guided-path/hub-page 22 passed. .NET backend unchanged since the green full-suite run (1844 total / 1840 passed / 4 skipped / 0 failed) and no schema/API/AI/consent/package change. REQUIRES-HUMAN: none (session-local read-only UI and validated page query prefilter; verified no storage/API/fetch/writes). Risks: checklist and session length reset on reload/navigation (component memory only, not saved, not mastery/Proficiency/Prep Bank progress or review evidence); missing prep/drill/coding content shows honest fallback copy. |
| 5 | 4 | "Explain it back" short-answer retrieval | Done | `docs/superpowers/specs/2026-12-22-explain-back-retrieval-design.md` (3 rounds, 0/0) · `docs/superpowers/plans/2026-12-22-explain-back-retrieval.md` (3 rounds, 0/0) | `7216c36`, `f274ef1`, `418686e`, `7fcc948`, `bb998d1` (docs/handoff; handoff hash recorded in follow-up) | Code review: 0 blockers / 0 should-fix after 1 review round (2 NITs accepted: coded-error copy uses the house `userMessage` fallback convention; prompt wording redundancy is optional polish. Reviewer re-ran `StudyPromptsAndValidationTests` 18 passed, study 3-file Vitest 59 passed, `npx tsc --noEmit` exit 0; full suite not re-run by reviewer). Gates: `dotnet test -v:q`: 1851 total, 1847 passed, 4 pre-existing skipped, 0 failed (16m11s, exit 0); `npm test`: 131 files, 1230 passed; `npx tsc --noEmit`, `npm run lint`, `npm run build` pass. Targeted: `StudyPromptsAndValidationTests` 18 passed; `StudyTests|StudyMigrationTests|AllDataDeletionTests|TestResetEndpointTests` 33 passed; `StudyMigrationTests|InitialMigrationTests|StudyTests` 24 passed; web `study-explain-back` 11 passed; study workspace/quiz 3 files/59 passed. Schema 2.6 migration `AddStudyLessonExplainBack` adds only `study_lessons.explain_back jsonb not null default '[]'::jsonb` (`Down` drops it); lesson prompt `study-lesson-4`, reference `study-reference-2` unchanged; no new AI call/input category/consent/budget/ledger, quiz/mastery/Proficiency/review or package change. REQUIRES-HUMAN: prompt/schema/validation/migration/model/view/component and test/docs files listed in the spec/D-112. Risks: generated short-answer prompts/grounding need human prompt review; learner explanations stay in component memory and are not persisted unless explicitly saved as a learning record; legacy/malformed stored explain-back JSON renders no prompts. |
| 6 | 6 | Glossary recall mode, saved terms and Today's Review source | Done | `docs/superpowers/specs/2026-12-22-glossary-recall-design.md` (3 rounds, 10/10, 0/0) · `docs/superpowers/plans/2026-12-22-glossary-recall.md` (3 rounds, 9.5/10, 0/0) | `d73d7c7`, `29bea73`, `6c9dea6`, `075ed4e`, `732dbfe` (fixups `7d224a9`, `3122dd1`, `c338ba3`, `4764bf9`, `d33672d`; docs `14d1782`, handoff `a449759`) | Code review: 0 blockers / 0 should-fix / 0 NIT after 3 review rounds (round 1: 2 should-fix fixed in `3122dd1` UI per-flow pending guards and `c338ba3` executed Down migration test; round 2: 1 should-fix + 1 NIT fixed in `4764bf9` isolated-DB dynamic-latest Down test and `d33672d` Practice terms busy guard; round 3: APPROVE 0/0/0). Gates: `dotnet test -v:q`: 1886 total, 1882 passed, 4 pre-existing skipped, 0 failed (16m29s, exit 0); `npm test`: 133 files, 1262 passed; `npx tsc --noEmit`, `npm run lint`, `npm run build` pass; `node --test scripts/replay-tombstones.test.mjs`: 31 passed; `node web/scripts/validate-content.mjs`: 0 errors/0 warnings (174 glossary entries); targeted backend: migration 15 passed, progress/lifecycle 18 passed, `ReviewQueueTests` 32 passed, rules unit 42 passed, `GlossaryTermProgressMigrationTests` (incl. isolated-DB Down test) 7 passed twice; web `glossary-browser.test.tsx` 31 passed; Playwright `npx playwright test e2e/glossary.spec.ts e2e/glossary-recall.spec.ts`: 2 passed (one isolated and one combined rerun after a transient save-button timeout; no 429). Schema 2.7 migration `AddGlossaryTermProgress` creates `glossary_term_progress` and widens `ck_review_completions_source` with `glossary` (`Down` deletes glossary completions, restores four-value check, drops table); no new AI call/prompt/consent/budget/ledger/mastery/Proficiency/content/package change. REQUIRES-HUMAN: migration/configuration/snapshot, domain/contracts/rules/service/endpoints/Program, review rules/contracts/service, export/deletion/test-reset/replay, web glossary/review components/tests and schema/API/privacy/design/product docs listed in the spec/D-113. Risks: framework returns 405 (not 404) for `PUT /api/v1/glossary-progress/` trailing-slash missing segment (no coded body/mutation; test accepts framework rejection); progress fetch is server best-effort and mutations disabled until ready/Retry; practice session is a snapshot capped at 8; completion timing only never changes rating/saved; stale stored term rows are returned by GET but PUT/review reject them; `Down` migration verified by an isolated-database EF migrate down/up test (shared fixture DB is never downgraded). |

| 7 | 3 | AI answer coach for Prep Bank and Interview Drills | Done | `docs/superpowers/specs/2026-12-22-ai-answer-coach-design.md` (3 rounds, 0/0) – `docs/superpowers/plans/2026-12-22-ai-answer-coach.md` (3 rounds, 10/10, 0/0) | `62f6d08`, `21db071`, `488361a`, `530aabf`, `426d35e`, `57162bb`, `bc0f039` (docs `a72c30e`, handoff `f991fa8`) | Code review: 0 blockers / 0 should-fix after 1 review round (4 notes: malformed stored-evaluation replay returns 502 instead of 200 contract wording — deliberate, only reachable via manual DB corruption; Prep Bank request sends trimmed `savedDraft` while spec wording literally names `answerDraft` — server trims identically; `TryReadFeedback` allows null elements inside strengths/weaknesses before web normalizer drops them; handoff review-status update; reviewer independently ran replay 31 passed + answer-coach lib/components Vitest 3 files/40 passed and confirmed migration/snapshot/lifecycle/export placement/tests/docs). Gates: `dotnet test -v:q`: 1916 total, 1912 passed, 4 pre-existing skipped, 0 failed (17m32s, exit 0); `npm test`: 136 files, 1318 passed; `npx tsc --noEmit`, `npm run lint`, `npm run build` pass; `node --test scripts/replay-tombstones.test.mjs`: 31 passed. Targeted backend: `AnswerCoachRulesTests|EvaluationPromptsTests|EvaluationValidationTests` 52 passed; `AnswerCoachMigrationTests|InitialMigrationTests` 7 passed; `AnswerCoachTests|PracticeDrillTests|PrepBankProgressTests|InterviewDrillProgressTests|ReviewQueueTests` 88 passed; `AnswerCoachTests|AllDataDeletionTests|TestResetEndpointTests|GlossaryProgressTests` 36 passed. Targeted web: answer-coach lib 27 passed, panel 13 passed, prep-bank/drill/pages 76 passed, drills page 11 passed (and full `npm test` green). Playwright `e2e/drills.spec.ts` updated (owner AI-available assertions, no answer-coach POST on key-free flow, limited-mode non-owner onboarding test) but not run: the local e2e stack API at `:5080` predates this feature and `/health/ready` timed out; rerun via `scripts/e2e-up.ps1` and add `RateLimiting__Fallback__PermitLimit=100000` if the pre-existing 600/min limiter affects the run. Live Gemini answer-coach success cannot run in the default e2e stack without a real key; manual real-key verification remains for the human reviewer. Schema 2.8 migration `AddAnswerCoachEvaluations` creates only `answer_coach_evaluations` (`Down` drops it); `EvaluationPrompts`/`EvaluationValidation`/`answer-eval-6` unchanged; no new AI call type/prompt/consent version/budget model/packages/content and no mastery/Proficiency/report/Prep Brief/Practice Drill/Today's Review evidence writes. REQUIRES-HUMAN: `src/InterviewCoach.Domain/AnswerCoach/AnswerCoachEvaluation.cs`, `src/InterviewCoach.Application/AnswerCoach/AnswerCoachContracts.cs`, `AnswerCoachRules.cs`, `src/InterviewCoach.Infrastructure/AnswerCoach/AnswerCoachService.cs`, `Persistence/Configurations/AnswerCoachEvaluationConfiguration.cs`, `Persistence/AppDbContext.cs`, `Persistence/Migrations/*_AddAnswerCoachEvaluations*.cs` + `AppDbContextModelSnapshot.cs`, `src/InterviewCoach.Api/Endpoints/AnswerCoachEndpoints.cs`, `src/InterviewCoach.Api/Program.cs`, `src/InterviewCoach.Infrastructure/Users/AccountExportService.cs`, `Deletion/DeletionService.cs`, `src/InterviewCoach.Api/Endpoints/TestResetEndpoints.cs`, `scripts/replay-tombstones.mjs`/test, `docs/database/schema.sql`, `docs/DATABASE_SCHEMA.md`, `web/src/lib/answer-coach/*`, `web/src/components/answer-coach/*`, `web/src/components/drills/prep-bank-panel.tsx`, `drill-deck.tsx`, web/backend tests and docs. Human notice confirmation required: confirm the current `2026-12-21-study-focus` notice covers curated Prep Bank question text and the Interview Drill prompt under its answers/transcripts and Career Profile competency wording (no version bump made). Risks: concurrent answer-coach requests serialize on a transaction-scoped advisory lock (identical `answerId` reuses one AI call; different `answerId` lets the last committed row win); stored rows for removed content/profile items stay listed/exported but are rejected by POST and ignored by the web UI; feedback availability depends on key/consent/monthly budget and fails non-destructively; the Interview Drill draft is component-memory only until requested and resets with the page; malformed stored `evaluation` rows are skipped by GET without failing the list. |

| 8 | 9 | Personal answer library and attempt history (read-only) | Done | `docs/superpowers/specs/2026-12-22-answer-library-design.md` (2 rounds, 9/10, 0/0) - `docs/superpowers/plans/2026-12-22-answer-library.md` (2 rounds, 9/10, 0/0; 3 optional NITs) | `c26d2fc`, `a0ebdb8`, `97e113a` (docs `b88acee`; handoff `c3d36dd`) | Code review: 0 blockers / 0 should-fix after 1 review round (3 NITs/notes: optional shared cap constant instead of repeated 20; Coding Lab count and top-20 are two queries so a concurrent insert can briefly differ, spec-allowed; handoff review-status follow-up — reviewer independently ran `AnswerLibraryRulesTests` 10, `AnswerLibraryTests` 10, 7 web test files/101 passed, `tsc --noEmit` exit 0, replay 31 passed). Gates: `dotnet test -v:q`: 1936 total, 1932 passed, 4 pre-existing skipped, 0 failed (17m57s, exit 0; no build or analyzer warnings); `npm test`: 141 files, 1380 passed; `npx tsc --noEmit` exit 0; `npm run lint` pass; `npm run build` pass; `node --test scripts/replay-tombstones.test.mjs`: 31 passed. Targeted backend: `AnswerLibraryRulesTests` 10 passed; `AnswerLibraryTests` 10 passed; `PrepBankProgressTests|PracticeDrillTests|CodingAttemptTests|InterviewTurnTests|AnswerCoachTests|ReviewQueueTests` 141 passed. Targeted web: `answer-library` lib 35 passed; `answers-page|answer-library-browser|progress-page|app-shell` 66 passed. Playwright: `npx playwright test e2e/answers.spec.ts e2e/accessibility-responsive.spec.ts`: 6 passed (34.2s) against the local stack started by `scripts/e2e-up.ps1` with `RateLimiting__Fallback__PermitLimit=100000` (pre-existing 600/min fallback limiter caveat; existing web dev server at :3000 reused; API stopped after the run). Feature 7 prerequisite markers verified and `AnswerCoachService.ListAsync` signature matched the plan with no adaptation needed. Schema stays 2.8; `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, `docs/AI_INTEGRATION.md`, `content/**` and `scripts/replay-tombstones.mjs` are unchanged; no migration, new persisted data/table, export adjacency, deletion, test-reset or replay change; no AI/prompt/consent/budget/ledger/audit/write/content/package change. REQUIRES-HUMAN: `src/InterviewCoach.Application/AnswerLibrary/AnswerLibraryContracts.cs`, `AnswerLibraryRules.cs`, `src/InterviewCoach.Infrastructure/AnswerLibrary/AnswerLibraryService.cs`, `src/InterviewCoach.Api/Endpoints/AnswerLibraryEndpoints.cs`, `src/InterviewCoach.Api/Program.cs`, `web/src/lib/answer-library/*`, `web/src/components/answers/*`, `web/src/app/(app)/answers/page.tsx`, `web/src/app/(app)/progress/page.tsx`, `web/src/components/app-shell/nav.ts`, backend/web/e2e tests and docs (`API_SPEC`, `SECURITY_PRIVACY`, `DESIGN_SYSTEM`, `PRODUCT_SPEC`, `GLOSSARY`, `DECISION_LOG`, `ROADMAP`, this handoff) for read-only PII/user free-text previews to the owner, query isolation/field minimization, no logs/writes/AI, and accessible responsive UI. Risks/caveats: only the latest 20 items per source are shown while counts are full; stale Prep Bank rows are omitted from the array and count; practice-drill before/stronger previews are null when the source turn or stored evaluation is unavailable or malformed; ended unevaluated interview `#review-{turnId}` links land gracefully at report top; Coding Lab is link-only metadata without code; answer-coach reads Feature 7 stored rows and omits malformed feedback; `/answers` is the only `accessibility-responsive` route intentionally without a current nav item (Progress links to it; nav stays 12 destinations and the test asserts zero current nav items there while other routes keep the existing assertion); consent-withdrawal setup uses the actual `DELETE /api/v1/settings/consent` 204 response before asserting 200 on the library GET. |

| 9 | 10 | Learning activity timeline and weekly summary (derived, read-only) | Done | `docs/superpowers/specs/2026-12-22-learning-activity-timeline-design.md` (2 rounds, 9/10, 0/0) - `docs/superpowers/plans/2026-12-22-learning-activity-timeline.md` (2 rounds, 9.5/10, 0/0; 1 optional NIT) | `34556df`, `96b1bdd`, `2231a45` (docs `957789f`; handoff `be68749`) | Code review: 0 blockers / 0 should-fix after 1 review round (2 NITs: handoff commit list omitted `be68749`; 19 read queries share no snapshot so counts/timeline may briefly differ under concurrent writes — inherent to approved per-source design, observation only; reviewer independently re-ran `ProgressActivityRulesTests` 4 passed, 3 web test files/47 passed, `tsc --noEmit` exit 0). Gates: `dotnet test -v:q`: 1948 total, 1944 passed, 4 pre-existing skipped, 0 failed (19m31s, Test run summary: Passed!); `npm test`: 143 files, 1404 passed; `npx tsc --noEmit` exit 0; `npm run lint` pass; `npm run build` pass; `node --test scripts/replay-tombstones.test.mjs`: 31 passed. Targeted backend: `ProgressActivityRulesTests` 4 passed; `ProgressActivityTests` 8 passed; regression filter (`ProgressEndpointTests|ReviewQueueTests|InitialMigrationTests|AllDataDeletionTests|TestResetEndpointTests`) 67 passed. Targeted web: `activity.test.ts` 14 passed; `learning-activity.test.tsx` + `progress-page.test.tsx` 33 passed. Playwright: `npx playwright test e2e/progress-activity.spec.ts e2e/accessibility-responsive.spec.ts`: 6 passed (34.9s) against the local stack from `scripts/e2e-up.ps1` with `RateLimiting__Fallback__PermitLimit=100000` (pre-existing 600/min fallback limiter caveat; API stopped after the run). Schema stays 2.8; `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, `docs/AI_INTEGRATION.md`, `content/**` and `scripts/replay-tombstones.mjs` are unchanged; no migration, new persisted data/table, export/deletion/test-reset/replay change; no AI/prompt/consent/budget/ledger/audit/write/content/package change; no Dashboard card or nav destination change (12 app-shell items unchanged). REQUIRES-HUMAN: `src/InterviewCoach.Application/Progress/ProgressContracts.cs`, `ProgressActivityRules.cs`, `src/InterviewCoach.Infrastructure/Progress/ProgressActivityService.cs`, `src/InterviewCoach.Api/Endpoints/ProgressEndpoints.cs`, `src/InterviewCoach.Api/Program.cs`, `web/src/lib/progress/types.ts`, `web/src/lib/progress/activity.ts`, `web/src/components/progress/learning-activity.tsx`, `web/src/app/(app)/progress/page.tsx`, backend/web/e2e tests and docs (`API_SPEC`, `SECURITY_PRIVACY`, `DESIGN_SYSTEM`, `PRODUCT_SPEC`, `GLOSSARY`, `DECISION_LOG`, `ROADMAP`, this handoff) for read-only own-activity metadata exposure, date-sensitive Asia/Manila week boundaries, user isolation/no content logging and the new authenticated read-only contract. Risks/caveats: derived read-only; timeline is all-time latest 20 while counts are weekly pre-cap; `study_workspaces.updated_at`, study resources/records/references, learning-plan items, skill assessments, answer-coach evaluations, quiz checks and practice-drill answered/evaluated timestamps are excluded; ratings show one current stored timestamp per row (no rating history); stale catalog keys remain included with escaped stable links; quiz attempts without a resolvable lesson are skipped; the optional due-tomorrow nudge and Dashboard card are omitted; Playwright ran with `RateLimiting__Fallback__PermitLimit=100000` (pre-existing limiter caveat). |

| 10 | 2 | Grounded "Ask about this" explainer | Done | `docs/superpowers/specs/2026-12-22-grounded-explainer-design.md` (2 rounds, 9/10, 0/0) - `docs/superpowers/plans/2026-12-22-grounded-explainer.md` (2 rounds, 9/10, 0/0; 2 optional NITs) | `4212abf`, `c8a83a0`, `834af9e`, `9468d61`, `0c5416a`, `128ee1f` (docs `16628b0`, fixup `99827a4`; handoff `9cb7e1a` plus review-status follow-up) | Code review: 0 blockers / 0 should-fix after 2 review rounds (round 1: 1 docs should-fix — missing Interview prep bank `PRODUCT_SPEC` sentence and `Interview Prep Question` `GLOSSARY` mention — fixed in `99827a4`; round 2: clean. 2 NITs: optional simple fence-toggle code comments; handoff follow-up. Reviewer independently ran explainer rules/prompt/validation 61 passed, `ExplainerTests` 14 passed, 8 web files/125 passed, replay 31 passed, `tsc --noEmit` exit 0). Gates: `dotnet test -v:q`: 2023 total, 2019 passed, 4 pre-existing skipped, 0 failed (20m18s, Test run summary: Passed!); `npm test`: 147 files, 1460 passed; `npx tsc --noEmit` exit 0; `npm run lint` pass; `npm run build` pass; `node --test scripts/replay-tombstones.test.mjs`: 31 passed; `node web/scripts/validate-content.mjs`: 8 files, 522 items, 25 drills, 174 glossary entries, 0 errors/0 warnings. Targeted backend: `ExplainerRulesTests` 35 passed; `ExplainerPromptsTests\|ExplainerValidationTests` 26 passed; `ExplainerTests` 14 passed; `RequiredConfigTests` 13 passed; targeted consent filter (`ConsentTests\|BootstrapTests\|StudyTests\|ExplainerTests\|CsrfTests\|AnswerCoachTests`) 78 passed. Targeted web: explainer lib/component 3 files/46 passed; study-workspace/prep-bank-panel/grounded-explainer 3 files/73 passed; consent notice/privacy/onboarding/review/settings 6 files/43 passed. Playwright: `npx playwright test e2e/explainer.spec.ts e2e/onboarding-limited.spec.ts e2e/foundation-smoke.spec.ts`: 5 passed (23.8s) against local stack from `scripts/e2e-up.ps1` with `RateLimiting__Fallback__PermitLimit=100000` (pre-existing 600/min fallback limiter caveat; API stopped after run; live Gemini explanations and Study lesson/reference e2e need a real key/generated lesson and remain manual). Schema stays 2.8; no migration, table, persistence, export/deletion/test-reset/replay, content, package or Study/answer-coach/review prompt change; only the existing provider usage-ledger row is written (survives failures). REQUIRES-HUMAN: `src/InterviewCoach.Application/Explainer/ExplainerContracts.cs`, `ExplainerRules.cs`, `src/InterviewCoach.Infrastructure/Explainer/ExplainerPrompts.cs`, `ExplainerValidation.cs`, `ExplainerService.cs`, `Explainer.schema.json`, `src/InterviewCoach.Infrastructure/InterviewCoach.Infrastructure.csproj`, `src/InterviewCoach.Api/Endpoints/ExplainerEndpoints.cs`, `src/InterviewCoach.Api/Program.cs`, `src/InterviewCoach.Api/appsettings.json`, `deploy/cloudrun.env.json`, `web/src/lib/consent/notices.ts`, `web/src/app/privacy/page.tsx`, `web/src/components/onboarding/onboarding-flow.tsx`, `web/src/lib/explainer/*`, `web/src/components/explainer/*`, `web/src/components/study/study-workspace.tsx`, `web/src/components/drills/prep-bank-panel.tsx`, backend/web tests and docs (`API_SPEC`, `AI_INTEGRATION`, `SECURITY_PRIVACY`, `DESIGN_SYSTEM`, `PRODUCT_SPEC`, `GLOSSARY`, `DECISION_LOG`, `ROADMAP`, `docs/setup/foundation-setup.md`, this handoff); human review must confirm consent notice wording/version, prompt grounding/fencing/citation rules, model alias and caps, that no hidden plan/rubric/directive/draft/rating/other-user data enters prompts, that nothing is logged or persisted beyond the existing usage-ledger row, and accessible limited-mode UI. Risks: report-item explainer deferred; consent notice wording/version needs human review; live-key e2e caveat; per-content call cap is the existing authenticated fallback limiter (600/min default) plus monthly budget guard plus one in-flight UI request. |
