using InterviewCoach.Application.Coding;
using InterviewCoach.Application.PrepBriefs;

namespace InterviewCoach.UnitTests.PrepBriefs;

public sealed class PrepBriefCodingPlanTests
{
    public static IEnumerable<object[]> KeywordCases() =>
    [
        ["ai-engineer", "cosine", "cosine-similarity", "Practice embedding similarity and vector ranking."],
        ["ai-engineer", "similarity", "cosine-similarity", "Practice embedding similarity and vector ranking."],
        ["ai-engineer", "embedding", "cosine-similarity", "Practice embedding similarity and vector ranking."],
        ["ai-engineer", "vector", "cosine-similarity", "Practice embedding similarity and vector ranking."],
        ["ai-engineer", "semantic", "cosine-similarity", "Practice embedding similarity and vector ranking."],
        ["ai-engineer", "retrieval", "cosine-similarity", "Practice embedding similarity and vector ranking."],
        ["ai-engineer", "nearest neighbor", "cosine-similarity", "Practice embedding similarity and vector ranking."],
        ["ai-engineer", "interval", "merge-intervals", "Practice merging overlapping ranges."],
        ["ai-engineer", "overlap", "merge-intervals", "Practice merging overlapping ranges."],
        ["ai-engineer", "merge interval", "merge-intervals", "Practice merging overlapping ranges."],
        ["ai-engineer", "merge-interval", "merge-intervals", "Practice merging overlapping ranges."],
        ["ai-engineer", "calendar", "merge-intervals", "Practice merging overlapping ranges."],
        ["ai-engineer", "f1", "token-f1", "Practice evaluation metrics and token overlap."],
        ["ai-engineer", "precision", "token-f1", "Practice evaluation metrics and token overlap."],
        ["ai-engineer", "metric", "token-f1", "Practice evaluation metrics and token overlap."],
        ["ai-engineer", "evaluation", "token-f1", "Practice evaluation metrics and token overlap."],
        ["ai-engineer", "benchmark", "token-f1", "Practice evaluation metrics and token overlap."],
        ["ai-engineer", "accuracy", "token-f1", "Practice evaluation metrics and token overlap."],
        ["ai-engineer", "token", "top-k-tokens", "Practice token counting and top-k ranking."],
        ["ai-engineer", "top-k", "top-k-tokens", "Practice token counting and top-k ranking."],
        ["ai-engineer", "top k", "top-k-tokens", "Practice token counting and top-k ranking."],
        ["ai-engineer", "topk", "top-k-tokens", "Practice token counting and top-k ranking."],
        ["ai-engineer", "frequency", "top-k-tokens", "Practice token counting and top-k ranking."],
        ["ai-engineer", "word count", "top-k-tokens", "Practice token counting and top-k ranking."],
        ["ai-engineer", "text processing", "top-k-tokens", "Practice token counting and top-k ranking."],
        ["dotnet-backend-engineer", "chunk", "chunk-by-size", "Practice chunking and batching values."],
        ["dotnet-backend-engineer", "batch", "chunk-by-size", "Practice chunking and batching values."],
        ["dotnet-backend-engineer", "partition", "chunk-by-size", "Practice chunking and batching values."],
        ["dotnet-backend-engineer", "paging", "chunk-by-size", "Practice chunking and batching values."],
        ["dotnet-backend-engineer", "dedup", "distinct-in-order", "Practice deduplication and ordering."],
        ["dotnet-backend-engineer", "duplicate", "distinct-in-order", "Practice deduplication and ordering."],
        ["dotnet-backend-engineer", "distinct", "distinct-in-order", "Practice deduplication and ordering."],
        ["dotnet-backend-engineer", "unique", "distinct-in-order", "Practice deduplication and ordering."],
        ["dotnet-backend-engineer", "paginat", "paginate-window", "Practice pagination windows and boundary handling."],
        ["dotnet-backend-engineer", "page size", "paginate-window", "Practice pagination windows and boundary handling."],
        ["dotnet-backend-engineer", "page-size", "paginate-window", "Practice pagination windows and boundary handling."],
        ["dotnet-backend-engineer", "offset", "paginate-window", "Practice pagination windows and boundary handling."],
        ["dotnet-backend-engineer", "skip", "paginate-window", "Practice pagination windows and boundary handling."],
        ["dotnet-backend-engineer", "page number", "paginate-window", "Practice pagination windows and boundary handling."],
        ["dotnet-backend-engineer", "retry", "retry-delays", "Practice retry and backoff schedules."],
        ["dotnet-backend-engineer", "backoff", "retry-delays", "Practice retry and backoff schedules."],
        ["dotnet-backend-engineer", "back-off", "retry-delays", "Practice retry and backoff schedules."],
        ["dotnet-backend-engineer", "delay", "retry-delays", "Practice retry and backoff schedules."],
        ["dotnet-backend-engineer", "resilien", "retry-delays", "Practice retry and backoff schedules."],
        ["dotnet-backend-engineer", "transient", "retry-delays", "Practice retry and backoff schedules."],
        ["ai-engineer", "reciprocal", "reciprocal-rank-fusion", "Practice reciprocal-rank fusion for hybrid retrieval."],
        ["ai-engineer", "rank fusion", "reciprocal-rank-fusion", "Practice reciprocal-rank fusion for hybrid retrieval."],
        ["ai-engineer", "rrf", "reciprocal-rank-fusion", "Practice reciprocal-rank fusion for hybrid retrieval."],
        ["ai-engineer", "rerank", "reciprocal-rank-fusion", "Practice reciprocal-rank fusion for hybrid retrieval."],
        ["ai-engineer", "re-rank", "reciprocal-rank-fusion", "Practice reciprocal-rank fusion for hybrid retrieval."],
        ["ai-engineer", "fusion", "reciprocal-rank-fusion", "Practice reciprocal-rank fusion for hybrid retrieval."],
        ["ai-engineer", "chunk", "text-chunk-overlap", "Practice overlapping text chunking."],
        ["ai-engineer", "chunking", "text-chunk-overlap", "Practice overlapping text chunking."],
        ["ai-engineer", "split text", "text-chunk-overlap", "Practice overlapping text chunking."],
        ["ai-engineer", "text splitting", "text-chunk-overlap", "Practice overlapping text chunking."],
        ["dotnet-backend-engineer", "group by", "group-totals", "Practice grouping and aggregating rows."],
        ["dotnet-backend-engineer", "group totals", "group-totals", "Practice grouping and aggregating rows."],
        ["dotnet-backend-engineer", "aggregate", "group-totals", "Practice grouping and aggregating rows."],
        ["dotnet-backend-engineer", "sum by", "group-totals", "Practice grouping and aggregating rows."],
        ["dotnet-backend-engineer", "having", "group-totals", "Practice grouping and aggregating rows."],
        ["dotnet-backend-engineer", "rate limit", "rate-limit-window", "Practice sliding-window rate limiting."],
        ["dotnet-backend-engineer", "rate-limit", "rate-limit-window", "Practice sliding-window rate limiting."],
        ["dotnet-backend-engineer", "throttl", "rate-limit-window", "Practice sliding-window rate limiting."],
        ["dotnet-backend-engineer", "sliding window", "rate-limit-window", "Practice sliding-window rate limiting."],
        ["dotnet-backend-engineer", "quota window", "rate-limit-window", "Practice sliding-window rate limiting."],
        ["cloud-solutions-architect", "allocate", "allocate-cost", "Practice allocating shared costs by weight."],
        ["cloud-solutions-architect", "cost allocation", "allocate-cost", "Practice allocating shared costs by weight."],
        ["cloud-solutions-architect", "budget split", "allocate-cost", "Practice allocating shared costs by weight."],
        ["cloud-solutions-architect", "split budget", "allocate-cost", "Practice allocating shared costs by weight."],
        ["cloud-solutions-architect", "largest remainder", "allocate-cost", "Practice allocating shared costs by weight."],
        ["cloud-solutions-architect", "shared cost", "allocate-cost", "Practice allocating shared costs by weight."],
        ["data-engineer", "watermark", "partition-late-events", "Practice partitioning late streaming events."],
        ["data-engineer", "late event", "partition-late-events", "Practice partitioning late streaming events."],
        ["data-engineer", "lateness", "partition-late-events", "Practice partitioning late streaming events."],
        ["data-engineer", "event time", "partition-late-events", "Practice partitioning late streaming events."],
        ["data-engineer", "streaming window", "partition-late-events", "Practice partitioning late streaming events."],
        ["ml-platform-engineer", "normalize", "normalize-features", "Practice min-max feature scaling."],
        ["ml-platform-engineer", "min-max", "normalize-features", "Practice min-max feature scaling."],
        ["ml-platform-engineer", "min max", "normalize-features", "Practice min-max feature scaling."],
        ["ml-platform-engineer", "feature scaling", "normalize-features", "Practice min-max feature scaling."],
        ["ml-platform-engineer", "scale features", "normalize-features", "Practice min-max feature scaling."],
        ["platform-sre-engineer", "error budget", "error-budget-minutes", "Practice converting SLO targets into error budgets."],
        ["platform-sre-engineer", "slo", "error-budget-minutes", "Practice converting SLO targets into error budgets."],
        ["platform-sre-engineer", "downtime", "error-budget-minutes", "Practice converting SLO targets into error budgets."],
        ["platform-sre-engineer", "availability budget", "error-budget-minutes", "Practice converting SLO targets into error budgets."],
        ["platform-sre-engineer", "minutes of downtime", "error-budget-minutes", "Practice converting SLO targets into error budgets."],
        ["security-engineer", "redact", "redact-query-secrets", "Practice redacting secrets from URLs."],
        ["security-engineer", "query secret", "redact-query-secrets", "Practice redacting secrets from URLs."],
        ["security-engineer", "sensitive parameter", "redact-query-secrets", "Practice redacting secrets from URLs."],
        ["security-engineer", "mask url", "redact-query-secrets", "Practice redacting secrets from URLs."],
        ["security-engineer", "api key", "redact-query-secrets", "Practice redacting secrets from URLs."],
        ["security-engineer", "log redaction", "redact-query-secrets", "Practice redacting secrets from URLs."],
        ["ai-engineer", "pass@k", "eval-pass-at-k", "Practice pass@k evaluation estimates."],
        ["ai-engineer", "mcp tool", "tool-loop-budget", "Practice bounded tool-call loops."],
        ["dotnet-backend-engineer", "keyset", "keyset-page-filter", "Practice keyset pagination with composite cursors."],
        ["dotnet-backend-engineer", "outbox", "outbox-dispatch-plan", "Practice dispatching due outbox messages."],
        ["dotnet-backend-engineer", "idempot", "idempotency-key-replay", "Practice replaying stored responses and rejecting reused idempotency keys."],
        ["dotnet-backend-engineer", "request fingerprint", "idempotency-key-replay", "Practice replaying stored responses and rejecting reused idempotency keys."],
        ["dotnet-backend-engineer", "replayed response", "idempotency-key-replay", "Practice replaying stored responses and rejecting reused idempotency keys."],
        ["dotnet-backend-engineer", "in-flight retry", "idempotency-key-replay", "Practice replaying stored responses and rejecting reused idempotency keys."],
        ["cloud-solutions-architect", "standby region", "select-standby-region", "Practice selecting a healthy standby region."],
        ["cloud-solutions-architect", "untagged", "untagged-resources", "Practice finding resources missing required tags."],
        ["data-engineer", "schema drift", "schema-drift-fields", "Practice detecting schema drift fields."],
        ["data-engineer", "upsert", "upsert-latest-rows", "Practice upserting the latest row per key."],
        ["ml-platform-engineer", "log loss", "probability-log-loss", "Practice binary log-loss scoring."],
        ["ml-platform-engineer", "prune", "prune-stale-versions", "Practice pruning stale model versions."],
        ["platform-sre-engineer", "canary", "rollout-canary-decision", "Practice canary rollout decisions."],
        ["platform-sre-engineer", "burn rate", "slo-window-burn", "Practice SLO burn-rate calculations."],
        ["security-engineer", "scope gap", "required-scope-gaps", "Practice checking missing OAuth scopes."],
        ["security-engineer", "key rotation", "rotate-due-keys", "Practice scheduling key rotation."],
        ["cloud-solutions-architect", "failover cutover", "plan-failover-cutover", "Practice planning failover cutover waves."],
        ["data-engineer", "tumbling window", "streaming-window-totals", "Practice deduplicating and totaling event-time windows."],
        ["ml-platform-engineer", "calibration", "reliability-calibration-error", "Practice computing expected calibration error."],
        ["platform-sre-engineer", "outage interval", "merged-downtime-minutes", "Practice clipping and merging outage intervals."],
        ["security-engineer", "audit chain", "verify-audit-chain", "Practice verifying tamper-evident audit hash chains."],
        ["cloud-solutions-architect", "azure networking", "cidr-overlap-pairs", "Practice validating IPv4 subnet plans before deploying hub and spoke networks."],
        ["cloud-solutions-architect", "distributed tracing", "w3c-traceparent-parse", "Practice validating W3C trace context headers before correlating distributed traces."],
        ["cloud-solutions-architect", "network security", "inbound-rule-match", "Practice evaluating prioritized inbound allow and deny rules for segmented workloads."],
        ["cloud-solutions-architect", "ai failover", "ai-failover-capacity", "Practice planning priority-based AI failover traffic with region capacity and residency limits."],
        ["data-engineer", "slowly changing dimension", "scd2-lookup", "Practice resolving historical dimension versions for point-in-time reporting."],
        ["data-engineer", "consumer lag", "consumer-lag", "Practice computing consumer group lag across Kafka partitions."],
        ["data-engineer", "pipeline orchestration", "execution-waves", "Practice grouping dependency-bound pipeline tasks into deterministic execution waves."],
        ["data-engineer", "point in time join", "point-in-time-features", "Practice building leak-free feature snapshots for machine learning events."],
        ["ml-platform-engineer", "softmax", "temperature-softmax", "Practice numerically stable softmax with temperature scaling."],
        ["ml-platform-engineer", "token budget", "trim-chat-history", "Practice trimming chat history to a token budget."],
        ["ml-platform-engineer", "gpu scheduling", "schedule-gpu-jobs", "Practice prioritizing and placing GPU jobs on nodes."],
        ["ml-platform-engineer", "continuous batching", "continuous-batch-plan", "Practice planning continuous batching under KV cache and batch limits."],
        ["platform-sre-engineer", "rolling update", "deployment-rollout-limits", "Practice resolving Kubernetes rolling update limits from integers and percentages."],
        ["platform-sre-engineer", "circuit breaker", "circuit-breaker-events", "Practice simulating circuit breaker state transitions over call attempts and cooldowns."],
        ["platform-sre-engineer", "cloud networking", "route-table-lookup", "Practice choosing the longest prefix match in an IPv4 route table."],
        ["platform-sre-engineer", "network policy", "network-policy-allows", "Practice evaluating Kubernetes NetworkPolicy isolation and additive allow rules."],
        ["security-engineer", "cloud security", "s3-public-exposure", "Practice evaluating S3 public exposure with Block Public Access settings."],
        ["security-engineer", "third-party risk", "semver-advisory-range", "Practice matching dependency versions against advisory ranges."],
        ["security-engineer", "container security", "restricted-pod-controls", "Practice auditing container security contexts against hardening controls."],
        ["security-engineer", "vulnerability management", "cvss-base-score", "Practice computing CVSS v3.1 base scores."],
        ["forward-deployed-ai-engineer", "customer data", "canonical-field-names", "Practice normalizing messy customer spreadsheet headers before onboarding data."],
        ["forward-deployed-ai-engineer", "agent safety", "agent-allowed-path", "Practice guarding an agent file tool against path traversal escapes."],
        ["forward-deployed-ai-engineer", "single sign-on", "oidc-claim-checks", "Practice validating customer identity token claims during single sign-on setup."],
        ["forward-deployed-ai-engineer", "evaluation", "wilson-lower-bound", "Practice computing a small-sample lower bound before a customer release gate."],
        ["forward-deployed-ai-engineer", "customer discovery", "workflow-efficiency", "Practice quantifying an observed customer workflow's waste and bottleneck."],
        ["forward-deployed-ai-engineer", "field debugging", "trace-error-origin", "Practice finding the originating error span from exported customer traces."],
        ["forward-deployed-ai-engineer", "knowledge grounding", "mmr-selection", "Practice reranking customer knowledge passages for relevance and non-redundancy."],
        ["forward-deployed-ai-engineer", "delivery leadership", "critical-path", "Practice computing the critical path and slack for a slipping customer plan."],
        ["data-scientist", "probability", "poisson-pmf", "Practice computing Poisson count probabilities for steady arrival-rate questions."],
        ["data-scientist", "exploratory analysis", "missingness-summary", "Practice summarizing missingness per column before cleaning or modeling."],
        ["data-scientist", "experiment", "sample-ratio-pvalue", "Practice testing experiment arm counts for sample ratio mismatch before trusting a readout."],
        ["data-scientist", "metrics", "guardrail-launch-decision", "Practice applying a primary metric threshold alongside guardrail metric thresholds."],
        ["data-scientist", "feature engineering", "past-only-group-mean", "Practice building leakage-safe trailing features using only past rows."],
        ["data-scientist", "annotator agreement", "cohen-kappa-agreement", "Practice computing chance-corrected annotator agreement before trusting text labels."],
        ["data-scientist", "explainability", "shapley-attributions", "Practice computing exact Shapley attributions over a small cooperative game for model explanations."],
        ["data-scientist", "recommender systems", "item-based-recommendations", "Practice scoring unseen items with item-based collaborative filtering for a ranking."],
        ["full-stack-product-engineer", "performance", "rate-core-web-vitals", "Practice classifying Core Web Vitals metrics against published threshold bands for a page audit."],
        ["full-stack-product-engineer", "accessibility", "wcag-contrast-ratio", "Practice computing accessible color contrast from sRGB channels for design system checks."],
        ["full-stack-product-engineer", "typescript", "describe-tagged-event", "Practice validating tagged API data at a boundary instead of trusting a type assertion."],
        ["full-stack-product-engineer", "react", "stale-response-filter", "Practice protecting client state from out-of-order responses when a user switches queries quickly."],
        ["full-stack-product-engineer", "http", "evaluate-if-none-match", "Practice implementing conditional request header rules for a caching API endpoint."],
        ["full-stack-product-engineer", "analytics", "funnel-event-counts", "Practice deduplicating product events and measuring ordered funnel progress without double counting."],
        ["full-stack-product-engineer", "streaming", "parse-sse-events", "Practice parsing incremental streaming response frames for an AI feature in the browser."],
        ["full-stack-product-engineer", "offline sync", "merge-offline-edits", "Practice resolving concurrent offline edits against a shared base while reporting conflicts."],
    ];

