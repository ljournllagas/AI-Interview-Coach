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
