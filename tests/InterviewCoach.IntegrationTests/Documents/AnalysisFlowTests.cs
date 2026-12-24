using InterviewCoach.Application.Ai;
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
public sealed class AnalysisFlowTests(ApiFactory factory)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Fresh_version_completes_in_place()
    {
        var text = UniqueText();
        var provider = new FakeAiProvider { Respond = _ => Analysis() };
        await using var db = factory.CreateDbContext();
        var latest = await SeedAsync(db, text);
        var flow = Flow(db, provider);

        var result = await flow.AnalyzeLatestAsync(
            DocumentKinds.JobDescription, latest, text, "paste-1", false, Copier(db, latest), null, Ct);

        Assert.Null(result.KeptError);
        var row = await ReadAsync(latest.Id);
        Assert.Equal(AnalysisStatuses.Completed, row.AnalysisStatus);
        Assert.Equal("Senior .NET Engineer", Title(row.Analysis!));
        Assert.Equal(TextHash.Compute(text), row.TextHash);
        Assert.Equal("paste-1", row.ParserVersion);
        Assert.Equal(DocumentPrompts.JobDescriptionPromptVersion, row.PromptVersion);
        Assert.Equal("test-economy", row.ModelId);
        Assert.False(row.AnalysisEdited);
        Assert.Equal(1, await CountAsync(latest.JobDescriptionId));
    }

    [Fact]
    public async Task Failure_on_pending_version_writes_failed()
    {
        var text = UniqueText();
        var provider = new FakeAiProvider { Fail = new AiProviderUnavailableException() };
        await using var db = factory.CreateDbContext();
        var latest = await SeedAsync(db, text);

        var result = await Flow(db, provider).AnalyzeLatestAsync(
            DocumentKinds.JobDescription, latest, text, "paste-1", false, Copier(db, latest), null, Ct);

        Assert.Null(result.KeptError);
        var row = await ReadAsync(latest.Id);
        Assert.Equal(AnalysisStatuses.Failed, row.AnalysisStatus);
        Assert.Null(row.Analysis);
        Assert.Equal(1, await CountAsync(latest.JobDescriptionId));
    }

    [Fact]
    public async Task Failure_on_completed_version_keeps_it_and_returns_error()
    {
        var text = UniqueText();
        var provider = new FakeAiProvider { Fail = new AiProviderUnavailableException() };
        await using var db = factory.CreateDbContext();
        var latest = await SeedAsync(db, text, version =>
        {
            version.Analysis = Json(Analysis("Good"));
            version.AnalysisStatus = AnalysisStatuses.Completed;
            version.TextHash = TextHash.Compute(text);
        });
        var before = Snapshot.Of(await ReadAsync(latest.Id));

        var result = await Flow(db, provider).AnalyzeLatestAsync(
            DocumentKinds.JobDescription, latest, text, "paste-1", true, Copier(db, latest), null, Ct);

        Assert.IsType<AiProviderUnavailableException>(result.KeptError);
        Assert.Equal(before, Snapshot.Of(await ReadAsync(latest.Id)));
        Assert.Equal(1, await CountAsync(latest.JobDescriptionId));
    }

    [Fact]
    public async Task Force_on_edited_version_clears_edited()
    {
        var text = UniqueText();
        var provider = new FakeAiProvider { Respond = _ => Analysis("Fresh") };
        await using var db = factory.CreateDbContext();
        var latest = await SeedAsync(db, text, version =>
        {
            version.Analysis = Json(Analysis("Edited"));
            version.AnalysisEdited = true;
            version.AnalysisStatus = AnalysisStatuses.Completed;
            version.TextHash = TextHash.Compute(text);
        });

        await Flow(db, provider).AnalyzeLatestAsync(
            DocumentKinds.JobDescription, latest, text, "paste-1", true, Copier(db, latest), null, Ct);

        var row = await ReadAsync(latest.Id);
        Assert.Equal("Fresh", Title(row.Analysis!));
        Assert.False(row.AnalysisEdited);
        Assert.Equal(AnalysisStatuses.Completed, row.AnalysisStatus);
        Assert.Single(provider.Calls);
    }

    [Fact]
    public async Task Success_on_used_version_creates_next_version()
    {
        var text = UniqueText();
        var provider = new FakeAiProvider { Respond = _ => Analysis() };
        await using var db = factory.CreateDbContext();
        var latest = await SeedAsync(db, text, version => version.UsedAt = Now);
        var copies = 0;
        var flow = Flow(db, provider);

        await flow.AnalyzeLatestAsync(
            DocumentKinds.JobDescription, latest, text, "paste-1", false, Copier(db, latest, () => copies++), null, Ct);

        Assert.Equal(1, copies);
        var first = await ReadAsync(latest.Id);
        Assert.Equal(AnalysisStatuses.Pending, first.AnalysisStatus);
        Assert.Null(first.Analysis);
        Assert.Equal(Now, first.UsedAt);

        await using var verify = factory.CreateDbContext();
        var versions = await verify.JobDescriptionVersions.AsNoTracking()
            .Where(v => v.JobDescriptionId == latest.JobDescriptionId)
            .OrderBy(v => v.VersionNumber)
            .ToListAsync(Ct);
        Assert.Equal(2, versions.Count);
        Assert.Equal(AnalysisStatuses.Completed, versions[1].AnalysisStatus);
        Assert.Null(versions[1].UsedAt);
        var parent = await verify.JobDescriptions.AsNoTracking().SingleAsync(j => j.Id == latest.JobDescriptionId, Ct);
        Assert.Equal(2, parent.LatestVersionNumber);
    }

    [Fact]
    public async Task Failure_on_used_version_creates_no_version()
    {
        var text = UniqueText();
        var provider = new FakeAiProvider { Fail = new AiProviderUnavailableException() };
        await using var db = factory.CreateDbContext();
        var latest = await SeedAsync(db, text, version => version.UsedAt = Now);
        var copies = 0;
        var before = Snapshot.Of(await ReadAsync(latest.Id));

        var result = await Flow(db, provider).AnalyzeLatestAsync(
            DocumentKinds.JobDescription, latest, text, "paste-1", false, Copier(db, latest, () => copies++), null, Ct);

        Assert.Null(result.KeptError);
        Assert.Equal(0, copies);
        Assert.Equal(before, Snapshot.Of(await ReadAsync(latest.Id)));
        Assert.Equal(1, await CountAsync(latest.JobDescriptionId));
    }

    private static readonly DateTimeOffset Now = new(2026, 12, 12, 9, 0, 0, TimeSpan.Zero);

    private static string UniqueText() => $"Senior .NET role {Guid.NewGuid():N}";

    private static JobDescriptionAnalysis Analysis(string title = "Senior .NET Engineer") =>
        new(title, null, "Builds APIs.", "senior", [new Skill("ASP.NET Core", null)], [], ["Design services."]);

    private static string Json(JobDescriptionAnalysis analysis) =>
        System.Text.Json.JsonSerializer.Serialize(analysis, System.Text.Json.JsonSerializerOptions.Web);

    private static string? Title(string analysisJson) =>
        System.Text.Json.Nodes.JsonNode.Parse(analysisJson)!["title"]!.GetValue<string>();

    private static AnalysisFlow Flow(AppDbContext db, FakeAiProvider provider) =>
        new(
            db,
            new DocumentAnalyzer(
                db,
                provider,
                new GeminiOptions { EconomyModelId = "test-economy" },
                TimeProvider.System,
                NullLogger<DocumentAnalyzer>.Instance),
            TimeProvider.System);

    private static async Task<JobDescriptionVersion> SeedAsync(
        AppDbContext db,
        string text,
        Action<JobDescriptionVersion>? configure = null)
    {
        var job = new JobDescription
        {
            Id = Guid.NewGuid(),
            Status = "active",
            LatestVersionNumber = 1,
            CreatedAt = Now,
            UpdatedAt = Now,
        };
        var version = new JobDescriptionVersion
        {
            Id = Guid.NewGuid(),
            JobDescriptionId = job.Id,
            VersionNumber = 1,
            RawText = text,
            AnalysisStatus = AnalysisStatuses.Pending,
            CreatedAt = Now,
            UpdatedAt = Now,
        };
        configure?.Invoke(version);

        db.JobDescriptions.Add(job);
        db.JobDescriptionVersions.Add(version);
        await db.SaveChangesAsync(Ct);

        return version;
    }

    private static Func<CancellationToken, Task<JobDescriptionVersion>> Copier(
        AppDbContext db,
        JobDescriptionVersion latest,
        Action? onCall = null) =>
        async ct =>
        {
            onCall?.Invoke();
            var parent = await db.JobDescriptions.SingleAsync(j => j.Id == latest.JobDescriptionId, ct);
            var next = new JobDescriptionVersion
            {
                Id = Guid.NewGuid(),
                JobDescriptionId = latest.JobDescriptionId,
                VersionNumber = latest.VersionNumber + 1,
                RawText = latest.RawText,
                Analysis = latest.Analysis,
                AnalysisStatus = latest.AnalysisStatus,
                AnalysisEdited = latest.AnalysisEdited,
                TextHash = latest.TextHash,
                ParserVersion = latest.ParserVersion,
                PromptVersion = latest.PromptVersion,
                ModelId = latest.ModelId,
                CreatedAt = Now,
                UpdatedAt = Now,
            };

            db.JobDescriptionVersions.Add(next);
            parent.LatestVersionNumber = next.VersionNumber;
            parent.UpdatedAt = Now;
            await db.SaveChangesAsync(ct);

            return next;
        };

    private async Task<JobDescriptionVersion> ReadAsync(Guid id)
    {
        await using var db = factory.CreateDbContext();
        return await db.JobDescriptionVersions.AsNoTracking().SingleAsync(v => v.Id == id, Ct);
    }

    private async Task<int> CountAsync(Guid jobDescriptionId)
    {
        await using var db = factory.CreateDbContext();
        return await db.JobDescriptionVersions.CountAsync(v => v.JobDescriptionId == jobDescriptionId, Ct);
    }

    private sealed record Snapshot(
        Guid Id,
        int VersionNumber,
        string RawText,
        string? Analysis,
        string AnalysisStatus,
        bool AnalysisEdited,
        string? TextHash,
        string? ParserVersion,
        string? PromptVersion,
        string? ModelId,
        DateTimeOffset? UsedAt,
        DateTimeOffset UpdatedAt)
    {
        public static Snapshot Of(JobDescriptionVersion version) => new(
            version.Id,
            version.VersionNumber,
            version.RawText,
            version.Analysis,
            version.AnalysisStatus,
            version.AnalysisEdited,
            version.TextHash,
            version.ParserVersion,
            version.PromptVersion,
            version.ModelId,
            version.UsedAt,
            version.UpdatedAt);
    }
}
