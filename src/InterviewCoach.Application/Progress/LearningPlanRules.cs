namespace InterviewCoach.Application.Progress;

public sealed record LearningEvidence(string Source, int? Score, DateTimeOffset OccurredAt);

public sealed record LearningMasteryResult(
    string Mastery,
    int? MasteryScore,
    int EvidenceCount,
    int InterviewEvidenceCount,
    int DrillEvidenceCount,
    int CodingEvidenceCount,
    DateTimeOffset? LastPracticedAt,
    DateTimeOffset? NextReviewAt,
    bool ReviewDue);

public sealed record LearningPlanCompetencySource(
    string CompetencyKey,
    string DisplayName,
    string Category,
    decimal CoverageWeight,
    int SortOrder,
    IReadOnlyList<string> SkillKeys);

public sealed record LearningPlanRankedCompetency(
    string CompetencyKey,
    string DisplayName,
    string Category,
    decimal CoverageWeight,
    decimal Priority,
    int AssessedSkillCount,
    int SkillCount,
    int SortOrder);

public static class LearningPlanRules
{
    public const string SourceInterview = "interview";

    public const string SourcePracticeDrill = "practice_drill";

    public const string SourceCodingLab = "coding_lab";

    public const string NotStarted = "not_started";

    public const string Developing = "developing";

    public const string Proficient = "proficient";

