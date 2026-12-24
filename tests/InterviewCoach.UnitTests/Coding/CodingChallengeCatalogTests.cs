using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Progress;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.Coding;
using InterviewCoach.UnitTests.CareerProfiles;
using Microsoft.Extensions.Options;

namespace InterviewCoach.UnitTests.Coding;

public sealed class CodingChallengeCatalogTests
{
    [Fact]
    public void Catalog_exposes_role_grounded_challenges_with_public_views_and_harnesses()
    {
        CodingChallengeCatalog.ValidateCatalog();
        var challenges = CodingChallengeCatalog.Challenges;

        Assert.Equal(81, challenges.Count);
        Assert.Equal(
            [
                "cosine-similarity", "eval-pass-at-k", "merge-intervals", "reciprocal-rank-fusion", "text-chunk-overlap", "token-f1", "tool-loop-budget", "top-k-tokens",
                "ai-failover-capacity", "allocate-cost", "cidr-overlap-pairs", "inbound-rule-match", "plan-failover-cutover", "select-standby-region", "untagged-resources", "w3c-traceparent-parse",
                "consumer-lag", "execution-waves", "partition-late-events", "point-in-time-features", "scd2-lookup", "schema-drift-fields", "streaming-window-totals", "upsert-latest-rows",
                "cohen-kappa-agreement", "guardrail-launch-decision", "item-based-recommendations", "missingness-summary", "past-only-group-mean", "poisson-pmf", "sample-ratio-pvalue", "shapley-attributions",
                "chunk-by-size", "distinct-in-order", "group-totals", "idempotency-key-replay", "keyset-page-filter", "outbox-dispatch-plan", "paginate-window", "rate-limit-window", "retry-delays",
                "agent-allowed-path", "canonical-field-names", "critical-path", "mmr-selection", "oidc-claim-checks", "trace-error-origin", "wilson-lower-bound", "workflow-efficiency",
                "describe-tagged-event", "evaluate-if-none-match", "funnel-event-counts", "merge-offline-edits", "parse-sse-events", "rate-core-web-vitals", "stale-response-filter", "wcag-contrast-ratio",
                "continuous-batch-plan", "normalize-features", "probability-log-loss", "prune-stale-versions", "reliability-calibration-error", "schedule-gpu-jobs", "temperature-softmax", "trim-chat-history",
                "circuit-breaker-events", "deployment-rollout-limits", "error-budget-minutes", "merged-downtime-minutes", "network-policy-allows", "rollout-canary-decision", "route-table-lookup", "slo-window-burn",
                "cvss-base-score", "redact-query-secrets", "required-scope-gaps", "restricted-pod-controls", "rotate-due-keys", "s3-public-exposure", "semver-advisory-range", "verify-audit-chain",
            ],
            CodingChallengeCatalog.PublicViews.Select(view => view.Key).ToArray());
        Assert.Equal(
            [
                "AI Engineer", "AI Engineer", "AI Engineer", "AI Engineer", "AI Engineer", "AI Engineer", "AI Engineer", "AI Engineer",
                "Cloud & Solutions Architect", "Cloud & Solutions Architect", "Cloud & Solutions Architect", "Cloud & Solutions Architect", "Cloud & Solutions Architect", "Cloud & Solutions Architect", "Cloud & Solutions Architect", "Cloud & Solutions Architect",
                "Data Engineer", "Data Engineer", "Data Engineer", "Data Engineer", "Data Engineer", "Data Engineer", "Data Engineer", "Data Engineer",
                "Data Scientist", "Data Scientist", "Data Scientist", "Data Scientist", "Data Scientist", "Data Scientist", "Data Scientist", "Data Scientist",
                ".NET Backend Engineer", ".NET Backend Engineer", ".NET Backend Engineer", ".NET Backend Engineer", ".NET Backend Engineer", ".NET Backend Engineer", ".NET Backend Engineer", ".NET Backend Engineer", ".NET Backend Engineer",
                "Forward-Deployed AI Engineer", "Forward-Deployed AI Engineer", "Forward-Deployed AI Engineer", "Forward-Deployed AI Engineer", "Forward-Deployed AI Engineer", "Forward-Deployed AI Engineer", "Forward-Deployed AI Engineer", "Forward-Deployed AI Engineer",
                "Full-Stack Product Engineer", "Full-Stack Product Engineer", "Full-Stack Product Engineer", "Full-Stack Product Engineer", "Full-Stack Product Engineer", "Full-Stack Product Engineer", "Full-Stack Product Engineer", "Full-Stack Product Engineer",
                "ML & AI Platform Engineer", "ML & AI Platform Engineer", "ML & AI Platform Engineer", "ML & AI Platform Engineer", "ML & AI Platform Engineer", "ML & AI Platform Engineer", "ML & AI Platform Engineer", "ML & AI Platform Engineer",
                "Platform & Site Reliability Engineer", "Platform & Site Reliability Engineer", "Platform & Site Reliability Engineer", "Platform & Site Reliability Engineer", "Platform & Site Reliability Engineer", "Platform & Site Reliability Engineer", "Platform & Site Reliability Engineer", "Platform & Site Reliability Engineer",
                "Security Engineer", "Security Engineer", "Security Engineer", "Security Engineer", "Security Engineer", "Security Engineer", "Security Engineer", "Security Engineer",
            ],
            CodingChallengeCatalog.PublicViews.Select(view => view.CareerProfileDisplayName).ToArray());
        Assert.Equal(
            [
                "python", "python", "python", "python", "python", "python", "python", "python",
                "python", "python", "python", "python", "python", "python", "python", "python",
                "python", "python", "python", "python", "python", "python", "python", "python",
                "python", "python", "python", "python", "python", "python", "python", "python",
                "csharp", "csharp", "csharp", "csharp", "csharp", "csharp", "csharp", "csharp", "csharp",
                "python", "python", "python", "python", "python", "python", "python", "python",
                "csharp", "csharp", "csharp", "csharp", "csharp", "csharp", "csharp", "csharp",
                "python", "python", "python", "python", "python", "python", "python", "python",
                "python", "python", "python", "python", "python", "python", "python", "python",
                "python", "python", "python", "python", "python", "python", "python", "python",
            ],
            CodingChallengeCatalog.PublicViews.Select(view => view.Language).ToArray());
        Assert.Equal(
            [
                "medium", "hard", "easy", "hard", "medium", "medium", "medium", "easy",
                "hard", "medium", "easy", "medium", "hard", "medium", "medium", "easy",
                "easy", "medium", "medium", "hard", "easy", "medium", "hard", "medium",
                "medium", "medium", "hard", "easy", "medium", "easy", "medium", "hard",
                "easy", "easy", "medium", "hard", "medium", "hard", "medium", "medium", "medium",
                "easy", "easy", "hard", "hard", "medium", "medium", "medium", "medium",
                "medium", "medium", "medium", "hard", "hard", "easy", "medium", "easy",
                "hard", "easy", "medium", "medium", "hard", "medium", "easy", "medium",
                "medium", "easy", "easy", "hard", "hard", "medium", "medium", "medium",
                "hard", "medium", "easy", "medium", "medium", "easy", "medium", "hard",
            ],
            CodingChallengeCatalog.PublicViews.Select(view => view.Difficulty).ToArray());
        Assert.All(CodingChallengeCatalog.PublicViews, view => Assert.NotEmpty(view.CompetencyKeys));
        Assert.Equal(
            ["dotnet.code-quality-review"],
            CodingChallengeCatalog.PublicViews.Single(view => view.Key == "distinct-in-order").CompetencyKeys);
        Assert.Equal(
            ["dotnet.efcore-data-access"],
            CodingChallengeCatalog.PublicViews.Single(view => view.Key == "keyset-page-filter").CompetencyKeys);
        Assert.Equal(
            ["dotnet.consistency-idempotency"],
            CodingChallengeCatalog.PublicViews.Single(view => view.Key == "idempotency-key-replay").CompetencyKeys);
        Assert.Equal(8, CodingChallengeCatalog.PublicViews.Count(view => view.CareerProfileKey == "ai-engineer"));
        Assert.Equal(9, CodingChallengeCatalog.PublicViews.Count(view => view.CareerProfileKey == "dotnet-backend-engineer"));
        Assert.Equal(8, CodingChallengeCatalog.PublicViews.Count(view => view.CareerProfileKey == "full-stack-product-engineer"));
        Assert.Equal(8, CodingChallengeCatalog.PublicViews.Count(view => view.CareerProfileKey == "data-scientist"));
        Assert.Equal(8, CodingChallengeCatalog.PublicViews.Count(view => view.CareerProfileKey == "forward-deployed-ai-engineer"));
        foreach (var profileKey in new[]
        {
            "cloud-solutions-architect",
            "data-engineer",
            "ml-platform-engineer",
            "platform-sre-engineer",
            "security-engineer",
        })
        {
            Assert.Equal(8, CodingChallengeCatalog.PublicViews.Count(view => view.CareerProfileKey == profileKey));
        }

        foreach (var view in CodingChallengeCatalog.PublicViews)
        {
            Assert.False(string.IsNullOrWhiteSpace(view.Title));
            Assert.False(string.IsNullOrWhiteSpace(view.Description));
            Assert.False(string.IsNullOrWhiteSpace(view.StarterCode));
            Assert.Contains(view.Difficulty, new[] { "easy", "medium", "hard" });
            Assert.DoesNotContain("Harness", view.StarterCode, StringComparison.OrdinalIgnoreCase);
        }

        var distinct = CodingChallengeCatalog.Get("distinct-in-order");
        Assert.Equal("Solution.DistinctInOrder", distinct.Challenge.EntryPoint);
        Assert.Contains("class Solution", distinct.Challenge.StarterCode);
        Assert.Contains("DistinctInOrder(int[] values)", distinct.Challenge.StarterCode);
        Assert.Equal("Harness.cs", distinct.Harness.FileName);
        Assert.Equal("Solution.DistinctInOrder", distinct.Harness.EntryPoint);
        Assert.Equal(4, distinct.Harness.TestNames.Count);
        Assert.False(string.IsNullOrWhiteSpace(distinct.Harness.Source));
        Assert.False(string.IsNullOrWhiteSpace(distinct.Harness.ReferenceSolution));

        var chunk = CodingChallengeCatalog.Get("chunk-by-size");
        Assert.Contains("class Solution", chunk.Challenge.StarterCode);
        Assert.Contains("ChunkBySize(int[] values, int size)", chunk.Challenge.StarterCode);
        Assert.Equal(4, chunk.Harness.TestNames.Count);

        var tokens = CodingChallengeCatalog.Get("top-k-tokens");
        Assert.Contains("def top_k_tokens(text, k)", tokens.Challenge.StarterCode);
        Assert.Equal("harness.py", tokens.Harness.FileName);
        Assert.Equal(4, tokens.Harness.TestNames.Count);

        var merge = CodingChallengeCatalog.Get("merge-intervals");
        Assert.Contains("def merge_intervals(intervals)", merge.Challenge.StarterCode);
        Assert.Equal(4, merge.Harness.TestNames.Count);

        var paginate = CodingChallengeCatalog.Get("paginate-window");
        Assert.Contains("class Solution", paginate.Challenge.StarterCode);
        Assert.Contains("Paginate(int totalItems, int page, int pageSize)", paginate.Challenge.StarterCode);
        Assert.Equal("medium", paginate.Challenge.Difficulty);
        Assert.Equal(["first page", "last partial page", "page past end returns take 0", "invalid arguments are rejected"], paginate.Harness.TestNames);

        var retry = CodingChallengeCatalog.Get("retry-delays");
        Assert.Contains("RetryDelays(int attempts, int baseDelayMs, int maxDelayMs)", retry.Challenge.StarterCode);
        Assert.Equal("medium", retry.Challenge.Difficulty);
        Assert.Equal(["no attempts returns empty", "exponential delays grow", "delays are capped", "invalid delays are rejected"], retry.Harness.TestNames);

        var cosine = CodingChallengeCatalog.Get("cosine-similarity");
        Assert.Contains("def cosine_similarity(a, b)", cosine.Challenge.StarterCode);
        Assert.Equal("medium", cosine.Challenge.Difficulty);
        Assert.Equal(["identical vectors", "orthogonal and opposite vectors", "both empty returns zero", "invalid vectors raise"], cosine.Harness.TestNames);

        var f1 = CodingChallengeCatalog.Get("token-f1");
        Assert.Contains("def token_f1(prediction, reference)", f1.Challenge.StarterCode);
        Assert.Equal("medium", f1.Challenge.Difficulty);
        Assert.Equal(["identical tokens", "partial overlap", "disjoint or empty returns zero", "repeated tokens use multiset overlap"], f1.Harness.TestNames);

        var group = CodingChallengeCatalog.Get("group-totals");
        Assert.Contains("GroupTotals(int[] keys, int[] amounts, int minTotal)", group.Challenge.StarterCode);
        Assert.Equal("medium", group.Challenge.Difficulty);
        Assert.Equal(["empty input", "groups and counts rows", "filters below minimum", "rejects invalid arguments"], group.Harness.TestNames);

        var rate = CodingChallengeCatalog.Get("rate-limit-window");
        Assert.Contains("AllowedRequests(int[] timestampsMs, int limit, int windowMs)", rate.Challenge.StarterCode);
        Assert.Equal("medium", rate.Challenge.Difficulty);
        Assert.Equal(["empty input", "allows requests up to the limit", "frees capacity after the window", "rejects invalid arguments"], rate.Harness.TestNames);

        var chunks = CodingChallengeCatalog.Get("text-chunk-overlap");
        Assert.Contains("def chunk_text(text, size, overlap)", chunks.Challenge.StarterCode);
        Assert.Equal("medium", chunks.Challenge.Difficulty);
        Assert.Equal(["empty input", "chunks with overlap", "trims whitespace and skips blank chunks", "invalid sizes raise"], chunks.Harness.TestNames);

        var rrf = CodingChallengeCatalog.Get("reciprocal-rank-fusion");
        Assert.Contains("def reciprocal_rank_fusion(rankings, k=60)", rrf.Challenge.StarterCode);
        Assert.Equal("hard", rrf.Challenge.Difficulty);
        Assert.Equal(["empty input", "fuses overlapping rankings", "deduplicates within a ranking", "invalid k raises"], rrf.Harness.TestNames);

        var allocate = CodingChallengeCatalog.Get("allocate-cost");
        Assert.Contains("def allocate_cost(total_cents, weights)", allocate.Challenge.StarterCode);
        Assert.Equal("medium", allocate.Challenge.Difficulty);
        Assert.Equal(["allocates exact shares", "distributes remainder by largest fraction", "ties go to lower index", "invalid inputs raise"], allocate.Harness.TestNames);

        var partition = CodingChallengeCatalog.Get("partition-late-events");
        Assert.Contains("def partition_late_events(events, watermark_ms, allowed_lateness_ms)", partition.Challenge.StarterCode);
        Assert.Equal("medium", partition.Challenge.Difficulty);
        Assert.Equal(["empty input", "splits on-time and late events", "boundary timestamp is on time", "negative lateness raises"], partition.Harness.TestNames);

        var normalize = CodingChallengeCatalog.Get("normalize-features");
        Assert.Contains("def normalize_features(values)", normalize.Challenge.StarterCode);
        Assert.Equal("easy", normalize.Challenge.Difficulty);
        Assert.Equal(["empty input", "scales between zero and one", "constant vector returns zeros", "none input raises"], normalize.Harness.TestNames);

        var budget = CodingChallengeCatalog.Get("error-budget-minutes");
        Assert.Contains("def error_budget_minutes(slo_percent, window_minutes)", budget.Challenge.StarterCode);
        Assert.Equal("easy", budget.Challenge.Difficulty);
        Assert.Equal(["full budget at 100 percent", "computes downtime allowance", "accepts fractional percents", "invalid inputs raise"], budget.Harness.TestNames);

        var redact = CodingChallengeCatalog.Get("redact-query-secrets");
        Assert.Contains("def redact_query_secrets(url)", redact.Challenge.StarterCode);
        Assert.Equal("medium", redact.Challenge.Difficulty);
        Assert.Equal(["no query unchanged", "redacts sensitive values", "preserves non-sensitive parameters and fragment", "handles empty and flag values"], redact.Harness.TestNames);

        var outbox = CodingChallengeCatalog.Get("outbox-dispatch-plan");
        Assert.Contains("OutboxBatch(int[] ids, int[] attempts, int[] visibleAtMs,", outbox.Challenge.StarterCode);
        Assert.Equal("hard", outbox.Challenge.Difficulty);
        Assert.Equal(["empty input returns empty", "filters invisible and exhausted", "orders by visibility then id and limits batch", "rejects invalid arguments"], outbox.Harness.TestNames);

        var idempotency = CodingChallengeCatalog.Get("idempotency-key-replay");
        Assert.Contains("IdempotencyOutcomes(string[] keys, string[] fingerprints, int[] arrivedAtMs, int[] durationMs, int retentionMs)", idempotency.Challenge.StarterCode);
        Assert.Equal("Solution.IdempotencyOutcomes", idempotency.Challenge.EntryPoint);
        Assert.Equal("hard", idempotency.Challenge.Difficulty);
        Assert.Equal(["processes first use and replays completed retries", "reports in-flight conflicts and payload mismatches", "expires records at the retention boundary without overflow", "rejects malformed request logs"], idempotency.Harness.TestNames);

        var passAtK = CodingChallengeCatalog.Get("eval-pass-at-k");
        Assert.Contains("def pass_at_k(problems, k)", passAtK.Challenge.StarterCode);
        Assert.Equal("hard", passAtK.Challenge.Difficulty);
        Assert.Equal(["invalid inputs raise", "single problem exact estimate", "averages across problems", "handles fewer samples than k"], passAtK.Harness.TestNames);

        var canary = CodingChallengeCatalog.Get("rollout-canary-decision");
        Assert.Contains("def canary_decision(baseline_total, baseline_failures, canary_total, canary_failures, max_delta)", canary.Challenge.StarterCode);
        Assert.Equal("medium", canary.Challenge.Difficulty);
        Assert.Equal(["rejects invalid inputs", "promotes when canary matches baseline", "rejects regression", "allows within tolerance"], canary.Harness.TestNames);

        var failover = CodingChallengeCatalog.Get("plan-failover-cutover");
        Assert.Contains("def plan_failover_cutover(services, max_parallel)", failover.Challenge.StarterCode);
        Assert.Equal("hard", failover.Challenge.Difficulty);
        Assert.Equal(["rejects invalid inputs", "orders waves by dependencies and name", "caps each wave at max_parallel", "rejects unknown dependencies and cycles"], failover.Harness.TestNames);

        var windows = CodingChallengeCatalog.Get("streaming-window-totals");
        Assert.Contains("def aggregate_windows(events, window_ms)", windows.Challenge.StarterCode);
        Assert.Equal("hard", windows.Challenge.Difficulty);
        Assert.Equal(["rejects invalid inputs", "deduplicates events by id keeping latest", "aggregates totals into tumbling windows", "handles empty input and window boundaries"], windows.Harness.TestNames);

        var calibration = CodingChallengeCatalog.Get("reliability-calibration-error");
        Assert.Contains("def expected_calibration_error(confidences, outcomes, bins=10)", calibration.Challenge.StarterCode);
        Assert.Equal("hard", calibration.Challenge.Difficulty);
        Assert.Equal(["rejects invalid inputs", "perfect calibration returns zero", "weights errors by bin population", "handles one bin and confidence one"], calibration.Harness.TestNames);

        var downtime = CodingChallengeCatalog.Get("merged-downtime-minutes");
        Assert.Contains("def merged_downtime_minutes(intervals, window_start_ms, window_end_ms)", downtime.Challenge.StarterCode);
        Assert.Equal("hard", downtime.Challenge.Difficulty);
        Assert.Equal(["rejects invalid inputs", "clips intervals to the window", "merges overlapping and touching intervals", "sums disjoint downtime intervals"], downtime.Harness.TestNames);

        var auditChain = CodingChallengeCatalog.Get("verify-audit-chain");
        Assert.Contains("def verify_hash_chain(records)", auditChain.Challenge.StarterCode);
        Assert.Equal("hard", auditChain.Challenge.Difficulty);
        Assert.Equal(["rejects invalid inputs", "accepts valid chain", "detects tampered payload hash", "detects broken link or sequence"], auditChain.Harness.TestNames);
    }

