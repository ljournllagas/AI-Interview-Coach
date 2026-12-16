# Gap-Driven Prep Brief Coding Plan Implementation Plan

**Aligned-to:** _pending_

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first - it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Replace the Prep Brief's static coding pointer with up to three deterministic gap/requirement-driven role-grounded coding recommendations, each enriched with the candidate's latest attempt summary and linked to its focused Coding Lab card.

**Architecture:** Pure Application planner maps `PrepBriefContent` gaps then requirements to profile catalog challenges via normalized keyword rules with a single profile fallback; `RecommendedCodingChallengeKey` becomes the first recommendation's key. `PrepBriefService.ViewAsync` enriches recommendations with bounded latest-attempt summaries from `coding_attempts`. Web panel renders a `Targeted coding practice` section with latest status and one `Next action` badge. No prompt, hash, consent, migration or write changes.

**Tech Stack:** .NET 10 Minimal APIs, EF Core 10 + Npgsql, xUnit v3 + Testcontainers, Next.js App Router, TypeScript, React Testing Library + Vitest, Monaco.

**Spec:** `docs/superpowers/specs/2026-12-17-prep-brief-coding-plan-design.md`
**Branch:** phase-4-enhancements (from main) - final review MERGE_BASE: `git merge-base main HEAD` (if `origin/main` exists and `main` is behind it, use `origin/main`).

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says - append or strike, confirmed with the user - and commit as `spec(coding-plan): rulings reconciled - <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with full "Rulings I made" list in commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- No AI attribution/tool names in commits/code/comments; no workflow/plan/AC references in code/comments/test names; imperative commit subjects <=72 chars; never push/deploy. Test commands: `dotnet test`; from `web/`: `npx vitest run <paths>`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build` (no `--nologo` for xUnit v3).
- Contracts (`src/InterviewCoach.Application/PrepBriefs/PrepBriefContracts.cs`):
  - `public sealed record PrepBriefCodingAttemptView(Guid Id, string Status, int PassedTests, int TotalTests, DateTimeOffset CreatedAt);`
  - `public sealed record PrepBriefCodingRecommendationView(string ChallengeKey, string ChallengeTitle, string Language, string Difficulty, string? GapTitle, string Reason, PrepBriefCodingAttemptView? LatestAttempt);`
  - Append final positional parameter `IReadOnlyList<PrepBriefCodingRecommendationView> RecommendedCodingChallenges` to `PrepBriefView` after `RecommendedCodingChallengeKey`. JSON is camelCase `recommendedCodingChallenges`.