    [Theory]
    [MemberData(nameof(KeywordCases))]
    public void Keyword_maps_to_expected_challenge_and_reason(
        string profileKey,
        string keyword,
        string expectedKey,
        string expectedReason)
    {
        var content = Content(gaps: [Gap("Need practice", keyword)]);

        var recommendations = PrepBriefCodingPlan.Build(profileKey, content);

        var recommendation = Assert.Single(recommendations);
        var view = CodingChallengeCatalog.PublicViews.Single(item => item.Key == expectedKey);
        Assert.Equal(expectedKey, recommendation.ChallengeKey);
        Assert.Equal(view.Title, recommendation.ChallengeTitle);
        Assert.Equal(view.Language, recommendation.Language);
        Assert.Equal(view.Difficulty, recommendation.Difficulty);
        Assert.Equal("Need practice", recommendation.GapTitle);
        Assert.Equal(expectedReason, recommendation.Reason);
        Assert.Null(recommendation.LatestAttempt);
    }

    [Fact]
    public void Keyword_table_covers_every_catalog_challenge_with_matching_profile()
    {
        var rows = KeywordCases().Select(row => new
        {
            Profile = (string)row[0],
            Key = (string)row[2],
            Reason = (string)row[3],
        }).ToList();

        Assert.Equal(
            CodingChallengeCatalog.Challenges.Select(challenge => challenge.Key).OrderBy(key => key).ToArray(),
            rows.Select(row => row.Key).Distinct().OrderBy(key => key).ToArray());
        foreach (var row in rows)
        {
            var challenge = CodingChallengeCatalog.Get(row.Key).Challenge;
            Assert.Equal(challenge.CareerProfileKey, row.Profile);
            Assert.False(string.IsNullOrWhiteSpace(row.Reason));
        }
    }