    [Fact]
    public void All_catalog_challenges_have_competency_keys_present_in_latest_published_content()
    {
        var content = CareerProfileContentLoader.Load(RepoPaths.CareerProfileContent);
        Assert.Empty(content.Violations);
        var latest = content.Files
            .GroupBy(file => file.Content.ProfileKey, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.OrderBy(file => file.Content.Version).Last().Content,
                StringComparer.Ordinal);

        Assert.Equal(81, CodingChallengeCatalog.Challenges.Count);
        foreach (var challenge in CodingChallengeCatalog.Challenges)
        {
            Assert.NotEmpty(challenge.CompetencyKeys);
            Assert.True(latest.TryGetValue(challenge.CareerProfileKey, out var profile), challenge.Key);
            foreach (var competencyKey in challenge.CompetencyKeys)
            {
                Assert.Contains(profile!.Competencies, competency => competency.Key == competencyKey);
            }

            Assert.Equal(
                LearningPlanRules.CompetencyForChallenge(challenge.CareerProfileKey, challenge.Key),
                challenge.CompetencyKeys[0]);
        }
    }

    [Fact]
    public void ValidateCompetencyKeys_rejects_empty_blank_duplicate_and_oversized_tags()
    {
        Assert.Contains("demo", Assert.Throws<InvalidOperationException>(() => CodingChallengeCatalog.ValidateCompetencyKeys(null, "demo")).Message);
        Assert.Contains("demo", Assert.Throws<InvalidOperationException>(() => CodingChallengeCatalog.ValidateCompetencyKeys([], "demo")).Message);
        Assert.Contains("demo", Assert.Throws<InvalidOperationException>(() => CodingChallengeCatalog.ValidateCompetencyKeys([""], "demo")).Message);
        Assert.Contains("demo", Assert.Throws<InvalidOperationException>(() => CodingChallengeCatalog.ValidateCompetencyKeys(["   "], "demo")).Message);
        Assert.Contains("demo", Assert.Throws<InvalidOperationException>(() => CodingChallengeCatalog.ValidateCompetencyKeys(["dotnet.code-quality-review", "dotnet.code-quality-review"], "demo")).Message);
        Assert.Contains("demo", Assert.Throws<InvalidOperationException>(() => CodingChallengeCatalog.ValidateCompetencyKeys([new string('a', 121)], "demo")).Message);

        CodingChallengeCatalog.ValidateCompetencyKeys([new string('a', 120)], "demo");
        CodingChallengeCatalog.ValidateCompetencyKeys(["dotnet.code-quality-review"], "demo");
    }

