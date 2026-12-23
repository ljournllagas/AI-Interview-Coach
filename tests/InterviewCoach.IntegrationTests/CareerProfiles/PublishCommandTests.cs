using System.Text.Json.Nodes;
using InterviewCoach.Api.CareerProfiles;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.Extensions.Configuration;

namespace InterviewCoach.IntegrationTests.CareerProfiles;

[Collection("api")]
public sealed class PublishCommandTests(ApiFactory api)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Command_publishes_and_exits_zero()
    {
        var connectionString = await api.CreateIsolatedDatabaseAsync();
        var content = CopyContent();

        var (exitCode, stdout, stderr) = await RunAsync(["--content", content], Config(connectionString));

        Assert.Equal(0, exitCode);
        Assert.Contains("ai-engineer v1", stdout);
        Assert.Contains("ai-engineer v2", stdout);
        Assert.Contains("dotnet-backend-engineer v1", stdout);
        Assert.Contains("dotnet-backend-engineer v2", stdout);
        Assert.Contains("dotnet-backend-engineer v3", stdout);
        Assert.Contains("forward-deployed-ai-engineer v1", stdout);
        Assert.Contains("data-scientist v1", stdout);
        Assert.Contains("full-stack-product-engineer v1", stdout);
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
            Assert.Contains($"{profileKey} v2", stdout);
            Assert.Contains($"{profileKey} v3", stdout);
            Assert.Contains($"{profileKey} v4", stdout);
            Assert.Contains($"{profileKey} v5", stdout);
            Assert.Contains($"{profileKey} v6", stdout);
        }
        Assert.Equal(string.Empty, stderr);
    }

    [Fact]
    public async Task Command_with_invalid_content_exits_nonzero_with_violations()
    {
        var connectionString = await api.CreateIsolatedDatabaseAsync();
        var content = CopyContent();
        var path = Path.Combine(content, "dotnet-backend-engineer", "v1.json");
        var node = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        node["codingCapabilities"]![0]!["execution"] = true;
        File.WriteAllText(path, node.ToJsonString());

        var (exitCode, _, stderr) = await RunAsync(["--content", content], Config(connectionString));

        Assert.Equal(1, exitCode);
        Assert.Contains("dotnet-backend-engineer/v1.json", stderr);
        Assert.Contains("$.codingCapabilities[0].execution", stderr);
    }

    [Fact]
    public async Task Command_without_connection_string_fails()
    {
        var content = CopyContent();

        var (exitCode, _, stderr) = await RunAsync(["--content", content], new ConfigurationBuilder().Build());

        Assert.Equal(2, exitCode);
        Assert.Contains("ConnectionStrings__Postgres is not set.", stderr);
    }

    [Fact]
    public async Task Command_with_missing_content_dir_fails()
    {
        var connectionString = await api.CreateIsolatedDatabaseAsync();
        var missing = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}");

        var (exitCode, _, stderr) = await RunAsync(["--content", missing], Config(connectionString));

        Assert.Equal(1, exitCode);
        Assert.Contains(missing, stderr);
    }

    private static IConfiguration Config(string connectionString) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Postgres"] = connectionString,
            })
            .Build();

    private static async Task<(int ExitCode, string Stdout, string Stderr)> RunAsync(string[] args, IConfiguration configuration)
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();

        var exitCode = await PublishCareerProfilesCommand.RunAsync(args, configuration, stdout, stderr);

        return (exitCode, stdout.ToString(), stderr.ToString());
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
}
