using System.Globalization;
using System.Text;
using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Infrastructure.Ai;

namespace InterviewCoach.GradingCheck;

// Exit codes: 0 no step 1 metric fails, 1 one does, 2 argument, configuration or file error, 3 stopped run.
public static class Cli
{
    private const int Passed = 0;
    private const int MetricFailed = 1;
    private const int Refused = 2;
    private const int Stopped = 3;

    private static readonly string[] Options =
        ["--profiles", "--repeats", "--concurrency", "--out", "--max-usd", "--accept", "--accepted-by"];

    public static async Task<int> RunAsync(
        string[] args, Func<string, string?> env, string repoRoot,
        Func<GeminiOptions, TokenMeter, IGenerativeAIProvider> providers, TextWriter console, CancellationToken ct)
    {
        try
        {
            return await ExecuteAsync(args, env, repoRoot, providers, console, ct);
        }
        catch (Exception error)
            when (error is CheckFileException or IOException or UnauthorizedAccessException or JsonException)
        {
            console.WriteLine(error.Message);
            return Refused;
        }
    }

    private static async Task<int> ExecuteAsync(
        string[] args, Func<string, string?> env, string repoRoot,
        Func<GeminiOptions, TokenMeter, IGenerativeAIProvider> providers, TextWriter console, CancellationToken ct)
    {
        int Refuse(string message)
        {
            console.WriteLine(message);
            return Refused;
        }

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var designCheck = false;
        for (var index = 0; index < args.Length; index++)
        {
            // The one option without a value.
            if (args[index] == "--design-check")
            {
                designCheck = true;
                continue;
            }

            if (!Options.Contains(args[index]))
            {
                return Refuse($"Unknown option '{args[index]}'.");
            }

            if (index + 1 == args.Length)
            {
                return Refuse($"{args[index]} needs a value.");
            }

            values[args[index]] = args[++index];
        }

        // No environment value, no AI call and nothing deleted.
        if (values.TryGetValue("--accept", out var run))
        {
            return Acceptance.Accept(
                Path.GetFullPath(run, repoRoot), values.GetValueOrDefault("--accepted-by"), repoRoot,
                TimeProvider.System, console);
        }

        // Without this, a mistyped accept command would start a paid run.
        if (values.ContainsKey("--accepted-by"))
        {
            return Refuse("--accepted-by needs --accept <run folder>.");
        }

        if (!int.TryParse(values.GetValueOrDefault("--repeats", "3"), CultureInfo.InvariantCulture, out var repeats)
            || repeats <= 0)
        {
            return Refuse("--repeats must be a whole number above 0.");
        }

        if (!int.TryParse(values.GetValueOrDefault("--concurrency", "4"), CultureInfo.InvariantCulture, out var concurrency)
            || concurrency <= 0)
        {
            return Refuse("--concurrency must be a whole number above 0.");
        }

        // No thousands separator: "2,50" must be refused, not read as 250.
        if (!decimal.TryParse(
                values.GetValueOrDefault("--max-usd", "5"), NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var maxUsd)
            || maxUsd <= 0)
        {
            return Refuse("--max-usd must be an amount above 0.");
        }

        var profiles = values.GetValueOrDefault("--profiles")
            ?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (profiles is { Length: 0 })
        {
            return Refuse("--profiles names no profile.");
        }

        if (designCheck && profiles is not null)
        {
            return Refuse("--design-check takes no --profiles.");
        }

        var apiKey = env("Gemini__ApiKey");
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return Refuse("Set the environment value Gemini__ApiKey.");
        }

        var modelId = env("Gemini__ReasoningModelId");
        if (string.IsNullOrWhiteSpace(modelId))
        {
            return Refuse("Set the environment value Gemini__ReasoningModelId.");
        }

        var options = new GeminiOptions { ApiKey = apiKey, ReasoningModelId = modelId };
        if (env("Gemini__ApiVersion") is { Length: > 0 } version)
        {
            options.ApiVersion = version;
        }

        if (Rates(repoRoot, modelId) is not { } rates)
        {
            return Refuse($"deploy/cloudrun.env.json has no rates for model '{modelId}'.");
        }

        var settings = new RunSettings(modelId, repeats, concurrency, maxUsd);
        if (designCheck)
        {
            var rounds = DesignCheckSet.Load(repoRoot);
            var output = Path.GetFullPath(values.GetValueOrDefault("--out", "artifacts/design-check"), repoRoot);
            return await DesignCheckAsync(rounds, output, options, rates, settings, providers, console, ct);
        }

        var files = CheckSets.Load(repoRoot, profiles);
        if (files.Count == 0)
        {
            return Refuse("tests/grading-checks holds no check file.");
        }

        // Only now that nothing can refuse the run: an old result must not pass for this run's.
        var folder = Path.GetFullPath(values.GetValueOrDefault("--out", "artifacts/grading-check"), repoRoot);
        Directory.CreateDirectory(folder);
        foreach (var name in new[] { "result.json", "samples.json", "summary.md" })
        {
            File.Delete(Path.Combine(folder, name));
        }

        var meter = new TokenMeter();
        var outcome = await GradingRunner.RunAsync(
            files, providers(options, meter), meter, rates,
            settings, Task.Delay, TimeProvider.System, ct);