- Planner (`src/InterviewCoach.Application/PrepBriefs/PrepBriefCodingPlan.cs`): `public static IReadOnlyList<PrepBriefCodingRecommendationView> Build(string careerProfileKey, PrepBriefContent content)` returns recommendations with `LatestAttempt = null`. Use only `CodingChallengeCatalog.PublicViews` matching profile, already ordered by profile key then challenge key (AI: `cosine-similarity`, `merge-intervals`, `token-f1`, `top-k-tokens`; .NET: `chunk-by-size`, `distinct-in-order`, `paginate-window`, `retry-delays`).
  - Normalize source text: split on whitespace with `StringSplitOptions.RemoveEmptyEntries`, join with one space, `ToLowerInvariant()` (preserves punctuation/hyphens). Match `normalized.Contains(keyword, StringComparison.Ordinal)` using lowercase keywords.
  - Rules:
    - `cosine-similarity` (`ai-engineer`): `cosine`, `similarity`, `embedding`, `vector`, `semantic`, `retrieval`, `nearest neighbor` -> `"Practice embedding similarity and vector ranking."`
    - `merge-intervals` (`ai-engineer`): `interval`, `overlap`, `merge interval`, `merge-interval`, `calendar` -> `"Practice merging overlapping ranges."`
    - `token-f1` (`ai-engineer`): `f1`, `precision`, `metric`, `evaluation`, `benchmark`, `accuracy` -> `"Practice evaluation metrics and token overlap."`
    - `top-k-tokens` (`ai-engineer`): `token`, `top-k`, `top k`, `topk`, `frequency`, `word count`, `text processing` -> `"Practice token counting and top-k ranking."`
    - `chunk-by-size` (`dotnet-backend-engineer`): `chunk`, `batch`, `partition`, `paging` -> `"Practice chunking and batching values."`
    - `distinct-in-order` (`dotnet-backend-engineer`): `dedup`, `duplicate`, `distinct`, `idempot`, `unique` -> `"Practice deduplication and ordering."`
    - `paginate-window` (`dotnet-backend-engineer`): `paginat`, `page size`, `page-size`, `offset`, `skip`, `page number` -> `"Practice pagination windows and boundary handling."`
    - `retry-delays` (`dotnet-backend-engineer`): `retry`, `backoff`, `back-off`, `delay`, `resilien`, `transient` -> `"Practice retry and backoff schedules."`
    - Deliberately excluded broad words: `take`, `limit`, `range`, `merge`, `recall`, `eval`, `schedul`.
  - Algorithm: (1) gaps in stored order with raw text `"{Title} {Why} {Action}"`; (2) for each source iterate profile views in public order, skip already selected keys, first view whose rule keyword is contained adds recommendation with `GapTitle = gap.Title`, catalog title/language/difficulty and rule reason; stop at 3; (3) if fewer than 3 after gaps, requirements in stored order with raw text `"{Requirement} {Action}"` add up to 3 total with `GapTitle = null`; (4) if none matched, add exactly one fallback using first profile view, `GapTitle = null`, `Reason = "Start with the first challenge for this role."`; if profile has no catalog views return empty list.
  - Every catalog challenge key must have a rule with matching profile.
- View (`PrepBriefService.ViewAsync`):
  - `careerProfileKey = profile?.ProfileKey ?? string.Empty`; `var recommendations = PrepBriefCodingPlan.Build(careerProfileKey, content);`
  - For each recommendation (max 3) query `db.CodingAttempts.AsNoTracking()` where `CareerProfileKey == careerProfileKey && ChallengeKey == rec.ChallengeKey`, order `CreatedAt` desc then `Id` desc, project `PrepBriefCodingAttemptView(row.Id, row.Status, row.PassedTests, row.TotalTests, row.CreatedAt)`, `FirstOrDefaultAsync(ct)`; build `enriched` with `rec with { LatestAttempt = latest }`. At most 3 bounded queries; no code/result/feedback reads; no writes/AI/ledger changes. Missing profile/recommendations => no attempt queries.
  - `recommendedCodingChallengeKey = enriched.Count == 0 ? null : enriched[0].ChallengeKey`; return `PrepBriefView` with `recommendedCodingChallengeKey` and final `enriched`.
  - Keep `prep-brief-4`, `PrepBriefPrompts.UserContent`, input hash, consent behavior unchanged.