    [Fact]
    public void ValidateEntry_rejects_entry_with_missing_competency_keys()
    {
        var valid = CodingChallengeCatalog.Get("distinct-in-order");
        var invalid = new CatalogEntry(valid.Challenge with { CompetencyKeys = [] }, valid.Harness);

        var exception = Assert.Throws<InvalidOperationException>(() => CodingChallengeCatalog.ValidateEntry(invalid));

        Assert.Contains("distinct-in-order", exception.Message);
        CodingChallengeCatalog.ValidateEntry(valid);
    }

    [Fact]
    public void Public_views_expose_examples_and_hints_for_every_challenge()
    {
        Assert.All(CodingChallengeCatalog.PublicViews, view =>
        {
            Assert.NotEmpty(view.Examples);
            Assert.Equal(3, view.Hints.Count);
        });

        var distinct = CodingChallengeCatalog.PublicViews.Single(view => view.Key == "distinct-in-order");
        Assert.Contains(distinct.Examples, example => example.Output == "[3,1,2]");
    }

    [Fact]
    public void Normalize_compacts_spaced_example_output()
    {
        var learning = CodingLearningCatalog.Get("distinct-in-order");
        var spaced = learning with
        {
            Examples = [learning.Examples[0] with { Output = "[ 3, 1, 2 ]" }, learning.Examples[1]],
        };

        var normalized = CodingLearningCatalog.Normalize(spaced);

        Assert.Equal("[3,1,2]", normalized.Examples[0].Output);
        Assert.Equal("[3,1,2]", learning.Examples[0].Output);
    }

