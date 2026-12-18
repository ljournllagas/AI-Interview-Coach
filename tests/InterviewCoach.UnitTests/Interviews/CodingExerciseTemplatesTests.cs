using InterviewCoach.Infrastructure.Interviews;

namespace InterviewCoach.UnitTests.Interviews;

public sealed class CodingExerciseTemplatesTests
{
    [Theory]
    [InlineData("I record events: each retry emits a metric.")]
    [InlineData("A class of problems: retries need idempotency and backoff.")]
    [InlineData("For example (in a queue) we retry with exponential backoff.")]
    [InlineData("Use records for immutable payloads.")]
    public void Spoken_conceptual_answers_do_not_look_like_code(string text)
    {
        Assert.False(CodingExerciseTemplates.ContainsCode(text));
    }

    [Theory]
    [InlineData("```csharp\nvar x = 1;\n```")]
    [InlineData("```python\ndef add(a, b):\n    return a + b\n```")]
    [InlineData("public int Add(int a, int b) { return a + b; }")]
    [InlineData("def add(a, b):\n    return a + b")]
    [InlineData("class Foo:\n    pass")]
    [InlineData("var total = 0;")]
    [InlineData("x => x + 1")]
    public void Fenced_blocks_and_clear_code_snippets_are_detected(string text)
    {
        Assert.True(CodingExerciseTemplates.ContainsCode(text));
    }

    [Fact]
    public void Code_writing_guidance_selects_python_or_defaults_to_csharp()
    {
        var python = CodingExerciseTemplates.CodeWritingGuidanceFor("python");

        Assert.Equal(CodingExerciseTemplates.PythonCodeWritingGuidance, python);
        Assert.Contains("Python coding exercise", python);
        Assert.Contains("write Python in the editor", python);
        Assert.DoesNotContain("write C# in the editor", python);
        Assert.Equal(CodingExerciseTemplates.PythonCodeWritingGuidance, CodingExerciseTemplates.CodeWritingGuidanceFor(" PYTHON "));
        Assert.Equal(CodingExerciseTemplates.CodeWritingGuidance, CodingExerciseTemplates.CodeWritingGuidanceFor("csharp"));
        Assert.Equal(CodingExerciseTemplates.CodeWritingGuidance, CodingExerciseTemplates.CodeWritingGuidanceFor(null));
        Assert.Equal(CodingExerciseTemplates.CodeWritingGuidance, CodingExerciseTemplates.CodeWritingGuidanceFor("ruby"));
    }

    [Fact]
    public void Spoken_answers_do_not_trigger_static_review_but_code_snippets_do()
    {
        Assert.False(CodingExerciseTemplates.RequiresStaticReview(
            "concept",
            "How do you handle retries?",
            "I record events: each retry emits a metric."));
        Assert.True(CodingExerciseTemplates.RequiresStaticReview(
            "concept",
            "What does this code do?\n```csharp\nvar x = 1;\n```",
            "It increments the counter."));
        Assert.True(CodingExerciseTemplates.RequiresStaticReview(
            "concept",
            "How do you handle retries?",
            "public int RetryCount() { return 3; }"));
    }
}
