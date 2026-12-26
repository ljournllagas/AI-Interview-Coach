namespace InterviewCoach.Application.Interviews;

public sealed record DesignBoardNodeInput(string? Id, string? Label, string? Kind, string? Note);

public sealed record DesignBoardLinkInput(string? From, string? To, string? Label, string? Mode);

public sealed record DesignBoardInput(
    int? Version,
    IReadOnlyList<DesignBoardNodeInput>? Nodes,
    IReadOnlyList<DesignBoardLinkInput>? Links,
    string? Source,
    string? MermaidText);

public sealed record DesignBoardNode(string Id, string Label, string Kind, string? Note);

public sealed record DesignBoardLink(string From, string To, string? Label, string Mode);

public sealed record DesignBoard(
    int Version,
    IReadOnlyList<DesignBoardNode> Nodes,
    IReadOnlyList<DesignBoardLink> Links,
    string? Source,
    string? MermaidText);