        if (outcome.Result is not { } result)
        {
            return ReportStop(outcome.StopReason, meter, rates, modelId, console);
        }

        File.WriteAllText(Path.Combine(folder, "result.json"), JsonSerializer.Serialize(result, GradingResult.Json));
        File.WriteAllText(Path.Combine(folder, "samples.json"), JsonSerializer.Serialize(outcome.Details, GradingResult.Json));
        var summary = Summary(result);
        File.WriteAllText(Path.Combine(folder, "summary.md"), summary);

        foreach (var sample in result.Profiles.SelectMany(profile => profile.Samples))
        {
            console.WriteLine($"{sample.Id} {(sample.Calls.All(call => call.Valid) ? "ok" : "invalid")}");
        }

        console.WriteLine(summary);

        var failed = result.Profiles.Select(profile => profile.Metrics).Append(result.Metrics)
            .Any(metrics => Metrics.Step1.Any(key => metrics[key].Pass == false));
        return failed ? MetricFailed : Passed;
    }

    private static async Task<int> DesignCheckAsync(
        IReadOnlyList<LoadedDesignRound> rounds, string folder, GeminiOptions options, RateCard rates,
        RunSettings settings, Func<GeminiOptions, TokenMeter, IGenerativeAIProvider> providers, TextWriter console,
        CancellationToken ct)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "result.json");
        File.Delete(path);

        var meter = new TokenMeter();
        var outcome = await DesignCheckRunner.RunAsync(
            rounds, providers(options, meter), meter, rates, settings, Task.Delay, TimeProvider.System, ct);
        if (outcome.Result is not { } result)
        {
            return ReportStop(outcome.StopReason, meter, rates, settings.ModelId, console);
        }

        File.WriteAllText(path, JsonSerializer.Serialize(result, GradingResult.Json));
        foreach (var round in result.Rounds)
        {
            console.WriteLine($"{round.Id} {(round.Calls.All(call => call.Valid) ? "ok" : "invalid")}");
        }

        console.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Checklist agreement: {result.ChecklistAgreement:0.####}. Valid output: {result.ValidOutput:0.####}."));
        console.WriteLine(Spend(result.Tokens, result.CostUsd));
        return result.ChecklistAgreement < DesignCheckGate.MinAgreement ? MetricFailed : Passed;
    }

    private static int ReportStop(
        string? reason, TokenMeter meter, RateCard rates, string modelId, TextWriter console)
    {
        var spent = meter.Total;
        console.WriteLine($"Run stopped: {reason}");
        console.WriteLine(Spend(spent, rates.Estimate(modelId, spent.Input, spent.Output, spent.Thinking).Usd));
        return Stopped;
    }

    private static RateCard? Rates(string repoRoot, string modelId)
    {
        var values = JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(repoRoot, "deploy", "cloudrun.env.json")))!;

        decimal? Rate(string name) =>
            values.TryGetValue($"Gemini__RateCard__Models__{modelId}__{name}", out var text)
            && decimal.TryParse(text, CultureInfo.InvariantCulture, out var rate) && rate > 0
                ? rate
                : null;

        return Rate("InputPerMillionUsd") is { } input && Rate("OutputPerMillionUsd") is { } output
            ? new RateCard(
                new Dictionary<string, RateCardEntry>
                {
                    [modelId] = new() { InputPerMillionUsd = input, OutputPerMillionUsd = output },
                },
                values.GetValueOrDefault("Gemini__RateCard__Version", string.Empty))
            : null;
    }

    private static string Spend(TokenUsage tokens, decimal usd) => string.Create(
        CultureInfo.InvariantCulture,
        $"Tokens: input {tokens.Input}, output {tokens.Output}, thinking {tokens.Thinking}. Estimated cost: US${usd:0.0000}.");

    private static string Summary(GradingResult result)
    {
        var text = new StringBuilder();
        text.AppendLine(string.Create(CultureInfo.InvariantCulture, $"# Grading check: {result.PromptVersion}, {result.ModelId}"));
        text.AppendLine();
        text.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Run {result.RunAt:u}. Repeats {result.Repeats}. Samples {result.CountedSamples}. Provisional: {(result.Provisional ? "yes" : "no")}. Noise limit: {Number(result.NoiseLimit)}."));
        text.AppendLine();
        text.AppendLine(Spend(result.Tokens, result.EstimatedUsd));

        foreach (var (title, metrics) in result.Profiles
                     .Select(profile => (profile.ProfileKey, profile.Metrics))
                     .Prepend(("All profiles", result.Metrics)))
        {
            text.AppendLine();
            text.AppendLine($"## {title}");
            text.AppendLine();
            text.AppendLine("| Metric | Value | Threshold | Pass |");
            text.AppendLine("|---|---|---|---|");
            foreach (var (key, metric) in metrics)
            {
                var pass = metric.Pass switch { true => "pass", false => "fail", null => "no data" };
                text.AppendLine($"| {key} | {Number(metric.Value)} | {Number(metric.Threshold)} | {pass} |");
            }
        }

        return text.ToString();
    }

    private static string Number(double? value) => value?.ToString("0.####", CultureInfo.InvariantCulture) ?? "-";
}