    [Theory]
    [InlineData("ai-engineer", "Merge-Interval", "merge-intervals")]
    [InlineData("dotnet-backend-engineer", "Back-Off", "retry-delays")]
    [InlineData("ai-engineer", "Nearest   Neighbor", "cosine-similarity")]
    [InlineData("ai-engineer", "Word   Count", "top-k-tokens")]
    [InlineData("dotnet-backend-engineer", "Page  Size", "paginate-window")]
    public void Normalization_preserves_hyphens_and_collapses_whitespace(
        string profileKey,
        string phrase,
        string expectedKey)
    {
        var recommendations = PrepBriefCodingPlan.Build(
            profileKey,
            Content(gaps: [Gap("Need practice", phrase)]));

        var recommendation = Assert.Single(recommendations);
        Assert.Equal(expectedKey, recommendation.ChallengeKey);
        Assert.Equal("Need practice", recommendation.GapTitle);
    }

    [Fact]
    public void Overlap_can_select_text_chunking_after_merge_intervals_was_selected()
    {
        var recommendations = PrepBriefCodingPlan.Build(
            "ai-engineer",
            Content(gaps:
            [
                Gap("Intervals", "merge interval"),
                Gap("Chunking", "overlap"),
            ]));

        Assert.Equal(
            ["merge-intervals", "text-chunk-overlap"],
            recommendations.Select(item => item.ChallengeKey).ToArray());
    }

