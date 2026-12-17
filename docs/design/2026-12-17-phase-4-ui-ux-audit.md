# Phase 4 UI/UX audit — 2026-12-17

## Self-audit — automated accessibility and responsive checks (R8)

**Date:** 2026-12-17  
**Environment:** local Windows machine; `scripts/e2e-up.ps1` (PostgreSQL container, migrations, published Career Profiles, Testing API on `http://localhost:5080`) and Next.js development server on `http://localhost:3000`; Playwright Chromium.

### Scope

- Signed-in routes: `/`, `/interviews`, `/interviews/new`, `/job-descriptions`, `/coding`, `/progress`, `/settings`.
- Signed-out route: `/signin` in a fresh browser context with no session cookie.
- Viewport widths: 320, 390, 768, 1024, 1280 and 1440 px (height 900 px).
- State: every test starts with the testing-only reset endpoint (`POST /api/v1/test/reset`), so runs are order-independent.

### Checks

- No horizontal document overflow at every route and width: exact `document.documentElement.scrollWidth <= window.innerWidth` with no tolerance.
- Skip link is the first keyboard stop on an app page (`Skip to content`), becomes visible on focus and moves focus to `#main-content` on Enter.
- Landmarks present (`aside[aria-label="Workspace navigation"]`, visible `nav[aria-label="Main"]`); the active nav link carries `aria-current="page"`.
- Mobile menu opens, keeps keyboard focus inside the dialog for repeated Tab presses, closes on Escape and returns focus to the `Open menu` button.
- Accessible-name heuristic for visible buttons, links, form fields and ARIA widgets: `aria-label`, resolved `aria-labelledby` text, associated `<label>` text, visible text, input `value` for button inputs, `title` and image `alt`.
- Heading hierarchy inside main content has no level jumps (`h1` first, each next heading at most one level deeper).
- Console errors and uncaught page errors collected during the visits; asserted empty.
- Web page responses checked for `x-content-type-options: nosniff`, `x-frame-options: DENY`, `referrer-policy: no-referrer`, `permissions-policy`, `content-security-policy` with the production-required directives (`default-src 'self'`, `base-uri 'self'`, `object-src 'none'`, `frame-ancestors 'none'`, `form-action 'self'`, `worker-src 'self' blob:`, and a `connect-src` that includes `https://generativelanguage.googleapis.com`, `wss://generativelanguage.googleapis.com` and `https://*.r2.cloudflarestorage.com`), and no `strict-transport-security` in development. The development CSP is not compared byte-for-byte with production because it also allows the local HMR WebSocket.

### Defects found and fixed

1. **CSP blocked the Monaco editor loader.** `@monaco-editor/react` loaded `loader.js` from a CDN, which the self-only `script-src` CSP rejected and produced repeated `Monaco initialization` console/page errors on `/coding`. The AMD bundle from the installed `monaco-editor` package is now copied to `web/public/monaco` by `web/scripts/copy-monaco.mjs` (run automatically before `dev` and `build`; directory gitignored) and the loader is configured to `/monaco/vs`. Added a Vitest regression test (`web/src/components/interviews/code-editor.test.tsx`); the Playwright Coding Lab flow now asserts no console/page errors and the editor works under the CSP.
2. **Coding Lab heading levels skipped.** Result history and feedback subheadings were `h4` directly under card/group `h2` headings. Changed to `h3` so the hierarchy is `h1 -> h2 -> h3`, with Vitest assertions for the heading levels in `coding-lab.test.tsx`.
3. **Existing smoke selector drift.** The foundation smoke test matched old Privacy status text and an ambiguous `Accept` button name after the Stagecraft UI refresh; updated to the current copy and `exact: true` while adding the shared reset helper.

### Results

- `npm --prefix web run e2e` against the local Testing stack: 8 Playwright tests passed (53.0s) — accessibility/responsive signed-in and signed-out, Job Description CRUD/archive/restore/delete, Coding Lab run/reload/history/load, interview setup and cleanup, both existing foundation smoke tests, and the screenshot UI audit.
- `npm --prefix web test`: 71 files, 565 tests passed, including the new Monaco loader regression test and heading-level assertions.
- `npx tsc --noEmit` and `npm run lint`: clean.
- No remaining horizontal overflow, accessible-name, heading-skip, landmark, focus-trap, console-error or dev header findings on the checked routes and widths.

