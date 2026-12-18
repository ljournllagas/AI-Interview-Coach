# Role-Grounded Coding Lab Depth

**Aligned-to:** _pending_

**Tier:** Full · **Status:** draft · **Branch:** phase-6-career-profile-learning (from main)

**Goal:** Expand the Coding Lab from 17 to 31 role-grounded challenges so every technical profile has at least three hands-on tasks, `.NET Backend Engineer` and `AI Engineer` gain hard and role-specific depth, and all new challenges are reachable from Prep Brief coding recommendations.

## 1. Requirements

**R1 - Expand catalog to 31 challenges.** Add 14 challenges (each with public metadata, starter code, 4-test hidden harness, non-empty reference solution, and no hidden-field leakage) to `CodingChallengeCatalog`:
- `.NET Backend Engineer` (csharp) +2 -> 8 total: `keyset-page-filter` (medium), `outbox-dispatch-plan` (hard).
- `AI Engineer` (python) +2 -> 8 total: `eval-pass-at-k` (hard), `tool-loop-budget` (medium).
- `Cloud & Solutions Architect` (python) +2 -> 3 total: `select-standby-region` (medium), `untagged-resources` (medium).
- `Data Engineer` (python) +2 -> 3 total: `schema-drift-fields` (medium), `upsert-latest-rows` (medium).
- `ML & AI Platform Engineer` (python) +2 -> 3 total: `probability-log-loss` (medium), `prune-stale-versions` (medium).
- `Platform & Site Reliability Engineer` (python) +2 -> 3 total: `rollout-canary-decision` (medium), `slo-window-burn` (medium).
- `Security Engineer` (python) +2 -> 3 total: `required-scope-gaps` (easy), `rotate-due-keys` (medium).
- Engineering Manager stays without a coding challenge.

