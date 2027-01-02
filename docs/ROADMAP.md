# Implementation Roadmap

## Phase 0 — Technical spikes and project foundation

**Goal:** Prove the selected hosting and AI paths before building product features.

- Create GitHub repository and solution structure.
- Build minimal .NET 10 ASP.NET Core container and deploy it to Google Cloud Run behind the Cloudflare Worker.
- Verify `basic` instance memory, cold start, health checks, environment secrets, and routing through Worker.
- Build minimal Next.js App Router app and test chosen Cloudflare adapter; test SSR, cookies, route handling, and static assets.
- Connect .NET API to Neon Singapore using Npgsql pooled connection string.
- Upload/download a private test file to R2 with presigned URL.
- Test Gemini text call and structured output.
- Test Gemini Live ephemeral token issuance, browser WSS, input/output transcription, session resumption, context compression, and 120-minute soak test.
- Confirm paid API tier, current model IDs, project quotas, and pricing.
- Test Google OIDC public verified registration and legacy owner claim.

**Exit gate:** A browser can authenticate, call the .NET API, connect directly to Gemini Live with an ephemeral token, persist a transcript, and survive API instance restart/reconnect.

## Phase 1 — Core application and career-profile foundation

- App shell and approved design tokens.
- Google OIDC authentication (later expanded to public multi-user accounts in Phase 7).
- Profile/settings and consent notice.
- Data-driven career profile framework, versioned competencies, rubric definitions, and question blueprints.
- Seed and validate two selectable MVP profiles: .NET Backend Engineer and AI Engineer.
- Career-profile selection in interview setup and separate profile-scoped progress views.
- JD CRUD/versioning and resume upload/versioning.
- Local PDF/DOCX extraction and Gemini semantic analysis.
- Interview setup and hidden plan generation.
- Text interview flow.
- Transcript and answer persistence.
- Standardized evaluation and final report.
- Interview history and manual deletion.

## Phase 2 — Voice interviews and recovery (Done)

- [x] Gemini Live direct browser connection.
- [x] Ephemeral token issuance and locked session constraints.
- [x] Native input/output transcript handling.
- [x] Connection `goAway`, resumption, context compression, reconnect, and text fallback.
- [x] Periodic state checkpoints and 7-day application resume window.
- [x] 90-minute warning and 120-minute maximum.
- [x] Voice session consent disclosure about temporary provider-side state.
- [x] Real-microphone round trip and 120-minute soak with compression and resumption (manual gates in `docs/setup/voice-verification.md`).

## Phase 3 - Coding and progress (Done)

- [x] Monaco Editor integration.
- [x] C# and Python coding exercise templates and prompt types for text interviews (static review, no execution).
- [x] AI Engineer Python static-review code writing in Monaco via profile capability (D-085; no execution).
- [x] Gemini static code review (no execution).
- [x] Profile-scoped skill catalogue, proficiency history, evidence, and confidence.
- [x] Learning recommendations from recurring skill gaps.
- [x] Progress & Insights page with conservative trend comparisons.

## Phase 4 - Hardening and production readiness (Done)

- [x] AI usage ledger and monthly reservation/cap.
- [x] Weekly GitHub Actions `pg_dump` to R2 and 30-day lifecycle.
- [x] Deletion tombstone replay and restore runbook.
- [x] Six-month restore drill checklist.
- [x] OWASP-focused auth, origin-lock, upload, CSRF, and prompt-injection tests.
- [x] Playwright end-to-end coverage for critical flows.
- [x] Accessibility and responsive audit.
- [x] Deployment health checks and rollback procedure.

## Phase 5 - Expanded 2027+ career profiles (Done)

- [x] Publish complete 2027+ profiles using the existing framework: Cloud & Solutions Architect, Platform & Site Reliability Engineer, Security Engineer, Data Engineer, ML & AI Platform Engineer, and Engineering Manager.
- [x] Extend the shared skill catalog with researched, role-grounded skills and validate every profile through unit, publisher and API tests.
- [x] Document demand evidence, .NET-backend career adjacency and per-profile competency/skill coverage in `docs/CAREER_PROFILE_RESEARCH_2027.md`.

## Phase 6 - Guided Study (Done)

- [x] Reusable safe GFM Markdown viewer and raw Markdown editor with preview, save/cancel, busy/error and unsaved-change guard.
- [x] Guided Study persistence/migration, authenticated CRUD and quiz/attempt APIs with bounded validation, antiforgery and ProblemDetails.
- [x] Explicit source-grounded lesson/reference generation through the existing AI provider, budget/ledger and consent with citations restricted to workspace resources/app evidence.
- [x] Study navigation, `/study` list/create and `/study/[id]` workspace UI with Mission, Resources, Lessons, Reference, Learning records and Notes, plus Progress and Career Profile Explorer pre-linked entry points.
- [x] AI Consent `2026-12-19` notice update for Guided Study inputs; deletion/reset cleanup and migration/unit/integration/web tests.

## Phase 7 - Multi-user accounts and user-owned Gemini keys (Done)

- [x] Public verified Google registration with legacy owner claim and isolated per-user data (`user_id` schema/migration, EF filters/stamping, raw-SQL predicates, 404 cross-user ids).
- [x] Mandatory resumable onboarding gate (profile, Career Profiles with primary, Gemini key or limited mode, consent), `/onboarding` flow, layout gate, Settings editors.
- [x] Per-user Gemini keys verified and AES-256-GCM encrypted with rotation/lazy upgrade, masked metadata, replace/revoke, no-key UX and owner app-managed exception; all text/Live calls route per user.
- [x] Free/paid/unknown tier disclosure and actionable quota/rate/billing error mapping; consent/privacy notices bumped to `2026-12-19-user-keys`.
- [x] Rate limits, generic safe errors, account export JSON, account deletion, per-user delete-all and user-scoped multi-user tombstone replay (`all` + `account`).

## Phase 8 - Zero-input study workspaces and validated interview prep bank (Done)

- [x] Topic-optional Guided Study workspace creation defaulting to the selected competency display name, with curated per-competency resources seeded automatically on create; API, embedded catalog, web form and tests.
- [x] Source-validated Interview Prep Bank covering every latest published Career Profile competency at junior, mid and senior levels with question, model answer, rubric signal, level tag and live authoritative citation; coverage/quality unit tests and validation report.
- [x] Independent reviewer loop scoring the curated resources and prep bank against coverage, accuracy, source authority/citation validity, link liveness, level fit and duplicate/hallucination checks, with blocking issues fixed and resubmitted to 10/10.