    [Fact]
    public void ValidateCatalog_rejects_entries_with_missing_or_mismatched_learning_content()
    {
        var validEntries = CodingChallengeCatalog.PublicViews
            .Select(view => CodingChallengeCatalog.Get(view.Key))
            .ToList();

        var unknownKeyEntries = validEntries.ToList();
        var original = unknownKeyEntries[0];
        var originalKey = original.Challenge.Key;
        unknownKeyEntries[0] = new CatalogEntry(original.Challenge with { Key = "unknown-challenge" }, original.Harness);
        var keyMismatch = Assert.Throws<InvalidOperationException>(() => CodingChallengeCatalog.ValidateCatalog(unknownKeyEntries));
        Assert.Contains(originalKey, keyMismatch.Message);

        var mismatchedEntryPointEntries = validEntries.ToList();
        var target = mismatchedEntryPointEntries[0];
        mismatchedEntryPointEntries[0] = new CatalogEntry(
            target.Challenge with { EntryPoint = target.Challenge.EntryPoint + "Renamed" },
            target.Harness);
        var entryPointMismatch = Assert.Throws<InvalidOperationException>(() => CodingChallengeCatalog.ValidateCatalog(mismatchedEntryPointEntries));
        Assert.Contains(target.Challenge.Key, entryPointMismatch.Message);

        var missing = Assert.Throws<InvalidOperationException>(() => CodingLearningCatalog.ValidateCatalog(
            CodingLearningCatalog.Entries.Where(learning => learning.ChallengeKey != "distinct-in-order").ToList(),
            validEntries));
        Assert.Contains("distinct-in-order", missing.Message);

        var unknownLearning = CodingChallengeCatalog.Get("distinct-in-order");
        var unknown = Assert.Throws<InvalidOperationException>(() => CodingLearningCatalog.ValidateCatalog(
            [CodingLearningCatalog.Get("distinct-in-order") with { ChallengeKey = "unknown-challenge" }],
            [unknownLearning]));
        Assert.Contains("unknown-challenge", unknown.Message);
    }

