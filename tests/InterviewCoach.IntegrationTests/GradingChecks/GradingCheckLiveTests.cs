using InterviewCoach.GradingCheck;
using InterviewCoach.Infrastructure.Ai;

namespace InterviewCoach.IntegrationTests.GradingChecks;

public sealed class GradingCheckLiveTests
{
    [Fact]
    public async Task Three_samples_normalize_through_the_real_provider()
    {
        Assert.SkipUnless(
            Environment.GetEnvironmentVariable("GRADING_CHECK_LIVE") == "1",
            "Live grading check. Set GRADING_CHECK_LIVE=1 and the Gemini__ApiKey and Gemini__ReasoningModelId environment variables.");

        var modelId = RequireEnvironment("Gemini__ReasoningModelId");
        var options = new GeminiOptions
        {
            ApiKey = RequireEnvironment("Gemini__ApiKey"),
            ApiVersion = Environment.GetEnvironmentVariable("Gemini__ApiVersion") is { Length: > 0 } version
                ? version
                : "v1beta",
            ReasoningModelId = modelId,
        };
        var file = Assert.Single(CheckSets.Load(
            CheckSets.FindRepoRoot(AppContext.BaseDirectory), ["dotnet-backend-engineer"]));
        var three = file with
        {
            File = file.File with
            {
                Samples = [.. new[] { "strong", "adequate", "weak" }
                    .Select(quality => file.File.Samples.First(sample => sample.Quality == quality))],
            },
        };

        // Only the cost stop needs a rate, so a fixed one serves any model.
        var rates = new RateCard(
            new Dictionary<string, RateCardEntry>
            {
                [modelId] = new() { InputPerMillionUsd = 1.50m, OutputPerMillionUsd = 7.50m },
            },
            "live-test");
        var meter = new TokenMeter();

        var outcome = await GradingRunner.RunAsync(
            [three], GradingCheckProviders.Create(options, meter), meter, rates,
            new RunSettings(modelId, 1, 1, 1m), Task.Delay, TimeProvider.System,
            TestContext.Current.CancellationToken);

        Assert.True(outcome.Result is not null, outcome.StopReason);
        var calls = outcome.Result.Profiles.SelectMany(profile => profile.Samples)
            .SelectMany(sample => sample.Calls).ToList();
        Assert.Equal(3, calls.Count);
        Assert.All(calls, call => Assert.True(call.Valid));
    }

    private static string RequireEnvironment(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"Set the environment variable {name}.");
}