## Phase 9 - Interview prep bank UI integration (Done)

- [x] Read-only authenticated `GET /api/v1/interview-prep/{profileKey}` serving embedded prep bank content with current published competency display names, `404 CAREER_PROFILE_NOT_FOUND` for unknown/unavailable profiles, onboarding gate, and Docker copy of `content/` for the embedded resource build.
- [x] `/drills` integration surfacing all 522 prep questions across all 8 Career Profiles: per-profile loading/cache/loading-error-retry, level filter counts, competency selector, question list, reveal/hide model answer, rubric signal and external source with reset on question/filter change, while existing drills and progress stay intact; unit/integration/e2e tests and docs updated.
- [x] Independent reviewer loop scored first pass 7/10 and, after all blocking issues and non-blocking notes were fixed and resubmitted, approved at 10/10 (all criteria PASS, no blocking issues).

## Phase 10 - Guided Study quiz upgrade (Done)

- [x] Non-persisting per-question `Check answer` endpoint and UI, full-attempt submission contract preserved with explicit duplicate/extra/incomplete validation tests, `Retry missed only` preserving correct answers in a new full attempt, per-lesson attempt history endpoint and lazy expandable UI with selected vs correct answers and explanations, derived `missedQuestionIds` on attempt views and `latestAttempt`, defensive normalization of legacy/corrupt attempt JSON, and integration/web tests plus docs updated.

## Phase 11 - Server-persisted Interview Drill progress (Done)

- [x] User-owned `interview_drill_progress` entity/configuration and `AddInterviewDrillProgress` migration (schema version 2.2) with unique `(user_id, profile_key, drill_id)`, rating check constraint and `users` cascade.
- [x] Server-owned Interview Drill catalog matching the 25 web drills with an anchored-parser unit parity test and server-derived `competencyKey`.
- [x] Authenticated `/api/v1/interview-drill-progress` list, upsert and per-profile reset routes with validation, ordinal ordering, concurrent duplicate-insert recovery, antiforgery and onboarding gate.
- [x] Account export, delete-all, account cascade, test reset and ordered backup replay coverage for drill progress rows.
- [x] Web server-backed progress client and `/drills` deck loading/error/retry, optimistic save rollback, reset confirmation waiting on the server, legacy localStorage cleanup, unit tests and Playwright coverage.
- [x] Docs updated (`API_SPEC`, `SECURITY_PRIVACY`, `PRODUCT_SPEC`, `DESIGN_SYSTEM`, `CONTENT_VALIDATION`, `GLOSSARY`, `DECISION_LOG` D-099, `DATABASE_SCHEMA`, schema.sql) with full gates.

## Phase 12 - Study workspace syllabus, focused generation and cleanup (Done)

- [x] Lesson outline inside the Lessons section (plain-anchor jump links with synchronous focus, completion and latest quiz/attempt summary text, ordered by lesson number, absent without lessons) while keeping the sticky section nav and IntersectionObserver behavior.
- [x] Optional lesson generation `{ style?, focus? }` contract with `EmptyBodyBehavior.Allow` binding, options-first validation (`400` before workspace `404`/consent `403`/resources `409`), normalized allowlisted style fixed instructions, fenced/escaped/truncated untrusted focus, prompt bump to `study-lesson-3` (`study-reference-2` unchanged), and AI consent bump to `2026-12-21-study-focus` across API/web/e2e/server tests while voice stays `2026-12-19-user-keys`.
- [x] Web lesson style/focus controls sharing existing disabled reasons and JSON-body-only-when-set behavior, inline workspace rename reusing `PUT` with focus restoration and `router.refresh`, and workspace delete via the shared `DeleteDialog` with `router.push("/study")`.
- [x] Unit/integration/web/e2e regressions (options/binding/validation/prompt/grounding, old-consent outdated, rename/preservation, delete cascade across every study child table, two-user isolation, auth/antiforgery, outline, controls, rename/delete UI), documentation updates and full gates with no schema or migration change.

## Phase 13 - Spaced-review queue ("Today's review") (Done)

- [x] User-owned `review_completions` entity/configuration, `AddReviewCompletions` migration (schema version 2.3), `IUserOwned` filter/export/deletion/test-reset/replay coverage, and schema docs with orphan-row cleanup scope.
- [x] `ReviewQueueRules` canonical source/item keys, Asia/Manila `today`, deterministic round-robin 5-item selection, `LearningPlanRules.ReviewInterval` extraction and completion-aware `ComputeMastery` `lastReviewedAt`, plus shared `StudyService` attempt/link helpers and drill catalog titles mirrored in the parity test.
- [x] Authenticated `GET /api/v1/review` (due learning plan, latest-attempt quiz misses without answer leaks, needs-practice drills, full counts, future plan `nextReviewAt`) and `POST /api/v1/review/complete` (validation/canonicalization, 404 `REVIEW_ITEM_NOT_FOUND`, idempotent replay, rescheduling, concurrency, no writes outside `review_completions`), with Progress next-review timing integration.
- [x] Dashboard `Due for review` card, `/review` `Today's review` board with key-free and AI-blocked actions plus completion announcements, nav titles/Dashboard match, `/drills?drill=` focus, and unit/integration/web/accessibility tests plus e2e baseline.
- [x] Docs updated (`API_SPEC`, `SECURITY_PRIVACY`, `PRODUCT_SPEC`, `DESIGN_SYSTEM`, `GLOSSARY`, `DECISION_LOG` D-101, `DATABASE_SCHEMA`, schema.sql, `ROADMAP`, handoff) with full gates.

## Phase 14 - Text Learning Mode hints and explanations (Done)

