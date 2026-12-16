# Role-Grounded Coding Tracks, Attempt History and Prep Brief Launch Implementation Plan

**Aligned-to:** _pending_

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first - it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Expand Coding Lab to 8 role-grounded challenges with difficulty, add persisted attempt history/reload/restore, and link Prep Briefs directly to the role's coding challenge.

**Architecture:** `CodingChallenge`/view gain `difficulty`; catalog adds 2 C# and 2 Python medium challenges with exact harness/reference contracts. `GET /coding-attempts/history?challengeKey=` returns latest 10 history views (all attempt view fields + code). Prep Brief view additive `RecommendedCodingChallengeKey`. Coding page loads per-challenge history server-side; CodingLab seeds drafts/results from history, renders 10-row history with guarded Load attempt, highlights `?challenge=` focus. Panel renders practice coding link.

**Tech Stack:** .NET 10 Minimal APIs, EF Core 10 + Npgsql, xUnit v3 + Testcontainers, Next.js App Router, TypeScript, React Testing Library + Vitest, Monaco.

**Spec:** `docs/superpowers/specs/2026-12-17-coding-tracks-history-design.md`
**Branch:** phase-4-enhancements (from main) - final review MERGE_BASE: `git merge-base main HEAD` (if `origin/main` exists and `main` is behind it, use `origin/main`).

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says - append or strike, confirmed with the user - and commit as `spec(coding-tracks): rulings reconciled - <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with full "Rulings I made" list in commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- No AI attribution/tool names in commits/code/comments; no workflow/plan/AC references in code/comments/test names; imperative commit subjects <=72 chars; never push/deploy. Test commands: `dotnet test`; from `web/`: `npx vitest run <paths>`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build` (no `--nologo` for xUnit v3).
- Catalog (R1): add `string Difficulty` to `CodingChallenge` and `CodingChallengeView` (JSON `difficulty`), values `easy|medium`. Existing four challenges become `easy`; add:
  - `paginate-window` csharp `dotnet-backend-engineer` `.NET Backend Engineer` medium, entry `Solution.Paginate(int totalItems, int page, int pageSize)`, title "Paginate a result window", description explaining validation/tuple; validation: totalItems<0 || page<1 || pageSize<1 -> ArgumentOutOfRangeException; long skipLong=(long)(page-1)*pageSize; long takeLong=Math.Min((long)pageSize, Math.Max(0L,(long)totalItems-skipLong)); return ((int)Math.Min(skipLong,int.MaxValue),(int)takeLong). Harness TestNames exactly 4: ["first page", "last partial page", "page past end returns take 0", "invalid arguments are rejected"]; third test also asserts huge page page=int.MaxValue, pageSize=int.MaxValue gives Skip=int.MaxValue, Take=0. Starter contains `class Solution` and signature. Reference implements contract.
  - `retry-delays` csharp `dotnet-backend-engineer` `.NET Backend Engineer` medium, entry `Solution.RetryDelays(int attempts, int baseDelayMs, int maxDelayMs)`, title "Retry delay schedule", validation first: baseDelayMs<=0 || maxDelayMs<baseDelayMs -> ArgumentException; then attempts<=0 -> Array.Empty<int>(); long delay=baseDelayMs; loop i=0..attempts-1: result[i]=(int)Math.Min(delay,maxDelayMs); delay=Math.Min(delay*2,maxDelayMs); returns int[]. Harness TestNames exactly 4: ["no attempts returns empty", "exponential delays grow", "delays are capped", "invalid delays are rejected"]; cap test uses attempts=64, base=1000, max=1_000_000 asserting 64 items and last cap 1_000_000. Starter contains class+signature.
  - `cosine-similarity` python `ai-engineer` `AI Engineer` medium, entry `cosine_similarity(a, b)` title "Cosine similarity"; precedence: both empty -> 0.0; len mismatch -> ValueError; either norm zero -> ValueError; else dot/(norm(a)*norm(b)). Harness TestNames exactly 4: ["identical vectors", "orthogonal and opposite vectors", "both empty returns zero", "invalid vectors raise"]; last checks [] vs [1] raises ValueError and zero vector raises. Starter `def cosine_similarity(a, b):`.
  - `token-f1` python `ai-engineer` `AI Engineer` medium, entry `token_f1(prediction, reference)` title "Token F1 score"; lowercase split() tokens (no regex); Counter overlap; if either empty or overlap==0 return 0.0; else p=overlap/len(pred), r=overlap/len(ref), f1=2pr/(p+r). Harness TestNames exactly 4: ["identical tokens", "partial overlap", "disjoint or empty returns zero", "repeated tokens use multiset overlap"]; approx 1e-9. Starter `def token_f1(prediction, reference):`.
  - `ValidateCatalog`: 8 unique challenges, 4 per profile, all difficulty in easy/medium, each 4 test names, non-empty starter/source/reference. PublicViews order stays careerProfileKey then key; difficulty included in view. No schema/API changes for challenges beyond difficulty.
