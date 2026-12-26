using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.Interviews;

namespace InterviewCoach.GradingCheck;

// Counts the tokens of the run in memory, in place of the app's usage ledger.
public sealed class TokenMeter : IUsageLedger
{
    private long input;
    private long output;
    private long thinking;
    private long timedOut;

    public TokenUsage Total => new(
        Interlocked.Read(ref input), Interlocked.Read(ref output), Interlocked.Read(ref thinking));

    // Assumed usage of a request that timed out, high on purpose.
    public const long TimedOutInputTokens = 4_000;
    public const long TimedOutOutputTokens = 8_000;

    public long TimedOutSends => Interlocked.Read(ref timedOut);

    public void RecordTimedOutSend() => Interlocked.Increment(ref timedOut);

    // For the cost limit only: the reported tokens stay what Gemini reported.
    public TokenUsage TotalForLimit
    {
        get
        {
            var (input, output, thinking) = Total;
            var sends = TimedOutSends;
            return new TokenUsage(
                input + (sends * TimedOutInputTokens), output + (sends * TimedOutOutputTokens), thinking);
        }
    }

    public Task RecordAsync(UsageRecord record, CancellationToken cancellationToken)
    {
        Interlocked.Add(ref input, record.InputTokens);
        Interlocked.Add(ref output, record.OutputTokens);
        Interlocked.Add(ref thinking, record.ThinkingTokens);
        return Task.CompletedTask;
    }