- [x] User-owned `interview_turn_hints` entity/configuration, `AddInterviewTurnHints` migration (schema version 2.4), unique `(turn_id, hint_id)` and `(turn_id, level)`, level check 1–3, interview/turn/user cascade FKs, export/deletion/test-reset/replay coverage (including `:hint:%` reservation accounting), and schema docs/schema.sql parity.
- [x] Prompt/validation rules `interview-hint-1` (`Nudge` → `Concept reminder` → `Worked example`, tier instructions, bounded fenced context, guided level derivation, static-code wording, `{hint}` schema, 1600 normalization/leak guard, operation id, `hint:` budget/reservation accounting) and evaluation prompt `answer-eval-6` with same-Turn hint context plus assisted-answer instruction while `report-4`/`interview-turn-6`/`voice-live-2` stay unchanged.
- [x] Authenticated antiforgery-protected `POST /api/v1/interviews/{id}/turns/{turnId}/hints` with documented nullable binding, validation/sweep/replay order, text-Learning-only/active/newest-unanswered/cap/consent checks, locked Turn-then-Interview write re-checks, replay/concurrency/409 details, no new error code and no score leakage.
- [x] Derived `TurnView` `hints`/`isHinted` across envelopes/transcripts/complete, report `isHinted` flags, and Learning Mode proficiency/trend exclusion unchanged.
- [x] Web `LearningHintPanel`/`HintExchange` in active text Learning Mode unanswered Turns (tier labels, loading/error/Retry/consent/AI-blocked/cap/draft/focus, no scores), previous/ended `Hinted answer` transcripts, report `Hinted` markers/`Hinted answers: {n}`/`Hints used`, updated fixtures and accessibility/responsive tests.
- [x] Docs updated (`API_SPEC`, `AI_INTEGRATION`, `SECURITY_PRIVACY`, `PRODUCT_SPEC`, `DESIGN_SYSTEM`, `GLOSSARY`, `DECISION_LOG` D-102, `DATABASE_SCHEMA`, schema.sql, `ROADMAP`) and full gates (`dotnet test`, replay script tests, web unit/typecheck/lint/build, Playwright e2e) without consent version bump subject to REQUIRES-HUMAN review.

## Phase 15 - Competency Learning Hub / "Study this gap" (Done)

- [x] Tagged all 36 Coding Lab challenges with one existing `LearningPlanRules.CompetencyForChallenge` competency key in `CodingChallengeCatalog`/public views, added direct `ValidateCompetencyKeys`/`ValidateEntry`/`ValidateCatalog(entries)` seams and latest-content parity/content unit tests, updated server/web fixtures (`competencyKeys`), and documented that challenge metadata is validated in C# tests rather than a JS content script.
- [x] Added authenticated, onboarding-gated, read-only `GET /api/v1/career-profiles/{profileKey}/competencies/{competencyKey}/hub` in the career-profiles group with `CAREER_PROFILE_NOT_FOUND`/`COMPETENCY_NOT_FOUND` resolution order, current-version only, public competency metadata, mastery/evidence/counts/review timing reused from Learning Plan rules, active-plan review completion timing only, curated resources, user-scoped study workspaces, version-matched Prep Bank previews, Interview Drills and tagged Coding Lab challenges, with integration coverage for parity, isolation, no writes, key-free/consent-outdated access and version mismatch.
- [x] Added `/career-profiles/[profileKey]/competencies/[competencyKey]` hub page and presentational `CompetencyHub` with shared `links.ts`/`presentation.ts` helpers, `serverApiJsonOrNull` best-effort fetches, target/all-level expectations, mastery/workspaces/resources/prep/drill/coding sections and empty states, key-free note plus AI-blocked settings-link replacement for Practice, component/page tests.
- [x] Added current-published-only "Study this gap" links from report completed action rows and missed-coverage chips, Progress recommendations and learning-plan items, and `Learning hub` links from Career Profile explorer cards, using a best-effort current-competencies fetch that redirects/connects on auth/not-ready and omits links on other failures; covered chips, free-text gaps and rubric dimensions stay unchanged.
- [x] Added `/drills?profile=&competency=&question=#prep-bank` one-shot Prep Bank prefill for the starting profile (first query value, trimmed, blank ignored), including null-initial-bank client loads, unknown fallback, profile-switch reset and `#prep-bank` anchor, with page/panel/deck tests; answers remain reveal-only.
- [x] Docs updated (`API_SPEC`, `CONTENT_VALIDATION`, `PRODUCT_SPEC`, `DESIGN_SYSTEM`, `GLOSSARY`, `DECISION_LOG` D-103, `ROADMAP`, handoff) and full gates (`dotnet test`, replay script tests, content validation, web unit/typecheck/lint/build, Playwright e2e) without schema/migration/new persisted data/AI/consent changes subject to REQUIRES-HUMAN review.

## Phase 16 - Active practice mode for the Prep Bank (Done)

- [x] Added user-owned `prep_bank_progress` entity/configuration and `AddPrepBankProgress` migration (schema version 2.5) creating the table/checks/FKs/indexes and widening `ck_review_completions_source` to include `prep_bank` with `Down` deleting `prep_bank` completions and restoring the old check; schema.sql/DATABASE_SCHEMA parity.
- [x] Added `PrepBankProgressRules`, server-derived `profileVersion`/`competencyKey`, `RatedAt` change-only timestamp rule, concurrent unique-key recovery, full-replacement `GET`/`PUT /api/v1/prep-bank-progress` routes (validation order/messages, clears, all-cleared row retained, no DELETE, no AI/consent/mastery/evidence/ledger writes, draft never logged), and integration coverage for auth/antiforgery/onboarding/isolation/clock.
- [x] Extended review queue with `prep_bank` source (four-segment key syntax/union validation/canonical echo, four-source `SelectSession`, due only from current needs-practice rows with resolved bank/question, `Rated Needs practice.` description, `dueAt = ratedAt`, fixed 2-day suppression, replay/re-due/clear/404/concurrency, `counts.prepBank`) and content-ID shape unit coverage for all 522 items.
- [x] Covered lifecycle: `AccountExportService` adds `prepBankProgress` (with draft, ordered profileKey then questionId) after `interviewDrillProgress` before `reviewCompletions`; `DELETE /data` explicit delete, account cascade, test reset truncate, replay script/order test between `interview_drill_progress` and `review_completions`, and user isolation/export/deletion/reset tests.
- [x] Added web progress types/client (`prepBankStatus`/label/tone, default entry, URL-encoded PUT) with unit tests, `PrepBankPanel` active practice (loading/error/ready matrix, `Retry prep practice progress`, single panel status region, draft editor always in card, reveal-only rating/Clear rating, bookmark toggle, status/saved filters and counts, pending/errors/reveal rules, remount refetch/reset) with expanded panel/deck/page tests, DrillDeck status-assertion scoping, and e2e active-practice persistence plus `/drills` accessibility baseline.
- [x] Updated web review queue support (`prepBank` counts normalization, `Prep Bank` label/breakdown, `Rated` due label, `Open question` deep-link without AI gating, dashboard/review/card fixtures and tests).
- [x] Docs updated (`API_SPEC`, `SECURITY_PRIVACY`, `PRODUCT_SPEC`, `DESIGN_SYSTEM`, `GLOSSARY`, `DECISION_LOG` D-104, `DATABASE_SCHEMA`/schema.sql, `CONTENT_VALIDATION`, `ROADMAP`, handoff row 7) and full gates run without any AI call, prompt change or AI consent version bump subject to REQUIRES-HUMAN review.

