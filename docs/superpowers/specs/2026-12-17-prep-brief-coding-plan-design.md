# Gap-Driven Prep Brief Coding Plan and Latest Attempt Status

**Aligned-to:** _pending_

**Tier:** Full · **Status:** approved · **Branch:** phase-4-enhancements (from main)

**Goal:** Turn the Prep Brief's static coding pointer into targeted job-specific preparation: derive up to three role-grounded coding recommendations from the brief's gaps (then requirements), tie each recommendation to the candidate's latest attempt for that profile/challenge, highlight the next challenge that still needs a passing attempt, and link each recommendation directly to its focused Coding Lab card.

Context: `docs/superpowers/specs/2026-12-17-coding-tracks-history-design.md`, `docs/superpowers/specs/2026-12-17-coding-coach-design.md`, `docs/superpowers/specs/2026-12-17-verified-coding-practice-design.md`, `docs/API_SPEC.md`, `docs/DECISION_LOG.md` (D-072, D-073, D-074).

## 1. Requirements

**R1 - Deterministic gap-to-challenge plan.**

Add Application records (in `src/InterviewCoach.Application/PrepBriefs/PrepBriefContracts.cs`):
- `PrepBriefCodingAttemptView(Guid Id, string Status, int PassedTests, int TotalTests, DateTimeOffset CreatedAt)`
- `PrepBriefCodingRecommendationView(string ChallengeKey, string ChallengeTitle, string Language, string Difficulty, string? GapTitle, string Reason, PrepBriefCodingAttemptView? LatestAttempt)`

Extend `PrepBriefView` with final positional parameter `IReadOnlyList<PrepBriefCodingRecommendationView> RecommendedCodingChallenges` after `RecommendedCodingChallengeKey` (additive JSON field `recommendedCodingChallenges`).

Add pure static `PrepBriefCodingPlan.Build(string careerProfileKey, PrepBriefContent content)` in `src/InterviewCoach.Application/PrepBriefs/PrepBriefCodingPlan.cs` returning recommendations with `LatestAttempt = null`. It considers only `CodingChallengeCatalog.PublicViews` where `CareerProfileKey == careerProfileKey`, in existing public order (career profile key then challenge key): AI Engineer `cosine-similarity`, `merge-intervals`, `token-f1`, `top-k-tokens`; .NET Backend Engineer `chunk-by-size`, `distinct-in-order`, `paginate-window`, `retry-delays`.

Normalization (used for every source before matching): build the raw text, trim it, collapse internal runs of whitespace to one space (split/join on whitespace; punctuation and hyphens stay intact), then `ToLowerInvariant()`. Matching is `normalizedText.Contains(keyword, StringComparison.Ordinal)` with the listed lowercase keywords. Exact topic rules (challenge key -> keywords -> `Reason`):
- `cosine-similarity` (`ai-engineer`): `cosine`, `similarity`, `embedding`, `vector`, `semantic`, `retrieval`, `nearest neighbor` -> `"Practice embedding similarity and vector ranking."`
- `merge-intervals` (`ai-engineer`): `interval`, `overlap`, `merge interval`, `merge-interval`, `calendar` -> `"Practice merging overlapping ranges."`
- `token-f1` (`ai-engineer`): `f1`, `precision`, `metric`, `evaluation`, `benchmark`, `accuracy` -> `"Practice evaluation metrics and token overlap."`
- `top-k-tokens` (`ai-engineer`): `token`, `top-k`, `top k`, `topk`, `frequency`, `word count`, `text processing` -> `"Practice token counting and top-k ranking."`
- `chunk-by-size` (`dotnet-backend-engineer`): `chunk`, `batch`, `partition`, `paging` -> `"Practice chunking and batching values."`
- `distinct-in-order` (`dotnet-backend-engineer`): `dedup`, `duplicate`, `distinct`, `idempot`, `unique` -> `"Practice deduplication and ordering."`
- `paginate-window` (`dotnet-backend-engineer`): `paginat`, `page size`, `page-size`, `offset`, `skip`, `page number` -> `"Practice pagination windows and boundary handling."`
- `retry-delays` (`dotnet-backend-engineer`): `retry`, `backoff`, `back-off`, `delay`, `resilien`, `transient` -> `"Practice retry and backoff schedules."`

Broad words that caused false positives in review (`take`, `limit`, `range`, `merge`, `recall`, `eval`, `schedul`) are deliberately excluded; unit tests cover false-positive phrases such as "Take ownership of retry and backoff", "Emerging evaluation metrics", "A range of improvements", "Limitations of current approach", and "I recall a past project".

