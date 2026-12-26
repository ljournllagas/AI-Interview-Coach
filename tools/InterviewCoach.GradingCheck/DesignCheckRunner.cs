using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.Interviews;

namespace InterviewCoach.GradingCheck;

public sealed record DesignRoundCall(bool Valid, IReadOnlyDictionary<string, string> Statuses);

public sealed record DesignRoundResult(string Id, string Hash, IReadOnlyList<DesignRoundCall> Calls);

// Ids, statuses, numbers and hashes only: this record is committed, so it never holds answer or model text.
public sealed record DesignCheckResult(
    string PromptVersion, string ModelId, DateTimeOffset RunAt, int Repeats,
    IReadOnlyList<DesignRoundResult> Rounds, double ValidOutput, double ChecklistAgreement,
    TokenUsage Tokens, decimal CostUsd, bool Accepted, string? AcceptedBy, DateTimeOffset? AcceptedAt);

public sealed record DesignRunOutcome(DesignCheckResult? Result, string? StopReason);

public static class DesignCheckRunner
{
    public static async Task<DesignRunOutcome> RunAsync(
        IReadOnlyList<LoadedDesignRound> rounds, IGenerativeAIProvider provider, TokenMeter meter, RateCard rates,
        RunSettings settings, Func<TimeSpan, CancellationToken, Task> delay, TimeProvider clock, CancellationToken ct)
    {
        var requests = rounds.Select(Request).ToList();
        var calls = new DesignRoundCall[rounds.Count * settings.Repeats];
        var stopReason = await GradingRunner.CallAllAsync<DesignCheckModel>(
            calls.Length,
            index => requests[index / settings.Repeats],
            (index, model, _) => calls[index] = Call(rounds[index / settings.Repeats], model),
            provider, meter, rates, settings, delay, ct);
        if (stopReason is not null)
        {
            return new(null, stopReason);
        }

        var results = rounds
            .Select((item, index) => new DesignRoundResult(
                item.Round.Id, item.Hash, calls.Skip(index * settings.Repeats).Take(settings.Repeats).ToList()))
            .ToList();
        var (validOutput, agreement) = DesignCheckGate.Score(results, rounds);
        var tokens = meter.Total;
        return new(
            new DesignCheckResult(
                DesignCheckPrompts.PromptVersion, settings.ModelId, clock.GetUtcNow(), settings.Repeats, results,
                validOutput, agreement, tokens,
                rates.Estimate(settings.ModelId, tokens.Input, tokens.Output, tokens.Thinking).Usd,
                false, null, null),
            null);
    }

    // The prompt as DesignCheckService builds it.
    private static StructuredRequest Request(LoadedDesignRound item) => new(
        $"design-check-{Guid.NewGuid()}",
        TaskAliases.TextReasoning,
        DesignCheckPrompts.SystemInstruction,
        DesignCheckPrompts.UserContent(new DesignCheckPromptInput(
            item.Problem,
            item.Round.Level,
            item.Round.Answers,
            DesignBoardRules.Normalize(item.Round.Board).Board is { } board ? DesignBoardText.Render(board) : null)),
        DesignCheckPrompts.SchemaJson);

    // Valid: the model marked at least one item of the level. The app's rules then give each item a status.
    private static DesignRoundCall Call(LoadedDesignRound item, DesignCheckModel? model)
    {
        var levelItems = item.LevelItems;
        var usable = model?.Items?.Any(mark =>
            mark is { Status: "met" or "partial" or "missing" } && levelItems.Any(check => check.Id == mark.Id)) == true;
        if (!usable)
        {
            return new(false, new Dictionary<string, string>());
        }

        var answered = item.Round.Answers.Select(answer => answer.Stage).ToHashSet(StringComparer.Ordinal);
        return new(true, DesignCheckRules.Normalize(model!, levelItems, answered)
            .ToDictionary(view => view.Id, view => view.Status));
    }
}