- History API (R2): `CodingAttemptHistoryView(Guid Id, string ChallengeKey, string ChallengeTitle, string Language, string CareerProfileKey, string Status, int PassedTests, int TotalTests, IReadOnlyList<CodeTestResult> Tests, string? CompileError, string? RuntimeError, bool TimedOut, DateTimeOffset CreatedAt, CodingAttemptPreviousView? PreviousAttempt, CodingFeedbackView? Feedback, string Code)` in Application/Coding/CodingAttemptContracts.cs. Endpoint `GET /api/v1/coding-attempts/history` with query `string? challengeKey` (missing -> null), auth only, registered before/alongside `GET /{id:guid}` in CodingEndpoints. Validation order: trimmed challengeKey blank/missing -> 400 validation field `challengeKey` "Choose a coding challenge."; unknown -> 404 `CODING_CHALLENGE_NOT_FOUND` "Coding challenge not found.". Query latest 10 rows where `ChallengeKey == challenge.Key && CareerProfileKey == challenge.CareerProfileKey` ordered `CreatedAt desc, Id desc` (AsNoTracking). Build history views from the single ordered list: title catalog fallback key; parse result tolerantly; feedback freshly parsed per row tolerantly (malformed/wrong shape -> null via existing shape guard); include trimmed stored Code; previousAttempt computed from returned ordered rows (no per-row queries): if count >=2, index 0 -> row 1 summary (id/status/passed/total/createdAt), index >=1 -> row 0 summary; if count ==1 -> null; ensure this equals GET-by-id semantics for each returned row (tests assert). Existing POST/GET-by-id views continue to exclude code and unchanged.
- Prep Brief recommendation (R2): `PrepBriefView` (Application/PrepBriefs/PrepBriefContracts.cs) gains final positional parameter `string? RecommendedCodingChallengeKey`; `PrepBriefService.ViewAsync` resolves profile key (`profile?.ProfileKey ?? string.Empty`) and sets recommendation = first `CodingChallengeCatalog.PublicViews` with `CareerProfileKey == profileKey` (using catalog public order) else null; append as last constructor arg. No prompt/hash/version change (stays `prep-brief-4`). API JSON additive field camelCase `recommendedCodingChallengeKey`. Existing PrepBrief integration tests deserialize property names; add assertions; update any C# constructions of PrepBriefView (search repo).
- Web types/Coding Lab (R3): `web/src/lib/coding/types.ts`: `CodingChallenge.difficulty: "easy" | "medium"`; add `CodingAttemptHistoryView` = all `CodingAttemptView` fields + `code: string`. Server page `web/src/app/(app)/coding/page.tsx`: signature `export default async function CodingPage(props?: { searchParams?: Promise<{ challenge?: string | string[] }> })`; `const requested = (await props?.searchParams)?.challenge; const focusChallengeKey = typeof requested === "string" ? requested : null;` after fetching challenges (serverApiJson challenges), fetch history per challenge via `Promise.all(challenges.map(async c => [c.key, await serverApiJson<CodingAttemptHistoryView[]>(`/api/v1/coding-attempts/history?challengeKey=${encodeURIComponent(c.key)}`).catch(() => [])] as const))`; pass `initialHistory={Object.fromEntries(...)}` and `focusChallengeKey` to CodingLab. Page error handling remains Unauthorized redirect `/signin?returnUrl=%2Fcoding`, NotReady ConnectingShell, other throw.
- CodingLab props `{ challenges, initialHistory?, focusChallengeKey? }`. Initial state: drafts `Object.fromEntries(challenges.map(c => { const rows = initialHistory?.[c.key] ?? []; return [c.key, rows[0]?.code ?? c.starterCode]; }))`; results `Object.fromEntries(challenges.filter(c => rows[0]).map(c => [c.key, toAttemptView(rows[0])]))` where `toAttemptView` maps history fields to `CodingAttemptView` (drops code). Card `id={`challenge-${key}`}`, `className={focusChallengeKey === key ? "ring-2 ring-focus-ring" : undefined}`; difficulty label `Easy`/`Medium` shown; history section sibling after result/feedback when `initialHistory?.[key]?.length` > 0: heading `Attempt history`, `<ul aria-label={`Attempt history for ${title}`}>` up to 10 rows newest first; each row shows status summary (`statusSummary`) + `<time dateTime={item.createdAt}>{formatManilaDate(item.createdAt)}</time>` + Button visible `Load attempt`, accessible name `Load attempt ${index + 1} for ${title}`, disabled while `runningKey !== null || feedbackKey !== null`; handler begins `if (runningRef.current || feedbackRef.current) return;`, sets draft=item.code, results[challenge.key]=toAttemptView(item), clears errors and consentErrors for challenge. In-session runs/feedback do not mutate history list until reload. `run()` also clears `consentErrors[challenge.key]` at start so privacy link only current CONSENT_REQUIRED.
- Prep Brief panel (R4): `web/src/lib/prep-briefs/types.ts` `PrepBriefView` add `recommendedCodingChallengeKey: string | null`; `PrepBriefPanel` renders when non-null `<Link href={`/coding?challenge=${encodeURIComponent(key)}#challenge-${key}`}>Practice coding for this role</Link>` alongside `Start an interview for this role` (same link styling).
- Docs (R5): API_SPEC update challenge count/difficulty/new challenges, history route/validation/view/code/feedback/previousAttempt, Prep Brief view recommended field; DECISION_LOG append D-074; PRODUCT_SPEC lines 49/179 and ROADMAP 70/73 role-grounded tracks/history; GLOSSARY keep single entries (no new term required). No schema version change.
- Test commands/fixtures: positional CodingChallenge/CodingChallengeView constructors updated with difficulty in `CodingChallengeCatalogTests`, `CodingRunnerTests`, web coding-lab tests; catalog assertions updated 8 challenges/order 4 per profile/difficulty; PrepBriefView fixtures in `prep-brief-panel.test.tsx`/`job-description-detail*`? (search) add `recommendedCodingChallengeKey`. Coding page tests pass `searchParams: Promise.resolve(...)` and mock history server calls; existing tests expecting one server call updated to per-challenge history.

