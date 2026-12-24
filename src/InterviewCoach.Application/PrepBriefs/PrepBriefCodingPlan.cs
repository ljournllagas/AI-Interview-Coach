using InterviewCoach.Application.Coding;

namespace InterviewCoach.Application.PrepBriefs;

public static class PrepBriefCodingPlan
{
    private const string FallbackReason = "Start with the first challenge for this role.";

    private static readonly IReadOnlyList<TopicRule> Rules =
    [
        new(
            "cosine-similarity",
            "ai-engineer",
            ["cosine", "similarity", "embedding", "vector", "semantic", "retrieval", "nearest neighbor"],
            "Practice embedding similarity and vector ranking."),
        new(
            "merge-intervals",
            "ai-engineer",
            ["interval", "overlap", "merge interval", "merge-interval", "calendar"],
            "Practice merging overlapping ranges."),
        new(
            "token-f1",
            "ai-engineer",
            ["f1", "precision", "metric", "evaluation", "benchmark", "accuracy"],
            "Practice evaluation metrics and token overlap."),
        new(
            "top-k-tokens",
            "ai-engineer",
            ["token", "top-k", "top k", "topk", "frequency", "word count", "text processing"],
            "Practice token counting and top-k ranking."),
        new(
            "chunk-by-size",
            "dotnet-backend-engineer",
            ["chunk", "batch", "partition", "paging"],
            "Practice chunking and batching values."),
        new(
            "distinct-in-order",
            "dotnet-backend-engineer",
            ["dedup", "duplicate", "distinct", "unique"],
            "Practice deduplication and ordering."),
        new(
            "paginate-window",
            "dotnet-backend-engineer",
            ["paginat", "page size", "page-size", "offset", "skip", "page number"],
            "Practice pagination windows and boundary handling."),
        new(
            "retry-delays",
            "dotnet-backend-engineer",
            ["retry", "backoff", "back-off", "delay", "resilien", "transient"],
            "Practice retry and backoff schedules."),
        new(
            "group-totals",
            "dotnet-backend-engineer",
            ["group by", "group totals", "aggregate", "sum by", "having"],
            "Practice grouping and aggregating rows."),
        new(
            "rate-limit-window",
            "dotnet-backend-engineer",
            ["rate limit", "rate-limit", "throttl", "sliding window", "quota window"],
            "Practice sliding-window rate limiting."),
        new(
            "reciprocal-rank-fusion",
            "ai-engineer",
            ["reciprocal", "rank fusion", "rrf", "rerank", "re-rank", "fusion"],
            "Practice reciprocal-rank fusion for hybrid retrieval."),
        new(
            "text-chunk-overlap",
            "ai-engineer",
            ["chunk", "overlap", "split text", "chunking", "text splitting"],
            "Practice overlapping text chunking."),
        new(
            "allocate-cost",
            "cloud-solutions-architect",
            ["allocate", "cost allocation", "budget split", "split budget", "largest remainder", "shared cost"],
            "Practice allocating shared costs by weight."),
        new(
            "partition-late-events",
            "data-engineer",
            ["watermark", "late event", "lateness", "event time", "streaming window"],
            "Practice partitioning late streaming events."),
        new(
            "normalize-features",
            "ml-platform-engineer",
            ["normalize", "min-max", "min max", "feature scaling", "scale features"],
            "Practice min-max feature scaling."),
        new(
            "error-budget-minutes",
            "platform-sre-engineer",
            ["error budget", "slo", "downtime", "availability budget", "minutes of downtime"],
            "Practice converting SLO targets into error budgets."),
        new(
            "redact-query-secrets",
            "security-engineer",
            ["redact", "query secret", "sensitive parameter", "mask url", "api key", "log redaction"],
            "Practice redacting secrets from URLs."),
        new(
            "idempotency-key-replay",
            "dotnet-backend-engineer",
            ["idempot", "request fingerprint", "replayed response", "in-flight retry"],
            "Practice replaying stored responses and rejecting reused idempotency keys."),
        new(
            "keyset-page-filter",
            "dotnet-backend-engineer",
            ["keyset", "cursor pagination", "composite cursor"],
            "Practice keyset pagination with composite cursors."),
        new(
            "outbox-dispatch-plan",
            "dotnet-backend-engineer",
            ["outbox", "dead letter", "due messages"],
            "Practice dispatching due outbox messages."),
        new(
            "eval-pass-at-k",
            "ai-engineer",
            ["pass@k", "pass at k", "sampling evaluation"],
            "Practice pass@k evaluation estimates."),
        new(
            "tool-loop-budget",
            "ai-engineer",
            ["tool loop", "tool budget", "agent tool", "mcp tool"],
            "Practice bounded tool-call loops."),
        new(
            "select-standby-region",
            "cloud-solutions-architect",
            ["failover region", "standby region", "multi-region failover"],
            "Practice selecting a healthy standby region."),
        new(
            "untagged-resources",
            "cloud-solutions-architect",
            ["untagged", "tag policy", "required tags"],
            "Practice finding resources missing required tags."),
        new(
            "schema-drift-fields",
            "data-engineer",
            ["schema drift", "schema mismatch", "schema evolution"],
            "Practice detecting schema drift fields."),
        new(
            "upsert-latest-rows",
            "data-engineer",
            ["upsert", "latest row", "deduplicate rows"],
            "Practice upserting the latest row per key."),
        new(
            "probability-log-loss",
            "ml-platform-engineer",
            ["log loss", "log-loss", "cross entropy"],
            "Practice binary log-loss scoring."),
        new(
            "prune-stale-versions",
            "ml-platform-engineer",
            ["prune", "stale version", "model registry", "registry cleanup"],
            "Practice pruning stale model versions."),
        new(
            "rollout-canary-decision",
            "platform-sre-engineer",
            ["canary", "rollout decision", "progressive rollout"],
            "Practice canary rollout decisions."),
        new(
            "slo-window-burn",
            "platform-sre-engineer",
            ["burn rate", "burn-rate", "burn alert"],
            "Practice SLO burn-rate calculations."),
        new(
            "required-scope-gaps",
            "security-engineer",
            ["scope gap", "oauth scope", "missing scope"],
            "Practice checking missing OAuth scopes."),
        new(
            "rotate-due-keys",
            "security-engineer",
            ["key rotation", "rotate key", "key age"],
            "Practice scheduling key rotation."),
        new(
            "plan-failover-cutover",
            "cloud-solutions-architect",
            ["failover cutover", "cutover wave", "dependency wave"],
            "Practice planning failover cutover waves."),
        new(
            "streaming-window-totals",
            "data-engineer",
            ["tumbling window", "window totals", "event dedupe"],
            "Practice deduplicating and totaling event-time windows."),
        new(
            "reliability-calibration-error",
            "ml-platform-engineer",
            ["calibration error", "expected calibration", "calibration"],
            "Practice computing expected calibration error."),
        new(
            "merged-downtime-minutes",
            "platform-sre-engineer",
            ["outage interval", "merge outage intervals", "clip outage intervals"],
            "Practice clipping and merging outage intervals."),
        new(
            "verify-audit-chain",
            "security-engineer",
            ["audit chain", "hash chain", "tamper evident log"],
            "Practice verifying tamper-evident audit hash chains."),
        new(
            "rate-core-web-vitals",
            "full-stack-product-engineer",
            ["performance", "core web vitals", "lcp", "inp", "cls"],
            "Practice classifying Core Web Vitals metrics against published threshold bands for a page audit."),
        new(
            "wcag-contrast-ratio",
            "full-stack-product-engineer",
            ["accessibility", "wcag", "contrast", "color", "design system"],
            "Practice computing accessible color contrast from sRGB channels for design system checks."),
        new(
            "describe-tagged-event",
            "full-stack-product-engineer",
            ["typescript", "types", "json", "validation", "api contract"],
            "Practice validating tagged API data at a boundary instead of trusting a type assertion."),
        new(
            "stale-response-filter",
            "full-stack-product-engineer",
            ["react", "client state", "data fetching", "race conditions", "caching"],
            "Practice protecting client state from out-of-order responses when a user switches queries quickly."),
        new(
            "evaluate-if-none-match",
            "full-stack-product-engineer",
            ["http", "etag", "caching", "headers"],
            "Practice implementing conditional request header rules for a caching API endpoint."),
        new(
            "funnel-event-counts",
            "full-stack-product-engineer",
            ["analytics", "funnel", "product events", "product metrics", "deduplication"],
            "Practice deduplicating product events and measuring ordered funnel progress without double counting."),
        new(
            "parse-sse-events",
            "full-stack-product-engineer",
            ["streaming", "server-sent events", "event stream", "ai feature", "ai response", "parsing"],
            "Practice parsing incremental streaming response frames for an AI feature in the browser."),
        new(
            "merge-offline-edits",
            "full-stack-product-engineer",
            ["offline sync", "conflict resolution", "three-way merge", "realtime", "collaboration"],
            "Practice resolving concurrent offline edits against a shared base while reporting conflicts."),
        new(
            "poisson-pmf",
            "data-scientist",
            ["probability", "poisson", "distribution", "count", "statistics"],
            "Practice computing Poisson count probabilities for steady arrival-rate questions."),
        new(
            "missingness-summary",
            "data-scientist",
            ["exploratory analysis", "missing data", "data quality"],
            "Practice summarizing missingness per column before cleaning or modeling."),
        new(
            "sample-ratio-pvalue",
            "data-scientist",
            ["experiment", "sample ratio mismatch", "a/b test", "chi-square", "p-value"],
            "Practice testing experiment arm counts for sample ratio mismatch before trusting a readout."),
        new(
            "guardrail-launch-decision",
            "data-scientist",
            ["metrics", "guardrails", "experiment decision", "launch", "measurement"],
            "Practice applying a primary metric threshold alongside guardrail metric thresholds."),
        new(
            "past-only-group-mean",
            "data-scientist",
            ["feature engineering", "feature leakage", "rolling average", "time series"],
            "Practice building leakage-safe trailing features using only past rows."),
        new(
            "cohen-kappa-agreement",
            "data-scientist",
            ["annotator agreement", "cohen kappa", "labeling", "text analysis", "evaluation"],
            "Practice computing chance-corrected annotator agreement before trusting text labels."),
        new(
            "shapley-attributions",
            "data-scientist",
            ["explainability", "shapley", "feature importance", "model interpretability"],
            "Practice computing exact Shapley attributions over a small cooperative game for model explanations."),
        new(
            "item-based-recommendations",
            "data-scientist",
            ["recommender systems", "collaborative filtering", "ranking", "cosine similarity", "recommendations"],
            "Practice scoring unseen items with item-based collaborative filtering for a ranking."),
        new(
            "canonical-field-names",
            "forward-deployed-ai-engineer",
            ["customer data", "data onboarding", "field mapping"],
            "Practice normalizing messy customer spreadsheet headers before onboarding data."),
        new(
            "agent-allowed-path",
            "forward-deployed-ai-engineer",
            ["agent safety", "path traversal", "least privilege"],
            "Practice guarding an agent file tool against path traversal escapes."),
        new(
            "oidc-claim-checks",
            "forward-deployed-ai-engineer",
            ["single sign-on", "identity provider", "token validation"],
            "Practice validating customer identity token claims during single sign-on setup."),
        new(
            "wilson-lower-bound",
            "forward-deployed-ai-engineer",
            ["evaluation", "expert review", "release gate", "confidence interval"],
            "Practice computing a small-sample lower bound before a customer release gate."),
        new(
            "workflow-efficiency",
            "forward-deployed-ai-engineer",
            ["customer discovery", "workflow mapping", "process efficiency", "bottleneck"],
            "Practice quantifying an observed customer workflow's waste and bottleneck."),
        new(
            "trace-error-origin",
            "forward-deployed-ai-engineer",
            ["field debugging", "distributed tracing", "incident response"],
            "Practice finding the originating error span from exported customer traces."),
        new(
            "mmr-selection",
            "forward-deployed-ai-engineer",
            ["knowledge grounding", "retrieval", "passage selection", "diversity"],
            "Practice reranking customer knowledge passages for relevance and non-redundancy."),
        new(
            "critical-path",
            "forward-deployed-ai-engineer",
            ["delivery leadership", "critical path", "project planning", "dependency"],
            "Practice computing the critical path and slack for a slipping customer plan."),
        new(
            "cidr-overlap-pairs",
            "cloud-solutions-architect",
            ["azure networking", "cidr", "subnet", "ip address plan", "network architecture"],
            "Practice validating IPv4 subnet plans before deploying hub and spoke networks."),
        new(
            "w3c-traceparent-parse",
            "cloud-solutions-architect",
            ["distributed tracing", "trace context", "observability", "w3c", "telemetry"],
            "Practice validating W3C trace context headers before correlating distributed traces."),
        new(
            "inbound-rule-match",
            "cloud-solutions-architect",
            ["network security", "firewall rules", "zero trust", "segmentation", "azure networking"],
            "Practice evaluating prioritized inbound allow and deny rules for segmented workloads."),
        new(
            "ai-failover-capacity",
            "cloud-solutions-architect",
            ["ai failover", "ai capacity", "model capacity", "data residency"],
            "Practice planning priority-based AI failover traffic with region capacity and residency limits."),
        new(
            "scd2-lookup",
            "data-engineer",
            ["slowly changing dimension", "dimensional modeling", "data warehouse"],
            "Practice resolving historical dimension versions for point-in-time reporting."),
        new(
            "consumer-lag",
            "data-engineer",
            ["consumer lag", "consumer group lag", "kafka lag", "partition lag"],
            "Practice computing consumer group lag across Kafka partitions."),
        new(
            "execution-waves",
            "data-engineer",
            ["pipeline orchestration", "dag scheduling", "airflow"],
            "Practice grouping dependency-bound pipeline tasks into deterministic execution waves."),
        new(
            "point-in-time-features",
            "data-engineer",
            ["point in time join", "feature store", "ml data", "data leakage"],
            "Practice building leak-free feature snapshots for machine learning events."),
        new(
            "temperature-softmax",
            "ml-platform-engineer",
            ["softmax", "logits", "temperature", "calibration"],
            "Practice numerically stable softmax with temperature scaling."),
        new(
            "trim-chat-history",
            "ml-platform-engineer",
            ["token budget", "chat history", "context window", "llm gateway"],
            "Practice trimming chat history to a token budget."),
        new(
            "schedule-gpu-jobs",
            "ml-platform-engineer",
            ["gpu scheduling", "gpu capacity", "gpu cluster"],
            "Practice prioritizing and placing GPU jobs on nodes."),
        new(
            "continuous-batch-plan",
            "ml-platform-engineer",
            ["continuous batching", "kv cache", "inference serving", "scheduler"],
            "Practice planning continuous batching under KV cache and batch limits."),
        new(
            "deployment-rollout-limits",
            "platform-sre-engineer",
            ["rolling update", "maxsurge", "max surge", "maxunavailable", "max unavailable"],
            "Practice resolving Kubernetes rolling update limits from integers and percentages."),
        new(
            "circuit-breaker-events",
            "platform-sre-engineer",
            ["circuit breaker", "circuit breaking", "fail fast", "resilience"],
            "Practice simulating circuit breaker state transitions over call attempts and cooldowns."),
        new(
            "route-table-lookup",
            "platform-sre-engineer",
            ["cloud networking", "routing", "cidr"],
            "Practice choosing the longest prefix match in an IPv4 route table."),
        new(
            "network-policy-allows",
            "platform-sre-engineer",
            ["network policy", "platform security", "multi-tenancy"],
            "Practice evaluating Kubernetes NetworkPolicy isolation and additive allow rules."),
        new(
            "s3-public-exposure",
            "security-engineer",
            ["cloud security", "cspm", "s3", "public access", "cloud posture"],
            "Practice evaluating S3 public exposure with Block Public Access settings."),
        new(
            "semver-advisory-range",
            "security-engineer",
            ["third-party risk", "supply chain", "semver", "dependency"],
            "Practice matching dependency versions against advisory ranges."),
        new(
            "restricted-pod-controls",
            "security-engineer",
            ["container security", "pod security", "iac", "hardening"],
            "Practice auditing container security contexts against hardening controls."),
        new(
            "cvss-base-score",
            "security-engineer",
            ["vulnerability management", "cvss", "risk scoring", "triage"],
            "Practice computing CVSS v3.1 base scores."),
    ];

