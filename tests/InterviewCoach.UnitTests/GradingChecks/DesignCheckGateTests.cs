using System.Text.Json;
using InterviewCoach.GradingCheck;

namespace InterviewCoach.UnitTests.GradingChecks;

public sealed class DesignCheckGateTests : IDisposable
{
    private readonly TempRepo repo = new();
    private readonly StringWriter console = new();
    private readonly IReadOnlyList<LoadedDesignRound> rounds;

    public DesignCheckGateTests()
    {
        repo.Write(TempRepo.ThreeSamples());
        DesignRounds.Write(repo, DesignRounds.Round("strong"), DesignRounds.Round("weak", "missing"));
        rounds = DesignCheckSet.Load(repo.Root);
    }

    public void Dispose() => repo.Dispose();

    private DesignCheckResult Good => DesignRounds.Result(rounds);

    private string RunFolder => Path.Combine(repo.Root, "artifacts", "design-check");

    private string Results => Path.Combine(repo.Root, "tests", "grading-checks", "results", "design-check");

    private string Refusal(DesignCheckResult result) =>
        string.Join(" ", DesignCheckGate.Completeness(result, rounds));

    private int Accept(DesignCheckResult result)
    {
        Directory.CreateDirectory(RunFolder);
        File.WriteAllText(
            Path.Combine(RunFolder, "result.json"), JsonSerializer.Serialize(result, GradingResult.Json));
        return Acceptance.Accept(RunFolder, "owner", repo.Root, TimeProvider.System, console);
    }

    private static DesignCheckResult Calls(
        DesignCheckResult result, int round, Func<DesignRoundCall, int, DesignRoundCall> change) => result with
        {
            Rounds = result.Rounds
                .Select((item, index) => index == round
                    ? item with { Calls = item.Calls.Select(change).ToList() }
                    : item)
                .ToList(),
        };

    [Fact]
    public void A_complete_result_passes() => Assert.Empty(DesignCheckGate.Completeness(Good, rounds));

    [Fact]
    public void An_absent_round_is_refused() => Assert.Contains(
        rounds[1].Round.Id, Refusal(Good with { Rounds = [Good.Rounds[0]] }), StringComparison.Ordinal);

    [Fact]
    public void Another_hash_is_refused() => Assert.Contains(
        "changed",
        Refusal(Good with { Rounds = [Good.Rounds[0], Good.Rounds[1] with { Hash = "0" }] }),
        StringComparison.Ordinal);

    [Fact]
    public void Fewer_than_3_repeats_are_refused()
    {
        Assert.Contains("repeats", Refusal(DesignRounds.Result(rounds, repeats: 2)), StringComparison.Ordinal);

        // The stored number is not enough: each round must hold its calls.
        var short_ = Good with { Rounds = [Good.Rounds[0], Good.Rounds[1] with { Calls = [Good.Rounds[1].Calls[0]] }] };
        Assert.Contains("repeats", Refusal(short_), StringComparison.Ordinal);
    }

    [Fact]
    public void Valid_output_below_95_percent_is_refused_from_the_calls()
    {
        // The stored numbers say 1: the gate counts the calls.
        var result = Calls(Good, 0, (call, index) => index == 0 ? new DesignRoundCall(false, call.Statuses) : call);

        Assert.Contains("Valid output", Refusal(result), StringComparison.Ordinal);
    }

    [Fact]
    public void Agreement_below_80_percent_is_refused_from_the_calls()
    {
        var result = Calls(
            Good, 0, (call, _) => new DesignRoundCall(true, call.Statuses.ToDictionary(pair => pair.Key, _ => "missing")));

        Assert.Contains("agreement", Refusal(result), StringComparison.Ordinal);
    }

    [Fact]
    public void The_check_needs_an_accepted_result_for_the_prompt_version_and_the_model()
    {
        var accepted = Good with { Accepted = true };

        Assert.Empty(DesignCheckGate.Check([accepted], rounds, "design-check-1", "gemini-4-hydrogen"));
        Assert.NotEmpty(DesignCheckGate.Check([Good], rounds, "design-check-1", "gemini-4-hydrogen"));
        Assert.NotEmpty(DesignCheckGate.Check([accepted], rounds, "design-check-2", "gemini-4-hydrogen"));
        Assert.NotEmpty(DesignCheckGate.Check([accepted], rounds, "design-check-1", "other"));
    }

    [Fact]
    public void The_check_holds_the_newest_result_to_the_rules()
    {
        var accepted = Good with { Accepted = true };
        var newer = accepted with { RunAt = accepted.RunAt.AddDays(1), Rounds = [] };

        Assert.NotEmpty(DesignCheckGate.Check([accepted, newer], rounds, "design-check-1", "gemini-4-hydrogen"));
    }

    [Fact]
    public void Accept_writes_a_complete_design_result_into_its_own_folder()
    {
        Assert.Equal(0, Accept(Good));

        var path = Assert.Single(Directory.GetFiles(Results));
        Assert.Equal("design-check-1__gemini-4-hydrogen__2026-12-26.json", Path.GetFileName(path));
        var stored = JsonSerializer.Deserialize<DesignCheckResult>(File.ReadAllText(path), GradingResult.Json)!;
        Assert.True(stored.Accepted);
        Assert.Equal("owner", stored.AcceptedBy);
        Assert.Empty(DesignCheckGate.Check([stored], rounds, stored.PromptVersion, stored.ModelId));
    }

    [Fact]
    public void Accept_refuses_a_design_result_that_fails_the_rules()
    {
        Assert.Equal(2, Accept(Good with { Rounds = [] }));

        Assert.False(Directory.Exists(Results));
        Assert.Contains(rounds[0].Round.Id, console.ToString(), StringComparison.Ordinal);
    }
}
