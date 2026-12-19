# Guided Study Workspace Implementation Plan

**Aligned-to:** `bd6f3ff`

**Goal:** Deliver the Guided Study workspace in thin vertical slices: Markdown components; persistence + CRUD API; grounded generation + consent; quiz/record loop + UI/entry points; docs and gates.
**Spec:** `docs/superpowers/specs/2026-12-19-guided-study-design.md`

## Task 1 - Markdown components

- Add `react-markdown` and `remark-gfm` to `web/package.json` (via npm install).
- Add `web/src/components/markdown/markdown-view.tsx` (GFM, house tokens, URL policy, external link safety, no raw HTML).
- Add `web/src/components/markdown/markdown-editor.tsx` (textarea + preview, label, save/cancel, busy/error, unsaved guard).
- Add Vitest tests for XSS/GFM/external links and editor save/cancel/busy/error/dirty guard.

## Task 2 - Persistence, contracts, CRUD and quiz API

- Add Domain/Study entities, Infrastructure configurations, DbSet, `AddGuidedStudyWorkspaces` migration + snapshot.
- Add Application/Study contracts/errors and Infrastructure/Study `StudyService` for workspaces, resources, learning records, lesson reads/completion, quiz grading/persistence.
- Map authenticated `/api/v1` endpoints with antiforgery and ProblemDetails.
- Update `DeletionService` and `TestResetEndpoints` to delete study workspaces; update test SQL helpers and initial migration tests; add migration schema test.
- Add integration tests for auth, CSRF, CRUD, validation/404s, cascade, quiz feedback persistence, deletion/reset.
- Update `docs/DATABASE_SCHEMA.md` and `docs/database/schema.sql`.

## Task 3 - Grounded generation and consent

- Add `StudyPrompts`/`StudyValidation` + embedded lesson/reference schemas and generation service using `IGenerativeAIProvider`, budget/ledger, consent, unique operation ids, input hashes, provenance.
- Add lesson/reference generate + read endpoints.
- Bump AI consent current version to `2026-12-19`, update notice/privacy page and existing consent test seeds/expectations.
- Add unit tests for prompt fencing/caps and output normalization/citations/quiz balance; integration tests for success, no resources (no AI call), consent, budget/provider failures, invalid output (no row), ledger, isolation.
- Update `docs/AI_INTEGRATION.md`, `docs/SECURITY_PRIVACY.md`.

## Task 4 - Web Study UI and entry points

- Add `web/src/lib/study/types.ts`.
- Add `/study` list/create page and client form with profile/competency prefill and existing workspace list.
- Add `/study/[id]` server page and client workspace component: Mission/Notes editors, resources CRUD with Markdown notes, lesson generation/display/citations/quiz/completion, reference generation/view, learning records CRUD, disabled/loading/empty/error states.
- Add Study nav item and page title.
- Add Progress Learning Plan "Study" links and Career Profile Explorer pre-linked study links.
- Add web tests for pages/components/states/entry points; update existing affected tests.

## Task 5 - Docs, verification, commits

- Update `docs/API_SPEC.md` (routes/contracts/error codes/deletion), `docs/DECISION_LOG.md` D-093, `GLOSSARY.md`, `docs/PRODUCT_SPEC.md`, `docs/ROADMAP.md`, spec/plan stamps.
- Run full gates: `dotnet test -v:q`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`.
- Flag REQUIRES-HUMAN files in final report. Commit per task with imperative messages, no AI attribution.
