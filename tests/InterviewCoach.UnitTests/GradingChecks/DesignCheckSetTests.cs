using System.Text.Json.Nodes;
using InterviewCoach.GradingCheck;
using InterviewCoach.Infrastructure.DesignProblems;

namespace InterviewCoach.UnitTests.GradingChecks;

public sealed class DesignCheckSetTests : IDisposable
{
    private readonly TempRepo repo = new();

    public void Dispose() => repo.Dispose();

    [Fact]
    public void The_committed_file_holds_a_strong_an_adequate_and_a_weak_round_for_each_problem()
    {
        var rounds = DesignCheckSet.Load(TempRepo.Real);

        var problems = DesignProblemCatalog.ProfileKeys.SelectMany(DesignProblemCatalog.For).ToList();
        Assert.Equal(8, problems.Count);
        Assert.Equal(24, rounds.Count);
        foreach (var problem in problems)
        {
            var own = rounds.Where(item => item.Round.ProblemId == problem.Id).ToList();
            Assert.Equal(["adequate", "strong", "weak"], own.Select(item => item.Round.Quality).Order());
            Assert.Single(own.Select(item => item.Round.Level).Distinct());
        }

        Assert.All(rounds, item =>
        {
            Assert.Equal("draft", item.Round.LabelStatus);
            Assert.Equal(
                item.Problem.Checklist.Where(check => check.Levels.Contains(item.Round.Level)).Select(check => check.Id),
                item.Round.ExpectedChecklist.Keys.OrderBy(id => int.Parse(id[1..])));
        });
    }

    [Fact]
    public void The_profile_check_files_do_not_include_the_design_rounds()
    {
        repo.Write(TempRepo.ThreeSamples());
        DesignRounds.Write(repo, DesignRounds.Round("strong"));

        Assert.Equal(TempRepo.Profile, Assert.Single(CheckSets.Load(repo.Root)).File.ProfileKey);
    }

    [Theory]
    [InlineData("labelStatus", "approved", "labelStatus")]
    [InlineData("quality", "wrong", "quality")]
    [InlineData("problemId", "nope", "nope")]
    [InlineData("profileKey", "ai-engineer", "ai-engineer")]
    [InlineData("level", "junior", "level")]
    public void A_bad_round_is_refused(string property, string value, string named)
    {
        var round = DesignRounds.Round("strong");
        round[property] = value;
        DesignRounds.Write(repo, round);

        var error = Assert.Throws<CheckFileException>(() => DesignCheckSet.Load(repo.Root));
        Assert.Contains(named, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_expected_checklist_that_does_not_name_each_level_item_is_refused()
    {
        var round = DesignRounds.Round("strong");
        round["expectedChecklist"]!.AsObject().Remove("c1");
        DesignRounds.Write(repo, round);

        var error = Assert.Throws<CheckFileException>(() => DesignCheckSet.Load(repo.Root));
        Assert.Contains("expectedChecklist", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_second_round_with_the_same_id_and_a_board_the_app_refuses_are_refused()
    {
        DesignRounds.Write(repo, DesignRounds.Round("strong"), DesignRounds.Round("strong"));
        Assert.Contains(
            "duplicate", Assert.Throws<CheckFileException>(() => DesignCheckSet.Load(repo.Root)).Message,
            StringComparison.Ordinal);

        var round = DesignRounds.Round("strong");
        var board = DesignRounds.Board();
        board["version"] = 2;
        round["board"] = board;
        DesignRounds.Write(repo, round);
        Assert.Contains(
            "board", Assert.Throws<CheckFileException>(() => DesignCheckSet.Load(repo.Root)).Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void The_hash_follows_the_answers_the_board_and_the_labels()
    {
        string Hash(Action<JsonObject> change)
        {
            var round = DesignRounds.Round("strong");
            change(round);
            DesignRounds.Write(repo, round);
            return Assert.Single(DesignCheckSet.Load(repo.Root)).Hash;
        }

        var hashes = new[]
        {
            Hash(_ => { }),
            Hash(round => round["answers"]![0]!["answer"] = "Other."),
            Hash(round => round["answers"]![0]!["stage"] = "summary"),
            Hash(round => round["board"] = DesignRounds.Board()),
            Hash(round => round["expectedChecklist"]!["c1"] = "partial"),
            Hash(round =>
            {
                round["level"] = "senior";
                round["expectedChecklist"]!["c5"] = "met";
            }),
        };

        Assert.Equal(hashes.Length, hashes.Distinct().Count());
        Assert.Equal(hashes[0], Hash(round => round["id"] = "design:other"));
    }
}