    [Fact]
    public void ValidateCatalog_rejects_supplied_list_with_invalid_or_extra_entry()
    {
        var entries = CodingChallengeCatalog.PublicViews
            .Select(view => CodingChallengeCatalog.Get(view.Key))
            .ToList();
        entries[0] = new CatalogEntry(entries[0].Challenge with { CompetencyKeys = [] }, entries[0].Harness);
        Assert.Throws<InvalidOperationException>(() => CodingChallengeCatalog.ValidateCatalog(entries));

        var validEntries = CodingChallengeCatalog.PublicViews
            .Select(view => CodingChallengeCatalog.Get(view.Key))
            .ToList();
        validEntries.Add(validEntries[0]);
        Assert.Throws<InvalidOperationException>(() => CodingChallengeCatalog.ValidateCatalog(validEntries));
    }

    [Fact]
    public void Runner_options_reject_invalid_timeout()
    {
        Assert.True(CodingRunnerOptions.IsValidTimeout(1));
        Assert.True(CodingRunnerOptions.IsValidTimeout(120));
        Assert.False(CodingRunnerOptions.IsValidTimeout(0));
        Assert.False(CodingRunnerOptions.IsValidTimeout(121));
        Assert.Equal(30, new CodingRunnerOptions().TimeoutSeconds);
        Assert.Equal(30, new CodingRunnerOptions().PreflightTimeoutSeconds);
        Assert.Equal(30, new CodingRunnerOptions { TimeoutSeconds = 1 }.PreflightTimeoutSeconds);
        Assert.Equal(90, new CodingRunnerOptions { TimeoutSeconds = 90 }.PreflightTimeoutSeconds);
        Assert.Equal(15, CodingRunnerOptions.ProbeTimeoutSeconds);
    }

