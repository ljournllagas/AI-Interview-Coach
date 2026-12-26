using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Interviews;
using InterviewCoach.GradingCheck;
using InterviewCoach.Infrastructure.Ai;

namespace InterviewCoach.UnitTests.GradingChecks;

public sealed class DesignCheckRunnerTests : IDisposable
{
    private const string Model = "m";

    private readonly TempRepo repo = new();
    private readonly StringWriter console = new();
    private readonly List<StructuredRequest> requests = [];

    public DesignCheckRunnerTests()
    {
        var withBoard = DesignRounds.Round("adequate");
        withBoard["board"] = DesignRounds.Board();
        DesignRounds.Write(repo, DesignRounds.Round("strong"), withBoard);
        Directory.CreateDirectory(Path.Combine(repo.Root, "deploy"));
        File.WriteAllText(
            Path.Combine(repo.Root, "deploy", "cloudrun.env.json"),
            """
            {
              "Gemini__RateCard__Version": "test",
              "Gemini__RateCard__Models__m__InputPerMillionUsd": "1.50",
              "Gemini__RateCard__Models__m__OutputPerMillionUsd": "7.50"
            }
            """);
    }

    public void Dispose() => repo.Dispose();

    private string Out => Path.Combine(repo.Root, "artifacts", "design-check");

    private Task<int> Cli(string[] args, Func<int, DesignCheckModel> respond) =>
        GradingCheck.Cli.RunAsync(
            args,
            name => name switch { "Gemini__ApiKey" => "SECRET-KEY", "Gemini__ReasoningModelId" => Model, _ => null },
            repo.Root,
            (_, meter) => new Fake(meter, requests, respond),
            console,
            TestContext.Current.CancellationToken);

    private DesignCheckResult Stored() => JsonSerializer.Deserialize<DesignCheckResult>(
        File.ReadAllText(Path.Combine(Out, "result.json")), GradingResult.Json)!;

    private static DesignCheckModel All(string status, params string[] missing) => new(
        DesignRounds.LevelItems
            .Select(id => new DesignCheckModelItem(id, missing.Contains(id) ? "missing" : status, "SECRET-EVIDENCE"))
            .ToList());

    [Fact]
    public async Task A_run_over_the_design_rounds_records_each_status_and_exits_0()
    {
        var exit = await Cli(["--design-check", "--concurrency", "1"], _ => All("met"));

        Assert.Equal(0, exit);
        Assert.Equal(6, requests.Count);
        Assert.All(requests, request => Assert.Equal(TaskAliases.TextReasoning, request.TaskAlias));
        Assert.Contains("SECRET-NODE queue", requests[3].UserContent, StringComparison.Ordinal);
        var result = Stored();
        Assert.Equal("design-check-1", result.PromptVersion);
        Assert.Equal(Model, result.ModelId);
        Assert.Equal(3, result.Repeats);
        Assert.False(result.Accepted);
        Assert.Equal(1, result.ValidOutput);
        Assert.Equal(1, result.ChecklistAgreement);
        Assert.Equal(DesignCheckSet.Load(repo.Root).Select(item => item.Hash), result.Rounds.Select(round => round.Hash));
        Assert.All(result.Rounds.SelectMany(round => round.Calls), call => Assert.Equal("met", call.Statuses["c1"]));
        Assert.DoesNotContain("SECRET-", File.ReadAllText(Path.Combine(Out, "result.json")), StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET-", console.ToString(), StringComparison.Ordinal);
        Assert.Contains("Checklist agreement: 1.", console.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_failed_call_and_an_answer_with_no_level_item_match_nothing()
    {
        var items = DesignRounds.LevelItems.Count;

        var exit = await Cli(["--design-check", "--concurrency", "1"], call => call switch
        {
            1 => throw new AiOutputInvalidException(),
            2 => new DesignCheckModel([new DesignCheckModelItem("c99", "met", "none")]),
            _ => All("met", "c1"),
        });

        Assert.Equal(1, exit);
        var result = Stored();
        Assert.Equal(4d / 6, result.ValidOutput, 6);
        Assert.Equal(4d * (items - 1) / (6 * items), result.ChecklistAgreement, 6);
        Assert.False(result.Rounds[0].Calls[0].Valid);
        Assert.Empty(result.Rounds[0].Calls[0].Statuses);
        Assert.False(result.Rounds[0].Calls[1].Valid);
    }

    [Fact]
    public async Task A_stopped_run_exits_3_and_leaves_no_result()
    {
        Directory.CreateDirectory(Out);
        File.WriteAllText(Path.Combine(Out, "result.json"), "old");

        var exit = await Cli(["--design-check"], _ => throw new AiKeyInvalidException());

        Assert.Equal(3, exit);
        Assert.False(File.Exists(Path.Combine(Out, "result.json")));
    }

    [Fact]
    public async Task Profiles_are_refused_with_the_design_check()
    {
        var exit = await Cli(["--design-check", "--profiles", "dotnet-backend-engineer"], _ => All("met"));

        Assert.Equal(2, exit);
        Assert.Contains("--profiles", console.ToString(), StringComparison.Ordinal);
        Assert.Empty(requests);
    }

    private sealed class Fake(
        TokenMeter meter, List<StructuredRequest> requests, Func<int, DesignCheckModel> respond)
        : IGenerativeAIProvider
    {
        public async Task<StructuredResult<T>> GenerateStructuredAsync<T>(
            StructuredRequest request, CancellationToken cancellationToken)
        {
            int call;
            lock (requests)
            {
                requests.Add(request);
                call = requests.Count;
            }

            await meter.RecordAsync(
                new UsageRecord(request.OperationId, request.TaskAlias, Model, 100, 10, 5, "{}"), cancellationToken);
            return new StructuredResult<T>((T)(object)respond(call), Model, 1);
        }
    }
}
