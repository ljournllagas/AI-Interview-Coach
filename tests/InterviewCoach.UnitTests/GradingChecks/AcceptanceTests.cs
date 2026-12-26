using System.Text.Json;
using InterviewCoach.GradingCheck;

namespace InterviewCoach.UnitTests.GradingChecks;

public sealed class AcceptanceTests : IDisposable
{
    private readonly TempRepo repo = new();
    private readonly StringWriter console = new();
    private readonly GradingResult run;

    public AcceptanceTests()
    {
        repo.Write(TempRepo.FourSamples());
        run = GradingResults.Result(CheckSets.Load(repo.Root)) with
        {
            Accepted = false,
            AcceptedBy = null,
            AcceptedAt = null,
        };
        Directory.CreateDirectory(RunFolder);
        Write(run);
    }

    public void Dispose() => repo.Dispose();

    private string RunFolder => Path.Combine(repo.Root, "artifacts", "grading-check");

    private string Results => Path.Combine(repo.Root, "tests", "grading-checks", "results");

    private void Write(GradingResult result) => File.WriteAllText(
        Path.Combine(RunFolder, "result.json"), JsonSerializer.Serialize(result, GradingResult.Json));

    private int Accept(string? acceptedBy = "owner") =>
        Acceptance.Accept(RunFolder, acceptedBy, repo.Root, new Clock(), console);

    private string[] Accepted() => Directory.Exists(Results) ? Directory.GetFiles(Results) : [];

    [Fact]
    public void Copies_a_complete_run_and_marks_it_accepted()
    {
        Assert.Equal(0, Accept("first"));
        Assert.Equal(0, Accept("owner"));

        var path = Assert.Single(Accepted());
        Assert.Equal("answer-eval-6__gemini-4-hydrogen__2026-12-26.json", Path.GetFileName(path));
        var stored = JsonSerializer.Deserialize<GradingResult>(File.ReadAllText(path), GradingResult.Json)!;
        Assert.True(stored.Accepted);
        Assert.Equal("owner", stored.AcceptedBy);
        Assert.Equal(new Clock().GetUtcNow(), stored.AcceptedAt);
        Assert.Empty(BaselineGate.Check([stored], CheckSets.Load(repo.Root), stored.PromptVersion, stored.ModelId));
    }

    [Fact]
    public void The_file_name_takes_the_utc_date_of_the_run()
    {
        Write(run with { RunAt = new DateTimeOffset(2026, 12, 27, 2, 0, 0, TimeSpan.FromHours(8)) });

        Assert.Equal(0, Accept());

        Assert.EndsWith("__2026-12-26.json", Assert.Single(Accepted()), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("valid output 0.94")]
    [InlineData("repeats 2")]
    [InlineData("a sample missing")]
    [InlineData("a null step 1 metric")]
    [InlineData("blank name")]
    [InlineData("no name")]
    [InlineData("no result.json")]
    public void Refuses_and_writes_nothing(string fault)
    {
        var name = "owner";
        switch (fault)
        {
            case "valid output 0.94":
                Write(run with { Metrics = run.Metrics.With("validOutput", 0.94) });
                break;
            case "repeats 2":
                Write(run with { Repeats = 2 });
                break;
            case "a sample missing":
                Write(run.WithProfile(profile => profile with { Samples = [.. profile.Samples.Take(2)] }));
                break;
            case "a null step 1 metric":
                Write(run with { Metrics = run.Metrics.With("stabilityMean", null) });
                break;
            case "blank name":
                name = "  ";
                break;
            case "no name":
                name = null;
                break;
            case "no result.json":
                File.Delete(Path.Combine(RunFolder, "result.json"));
                break;
        }

        Assert.Equal(2, Accept(name));
        Assert.Empty(Accepted());
    }

    [Theory]
    [InlineData(0, "--accept", "artifacts/grading-check", "--accepted-by", "owner")]
    [InlineData(2, "--accept", "artifacts/grading-check")]
    [InlineData(2, "--accepted-by", "owner")]
    public async Task The_command_line_accepts_without_environment_values_or_a_provider(int expected, params string[] args)
    {
        var exit = await Cli.RunAsync(
            args,
            _ => null,
            repo.Root,
            (_, _) => throw new InvalidOperationException("no AI call"),
            console,
            TestContext.Current.CancellationToken);

        Assert.Equal(expected, exit);
        Assert.Equal(expected == 0 ? 1 : 0, Accepted().Length);
        Assert.True(File.Exists(Path.Combine(RunFolder, "result.json")));
    }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 28, 9, 0, 0, TimeSpan.Zero);
    }
}