    [Theory]
    [InlineData("dotnet-backend-engineer", "Take ownership of retry and backoff", "retry-delays")]
    [InlineData("ai-engineer", "Emerging evaluation metrics", "token-f1")]
    // Realistic gap text that also contains a broad word of an earlier challenge ("ai" inside "explain",
    // "detail" or "fail", "sse" inside "assess", or the profile-wide words "reliability", "kubernetes" and "kafka").
    [InlineData("full-stack-product-engineer", "Explain how you check WCAG accessibility contrast", "wcag-contrast-ratio")]
    [InlineData("full-stack-product-engineer", "Improve LCP performance on the product detail page", "rate-core-web-vitals")]
    [InlineData("full-stack-product-engineer", "Assess accessibility contrast in the design system", "wcag-contrast-ratio")]
    [InlineData("platform-sre-engineer", "Site reliability: define SLOs and an error budget in minutes", "error-budget-minutes")]
    [InlineData("platform-sre-engineer", "Improve reliability with burn rate alerts", "slo-window-burn")]
    [InlineData("platform-sre-engineer", "Kubernetes canary rollout decision", "rollout-canary-decision")]
    [InlineData("data-engineer", "Handle late events with watermarks in Kafka", "partition-late-events")]
    [InlineData("dotnet-backend-engineer", "Store a request fingerprint so a retried payment POST gets the replayed response", "idempotency-key-replay")]
    [InlineData("dotnet-backend-engineer", "Use idempotency keys so retried payment POSTs are safe", "idempotency-key-replay")]
    [InlineData("dotnet-backend-engineer", "Remove duplicate rows while keeping their order", "distinct-in-order")]
    public void Tightened_keywords_avoid_false_positive_challenge(
        string profileKey,
        string phrase,
        string expectedKey)
    {
        var recommendation = Assert.Single(
            PrepBriefCodingPlan.Build(profileKey, Content(gaps: [Gap("Need practice", phrase)])));

        Assert.Equal(expectedKey, recommendation.ChallengeKey);
        Assert.Equal("Need practice", recommendation.GapTitle);
    }