Exact public contracts (starter signature and description must state the same validation/behavior; harness test names are the 4 required harness names):
1. `keyset-page-filter` — `Solution.KeysetPage(int[] ids, int[] createdAtMs, int afterCreatedAtMs, int afterId, int pageSize)`: null arrays throw `ArgumentNullException`, different lengths throw `ArgumentException`, `pageSize < 1` throws `ArgumentOutOfRangeException`; return ids strictly after `(afterCreatedAtMs, afterId)` under `(createdAtMs, id)` ascending order, limited to `pageSize`. Tests: `empty input`, `orders by timestamp then id`, `starts strictly after cursor`, `rejects invalid arguments`.
2. `outbox-dispatch-plan` — `Solution.OutboxBatch(int[] ids, int[] attempts, int[] visibleAtMs, int nowMs, int maxBatch, int maxAttempts)`: null arrays `ArgumentNullException`, length mismatch `ArgumentException`, `nowMs < 0`, `maxBatch < 1` or `maxAttempts < 1` `ArgumentOutOfRangeException`; eligible rows have `attempts < maxAttempts` and `visibleAtMs <= nowMs`; return at most `maxBatch` eligible ids ordered by `visibleAtMs` then `id` ascending. Tests: `empty input returns empty`, `filters invisible and exhausted`, `orders by visibility then id and limits batch`, `rejects invalid arguments`.
3. `eval-pass-at-k` — `pass_at_k(problems, k)`: raise `ValueError` when `k < 1`, `problems` is None/empty, or any problem's sample list is None/empty; each problem has `n` boolean samples with `c` passing; per-problem score is `1 - comb(n-c, k)/comb(n, k)` when `n >= k`, else `1.0` if `c > 0` else `0.0`; return the mean over problems as float. Tests: `invalid inputs raise`, `single problem exact estimate`, `averages across problems`, `handles fewer samples than k`.
4. `tool-loop-budget` — `plan_tool_loop(requests, allowed_tools, max_calls)`: raise `ValueError` when `requests` or `allowed_tools` is None, `max_calls < 1`, or any request is not a non-empty string; iterate requests tracking executed calls, returning `("blocked", request, index)` for a request outside `allowed_tools`, else `("limit", request, index)` when executed calls already equal `max_calls`, else count it; after all requests return `("complete", "", len(requests))`. Tests: `rejects invalid inputs`, `completes allowed requests`, `blocks disallowed tool`, `enforces call budget`.
5. `select-standby-region` — `select_standby_region(regions, max_lag_seconds)`: raise `ValueError` when `regions` or `max_lag_seconds` is None, `max_lag_seconds < 0`, or any entry is not `(name, healthy, lag_seconds)` with non-empty string name, bool healthy and non-negative int lag; return first healthy region with `lag_seconds <= max_lag_seconds` in input order, or raise `LookupError` when none qualifies. Tests: `rejects invalid inputs`, `picks first healthy within lag`, `skips unhealthy and lagging`, `raises when none qualify`.
6. `untagged-resources` — `untagged_resources(resources, required_tags)`: raise `ValueError` when either is None or any resource is not `(resource_id, tags)` with non-empty string id and iterable tags of strings; return sorted resource ids missing at least one required tag (empty requirements returns `[]`). Tests: `rejects invalid inputs`, `empty requirements returns empty`, `finds resources missing any required tag`, `result sorted by resource id`.
7. `schema-drift-fields` — `schema_drift_fields(expected, actual)`: raise `ValueError` when either is None or any field is not a non-empty string after strip; normalize fields by `strip().lower()`, compare as sets, and return `(missing, unexpected)` sorted unique lists. Tests: `rejects invalid inputs`, `identical schemas have no drift`, `reports missing and unexpected fields`, `deduplicates fields`.
8. `upsert-latest-rows` — `upsert_latest_rows(rows)`: raise `ValueError` when rows is None or any row is not `(key, updated_at, value)` with non-empty string key, int `updated_at` and string value; empty returns `[]`; for each key keep the highest `updated_at`, ties keep the later input row; return `(key, value)` pairs sorted by key ascending. Tests: `rejects invalid inputs`, `empty input returns empty`, `keeps latest update per key`, `tie keeps later row`.
9. `probability-log-loss` — `log_loss(probabilities, labels, epsilon=1e-12)`: raise `ValueError` when inputs are None, lengths differ, any probability is outside `[0, 1]`, any label is not `0`/`1`, or epsilon is not in `(0, 1)`; empty returns `0.0`; clamp probabilities to `[epsilon, 1-epsilon]` and return mean binary log loss as float. Tests: `rejects invalid inputs`, `empty inputs return zero`, `perfect predictions have tiny loss`, `confident wrong prediction costs more`.
10. `prune-stale-versions` — `prune_stale_versions(versions, keep_latest)`: raise `ValueError` when versions is None, `keep_latest < 0`, or any entry is not `(name, created_at, is_production)` with non-empty string name, int `created_at` and bool `is_production`; keep every production version plus the `keep_latest` newest non-production versions by `created_at` descending (ties by name ascending); return kept names sorted ascending. Tests: `rejects invalid inputs`, `keeps production versions regardless of age`, `keeps newest non-production versions`, `empty input returns empty`.
11. `rollout-canary-decision` — `canary_decision(baseline_total, baseline_failures, canary_total, canary_failures, max_delta)`: raise `ValueError` when totals are not positive, failures are negative or exceed their total, or `max_delta < 0`; return `canary_failures/canary_total - baseline_failures/baseline_total <= max_delta`. Tests: `rejects invalid inputs`, `promotes when canary matches baseline`, `rejects regression`, `allows within tolerance`.
12. `slo-window-burn` — `burn_rate(error_minutes, window_minutes, slo_percent)`: raise `ValueError` unless `error_minutes >= 0`, `window_minutes > 0` and `0 < slo_percent < 100`; return `(error_minutes/window_minutes) / ((100-slo_percent)/100)` as float. Tests: `rejects invalid inputs`, `no errors zero burn`, `exact allowed errors burn rate 1.0`, `high burn rate`.
13. `required-scope-gaps` — `missing_scopes(required, granted)`: raise `ValueError` when either is None or any scope is not a non-empty string after strip; normalize by stripping, return sorted unique required scopes absent from granted. Tests: `rejects invalid inputs`, `no gaps when all scopes granted`, `reports sorted missing scopes and deduplicates`, `empty required returns empty`.
14. `rotate-due-keys` — `due_for_rotation(keys, now_day, max_age_days)`: raise `ValueError` when keys is None, `now_day < 0`, `max_age_days < 1`, or any entry is not `(name, created_day)` with non-empty string name and non-negative int created_day; return sorted names where `now_day - created_day >= max_age_days`. Tests: `rejects invalid inputs`, `empty keys returns empty`, `selects keys at or past max age`, `sorts and excludes fresh keys`.

`ValidateCatalog` must require 31 unique challenges with profile counts `.NET` 8, `AI` 8, Cloud/Data/ML/SRE/Security 3 each, Engineering Manager 0, and preserve existing 4-test/non-empty checks. Existing `PublicViews` ordering (profile key then challenge key) must keep the first challenge per profile unchanged: `allocate-cost` (cloud), `chunk-by-size` (.NET), `cosine-similarity` (AI), `partition-late-events` (data), `normalize-features` (ML), `error-budget-minutes` (SRE), `redact-query-secrets` (security).