    [Theory]
    [InlineData("10.0.100\n", true)]
    [InlineData("8.0.100\n", false)]
    [InlineData("", false)]
    public void Dotnet_sdk_capability_is_detected(string output, bool expected) =>
        Assert.Equal(expected, CodingDiagnostics.IsSupportedDotnetSdk(output));

    [Theory]
    [InlineData("Python 3.11.4", true)]
    [InlineData("Python 3.12.0", true)]
    [InlineData("Python 3.10.9", false)]
    [InlineData("Python 2.7.18", false)]
    [InlineData("", false)]
    public void Python_version_capability_is_detected(string output, bool expected) =>
        Assert.Equal(expected, CodingDiagnostics.IsSupportedPythonVersion(output));

    [Fact]
    public void Build_failure_classifier_separates_compile_errors_from_infrastructure()
    {
        Assert.Equal(
            BuildFailureKind.CompileError,
            CodingDiagnostics.ClassifyBuildFailure("Solution.cs(4,5): error CS1002: ; expected"));
        Assert.Equal(
            BuildFailureKind.CompileError,
            CodingDiagnostics.ClassifyBuildFailure("Solution.cs(4,5): error CS0103: The name 'DOTNET_FOO' does not exist"));
        Assert.Equal(
            BuildFailureKind.CompileError,
            CodingDiagnostics.ClassifyBuildFailure("Solution.cs(4,5): error CS0103: The name 'MSB4236' does not exist"));
        Assert.Equal(
            BuildFailureKind.Infrastructure,
            CodingDiagnostics.ClassifyBuildFailure("MSB4236: The SDK 'Microsoft.NET.Sdk' specified could not be found."));
        Assert.Equal(
            BuildFailureKind.Infrastructure,
            CodingDiagnostics.ClassifyBuildFailure("error NETSDK1045: The current .NET SDK does not support targeting .NET 10.0."));
        Assert.Equal(
            BuildFailureKind.Infrastructure,
            CodingDiagnostics.ClassifyBuildFailure("error NU1101: Unable to find package."));
        Assert.Equal(
            BuildFailureKind.Infrastructure,
            CodingDiagnostics.ClassifyBuildFailure("error DOTNET_HOST_PATH is not set."));
        Assert.Equal(
            BuildFailureKind.Infrastructure,
            CodingDiagnostics.ClassifyBuildFailure("dotnet: not found"));
        Assert.Equal(
            BuildFailureKind.Infrastructure,
            CodingDiagnostics.ClassifyBuildFailure("It was not possible to find any installed .NET SDK"));
    }