    [Theory]
    [InlineData("dotnet-backend-engineer", "A range of improvements", "chunk-by-size")]
    [InlineData("dotnet-backend-engineer", "Limitations of current approach", "chunk-by-size")]
    [InlineData("ai-engineer", "I recall a past project", "cosine-similarity")]
    public void Excluded_broad_words_fall_back_to_first_profile_challenge(
        string profileKey,
        string phrase,
        string fallbackKey)
    {
        var recommendation = Assert.Single(
            PrepBriefCodingPlan.Build(profileKey, Content(gaps: [Gap("Communication", phrase)])));

        Assert.Equal(fallbackKey, recommendation.ChallengeKey);
        Assert.Null(recommendation.GapTitle);
        Assert.Equal("Start with the first challenge for this role.", recommendation.Reason);
    }

    [Fact]
    public void A_single_source_matches_only_the_first_public_order_challenge()
    {
        var recommendations = PrepBriefCodingPlan.Build(
            "dotnet-backend-engineer",
            Content(gaps: [Gap("Need practice", "retry pagination")]));

        var recommendation = Assert.Single(recommendations);
        Assert.Equal("paginate-window", recommendation.ChallengeKey);
        Assert.Equal("Need practice", recommendation.GapTitle);
    }

    [Fact]
    public void Gaps_take_precedence_and_results_are_capped_at_three()
    {
        var recommendations = PrepBriefCodingPlan.Build(
            "dotnet-backend-engineer",
            Content(
                gaps:
                [
                    Gap("Retry gap", "retry"),
                    Gap("Pagination gap", "pagination"),
                    Gap("Idempotency gap", "idempotency"),
                    Gap("Batching gap", "batch"),
                ],
                requirements:
                [
                    Requirement("Embedding", "similarity"),
                ]));

        Assert.Equal(
            ["retry-delays", "paginate-window", "idempotency-key-replay"],
            recommendations.Select(item => item.ChallengeKey).ToArray());
        Assert.Equal(
            ["Retry gap", "Pagination gap", "Idempotency gap"],
            recommendations.Select(item => item.GapTitle).ToArray());
        Assert.All(recommendations, item => Assert.Null(item.LatestAttempt));
    }

