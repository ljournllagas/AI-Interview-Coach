namespace InterviewCoach.Application.Interviews;

public sealed record DesignCheckModelItem(string? Id, string? Status, string? Evidence);

public sealed record DesignCheckModel(IReadOnlyList<DesignCheckModelItem>? Items);

// Text, stage and competency are stored with the result, so a later content change leaves an old report alone (R23).
public sealed record DesignCheckItemView(
    string Id, string Text, string Stage, string CompetencyKey, string Status, string Evidence);

public sealed record DesignCheckView(bool Ran, IReadOnlyList<DesignCheckItemView> Items);