    [Fact]
    public void Diagnostics_sanitize_paths_harness_and_use_generic_contract_error()
    {
        var temp = Path.Combine(Path.GetTempPath(), "runner-temp");
        var contract = $"\"{Path.Combine(temp, "Harness.cs")}\"(10,5): error CS0117: 'Solution' does not contain a definition for 'DistinctInOrder'";
        var message = CodingDiagnostics.SanitizeBuildError(contract, temp, "Solution.cs", "Harness.cs");
        Assert.Equal("Solution could not be compiled.", message);
        Assert.DoesNotContain("Harness.cs", message);
        Assert.DoesNotContain(temp, message);

        var candidate = $"\"{Path.Combine(temp, "Solution.cs")}\"(4,5): error CS1002: ; expected";
        var candidateMessage = CodingDiagnostics.SanitizeBuildError(candidate, temp, "Solution.cs", "Harness.cs");
        Assert.Contains("Solution.cs", candidateMessage);
        Assert.DoesNotContain(temp, candidateMessage);

        var runtime = $"Traceback...\n  File \"{Path.Combine(temp, "Harness.cs")}\", line 1\n  File \"{Path.Combine(temp, "solution.py")}\", line 2, in <module>\nZeroDivisionError: division by zero";
        var runtimeMessage = CodingDiagnostics.SanitizeRuntimeError(runtime, temp, "Harness.cs");
        Assert.Contains("ZeroDivisionError", runtimeMessage);
        Assert.DoesNotContain("Harness.cs", runtimeMessage);
        Assert.DoesNotContain(temp, runtimeMessage);
    }