## Manual cloud-only CSP verification (not CI-proven)

**Status:** documented manual procedure only — **not executed** in this environment because no production/deployed credentials or cloud resources were used. CI runs the dev server with local placeholders; it therefore proves the local CSP header shape and local app flows, not real cloud endpoints.

Shared settings: production CSP is emitted by the web proxy for page responses. `connect-src` includes `'self' https://generativelanguage.googleapis.com wss://generativelanguage.googleapis.com https://*.r2.cloudflarestorage.com`; `ws://localhost:3000` is added only when `NODE_ENV === "development"` and HSTS is emitted only when `NODE_ENV === "production"`.

### Presigned R2 upload PUT

- Relevant directive: `connect-src https://*.r2.cloudflarestorage.com` (the browser `PUT` to the presigned URL is a `fetch` connection from the page and is governed by `connect-src`).
- Date/environment to record when run: `____________` / `____________`.
- Manual verification steps on a deployed preview or production environment with real R2:
  1. Open DevTools Network and upload a PDF/DOCX resume from `/resumes`.
  2. Confirm the `PUT` request to `https://<account>.r2.cloudflarestorage.com/...` returns 200 and the resume completes upload.
  3. Confirm the browser console shows no CSP violation for the R2 origin.
- Expected outcome: upload succeeds with no CSP error.

### Gemini Live voice WebSocket

- Relevant directive: `connect-src wss://generativelanguage.googleapis.com` (voice sessions open a WebSocket to the Gemini Live endpoint).
- Date/environment to record when run: `____________` / `____________`.
- Manual verification steps on a deployed preview or production environment with Gemini and microphone access:
  1. Accept AI and voice consent, start a voice interview, and allow the microphone.
  2. Confirm DevTools Network shows the `wss://generativelanguage.googleapis.com/...` WebSocket stays connected.
  3. Confirm the browser console shows no CSP violation and voice turns still complete.
- Expected outcome: WebSocket connects and streams with no CSP error.

## Independent UI/UX audit (R10)

**Reviewer persona:** independent senior UI/UX designer, technical recruiter for .NET backend and AI engineering roles, and certification proctor / exam-integrity specialist (read-only; no file changes).  
**Date:** 2026-12-17  
**Model:** `opencode-go/deepseek-v4.1-flash` (same model as the session)  
**Branch/reviewed state:** `phase-4-hardening`, round 1 at `002029f`; round 2 re-audit after fixes commit `43b47bd` (`fix(ui): address Phase 4 UX audit findings`).  
**Primary evidence:** fresh running-app Playwright screenshots in `artifacts/ui-audit/` for all top-level light/dark desktop/mobile routes (including new `coding-*` captures), source under `web/src/`, `web/e2e/`, and the product/design/security docs. Review limitation: the reviewer inspected fresh screenshots and source/tests; the web server was not running during the review and cloud-only R2 PUT/Gemini Live paths were not live-verified.

### Round 1 result - CHANGES REQUIRED, 9.28/10

Weighted subscores: technical recruiting realism 9.20; proctoring/exam-integrity and trust cues 9.00; WCAG 2.2 AA accessibility 9.50; responsive behavior 9.40; clarity and copy 9.10; visual hierarchy and craft 9.60; consistency 9.10; feedback/error/empty/loading states 9.30; critical-flow usability 9.20.

Blocking findings (prevented reaching 9.5):

1. **B1 - Voice consent notice missing from `/privacy` and not re-readable in Settings.** The persistent privacy page rendered only the AI notice; Settings offered no way for accepted/outdated voice users to re-read the separate voice notice and Google Live transient-retention disclosure; sign-in/privacy copy said audio is never retained without qualification.
2. **B2 - Delete-all-data dialog under-disclosed scope and over-stated permanence.** It listed only interviews, job descriptions, resumes and profile settings and did not explain 30-day backup expiry/tombstone reconciliation.
3. **B3 - Resume extracted-text edits could be lost on in-app navigation.** Resume detail used only a manual `beforeunload` listener instead of the shared unsaved-changes guard.
4. **B4 - Settings instruction was inaccurate.** It said only theme saved immediately and all other sections used Save, while consent and data actions are also immediate.
5. **B5 - Coding Lab attempt history stayed stale until page reload.** A successful run updated only the result, not the history list, and the e2e test reloaded before asserting history.