    public static IReadOnlyList<PrepBriefCodingRecommendationView> Build(
        string careerProfileKey,
        PrepBriefContent content)
    {
        var views = CodingChallengeCatalog.PublicViews
            .Where(view => view.CareerProfileKey == careerProfileKey)
            .ToList();
        if (views.Count == 0)
        {
            return [];
        }

        var rulesByKey = Rules
            .Where(rule => rule.CareerProfileKey == careerProfileKey)
            .ToDictionary(rule => rule.ChallengeKey, StringComparer.Ordinal);
        var selected = new List<PrepBriefCodingRecommendationView>(3);

        void TryAdd(string? gapTitle, string rawText)
        {
            if (selected.Count == 3)
            {
                return;
            }

            var normalized = Normalize(rawText);
            foreach (var view in views)
            {
                if (selected.Any(item => item.ChallengeKey == view.Key)
                    || !rulesByKey.TryGetValue(view.Key, out var rule)
                    || !rule.Keywords.Any(keyword => normalized.Contains(keyword, StringComparison.Ordinal)))
                {
                    continue;
                }

                selected.Add(new PrepBriefCodingRecommendationView(
                    view.Key,
                    view.Title,
                    view.Language,
                    view.Difficulty,
                    gapTitle,
                    rule.Reason,
                    LatestAttempt: null));
                return;
            }
        }

        foreach (var gap in content.Gaps)
        {
            TryAdd(gap.Title, $"{gap.Title} {gap.Why} {gap.Action}");
            if (selected.Count == 3)
            {
                break;
            }
        }

        if (selected.Count < 3)
        {
            foreach (var requirement in content.Requirements)
            {
                TryAdd(null, $"{requirement.Requirement} {requirement.Action}");
                if (selected.Count == 3)
                {
                    break;
                }
            }
        }

        if (selected.Count == 0)
        {
            var first = views[0];
            selected.Add(new PrepBriefCodingRecommendationView(
                first.Key,
                first.Title,
                first.Language,
                first.Difficulty,
                GapTitle: null,
                FallbackReason,
                LatestAttempt: null));
        }

        return selected;
    }

    private static string Normalize(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();

    private sealed record TopicRule(
        string ChallengeKey,
        string CareerProfileKey,
        IReadOnlyList<string> Keywords,
        string Reason);
}
