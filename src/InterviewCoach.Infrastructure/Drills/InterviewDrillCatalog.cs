namespace InterviewCoach.Infrastructure.Drills;

public sealed record InterviewDrillCatalogEntry(string ProfileKey, string DrillId, string CompetencyKey);

public static class InterviewDrillCatalog
{
    public static IReadOnlyList<InterviewDrillCatalogEntry> Entries { get; } =
    [
        new("dotnet-backend-engineer", "dotnet-async-threadpool", "dotnet.async-concurrency"),
        new("dotnet-backend-engineer", "dotnet-ef-n-plus-one", "dotnet.efcore-data-access"),
        new("dotnet-backend-engineer", "dotnet-idempotent-payment", "dotnet.consistency-idempotency"),
        new("ai-engineer", "ai-rag-retrieval-quality", "ai.retrieval-search"),
        new("ai-engineer", "ai-prompt-injection-support-agent", "ai.prompt-injection-privacy"),
        new("ai-engineer", "ai-eval-release-decision", "ai.offline-online-evaluation"),
        new("cloud-solutions-architect", "cloud-multi-region-failover", "cloud.resilience-dr"),
        new("cloud-solutions-architect", "cloud-landing-zone-team-autonomy", "cloud.identity-governance"),
        new("cloud-solutions-architect", "cloud-cost-spike", "cloud.cost-finops"),
        new("data-engineer", "data-late-arriving-reconciliation", "data.streaming-late-data-reconciliation"),
        new("data-engineer", "data-idempotent-pipeline-retries", "data.pipeline-reliability"),
        new("data-engineer", "data-subscription-mrr-model", "data.dimensional-modeling"),
        new("ml-platform-engineer", "ml-inference-latency-cost", "ml.inference-cost-latency"),
        new("ml-platform-engineer", "ml-release-gates", "ml.eval-driven-release-gates"),
        new("ml-platform-engineer", "ml-gpu-scheduling", "ml.kubernetes-gpu-ops"),
        new("platform-sre-engineer", "sre-slo-error-budget", "platform.slo-error-budgets"),
        new("platform-sre-engineer", "sre-first-30-minutes-outage", "platform.incident-response-rca"),
        new("platform-sre-engineer", "sre-safe-deploys", "platform.release-engineering"),
        new("security-engineer", "security-pdf-upload-threat-model", "security.threat-modeling"),
        new("security-engineer", "security-llm-assistant-rollout", "security.ai-security"),
        new("security-engineer", "security-leaked-api-key", "security.incident-response"),
        new("engineering-manager", "em-performance-conversation", "engineering.people-management"),
        new("engineering-manager", "em-delivery-risk", "engineering.delivery-risk"),
        new("engineering-manager", "em-hiring-plan", "engineering.hiring-team-building"),
        new("engineering-manager", "em-ai-assistant-rollout", "engineering.ai-native-engineering"),
    ];

    private static readonly HashSet<string> ProfileKeys =
        new(Entries.Select(entry => entry.ProfileKey), StringComparer.Ordinal);

    private static readonly Dictionary<(string ProfileKey, string DrillId), InterviewDrillCatalogEntry> ByKey =
        Entries.ToDictionary(entry => (entry.ProfileKey, entry.DrillId));

    public static bool HasProfile(string? profileKey) =>
        profileKey is not null && ProfileKeys.Contains(profileKey);

    public static InterviewDrillCatalogEntry? Find(string? profileKey, string? drillId)
    {
        if (profileKey is null || drillId is null)
        {
            return null;
        }

        return ByKey.GetValueOrDefault((profileKey, drillId));
    }
}
