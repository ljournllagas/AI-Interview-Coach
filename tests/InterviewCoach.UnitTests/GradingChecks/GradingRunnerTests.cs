using System.Text.Json;
using System.Text.Json.Nodes;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Interviews;
using InterviewCoach.GradingCheck;
using InterviewCoach.Infrastructure.Ai;

namespace InterviewCoach.UnitTests.GradingChecks;

public sealed class GradingRunnerTests : IDisposable
{
    private const string Model = "m";

    private static readonly RateCard Rates = new(
        new Dictionary<string, RateCardEntry> { [Model] = new() { InputPerMillionUsd = 1.5m, OutputPerMillionUsd = 7.5m } },
        "test");

    private readonly TempRepo repo = new();
    private readonly TokenMeter meter = new();
    private readonly List<TimeSpan> waits = [];
    private readonly StringWriter console = new();

    public GradingRunnerTests()
    {
        repo.Write(TempRepo.ThreeSamples());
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

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string Out => Path.Combine(repo.Root, "artifacts", "grading-check");

    private static EvaluationModel Scored(int score, string key = "technical_accuracy") => new(
        [new EvaluationDimensionModel(key, null, score, true, "evidence")], [], [], "SECRET-IMPROVED", null);

    private static EvaluationModel ByQuality(StructuredRequest request) => Scored(
        request.UserContent.Contains("SECRET-ANSWER strong", StringComparison.Ordinal) ? 9
        : request.UserContent.Contains("SECRET-ANSWER adequate", StringComparison.Ordinal) ? 6
        : 3);

    private FakeProvider Provider(Func<StructuredRequest, int, EvaluationModel>? respond = null, long outputTokens = 10) =>
        new(meter, respond ?? ((request, _) => ByQuality(request)), outputTokens);

    private Task<RunOutcome> Run(
        FakeProvider provider, int repeats = 3, int concurrency = 1, decimal maxUsd = 5m) =>
        GradingRunner.RunAsync(
            CheckSets.Load(repo.Root),
            provider,
            meter,
            Rates,
            new RunSettings(Model, repeats, concurrency, maxUsd),
            (wait, _) =>
            {
                waits.Add(wait);
                return Task.CompletedTask;
            },
            TimeProvider.System,
            Ct);

    [Fact]
    public async Task A_run_reports_metrics_calls_tokens_and_cost()
    {
        var provider = Provider();

        var outcome = await Run(provider, concurrency: 4);

        var result = outcome.Result!;
        Assert.Null(outcome.StopReason);
        Assert.Equal("answer-eval-7", result.PromptVersion);
        Assert.Equal(Model, result.ModelId);
        Assert.Equal(11, result.Metrics.Count);
        Assert.Equal(11, Assert.Single(result.Profiles).Metrics.Count);
        Assert.Equal(1.0, result.Metrics["order"].Value);
        Assert.True(result.Provisional);
        Assert.Equal(3, result.CountedSamples);
        Assert.Equal(3, result.Repeats);
        Assert.Equal(result.Metrics["stabilityMean"].Value, result.NoiseLimit);
        // Literal totals of nine calls: comparing with meter.Total would not see a lost token kind.
        Assert.Equal(new TokenUsage(900, 90, 45), result.Tokens);
        Assert.Equal(Rates.Estimate(Model, 900, 90, 45).Usd, result.EstimatedUsd);
        Assert.Equal(9, provider.Requests.Count);
        Assert.All(provider.Requests, request => Assert.Equal(TaskAliases.TextReasoning, request.TaskAlias));
        Assert.Contains("Judge at level: mid", provider.Requests[0].UserContent, StringComparison.Ordinal);
        Assert.Equal(9, result.Profiles[0].Samples.Sum(sample => sample.Calls.Count(call => call.Valid)));
        Assert.Equal(9, outcome.Details.Count);
        Assert.Equal(
            ["dotnet:async-concurrency:mid:strong:01", "dotnet:async-concurrency:mid:adequate:01", "dotnet:async-concurrency:mid:weak:01"],
            result.Profiles[0].Samples.Select(sample => sample.Id));
        Assert.Equal(9, result.Profiles[0].Samples[0].Calls[0].Scores["technical_accuracy"]);
        Assert.Null(result.Profiles[0].Samples[0].Calls[0].Scores["communication_clarity"]);
    }

    [Fact]
    public async Task A_profile_with_only_reviewed_samples_is_not_provisional()
    {
        var file = TempRepo.ThreeSamples();
        foreach (var sample in file["samples"]!.AsArray())
        {
            sample!["labelStatus"] = "reviewed";
        }

        repo.Write(file);

        var result = (await Run(Provider())).Result!;

        Assert.False(result.Provisional);
        Assert.False(result.Profiles[0].Provisional);
        Assert.Equal(3, result.CountedSamples);
    }

    [Fact]
    public async Task The_prompt_carries_the_version_file_guidance_with_skills_in_key_order()
    {
        var provider = Provider();

        await Run(provider, repeats: 1);

        var content = provider.Requests[0].UserContent;
        var positions = new[] { "- async-await", "- cancellation", "- parallelism-channels", "- thread-safety-synchronization" }
            .Select(skill => content.IndexOf(skill, StringComparison.Ordinal))
            .ToList();
        Assert.All(positions, position => Assert.True(position >= 0));
        Assert.Equal(positions.Order(), positions);
        Assert.Contains("Competency description: ", content, StringComparison.Ordinal);
        Assert.Contains("Expected at mid: ", content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_behavioral_sample_of_a_theme_is_graded_without_guidance_and_records_the_star_ratings()
    {
        repo.Write(TempRepo.CheckFile(TempRepo.BehavioralSample()));
        var part = new StarPartModel("clear", "SECRET-EVIDENCE");
        var provider = Provider((_, _) => Scored(8) with
        {
            Star = new StarModel(part, part, part, new StarPartModel("weak", "SECRET-EVIDENCE"), "own", true),
        });

        var result = (await Run(provider, repeats: 1)).Result!;

        var content = provider.Requests[0].UserContent;
        Assert.Contains("Also return a star object", content, StringComparison.Ordinal);
        Assert.DoesNotContain("Competency description: ", content, StringComparison.Ordinal);
        Assert.DoesNotContain("Expected at ", content, StringComparison.Ordinal);
        Assert.Contains("No mapped skills", content, StringComparison.Ordinal);
        Assert.Equal(
            new Dictionary<string, string>
            {
                ["situation"] = "clear",
                ["task"] = "clear",
                ["action"] = "clear",
                ["result"] = "weak",
            },
            result.Profiles[0].Samples[0].Calls[0].Star);
        Assert.Equal(0.75, result.Metrics["starAgreement"].Value);
        Assert.DoesNotContain("SECRET-", JsonSerializer.Serialize(result, GradingResult.Json), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_technical_sample_is_not_asked_for_a_star_and_records_none()
    {
        var provider = Provider();

        var result = (await Run(provider, repeats: 1)).Result!;

        Assert.DoesNotContain("Also return a star object", provider.Requests[0].UserContent, StringComparison.Ordinal);
        Assert.Null(result.Profiles[0].Samples[0].Calls[0].Star);
        Assert.Null(result.Metrics["starAgreement"].Value);
        Assert.DoesNotContain("\"star\"", JsonSerializer.Serialize(result, GradingResult.Json), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("unavailable")]
    [InlineData("http")]
    [InlineData("json")]
    [InlineData("no usable dimension")]
    public async Task A_failed_call_is_invalid_output_and_the_run_continues(string fault)
    {
        var provider = Provider((request, call) => call != 1
            ? ByQuality(request)
            : fault switch
            {
                "unavailable" => throw new AiProviderUnavailableException(),
                "http" => throw new HttpRequestException("x"),
                "json" => throw new JsonException("x"),
                _ => Scored(5, "not-a-dimension"),
            });

        var outcome = await Run(provider);

        Assert.Equal(9, provider.Requests.Count);
        var calls = outcome.Result!.Profiles[0].Samples[0].Calls;
        Assert.False(calls[0].Valid);
        Assert.Empty(calls[0].Scores);
        Assert.True(calls[1].Valid);
        Assert.False(outcome.Details[0].Valid);
        Assert.NotNull(outcome.Details[0].Error);
    }

    [Fact]
    public async Task A_rate_limit_waits_and_sends_again()
    {
        var provider = Provider((request, call) =>
            call <= 2 ? throw new AiRateLimitException(7) : ByQuality(request));

        var outcome = await Run(provider, repeats: 1);

        Assert.Equal([TimeSpan.FromSeconds(7), TimeSpan.FromSeconds(7)], waits);
        Assert.True(outcome.Result!.Profiles[0].Samples[0].Calls[0].Valid);
    }

    [Fact]
    public async Task A_rate_limit_after_five_retries_is_invalid_output()
    {
        var provider = Provider((request, call) =>
            call <= 6 ? throw new AiRateLimitException(7) : ByQuality(request));

        var outcome = await Run(provider, repeats: 1);

        Assert.Equal(5, waits.Count);
        Assert.False(outcome.Result!.Profiles[0].Samples[0].Calls[0].Valid);
        Assert.True(outcome.Result.Profiles[0].Samples[1].Calls[0].Valid);
    }

    [Fact]
    public async Task A_free_tier_quota_after_five_retries_stops_the_run()
    {
        var provider = Provider((_, _) => throw new AiFreeTierQuotaException(7));

        var outcome = await Run(provider);

        Assert.Null(outcome.Result);
        Assert.NotNull(outcome.StopReason);
        Assert.Equal(5, waits.Count);
        Assert.Equal(6, provider.Requests.Count);
    }

    [Theory]
    [InlineData("key")]
    [InlineData("quota")]
    [InlineData("billing")]
    public async Task A_key_quota_or_billing_error_stops_the_run_at_once(string fault)
    {
        var provider = Provider((_, _) => throw (fault switch
        {
            "key" => new AiKeyInvalidException(),
            "quota" => new AiQuotaExceededException(7),
            _ => (AiException)new AiBillingRequiredException(),
        }));

        var outcome = await Run(provider);

        Assert.Null(outcome.Result);
        Assert.NotNull(outcome.StopReason);
        Assert.Single(provider.Requests);
    }

    [Fact]
    public async Task Reaching_the_cost_limit_stops_the_run_and_sends_no_more_calls()
    {
        // The limit sits between one call's cost without thinking tokens and with them.
        var provider = Provider();

        var outcome = await Run(provider, maxUsd: 0.00025m);

        Assert.Single(provider.Requests);
        Assert.Null(outcome.Result);
        Assert.Contains("--max-usd", outcome.StopReason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_callers_cancellation_propagates()
    {
        using var cancel = new CancellationTokenSource();
        var provider = Provider((request, _) =>
        {
            cancel.Cancel();
            return ByQuality(request);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => GradingRunner.RunAsync(
            CheckSets.Load(repo.Root), provider, meter, Rates, new RunSettings(Model, 3, 1, 5m),
            Task.Delay, TimeProvider.System, cancel.Token));

        Assert.Single(provider.Requests);
    }

    [Fact]
    public async Task A_timed_out_request_counts_toward_the_cost_limit_but_not_the_reported_tokens()
    {
        using var transport = new TimingOutTransport();
        var provider = GradingCheckProviders.Create(
            new GeminiOptions { ApiKey = "k", ReasoningModelId = Model }, meter, transport);

        var outcome = await GradingRunner.RunAsync(
            CheckSets.Load(repo.Root), provider, meter, Rates, new RunSettings(Model, 1, 1, 0.1m),
            Task.Delay, TimeProvider.System, Ct);

        // One call and its provider retries: no second call starts.
        Assert.Equal(4, transport.Sends);
        Assert.Null(outcome.Result);
        Assert.Contains("timed-out", outcome.StopReason, StringComparison.Ordinal);
        Assert.Equal(new TokenUsage(0, 0, 0), meter.Total);
    }

    [Fact]
    public async Task A_decimal_comma_in_the_cost_limit_is_refused_and_not_read_as_250()
    {
        var providers = new List<FakeProvider>();

        var code = await Cli(["--max-usd", "2,50"], providers: providers);

        Assert.Equal(2, code);
        Assert.Empty(providers);
    }

    private sealed class TimingOutTransport : HttpMessageHandler
    {
        public int Sends { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Sends++;
            throw new TaskCanceledException("timeout");
        }
    }

    private Task<int> Cli(
        string[] args,
        Func<StructuredRequest, int, EvaluationModel>? respond = null,
        Dictionary<string, string>? env = null,
        Action<GeminiOptions>? options = null,
        List<FakeProvider>? providers = null)
    {
        env ??= new() { ["Gemini__ApiKey"] = "SECRET-KEY", ["Gemini__ReasoningModelId"] = Model };
        return GradingCheck.Cli.RunAsync(
            args,
            name => env.GetValueOrDefault(name),
            repo.Root,
            (given, shared) =>
            {
                options?.Invoke(given);
                var provider = new FakeProvider(shared, respond ?? ((request, _) => ByQuality(request)), 10);
                providers?.Add(provider);
                return provider;
            },
            console,
            Ct);
    }

    [Fact]
    public async Task A_passing_run_writes_three_files_and_exits_0()
    {
        var providers = new List<FakeProvider>();

        var exit = await Cli([], providers: providers);

        Assert.Equal(0, exit);
        Assert.Equal(9, Assert.Single(providers).Requests.Count);
        var result = JsonSerializer.Deserialize<GradingResult>(
            File.ReadAllText(Path.Combine(Out, "result.json")), GradingResult.Json)!;
        Assert.Equal(3, result.Repeats);
        Assert.False(result.Accepted);
        Assert.True(File.Exists(Path.Combine(Out, "samples.json")));
        Assert.Contains("| order |", File.ReadAllText(Path.Combine(Out, "summary.md")), StringComparison.Ordinal);
        Assert.Contains("dotnet:async-concurrency:mid:weak:01 ok", console.ToString(), StringComparison.Ordinal);
        Assert.Contains("| stabilityWorst |", console.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task No_question_answer_model_text_or_key_reaches_the_console_or_the_committed_result()
    {
        await Cli([]);

        foreach (var text in new[]
                 {
                     console.ToString(),
                     File.ReadAllText(Path.Combine(Out, "result.json")),
                     File.ReadAllText(Path.Combine(Out, "summary.md")),
                 })
        {
            Assert.DoesNotContain("SECRET-", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Why does a controller", text, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("SECRET-KEY", File.ReadAllText(Path.Combine(Out, "samples.json")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_failed_step_1_metric_exits_1()
    {
        var exit = await Cli([], respond: (request, _) => Scored(
            request.UserContent.Contains("SECRET-ANSWER weak", StringComparison.Ordinal) ? 9 : 5));

        Assert.Equal(1, exit);
        Assert.True(File.Exists(Path.Combine(Out, "result.json")));
    }

    [Fact]
    public async Task A_stopped_run_exits_3_and_leaves_no_result()
    {
        Directory.CreateDirectory(Out);
        foreach (var file in new[] { "result.json", "samples.json", "summary.md" })
        {
            File.WriteAllText(Path.Combine(Out, file), "old");
        }

        var exit = await Cli([], respond: (_, _) => throw new AiKeyInvalidException());

        Assert.Equal(3, exit);
        Assert.False(File.Exists(Path.Combine(Out, "result.json")));
        Assert.False(File.Exists(Path.Combine(Out, "samples.json")));
        Assert.False(File.Exists(Path.Combine(Out, "summary.md")));
    }

    [Theory]
    [InlineData("--repeats 0", "--repeats")]
    [InlineData("--concurrency -1", "--concurrency")]
    [InlineData("--max-usd 0", "--max-usd")]
    [InlineData("--max-usd", "--max-usd")]
    [InlineData("--bogus 1", "--bogus")]
    [InlineData("--profiles nope", "nope")]
    [InlineData("--profiles ,", "--profiles")]
    public async Task A_bad_argument_exits_2_and_keeps_an_earlier_result(string args, string named)
    {
        Directory.CreateDirectory(Out);
        File.WriteAllText(Path.Combine(Out, "result.json"), "old");

        var exit = await Cli(args.Split(' '));

        Assert.Equal(2, exit);
        Assert.Contains(named, console.ToString(), StringComparison.Ordinal);
        Assert.Equal("old", File.ReadAllText(Path.Combine(Out, "result.json")));
    }

    [Theory]
    [InlineData("Gemini__ApiKey")]
    [InlineData("Gemini__ReasoningModelId")]
    public async Task A_missing_environment_value_exits_2_and_is_named(string missing)
    {
        var env = new Dictionary<string, string> { ["Gemini__ApiKey"] = "k", ["Gemini__ReasoningModelId"] = Model };
        env.Remove(missing);

        Assert.Equal(2, await Cli([], env: env));
        Assert.Contains(missing, console.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_model_without_rates_exits_2()
    {
        var env = new Dictionary<string, string> { ["Gemini__ApiKey"] = "k", ["Gemini__ReasoningModelId"] = "unpriced" };

        Assert.Equal(2, await Cli([], env: env));
        Assert.Contains("unpriced", console.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_bad_check_file_exits_2_before_any_call()
    {
        var file = TempRepo.ThreeSamples();
        file["samples"]![0]!["competencyKey"] = "dotnet.nope";
        repo.Write(file);
        var providers = new List<FakeProvider>();

        Assert.Equal(2, await Cli([], providers: providers));
        Assert.Empty(providers.SelectMany(provider => provider.Requests));
    }

    [Theory]
    [InlineData(null, "v1beta")]
    [InlineData("v1", "v1")]
    public async Task The_provider_gets_the_key_model_and_api_version_from_the_environment(string? version, string expected)
    {
        var env = new Dictionary<string, string> { ["Gemini__ApiKey"] = "k", ["Gemini__ReasoningModelId"] = Model };
        if (version is not null)
        {
            env["Gemini__ApiVersion"] = version;
        }

        GeminiOptions? given = null;

        await Cli(["--profiles", TempRepo.Profile, "--repeats", "1"], env: env, options: value => given = value);

        Assert.Equal(expected, given!.ApiVersion);
        Assert.Equal("k", given.ApiKey);
        Assert.Equal(Model, given.ReasoningModelId);
    }

    private sealed class FakeProvider(
        TokenMeter meter, Func<StructuredRequest, int, EvaluationModel> respond, long outputTokens) : IGenerativeAIProvider
    {
        public List<StructuredRequest> Requests { get; } = [];

        public async Task<StructuredResult<T>> GenerateStructuredAsync<T>(
            StructuredRequest request, CancellationToken cancellationToken)
        {
            int call;
            lock (Requests)
            {
                Requests.Add(request);
                call = Requests.Count;
            }

            await meter.RecordAsync(
                new UsageRecord(request.OperationId, request.TaskAlias, Model, 100, outputTokens, 5, "{}"),
                cancellationToken);
            return new StructuredResult<T>((T)(object)respond(request, call), Model, 1);
        }
    }
}