- Web shared status helper (`web/src/lib/coding/status.ts`): export `codingStatusSummary(status: string, passed: number, total: number): string` using exact existing CodingLab wording (`passed` -> `"All tests passed."`, `failed` -> `` `${passed} of ${total} tests passed.` ``, `compile_error` -> `"Compilation failed."`, `runtime_error` -> `"Runtime error."`, `timeout` -> `"Timed out."`, default -> `"Tests finished."`). CodingLab and PrepBriefPanel both use it; no wording drift.
- Web types (`web/src/lib/prep-briefs/types.ts`): `PrepBriefCodingAttempt { id: string; status: string; passedTests: number; totalTests: number; createdAt: string }`; `PrepBriefCodingRecommendation { challengeKey: string; challengeTitle: string; language: string; difficulty: string; gapTitle: string | null; reason: string; latestAttempt: PrepBriefCodingAttempt | null }`; `PrepBriefView.recommendedCodingChallenges: PrepBriefCodingRecommendation[]` (default fixture `[]` until new targeted tests override).
- Preview Panel (`web/src/components/prep-briefs/prep-brief-panel.tsx`): after Study actions and before bottom practice links, render only when `brief.recommendedCodingChallenges.length > 0`:
  - Section wrapper/classes include `min-w-0` flex column; `<h3>` `Targeted coding practice`; `<ul aria-label="Targeted coding practice">`; each `<li>` includes `min-w-0` and `flex flex-col gap-2`.
  - Show challenge title, separate text labels for language (`python` -> `Python`, `csharp` -> `C#`, else `Unknown`) and difficulty (`easy` -> `Easy`, `medium` -> `Medium`, else `Unknown`) in a `min-w-0 flex-wrap` metadata row with separator, optional `For gap: {gapTitle}` when non-null, `item.reason`.
  - Latest line: null -> `Not attempted yet`; else `Latest attempt: {codingStatusSummary(latest.status, latest.passedTests, latest.totalTests)}` in a `min-w-0 flex-wrap` latest-status row.
  - `nextActionKey = recommendations.find(item => !item.latestAttempt || item.latestAttempt.status !== "passed")?.challengeKey`; render badge text `Next action` only on that item (single badge; none when all passed).
  - Per-item link row uses `min-w-0 flex-wrap`; link href `/coding?challenge=${encodeURIComponent(item.challengeKey)}#challenge-${item.challengeKey}`, visible text `Practice this challenge`, `aria-label={`Practice this challenge: ${item.challengeTitle}`}`, same link styling; bottom `Practice coding for this role` link row uses `min-w-0 flex-wrap`, continues to use `brief.recommendedCodingChallengeKey` (first recommendation) and stays omitted when null; every horizontal row has `min-w-0 flex-wrap` and no fixed widths.
- Docs (R4): `docs/API_SPEC.md` Prep Brief view: `recommendedCodingChallenges` shape + rules/normalization/fallback/first-key derivation + latest attempt projection/read-only no code; D-075 appended in `DECISION_LOG.md` with deterministic plan, fallback, key derivation, latest summaries, panel section with latest status/one Next action badge, no prompt/hash/consent/schema change, ending `See docs/superpowers/specs/2026-12-17-prep-brief-coding-plan-design.md.`; `docs/PRODUCT_SPEC.md` lines 49 and 179 mention gap-driven targeted coding practice/Prep Brief coding plans; `docs/ROADMAP.md` Later bullet at line 73 includes gap-driven Prep Brief coding plans while line 70 keeps additional advanced tracks; `GLOSSARY.md` single Prep Brief entry ends `likely interview questions, study actions, and targeted coding practice.`

## Review Focus

1. Keyword rules exact/normalized/false-positive tested; gap precedence, requirement fallback, max 3, dedupe, fallback reason, rule coverage.
2. Latest attempt exact profile/challenge ordering/null/≤3 queries/no raw code; recommended key first recommendation; prompt/hash/version unchanged; no writes.
3. Panel section conditional/next action single badge/all passed/unknown labels/shared status helper/accessibility/hrefs/wrap classes.
4. Docs accuracy, fixtures, full gates.

---

### Task 1: Application records, deterministic coding plan and unit tests

**Covers:** R1

**Files:**
- Modify: `src/InterviewCoach.Application/PrepBriefs/PrepBriefContracts.cs` (records + final `RecommendedCodingChallenges` field)
- Add: `src/InterviewCoach.Application/PrepBriefs/PrepBriefCodingPlan.cs`
- Modify: `src/InterviewCoach.Infrastructure/PrepBriefs/PrepBriefService.cs` (append `[]` placeholder after existing `recommendedCodingChallengeKey` in `new PrepBriefView(...)` only so solution compiles; Task 2 wires real recommendations)
- Add: `tests/InterviewCoach.UnitTests/PrepBriefs/PrepBriefCodingPlanTests.cs`

**Interfaces:** exact Global Constraints records, rules, normalization, selection, fallback.