**R2 - Prep Brief coding rules for new challenges.** Add one profile-scoped `TopicRule` per new challenge in `PrepBriefCodingPlan.Rules` with distinctive keywords and a concise reason, without changing existing rules. Exact keys and required keyword/reason sets:
- `keyset-page-filter` [dotnet]: keywords `["keyset", "cursor pagination", "composite cursor"]`, reason `"Practice keyset pagination with composite cursors."`
- `outbox-dispatch-plan` [dotnet]: `["outbox", "dead letter", "dispatch batch"]`, `"Practice dispatching due outbox messages."`
- `eval-pass-at-k` [ai]: `["pass@k", "pass at k", "sampling evaluation"]`, `"Practice pass@k evaluation estimates."`
- `tool-loop-budget` [ai]: `["tool loop", "tool budget", "agent tool", "mcp tool"]`, `"Practice bounded tool-call loops."`
- `select-standby-region` [cloud]: `["failover region", "standby region", "multi-region failover"]`, `"Practice selecting a healthy standby region."`
- `untagged-resources` [cloud]: `["untagged", "tag policy", "required tags"]`, `"Practice finding resources missing required tags."`
- `schema-drift-fields` [data]: `["schema drift", "schema mismatch", "schema evolution"]`, `"Practice detecting schema drift fields."`
- `upsert-latest-rows` [data]: `["upsert", "latest row", "deduplicate rows"]`, `"Practice upserting the latest row per key."`
- `probability-log-loss` [ml]: `["log loss", "log-loss", "cross entropy"]`, `"Practice binary log-loss scoring."`
- `prune-stale-versions` [ml]: `["prune", "stale version", "model registry", "registry cleanup"]`, `"Practice pruning stale model versions."`
- `rollout-canary-decision` [sre]: `["canary", "rollout decision", "progressive rollout"]`, `"Practice canary rollout decisions."`
- `slo-window-burn` [sre]: `["burn rate", "burn-rate", "error budget burn"]`, `"Practice SLO burn-rate calculations."`
- `required-scope-gaps` [security]: `["scope gap", "oauth scope", "missing scope"]`, `"Practice checking missing OAuth scopes."`
- `rotate-due-keys` [security]: `["key rotation", "rotate key", "key age"]`, `"Practice scheduling key rotation."`

Update `PrepBriefCodingPlanTests.KeywordCases` to include at least one case per new challenge's profile/key/reason (the existing coverage test must still find every catalog challenge represented). Keep existing fallback, precedence, cap-3, normalization and profile-isolation tests unchanged and green.

**R3 - Catalog, runner and integration tests.** Update `CodingChallengeCatalogTests` to 31 challenges with exact sorted profile display names/languages/difficulties and counts (`ai-engineer` 8, `dotnet-backend-engineer` 8, five technical parity profiles 3 each), keeping existing per-challenge assertions and adding assertions for the new hard `.NET` `outbox-dispatch-plan` and hard `AI` `eval-pass-at-k` plus one representative new parity challenge. Extend `CodingRunnerTests.Added_reference_solutions_pass_all_tests` (or a new theory) so the reference solution of every one of the 14 new challenges passes all 4 tests through `ProcessCodeExecutionRunner`. Update integration `CodingAttemptTests` challenge array counts from 17 to 31. No database/schema/migration, route, consent or prompt-version change.

**R4 - Docs and gates.** Update `docs/API_SPEC.md` Coding Lab list to 31 challenges with keys/difficulties/order; `docs/PRODUCT_SPEC.md` lines ~49 and ~190 to 31 challenges (16 priority-profile + 15 role-linked technical-profile) and note original `.NET`/AI Codewriting interview capability stays unchanged (no new static-review capability); `docs/AI_INTEGRATION.md` line ~74 to 31 challenges with updated per-profile counts/keys and Prep Brief rules for all 31; `docs/ROADMAP.md` line ~76 to current 31-challenge library; append `docs/DECISION_LOG.md` D-090 after D-089 (14 new challenges, 31 total, no schema/migration/consent/prompt changes, see spec). Run full gates `dotnet test -v:q`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build` from root/`web/`.

## 2. Decisions

- Add two challenges each to all seven technical profiles (`.NET` and `AI` to 8, five parity tracks to 3), leaving Engineering Manager without coding challenges. (default)
- Keep existing challenge keys/catalog ordering/fallback; choose new keys that do not change any profile's first public challenge. (default)
- New challenges are pure deterministic functions with 4 hidden harness tests each and reference solutions verified by the real runner; no new API/schema/prompt changes. (default)

## 3. Out of scope

- Python static-review interview capability for parity profiles or new content files.
- Persisted learning plan, spaced review, voice `ai_assessed` progression, new prompts or database schema/migrations/consent changes.
- Frontend redesign (existing Coding Lab card/grouping UI already renders all API challenges).
