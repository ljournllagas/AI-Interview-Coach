using System.Globalization;

namespace InterviewCoach.GradingCheck;

// What dotnet test and --accept hold a design check result to: no AI call.
public static class DesignCheckGate
{
    public const double MinAgreement = 0.8;
    private const double MinValidOutput = 0.95;
    private const int MinRepeats = 3;

    // Empty means the gate passes. Each string is one failure.
    public static IReadOnlyList<string> Check(
        IReadOnlyList<DesignCheckResult> results, IReadOnlyList<LoadedDesignRound> rounds, string promptVersion,
        string modelId)
    {
        var current = results
            .Where(result => result.Accepted && result.PromptVersion == promptVersion && result.ModelId == modelId)
            .MaxBy(result => result.RunAt);
        return current is null
            ?
            [
                $"No accepted design check result for prompt version '{promptVersion}' and model '{modelId}'. "
                + "Run the design check and accept the result (tests/grading-checks/README.md).",
            ]
            : Completeness(current, rounds);
    }

    // The numbers are counted from the calls, not read from the result.
    public static IReadOnlyList<string> Completeness(DesignCheckResult result, IReadOnlyList<LoadedDesignRound> rounds)
    {
        var failures = new List<string>();
        if (result.Repeats < MinRepeats || result.Rounds.Any(round => round.Calls.Count < MinRepeats))
        {
            failures.Add($"The result has fewer than {MinRepeats} repeats.");
        }

        foreach (var item in rounds)
        {
            var stored = result.Rounds.FirstOrDefault(round => round.Id == item.Round.Id);
            if (stored is null)
            {
                failures.Add($"{item.Round.Id}: the result lacks this round.");
            }
            else if (stored.Hash != item.Hash)
            {
                failures.Add($"{item.Round.Id}: the round changed since the run.");
            }
        }

        var (validOutput, agreement) = Score(result.Rounds, rounds);
        if (validOutput < MinValidOutput)
        {
            failures.Add("Valid output is below 95%.");
        }

        if (agreement < MinAgreement)
        {
            failures.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"Checklist agreement is {agreement:0.####}, below {MinAgreement}."));
        }

        return failures;
    }

    // Agreement: matched expected statuses over all expected statuses across calls. A failed call matches none.
    public static (double ValidOutput, double ChecklistAgreement) Score(
        IReadOnlyList<DesignRoundResult> results, IReadOnlyList<LoadedDesignRound> rounds)
    {
        int calls = 0, valid = 0, expected = 0, matched = 0;
        foreach (var result in results)
        {
            if (rounds.FirstOrDefault(item => item.Round.Id == result.Id && item.Hash == result.Hash) is not { } item)
            {
                continue;
            }

            foreach (var call in result.Calls)
            {
                calls++;
                expected += item.Round.ExpectedChecklist.Count;
                if (call.Valid)
                {
                    valid++;
                    matched += item.Round.ExpectedChecklist.Count(
                        pair => call.Statuses.GetValueOrDefault(pair.Key) == pair.Value);
                }
            }
        }

        return (calls == 0 ? 0 : (double)valid / calls, expected == 0 ? 0 : (double)matched / expected);
    }
}
