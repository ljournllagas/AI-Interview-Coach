namespace InterviewCoach.Infrastructure.Drills;

public sealed record InterviewDrillCatalogEntry(string ProfileKey, string DrillId, string CompetencyKey, string Title);

public static class InterviewDrillCatalog
{
    public static IReadOnlyList<InterviewDrillCatalogEntry> Entries { get; } =
    [
        new("dotnet-backend-engineer", "dotnet-async-threadpool", "dotnet.async-concurrency", "Async all the way under load"),
        new("dotnet-backend-engineer", "dotnet-ef-n-plus-one", "dotnet.efcore-data-access", "Diagnosing an N+1 query"),
        new("dotnet-backend-engineer", "dotnet-idempotent-payment", "dotnet.consistency-idempotency", "Idempotent POST for payments"),
        new("dotnet-backend-engineer", "dotnet-memory-leak-gc", "dotnet.memory-gc", "Tracking down a memory leak in a long-running service"),
        new("dotnet-backend-engineer", "dotnet-di-singleton-scope", "dotnet.aspnet-pipeline-di", "A singleton holds a scoped service"),
        new("ai-engineer", "ai-rag-retrieval-quality", "ai.retrieval-search", "A confidently wrong RAG answer"),
        new("ai-engineer", "ai-prompt-injection-support-agent", "ai.prompt-injection-privacy", "Securing a tool-calling support agent"),
        new("ai-engineer", "ai-eval-release-decision", "ai.offline-online-evaluation", "Deciding whether to ship a new model or prompt"),
        new("ai-engineer", "ai-agent-loop-recovery", "ai.agent-patterns", "Keeping an agent loop recoverable"),
        new("ai-engineer", "ai-grounded-citations", "ai.grounding-citations", "Grounded answers that cite the right source"),
        new("cloud-solutions-architect", "cloud-multi-region-failover", "cloud.resilience-dr", "Multi-region recovery with RTO 15 / RPO 5"),
        new("cloud-solutions-architect", "cloud-landing-zone-team-autonomy", "cloud.identity-governance", "Landing zone with guardrails"),
        new("cloud-solutions-architect", "cloud-cost-spike", "cloud.cost-finops", "Investigating a 40% cost spike"),
        new("cloud-solutions-architect", "cloud-hub-spoke-connectivity", "cloud.network-architecture", "Hub-and-spoke network that still scales"),
        new("cloud-solutions-architect", "cloud-platform-observability", "cloud.operability-slo", "Observability for a multi-service platform"),
        new("data-engineer", "data-late-arriving-reconciliation", "data.streaming-late-data-reconciliation", "Late data and batch reconciliation"),
        new("data-engineer", "data-idempotent-pipeline-retries", "data.pipeline-reliability", "Safe reruns when a pipeline fails halfway"),
        new("data-engineer", "data-subscription-mrr-model", "data.dimensional-modeling", "Modeling subscription revenue changes"),
        new("data-engineer", "data-quality-silent-failures", "data.data-quality", "Catching silent data quality failures"),
        new("data-engineer", "data-access-governance-catalog", "data.governance-catalog", "Governing data access without slowing teams"),
        new("ml-platform-engineer", "ml-inference-latency-cost", "ml.inference-cost-latency", "Cut serving latency and GPU cost"),
        new("ml-platform-engineer", "ml-release-gates", "ml.eval-driven-release-gates", "Release gates for models and prompts"),
        new("ml-platform-engineer", "ml-gpu-scheduling", "ml.kubernetes-gpu-ops", "Underutilized GPUs, pending pods"),
        new("ml-platform-engineer", "ml-inference-batching", "ml.serving-inference", "Serving a model with predictable batching"),
        new("ml-platform-engineer", "ml-model-registry-release", "ml.mlops-lifecycle", "A model registry that makes releases reproducible"),
        new("platform-sre-engineer", "sre-slo-error-budget", "platform.slo-error-budgets", "Choosing SLIs/SLOs and using the error budget"),
        new("platform-sre-engineer", "sre-first-30-minutes-outage", "platform.incident-response-rca", "Leading the first 30 minutes of an outage"),
        new("platform-sre-engineer", "sre-safe-deploys", "platform.release-engineering", "Safe, low-downtime deployment pipeline"),
        new("platform-sre-engineer", "sre-telemetry-cardinality", "platform.observability-telemetry", "A cardinality blowup in service metrics"),
        new("platform-sre-engineer", "sre-capacity-traffic-peak", "platform.capacity-performance", "Planning capacity for a seasonal peak"),
        new("security-engineer", "security-pdf-upload-threat-model", "security.threat-modeling", "Threat-model a PDF upload feature"),
        new("security-engineer", "security-llm-assistant-rollout", "security.ai-security", "Security controls for an internal LLM assistant"),
        new("security-engineer", "security-leaked-api-key", "security.incident-response", "First hour after a leaked API key"),
        new("security-engineer", "security-compromised-account-access", "security.identity-access", "Locking down a compromised user account"),
        new("security-engineer", "security-idor-remediation", "security.secure-coding", "Fixing an insecure direct object reference"),
        new("engineering-manager", "em-performance-conversation", "engineering.people-management", "A senior engineer's performance has slipped"),
        new("engineering-manager", "em-delivery-risk", "engineering.delivery-risk", "Two weeks from launch, the core feature slips"),
        new("engineering-manager", "em-hiring-plan", "engineering.hiring-team-building", "Hiring two engineers while raising the bar"),
        new("engineering-manager", "em-ai-assistant-rollout", "engineering.ai-native-engineering", "Leading AI coding tool adoption"),
        new("engineering-manager", "em-stakeholder-plan-change", "engineering.stakeholder-communication", "Telling leadership the plan needs to change"),
        new("engineering-manager", "em-team-health-concerns", "engineering.team-health-culture", "A team that stopped raising concerns"),
        new("full-stack-product-engineer", "full-javascript-event-loop-order", "full.javascript-runtime", "Predicting event loop order"),
        new("full-stack-product-engineer", "full-react-effect-loop-stale-closure", "full.react-components-state", "Effect loop and stale closure in React"),
        new("full-stack-product-engineer", "full-accessibility-icon-button-name", "full.web-accessibility", "Accessible name and keyboard focus for an icon button"),
        new("full-stack-product-engineer", "full-browser-session-csp-cors", "full.browser-security-sessions", "Cookie flags, cross-origin policy and script policy"),
        new("full-stack-product-engineer", "full-testing-flaky-end-to-end-suite", "full.testing-strategy", "Isolating a flaky end-to-end suite"),
        new("full-stack-product-engineer", "full-product-dashboard-thin-slice", "full.product-discovery", "Turning a filter-heavy dashboard request into a thin slice"),
        new("data-scientist", "ds-statistical-inference-segment-test", "data.statistical-inference", "Reporting a segment lift with honest uncertainty"),
        new("data-scientist", "ds-experiment-analysis-broken-split", "data.experiment-analysis", "A checkout test with an unbalanced browser split"),
        new("data-scientist", "ds-feature-leakage-retention-offer", "data.feature-leakage", "Leakage from a retention offer recorded after cancellation"),
        new("data-scientist", "ds-time-series-shuffled-split", "data.time-series-forecasting", "A shuffled split hides a morning forecast error"),
        new("data-scientist", "ds-exploratory-tracking-gap", "data.exploratory-analysis", "A session metric drop after a tracking release"),
        new("data-scientist", "ds-decision-communication-forecast-range", "data.decision-communication", "Presenting a wide forecast range to a finance executive"),
        new("forward-deployed-ai-engineer", "forward-discovery-claims-chatbot", "forward.customer-discovery", "Reframing a claims chatbot request through observation"),
        new("forward-deployed-ai-engineer", "forward-grounding-permission-leak", "forward.knowledge-grounding", "Fixing a permission leak in grounded answers"),
        new("forward-deployed-ai-engineer", "forward-integration-duplicate-ticket", "forward.enterprise-integration", "Stopping duplicate tickets when a slow API times out"),
        new("forward-deployed-ai-engineer", "forward-debug-thursday-wrong-answers", "forward.field-debugging", "Investigating wrong answers that appear only on Thursdays"),
        new("forward-deployed-ai-engineer", "forward-agent-safety-invoice-injection", "forward.agent-safety-controls", "Threat-modeling an invoice agent with payment access"),
        new("forward-deployed-ai-engineer", "forward-adoption-low-usage", "forward.adoption-change", "Turning twelve active users into real adoption"),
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
