# Role-Grounded Coding Tracks, Attempt History and Prep Brief Launch

**Aligned-to:** _pending_

**Tier:** Full · **Status:** draft · **Branch:** phase-4-enhancements (from main)

**Goal:** Deepen verified coding practice into role-grounded tracks and a resumable loop: eight challenges (four per role, easy/medium with role-realistic tasks), persisted attempt history that reloads in Coding Lab with per-attempt restore including code/feedback, and a Prep Brief action that launches the matching coding challenge for the candidate's target role.

Context: `docs/superpowers/specs/2026-12-17-verified-coding-practice-design.md`, `docs/superpowers/specs/2026-12-17-coding-coach-design.md`, `docs/API_SPEC.md`, `docs/DECISION_LOG.md` (D-072, D-073).

## 1. Requirements

**R1 - Expanded role-grounded challenge catalog and difficulty.** Add `Difficulty` (`easy`|`medium`) to `CodingChallenge` and public `CodingChallengeView` (`difficulty` JSON); existing four challenges are `easy`. Add four `medium` challenges (total 8, four per profile) using the existing hidden harness/reference/nonce contract:
- `paginate-window` (C#, `dotnet-backend-engineer`): entry point `Solution.Paginate(int totalItems, int page, int pageSize)` returning `(int Skip, int Take)`. `totalItems < 0`, `page < 1` or `pageSize < 1` throws `ArgumentOutOfRangeException`; `Skip = (page - 1) * pageSize`; `Take = Math.Min(pageSize, Math.Max(0, totalItems - Skip))`. 4 tests: first page, last partial page, page past end returns Take 0, invalid args rejected.
- `retry-delays` (C#, `dotnet-backend-engineer`): `Solution.RetryDelays(int attempts, int baseDelayMs, int maxDelayMs)` returning `int[]` where item i (0-based) is `Math.Min(baseDelayMs * 2^i, maxDelayMs)` (compute with long and clamp to maxDelayMs to avoid overflow); `attempts <= 0` returns `[]`; `baseDelayMs <= 0` or `maxDelayMs < baseDelayMs` throws `ArgumentException`. 4 tests: empty attempts, exponential sequence, cap, invalid args rejected.
- `cosine-similarity` (Python, `ai-engineer`): `cosine_similarity(a, b)` returning float; empty sequences return `0.0`; length mismatch or zero-norm vector raises `ValueError`; dot / (norm(a)*norm(b)). 4 tests (approx 1e-9): identical `[1,0]` -> 1.0, orthogonal/opposite -> 0.0/-1.0, empty -> 0.0, mismatch/zero norm raises ValueError.
- `token-f1` (Python, `ai-engineer`): `token_f1(prediction, reference)` lowercases and splits on whitespace (no regex), uses multiset overlap of tokens (Counter), returns `0.0` when either token list empty, else precision=overlap/len(pred), recall=overlap/len(ref), f1=2pr/(p+r) (float). 4 tests (approx 1e-9): identical, partial multiset, disjoint/empty, repeated-token multiset.
Public view order remains `careerProfileKey` then `key`; `ValidateCatalog` requires 8 unique challenges; tests assert every reference solution passes its harness through the real runner and every starter has class `Solution`/def entry point.

**R2 - Attempt history API and Prep Brief recommended challenge.** Add authenticated `GET /api/v1/coding-attempts/history?challengeKey={key}` returning a bare array of up to 10 latest `CodingAttemptHistoryView` for the challenge's profile (`ChallengeKey == challenge.Key` and `CareerProfileKey == challenge.CareerProfileKey`), ordered `created_at` desc then `id` desc. Validation order: trimmed `challengeKey` blank/missing -> 400 validation `challengeKey` "Choose a coding challenge."; unknown challenge -> 404 `CODING_CHALLENGE_NOT_FOUND` "Coding challenge not found.". `CodingAttemptHistoryView` contains all `CodingAttemptView` fields (`id, challengeKey, challengeTitle, language, careerProfileKey, status, passedTests, totalTests, tests, compileError, runtimeError, timedOut, createdAt, previousAttempt, feedback`) plus `code` (trimmed stored code); feedback parsed tolerantly (malformed -> null) and `previousAttempt` computed relative to each row as in R3 of the verified-coding spec. No new migration/table. Route registered before/alongside `GET /coding-attempts/{id:guid}` without conflict.
Extend `PrepBriefView` (API/application only, additive JSON) with final field `RecommendedCodingChallengeKey` (`string?`): in `PrepBriefService.ViewAsync`, resolve the brief's Career Profile key and choose the first `CodingChallengeCatalog.PublicViews` entry whose `CareerProfileKey` matches, or null when none; no prompt/hash change (`prep-brief-4` unchanged).

**R3 - Coding Lab reloadable history, restore and focus.** Extend client types with `difficulty` on challenge and `CodingAttemptHistoryView` matching R2. Server page `web/src/app/(app)/coding/page.tsx` loads challenges and, for each challenge, `GET /api/v1/coding-attempts/history?challengeKey=...` in parallel; history fetch failures are tolerated as an empty list (page still renders); `searchParams` `?challenge=` (string only) is passed as `focusChallengeKey`; invalid/unknown focus key just highlights nothing. `CodingLab` accepts optional `initialHistory?: Record<string, CodingAttemptHistoryView[]>` and `focusChallengeKey?: string | null`. Initial state per challenge: if history has rows, draft initializes to latest row's `code` and result initializes to that row mapped to `CodingAttemptView` (including persisted feedback); otherwise starter code and no result. Each challenge Card has `id={`challenge-${key}`}`, shows difficulty label (`Easy`/`Medium`), and adds `ring-2 ring-focus-ring` when focused. Render an `Attempt history` section (sibling after result/feedback, only when history rows exist) with heading and list (up to 5 rows, newest first) showing status summary + Manila date and button `Load attempt` with accessible name `Load attempt {index + 1} for {title}`; pressing loads that row's `code` into the draft and maps that row to the current result (including feedback), clearing errors/consentErrors. Also fix stale consent link: `run()` clears `consentErrors[challenge.key]` at start so the `Open Privacy settings` link shows only for a current `CONSENT_REQUIRED` error. Existing run/feedback guards/live regions/drafts behavior remain; no reload of in-flight state.

**R4 - Prep Brief practice launch.** In `PrepBriefPanel`, when `brief.recommendedCodingChallengeKey` is non-null, render a link `Practice coding for this role` to `/coding?challenge={key}#challenge-{key}` alongside `Start an interview for this role`; update `PrepBriefView` client type/tests. Works at 320px/Stagecraft tokens.

**R5 - Documentation and gates.** Update `docs/API_SPEC.md` (8 challenges with difficulty, `GET /coding-attempts/history` route/validation/view/code/feedback/limit, Prep Brief view `recommendedCodingChallengeKey`, existing challenge examples), `docs/DECISION_LOG.md` append D-074 (catalog expansion/difficulty, history endpoint/reload/restore, Prep Brief recommended challenge, stale consent link fix), `docs/PRODUCT_SPEC.md`/`docs/ROADMAP.md` mention role-grounded coding tracks/history (no schema/doc version change except API/spec text), `GLOSSARY.md` keep single Coding Attempt/Coding Feedback/Practice Drill/Prep Brief entries (no new term required). Full gates: `dotnet test`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`; Docker build not run.

## 2. Design

- Catalog stays server-owned; 4 new medium challenges deepen both role tracks without schema changes. Difficulty is metadata used by UI labels.
- History is an additive read endpoint over immutable `coding_attempts` rows; it returns code + feedback for the single signed-in user so Coding Lab reloads latest state and can restore any of the latest 10 attempts, preserving the existing write model (`POST attempt`/`POST feedback`/`GET id` unchanged).
- Prep Brief recommends the first catalog challenge for the brief's Career Profile; the panel links directly to the anchored/highlighted card. No prompt or hash change.

## 3. Decisions

- Add 4 medium challenges (2 per profile) with exact harness contracts rather than external challenge database. (default)
- History read endpoint returns up to 10 attempts with code and feedback; UI restores latest on load and any listed attempt on demand; no new tables/migrations. (default)
- Prep Brief recommendation is first catalog challenge for the profile; link anchors/highlights card; no AI/Prep Brief prompt change. (default)

## 4. Out of scope

- Database/admin authoring of challenges, external challenge content, difficulty filters beyond per-profile/order display, or adaptive challenge selection from feedback.
- Editing/deleting individual attempts, pagination beyond 10, or history across profiles.
- Changes to Prep Brief prompt version/hash or AI consent.
- Interview code execution and runtime/Docker verification.

## 5. Verification approach

- Unit: catalog 8 challenges/4 per profile/difficulty/public order/starter entry points/reference-solution real-runner pass for all 8 (Theory); existing runner tests.
- Integration: history endpoint auth, blank challenge 400, unknown 404, ordering/limit 10/profile+key filtering, previousAttempt per row, feedback parse/tolerant null, code included, views; Prep Brief view recommended key per profile/unknown profile null, prompt version unchanged; existing tests.
- Web: CodingLab initializes latest history draft/result/feedback, renders difficulty and history list, Load attempt restores code/result/feedback and clears errors/consent link, focus id/ring class, tolerates empty history; page loads history per challenge and passes focus query; Prep Brief link href/label; stale consent link cleared on run; existing tests updated for difficulty/history.
- Gates: `dotnet test`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`.