Selection algorithm (deterministic):
1. Iterate `content.Gaps` in stored order; for each gap normalize `"{gap.Title} {gap.Why} {gap.Action}"` as defined above.
2. For each source, iterate that profile's catalog challenges in the public order above; skip challenges already selected; the first challenge whose rule has at least one keyword contained in the normalized source is added as a recommendation with `GapTitle = gap.Title`, catalog `ChallengeTitle`/`Language`/`Difficulty`, and the rule `Reason`. Stop at 3 recommendations.
3. If fewer than 3 recommendations were added after all gaps, iterate `content.Requirements` in stored order, normalizing `"{requirement.Requirement} {requirement.Action}"`, and add up to the 3 total with `GapTitle = null` (same first-match/skip-selected rule).
4. If no source matched any challenge, add exactly one fallback recommendation: the first catalog challenge for that profile in public order, with `GapTitle = null` and `Reason = "Start with the first challenge for this role."`. If the profile has no catalog challenges, return an empty list.
5. `RecommendedCodingChallengeKey` becomes the first recommendation's `ChallengeKey` (so it points at a gap-matched challenge when one exists; fallback keeps previous values `chunk-by-size` for .NET Backend Engineer and `cosine-similarity` for AI Engineer when nothing matches), or null when recommendations are empty. No matching result is stored; the plan is recomputed on read and does not change the AI prompt, input hash or `prep-brief-4`.

Rule completeness is required: every one of the 8 catalog challenge keys has a topic rule with its matching profile and non-empty keywords/reason.

**R2 - Latest attempt enrichment and Prep Brief view.**

In `PrepBriefService.ViewAsync`, after building recommendations for the brief's resolved `CareerProfileKey` (empty string when profile is missing), enrich each recommendation's `LatestAttempt` from `coding_attempts`:
- Filter exact `CareerProfileKey == brief profile key` and exact `ChallengeKey == recommendation.ChallengeKey`; order `CreatedAt` descending then `Id` descending; take only the first row; project `PrepBriefCodingAttemptView(Id, Status, PassedTests, TotalTests, CreatedAt)`.
- Bounded per-recommendation lookup (at most 3 recommendations, so at most 3 read queries); no code, result JSON, errors or feedback are read or returned; no writes, no AI call, no budget ledger row.
- Missing attempts yield `LatestAttempt = null`. Attempts for another profile or challenge are excluded. Additive only: `POST /prep-briefs`, `GET /prep-briefs/{id}` and nested `GET /job-descriptions/{id}/prep-brief` all return the same view with `recommendedCodingChallengeKey` and `recommendedCodingChallenges`; prompt version `prep-brief-4`, prompt content, input hash and AI consent behavior remain unchanged.

**R3 - Prep Brief UI targeted coding practice.**

Extend `web/src/lib/prep-briefs/types.ts` with `PrepBriefCodingAttempt`, `PrepBriefCodingRecommendation` and `PrepBriefView.recommendedCodingChallenges` matching R1/R2. In `PrepBriefPanel`, after Study actions and before the bottom practice links, render a section only when `brief.recommendedCodingChallenges.length > 0`:
- Heading `<h3>` text `Targeted coding practice`.
- `<ul aria-label="Targeted coding practice">` with each recommendation as an `<li>` showing:
  - challenge title (`item.challengeTitle`);
  - separate text labels for language and difficulty: language mapping `"python"` -> `Python`, `"csharp"` -> `C#`, anything else -> `Unknown`; difficulty mapping `"easy"` -> `Easy`, `"medium"` -> `Medium`, anything else -> `Unknown`;
  - when `item.gapTitle` is non-null: `For gap: {item.gapTitle}`;
  - `item.reason`;
  - latest attempt line: when `latestAttempt` is null show `Not attempted yet`; otherwise show `Latest attempt: {summary}` using a shared `codingStatusSummary(status, passed, total)` helper (`web/src/lib/coding/status.ts`) used by both CodingLab and PrepBriefPanel so the wording cannot drift (`All tests passed.`, `{passed} of {total} tests passed.`, `Compilation failed.`, `Runtime error.`, `Timed out.`, or `Tests finished.`);
  - a `Next action` badge on the first recommendation in list order whose `latestAttempt` is null or whose `latestAttempt.status !== "passed"`; omit the badge when every listed recommendation has a passed latest attempt;
  - a link with href `/coding?challenge=${encodeURIComponent(item.challengeKey)}#challenge-${item.challengeKey}`, visible text `Practice this challenge`, and accessible name `Practice this challenge: {item.challengeTitle}` (same link styling as the existing links).
- Existing `Practice coding for this role` link continues to use `brief.recommendedCodingChallengeKey` (which now follows the first recommendation), stays omitted when null; the section wrapper and any horizontal metadata/link rows use `min-w-0` and `flex-wrap` (no fixed widths) so layout stays within 320px with Stagecraft tokens; a web test asserts these wrap-safe classes on the rendered section/item.