## Phase 17 - Coding Lab learning layer (Done)

- [x] Added `CodingLearningCatalog` with authored learning content for all 36 challenges: 2-4 visible examples per challenge (entry-point call expression input, canonical compact JSON or exact `throws <ExceptionType>` output, explanation), 3 distinct progressive hints, learning explanation and time/space complexity, reusing the existing harness reference solution with no duplicate solution.
- [x] Added validation seams (`ValidateLearning`, `ValidateCatalog(learnings, challenges)`, 0-arg `ValidateCatalog`, strict key ordering/coverage, whitespace-tolerant JSON acceptance with canonical compact return via `Normalize`, exact exception names, public-copy leak rules) and wired `CodingChallengeCatalog.ValidateCatalog(entries)` plus additive `examples`/`hints` on public challenge views.
- [x] Added internal `ProcessCodeExecutionRunner.RunHarnessForTestAsync` seam and `CodingLearningContentTests` that generate example harnesses and execute every challenge's reference solution (C# and Python) through the real process path with JSON tolerance/comparison and exact exception matching; existing `CodingRunnerTests` unchanged and green.
- [x] Added attempt-gated `GET /api/v1/coding-challenges/{challengeKey}/solution` (`CodingSolutionView`, 404 `CODING_CHALLENGE_NOT_FOUND`, 403 `CODING_SOLUTION_LOCKED`, any attempt status unlocks, key-free/no AI/no writes, auth/onboarding gates) with `CodingLearningTests` covering view shape, attempt statuses, isolation, `DELETE /data` + re-onboarding re-lock, read-only/key-free behavior and unchanged history views.
- [x] Added web learning types, `learning.ts` client (`loadChallengeSolution`, `isSolutionLockedError`), `codingFailureGuidance`, fixture updates, and `CodingLab` panels for examples, progressive hints, static failure guidance and the reference-solution state machine (locked note, failed-history `historyLoadFailedKeys` reveal, explicit confirm/cancel, auto-load after passing attempts, loading/error/retry, 403 per-challenge server lock override, cache/stale-response handling, read-only `Reference solution code` region, limited-mode key-free accessibility); updated existing Coding Lab tests with URL-dispatching mocks and extended page/e2e coverage.
- [x] Docs updated (`API_SPEC`, `CONTENT_VALIDATION`, `PRODUCT_SPEC`, `DESIGN_SYSTEM`, `SECURITY_PRIVACY`, `GLOSSARY`, `DECISION_LOG` D-105/2.15.0, `ROADMAP`, handoff row 8) with no schema/migration/new persisted data/AI/consent change subject to REQUIRES-HUMAN review of authored learning content and attempt-gated reference-solution exposure/leakage.

## Phase 18 - Global search / command palette (Done)

- [x] Added read-only authenticated `GET /api/v1/search` with direct raw query-string parsing/validation (exact lowercase decoded keys, Unicode Control/Format rejection, 100-code-point q, current-published profile set, Prep-Bank-only level, limit/offset bounds, standard 400 ProblemDetails) and `Cache-Control: no-store`.
- [x] Added pure `SearchRules`/`SearchContracts` (LIKE escaping, Rune-safe title/snippet clipping, deep-link builders, per-type deterministic ordering, round-robin merge/pagination) and `SearchService` over static catalogs and user-scoped `IUserOwned` study content with SQL match-tier ordering, bounded windows, exact counts, latest-attempt completed report scanning, allowlisted fields/exclusions and no writes/logging/AI/consent check.
- [x] Added web search types/normalization, client, shared navigation event, header `Search` trigger, layout profile options and `GlobalSearch` command palette (Ctrl/Cmd+K, debounce, abort/epoch gating, filters, grouped listbox/options/badges, keyboard navigation, focus restore, states, accessible responsive layout).
- [x] Added Study workspace controlled disclosure deep-link focus (`resource`/`record`/`reference` params, anchors, prop-change resync) and report `#report-score` fresh-load/`hashchange`/`popstate`/`app:search-navigate` focus with focusable styled target.
- [x] Added unit/integration/web/e2e coverage and updated docs (`API_SPEC` §1+§11, `SECURITY_PRIVACY`, `PRODUCT_SPEC`, `DESIGN_SYSTEM`, `TECHNICAL_ARCHITECTURE`, `DECISION_LOG` D-106/2.16.0, `GLOSSARY`, handoff row 9) with no schema/migration/new persisted data/AI/consent/package change, subject to REQUIRES-HUMAN review of privacy allowlists, query/no-log/no-write posture, ranking/report scope, deep-link focus and accessibility.

## Phase 19 - Inline glossary and term explainers (Done)