- [ ] **Step 1: Write failing unit tests** in `PrepBriefCodingPlanTests`: profile ordering; table-driven **every listed keyword** from Global Constraints -> expected key/profile/reason/title/language/difficulty with `LatestAttempt = null` (including `nearest neighbor`, `merge interval`/`merge-interval`, `top-k`/`top k`/`topk`, `back-off`, `page size`/`page-size`, `page number`); normalization preserves punctuation/hyphens while collapsing whitespace and lowercasing (`"Merge-Interval"` -> `merge-intervals`, `"Back-Off"` -> `retry-delays`, `"Nearest   Neighbor"` -> `cosine-similarity`, `"Word   Count"` -> `top-k-tokens`, `"Page  Size"` -> `paginate-window`); false positives: gap `"Take ownership of retry and backoff"` -> `retry-delays`, `"Emerging evaluation metrics"` -> `token-f1`, `"A range of improvements"`/`"Limitations of current approach"`/`"I recall a past project"` -> no rule match (fallback first profile challenge with gapTitle null fallback reason); single-match-per-source test (a source containing keywords for two challenges yields only the earlier public-order challenge); gaps precedence and `GapTitle` vs requirement null `GapTitle`; dedupe; max 3; profile isolation (AI keyword never maps C# challenge); no match fallback first profile view with `Reason = "Start with the first challenge for this role."`; unknown profile returns empty; rules cover all 8 catalog keys with matching profiles and non-empty keywords/reason (assert via the full keyword table).
- [ ] **Step 2: Implement** records/field, planner rules/normalization/selection, and temporary `[]` constructor arg in `PrepBriefService.ViewAsync`.
- [ ] **Step 3: Run:** `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~PrepBriefCodingPlanTests|FullyQualifiedName~PrepBriefPromptsTests"`.
- [ ] **Step 4: Commit:** `git add src tests && git commit -m "feat(prep-briefs): add deterministic coding plan mapper"`.

---

### Task 2: Latest attempt enrichment and Prep Brief integration tests

**Covers:** R2

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/PrepBriefs/PrepBriefService.cs` (`ViewAsync` uses `PrepBriefCodingPlan.Build`, bounded latest-attempt lookups, key = first recommendation, final enriched list)
- Test: `tests/InterviewCoach.IntegrationTests/PrepBriefs/PrepBriefTests.cs`

**Interfaces:** per Global Constraints; max 3 queries, exact profile/challenge, newest `CreatedAt desc` then `Id desc`, no code/result/feedback, null when missing, empty recommendations no attempt queries, `RecommendedCodingChallengeKey` = first recommendation key.

- [ ] **Step 1: Write failing integration tests** in `PrepBriefTests`:
  - Existing `Generate_persists_normalized_brief_and_returns_view` asserts fallback `recommendedCodingChallengeKey = "chunk-by-size"` and `recommendedCodingChallenges` single fallback item (gapTitle null, reason `"Start with the first challenge for this role."`, latestAttempt null) at POST/by-id/nested; assert stored `row.PromptVersion == "prep-brief-4"` and `row.InputHash == SHA256(ai.Calls[^1].UserContent)`.
  - Existing `Recommended_coding_challenge_follows_profile_and_is_null_without_track` asserts both profiles fallback item; temp no-track brief returns empty `recommendedCodingChallenges` array and null key; prompt version stays `prep-brief-4`.
  - New gap-driven test using `factory.WithDocumentFakes(ai, new InMemoryDocumentStorage(), recordLedger: true)`: AI response content gaps `"Retry resilience"` (why/action mention backoff/retry), `"Pagination windows"` (action page size), `"Deduplication"` (idempotency/unique), plus a fourth gap to prove max 3; seed attempts: retry-delays dotnet two tied createdAt with low id failed 0/4 and high id passed 4/4, paginate-window dotnet failed 2/4 with secret code/result, distinct-in-order no attempt, decoy retry-delays ai-engineer newer passed 4/4. Assert POST/by-id/nested `recommendedCodingChallengeKey = "retry-delays"`; three recommendations in gap order with gapTitle, reason, catalog title/language/difficulty; latestAttempt exact ids/status/counts/createdAt (tie picks higher id; decoy excluded; missing null); raw response contains no secret code/result and latestAttempt has only id/status/passedTests/totalTests/createdAt properties (no code/compileError/runtimeError/feedback); stored brief `prep-brief-4` with input hash equal to SHA256 of the captured AI user content; after POST snapshot counts of `prep_briefs`, `coding_attempts`, `ai_usage_ledger`, `interviews`, `skill_assessments`, then after by-id and nested GET assert all counts unchanged and `ai.CallCount == 1` (POST recorded exactly one generation ledger row with `recordLedger: true`).
  - New requirement fallback test: AI response for ai-engineer with gap `"Communication"` (no keyword) and requirements `"Embedding similarity"` / action `"Practice vector search"` and `"Evaluation metrics"` / action `"Compare F1"`; assert recommendations `cosine-similarity` then `token-f1` with gapTitle null, reasons, latestAttempt from ai-engineer cosine attempt only, key `cosine-similarity`, no code returned.
  - New table-driven theory `Latest_attempt_statuses_round_trip` for statuses `compile_error` (0/4), `runtime_error` (0/4), `timeout` (0/4): seed one attempt for retry-delays dotnet with fixed id/createdAt/code secret and those counts; AI gap `"Retry resilience"`; assert `recommendedCodingChallenges[0].latestAttempt` has exact status/passed/total/id/createdAt and no code/errors in response.
- [ ] **Step 2: Implement** `ViewAsync` enrichment per Global Constraints.
- [ ] **Step 3: Run:** `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~PrepBriefPromptsTests"` and `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PrepBriefTests"`.
- [ ] **Step 4: Commit:** `git add src tests && git commit -m "feat(prep-briefs): enrich coding plan with latest attempts"`.

---

### Task 3: Prep Brief targeted coding UI, shared status helper, docs and full gates

**Covers:** R3, R4

**Files:**
- Add: `web/src/lib/coding/status.ts`, `web/src/lib/coding/status.test.ts`
- Modify: `web/src/components/coding/coding-lab.tsx` (import shared helper; remove local `statusSummary`)
- Modify: `web/src/lib/prep-briefs/types.ts`, `web/src/components/prep-briefs/prep-brief-panel.tsx`
- Modify/Add tests: `web/src/components/prep-briefs/prep-brief-panel.test.tsx`
- Docs: `docs/API_SPEC.md`, `docs/DECISION_LOG.md` (D-075), `docs/PRODUCT_SPEC.md`, `docs/ROADMAP.md`, `GLOSSARY.md`

**Interfaces:** per Global Constraints; `codingStatusSummary`; panel section/next-action/badges/links.

- [ ] **Step 1: Write failing web tests:** `status.test.ts` covers all six status summaries; `prep-brief-panel.test.tsx` fixture adds `recommendedCodingChallenges: []` and existing tests still pass; new targeted test with three recommendations (passed retry-delays gap, failed paginate-window gap, unattempted distinct-in-order null gap) asserts heading `Targeted coding practice`, list aria-label, 3 items, separate `C#`/`Medium`/`Easy` labels, two `For gap:` lines, reasons, `Latest attempt: All tests passed.` / `Latest attempt: 2 of 4 tests passed.` / `Not attempted yet`, exactly one `Next action` badge on failed item, per-item links href + accessible name `Practice this challenge: {title}`, role link `Practice coding for this role` href `/coding?challenge=retry-delays#challenge-retry-delays`, and asserts both `min-w-0` and `flex-wrap` on every horizontal row (section/list item, metadata row, latest-status row, per-item link row, bottom practice-link row) with no fixed widths; separate tests all-passed omits Next action, empty recommendations omits section, unknown language/difficulty render `Unknown`, role link omitted when key null.
- [ ] **Step 2: Implement** shared helper + CodingLab refactor, types, panel section per Global Constraints. Update existing web fixtures to include `recommendedCodingChallenges: []`.
- [ ] **Step 3: Update docs** per R4/Global Constraints; verify API_SPEC view no longer calls recommended key a static first PublicViews entry; verify GLOSSARY single Prep Brief entry with new ending.
- [ ] **Step 4: Run full gates:** `dotnet test`; `web/`: `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`.
- [ ] **Step 5: Commit:** `git add web/src docs GLOSSARY.md && git commit -m "feat(web): add targeted coding practice to prep briefs"`.