    private static readonly IReadOnlyDictionary<(string ProfileKey, string ChallengeKey), string> ChallengeCompetencies =
        new Dictionary<(string, string), string>
        {
            [("dotnet-backend-engineer", "chunk-by-size")] = "dotnet.csharp-type-system",
            [("dotnet-backend-engineer", "distinct-in-order")] = "dotnet.code-quality-review",
            [("dotnet-backend-engineer", "group-totals")] = "dotnet.sql-query-performance",
            [("dotnet-backend-engineer", "idempotency-key-replay")] = "dotnet.consistency-idempotency",
            [("dotnet-backend-engineer", "keyset-page-filter")] = "dotnet.efcore-data-access",
            [("dotnet-backend-engineer", "outbox-dispatch-plan")] = "dotnet.messaging-async-workflows",
            [("dotnet-backend-engineer", "paginate-window")] = "dotnet.api-design-validation",
            [("dotnet-backend-engineer", "rate-limit-window")] = "dotnet.service-architecture",
            [("dotnet-backend-engineer", "retry-delays")] = "dotnet.performance-reliability",
            [("ai-engineer", "cosine-similarity")] = "ai.retrieval-search",
            [("ai-engineer", "eval-pass-at-k")] = "ai.offline-online-evaluation",
            [("ai-engineer", "merge-intervals")] = "ai.python-engineering",
            [("ai-engineer", "reciprocal-rank-fusion")] = "ai.retrieval-search",
            [("ai-engineer", "text-chunk-overlap")] = "ai.rag-ingestion-chunking",
            [("ai-engineer", "token-f1")] = "ai.offline-online-evaluation",
            [("ai-engineer", "tool-loop-budget")] = "ai.mcp-agent-protocols",
            [("ai-engineer", "top-k-tokens")] = "ai.python-engineering",
            [("cloud-solutions-architect", "allocate-cost")] = "cloud.cost-finops",
            [("cloud-solutions-architect", "plan-failover-cutover")] = "cloud.resilience-dr",
            [("cloud-solutions-architect", "select-standby-region")] = "cloud.resilience-dr",
            [("cloud-solutions-architect", "untagged-resources")] = "cloud.identity-governance",
            [("data-engineer", "partition-late-events")] = "data.streaming-late-data-reconciliation",
            [("data-engineer", "schema-drift-fields")] = "data.data-contracts-mesh",
            [("data-engineer", "upsert-latest-rows")] = "data.data-quality",
            [("data-engineer", "streaming-window-totals")] = "data.streaming-late-data-reconciliation",
            [("ml-platform-engineer", "normalize-features")] = "ml.ml-fundamentals",
            [("ml-platform-engineer", "probability-log-loss")] = "ml.train-evaluate",
            [("ml-platform-engineer", "prune-stale-versions")] = "ml.mlops-lifecycle",
            [("ml-platform-engineer", "reliability-calibration-error")] = "ml.train-evaluate",
            [("platform-sre-engineer", "error-budget-minutes")] = "platform.slo-error-budgets",
            [("platform-sre-engineer", "merged-downtime-minutes")] = "platform.slo-error-budgets",
            [("platform-sre-engineer", "rollout-canary-decision")] = "platform.release-engineering",
            [("platform-sre-engineer", "slo-window-burn")] = "platform.slo-error-budgets",
            [("security-engineer", "redact-query-secrets")] = "security.secure-coding",
            [("security-engineer", "required-scope-gaps")] = "security.identity-access",
            [("security-engineer", "rotate-due-keys")] = "security.cryptography-data",
            [("security-engineer", "verify-audit-chain")] = "security.detection-monitoring",
            [("full-stack-product-engineer", "rate-core-web-vitals")] = "full.web-performance",
            [("full-stack-product-engineer", "wcag-contrast-ratio")] = "full.web-accessibility",
            [("full-stack-product-engineer", "describe-tagged-event")] = "full.typescript-types",
            [("full-stack-product-engineer", "stale-response-filter")] = "full.client-data-state",
            [("full-stack-product-engineer", "evaluate-if-none-match")] = "full.api-contracts",
            [("full-stack-product-engineer", "funnel-event-counts")] = "full.product-analytics-experiments",
            [("full-stack-product-engineer", "parse-sse-events")] = "full.ai-product-features",
            [("full-stack-product-engineer", "merge-offline-edits")] = "full.realtime-collaboration",
            [("data-scientist", "poisson-pmf")] = "data.probability-foundations",
            [("data-scientist", "missingness-summary")] = "data.exploratory-analysis",
            [("data-scientist", "sample-ratio-pvalue")] = "data.experiment-analysis",
            [("data-scientist", "guardrail-launch-decision")] = "data.metric-design",
            [("data-scientist", "past-only-group-mean")] = "data.feature-leakage",
            [("data-scientist", "cohen-kappa-agreement")] = "data.text-llm-analysis",
            [("data-scientist", "shapley-attributions")] = "data.explainability-fairness",
            [("data-scientist", "item-based-recommendations")] = "data.recommendation-ranking",
            [("forward-deployed-ai-engineer", "canonical-field-names")] = "forward.customer-data-onboarding",
            [("forward-deployed-ai-engineer", "agent-allowed-path")] = "forward.agent-safety-controls",
            [("forward-deployed-ai-engineer", "oidc-claim-checks")] = "forward.identity-access",
            [("forward-deployed-ai-engineer", "wilson-lower-bound")] = "forward.customer-evaluation",
            [("forward-deployed-ai-engineer", "workflow-efficiency")] = "forward.customer-discovery",
            [("forward-deployed-ai-engineer", "trace-error-origin")] = "forward.field-debugging",
            [("forward-deployed-ai-engineer", "mmr-selection")] = "forward.knowledge-grounding",
            [("forward-deployed-ai-engineer", "critical-path")] = "forward.delivery-leadership",
            [("cloud-solutions-architect", "cidr-overlap-pairs")] = "cloud.network-architecture",
            [("cloud-solutions-architect", "w3c-traceparent-parse")] = "cloud.operability-slo",
            [("cloud-solutions-architect", "inbound-rule-match")] = "cloud.zero-trust-security",
            [("cloud-solutions-architect", "ai-failover-capacity")] = "cloud.multi-region-ai-resilience",
            [("data-engineer", "scd2-lookup")] = "data.dimensional-modeling",
            [("data-engineer", "consumer-lag")] = "data.streaming-ingestion",
            [("data-engineer", "execution-waves")] = "data.pipeline-orchestration",
            [("data-engineer", "point-in-time-features")] = "data.ml-data-readiness",
            [("ml-platform-engineer", "temperature-softmax")] = "ml.deep-learning",
            [("ml-platform-engineer", "trim-chat-history")] = "ml.llm-platform-services",
            [("ml-platform-engineer", "schedule-gpu-jobs")] = "ml.kubernetes-gpu-ops",
            [("ml-platform-engineer", "continuous-batch-plan")] = "ml.serving-inference",
            [("platform-sre-engineer", "deployment-rollout-limits")] = "platform.kubernetes",
            [("platform-sre-engineer", "circuit-breaker-events")] = "platform.reliability-patterns",
            [("platform-sre-engineer", "route-table-lookup")] = "platform.cloud-networking",
            [("platform-sre-engineer", "network-policy-allows")] = "platform.platform-security",
            [("security-engineer", "s3-public-exposure")] = "security.cloud-posture",
            [("security-engineer", "semver-advisory-range")] = "security.third-party-risk",
            [("security-engineer", "restricted-pod-controls")] = "security.iac-container-security",
            [("security-engineer", "cvss-base-score")] = "security.vulnerability-exposure",
        };