    [Fact]
    public void Requirements_fill_remaining_slots_without_duplicating_and_clear_gap_title()
    {
        var recommendations = PrepBriefCodingPlan.Build(
            "dotnet-backend-engineer",
            Content(
                gaps: [Gap("Retry gap", "retry")],
                requirements:
                [
                    Requirement("Retry follow-up", "retry"),
                    Requirement("Pagination requirement", "page size"),
                    Requirement("Deduplication requirement", "distinct values"),
                    Requirement("Batch requirement", "batch"),
                ]));

        Assert.Equal(
            ["retry-delays", "paginate-window", "distinct-in-order"],
            recommendations.Select(item => item.ChallengeKey).ToArray());
        Assert.Equal("Retry gap", recommendations[0].GapTitle);
        Assert.Null(recommendations[1].GapTitle);
        Assert.Null(recommendations[2].GapTitle);
    }

    [Fact]
    public void Requirements_alone_can_produce_recommendations()
    {
        var recommendations = PrepBriefCodingPlan.Build(
            "ai-engineer",
            Content(
                gaps: [Gap("Communication", "stakeholder updates")],
                requirements:
                [
                    Requirement("Vector search", "build embeddings"),
                    Requirement("Evaluation", "compare f1"),
                ]));

        Assert.Equal(
            ["cosine-similarity", "token-f1"],
            recommendations.Select(item => item.ChallengeKey).ToArray());
        Assert.All(recommendations, item => Assert.Null(item.GapTitle));
    }

