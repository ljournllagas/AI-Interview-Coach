using System.Text.Json;
using System.Text.Json.Nodes;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace InterviewCoach.IntegrationTests.CareerProfiles;

[Collection("api")]
public sealed class PublisherTests(ApiFactory api)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    private static readonly DateTimeOffset At = new(2026, 12, 12, 0, 0, 0, TimeSpan.Zero);

    private static readonly FakeTimeProvider Clock = new(At);

    [Fact]
    public async Task First_publish_writes_expected_rows()
    {
        var connectionString = await api.CreateIsolatedDatabaseAsync();
        var content = CopyContent();
        await using var db = api.CreateDbContext(connectionString);

        var result = await new CareerProfilePublisher(db, Clock).PublishAsync(content, Ct);

        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Errors));
        Assert.Equal(44, result.Published.Count);

        var profiles = await db.CareerProfiles.OrderBy(profile => profile.ProfileKey).ToListAsync(Ct);
        Assert.Equal(11, profiles.Count);
        Assert.All(profiles, profile => Assert.Equal("active", profile.LifecycleStatus));
        Assert.Equal(2, profiles.Single(profile => profile.ProfileKey == "ai-engineer").CurrentVersionNumber);
        Assert.Equal(3, profiles.Single(profile => profile.ProfileKey == "dotnet-backend-engineer").CurrentVersionNumber);
        Assert.Equal(1, profiles.Single(profile => profile.ProfileKey == "forward-deployed-ai-engineer").CurrentVersionNumber);
        Assert.Equal(1, profiles.Single(profile => profile.ProfileKey == "data-scientist").CurrentVersionNumber);
        Assert.Equal(1, profiles.Single(profile => profile.ProfileKey == "full-stack-product-engineer").CurrentVersionNumber);
        foreach (var profileKey in new[]
        {
            "cloud-solutions-architect",
            "data-engineer",
            "engineering-manager",
            "ml-platform-engineer",
            "platform-sre-engineer",
            "security-engineer",
        })
        {
            Assert.Equal(6, profiles.Single(profile => profile.ProfileKey == profileKey).CurrentVersionNumber);
        }

        var versions = await db.CareerProfileVersions
            .Include(version => version.CareerProfile)
            .ToListAsync(Ct);
        Assert.Equal(44, versions.Count);
        Assert.All(versions, version =>
        {
            Assert.Equal("published", version.Status);
            Assert.Equal(At, version.PublishedAt);
        });

        Assert.Equal(894, await db.ProfileCompetencies.CountAsync(Ct));

        var dotnetVersionId = versions.Single(version =>
            version.CareerProfile.ProfileKey == "dotnet-backend-engineer" && version.VersionNumber == 3).Id;
        var firstSortOrder = await db.ProfileCompetencies
            .Where(profileCompetency => profileCompetency.CareerProfileVersionId == dotnetVersionId)
            .OrderBy(profileCompetency => profileCompetency.SortOrder)
            .Select(profileCompetency => profileCompetency.SortOrder)
            .FirstAsync(Ct);
        Assert.Equal(0, firstSortOrder);

        var aiVersion = versions.Single(version =>
            version.CareerProfile.ProfileKey == "ai-engineer" && version.VersionNumber == 2);
        var expectedHash = ContentHash.Compute(File.ReadAllText(Path.Combine(content, "ai-engineer", "v2.json")));
        Assert.Equal(expectedHash, aiVersion.ContentHash);

        var referencedSkills = CareerProfileContentLoader.Load(content).Files
            .SelectMany(file => file.Content.Competencies)
            .SelectMany(competency => competency.Skills)
            .Select(skill => skill.Key)
            .Distinct(StringComparer.Ordinal)
            .Count();
        Assert.Equal(referencedSkills, await db.SkillCatalog.CountAsync(Ct));
    }

    [Fact]
    public async Task Second_run_is_a_no_op()
    {
        var connectionString = await api.CreateIsolatedDatabaseAsync();
        var content = CopyContent();
        await using var db = api.CreateDbContext(connectionString);
        var publisher = new CareerProfilePublisher(db, Clock);

        var first = await publisher.PublishAsync(content, Ct);
        Assert.True(first.Succeeded, string.Join(Environment.NewLine, first.Errors));
        var before = await SnapshotAsync(db);

        var second = await publisher.PublishAsync(content, Ct);

        Assert.True(second.Succeeded, string.Join(Environment.NewLine, second.Errors));
        Assert.Empty(second.Published);
        Assert.Equal(before, await SnapshotAsync(db));
    }

    [Fact]
    public async Task Edited_published_file_fails_and_changes_nothing()
    {
        var connectionString = await api.CreateIsolatedDatabaseAsync();
        var content = CopyContent();
        await using var db = api.CreateDbContext(connectionString);
        var publisher = new CareerProfilePublisher(db, Clock);

        var first = await publisher.PublishAsync(content, Ct);
        Assert.True(first.Succeeded, string.Join(Environment.NewLine, first.Errors));
        var before = await SnapshotAsync(db);

        Edit(Path.Combine(content, "ai-engineer", "v1.json"), node =>
            node["competencies"]![0]!["scenarioSeeds"]![0] = "Changed scenario seed text.");

        var result = await publisher.PublishAsync(content, Ct);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, error =>
            error.Contains("ai-engineer/v1.json") && error.Contains("Add v2.json instead of editing a published file"));
        Assert.Equal(before, await SnapshotAsync(db));
    }

    [Fact]
    public async Task Changed_skill_text_fails()
    {
        var connectionString = await api.CreateIsolatedDatabaseAsync();
        var content = CopyContent();
        await using var db = api.CreateDbContext(connectionString);
        var publisher = new CareerProfilePublisher(db, Clock);

        var first = await publisher.PublishAsync(content, Ct);
        Assert.True(first.Succeeded, string.Join(Environment.NewLine, first.Errors));

        var skillsPath = Path.Combine(content, "skills.json");
        var skills = JsonNode.Parse(File.ReadAllText(skillsPath))!.AsArray();
        var skillKey = skills[0]!["key"]!.GetValue<string>();
        skills[0]!["displayName"] = "Changed skill text.";
        File.WriteAllText(skillsPath, skills.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        AddVersion(content, "ai-engineer", 2, 3);

        var result = await publisher.PublishAsync(content, Ct);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, error =>
            error.Contains($"skill '{skillKey}' already exists with different text. Use a new key instead of changing its meaning."));
        Assert.False(await HasVersionAsync(db, "ai-engineer", 3));
    }

    [Fact]
    public async Task Changed_competency_text_fails()
    {
        var connectionString = await api.CreateIsolatedDatabaseAsync();
        var content = CopyContent();
        await using var db = api.CreateDbContext(connectionString);
        var publisher = new CareerProfilePublisher(db, Clock);

        var first = await publisher.PublishAsync(content, Ct);
        Assert.True(first.Succeeded, string.Join(Environment.NewLine, first.Errors));

        var competencyKey = string.Empty;
        AddVersion(content, "ai-engineer", 2, 3, node =>
        {
            var competency = node["competencies"]![0]!;
            competencyKey = competency["key"]!.GetValue<string>();
            competency["description"] = "Changed competency text.";
        });

        var result = await publisher.PublishAsync(content, Ct);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, error =>
            error.Contains($"competency '{competencyKey}' already exists with different text. Use a new key instead of changing its meaning."));
        Assert.False(await HasVersionAsync(db, "ai-engineer", 3));
    }

    [Fact]
    public async Task V3_with_changed_rubric_and_same_rubric_version_fails()
    {
        var connectionString = await api.CreateIsolatedDatabaseAsync();
        var content = CopyContent();
        await using var db = api.CreateDbContext(connectionString);
        var publisher = new CareerProfilePublisher(db, Clock);

        var first = await publisher.PublishAsync(content, Ct);
        Assert.True(first.Succeeded, string.Join(Environment.NewLine, first.Errors));

        AddVersion(content, "ai-engineer", 2, 3, node =>
            node["rubric"]!["dimensions"]![0]!["anchors"]!["1-2"] = "Changed anchor.");

        var result = await publisher.PublishAsync(content, Ct);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, error =>
            error.Contains("rubric dimensions changed but rubricVersion is unchanged"));
        Assert.False(await HasVersionAsync(db, "ai-engineer", 3));
    }

    [Fact]
    public async Task V3_with_unchanged_rubric_and_new_rubric_version_fails()
    {
        var connectionString = await api.CreateIsolatedDatabaseAsync();
        var content = CopyContent();
        await using var db = api.CreateDbContext(connectionString);
        var publisher = new CareerProfilePublisher(db, Clock);

        var first = await publisher.PublishAsync(content, Ct);
        Assert.True(first.Succeeded, string.Join(Environment.NewLine, first.Errors));

        AddVersion(content, "ai-engineer", 2, 3, node => node["rubric"]!["rubricVersion"] = "3");

        var result = await publisher.PublishAsync(content, Ct);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, error =>
            error.Contains("rubric dimensions are unchanged but rubricVersion changed"));
        Assert.False(await HasVersionAsync(db, "ai-engineer", 3));
    }

    [Fact]
    public async Task V3_with_changed_rubric_and_new_rubric_version_publishes()
    {
        var connectionString = await api.CreateIsolatedDatabaseAsync();
        var content = CopyContent();
        await using var db = api.CreateDbContext(connectionString);
        var publisher = new CareerProfilePublisher(db, Clock);

        var first = await publisher.PublishAsync(content, Ct);
        Assert.True(first.Succeeded, string.Join(Environment.NewLine, first.Errors));

        AddVersion(content, "ai-engineer", 2, 3, node =>
        {
            node["displayName"] = "AI Engineer v3";
            node["rubric"]!["rubricVersion"] = "3";
            node["rubric"]!["dimensions"]![0]!["anchors"]!["1-2"] = "Changed anchor.";
        });

        var result = await publisher.PublishAsync(content, Ct);

        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Errors));
        var profile = await db.CareerProfiles.SingleAsync(item => item.ProfileKey == "ai-engineer", Ct);
        Assert.Equal(3, profile.CurrentVersionNumber);
        Assert.Equal("AI Engineer v3", profile.DisplayName);
    }

    [Fact]
    public async Task Rubric_dimensions_compare_by_value_not_literal()
    {
        var connectionString = await api.CreateIsolatedDatabaseAsync();
        var content = CopyContent();
        await using var db = api.CreateDbContext(connectionString);
        var publisher = new CareerProfilePublisher(db, Clock);

        var first = await publisher.PublishAsync(content, Ct);
        Assert.True(first.Succeeded, string.Join(Environment.NewLine, first.Errors));

        var v2Path = Path.Combine(content, "ai-engineer", "v2.json");
        var v3Text = File.ReadAllText(v2Path)
            .Replace("\"version\": 2", "\"version\": 3")
            .Replace("\"weight\": 0.3,", "\"weight\": 0.300,");
        Assert.Contains("\"weight\": 0.300,", v3Text);
        File.WriteAllText(Path.Combine(content, "ai-engineer", "v3.json"), v3Text);

        var result = await publisher.PublishAsync(content, Ct);

        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Errors));
        Assert.True(await HasVersionAsync(db, "ai-engineer", 3));
    }

    [Fact]
    public async Task V2_without_v1_fails()
    {
        var connectionString = await api.CreateIsolatedDatabaseAsync();
        var content = CopyContent();
        await using var db = api.CreateDbContext(connectionString);

        var v1Path = Path.Combine(content, "ai-engineer", "v1.json");
        var v2Text = File.ReadAllText(v1Path).Replace("\"version\": 1", "\"version\": 2");
        File.WriteAllText(Path.Combine(content, "ai-engineer", "v2.json"), v2Text);
        File.Delete(v1Path);

        var result = await new CareerProfilePublisher(db, Clock).PublishAsync(content, Ct);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, error => error.Contains("v1 of ai-engineer is not published"));
        await AssertEmptyAsync(db);
    }

    [Fact]
    public async Task Later_version_reusing_rubric_version_with_different_dimensions_fails()
    {
        var connectionString = await api.CreateIsolatedDatabaseAsync();
        var content = CopyContent();
        await using var db = api.CreateDbContext(connectionString);

        AddVersion(content, "ai-engineer", 2, 3, node =>
        {
            node["rubric"]!["rubricVersion"] = "3";
            node["rubric"]!["dimensions"]![0]!["anchors"]!["1-2"] = "Changed anchor for v3.";
        });
        AddVersion(content, "ai-engineer", 2, 4, node =>
            node["rubric"]!["dimensions"]![0]!["anchors"]!["1-2"] = "Changed anchor for v4.");

        var result = await new CareerProfilePublisher(db, Clock).PublishAsync(content, Ct);

        Assert.False(result.Succeeded);
        await AssertEmptyAsync(db);
    }

    [Fact]
    public async Task Database_version_without_file_is_left_alone()
    {
        var connectionString = await api.CreateIsolatedDatabaseAsync();
        var content = CopyContent();
        await using var db = api.CreateDbContext(connectionString);
        var publisher = new CareerProfilePublisher(db, Clock);

        var first = await publisher.PublishAsync(content, Ct);
        Assert.True(first.Succeeded, string.Join(Environment.NewLine, first.Errors));

        AddVersion(content, "ai-engineer", 2, 3);
        var second = await publisher.PublishAsync(content, Ct);
        Assert.True(second.Succeeded, string.Join(Environment.NewLine, second.Errors));

        File.Delete(Path.Combine(content, "ai-engineer", "v3.json"));

        var third = await publisher.PublishAsync(content, Ct);

        Assert.True(third.Succeeded, string.Join(Environment.NewLine, third.Errors));
        Assert.True(await HasVersionAsync(db, "ai-engineer", 3));
        var profile = await db.CareerProfiles.SingleAsync(item => item.ProfileKey == "ai-engineer", Ct);
        Assert.Equal(3, profile.CurrentVersionNumber);
    }

    [Fact]
    public async Task Invalid_file_anywhere_writes_nothing()
    {
        var connectionString = await api.CreateIsolatedDatabaseAsync();
        var content = CopyContent();
        await using var db = api.CreateDbContext(connectionString);

        Edit(Path.Combine(content, "dotnet-backend-engineer", "v1.json"), node =>
            node["codingCapabilities"]![0]!["execution"] = true);

        var result = await new CareerProfilePublisher(db, Clock).PublishAsync(content, Ct);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, error => error.Contains("dotnet-backend-engineer/v1.json"));
        await AssertEmptyAsync(db);
    }

    private static async Task<string> SnapshotAsync(AppDbContext db)
    {
        var counts = new[]
        {
            await db.CareerProfiles.CountAsync(Ct),
            await db.CareerProfileVersions.CountAsync(Ct),
            await db.CareerCompetencies.CountAsync(Ct),
            await db.ProfileCompetencies.CountAsync(Ct),
            await db.SkillCatalog.CountAsync(Ct),
            await db.ProfileCompetencySkills.CountAsync(Ct),
        };

        var hashes = await db.CareerProfileVersions
            .OrderBy(version => version.ContentHash)
            .Select(version => version.ContentHash)
            .ToListAsync(Ct);
        var currentVersions = await db.CareerProfiles
            .OrderBy(profile => profile.ProfileKey)
            .Select(profile => $"{profile.ProfileKey}={profile.CurrentVersionNumber}")
            .ToListAsync(Ct);

        return $"{string.Join(",", counts)}|{string.Join(",", hashes)}|{string.Join(",", currentVersions)}";
    }

    private static async Task<bool> HasVersionAsync(AppDbContext db, string profileKey, int versionNumber) =>
        await db.CareerProfileVersions
            .Include(version => version.CareerProfile)
            .AnyAsync(version => version.CareerProfile.ProfileKey == profileKey && version.VersionNumber == versionNumber, Ct);

    private static async Task AssertEmptyAsync(AppDbContext db)
    {
        Assert.Equal(0, await db.CareerProfiles.CountAsync(Ct));
        Assert.Equal(0, await db.CareerProfileVersions.CountAsync(Ct));
        Assert.Equal(0, await db.CareerCompetencies.CountAsync(Ct));
        Assert.Equal(0, await db.ProfileCompetencies.CountAsync(Ct));
        Assert.Equal(0, await db.SkillCatalog.CountAsync(Ct));
        Assert.Equal(0, await db.ProfileCompetencySkills.CountAsync(Ct));
    }

    private static string CopyContent()
    {
        var destination = Path.Combine(Path.GetTempPath(), $"career-profiles-{Guid.NewGuid():N}");

        foreach (var source in Directory.EnumerateFiles(RepoPaths.CareerProfileContent, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(destination, Path.GetRelativePath(RepoPaths.CareerProfileContent, source));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(source, target);
        }

        return destination;
    }

    private static void AddVersion(string content, string profileKey, int fromVersion, int toVersion, Action<JsonObject>? mutate = null)
    {
        var node = JsonNode.Parse(File.ReadAllText(Path.Combine(content, profileKey, $"v{fromVersion}.json")))!.AsObject();
        node["version"] = toVersion;
        mutate?.Invoke(node);
        File.WriteAllText(
            Path.Combine(content, profileKey, $"v{toVersion}.json"),
            node.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void Edit(string path, Action<JsonObject> mutate)
    {
        var node = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        mutate(node);
        File.WriteAllText(path, node.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }
}