    public static string? CompetencyForChallenge(string profileKey, string challengeKey) =>
        ChallengeCompetencies.TryGetValue((profileKey, challengeKey), out var competencyKey)
            ? competencyKey
            : null;

    public static IReadOnlyList<LearningPlanRankedCompetency> RankSuggestions(
        IReadOnlyList<LearningPlanCompetencySource> competencies,
        IReadOnlyDictionary<string, int> proficiencyRanks,
        IReadOnlySet<string> excludedKeys,
        int limit = 3)
    {
        ArgumentNullException.ThrowIfNull(competencies);
        ArgumentNullException.ThrowIfNull(proficiencyRanks);
        ArgumentNullException.ThrowIfNull(excludedKeys);
        if (limit <= 0)
        {
            return [];
        }

        var ranked = new List<LearningPlanRankedCompetency>();
        foreach (var competency in competencies)
        {
            if (excludedKeys.Contains(competency.CompetencyKey)
                || competency.SkillKeys is null
                || competency.SkillKeys.Count == 0)
            {
                continue;
            }

            var totalGap = 0m;
            var assessed = 0;
            foreach (var skillKey in competency.SkillKeys)
            {
                var rank = proficiencyRanks.TryGetValue(skillKey, out var value)
                    ? Math.Clamp(value, 0, 5)
                    : 0;
                if (rank > 0)
                {
                    assessed++;
                }

                totalGap += (5m - rank) / 5m;
            }

            var averageGap = totalGap / competency.SkillKeys.Count;
            var priority = Round6(competency.CoverageWeight * averageGap);
            if (priority <= 0)
            {
                continue;
            }

            ranked.Add(new LearningPlanRankedCompetency(
                competency.CompetencyKey,
                competency.DisplayName,
                competency.Category,
                competency.CoverageWeight,
                priority,
                assessed,
                competency.SkillKeys.Count,
                competency.SortOrder));
        }

        return ranked
            .OrderByDescending(item => item.Priority)
            .ThenByDescending(item => item.CoverageWeight)
            .ThenBy(item => item.SortOrder)
            .ThenBy(item => item.CompetencyKey, StringComparer.Ordinal)
            .Take(limit)
            .ToList();
    }

    public static TimeSpan ReviewInterval(int evidenceCount, int? score) =>
        evidenceCount < 2
            ? TimeSpan.FromDays(1)
            : score is null or < 70
                ? TimeSpan.FromDays(2)
                : TimeSpan.FromDays(7);

    public static LearningMasteryResult ComputeMastery(
        IReadOnlyList<LearningEvidence> evidence,
        DateTimeOffset now,
        DateTimeOffset? lastReviewedAt = null)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        if (evidence.Count == 0)
        {
            return new LearningMasteryResult(NotStarted, null, 0, 0, 0, 0, null, null, false);
        }

        var scored = evidence
            .Where(item => item.Score is not null)
            .Select(item => (decimal)item.Score!.Value)
            .ToList();
        int? score = scored.Count == 0
            ? null
            : RoundScore(scored.Average());
        var last = evidence.Max(item => item.OccurredAt);
        var effectiveLast = lastReviewedAt is { } reviewed && reviewed > last ? reviewed : last;
        var next = effectiveLast + ReviewInterval(evidence.Count, score);
        var proficient = evidence.Count >= 2 && score >= 70;
        return new LearningMasteryResult(
            proficient ? Proficient : Developing,
            score,
            evidence.Count,
            evidence.Count(item => item.Source == SourceInterview),
            evidence.Count(item => item.Source == SourcePracticeDrill),
            evidence.Count(item => item.Source == SourceCodingLab),
            last,
            next,
            now >= next);
    }

    public static int CodingScore(int passedTests, int totalTests, string status)
    {
        if (totalTests > 0)
        {
            return Math.Clamp(
                RoundScore(100m * Math.Clamp(passedTests, 0, totalTests) / totalTests),
                0,
                100);
        }

        return status == "passed" ? 100 : 0;
    }

    public static decimal Round6(decimal value) =>
        Math.Round(value, 6, MidpointRounding.AwayFromZero);

    public static int RoundScore(decimal value) =>
        Math.Clamp((int)Math.Round(value, 0, MidpointRounding.AwayFromZero), 0, 100);
}