- [x] Added `content/glossary/glossary.json` embedded through Infrastructure: 174 curated plain-language entries covering all 8 latest published profiles/174 competencies, source-grounded to validated Prep Bank question ids, with pinned schema/plain-text/readability rules (`validate-content.mjs` `validateGlossaryText`/`validateGlossaryProse` mirrored in `GlossaryCatalogTests`), exact-one embedded resource loader seam with explicit missing/multiple/unreadable/malformed failures and deterministic/stored order.
- [x] Added read-only authenticated onboarding-gated `GET /api/v1/glossary` returning a bare ordered array (`Cache-Control: no-store`, ignored query strings, limited-mode/outdated/withdrawn consent allowed, no AI/writes/logging) with current-published display names, `Uri.EscapeDataString` competency/Prep Bank deep links, stored-order arrays, defensive omission of unresolved links and no model answers/rubric/citations/extras.
- [x] Added web glossary normalization, filter/search/letter/backtick helpers, client, pure whole-word longest-match matcher, `remarkGlossaryTerms` skip/first-occurrence/per-text-node plugin, layout-level best-effort `GlossaryProvider` and client `MarkdownView` stable span renderer mapping matches to inline terms with unchanged GFM/code/Mermaid/heading/URL/raw-HTML behavior.
- [x] Added Base UI Popover wrapper and controlled non-modal `GlossaryTerm` state machine (`aria-expanded`/`aria-controls`/`aria-describedby`, `initialFocus={false}`, preview focus retention with 150ms grace, pointer click pins instead of closing, keyboard pin focuses `Open in glossary`, Escape/outside/scroll/resize/hash/unmount reset, atomic term replacement, plain text only, print hidden, no focus trap or new package).
- [x] Added `/glossary` server page and `GlossaryBrowser`: grouped letter articles, search over term/alias/definition, Career Profile/Competency filters, single controls-row `Clear filters`, status/loading/error/Retry/empty/filtered-empty states, anchors, related links, history untouched by typing/filtering/clear, hidden-target canonical `replaceState` reset vs visible-target unchanged URL/query scroll-focus, backtick-stripped level-labelled prep question links.
- [x] Added Glossary after Study in the shared nav (12 destinations, active/title matching) and compact-height vertical scrolling for the tablet rail and collapsed/expanded sidebar nav so Settings stays reachable at 768x650 and 1280x650 collapsed.
- [x] Added unit/integration/web/e2e coverage (content rules/loader/coverage, endpoint contract/read-only/defensive omission, libs/markdown/popover/page/shell, `/glossary` accessibility baseline + compact-height tablet/sidebar and key-free glossary flow) and updated docs (`API_SPEC` §12 Glossary with Health/Error codes renumbered, `CONTENT_VALIDATION`, `PRODUCT_SPEC`, `DESIGN_SYSTEM`, `TECHNICAL_ARCHITECTURE`, `SECURITY_PRIVACY`, `DECISION_LOG` D-107/2.17.0, `ROADMAP`, `GLOSSARY`, handoff row 10) with no schema/migration/new persisted data/AI/consent/package change, subject to REQUIRES-HUMAN content/accessibility/rendering-safety review.

## Phase 20 - Rubric-band score explainer (Done)

- [x] Added optional `?version={n}` to `GET /api/v1/career-profiles/{profileKey}/rubric` through one shared published-version resolver also used by `/competencies`, keeping omitted/current behavior, response shape and tolerant anchor parsing unchanged while unknown/unpublished/inactive versions return 404 `CAREER_PROFILE_NOT_FOUND` and non-integer text returns 400.
- [x] Added additive `PracticeDrillView.ProfileVersionNumber` (`profileVersionNumber`) resolved from the drill's profile version row so historical practice drill anchors can be requested for the exact version.
- [x] Added shared pure `explainRubricBand` helper and presentational `RubricBandExplainer` (`Band {band}: {description}` / `To reach band {band}: {description}`), boundary-safe band mapping and malformed-anchor tolerance with no interactivity or new links.
- [x] Wired exact-version rubric guidance into the report page (technical dimensions, both responsive language cells and per-question dimensions), Practice Drill comparison/standalone scores, and Progress dimension breakdown gated to matching `rubricVersion === latest.rubricVersion`; missing or failed rubric fetches hide guidance without affecting scores, mastery, Proficiency, scheduling, AI or persistence.
- [x] Added unit/integration/web coverage and updated docs (`API_SPEC`, `DESIGN_SYSTEM`, `DECISION_LOG` D-108/2.18.0, handoff delivery row) with no schema/migration/new persisted data/AI/consent/package change, subject to REQUIRES-HUMAN review of rubric presentation and version semantics.

## Phase 21 - "What the stronger answer adds" diff (Done)

- [x] Added pure client-side `diffAnswer` (`web/src/lib/interviews/answer-diff.ts`) with whitespace/line-ending normalization, sentence/line segmentation, bounded 12,000-character/160-segment LCS diff with deterministic removal ties, gap pairing into `changed` items, exact counts and up to 4 part-ordered additions clipped to 160 Unicode code points.
- [x] Added presentational `AnswerDiffView` (`web/src/components/interviews/answer-diff.tsx`) rendering plain React text with visible `Added`/`Removed`/`Changed`/`Before:`/`After:` labels, `del`/`ins` changed pairs, `Added points` and `Answer changes` lists, muted token tints and print-visible layout without links, buttons or HTML injection.
- [x] Wired the diff into per-question report feedback immediately after `Stronger answer` as a gated sibling, Practice Drill before-and-after under `What the new answer adds` after the two-answer grid, and the standalone evaluated drill immediately after `Stronger answer`, leaving existing answers, scores, evidence, buttons and print behavior unchanged.
- [x] Added helper, component, report and practice tests and updated `DESIGN_SYSTEM`, `DECISION_LOG` D-109/2.19.0 and the round-2 handoff row; full gates (`npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`) pass with no backend/schema/API/AI/consent/persistence/package change.

## Phase 22 - Today's Review active-recall cards (Done)

- [x] Added additive read-only review queue content: `quizQuestion { prompt, options }` for `quiz_miss` items (never answer keys, selected answers, results or explanations) and `prepBankContent { modelAnswer, rubricSignal, source { title, publisher, url } }` for `prep_bank` items (never drafts or saved flags), null for other sources, with counts, 5-item cap, scheduling and read-only/user-scoped behavior unchanged.
- [x] Added defensive web normalization for the optional recall fields (trim/validate valid content, invalid or missing becomes null without throwing).
- [x] Added shared `ReviewRecallCard` with quiz recall (existing non-persisting quiz-check POST, feedback, explanation, Try again, failure alert), Prep Bank recall (lazy progress load, reveal model answer/rubric signal/source, rating and bookmark PUTs preserving loaded drafts, scoped alerts) and Interview Drill recall (catalog prompt, lazy progress load, progressive key points then model outline reveal with reset on hide, rating buttons and alert).
- [x] Wired recall cards into `ReviewQueueBoard` with a request-guarded queue refresh after successful non-`needs-practice` Prep Bank/drill ratings so no-longer-due items disappear; `Mark reviewed`, completion announcements and Dashboard's compact `ReviewQueueCard` remain unchanged.
- [x] Added integration, normalization, component and board tests and updated docs (`API_SPEC`, `PRODUCT_SPEC`, `DESIGN_SYSTEM`, `SECURITY_PRIVACY`, `GLOSSARY`, `DECISION_LOG` D-110/2.20.0, handoff) with no schema/migration/new endpoint/persisted data/AI/consent/package change.

