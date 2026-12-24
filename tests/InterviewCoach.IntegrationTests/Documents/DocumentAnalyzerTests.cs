using System.Text.Json.Nodes;
using InterviewCoach.Application.Ai;
using InterviewCoach.Domain.CareerProfiles;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.Documents;
using InterviewCoach.Infrastructure.Documents.Analysis;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace InterviewCoach.IntegrationTests.Documents;

[Collection("api-study")]
public sealed class DocumentAnalyzerTests(ApiFactory factory)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Miss_calls_provider_once_and_caches()
    {
        var text = UniqueText();
        var provider = new FakeAiProvider { Respond = _ => Analysis() };
        await using var db = factory.CreateDbContext();

        var run = await Analyzer(db, provider).RunAsync(DocumentKinds.JobDescription, text, "paste-1", true, Ct);

        Assert.True(run.Succeeded);
        Assert.False(run.Edited);
        var call = Assert.Single(provider.Calls);
        Assert.Equal(TaskAliases.TextEconomy, call.TaskAlias);
        Assert.Equal($"document-analysis:job_description:{TextHash.Compute(text)}", call.OperationId);
        Assert.Equal(DocumentPrompts.SystemInstruction(DocumentKinds.JobDescription), call.SystemInstruction);
        Assert.Equal(AnalysisSchemas.GeminiSchema(DocumentKinds.JobDescription), call.ResponseJsonSchema);

        await using var verify = factory.CreateDbContext();
        var entry = await verify.DocumentAnalysisCache.AsNoTracking()
            .SingleAsync(e => e.TextHash == TextHash.Compute(text), Ct);
        Assert.False(entry.Edited);
        Assert.Equal(DocumentKinds.JobDescription, entry.Kind);
        Assert.Equal("paste-1", entry.ParserVersion);
        Assert.Equal(DocumentPrompts.JobDescriptionPromptVersion, entry.PromptVersion);
        Assert.Equal("test-economy", entry.ModelId);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(run.AnalysisJson!), JsonNode.Parse(entry.Analysis)));
    }

    [Fact]
    public async Task Hit_makes_no_provider_call()
    {
        var text = UniqueText();
        var provider = new FakeAiProvider { Respond = _ => Analysis() };
        await using var db = factory.CreateDbContext();
        var analyzer = Analyzer(db, provider);

        var first = await analyzer.RunAsync(DocumentKinds.JobDescription, text, "paste-1", true, Ct);
        var second = await analyzer.RunAsync(DocumentKinds.JobDescription, text, "paste-1", true, Ct);

        Assert.Single(provider.Calls);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(first.AnalysisJson!), JsonNode.Parse(second.AnalysisJson!)));
    }

    [Fact]
    public async Task Hit_nulls_key_no_longer_active()
    {
        var text = UniqueText();
        var key = $"t-{Guid.NewGuid():N}";
        var provider = new FakeAiProvider { Respond = _ => Analysis(skillKey: key) };
        await using var db = factory.CreateDbContext();

        db.SkillCatalog.Add(new SkillCatalogEntry
        {
            Id = Guid.NewGuid(),
            SkillKey = key,
            DisplayName = "Test skill",
            Category = "test",
            Origin = "user_added",
            Status = "active",
        });
        await db.SaveChangesAsync(Ct);

        var analyzer = Analyzer(db, provider);
        var first = await analyzer.RunAsync(DocumentKinds.JobDescription, text, "paste-1", true, Ct);
        Assert.Equal(key, SkillKey(first.AnalysisJson!));

        var skill = await db.SkillCatalog.SingleAsync(s => s.SkillKey == key, Ct);
        skill.Status = "archived";
        await db.SaveChangesAsync(Ct);

        var second = await analyzer.RunAsync(DocumentKinds.JobDescription, text, "paste-1", true, Ct);

        Assert.Single(provider.Calls);
        Assert.Null(SkillKey(second.AnalysisJson!));
    }

    [Fact]
    public async Task Force_skips_cache_and_overwrites_edited_entry()
    {
        var text = UniqueText();
        var calls = 0;
        var provider = new FakeAiProvider
        {
            Respond = _ => ++calls == 1 ? Analysis("First") : Analysis("Second"),
        };
        await using var db = factory.CreateDbContext();
        var analyzer = Analyzer(db, provider);

        await analyzer.RunAsync(DocumentKinds.JobDescription, text, "paste-1", true, Ct);
        await analyzer.SaveEditAsync(DocumentKinds.JobDescription, text, "paste-1", Json(Analysis("Edited")), Ct);

        var run = await analyzer.RunAsync(DocumentKinds.JobDescription, text, "paste-1", false, Ct);

        Assert.Equal(2, provider.Calls.Count);
        Assert.False(run.Edited);
        Assert.Equal("Second", Title(run.AnalysisJson!));

        await using var verify = factory.CreateDbContext();
        var entry = await verify.DocumentAnalysisCache.AsNoTracking()
            .SingleAsync(e => e.TextHash == TextHash.Compute(text), Ct);
        Assert.False(entry.Edited);
        Assert.Equal("Second", Title(entry.Analysis));
    }

    [Fact]
    public async Task Consent_failure_returns_consent_required()
    {
        var provider = new FakeAiProvider { Fail = new AiConsentRequiredException() };
        await using var db = factory.CreateDbContext();

        var run = await Analyzer(db, provider).RunAsync(DocumentKinds.JobDescription, UniqueText(), "paste-1", true, Ct);

        Assert.False(run.Succeeded);
        Assert.IsType<AiConsentRequiredException>(run.Error);
        Assert.Equal(AnalysisStatuses.ConsentRequired, run.FailureStatus);
    }

    [Fact]
    public async Task Unexpected_provider_failure_is_reported_as_failed_not_thrown()
    {
        var provider = new FakeAiProvider { Unexpected = new InvalidOperationException("boom") };
        await using var db = factory.CreateDbContext();

        var run = await Analyzer(db, provider).RunAsync(
            DocumentKinds.JobDescription,
            UniqueText(),
            "paste-1",
            true,
            Ct);

        Assert.False(run.Succeeded);
        Assert.IsType<AiProviderException>(run.Error);
        Assert.Equal(AnalysisStatuses.Failed, run.FailureStatus);
    }

    [Fact]
    public async Task Provider_failure_returns_failed()
    {
        var provider = new FakeAiProvider { Fail = new AiProviderUnavailableException() };
        await using var db = factory.CreateDbContext();

        var run = await Analyzer(db, provider).RunAsync(DocumentKinds.JobDescription, UniqueText(), "paste-1", true, Ct);

        Assert.False(run.Succeeded);
        Assert.Equal(AnalysisStatuses.Failed, run.FailureStatus);
    }

    [Fact]
    public async Task SaveEdit_upserts_edited_true()
    {
        var text = UniqueText();
        var provider = new FakeAiProvider { Respond = _ => Analysis() };
        await using var db = factory.CreateDbContext();
        var analyzer = Analyzer(db, provider);

        var key = await analyzer.SaveEditAsync(
            DocumentKinds.JobDescription, text, "paste-1", Json(Analysis("Edited")), Ct);

        await using var verify = factory.CreateDbContext();
        var entry = await verify.DocumentAnalysisCache.AsNoTracking()
            .SingleAsync(e => e.TextHash == key.TextHash, Ct);
        Assert.True(entry.Edited);
        Assert.Equal("Edited", Title(entry.Analysis));
        Assert.Equal(DocumentPrompts.JobDescriptionPromptVersion, entry.PromptVersion);
        Assert.Equal("test-economy", entry.ModelId);

        var run = await analyzer.RunAsync(DocumentKinds.JobDescription, text, "paste-1", true, Ct);

        Assert.Empty(provider.Calls);
        Assert.True(run.Edited);
        Assert.Equal("Edited", Title(run.AnalysisJson!));
    }

    private static DocumentAnalyzer Analyzer(AppDbContext db, FakeAiProvider provider) =>
        new(
            db,
            provider,
            new GeminiOptions { EconomyModelId = "test-economy" },
            TimeProvider.System,
            NullLogger<DocumentAnalyzer>.Instance);

    private static string UniqueText() => $"Senior .NET role {Guid.NewGuid():N}";

    private static JobDescriptionAnalysis Analysis(string title = "Senior .NET Engineer", string? skillKey = null) =>
        new(title, null, "Builds APIs.", "senior", [new Skill("ASP.NET Core", skillKey)], [], ["Design services."]);

    private static string Json(JobDescriptionAnalysis analysis) =>
        System.Text.Json.JsonSerializer.Serialize(analysis, System.Text.Json.JsonSerializerOptions.Web);

    private static string? SkillKey(string analysisJson) =>
        JsonNode.Parse(analysisJson)!["requiredSkills"]![0]!["skillKey"]?.GetValue<string>();

    private static string? Title(string analysisJson) =>
        JsonNode.Parse(analysisJson)!["title"]!.GetValue<string>();
}
