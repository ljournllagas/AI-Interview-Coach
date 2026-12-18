using InterviewCoach.Infrastructure.Interviews;

namespace InterviewCoach.UnitTests.Interviews;

public sealed class ProfileCompetencyGuidanceTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{not json")]
    [InlineData("[1,2]")]
    [InlineData("42")]
    public void ParseLevelExpectations_returns_empty_for_blank_or_malformed_json(string? json)
    {
        var parsed = ProfileCompetencyGuidance.ParseLevelExpectations(json);

        Assert.Empty(parsed);
    }

    [Fact]
    public void ParseLevelExpectations_parses_string_and_non_string_values()
    {
        var parsed = ProfileCompetencyGuidance.ParseLevelExpectations(
            """{"junior":"J","mid":"M","senior":null,"architect":42}""");

        Assert.Equal("J", parsed["junior"]);
        Assert.Equal("M", parsed["mid"]);
        Assert.Null(parsed["senior"]);
        Assert.Null(parsed["architect"]);
    }

    [Fact]
    public void ExpectationFor_trims_level_and_returns_empty_for_missing_values()
    {
        var parsed = ProfileCompetencyGuidance.ParseLevelExpectations(
            """{"mid":"  Mid expectation.  ","senior":"","architect":null}""");

        Assert.Equal("Mid expectation.", ProfileCompetencyGuidance.ExpectationFor(parsed, " mid "));
        Assert.Equal("", ProfileCompetencyGuidance.ExpectationFor(parsed, "senior"));
        Assert.Equal("", ProfileCompetencyGuidance.ExpectationFor(parsed, "architect"));
        Assert.Equal("", ProfileCompetencyGuidance.ExpectationFor(parsed, "junior"));
        Assert.Equal("", ProfileCompetencyGuidance.ExpectationFor(null, "mid"));
        Assert.Equal("", ProfileCompetencyGuidance.ExpectationFor(parsed, null));
    }
}