    public Task<Guid> ReserveAsync(ReservationWrite reservation, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task ReleaseAsync(Guid entryId, decimal actualPhp, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task ReReserveAsync(ReservationWrite reservation, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task ReconcileAsync(Guid entryId, decimal actualPhp, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}

// Holds model text: it goes to the local samples.json only.
public sealed record CallDetail(string SampleId, int Repeat, bool Valid, string? Error, EvaluationView? Evaluation);

public sealed record RunOutcome(GradingResult? Result, IReadOnlyList<CallDetail> Details, string? StopReason);

public sealed record RunSettings(string ModelId, int Repeats, int Concurrency, decimal MaxUsd);

public static class GradingRunner
{
    private const int MaxRateRetries = 5;

    public static async Task<RunOutcome> RunAsync(
        IReadOnlyList<LoadedCheckFile> files, IGenerativeAIProvider provider, TokenMeter meter, RateCard rates,
        RunSettings settings, Func<TimeSpan, CancellationToken, Task> delay, TimeProvider clock, CancellationToken ct)
    {
        var samples = files.SelectMany(file => file.File.Samples.Select(sample => (File: file, Sample: sample))).ToList();
        var details = new CallDetail?[samples.Count * settings.Repeats];

        var stopReason = await CallAllAsync<EvaluationModel>(
            details.Length,
            index => Request(samples[index / settings.Repeats].File, samples[index / settings.Repeats].Sample),
            (index, model, error) =>
            {
                var (file, sample) = samples[index / settings.Repeats];
                var view = model is null
                    ? null
                    : EvaluationValidation.Normalize(
                        model, file.Rubric, Guid.NewGuid(), sample.CompetencyKey, sample.JudgedLevel, AsksStar(sample));
                details[index] = new CallDetail(
                    sample.Id, (index % settings.Repeats) + 1, view is not null,
                    error ?? (view is null ? "NoUsableDimension" : null), view);
            },
            provider, meter, rates, settings, delay, ct);

        var tokens = meter.Total;
        return stopReason is not null
            ? new RunOutcome(null, [.. details.OfType<CallDetail>()], stopReason)
            : new RunOutcome(
                Result(
                    files, details!, tokens,
                    rates.Estimate(settings.ModelId, tokens.Input, tokens.Output, tokens.Thinking).Usd, settings, clock),
                [.. details.OfType<CallDetail>()], null);
    }

    // Sends `count` calls with the run's concurrency, cost limit and rate limit waits. Each finished call goes to
    // `done` with the model output, or with the name of its error. Returns why the run stopped, or null.
    internal static async Task<string?> CallAllAsync<TModel>(
        int count, Func<int, StructuredRequest> request, Action<int, TModel?, string?> done,
        IGenerativeAIProvider provider, TokenMeter meter, RateCard rates, RunSettings settings,
        Func<TimeSpan, CancellationToken, Task> delay, CancellationToken ct)
        where TModel : class
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        string? stopReason = null;
        decimal Cost(TokenUsage tokens)
        {
            return rates.Estimate(settings.ModelId, tokens.Input, tokens.Output, tokens.Thinking).Usd;
        }

        void Stop(string reason)
        {
            Interlocked.CompareExchange(ref stopReason, reason, null);
            stop.Cancel();
            stop.Token.ThrowIfCancellationRequested();
        }

        void StopIfOverBudget()
        {
            if (Cost(meter.TotalForLimit) >= settings.MaxUsd)
            {
                Stop(meter.TimedOutSends == 0
                    ? "The estimated cost reached --max-usd."
                    : $"The estimated cost reached --max-usd. It includes {meter.TimedOutSends} timed-out requests, "
                        + $"each assumed to use {TokenMeter.TimedOutInputTokens} input and "
                        + $"{TokenMeter.TimedOutOutputTokens} output tokens.");
            }
        }

        // Returns the model output, or the name of the error that made it unusable.
        async Task<(TModel? Value, string? Error)> CallAsync(StructuredRequest prompt, CancellationToken token)
        {
            for (var retries = 0; ; retries++)
            {
                token.ThrowIfCancellationRequested();
                StopIfOverBudget();
                (TModel?, string?) outcome;
                try
                {
                    var response = await provider.GenerateStructuredAsync<TModel>(prompt, token);
                    outcome = (response.Value, null);
                }
                catch (AiException error) when (error is AiRateLimitException or AiFreeTierQuotaException)
                {
                    StopIfOverBudget();
                    if (retries < MaxRateRetries)
                    {
                        var seconds = error is AiRateLimitException limit
                            ? limit.RetryAfterSeconds
                            : ((AiFreeTierQuotaException)error).RetryAfterSeconds;
                        await delay(TimeSpan.FromSeconds(seconds), token);
                        continue;
                    }

                    if (error is AiFreeTierQuotaException)
                    {
                        Stop(error.Message);
                    }

                    return (null, error.GetType().Name);
                }
                catch (AiException error)
                    when (error is AiQuotaExceededException or AiKeyInvalidException or AiBillingRequiredException)
                {
                    Stop(error.Message);
                    throw;
                }
                catch (Exception error) when (error is AiException or HttpRequestException or JsonException)
                {
                    outcome = (null, error.GetType().Name);
                }

                StopIfOverBudget();
                return outcome;
            }
        }

        try
        {
            await Parallel.ForEachAsync(
                Enumerable.Range(0, count),
                new ParallelOptions { MaxDegreeOfParallelism = settings.Concurrency, CancellationToken = stop.Token },
                async (index, token) =>
                {
                    var (value, error) = await CallAsync(request(index), token);
                    done(index, value, error);
                });
        }
        catch (OperationCanceledException) when (stopReason is not null && !ct.IsCancellationRequested)
        {
        }

        ct.ThrowIfCancellationRequested();
        return stopReason;
    }

    private static bool AsksStar(CheckSample sample) =>
        BehavioralThemes.AsksStar(sample.QuestionType, false, sample.CompetencyKey);

    // The prompt input as AnswerEvaluationService builds it, from the version file instead of the database.
    private static StructuredRequest Request(LoadedCheckFile file, CheckSample sample)
    {
        // A behavioral theme is not a profile competency: it has no skills and no guidance.
        var competency = file.Profile.Competencies.SingleOrDefault(item => item.Key == sample.CompetencyKey);
        var skills = (competency?.Skills ?? [])
            .OrderBy(skill => skill.Key, StringComparer.Ordinal)
            .Select(skill => new MappedSkill(skill.Key, file.SkillNames[skill.Key]))
            .ToList();
        var expectations = competency?.LevelExpectations.ToDictionary(
            pair => pair.Key, pair => (string?)pair.Value, StringComparer.Ordinal) ?? [];
        var id = Guid.NewGuid();

        return new StructuredRequest(
            EvaluationPrompts.OperationId(id, id),
            TaskAliases.TextReasoning,
            EvaluationPrompts.SystemInstruction,
            EvaluationPrompts.UserContent(new EvaluationPromptInput(
                sample.Question,
                sample.Answer,
                sample.CompetencyKey,
                sample.QuestionType,
                sample.TargetLevel,
                sample.JudgedLevel,
                file.Rubric,
                skills,
                competency?.Description.Trim() ?? string.Empty,
                ProfileCompetencyGuidance.ExpectationFor(expectations, sample.JudgedLevel),
                AskStar: AsksStar(sample))),
            EvaluationPrompts.SchemaJson);
    }

    private static GradingResult Result(
        IReadOnlyList<LoadedCheckFile> files, IReadOnlyList<CallDetail> details, TokenUsage tokens, decimal usd,
        RunSettings settings, TimeProvider clock)
    {
        var profiles = new List<ProfileResult>();
        var all = new List<MetricSample>();
        var index = 0;
        foreach (var file in files)
        {
            var weights = file.Rubric.Dimensions.ToDictionary(item => item.Key, item => item.Weight);
            var results = new List<SampleResult>();
            var metricSamples = new List<MetricSample>();
            foreach (var sample in file.File.Samples)
            {
                var calls = details.Skip(index).Take(settings.Repeats)
                    .Select(detail => Score(detail, file.Rubric))
                    .ToList();
                index += settings.Repeats;
                results.Add(new SampleResult(sample.Id, sample.GroupId, sample.Quality, sample.Hash, calls));
                metricSamples.Add(new MetricSample(
                    sample.Id, sample.GroupId, sample.Quality, calls, weights, sample.Expected, sample.ExpectedStar));
            }

            profiles.Add(new ProfileResult(
                file.File.ProfileKey,
                file.File.ProfileVersion,
                file.File.RubricVersion,
                weights,
                file.File.Samples.Any(sample => sample.LabelStatus != "reviewed"),
                Metrics.Compute(metricSamples),
                results));

            // Two profiles may use the same group id, so it is made unique for the overall metrics.
            all.AddRange(metricSamples.Select(sample => sample with { GroupId = $"{file.File.ProfileKey}/{sample.GroupId}" }));
        }

        var overall = Metrics.Compute(all);
        return new GradingResult(
            EvaluationPrompts.PromptVersion,
            settings.ModelId,
            clock.GetUtcNow(),
            settings.Repeats,
            all.Count,
            profiles.Any(profile => profile.Provisional),
            overall["stabilityMean"].Value,
            overall,
            profiles,
            tokens,
            usd);
    }

    private static CallScore Score(CallDetail detail, RubricSnapshot rubric) => new(
        detail.Valid,
        detail.Evaluation is { } view
            ? rubric.Dimensions.ToDictionary(
                item => item.Key,
                item => view.Dimensions.FirstOrDefault(dimension => dimension.Key == item.Key)?.Score)
            : new Dictionary<string, int?>(),
        detail.Evaluation?.Star is { } star
            ? new Dictionary<string, string>
            {
                ["situation"] = star.Situation.Rating,
                ["task"] = star.Task.Rating,
                ["action"] = star.Action.Rating,
                ["result"] = star.Result.Rating,
            }
            : null);
}