    [Theory]
    [InlineData("ai-engineer", "retry backoff", "cosine-similarity")]
    [InlineData("dotnet-backend-engineer", "embedding similarity", "chunk-by-size")]
    public void Profile_isolation_never_crosses_tracks(
        string profileKey,
        string phrase,
        string fallbackKey)
    {
        var recommendation = Assert.Single(
            PrepBriefCodingPlan.Build(profileKey, Content(gaps: [Gap("Need practice", phrase)])));

        Assert.Equal(fallbackKey, recommendation.ChallengeKey);
        Assert.Null(recommendation.GapTitle);
        Assert.Equal("Start with the first challenge for this role.", recommendation.Reason);
    }

    [Theory]
    [InlineData("dotnet-backend-engineer", "chunk-by-size")]
    [InlineData("ai-engineer", "cosine-similarity")]
    public void No_match_falls_back_to_first_profile_challenge(string profileKey, string fallbackKey)
    {
        var recommendation = Assert.Single(
            PrepBriefCodingPlan.Build(
                profileKey,
                Content(gaps: [Gap("Communication", "stakeholder updates")])));

        Assert.Equal(fallbackKey, recommendation.ChallengeKey);
        Assert.Null(recommendation.GapTitle);
        Assert.Equal("Start with the first challenge for this role.", recommendation.Reason);
    }

    [Fact]
    public void Unknown_profile_returns_empty()
    {
        var recommendations = PrepBriefCodingPlan.Build(
            "unknown-track",
            Content(gaps: [Gap("Retry gap", "retry backoff")]));

        Assert.Empty(recommendations);
    }

    private static PrepBriefContent Content(
        IReadOnlyList<PrepGapView>? gaps = null,
        IReadOnlyList<PrepRequirementView>? requirements = null) =>
        new(
            "Summary.",
            requirements ?? [],
            gaps ?? [],
            [],
            ["Study action."]);

    private static PrepGapView Gap(string title, string action) =>
        new(title, "high", "Why.", action);

    private static PrepRequirementView Requirement(string requirement, string action) =>
        new(requirement, "required", "gap", "Resume.", "Interview.", action);
}
