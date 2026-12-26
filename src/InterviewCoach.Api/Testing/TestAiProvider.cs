using System.Text.Json;
using System.Text.RegularExpressions;
using InterviewCoach.Application.Ai;
using InterviewCoach.Infrastructure.Interviews;

namespace InterviewCoach.Api.Testing;

// Testing environment only (TestAi:Enabled): a request whose content holds the marker gets a fixed valid output,
// so the design round browser test makes no model call. Every other request goes to the real provider.
public sealed partial class TestAiProvider(IGenerativeAIProvider inner) : IGenerativeAIProvider
{
    public const string Marker = "[e2e-fake-ai]";

    public Task<StructuredResult<T>> GenerateStructuredAsync<T>(
        StructuredRequest request, CancellationToken cancellationToken)
    {
        if (!request.UserContent.Contains(Marker, StringComparison.Ordinal)
            || Output(request) is not { } output)
        {
            return inner.GenerateStructuredAsync<T>(request, cancellationToken);
        }

        var value = JsonSerializer.SerializeToElement(output, JsonSerializerOptions.Web)
            .Deserialize<T>(JsonSerializerOptions.Web)!;
        return Task.FromResult(new StructuredResult<T>(value, "test-ai", 1));
    }

    private static object? Output(StructuredRequest request)
    {
        var schema = request.ResponseJsonSchema;
        if (schema == InterviewPrompts.SchemaJson)
        {
            return new { question = "What would you change at ten times the load?", isFollowUp = false, questionType = "" };
        }

        if (schema == EvaluationPrompts.SchemaJson)
        {
            return new
            {
                dimensions = Ids(RubricLine(), request).Select(key => new { key, score = 70, evidence = "Test evidence." }),
                strengths = new[] { "Test strength." },
                weaknesses = new[] { "Test weakness." },
                improvedAnswer = "Test improved answer.",
            };
        }

        if (schema == ReportPrompts.SchemaJson)
        {
            return new
            {
                overall = 70,
                assessedLevel = "senior",
                dimensions = Ids(RubricLine(), request).Select(key => new { key, score = 70, evidence = "Test evidence." }),
                strengths = new[] { "Test strength." },
                weaknesses = new[] { "Test weakness." },
                recommendedPractice = "Test practice.",
                recommendations = Array.Empty<object>(),
            };
        }

        return schema == DesignCheckPrompts.SchemaJson
            ? new { items = Ids(ChecklistLine(), request).Select(id => new { id, status = "met", evidence = "Test evidence." }) }
            : null;
    }

    private static IEnumerable<string> Ids(Regex line, StructuredRequest request) =>
        line.Matches(request.UserContent).Select(match => match.Groups[1].Value).Distinct().ToArray();

    // "- clarity (Clarity): weight 0.2"
    [GeneratedRegex(@"^- (\S+) \(.*\): weight ", RegexOptions.Multiline)]
    private static partial Regex RubricLine();

    // "- orders-volume (requirements): Asks for the order volume."
    [GeneratedRegex(@"^- (\S+) \([a-z_]+\): ", RegexOptions.Multiline)]
    private static partial Regex ChecklistLine();
}
