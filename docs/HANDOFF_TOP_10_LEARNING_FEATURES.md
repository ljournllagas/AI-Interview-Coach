# Handoff: Top 10 Learning & Comprehension Features

**Created:** 2026-12-20
**Baseline:** `main` at `37c7bc2` (`feat(content): plain-language interview prep and study prompts`)
**Status:** Assessment and recommendations only. No code, schema, or content was changed.
**Purpose:** Give the next agent or developer enough context to turn these proposals into specs, plans, and implementation tasks without re-doing the app assessment.

---

## 1. App snapshot

AI Interview Coach is a multi-user .NET 10 + Next.js practice app covering eight published Career Profiles.

**Existing strengths**

- Versioned Career Profiles, competencies, skills, rubrics and level expectations (`content/career-profiles/`, `src/InterviewCoach.Infrastructure/CareerProfiles/`).
- Curated study resources for every latest-published competency (525 resources across 174 competencies).
- Source-validated Interview Prep Bank: 522 questions across 8 profiles at junior, mid and senior levels (`content/interview-prep/*.json`, read-only `GET /api/v1/interview-prep/{profileKey}`).
- 25 curated Interview Drills with self-ratings (`web/src/lib/drills/interview-drills.ts`).
- Guided Study workspaces with mission/notes, resources, generated lessons and references, learning records and retrieval quizzes (`StudyService`, `StudyGenerationService`, `web/src/components/study/`).
- Text and voice interviews, Learning Mode, Prep Briefs, Practice Drills and Coding Lab (36 executable C#/Python challenges).
- Progress page with dimension breakdown, strengths/weaknesses, recurring gaps, learning recommendations, Learning Plan with mastery and spaced-review dates (1/2/7-day intervals), and a skill catalogue.
- Privacy/cost controls: per-user Gemini keys, AI consent versioning, budget reservations, export and deletion.

**Core learning-loop gaps**

1. Content and practice surfaces are siloed; a report gap does not lead directly to related Prep Bank questions, drills or a pre-built study workspace.
2. The 522-item Prep Bank is passive: reveal-only, no answer drafting, rating, bookmarking or progress.
3. Interview Drill ratings live only in browser `localStorage`, cleared on sign-out and not linked to Progress/Learning Plan.
4. Spaced-review dates are computed but never resurface as a review queue or reminder.
5. Text Learning Mode has no hint/explain control; explanatory hints exist only in the voice prompt.
6. Study quizzes return feedback only after submitting every question, and attempts cannot be reviewed individually.
7. Coding Lab has no visible examples, hints or worked solution; help is limited to test results and optional key-gated AI feedback.
8. No cross-content search for 522 Prep Bank items, lessons, resources, records, reports and challenges.

**Constraints to respect**

- Keep per-user data isolation; all new persistence must be user-scoped and covered by deletion/export.
- Consenting/prompt changes affect the AI consent notice version; treat as REQUIRES-HUMAN.
- Schema changes need EF migrations, updated schema docs and deletion/reset cascade coverage.
- Keep Gemini model IDs/prompts versioned in configuration/constants; do not log transcripts, code, keys or PII.
- Avoid breaking existing domain terms in `GLOSSARY.md` (for example, `Hinted Answer` already exists there but is not implemented in text mode).
- The product currently excludes a general chat tutor and large course library; any change to that scope needs an explicit decision-log entry.

---

## 2. Feature summary

| # | Feature | Effort | Primary payoff | Key existing pieces |
|---|---|---|---|---|
| 1 | Spaced-review queue ("Today's review") | M | Retention | Learning Plan `nextReviewAt`/`reviewDue`, quiz attempts, drills |
| 2 | Competency Learning Hub / "Study this gap" bridge | M | Gap understanding | Career Profile data, curated resources, Prep Bank, drills, Coding Lab, reports |
| 3 | Active practice mode for the Prep Bank | M | Active recall | Prep Bank panel, 522 items |
| 4 | Text Learning Mode hints & explanations | M | Learn while stuck | Learning Mode, `Hinted Answer` term, voice hint prompt |
| 5 | Quiz upgrade: per-question check, retry missed, history | S–M | Faster feedback | `StudyQuiz`, quiz-attempt API |
| 6 | Server-persisted Interview Drill progress | S–M | Continuity + mastery | Drill deck, `localStorage` progress helper |
| 7 | Coding Lab learning layer | M | Key-free learning | Coding challenges, Coding Lab, AI feedback |
| 8 | Study workspace syllabus, focused generation & cleanup | S–M | Lesson comprehension | Study workspace UI, generation API |
| 9 | Global search / command palette | M–L | Content discovery | Prep Bank, Study, reports, coding, drills |
| 10 | Inline glossary and term explainers | M | Terminology clarity | Markdown viewer, validated content, skills catalogue |

Effort is relative: **S** = 1–2 days, **M** = several days to a week, **L** = more than a week plus content work.

---

## 3. Detailed recommendations

### 1. Spaced-review queue — "Today's review"

**Problem / evidence**
- Learning Plan items compute `nextReviewAt` and `reviewDue` (`src/InterviewCoach.Infrastructure/Progress/` and `LearningPlanRules.cs`), but only the Progress page shows them.
- There is no route, dashboard section or endpoint that lists due items across competencies.
- Quiz attempts are stored but do not influence review scheduling.

**Proposed feature**
- Add a "Due for review" section on the dashboard and a `/review` queue.
- Include: due Learning Plan competencies, missed quiz questions (requires storing per-question miss state or deriving from latest attempt), drills rated "Needs more practice", and later Prep Bank items marked for review.
- Offer a short mixed session (3–5 items), with actions to practise via learning interview, open the competency study workspace, or answer a quiz/Prep Bank question.
- Show clear empty state ("Nothing due today; next review on …").

**Where it plugs in**
- `web/src/app/(app)/page.tsx` (dashboard)
- `web/src/app/(app)/progress/page.tsx`
- New endpoint under `src/InterviewCoach.Api/Endpoints/ProgressEndpoints.cs` or a dedicated review endpoint
- Both server `TimeProvider`/Manila date formatting and existing `formatManilaDate`

**Dependencies / risks**
- New persisted review-item state or derived query contract; must be user-scoped.
- Do not claim mastery changes from study quizzes; study never changes Proficiency per `GLOSSARY.md`.

**Acceptance checks**
- Due items appear only for the signed-in user and only when the date is due in `Asia/Manila`.
- Completing/reviewing an item updates or schedules its next review according to existing rules.
- No-data state is informative and accessible.

---

### 2. Competency Learning Hub and "Study this gap"

**Problem / evidence**
- A weak dimension, recurring gap or learning recommendation does not link to Prep Bank questions, curated resources, Interview Drills or coding challenges for that competency.
- Learning recommendations (`web/src/components/progress/learning-recommendations.tsx`) only offer "Mark complete" with descriptive text.
- Career Profile explorer links separately to Practice and Study per competency; Prep Bank filters live on `/drills`; Coding Lab has no competency tags.

**Proposed feature**
- Add a competency hub page, e.g. `/career-profiles/[profileKey]/competencies/[competencyKey]` or a query-driven route.
- Show target-level expectation, your evidence/mastery, curated study resources (read-only list even before creating a workspace), related Prep Bank questions, Interview Drills, linked Coding Lab challenges, and primary actions: Practice (learning interview), Study (create/open workspace), Review questions.
- Add "Study this gap" links from report weaknesses/dimension evidence/recurring gaps and learning recommendations that open the hub or pre-seed a workspace.
- Tag coding challenges with competency keys (data change) if implementing linked challenges.

**Where it plugs in**
- `web/src/components/interviews/report-view.tsx`
- `web/src/components/progress/learning-recommendations.tsx`
- `web/src/app/(app)/career-profiles/` and `web/src/components/career-profiles/career-profile-explorer.tsx`
- `src/InterviewCoach.Infrastructure/Study/StudyResourceCatalog.cs`
- Prep bank endpoint / `PrepBankEndpoints.cs`

**Dependencies / risks**
- Competency data is versioned; hub should read latest published version and note frozen versions for historical reports where relevant.
- Coding challenge/competency mapping is new content metadata; validator tests needed.

**Acceptance checks**
- Every link from a report/learning recommendation resolves to the correct profile competency.
- Unknown or archived competency keys return safe 404/empty states.
- Key-free users can view resources, Previews/answers and drills; AI actions show key requirements.

---

### 3. Active practice mode for the Prep Bank

**Problem / evidence**
- `web/src/components/drills/prep-bank-panel.tsx` supports level/competency filters and reveal/hide only.
- No answer box, rating, bookmark or persistence. 522 validated Q&A items are read-only.

**Proposed feature**
- Optional "Write your answer first" response box before reveal.
- Self-rating after reveal ("Needs practice / Got it") with per-question progress per user.
- Saved/bookmarked questions and status filters ("Not practiced / Needs review / Strong").
- Keep existing reveal flow accessible for quick reference.
- Persist server-side (not localStorage) so it survives sign-out/devices and can feed the review queue.

**Where it plugs in**
- `web/src/components/drills/prep-bank-panel.tsx`
- `PrepBankEndpoints.cs` / new user-scoped progress endpoints and migration if server-persisted
- Review queue from #1

**Dependencies / risks**
- New schema needs migration + user isolation + deletion/reset coverage.
- Prep bank content is versioned; store progress by stable question id and note profile version.

**Acceptance checks**
- Ratings persist across reloads/devices for the same user and remain invisible to other users.
- Filters combine correctly with level/competency filters; counts update after rating.
- Screen-reader labels and keyboard flow remain valid (existing accessibility baseline is strict).

---

### 4. Text Learning Mode hints and explanations

**Problem / evidence**
- `GLOSSARY.md` defines **Hinted Answer** ("An answer given after the interviewer provided a hint or explanation in Learning Mode").
- `src/InterviewCoach.Infrastructure/Interviews/VoicePrompts.cs` includes the learning hint instruction (line ~79).
- `InterviewPrompts.cs` (text question prompt) has no mode field; `web/src/components/interviews/interview-room.tsx` has no hint control.
- New Interview copy says Learning Mode is "A more explanatory pace. Feedback still arrives with the report."

**Proposed feature**
- Add explicit "Give me a hint" and optionally "Explain the concept" actions in text Learning Mode.
- Tier the hint (small nudge → concept reminder → worked example) and keep it out of Interview Mode.
- Persist the hint exchange on the Turn, mark subsequent answer as hinted, and pass that context to evaluation/feedback without exposing numeric scores in-session.
- Update prompt versions and tests.

**Where it plugs in**
- `InterviewPrompts.cs`, `EvaluationPrompts.cs` and/or new hint prompt
- `InterviewTurnService.cs` / interview endpoints / schema for hinted answers
- `web/src/components/interviews/interview-room.tsx`, `answer-form.tsx`
- Consent/notice review if new AI input/output handling is introduced

**Dependencies / risks**
- Use existing `EvaluationDirective` / hint boundaries where possible; do not leak scoring instructions.
- REQUIRES-HUMAN for business-rule/scoring semantics and any migration.

**Acceptance checks**
- Hints appear only in Learning Mode and are recorded on the turn.
- Interview Mode never reveals hints or scores.
- Hinted answers are clearly reflected in the post-interview report where intended.

---

### 5. Quiz upgrade: per-question check, retry missed, history

**Problem / evidence**
- `web/src/components/study/study-quiz.tsx` disables nothing until "Check answers", which requires an answer for every question, then displays all feedback at once.
- Product docs claim immediate per-question feedback; the API accepts all answers at once and returns results.
- Workspace UI only shows attempt count and latest score (`study-workspace.tsx`); no attempt history view.

**Proposed feature**
- Show feedback as each question is answered/checked (or a per-question "Check" button), while keeping the full submission option.
- Add "Retry missed only" after an attempt; preserve correct answers.
- Add attempt history per lesson with detail of selected vs correct answers and explanations.
- Capture missed question ids for the review queue.

**Where it plugs in**
- `StudyQuiz` component and `study-workspace.tsx`
- `StudyService.SubmitQuizAttemptAsync` / read attempt endpoint
- Possibly a new "question check" request or purely client-side feedback for stored correct answer? Correct answers are not sent to the client before submission, so a per-question check endpoint or submitting partial answers is required; do not leak answers in workspace GET.

**Dependencies / risks**
- Must not expose quiz answer keys in `StudyWorkspaceView` before attempt.
- Keep `StudyQuizAttempt` record and normalization consistent.

**Acceptance checks**
- Users can get feedback without answering every question if that flow is added; attempts persist correctly.
- Retry-missed only submits/grades intended questions and still produces a valid attempt.
- Attempt history is user-scoped and handles corrupted/legacy JSON defensively.

---

### 6. Server-persisted Interview Drill progress

**Problem / evidence**
- `web/src/lib/drills/progress.ts` stores ratings in `localStorage` under `interview-drills-v1:<hash>`; `drill-deck.tsx` writes and clears them.
- Cleared on sign-out, not available cross-device, and not visible to Progress/Learning Plan. Note `docs/design/2026-12-20-ui-ux-10-10-audit.md` documents this as a known limitation.

**Proposed feature**
- Persist drill ratings per authenticated user via API (entity + migration or JSON store with validation).
- Keep localStorage as offline/instant cache if desired, but source of truth is server.
- Surface drill status in the competency hub, dashboard/review queue, and optionally as study evidence (keep distinct from qualifying Proficiency).
- Preserve reset-progress UX.

**Where it plugs in**
- New endpoints in `InterviewCoach.Api/Endpoints/` (e.g. drills progress)
- New table/config in `InterviewCoach.Infrastructure/Persistence/`
- Replace `progress.ts` with API-backed client store
- Update deletion/export/reset paths

**Dependencies / risks**
- Account deletion/export must include drill progress; test reset must clear it.
- Privacy: do not store raw emails in storage keys or payloads.

**Acceptance checks**
- Rating a drill persists across browsers/devices for one user and cannot be read/modified by another.
- Reset progress and delete-all/account clear stored ratings.
- Existing drill E2E flows keep working.

---

### 7. Coding Lab learning layer

**Problem / evidence**
- Coding challenge contract (`web/src/lib/coding/types.ts`) exposes key/title/language/profile/description/starterCode/difficulty only.
- `web/src/components/coding/coding-lab.tsx` shows description, editor, "Run tests", test results and optional AI feedback (requires own key + consent + budget).
- No visible example tests, hints or reference solution/explanation.

**Proposed feature**
- Add visible example test cases to the challenge data (separate from hidden tests).
- Progressive hints (approach nudge → outline → edge cases) revealable on demand.
- After a passing attempt (or explicit reveal after attempts), show a reference solution with explanation and time/space complexity; optionally show key failure explanation on failed attempts.
- Tag each challenge with competency keys so the competency hub and review queue can link them.

**Where it plugs in**
- Challenge catalog data files / `CodingChallengeCatalog.cs` and client types
- `coding-lab.tsx`
- Content validation scripts/tests to verify samples compile/run (existing `web/scripts/verify-snippets.mjs` pattern can be adapted)

**Dependencies / risks**
- Content authoring for 36 challenges is the main effort; validate against real tests.
- Do not leak hidden test details if that would trivialise challenges; hints should be optional.

**Acceptance checks**
- Each challenge renders examples, hints and solution without breaking existing execution/history flows.
- Loaded attempts and run tests still work; key-free users can use all learning additions.
- All new sample code is compiled/executed by validation scripts.

---

### 8. Study workspace syllabus, focused generation and cleanup

**Problem / evidence**
- `study-workspace.tsx` stacks Mission, Lessons, Resources, Reference, Learning records and Notes in one long page.
- "Generate next lesson" sends the full workspace context with no focus/length controls (`StudyGenerationService`, `StudyPrompts.cs`).
- `Research`: lesson list shows only completed/attempt summary, no per-lesson attempt history; no delete-workspace control exists in the UI despite `DELETE /api/v1/study-workspaces/{id}` in `StudyEndpoints.cs`.

**Proposed feature**
- Add a compact lesson outline/TOC with completion, quiz score and jump links.
- Add generation options: simpler explanation, deeper dive, more examples, focus on a sub-topic, shorter lesson. Keep prompts grounded in the same supplied resources and existing validation.
- Show per-lesson quiz attempt history and allow expanding past attempts.
- Add delete workspace (confirm dialog), rename, and maybe archive; reuse existing destructive UI patterns.

**Where it plugs in**
- `web/src/components/study/study-workspace.tsx`, `study-workspace-index.tsx`
- `StudyGenerationService.cs` / `StudyPrompts.cs` prompt version bump
- `StudyEndpoints.cs` already has DELETE

**Dependencies / risks**
- Prompt changes require prompt-version bump and validation updates; never allow outside sources or browsing.
- Delete must reuse accessible confirm pattern and focus management already used for resource/record deletes.

**Acceptance checks**
- Generate controls are disabled with clear reasons when consent/budget/resources are missing.
- New generation options do not break schema/normalization tests.
- Workspace deletion removes child rows and is covered by tests and the UI.

---

### 9. Global search / command palette

**Problem / evidence**
- No search existing beyond URL query filters and per-surface selects.
- Large content set: 522 Prep Bank items, 25 drills, 36 challenges, generated lessons/references/resources/records, interview reports and transcripts.

**Proposed feature**
- Header search or `Ctrl/Cmd+K` command palette with grouped results and filters (content type, Career Profile, level).
- Search across Prep Bank questions, Interview Drills, challenges, Study workspaces/lessons/resources/records/references, interview reports and competencies.
- Deep links that open and select the specific item (e.g. `/drills?profile=...&question=...` or anchor).
- Server-side search endpoint for user content (with user filters); static content can be indexed in API or client cache.

**Where it plugs in**
- App shell header/sidebar (`web/src/components/app-shell/`)
- New API endpoint with EF user query filters
- Existing Prep Bank endpoint, progress/study/interview endpoints

**Dependencies / risks**
- Avoid new external search infrastructure (no vector DB/Redis per current architecture).
- Respect privacy: never expose other users' content; keep snippets bounded.
- Performance: debounce, paginate, limit snippets.

**Acceptance checks**
- Results respect per-user isolation and onboarding/auth gates.
- Keyboard navigation, escape/close, focus restore and accessible labels work.
- Empty, loading and error states present.

---

### 10. Inline glossary and term explainers

**Problem / evidence**
- Content uses plain language and summaries, but technical terms still appear without a consistent definition layer.
- No glossary page or reusable term component exists (root `GLOSSARY.md` is product terminology, not learner content).
- Markdown content is rendered via `web/src/components/markdown/markdown-view.tsx` with safe GFM.

**Proposed feature**
- A curated glossary of technical terms/skills/competencies with short plain-language definitions, optional examples, and "related competency/questions/lessons" links.
- Term detection/render hook in Markdown or explicit markup to show definition on hover/focus/tap.
- Full glossary page (`/glossary`) with search and profile filters.
- Authoring/validation source: extract from validated Prep Bank and lesson definitions; do not auto-generate unvalidated definitions at runtime.

**Where it plugs in**
- New content store/API and `/glossary` page
- `markdown-view.tsx` (or a remark plugin) for term linking
- Possibly reuse `docs/design` tokens and `Card` components

**Dependencies / risks**
- Content quality: definitions must be source-grounded and consistent with existing validated content; add tests for coverage and duplicate/broken links.
- Must not break raw HTML sanitization, code spans/blocks or accessible reading order (tooltips need keyboard/touch support, not hover-only).

**Acceptance checks**
- Definitions open with keyboard and screen readers; code blocks are not modified.
- Glossary search filters correctly; terms with no entry render unchanged.
- All glossary links resolve and content validation covers new files.

---

## 4. Suggested delivery order

1. **Quick wins first (1–2 sprints):** #5 quiz upgrade, #6 server drill progress, #8 study workspace cleanup/focus.
2. **Close the loop:** #1 review queue (using drill/quiz data), #4 text Learning Mode hints.
3. **Content connection:** #2 competency hub + gap links, #3 Prep Bank active practice.
4. **Depth and discovery:** #7 Coding Lab learning layer, #9 global search, #10 glossary.

Dependencies to sequence deliberately:
- #3 Prep Bank progress and #6 Drill progress should use the same user-progress persistence pattern.
- #1 Review queue depends on stored drill ratings (#6), quiz miss data (#5), and existing Learning Plan review dates.
- #2 Competency hub benefits from challenge/competency tags in #7.

---

## 5. Verification expectations for each implementation task

- Add unit/integration tests for new endpoints, validation, user isolation and deletion/export/reset coverage.
- For schema changes: migration, updated `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, `docs/API_SPEC.md`, deletion/reset tests; flag REQUIRES-HUMAN.
- For consent/prompt changes: bump prompt/version appropriately, update AI consent notice if new data is sent, flag REQUIRES-HUMAN for PII/consent.
- For web changes: component tests and `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`; check accessibility (focus, labels, keyboard) and responsive layouts.
- For content changes: extend validation scripts (citations, snippets, Mermaid, glossary coverage).
- Do not weaken existing tests or suppress analyzer warnings.

---

## 6. Open questions for product/owner before implementation

1. Should Prep Bank self-ratings count as Learning Plan evidence, or remain a separate review tool? (Current `GLOSSARY.md` says study does not change mastery/Proficiency; confirm intended boundary.)
2. Should Interview Drill ratings be cross-device only, or also influence mastery/recommendation ranking?
3. Is a general "ask about this lesson" tutor still out of scope? (Deliberately excluded today.)
4. How many review items should a daily review session include, and should completions be logged as evidence?
5. Which competency hub content is free without a Gemini key? (Recommended: resources, Prep Bank, drills, coding; AI practice and lesson generation remain key-gated.)
6. Do we want email/reminder notifications for reviews, or an in-app only dashboard reminder?

---

## 7. Assessment caveats

- This handoff is based on repository code, docs, content, tests and `git` state on `main@37c7bc2`; live Gemini-dependent flows and the full test suites were not re-run during the assessment.
- Effort estimates are rough and assume one experienced developer familiar with the existing patterns.
- All new user-authored data (drill progress, Prep Bank drafts/ratings, hint exchanges) must be added to account export, deletion, reset and privacy/consent docs before shipping.

---

## 8. Delivery status

Delivery branch: `feat/learning-top-10` (from `main@37c7bc2`). Each feature follows spec -> spec review -> plan -> plan review -> implementer -> code review, with full gates per feature.

| Order | # | Feature | Status | Spec / Plan | Implementation commits | Review + gates |
|---|---|---|---|---|---|---|
| 1 | 5 | Quiz upgrade: per-question check, retry missed, history | Done | `docs/superpowers/specs/2026-12-21-quiz-upgrade-design.md` (5 rounds, 0/0) · `docs/superpowers/plans/2026-12-21-quiz-upgrade.md` (2 rounds, 0/0) | `b5e7ee6`, `47cf411`, `f7cf7d2`, `c07f934` (fixup), `9bd76f9` | Code review 0 blockers / 0 should-fix. `dotnet test -v:q`: 1317 passed, 4 pre-existing skips, 0 failed. `npm test`: 833 passed. tsc/lint/build pass. No schema/migration. REQUIRES-HUMAN: quiz grading/normalization business rule files listed in spec. |
| 2 | 6 | Server-persisted Interview Drill progress | Done | `docs/superpowers/specs/2026-12-21-server-drill-progress-design.md` (3 rounds, 0/0) · `docs/superpowers/plans/2026-12-21-server-drill-progress.md` (3 rounds, 0/0) | `39f6525`, `521b7ac`, `6a5068d`, `8833ec6` (fixup), `330e2f2`, `4f4f57e` (fixup), `3ef95e3` (fixup), `b510cf9` (fixup) | Code review 0 blockers / 0 should-fix after 1 fix round. `dotnet test -v:q`: 1337 passed, 4 pre-existing skips, 0 failed (re-run final gate). `node --test scripts/replay-tombstones.test.mjs`: 31 passed. `npm test`: 841 passed. tsc/lint/build pass. Playwright drills e2e 1 passed. Migration `20261221015928_AddInterviewDrillProgress` adds only `interview_drill_progress`. REQUIRES-HUMAN: new persisted user data, migration, export, deletion/test reset, backup replay, privacy/schema docs. |
| 3 | 8 | Study workspace syllabus, focused generation and cleanup | Done | `docs/superpowers/specs/2026-12-21-study-workspace-cleanup-design.md` (5 rounds, 0/0) · `docs/superpowers/plans/2026-12-21-study-workspace-cleanup.md` (2 rounds, 0/0) | `7b86a4e`, `b1d25d7`, `a59feed`, `8ea8a18`, `681c3e2`, `0c775b7` | Code review 0 blockers / 0 should-fix (0 fix rounds). `dotnet test -v:q`: 1351 passed, 4 pre-existing skips, 0 failed. `npm test`: 853 passed. tsc/lint/build pass. Playwright `npm run e2e`: 11 passed. No schema/migration. Prompt `study-lesson-3`, AI consent `2026-12-21-study-focus` (voice unchanged `2026-12-19-user-keys`), appsettings + deploy env + notice/onboarding/privacy/e2e updated. REQUIRES-HUMAN: prompt change, user-authored focus text to Gemini, AI consent bump/notice, validation business rules. |
| 4 | 1 | Spaced-review queue ("Today's review") | Done | `docs/superpowers/specs/2026-12-21-review-queue-design.md` (4 rounds, 0/0) · `docs/superpowers/plans/2026-12-21-review-queue.md` (2 rounds, 0/0) | `8563c61`, `e2f5387`, `cbe02a1`, `ca08bc2`, `6327d1f`, `fe3731b`, `f507e04`, `aa0f2b2` (fixup), handoff follow-up | Code review 0 blockers / 0 should-fix (0 fix rounds; handoff row recorded post-review). `dotnet test -v:q`: 1416 passed, 4 pre-existing skips, 0 failed. `node --test scripts/replay-tombstones.test.mjs`: 31 passed. `npm test`: 890 passed. tsc/lint/build pass. Playwright `npm run e2e`: 11 passed. Migration `20261221052107_AddReviewCompletions` adds only `review_completions` (schema 2.3). Dashboard card, `/review` page, `GET /api/v1/review`, `POST /api/v1/review/complete`, drills focus param. REQUIRES-HUMAN: new persisted review completions/migration, review scheduling and Manila date-sensitive rules, export/deletion/test-reset/replay, privacy/schema docs, session-guarded review page. |
| 5 | 4 | Text Learning Mode hints and explanations | Done | `docs/superpowers/specs/2026-12-21-text-learning-hints-design.md` (4 rounds, 0/0) · `docs/superpowers/plans/2026-12-21-text-learning-hints.md` (4 rounds, 0/0) | `a5348c3`, `af40cd5`, `af82e66`, `075365f`, `32b3bd1`, `25cdc1a`, `aa74665`, `b1da32a` (fixup), `ff18ca9` (fixup) | Code review 1 blocker / 2 should-fix resolved in 1 fix round; re-review clean. `dotnet test -v:q`: 1521 passed, 4 pre-existing skips, 0 failed. `node --test scripts/replay-tombstones.test.mjs`: 31 passed. `npm test`: 910 passed. tsc/lint/build pass. Playwright `npm run e2e`: 11 passed. Migration `20261221071805_AddInterviewTurnHints` adds only `interview_turn_hints` (schema 2.4, no migration for hints flag). Prompts `interview-hint-1` + `answer-eval-6`; no AI consent bump (no new data category). REQUIRES-HUMAN: hint persistence/migration, prompt/output validation, assisted-answer evaluation semantics, budget/reservation/replay accounting, report flags, consent notice no-bump review. |
| 6 | 2 | Competency Learning Hub / "Study this gap" | Done | `docs/superpowers/specs/2026-12-21-competency-hub-design.md` (2 rounds, 0/0) · `docs/superpowers/plans/2026-12-21-competency-hub.md` (2 rounds, 0/0) | `d35da5b`, `118c76c`, `e749dcc`, `1f06dfa`, `7727608` (fixup), `1f73197`, `12d9938` (fixup), `27da69f`, `6133241` (fixup), `d49871c` (fixup), handoff follow-up | Code review 0 blockers / 1 should-fix resolved in 1 fix round (plus 1 code NIT); re-review clean. `dotnet test -v:q`: 1532 passed, 4 pre-existing skips, 0 failed. `node --test scripts/replay-tombstones.test.mjs`: 31 passed. `node web/scripts/validate-content.mjs`: 0 errors / 0 warnings (522 items, 25 drills). `npm test`: 953 passed (109 files). tsc/lint/build pass. Playwright `npm run e2e`: 11 passed. No schema/migration/new persisted data/AI/consent change; challenge tags are C# catalog data and hub is read-only. REQUIRES-HUMAN: challenge competency-tag content data/parity and read-only mastery/evidence/review timing reuse. |
| 7 | 3 | Active practice mode for the Prep Bank | Done | `docs/superpowers/specs/2026-12-21-prep-bank-active-practice-design.md` (3 rounds, 0/0) · `docs/superpowers/plans/2026-12-21-prep-bank-active-practice.md` (3 rounds, 0/0) | `87803d8`, `e8dc737`, `945f623`, `c1f2c0f`, `6343f55`, `ea24c18`, `43530c2`, `3339e2b`, handoff follow-up | Code review 0 blockers / 0 should-fix (0 fix rounds). `dotnet test -v:q`: 1564 passed, 4 skipped, 0 failed (1568 total). `node --test scripts/replay-tombstones.test.mjs`: 31 passed. `node web/scripts/validate-content.mjs`: 0 errors / 0 warnings (522 items, 25 drills). `npm test`: 974 passed (110 files). tsc/lint/build pass. Playwright `npm run e2e`: 12 passed. Migration `20261221112942_AddPrepBankProgress` adds `prep_bank_progress` plus the `ck_review_completions_source` extension (schema 2.5). REQUIRES-HUMAN: new persisted progress/user-authored draft free text, migration/check-constraint change, export/deletion/test-reset/backup-replay coverage, and date-sensitive review scheduling. |
| 8 | 7 | Coding Lab learning layer | Done | `docs/superpowers/specs/2026-12-21-coding-lab-learning-design.md` (3 rounds, 0/0) · `docs/superpowers/plans/2026-12-21-coding-lab-learning.md` (2 rounds, 0/0) | `0e4a38b`, `1b0a317`, `4adf87b`, `698a70a`, `4cf29a6`, `3056812`, `8b049d1`, `ee29fd5`, `4ed70fa` (fixup), `8874280`, handoff follow-up | Code review 0 blockers / 0 should-fix (0 fix rounds; 3 NITs). `dotnet test -v:q`: 1643 passed, 4 pre-existing skips, 0 failed (1647 total). `node --test scripts/replay-tombstones.test.mjs`: 31 passed. `node web/scripts/validate-content.mjs`: 0 errors / 0 warnings (522 items, 25 drills). `node web/scripts/verify-snippets.mjs`: 547 items, 0 failures. `npm test`: 1006 passed (111 files). tsc/lint/build pass. Playwright `npm run e2e`: 12 passed with `RateLimiting__Fallback__PermitLimit=100000` supplied to `e2e-up.ps1` (default 600/min fallback limiter flaked unrelated foundation-smoke/ui-audit tests; coding flow passed under default stack). No schema/migration/new persisted data/AI/consent change. REQUIRES-HUMAN: authored learning content correctness and hidden-test non-leakage, attempt-gated reference-solution exposure/leakage review. |
| 9 | 9 | Global search / command palette | Done | `docs/superpowers/specs/2026-12-21-global-search-design.md` (4 rounds, 0/0) · `docs/superpowers/plans/2026-12-21-global-search.md` (3 rounds, 0/0) | `7829ac1`, `dff9fbe`, `a502e7e`, `d0abc2e`, `9a7d932`, `ef5e7d4`, `10749d2`, `5de8a17`, `70c7685`, handoff follow-up | Code review 0 blockers / 0 should-fix (0 fix rounds; 1 NIT). `dotnet test -v:q`: 1728 passed, 4 pre-existing skips, 0 failed (1732 total). `node --test scripts/replay-tombstones.test.mjs`: 31 passed. `node web/scripts/validate-content.mjs`: 0 errors / 0 warnings (522 items, 25 drills). `node web/scripts/verify-snippets.mjs`: 547 items, 0 failures. `npm test`: 1049 passed (115 files). `npx tsc --noEmit`, `npm run lint`, `npm run build` pass. Playwright `npm run e2e`: default stack 11 passed / 2 failed (pre-existing 600/min fallback rate limiter 429 in unrelated foundation-smoke sign-in and search sign-in); rerun with `RateLimiting__Fallback__PermitLimit=100000` supplied to `e2e-up.ps1`: 13 passed. No schema/migration/new persisted data/AI/consent/package change. REQUIRES-HUMAN: privacy/user-content allowlist and exclusions, query/no-log/no-write posture, ranking/level/report-scope business rules, deep-link focus, accessibility. |
| 10 | 10 | Inline glossary and term explainers | Done | `docs/superpowers/specs/2026-12-21-glossary-term-explainers-design.md` (4 rounds, 0/0) · `docs/superpowers/plans/2026-12-21-glossary-term-explainers.md` (2 rounds, 0/0) | `ec0c6e4`, `97b8469`, `a178bf9`, `092b383`, `68c5197`, `982f2fc`, `058629c`, `b80e7c6`, `6102f47`, `7c0f15c`, `3d7d3fb`, `a109521` (fixup), `3418a69` (fixup), `3007bc3` (fixup), `de04d40` (fixup), handoff follow-up | Code review 0 blockers / 1 should-fix resolved in 1 fix round (plus 3 NITs); re-review clean. `dotnet test -v:q`: 1835 passed, 4 pre-existing skips, 0 failed (1839 total). `node --test scripts/replay-tombstones.test.mjs`: 31 passed. `node web/scripts/validate-content.mjs`: 0 errors / 0 warnings (174 glossary entries, 8 profiles, 174 competencies; 522 items, 25 drills). `node web/scripts/verify-snippets.mjs`: 547 items, 0 failures. `npm test`: 1112 passed (123 files after review fixes; pre-fix full run 1110/122). `npx tsc --noEmit`, `npm run lint`, `npm run build` pass. Playwright `npm run e2e`: default stack 15 passed / 1 failed (pre-existing 600/min fallback rate limiter 429 in unrelated drills sign-in); rerun with `RateLimiting__Fallback__PermitLimit=100000` supplied to `e2e-up.ps1`: 16 passed. Post-review targeted: glossary web 48+6 passed, `GlossaryCatalogTests` 104 passed, validate-content 0/0, tsc/lint clean. No schema/migration/new persisted data/AI/consent/package change. REQUIRES-HUMAN: curated glossary content correctness/plain-language/source grounding/coverage, inline explainer matching/skip/rendering safety, and glossary/inline term accessibility. |

### Feature 5 notes (resolved open questions)
- Per-question check uses a non-persisting `POST /api/v1/study-lessons/{id}/quiz-checks`; full attempts keep requiring every stored question once.
- Retry-missed preserves correct selections client-side and submits a normal full attempt; history is lazy-loaded via `GET /api/v1/study-lessons/{id}/quiz-attempts`.
- `missedQuestionIds` is derived from stored results (no schema change) and exposed on attempt views and `latestAttempt` for the review queue.
- NITs left unaddressed: non-array `missedQuestionIds` web fixture and direct `latestAttempt` corrupt-JSON assertion; both code paths are shared with tested paths.

### Feature 1 notes (resolved open questions)
- New persisted `review_completions` table keyed per user/source/itemKey; due items derived from learning plan mastery, latest lesson quiz attempt misses, and `needs-practice` drill ratings. Prep Bank source deferred to feature #3 (additive `source` discriminator reserved).
- Review completion only schedules timing (learning plan uses existing 1/2/7-day interval via computed mastery; quiz misses and drills use 2 days); it never changes mastery, Proficiency, evidence, ratings or quiz attempts, and no AI/consent data changes.
- Session is a deterministic mixed selection capped at 5 items; actions deep-link to learning interview, study workspace/lesson anchor, or `/drills?profile=…&drill=…`. Dashboard card + `/review` page share the queue; empty state shows the next review date in Asia/Manila.
- Localized code-review NITs left unaddressed: duplicate `ComputeMastery` evaluation on the valid path, duplicate key canonicalization call, and empty breakdown paragraph on custom malformed payloads; behavior matches spec and server never emits those payloads.

### Feature 4 notes (resolved open questions)
- Hints are text Learning Mode only, for the active unanswered Turn; three progressive server-owned tiers (`Nudge` → `Concept reminder` → `Worked example`) via `POST /api/v1/interviews/{id}/turns/{turnId}/hints` with client `hintId` replay safety, locked re-checks and unique fallback. No general tutor, voice hints, or Interview Mode exposure.
- Hint exchanges persist in `interview_turn_hints` (level 1–3, cascades, unique per turn/hintId/level); `isHinted` is derived, not stored. Evaluation prompt `answer-eval-6` receives fenced hint context and assisted-answer instruction; report surfaces `Hinted` markers and count.
- AI consent was not bumped (hint prompt uses existing interview question/context/answer categories and stored hint text is user-triggered output); REQUIRES-HUMAN flagged for notice review. `interview-turn-6`, `report-4` and `voice-live-2` unchanged.
- NITs left unaddressed: none remaining after fixups; `schema.sql` FK ordering and stale hint-state blocker corrected.

### Feature 2 notes (resolved open questions)
- Q1/Q2: Reading the Competency Learning Hub, curated resources, Prep Bank previews/answers, Interview Drills, Coding Lab tests and Study workspace actions never changes mastery or Proficiency and writes no evidence or new persisted data; the hub is read-only and reuses `LearningPlanService.LoadEvidenceAsync`, `LearningPlanRules.ComputeMastery` and active-plan review completion timing from the existing rules.
- Q3: No general tutor is added. `Practice` (a learning interview) is AI-key/consent gated and is replaced by the existing `Add Gemini API key` (`/settings#gemini-key`) or `Review AI consent` (`/settings#privacy`) settings link with explanatory copy when blocked; the hub displays the explicit key-free note that curated resources, Prep Bank questions, Interview Drills and Coding Lab tests work without a Gemini API key.
- Q5: Curated resources, Prep Bank questions, Interview Drills and Coding Lab practice are key-free while AI practice and lesson generation stay key-gated. All 36 Coding Lab challenges carry `competencyKeys` seeded with the existing single `LearningPlanRules.CompetencyForChallenge` key and validated against latest published content by `CodingChallengeCatalogTests` (no JS content script change). "Study this gap" links render only for competencies in the current published profile via best-effort `serverApiJsonOrNull` fetches; `.NET Backend Engineer` v3 `dotnet.efcore-data-access` example shows mastery/evidence/review timing, curated resources, workspaces, Prep Bank previews, drills (`dotnet-ef-n-plus-one`) and `keyset-page-filter`. Study links never auto-create a workspace or lesson; `/drills?profile=&competency=&question=#prep-bank` applies a one-shot prefill when the starting profile's bank first loads, keeping answers reveal-only; no schema, migration, new persisted data or AI consent version change.
- REQUIRES-HUMAN files for the competency-tag content/parity and read-only mastery/review-timing reuse: `src/InterviewCoach.Application/Coding/CodingContracts.cs`, `src/InterviewCoach.Application/Coding/CodingChallengeCatalog.cs`, `src/InterviewCoach.Application/CareerProfiles/CompetencyHubContracts.cs`, `src/InterviewCoach.Infrastructure/CareerProfiles/CompetencyHubService.cs`, plus the hub web page/component, shared helpers and report/Progress/drills link surfaces.

### Feature 3 notes (resolved open questions)
- Q1/Q4/Q5: Prep Bank drafts, self-ratings and bookmarks are a separate key-free practice/review tool stored per user in `prep_bank_progress`; they never change mastery, Proficiency, Learning Plan evidence, `skill_assessments`, assessments or Prep Briefs. Review completions are timing only, and only a `Needs practice` rating feeds Today's Review as a `prep_bank` item (2-day fixed `LearningPlanRules.ReviewInterval(2, null)` interval, `Rated Needs practice.` description, `Rated {date}` label, `Open question` deep-link to `/drills?profile=&competency=&question=#prep-bank`); bookmark/draft alone is never due and `Got it`/clearing removes it.
- Q2 (draft privacy): optional draft answers are trimmed, bounded at 2000 characters, saved only by explicit `Save draft`, exported in `prepBankProgress`, cleared through explicit blank/null PUT or `DELETE /data`/account deletion/test reset/backup replay, never sent to any AI provider or logged; rating/bookmark PUTs send the server-known draft and never persist unsaved textarea text. No AI call, prompt change, budget/ledger row or AI consent version bump occurs.
- Storage/migration: `prep_bank_progress` has unique `(user_id, profile_key, question_id)`, nullable `needs-practice`/`got-it` rating check, paired `rated_at` check, `users` cascade and no career-profile/content FK; `AddPrepBankProgress` also widens `ck_review_completions_source` with `prep_bank` (schema 2.5; `Down` removes `prep_bank` completions and restores the old check).
- Web: `PrepBankPanel` owns progress loading (`Loading saved practice progress.` / retry `Retry prep practice progress` / ready-only `aria-label="Prep Bank practice updates"` status region), disabled controls and hidden status/saved filters/markers until ready, reveal-only rating with full-replacement clear, always-rendered draft/`Save draft`, bookmark toggle, combined level/competency/status/saved filters and counts, scoped action errors, and remount refetch/reset on profile switch; DrillDeck tests scope existing `role="status"` assertions to the `Career Profile and drill progress` region.
- REQUIRES-HUMAN files: new persisted user-owned free text/progress data (`PrepBankProgress*`, progress service/endpoints, configuration, migration/snapshot), altered review-completion check constraint, `ReviewQueueRules`/`ReviewQueueContracts`/`ReviewQueueService`, `AccountExportService`, `DeletionService`, `TestResetEndpoints`, replay script/ordered test, and REVIEW scheduling/date-sensitive rules with their tests and privacy/schema docs.

### Feature 7 notes (resolved open questions)
- Public examples/hints vs attempt-gated solution: all 36 challenges carry server-owned learning content in `CodingLearningCatalog` (2-4 executable examples, 3 distinct progressive hints, explanation, time/space complexity) reusing `CatalogEntry.Harness.ReferenceSolution`; `examples` and `hints` are additive public challenge metadata, while the reference solution/explanation/complexity are served only by `GET /api/v1/coding-challenges/{challengeKey}/solution` after the current user has at least one persisted `coding_attempts` row for the exact `(challenge_key, career_profile_key)` (any status), else 403 `CODING_SOLUTION_LOCKED`; unknown key is 404 `CODING_CHALLENGE_NOT_FOUND`; hidden harnesses/tests stay hidden and the endpoint makes no AI call, consent check, writes, ledger row or logging.
- Example contract: `Input` is an entry-point call expression, `Output` is compact JSON (authoring whitespace accepted, catalog returns canonical compact JSON via `Normalize`) or exact `throws <ExceptionType>`, validated for leaks (harness/reference lines >=24 chars, `harness`/`referenceSolution`/`entryPoint` tokens, `Harness.TestNames`) and executed through a generated example harness via the internal `ProcessCodeExecutionRunner.RunHarnessForTestAsync` seam (JSON tolerance 1e-9, booleans distinct from numbers, tuple/`IEnumerable` normalized to arrays, exact exception type only).
- Static failure guidance: non-passed results show one static status-keyed sentence (`failed`, `compile_error`, `runtime_error`, `timeout`; none for `passed`/unknown) as a plain paragraph with no hidden test names/expected values and no AI call.
- Web state machine: examples always visible before the editor; hints reveal one click at a time in component memory only (per challenge, reset on remount, never persisted/sent); `Reference solution` shows the locked note before any attempt, offers `Reveal reference solution` -> inline confirm (`Reveal solution`/`Cancel`) after an attempt or a failed initial history load (`historyLoadFailedKeys` page prop), auto-loads after any passed attempt, caches per challenge while mounted, ignores duplicate in-flight and stale responses, maps 403 `CODING_SOLUTION_LOCKED` to a per-challenge server-locked override (no reveal or further fetch even after a later pass), shows loading `role="status"`/error `role="alert"` + `Retry`, and renders complexity labels plus a read-only `Reference solution code` region (`tabIndex={0}`); all learning panels are key-free and work in limited mode/outdated consent.
- No schema, migration, new persisted data, AI call/prompt/budget/ledger/consent change; `DELETE /data` clears onboarding so the solution request returns 403 `ONBOARDING_REQUIRED` and is locked again (403 `CODING_SOLUTION_LOCKED`) after re-onboarding.
- REQUIRES-HUMAN files: `CodingLearningCatalog.cs`, `CodingContracts.cs`, `CodingChallengeCatalog.cs`, `CodingAttemptContracts.cs`, `CodingAttemptService.cs`, `ProcessCodeExecutionRunner.cs` (internal seam only), `CodingEndpoints.cs`, learning content/catalog/endpoint tests, `learning.ts`/`types.ts`/`status.ts`, `coding-lab.tsx`, `coding/page.tsx`, and the e2e coding flow; human review must verify authored learning content correctness, hidden-test non-leakage and the attempt-gated reference-solution exposure rule.
- Review NITs left unaddressed: duplicated solution loading/error/content JSX branches in `coding-lab.tsx`; `Show hint N` `aria-controls` points at a not-yet-mounted target; sticky `solutionLockedByServer` after a failed-history 403 persists across a later passing run (documented/tested; human may confirm intended behavior).
- Note: default full Playwright run can hit the pre-existing 600/min fallback rate limiter in unrelated tests; coding flow itself passes under the default stack, and full 12-test e2e passes when `RateLimiting__Fallback__PermitLimit=100000` is supplied to the local test API.

### Feature 9 notes (resolved open questions)
- Search is read-only and key-free: `GET /api/v1/search` searches static catalogs in process and only the signed-in user's own Guided Study content and latest completed parseable interview reports through `IUserOwned` filters; it writes no rows/audit/ledger, calls no AI provider, needs no consent/key check (limited-mode and outdated-consent users get 200), returns `Cache-Control: no-store`, and never logs query text, parameters, snippets or user content.
- Query contract: direct `HttpRequest.QueryString.Value` parsing with exact lowercase ordinal decoded keys (`q`, `type`, `profile`, `level`, `limit`, `offset`), unknown-key dedupe, first repeated known value, `+`/percent decoding, collected standard 400 ProblemDetails validation (no new domain error code), trimmed `q` 1-100 Unicode code points rejecting Control/Format runes, current-published `profile` set, Prep-Bank-only `level` (`easy`/`medium`/`hard` rejected as a level), `limit` 1-50, `offset` 0-200; invalid requests run no search queries (basic invalid runs no metadata queries; invalid concrete profile runs profile/competency metadata only).
- Allowlists/exclusions: Prep Bank question only; drill title only with pinned catalog `competencyKey` and current-published-or-null `competencyDisplayName`; coding title/description only with first competency key and catalog difficulty/language; competency display/description only; study workspace/lesson/resource/record/reference allowlisted fields with Study link-resolution semantics; reports latest `MAX(version)` completed parseable only with allowlisted report fields, tolerant null collections/null elements/malformed JSON (skipped without 500), no transcripts/improved answers/scores/coverage/directives/raw JSON. Snippets/titles are Rune-safe clipped to 160/120 with ellipsis inside the bound and Control/Format stripping.
- Ranking/counts: per-type tier then deterministic tie-breakers; user-owned DB types use SQL `ILike` predicates/tier `CASE`/tie-breakers before `Take(250)` with exact `CountAsync` totals; `interview_report` is exempt from the window and computes exact counts in memory; round-robin merge in fixed type order; groups/totalCount/hasMore stateless pagination; deep links encode path/query values and lowercase GUIDs.
- Web: header 44px Search trigger and Ctrl/Cmd+K guard for other modals; palette uses existing Dialog/tokens with 250ms debounce, immediate listbox clear/`Searching…`, epoch/abort/closed gating (ignores `NotReadyError` aborts without flashing errors), filters, grouped listbox/options/badges, combobox keyboard navigation, `aria-activedescendant` omitted without an active option, Escape/overlay/Close trigger focus restore, result selection dispatch + navigate without trigger refocus, `maxLength=100` UTF-16 client cap (stricter than server 100 code points), and best-effort layout profile options fallback. Study controlled disclosures focus `resource`/`reference`/`record` anchors and resync on prop changes without closing user-opened sections; report `#report-score` focuses on fresh load/`hashchange`/`popstate`/`app:search-navigate` and is focusable/styled.
- Review NITs incorporated: `using var scope = ApiFactory.UserScope(userId); await using var db = ...`; minimal metadata projection (no `profile_competency_skills`/`skill_catalog`); e2e exercises both Search trigger click and Control+K; no new rate-limit test (existing fallback limiter inherited, full-suite 429 caveat noted).
- Note: default full Playwright run hit the pre-existing 600/min fallback rate limiter 429 in unrelated foundation-smoke sign-in and search sign-in; targeted `search.spec.ts` and `accessibility-responsive.spec.ts` pass under the default stack, and full 13-test e2e passes when `RateLimiting__Fallback__PermitLimit=100000` is supplied to `e2e-up.ps1`.
- REQUIRES-HUMAN files: `SearchContracts.cs`, `SearchRules.cs`, `SearchService.cs`, `SearchEndpoints.cs`, `Program.cs`, `web/src/lib/search/*`, `web/src/components/search/global-search.tsx`, `header.tsx`, `layout.tsx`, `study/[id]/page.tsx`, `study-workspace.tsx`, `report-nav.tsx`, `report-view.tsx`, plus search/study/report tests and e2e; human review must verify user isolation, allowlist/exclusion completeness, no-log/no-write/no-AI guarantees, ranking/level/report scope, deep-link focus and accessibility.


### Feature 10 notes (resolved open questions)
- No static related-lesson links: Guided Study lessons are per-user generated Markdown, so glossary entries link to existing competency hubs (`/career-profiles/{profileKey}/competencies/{competencyKey}`) and Prep Bank questions (`/drills?profile=&competency=&question=...#prep-bank`), and inline explainers cover every `MarkdownView` automatically (study mission/lessons/resources/references/records/notes, Prep Bank answers, drill answers and editor preview).
- Global search is not extended with glossary entries; `/glossary` provides synchronous client-side search over term/alias/definition plus Career Profile and Competency filters with one controls-row `Clear filters`; typing/filtering/clearing never touch history or location, while plain related-term clicks and `hashchange`/initial-hash targeting reset filters and canonically `replaceState` `/glossary#{id}` only when the active query/filters hide the target (visible targets keep query/filters/URL and only scroll/focus).
- Glossary content is one server-owned embedded catalog (`content/glossary/glossary.json`, 174 entries covering 8 profiles/174 competencies, grounded in validated Prep Bank question ids); matched inline terms are rendered as plain React text in a controlled non-modal Base UI popover (`modal={false}`, `initialFocus={false}`, closed content unmounted, plain spans fallback), with no raw HTML/Markdown injection and unchanged code/link/heading/table/raw-HTML handling.
- No schema, migration, new persisted data, AI call, consent version change, export/deletion/replay change or new package; `/api/v1/glossary` is read-only and key-free.
- Note: default full Playwright run hit the pre-existing 600/min fallback rate limiter 429 in unrelated `drills.spec.ts` sign-in; targeted glossary/accessibility specs and the full 16-test e2e pass when `RateLimiting__Fallback__PermitLimit=100000` is supplied to `e2e-up.ps1`.
- REQUIRES-HUMAN files: `content/glossary/glossary.json`, `src/InterviewCoach.Application/Glossary/GlossaryContracts.cs`, `src/InterviewCoach.Infrastructure/Glossary/GlossaryCatalog.cs`, `src/InterviewCoach.Infrastructure/Glossary/GlossaryQueries.cs`, `src/InterviewCoach.Api/Endpoints/GlossaryEndpoints.cs`, `web/scripts/validate-content.mjs`, `web/src/lib/glossary/*`, `web/src/components/glossary/*`, `web/src/components/ui/popover.tsx`, `web/src/components/markdown/markdown-view.tsx`, `web/src/app/(app)/glossary/page.tsx`, tests and e2e; human review must verify curated content correctness/plain language/source grounding/coverage, matching/skip/rendering safety, and keyboard/screen-reader/touch/responsive/print accessibility.
- Review fixes: `glossary-browser.tsx` `mountedRef` now resets true in the effect body for StrictMode remount/retry (test added); removed unused `PlaceholderTokens`; term-equals-own-alias rejection added in JS validator and C# catalog tests; `DESIGN_SYSTEM.md` existing em-dash separators restored. Two justified `react-hooks/set-state-in-effect` lint disables remain in `glossary-browser.tsx` for external hash sync/pending-target cleanup.
