using InterviewCoach.Application.Certificates;

namespace InterviewCoach.UnitTests.Certificates;

public sealed class CodingCertificateRulesTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(8, 5, false)]
    [InlineData(8, 6, true)]
    [InlineData(8, 7, true)]
    [InlineData(9, 6, false)]
    [InlineData(9, 7, true)]
    public void A_full_track_is_earned_with_three_quarters_solved_alone(int total, int own, bool earned)
    {
        var keys = Keys(total);
        var passes = keys.ToDictionary(key => key, _ => At);
        var views = keys.Skip(own).ToDictionary(key => key, _ => At.AddHours(-1));

        var track = CodingCertificateRules.Evaluate(keys, passes, views);

        Assert.Equal(own, track.OwnPassed);
        Assert.Equal(earned, track.Earned);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    public void Only_a_pass_before_the_first_view_is_the_learners_own(int viewMicroseconds, int own)
    {
        var track = CodingCertificateRules.Evaluate(
            ["a"],
            new Dictionary<string, DateTimeOffset> { ["a"] = At },
            new Dictionary<string, DateTimeOffset> { ["a"] = At.AddMicroseconds(viewMicroseconds) });

        Assert.Equal(own, track.OwnPassed);
        Assert.Equal(own == 1 ? [] : new[] { "a" }, track.OpenedBeforePass);
    }

    [Fact]
    public void A_missing_pass_keeps_the_track_open_and_is_the_next_challenge()
    {
        var keys = Keys(8);
        var passes = new Dictionary<string, DateTimeOffset>
        {
            [keys[0]] = At.AddDays(2),
            [keys[2]] = At,
            ["not-in-this-track"] = At,
        };
        var views = new Dictionary<string, DateTimeOffset> { ["not-in-this-track"] = At.AddDays(-1) };

        var track = CodingCertificateRules.Evaluate(keys, passes, views);

        Assert.False(track.Earned);
        Assert.Equal([keys[0], keys[2]], track.PassedKeys);
        Assert.Empty(track.OpenedBeforePass);
        Assert.Equal(2, track.OwnPassed);
        Assert.Equal(6, track.OwnNeeded);
        Assert.Equal(keys[1], track.NextChallengeKey);
        Assert.Equal(At, track.FirstPassAt);
        Assert.Equal(At.AddDays(2), track.LastPassAt);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Too_many_solutions_opened_before_a_pass_close_the_track(int opened, bool closed)
    {
        var keys = Keys(8);
        var views = keys.Take(opened).ToDictionary(key => key, _ => At);

        var track = CodingCertificateRules.Evaluate(keys, new Dictionary<string, DateTimeOffset>(), views);

        Assert.Equal(closed, track.NotPossible);
        Assert.Equal(opened, track.OpenedBeforePass.Count);
    }

    [Fact]
    public void A_track_with_no_challenge_is_never_earned()
    {
        var track = CodingCertificateRules.Evaluate(
            [], new Dictionary<string, DateTimeOffset>(), new Dictionary<string, DateTimeOffset>());

        Assert.False(track.Earned);
        Assert.False(track.NotPossible);
        Assert.Null(track.NextChallengeKey);
        Assert.Equal("none", CodingCertificateRules.State(track, hasCertificate: false));
    }

    [Theory]
    [InlineData(0, 0, false, "none")]
    [InlineData(1, 0, false, "in_progress")]
    [InlineData(8, 0, false, "earned")]
    [InlineData(8, 3, false, "not_possible")]
    [InlineData(8, 3, true, "created")]
    public void The_state_is_the_first_that_applies(int passed, int opened, bool hasCertificate, string state)
    {
        var keys = Keys(8);
        var passes = keys.Take(passed).ToDictionary(key => key, _ => At);
        var views = keys.Take(opened).ToDictionary(key => key, _ => At.AddHours(-1));

        var track = CodingCertificateRules.Evaluate(keys, passes, views);

        Assert.Equal(state, CodingCertificateRules.State(track, hasCertificate));
    }

    [Theory]
    [InlineData(3, 0, false, true)]
    [InlineData(2, 0, false, false)]
    [InlineData(2, 1, false, true)]
    [InlineData(0, 3, false, false)]
    [InlineData(8, 0, true, true)]
    public void Delete_all_closes_a_track_that_would_lose_too_many(
        int passed, int openedOnly, bool hasCertificate, bool closed)
    {
        var keys = Keys(8);
        var passes = keys.Take(passed).ToDictionary(key => key, _ => At);
        var views = keys.Skip(passed).Take(openedOnly).ToDictionary(key => key, _ => At);

        var track = CodingCertificateRules.Evaluate(keys, passes, views);

        Assert.Equal(closed, CodingCertificateRules.ClosedByDataDeletion(track, hasCertificate));
    }

    [Theory]
    [InlineData("  Ada  ", "Ada")]
    [InlineData("Zoë Núñez", "Zoë Núñez")]
    [InlineData("Zoe\u0308 Ada", "Zoe\u0308 Ada")]
    [InlineData("O'Neil", "O'Neil")]
    [InlineData("O’Neil", "O’Neil")]
    [InlineData("Anne-Marie", "Anne-Marie")]
    [InlineData("J.R. Smith", "J.R. Smith")]
    [InlineData("J.R.R. Tolkien", "J.R.R. Tolkien")]
    [InlineData("Smith Jr.", "Smith Jr.")]
    [InlineData("李雷", "李雷")]
    public void A_name_is_trimmed_and_accepted(string typed, string stored) =>
        Assert.Equal(stored, CodingCertificateRules.NormalizeName(typed));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("A")]
    [InlineData("example.com")]
    [InlineData("...")]
    [InlineData("- -")]
    [InlineData("Ada3")]
    [InlineData("Ada_B")]
    [InlineData("Ada\tB")]
    [InlineData("Ada\nB")]
    [InlineData("Ada\u00a0B")]
    public void A_name_that_breaks_the_rule_is_refused(string? typed) =>
        Assert.Null(CodingCertificateRules.NormalizeName(typed));

    [Fact]
    public void A_name_has_at_most_sixty_characters_counted_as_the_database_does()
    {
        Assert.NotNull(CodingCertificateRules.NormalizeName(new string('a', 60)));
        Assert.Null(CodingCertificateRules.NormalizeName(new string('a', 61)));
        // U+20000 is one character for varchar(60) and two UTF-16 units.
        Assert.NotNull(CodingCertificateRules.NormalizeName(string.Concat(Enumerable.Repeat("\U00020000", 60))));
    }

    [Fact]
    public void A_code_has_sixteen_characters_that_cannot_be_misread()
    {
        var codes = Enumerable.Range(0, 200).Select(_ => CodingCertificateRules.NewCode()).ToList();

        Assert.All(codes, code => Assert.Matches("^[A-HJ-NP-Z2-9]{4}(-[A-HJ-NP-Z2-9]{4}){3}$", code));
        Assert.Equal(200, codes.Distinct().Count());
    }

    private static string[] Keys(int total) => Enumerable.Range(1, total).Select(number => $"c{number}").ToArray();
}