**R4 - Documentation and gates.**

Update `docs/API_SPEC.md` Prep Brief view with `recommendedCodingChallenges` shape, gap/requirement keyword rules, fallback, latest-attempt enrichment (read-only, no code), and that `recommendedCodingChallengeKey` now equals the first recommendation key; keep `prep-brief-4`/hash unchanged. Append `docs/DECISION_LOG.md` D-075 recording deterministic gap-to-challenge plan, fallback, key derivation, latest attempt summaries, the `Targeted coding practice` panel section with latest status and one `Next action` badge, and no prompt/consent/schema change. Update `docs/PRODUCT_SPEC.md` and `docs/ROADMAP.md` wording for gap-driven coding plans; keep single `GLOSSARY.md` entries and update the Prep Brief definition to end `likely interview questions, study actions, and targeted coding practice.` (no new term). Update web fixtures for `PrepBriefView.recommendedCodingChallenges`; add unit, integration and web tests. Full gates: `dotnet test`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`; Docker build not run.

## 2. Design

- Mapping is deterministic and server-owned so it is testable, stable and requires no AI/storage migration. Gap text drives targeted recommendations; requirements provide secondary matches; a single fallback preserves the existing role default when there is no signal.
- `RecommendedCodingChallengeKey` derives from the first recommendation, so the existing one-click role link becomes gap-aware while currently generic briefs keep their existing target.
- Latest attempt summaries let the Prep Brief show progress and identify the next coding action without exposing code/results, and each recommendation links to the already focus-highlighted Coding Lab card.
- All enrichment happens on read in `PrepBriefService.ViewAsync`; brief rows, input hash, prompt version and consent stay untouched.

## 3. Decisions

- Use keyword rules over gaps then requirements (not AI/embeddings) for deterministic, testable recommendation. (default)
- Keep `recommendedCodingChallengeKey` as first recommendation key instead of adding a second incompatible field. (default)
- Return latest attempt summary only (id/status/counts/createdAt), not code or result details. (default)
- Render one `Next action` badge for the first recommendation without a passed latest attempt; not multiple next actions. (default)
- No prompt version/hash change, no new table/column/migration, no writes. (default)

## 4. Out of scope

- AI-generated challenge selection, catalog tags/difficulty schema changes, or new challenges beyond eight.
- Passing Prep Brief text into `coding-review-1` or adding JD/resume-aware AI feedback.
- Mock interview code execution or interview Python editor.
- Live in-session Coding Lab history mutation, attempt deletion, comparison/diff views, or Progress/Proficiency writes from coding attempts.
- Runner isolation/memory changes.

## 5. Verification approach

- Unit: `PrepBriefCodingPlan` maps every catalog challenge's representative keyword to the correct key/profile/reason; mixed-case/repeated-whitespace text normalizes (`word   count`, `page  size`); false-positive phrases (`Take ownership of retry and backoff` -> `retry-delays`, `Emerging evaluation metrics` -> `token-f1`, "A range of improvements"/"Limitations of current approach"/"I recall a past project" do not match the excluded broad keywords); gaps take precedence and set `gapTitle`; requirements only fill remaining slots with null `gapTitle`; dedupe and max 3; AI profile never recommends C# challenge and vice versa; no match falls back to first profile challenge with fallback reason/null gap; unknown profile returns empty; every catalog challenge key has a rule.
- Integration: Prep Brief POST/by-id/nested include `recommendedCodingChallenges`; gap-driven order/reason/gapTitle and key equals first recommendation; requirement fallback; latestAttempt enrichment picks newest by `created_at` desc/id desc, ignores other profile attempts, null when unattempted, excludes code/result/errors/feedback; passed/failed/compile/runtime/timeout statuses round-trip; temp unknown-profile brief returns null key and empty list; fallback brief keeps old key values; prompt version stays `prep-brief-4` and prompt/hash unchanged; no ledger/Interview/Progress writes.
- Web: shared `codingStatusSummary` wording helper used by CodingLab and panel; panel renders section only when recommendations exist/omits when empty; heading/list; title, language/difficulty separate labels including unknown fallback, gap line, reason, latest status lines for passed/failed/missing, single `Next action` badge only on first non-passed-latest item (and omitted when all passed), per-recommendation href/accessible link name `Practice this challenge: {title}`, existing role link follows recommended key and remains omitted when null; existing fixtures/tests updated; 320px wrap-safe classes (`min-w-0`, `flex-wrap`) asserted.
- Gates: `dotnet test`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`; Docker build not run.