## Phase 23 - Guided competency path ("Start here") (Done)

- [x] Added shared pure link helpers in `web/src/lib/career-profiles/links.ts` (Prep Bank question, Interview Drill, Coding Lab, glossary competency, learning interview and prefilled Study form URLs) used by both the Competency Learning Hub and the guided path with raw profile/competency keys, keeping existing hub URLs byte-identical.
- [x] Added `/glossary?profile=&competency=` prefilter that validates the first raw profile/competency query values against loaded entries, maps a valid pair to the composite `${profileKey}:${competencyKey}` competency select value, falls back to `all` (invalid profile ignores competency) and leaves `?q=`, filters, clear, hash and history behavior unchanged.
- [x] Added the session-local `GuidedPath` client component (`Start here` card, `10 min`/`20 min`/`30 min` session selector, five ordered steps with native checkboxes, `Next step` status, honest empty copy, AI-blocked settings links with distinct accessible names, Study note) with duration and checked flags in component memory only and no storage/API/fetch/writes.
- [x] Wired `GuidedPath` into the Competency Learning Hub after the page header and added anchor ids `hub-target-expectation`/`hub-resources` on the two linked cards with no other hub copy/link/behavior change.
- [x] Added helper, glossary page/browser, guided path and hub tests and updated `DESIGN_SYSTEM`, `PRODUCT_SPEC`, `GLOSSARY`, `DECISION_LOG` D-111/2.21.0, `ROADMAP` and the round-2 handoff row; full web gates (`npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`) pass with no backend/schema/API/AI/consent/persistence/package change.

## Phase 24 - "Explain it back" short-answer retrieval (Done)

- [x] Added `study_lessons.explain_back jsonb not null default '[]'::jsonb` via `AddStudyLessonExplainBack` (schema 2.6; `Up` adds only the column/default, `Down` drops it), updated the EF snapshot and schema docs, and added migration/default/export/deletion/reset coverage.
- [x] Bumped Guided Study lesson prompt to `study-lesson-4` (reference `study-reference-2` unchanged) with schema/validation requiring 1–2 Explain it back prompts (bounded prompt/reference answer/2–5 key points/optional allowed-source citations, ids `e1`/`e2`, fail-closed 502) using the existing single consent-gated AI call, input categories, model, budget and ledger path, with tolerant `explainBack` reads (`[]` for legacy or malformed stored JSON).
- [x] Added optional `explainBack` types and key-free `StudyExplainBack` component (sanitized prompts capped at 2, explanation textarea, reveal key points/reference answer/citations, key-point self-check, optional save to the existing learning-records endpoint with clipped UTF-16 title, loading/success/error/stale/independent states) rendered in the lesson quiz container before `StudyQuiz` with legacy lessons unchanged.
- [x] Added unit/integration/component/workspace tests and updated `API_SPEC`, `AI_INTEGRATION`, `CONTENT_VALIDATION`, `PRODUCT_SPEC`, `DESIGN_SYSTEM`, `SECURITY_PRIVACY`, `GLOSSARY`, `DECISION_LOG` D-112/2.22.0 and the round-2 handoff row; full .NET and web gates pass with no new AI call/consent/budget/ledger, quiz/mastery/Proficiency/review or package change.

## Phase 25 - Glossary recall mode and saved terms (Done)

- [x] Added `glossary_term_progress` (user-owned per-term saved flag, paired `needs-practice`/`got-it` rating and rating timestamp, unique `(user_id, term_id)`, `users` cascade, no content FK) via `AddGlossaryTermProgress` (schema 2.7) while widening `ck_review_completions_source` with `glossary`; `Down` deletes `glossary` review completions, restores the four-value check and drops the table; EF snapshot, `schema.sql`, `DATABASE_SCHEMA.md` and migration tests match.
- [x] Added trimmed case-sensitive rating rules and authenticated `GET/PUT /api/v1/glossary-progress` (full-replacement nullable body, `GLOSSARY_TERM_NOT_FOUND`, `rating` validation `"Choose a glossary rating."`, preserved `ratedAt`/idempotent replay, all-cleared retained, `Cache-Control: no-store`, antiforgery, concurrent upsert, user isolation, no other writes/AI/logging).
- [x] Covered lifecycle: raw `glossaryTermProgress` rows exported after `prepBankProgress` before `reviewCompletions`, explicit `DELETE /data`, account deletion cascade, test reset truncate, all-data replay delete order and updated replay script tests/fixtures.
- [x] Added Today's Review `glossary` source (fifth round-robin source, `glossary` counts/breakdown, `Rated` due label, `Practice term` deep link, 2-day fixed interval from `ratedAt`, completion timing only never mutates progress) with rules/service/web tests.
- [x] Added web glossary progress types/client/practice helper, `/glossary` server best-effort progress load + Retry, inline `Progress:`/bookmarks, `Saved only` filter, reveal-then-self-rate `Practice terms` panel (priority/cap 8/`?practice=` deep link/errors/Next-Finish-Exit) and tests.
- [x] Added Playwright glossary recall flow and updated `API_SPEC`, `SECURITY_PRIVACY`, `GLOSSARY`, `DESIGN_SYSTEM`, `PRODUCT_SPEC`, `DECISION_LOG` D-113/2.23.0 and the round-2 handoff row; full .NET and web gates pass with no new AI call/prompt/consent/budget/ledger/mastery/Proficiency/content/package change.

## Phase 26 - AI answer coach for Prep Bank and Interview Drills (Done)

