namespace InterviewCoach.Application.Search;

public sealed record SearchQuery(
    string Q,
    string Type,
    string Profile,
    string Level,
    int Limit,
    int Offset);

public sealed record SearchItemView(
    string Id,
    string Type,
    string Title,
    string Snippet,
    string? ProfileKey,
    string? ProfileDisplayName,
    string? CompetencyKey,
    string? CompetencyDisplayName,
    string? Level,
    string? Difficulty,
    string? Language,
    string DeepLink);

public sealed record SearchGroupView(string Type, int Count);

public sealed record SearchView(
    IReadOnlyList<SearchItemView> Items,
    int TotalCount,
    int Limit,
    int Offset,
    bool HasMore,
    IReadOnlyList<SearchGroupView> Groups);

public sealed record SearchCandidate(
    SearchItemView Item,
    int Tier,
    DateTimeOffset? UpdatedAt = null,
    DateTimeOffset? EndedAt = null,
    int CompetencyOrder = 0);

public sealed class SearchValidation
{
    private readonly Dictionary<string, string[]> _errors = new(StringComparer.Ordinal);

    public Dictionary<string, string[]> Errors => _errors;

    public SearchQuery? Query { get; internal set; }

    public bool IsValid => _errors.Count == 0 && Query is not null;

    public void AddError(string field, string message) => _errors[field] = [message];

    public void AddUnknownParameter(string key) => _errors[key] = ["Unknown query parameter."];
}