## Review Focus

1. Challenge harness edge contracts and all 8 reference solutions pass real runner.
2. History order/limit/filter/previousAttempt exact semantics and code inclusion only in history.
3. Coding page async searchParams/history failure tolerance; CodingLab initial state, Load attempt guards/clears, focus ring, stale consent link.
4. Prep Brief recommendation/link conditional.

---

### Task 1: Expanded role-grounded challenge catalog and difficulty

**Covers:** R1

**Files:**
- Modify: `src/InterviewCoach.Application/Coding/CodingContracts.cs` (add Difficulty to CodingChallenge & CodingChallengeView)
- Modify: `src/InterviewCoach.Application/Coding/CodingChallengeCatalog.cs` (add difficulty arguments to existing 4; add 4 new entries with harnesses/references exact Global Constraints; ValidateCatalog 8/4-per-profile/difficulty)
- Update tests/fixtures: `tests/InterviewCoach.UnitTests/Coding/CodingChallengeCatalogTests.cs`, `CodingRunnerTests.cs`

**Interfaces:** exact Global Constraints records/harnesses/entry points/test names/validation order.

- [ ] **Step 1: Write failing tests:** catalog 8 challenges ordered by profile then key (AI Engineer first: cosine-similarity, merge-intervals, token-f1, top-k-tokens; .NET Backend Engineer: chunk-by-size, distinct-in-order, paginate-window, retry-delays), 4 per profile, difficulty values/medium new/easy old, public view includes difficulty/omits hidden, ValidateCatalog enforces 8/4/valid difficulty/4 tests; starter contains required signatures; real-runner Theory executes reference solution for all 8 challenges (C# paginate/retry plus Python cosine/token-f1 edge cases including huge page saturation, 64-attempt retry cap, cosine precedence, token F1 overlap==0/disjoint no ZeroDivisionError).
- [ ] **Step 2: Implement** contracts/catalog entries/harnesses/reference solutions/ValidateCatalog.
- [ ] **Step 3: Run:** `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~CodingChallengeCatalogTests|FullyQualifiedName~CodingRunnerTests"`.
- [ ] **Step 4: Commit:** `git add src tests && git commit -m "feat(coding): add role-grounded coding tracks and difficulty"`.

---

### Task 2: Attempt history endpoint and Prep Brief recommended challenge

**Covers:** R2

**Files:**
- Modify: `src/InterviewCoach.Application/Coding/CodingAttemptContracts.cs` (CodingAttemptHistoryView)
- Modify: `src/InterviewCoach.Infrastructure/Coding/CodingAttemptService.cs` (`ReadHistoryAsync(string? challengeKey, CancellationToken ct)` + View mapping helper)
- Modify: `src/InterviewCoach.Api/Endpoints/CodingEndpoints.cs` (GET `/history`)
- Modify: `src/InterviewCoach.Application/PrepBriefs/PrepBriefContracts.cs`, `src/InterviewCoach.Infrastructure/PrepBriefs/PrepBriefService.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Coding/CodingAttemptTests.cs`, `tests/InterviewCoach.IntegrationTests/PrepBriefs/PrepBriefTests.cs` (and update PrepBrief fixtures in unit tests if constructing view)
- Web fixtures affected later Task 3.

**Interfaces:** per Global Constraints; `ReadHistoryAsync` returns `DocumentOutcome<IReadOnlyList<CodingAttemptHistoryView>>` (query history rows once; BuildHistoryViews ordered list; previousAttempt computed from returned list; `GET /history` maps `Results.Ok(list)`). PrepBrief view field last.

- [ ] **Step 1: Write failing integration tests:** history auth 401 anon; blank/missing 400 validation; unknown 404; seed 12 attempts across two challenges/profiles with fixed timestamps/ids + feedback valid/malformed; GET history returns 10 newest for exact challenge+profile ordered created_at desc/id desc; code included trimmed; feedback parsed/null; previousAttempt exact values (newest -> second row, others -> newest row, single row -> null) and matches GET-by-id for sample rows; POST/GET-by-id views still exclude code; PrepBrief generate view recommended key for dotnet-backend-engineer = chunk-by-size (first ordered) and ai-engineer = cosine-similarity; unknown/retired profile? (retired still resolves profile key; test null only if no catalog challenge for profile key via temp profile row brief — or unit-level service? add integration temp profile brief no challenge -> null); prompt version stays prep-brief-4 and hash unchanged.
- [ ] **Step 2: Implement** contracts/service/endpoint/PrepBrief field+ViewAsync.
- [ ] **Step 3: Run:** `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~PrepBriefPromptsTests"` + `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~CodingAttemptTests|FullyQualifiedName~PrepBriefTests"`.
- [ ] **Step 4: Commit:** `git add src tests && git commit -m "feat(coding): add attempt history and brief challenge link"`.

---

### Task 3: Coding Lab history/reload/focus, Prep Brief link and docs

**Covers:** R3, R4, R5

**Files:**
- Modify: `web/src/lib/coding/types.ts`, `web/src/components/coding/coding-lab.tsx`, `web/src/app/(app)/coding/page.tsx`, tests `web/src/components/coding/coding-lab.test.tsx`, `web/src/app/(app)/coding/coding-page.test.tsx`
- Modify: `web/src/lib/prep-briefs/types.ts`, `web/src/components/prep-briefs/prep-brief-panel.tsx`, tests `web/src/components/prep-briefs/prep-brief-panel.test.tsx` (+ any other PrepBriefView fixtures `rg -l "jobDescriptionVersionId" web/src | ...` ensure recommended field added)
- Docs: `docs/API_SPEC.md`, `docs/DECISION_LOG.md` (D-074), `docs/PRODUCT_SPEC.md` (49,179), `docs/ROADMAP.md` (70,73), `GLOSSARY.md` verify single entries; `docs/AI_INTEGRATION.md` no prompt change.

**Interfaces:** per Global Constraints; `toAttemptView` helper local/pure; Load attempt button/handler; page async searchParams/history tolerance.

- [ ] **Step 1: Write failing web tests:** CodingLab initial history seeds latest draft/result/feedback (history code not exposed except draft), difficulty labels, history list up to 10 rows newest first with status/time/buttons accessible names, Load attempt restores selected code/result/feedback and clears error/consent link, Load attempt disabled/guarded during run/feedback, focus card id/ring class/no ring for unknown, empty history fallback starter/no result; run clears stale consentErrors; PrepBrief panel renders `Practice coding for this role` link href `/coding?challenge={key}#challenge-{key}` when recommended non-null and omits when null; coding page tests await Promise searchParams (string/array/undefined), load histories per challenge, tolerate history fetch rejection as empty list, pass focus; update existing page/panel/coding-lab fixtures for difficulty/recommended field.
- [ ] **Step 2: Implement** types/CodingLab/page/PrepHref/link + stale consent fix.
- [ ] **Step 3: Update docs** per Global Constraints/R5; verify single GLOSSARY entries, no stale "four challenges" in API_SPEC.
- [ ] **Step 4: Run full gates:** `dotnet test`; `web`: `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`.
- [ ] **Step 5: Commit:** `git add web/src docs GLOSSARY.md && git commit -m "feat(web): add coding tracks history restore and brief link"`.