- [x] Added user-owned `answer_coach_evaluations` (one latest row per `(user_id, source, profile_key, source_item_id)`, normalized feedback JSON only, `model_id`/`prompt_version` `answer-eval-6`, `users` cascade, no content/profile FK) via `AddAnswerCoachEvaluations` (schema 2.8, `Up` creates only that table, `Down` drops it) with matching EF snapshot, `schema.sql`, `DATABASE_SCHEMA.md` and migration tests.
- [x] Added `AnswerCoachContracts`/`AnswerCoachRules`, `AnswerCoachService` and authenticated onboarding-gated `/api/v1/answer-coach` GET/POST endpoints (`Cache-Control: no-store`, antiforgery POST, validation order/messages, advisory-lock replay/replace concurrency, child-scope `answer-eval-6` reuse with `InterviewId = null` monthly budget guard, normalized-feedback-only storage, existing AI error mapping, no content logs/Problem Details, no writes outside `answer_coach_evaluations` and `ai_usage_ledger`).
- [x] Covered lifecycle: raw `answerCoachEvaluations` export after `glossaryTermProgress` immediately before `reviewCompletions`, explicit `DELETE /data`, account cascade, test reset truncate, all-data replay delete order (`glossary_term_progress` then `answer_coach_evaluations` then `review_completions`), updated replay tests/fixtures.
- [x] Added web `answer-coach` types/normalizer/client/hook, shared `AnswerCoachFeedback`/`AnswerCoachPanel` (plain text, exact labels/copy/aria, limited-mode notice, unique helper ids, `h4` headings), Prep Bank saved-draft-only integration, Interview Drill optional component-memory answer draft/restore and explicit-request flow, and updated Vitest/Playwright coverage (limited-mode non-owner test; live-key/limiter caveats recorded).
- [x] Updated `API_SPEC`, `AI_INTEGRATION`, `SECURITY_PRIVACY`, `DESIGN_SYSTEM`, `PRODUCT_SPEC`, `GLOSSARY`, `DATABASE_SCHEMA`/`schema.sql`, `DECISION_LOG` D-114/2.24.0 and the round-2 handoff row; full .NET (`dotnet test -v:q`), web (`npm test`, `tsc`, `lint`, `build`) and replay gates pass with no new prompt/consent version/budget model/packages/content and no mastery/Proficiency/report/Practice Drill/Prep Brief/Today's Review evidence writes.

## Phase 27 - Personal answer library and attempt history (Done)

- [x] Added `AnswerLibraryContracts`/`AnswerLibraryRules` (120/240 Unicode scalar-value preview clipping with whitespace collapse, Control/Format stripping, trailing `.` inside the bound and U+FFFD unpaired surrogates), read-only `AnswerLibraryService` over the user's own Prep Bank progress, Practice Drills, Interview turns, Coding Lab metadata and Feature 7 answer-coach evaluations via `AnswerCoachService.ListAsync`, and the authenticated onboarding-gated `GET /api/v1/answer-library` endpoint with handler `Cache-Control: no-store`, pre-cap counts, latest-20 per-source caps, exact deep links and no logs/writes/AI, wired in `Program.cs`, with unit and integration tests.
- [x] Added web `answer-library` types/normalizer/labels, client, and pure entry/competency-option/filter/sort helpers with defensive duplicate and optional-field handling, plus tests.
- [x] Added the `/answers` server page and `AnswerLibraryBrowser` (source tabs/counts, literal search, competency and sort filters, Clear filters, status/cap note, empty/no-match/loading/error/Retry states, plain-text cards with exact meta/dates/links/`aria-label`s), Progress `My Answers` links in every header branch, nav title/short-title entries with the 12 nav destinations unchanged, and web tests.
- [x] Added Playwright `answers.spec.ts` changed-flow coverage and `/answers` in `accessibility-responsive.spec.ts` with the intentional nav-current exception, and updated `API_SPEC`, `SECURITY_PRIVACY`, `DESIGN_SYSTEM`, `PRODUCT_SPEC`, `GLOSSARY`, `DECISION_LOG` D-115/2.25.0, `ROADMAP` and the round-2 handoff row.
- [x] Full gates (`dotnet test -v:q`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`, `node --test scripts/replay-tombstones.test.mjs`) pass with no schema/migration/AI/prompt/consent/budget/ledger/package change; schema remains 2.8 and content/AI integration/replay files are unchanged.

## Phase 28 - Learning activity timeline and weekly summary (Done)

- [x] Added `ProgressActivityCountsView`/`ProgressActivityEventView`/`ProgressActivityView` contracts and pure `ProgressActivityRules` (fixed Asia/Manila UTC+8 Monday half-open week, nine type constants, `EventId`, escaped href builders), read-only `ProgressActivityService` over the nine own-record sources with UTC range parameters, pre-cap counts, per-source and merged latest-20 ordering/tie-breaks and `AsNoTracking` projections, and `GET /api/v1/progress/activity` inside the existing progress group with handler `Cache-Control: no-store`, `Program.cs` registration, and unit/integration tests.
- [x] Added web progress activity types, exact labels/week label and defensive `normalizeProgressActivity`, the presentational `LearningActivity` section (week summary, nine count lines, quiz-miss suffix, timeline links, zero/empty/error states) and best-effort Progress page integration after the Career Profile nav and before the Learning plan, with web tests.
- [x] Added Playwright `progress-activity.spec.ts` coverage and kept existing `/progress` accessibility/responsive coverage; updated `API_SPEC`, `SECURITY_PRIVACY`, `DESIGN_SYSTEM`, `PRODUCT_SPEC`, `GLOSSARY`, `DECISION_LOG` D-116/2.26.0, this roadmap and the round-2 handoff row.
- [x] Full gates (`dotnet test -v:q`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`, `node --test scripts/replay-tombstones.test.mjs`) pass with no schema/migration/new persisted data/AI/consent/budget/ledger/package/content change; schema stays 2.8.

## Phase 29 - Grounded "Ask about this" explainer (Done)

