using System.Text.Json;
using InterviewCoach.Domain.Interviews;

namespace InterviewCoach.Application.Interviews;

public sealed class InterviewPlanner
{
    public const string PromptVersion = "interview-turn-7";

    private const string CodeWriting = "codeWriting";

    internal const int WrapUpMinutes = 3;
    private const int FollowUpCapPerCompetency = 2;
    private const int MinutesPerSlot = 5;
    private const int MinutesPerTurn = 3;
    private const int MinutesPerTheme = 3;
    private const int OpeningMinutes = 2;
    private const string BehavioralShare = "behavioral";
    private const decimal RequiredBoost = 1.25m;
    private const decimal NiceToHaveBoost = 1.10m;
    private const decimal MaxBoost = 1.7m;

    private static readonly string[] Levels =
    [
        InterviewTargetLevels.Junior,
        InterviewTargetLevels.Mid,
        InterviewTargetLevels.Senior,
        InterviewTargetLevels.Architect,
    ];

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public InterviewPlan Build(PlanInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.Competencies.Count == 0)
        {
            throw new ArgumentException("A plan needs at least one competency.", nameof(input));
        }

        var activeMinutes = Math.Max(1, input.DurationLimitMinutes - WrapUpMinutes);
        if (input.TargetLevel != InterviewTargetLevels.AiAssessed && !Levels.Contains(input.TargetLevel))
        {
            throw new ArgumentException($"Unknown target level '{input.TargetLevel}'.", nameof(input));
        }

        var startingLevel = input.TargetLevel == InterviewTargetLevels.AiAssessed
            ? InterviewTargetLevels.Mid
            : input.TargetLevel;
        var latestAnsweredAt = LatestAnsweredAt(input.PriorTurns);

        input.QuestionBlueprint.TryGetValue(startingLevel, out var levelMix);
        var themeCount = levelMix?.ContainsKey(BehavioralShare) == true
            ? 0
            : ThemeCount(startingLevel, input.DurationLimitMinutes);
        var themes = BehavioralThemes.All
            .OrderBy(theme => latestAnsweredAt.TryGetValue(theme.Key, out var answeredAt)
                ? answeredAt
                : DateTimeOffset.MinValue)
            .Take(themeCount)
            .Select(theme => theme.Key)
            .ToList();
        var technicalMinutes = themes.Count == 0
            ? activeMinutes
            : activeMinutes - (MinutesPerTheme * themes.Count) - OpeningMinutes;

        var limit = Math.Max(1, technicalMinutes / MinutesPerSlot);
        var ordered = input.Competencies
            .OrderBy(competency => latestAnsweredAt.TryGetValue(competency.Key, out var answeredAt)
                ? answeredAt
                : DateTimeOffset.MinValue)
            .ThenByDescending(competency => competency.CoverageWeight)
            .ThenBy(competency => competency.SortOrder)
            .ToList();
        var selected = new List<PlanCompetencySource>();
        var preferredKey = input.PreferredCompetencyKey?.Trim();
        if (!string.IsNullOrEmpty(preferredKey)
            && ordered.FirstOrDefault(competency => competency.Key == preferredKey) is { } preferred)
        {
            selected.Add(preferred);
        }

        selected.AddRange(ordered
            .Where(competency => !selected.Contains(competency))
            .Take(limit - selected.Count));
        selected = selected.OrderBy(competency => competency.SortOrder).ToList();

        var rawWeights = selected
            .Select(competency => competency.CoverageWeight * BoostMultiplier(competency, input.JobSignals))
            .ToList();
        var rawTotal = rawWeights.Sum();
        if (rawTotal <= 0m)
        {
            throw new ArgumentException("Competency coverage weights must sum to a positive value.", nameof(input));
        }

        var weights = rawWeights.Select(weight => weight / rawTotal).ToList();
        var minutes = AllocateMinutes(weights, technicalMinutes);

        var competencies = PlanCompetencies(selected, weights, minutes, startingLevel);

        var questionTypeMix = levelMix is null
            ? new Dictionary<string, decimal>(StringComparer.Ordinal)
            : new Dictionary<string, decimal>(levelMix, StringComparer.Ordinal);
        if (input.Channel == InterviewChannels.Voice
            && questionTypeMix.Remove(CodeWriting, out var codeWritingShare))
        {
            // Coding exercises are text-channel only; voice renormalizes the remaining shares.
            var remaining = 1m - codeWritingShare;
            foreach (var questionType in questionTypeMix.Keys.ToList())
            {
                questionTypeMix[questionType] /= remaining;
            }
        }

        var difficulty = input.TargetLevel == InterviewTargetLevels.AiAssessed
            ? new PlanDifficulty(Levels[0], Levels[^1])
            : ClampedDifficulty(startingLevel);