Should-fix findings: S1 Coding feedback did not disclose Gemini context/AI budget use; S2 JD/Career Profile mismatch warning was promised in docs but unimplemented; S3 report score/comparable cards lacked a practice-evidence/small-sample caveat; S4 Coding Lab mounted all eight editors with no navigation; S5 resume list showed "Needs AI consent" after consent was granted. Minors: "Mid" vs "Mid-level" label, zero-budget meter looking filled, Next dev indicator in screenshots/missing detail captures, delete-all busy focus loss.

### Fixes applied (commit `43b47bd`)

- **B1:** `/privacy` now renders separate **AI Consent** (`2026-12-10`) and **Voice sessions** (`2026-12-13`) notices with `#voice` anchor and exact Google Live transient-retention wording; Settings adds a persistent "Read voice notice" link for every consent state; sign-in/privacy/Settings copy now says the app stores only the transcript and does not retain audio while Google may temporarily keep Live session context during resumption. Tests cover all states.
- **B2/B4:** Delete-all dialog enumerates every deleted category (interviews, transcripts/reports, job descriptions, resumes, Prep Briefs, Practice Drills, Coding Lab attempts, skill evidence/assessments/recommendations, profile and settings) and states backups age out within 30 days and tombstones prevent restored backups from resurrecting deleted records; Settings description now distinguishes immediate-save theme/consent/data actions from Developer Profile/AI Budget Save buttons.
- **B3:** Resume detail uses `useUnsavedChanges(textDirty)` with a regression test for the shared leave dialog on in-app navigation.
- **B5:** Coding Lab keeps history in state and prepends successful attempts immediately; Vitest and Playwright assert history appears after Run tests before reload while preserving reload restore/Load attempt guards.
- **S1:** Coding Lab feedback disclosure states code, test results and active Prep Brief context are sent to Google Gemini under AI consent and use the monthly AI budget.
- **S2:** Explicitly deferred in `docs/DECISION_LOG.md` D-079; stale promise removed from `docs/PRODUCT_SPEC.md` and `CAREER_PROFILE_JD_MISMATCH_WARNING` removed from `docs/API_SPEC.md`.
- **S3:** Report score card carries "Scores are practice evidence, not a hiring prediction. Small comparable samples are directional only." and comparable card has the sample caveat.
- **S4:** Accessible "Challenge navigation" jump links added for all Coding Lab challenges, with `/coding` added to the UI screenshot harness.
- **S5:** Resume list derives status through `analysisStatusWithConsent` using live bootstrap consent state.
- **Minors:** Developer Profile uses "Mid-level"; dashboard budget card labels `₱0 of ... spent this month`; delete-all busy confirm keeps focus via `aria-disabled`/pointer-events instead of `disabled`.

### Round 2 re-audit result - PASS, 9.53/10

Weighted subscores: technical recruiting realism 9.55; proctoring/exam-integrity and trust cues 9.65; WCAG 2.2 AA accessibility 9.50; responsive behavior 9.45; clarity and copy 9.55; visual hierarchy and craft 9.60; consistency 9.45; feedback/error/empty/loading states 9.50; critical-flow usability 9.50.

The reviewer verified all five blockers resolved with source, test and screenshot evidence, verified S1/S3/S4/S5 and M1/M2/M4 fixed and accepted S2's explicit D-079 deferral. No blockers remained. Non-blocking residual notes for optional follow-up: Coding Lab jump anchors could add `scroll-mt-*` under the sticky header; loading a just-finished attempt after getting feedback should keep the feedback on the history row; lazy-mount/collapse non-active editors would reduce low-end mobile cost; audit screenshots could be captured against a production build/disable dev indicators and include detail/report/practice surfaces.

**Final independent score: 9.53 / 10 (PASS, target >= 9.5/10).**
