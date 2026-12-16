using InterviewCoach.Infrastructure.PrepBriefs;

namespace InterviewCoach.UnitTests.PrepBriefs;

public sealed class CodingAttemptDetailTests
{
    [Fact]
    public void Feedback_summary_wins_and_malformed_blank_feedback_falls_back()
    {
        var feedback = """{"summary":"  Missing\nempty guard.  ","rootCause":"secret root","suggestions":["secret suggestion"],"nextSteps":["secret next"]}""";
        Assert.Equal("Missing empty guard.", CodingAttemptDetail.Build(feedback, FailedResult()));
        Assert.Equal("empty input; removes duplicates", CodingAttemptDetail.Build("{}", FailedResult()));
        Assert.Equal("empty input; removes duplicates", CodingAttemptDetail.Build("""{"summary":" "}""", FailedResult()));
        Assert.Equal("empty input; removes duplicates", CodingAttemptDetail.Build("not-json", FailedResult()));
    }

    [Fact]
    public void Failed_tests_skip_blank_wrong_shape_entries_and_cap_each_then_join()
    {
        var result = """
            {"tests":[null,{"name":"  ","passed":false},{"name":{},"passed":false},{"name":"x","passed":"false"},{"name":"first","passed":false},{"name":"second","passed":false},{"name":"third","passed":false}]}
            """;
        Assert.Equal("first; second", CodingAttemptDetail.Build(null, result));
        Assert.Equal("", CodingAttemptDetail.Build(null, "not-json"));
        Assert.Equal("", CodingAttemptDetail.Build(null, """{"tests":"bad"}"""));
        Assert.Equal("", CodingAttemptDetail.Build(null, """{"tests":[null,{"name":" ","passed":false}]}"""));
    }

    [Fact]
    public void Compile_error_precedes_runtime_and_source_lines_are_excluded()
    {
        var onlyRejected = """
            {"compileError":"Traceback (most recent call last):\n  File \"solution.py\", line 1\n    raise ValueError()\n","runtimeError":"ValueError: boom\n  File \"solution.py\", line 2\n    source line"}
            """;
        Assert.Equal("ValueError: boom", CodingAttemptDetail.Build(null, onlyRejected));

        var compileValid = """
            {"compileError":"solution(4,5): error CS1002: ; expected\n  source","runtimeError":"ValueError: boom"}
            """;
        Assert.Equal("solution(4,5): error CS1002: ; expected", CodingAttemptDetail.Build(null, compileValid));
        Assert.Equal("", CodingAttemptDetail.Build(null, """{"compileError":"   \n  source"}"""));
    }

    private static string FailedResult() => """
        {"tests":[{"name":"passed one","passed":true},{"name":"empty input","passed":false},{"name":"removes duplicates","passed":false},{"name":"third","passed":false}]}
        """;
}