        return new InterviewPlan(
            input.ProfileKey,
            input.ProfileVersion,
            input.RubricVersion,
            input.TargetLevel,
            startingLevel,
            activeMinutes,
            WrapUpMinutes,
            FollowUpCapPerCompetency,
            PromptVersion,
            input.ReasoningModelId,
            questionTypeMix,
            difficulty,
            new AdaptationRules(WrapUpMinutes, FollowUpCapPerCompetency),
            competencies)
        {
            BehavioralThemes = themes,
        };
    }

    // One problem, fixed stages: no theme, opening or closing question.
    public InterviewPlan BuildDesignRound(PlanInput input, DesignProblem problem)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(problem);

        var keys = problem.SupportCompetencyKeys.Prepend(problem.LeadCompetencyKey).ToList();
        var sources = keys.Select(key => input.Competencies.Single(competency => competency.Key == key)).ToList();
        var support = 0.5m / problem.SupportCompetencyKeys.Count;
        var weights = keys.Select((_, index) => index == 0 ? 0.5m : support).ToList();
        var activeMinutes = input.DurationLimitMinutes - WrapUpMinutes;

        return new InterviewPlan(
            input.ProfileKey,
            input.ProfileVersion,
            input.RubricVersion,
            input.TargetLevel,
            input.TargetLevel,
            activeMinutes,
            WrapUpMinutes,
            FollowUpCapPerCompetency,
            PromptVersion,
            input.ReasoningModelId,
            new Dictionary<string, decimal>(StringComparer.Ordinal) { ["scenarioDesign"] = 1m },
            ClampedDifficulty(input.TargetLevel),
            new AdaptationRules(WrapUpMinutes, FollowUpCapPerCompetency),
            PlanCompetencies(sources, weights, AllocateMinutes(weights, activeMinutes), input.TargetLevel))
        {
            Format = InterviewFormats.DesignRound,
            DesignProblemId = problem.Id,
            Stages =
            [
                new(DesignStages.Requirements, 12),
                new(DesignStages.HighLevel, 25),
                new(DesignStages.DeepDive, 33),
                new(DesignStages.Failure, 20),
                new(DesignStages.Summary, 10),
            ],
        };
    }

    public string Serialize(InterviewPlan plan) => JsonSerializer.Serialize(plan, SerializerOptions);

    public InterviewPlan Parse(string planJson) =>
        JsonSerializer.Deserialize<InterviewPlan>(planJson, SerializerOptions)
        ?? throw new ArgumentException("The plan JSON is empty.", nameof(planJson));

    public string NextCompetency(
        InterviewPlan plan,
        IReadOnlyList<PlanTurnEvidence> turns,
        EvaluationDirective? directive = null)
    {
        ArgumentNullException.ThrowIfNull(plan);

        var counts = plan.Competencies
            .Select((competency, index) => new
            {
                Competency = competency,
                Index = index,
                PrimaryTurns = turns.Count(turn => !turn.IsFollowUp && turn.CompetencyKey == competency.Key),
            })
            .ToList();

        // A topic directive from an earlier evaluation steers one primary Turn, but only while its target has turns left (R3).
        if (directive?.Type == EvaluationDirectiveTypes.Topic
            && directive.CompetencyKey is { } key
            && counts.FirstOrDefault(entry =>
                entry.Competency.Key == key && entry.Competency.TargetTurns > entry.PrimaryTurns) is { } targeted)
        {
            return targeted.Competency.Key;
        }

        var open = counts.Where(entry => entry.Competency.TargetTurns > entry.PrimaryTurns).ToList();
        var ordered = open.Count > 0
            ? open.OrderByDescending(entry => entry.Competency.TargetTurns - entry.PrimaryTurns)
            : counts.OrderBy(entry => entry.PrimaryTurns);

        return ordered
            .ThenByDescending(entry => entry.Competency.Weight)
            .ThenBy(entry => entry.Index)
            .First()
            .Competency
            .Key;
    }

    public static string? RequiredTheme(
        InterviewPlan plan,
        IReadOnlyList<PlanTurnEvidence> turns,
        int remainingMinutes)
    {
        ArgumentNullException.ThrowIfNull(plan);

        var unasked = plan.BehavioralThemes
            .Where(theme => turns.All(turn => turn.CompetencyKey != theme))
            .ToList();
        return unasked.Count > 0 && remainingMinutes <= plan.WrapUpMinutes + (MinutesPerTheme * unasked.Count)
            ? unasked[0]
            : null;
    }

    public static bool ClosingDue(
        InterviewPlan plan,
        IReadOnlyList<PlanTurnEvidence> turns,
        int remainingMinutes)
    {
        ArgumentNullException.ThrowIfNull(plan);

        return plan.BehavioralThemes.Count > 0
            && remainingMinutes <= plan.WrapUpMinutes
            && turns.All(turn => turn.CompetencyKey != BehavioralThemes.ClosingKey)
            && turns.Any(turn => BehavioralThemes.Find(turn.CompetencyKey) is not null);
    }

    // A difficulty directive moves that Turn's band one step up, clamped; ai_assessed already spans every level (R3).
    public static PlanDifficulty EffectiveDifficulty(InterviewPlan plan, EvaluationDirective? directive)
    {
        ArgumentNullException.ThrowIfNull(plan);

        if (directive?.Type != EvaluationDirectiveTypes.Difficulty
            || plan.TargetLevel == InterviewTargetLevels.AiAssessed)
        {
            return plan.Difficulty;
        }

        return new PlanDifficulty(
            Step(plan.Difficulty.MinLevel),
            Step(plan.Difficulty.MaxLevel));
    }

    private static List<PlanCompetency> PlanCompetencies(
        IReadOnlyList<PlanCompetencySource> sources,
        IReadOnlyList<decimal> weights,
        IReadOnlyList<int> minutes,
        string level) =>
        sources
            .Select((competency, index) => new PlanCompetency(
                competency.Key,
                competency.DisplayName,
                weights[index],
                minutes[index],
                Math.Max(1, (int)Math.Round(minutes[index] / (decimal)MinutesPerTurn, MidpointRounding.AwayFromZero)),
                level,
                competency.LevelExpectations.TryGetValue(level, out var objective) ? objective : string.Empty,
                competency.ScenarioSeeds.ToList()))
            .ToList();

    private static Dictionary<string, DateTimeOffset> LatestAnsweredAt(IReadOnlyList<PriorTurnEvidence> priorTurns)
    {
        var latest = new Dictionary<string, DateTimeOffset>(StringComparer.Ordinal);
        foreach (var turn in priorTurns)
        {
            if (!latest.TryGetValue(turn.CompetencyKey, out var current) || turn.AnsweredAt > current)
            {
                latest[turn.CompetencyKey] = turn.AnsweredAt;
            }
        }

        return latest;
    }

    private static decimal BoostMultiplier(PlanCompetencySource competency, JobDescriptionSignals? signals)
    {
        if (signals is null || competency.SkillKeys.Count == 0)
        {
            return 1m;
        }

        var skills = new HashSet<string>(competency.SkillKeys, StringComparer.Ordinal);
        var requiredKeys = signals.RequiredSkillKeys
            .Where(key => !string.IsNullOrEmpty(key))
            .ToHashSet(StringComparer.Ordinal);
        var required = Math.Min(2, requiredKeys.Count(skills.Contains));
        var niceToHave = Math.Min(2, signals.NiceToHaveSkillKeys
            .Where(key => !string.IsNullOrEmpty(key) && !requiredKeys.Contains(key))
            .Distinct(StringComparer.Ordinal)
            .Count(skills.Contains));

        return Math.Min(Power(RequiredBoost, required) * Power(NiceToHaveBoost, niceToHave), MaxBoost);
    }

    private static List<int> AllocateMinutes(IReadOnlyList<decimal> weights, int activeMinutes)
    {
        var remaining = activeMinutes - weights.Count;
        var quotas = weights.Select(weight => remaining * weight).ToList();
        var minutes = quotas.Select(quota => 1 + (int)Math.Floor(quota)).ToList();

        var leftover = activeMinutes - minutes.Sum();
        var remainderOrder = Enumerable.Range(0, weights.Count)
            .OrderByDescending(index => quotas[index] - Math.Floor(quotas[index]))
            .ThenBy(index => index)
            .ToList();
        for (var index = 0; index < leftover; index++)
        {
            minutes[remainderOrder[index % remainderOrder.Count]]++;
        }

        return minutes;
    }

    private static int ThemeCount(string startingLevel, int durationLimitMinutes)
    {
        if (startingLevel == InterviewTargetLevels.Junior || durationLimitMinutes < 30)
        {
            return 0;
        }

        return startingLevel == InterviewTargetLevels.Mid || durationLimitMinutes < 45 ? 1 : 2;
    }

    private static PlanDifficulty ClampedDifficulty(string level)
    {
        var index = Math.Max(0, Array.IndexOf(Levels, level));
        return new PlanDifficulty(
            Levels[Math.Max(0, index - 1)],
            Levels[Math.Min(Levels.Length - 1, index + 1)]);
    }

    private static string Step(string level)
    {
        var index = Math.Max(0, Array.IndexOf(Levels, level));
        return Levels[Math.Min(Levels.Length - 1, index + 1)];
    }

    private static decimal Power(decimal value, int exponent)
    {
        var result = 1m;
        for (var index = 0; index < exponent; index++)
        {
            result *= value;
        }

        return result;
    }
}