- [x] Added `ExplainerContracts`/`ExplainerRules` (sources/modes/exact caps, authoritative `CreateCitation` 240-code-unit clip, allowlisted mode normalization, pinned line-based `SplitLessonSections` mirrored in TypeScript), `ExplainerPrompts` (`explainer-1`, embedded `Explainer.schema.json`, fenced marker-escaped per-source content with per-field caps, 6000 total budget and allowed-citation block), and `ExplainerValidation` (trim/line-ending/newline normalization, ordinal citation filter/dedupe/cap 4, 502 invalid).
- [x] Added `ExplainerService` (user-scoped Study lesson/reference resolution, shared Prep Bank resolution, source -> validation -> consent order, `TaskAliases.TextEconomy`, `InterviewId = null`, operation ids, only the existing usage-ledger row written and surviving failures) and authenticated onboarding-gated antiforgery `POST /api/v1/explainer` routes with nullable body, handler `Cache-Control: no-store` and existing AI error mapping; no GET/DELETE/replay routes and no dedicated content/mode/output logs.
- [x] Added backend unit/integration coverage (caps, splitting, prompt/schema/validation, auth/onboarding/antiforgery/routes, source/404/validation/consent order, success per source and captured prompt identity, markers/citation parity, exclusions, ledger survival, AI error mapping, invalid output, no writes/no logs/user isolation).
- [x] Bumped AI consent to `2026-12-22-grounded-explainer` with a new notice entry (older `2026-12-21-study-focus` kept as history), privacy page date, onboarding highlights branch (old branch kept), server/cloud config, `docs/setup/foundation-setup.md` and backend/web/e2e fixtures; voice consent stays `2026-12-19-user-keys`.
- [x] Added web `web/src/lib/explainer/*` types, section mirror, validating client and shared `GroundedExplainer` (labels/copy/aria/helper ids, optional lesson-section select, three fixed modes, pending/result/plain-text citations, Dismiss, error copy/Retry/Dismiss, limited-mode notice/disabled states, stale/unmounted guards, no AI on mount/selection/typing/reveal) with Vitest coverage.
- [x] Integrated explainers into Study lessons/references after Markdown and revealed Prep Bank questions after rubric signal before source (`key={selected.id}`), with web integration tests and Playwright `explainer.spec.ts` limited-mode/no-AI-on-reveal coverage (live Gemini key and generated Study lesson e2e caveats recorded).
- [x] Documented in `API_SPEC`, `AI_INTEGRATION`, `SECURITY_PRIVACY`, `DESIGN_SYSTEM`, `PRODUCT_SPEC`, `GLOSSARY`, `DECISION_LOG` D-117/2.27.0, this roadmap and the round-2 handoff row; schema stays 2.8 with no migration, table, persistence, export/deletion/test-reset/replay, content or package change; report-item explainer deferred.

## Phase 30 - Learning features round 3 (Integrated on `feat/learning-round-3`, not merged to main)

- [x] R3-1 report-item grounded explainer: `Explain this` on dimension evidence, improvements and the stronger answer, grounded in the frozen report snapshot; prompt `explainer-2`; AI consent `2026-12-23-report-explainer` (D-119).
- [x] R3-2 Prep Brief study links: confident deterministic gap/requirement/action matches to Competency Hub, Prep Bank, glossary and `Add to Learning Plan` (D-120).
- [x] R3-3 quiz misconception feedback: `study-lesson-5` per-option rationales shown only after a wrong answer, frozen into attempts and shown in Today's Review recall (D-121).
- [x] R3-4 Coding Lab reference-solution line diff and per-status debugging checklist, frontend only (D-122).
- [x] R3-5 persisted Explain it back attempts and `explain_back` Today's Review source (D-123).
- [x] R3-6 weak-evidence review for Coding Lab and Practice Drills: `coding_attempt` and `practice_drill` Today's Review sources (D-124).

## Phase 31 - Three Career Profiles and content depth (On `feat/three-career-profiles`, not merged to main)

- [x] Published `full-stack-product-engineer`, `data-scientist` and `forward-deployed-ai-engineer` v1. Each has 22 competencies, 66 Prep Bank questions, 88 study resources, at least 6 curated drills, 8 Coding Lab challenges and glossary coverage for every competency (D-126).
- [x] Added onboarding suggestions, presentation, Learning Plan and Prep Brief coding plan entries for the three profiles.
- [x] A worker that did not write the item checked each item against its source and tested its reasoning. The results are in `docs/CONTENT_VALIDATION.md`.
- [x] Grew the cloud, data, ML platform, SRE and security Coding Lab tracks from 4 to 8 challenges, 80 in total (D-127).
- [x] Added 3 curated drills to each of 10 profiles, 89 in total (D-127).
- [x] Added the architect level to the Prep Bank, with 22 questions each for Cloud & Solutions Architect and AI Engineer (D-129).
- [x] Added architect questions for .NET Backend Engineer (19) and Full-Stack Product Engineer (22) (D-132).
- [x] Added architect questions to the other 7 profiles (155), so every profile has a Prep Bank question for each competency at all four levels (D-133).
- [x] Gave the .NET Coding Lab track a second hard challenge, `idempotency-key-replay` (D-133).
- [x] Grew the drills from 89 to 178, then to 240, one for each competency (D-130).
- [x] Added 13 junior drills for .NET Backend Engineer, so each of its topics has a drill for a junior (D-179).

## Interview gap features — grading check (Done)

- A check set and a command measure whether grading orders answers correctly, is stable and ignores instructions in an answer. A test blocks an unchecked prompt or model change (D-154). Owner review of the labels and the check sets of the other profiles are open.

## Later (not MVP)

- Additional advanced challenges and review beyond the current 81-challenge role-grounded library.
- Hardened multi-tenant sandboxed coding runner (Coding Lab verified execution, runner-capable image, role-grounded tracks, reloadable attempt history, gap-driven Prep Brief coding plans and job-grounded coding coach feedback delivered).
- Optional audio recording only if privacy requirements are reconsidered.
- Friend sharing and non-Google identity providers remain out of scope; multi-user accounts, onboarding, per-user keys and account export/deletion shipped in Phase 7.
- Additional AI providers, advanced analytics, spaced repetition, and content library (Guided Study's in-app Markdown lessons and retrieval quizzes are not a content library or spaced-repetition system).

## Release gates

Do not ship production voice until the Live API 120-minute lifecycle and transcript recovery are tested. Do not ship Cloud Run hosting until the .NET 10 image, Worker proxying, and memory/cold-start profile pass. Do not enable real resume/JD processing until paid-tier Gemini privacy settings and consent copy are verified.