    [Fact]
    public void Output_cap_trims_at_utf8_codepoint_boundary_not_mid_sequence()
    {
        var emoji = System.Text.Encoding.UTF8.GetBytes("a😀b");
        Assert.Equal("a", CodingDiagnostics.DecodeBounded(CodingDiagnostics.TruncateUtf8Bytes(emoji, 4)));
        Assert.Equal("a😀", CodingDiagnostics.DecodeBounded(CodingDiagnostics.TruncateUtf8Bytes(emoji, 5)));
        Assert.Equal(
            CodingDiagnostics.MaxOutputBytes,
            CodingDiagnostics.TruncateUtf8Bytes(new byte[20_000], CodingDiagnostics.MaxOutputBytes).Length);
    }

    [Fact]
    public async Task Preflight_cancellation_propagates_without_running()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var runner = new ProcessCodeExecutionRunner(Options.Create(new CodingRunnerOptions()));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            runner.RunAsync(new CodeExecutionRequest("top-k-tokens", "def top_k_tokens(text, k):\n    return []\n"), cts.Token));
    }

    [Fact]
    public void Message_and_error_caps_are_surrogate_safe()
    {
        Assert.Equal(CodingDiagnostics.MaxMessageCharacters, CodingDiagnostics.TruncateMessage(new string('a', 400)).Length);
        var surrogate = "a" + char.ConvertFromUtf32(0x1F600) + new string('b', 20);
        var truncated = CodingDiagnostics.TruncateSurrogateSafe(surrogate, 2);
        Assert.Equal("a.", truncated);
        Assert.Equal(".", CodingDiagnostics.TruncateSurrogateSafe(surrogate, 1));
        Assert.DoesNotContain("\uFFFD", truncated);
    }
}
