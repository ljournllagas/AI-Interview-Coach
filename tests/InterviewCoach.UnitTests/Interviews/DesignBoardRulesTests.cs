using InterviewCoach.Application.Interviews;

namespace InterviewCoach.UnitTests.Interviews;

public sealed class DesignBoardRulesTests
{
    private static DesignBoardNodeInput Node(
        string? id = "n1", string? label = "Web app", string? kind = "client", string? note = null) =>
        new(id, label, kind, note);

    private static DesignBoardLinkInput Link(
        string? from = "n1", string? to = "n2", string? label = null, string? mode = "sync") =>
        new(from, to, label, mode);

    private static DesignBoardInput Board(
        IReadOnlyList<DesignBoardNodeInput>? nodes = null,
        IReadOnlyList<DesignBoardLinkInput>? links = null,
        int? version = 1,
        string? source = "list",
        string? mermaid = null) =>
        new(version, nodes ?? [Node(), Node("n2", "Orders API", "service")], links ?? [Link()], source, mermaid);

    [Fact]
    public void A_valid_board_is_kept_as_it_is()
    {
        var result = DesignBoardRules.Normalize(Board(
            [Node(), Node("n2", "Orders API", "ai_model", "3 replicas")],
            [Link(label: "POST /orders", mode: "async")],
            source: "mermaid",
            mermaid: "flowchart LR\n  A-->B"));

        Assert.Null(result.Error);
        Assert.Equal(1, result.Board!.Version);
        Assert.Equal(
            [new DesignBoardNode("n1", "Web app", "client", null),
                new DesignBoardNode("n2", "Orders API", "ai_model", "3 replicas")],
            result.Board.Nodes);
        Assert.Equal([new DesignBoardLink("n1", "n2", "POST /orders", "async")], result.Board.Links);
        Assert.Equal("mermaid", result.Board.Source);
        Assert.Equal("flowchart LR\n  A-->B", result.Board.MermaidText);
    }

    [Fact]
    public void Labels_and_notes_are_trimmed_to_one_line_and_bad_links_are_dropped()
    {
        var result = DesignBoardRules.Normalize(Board(
            [Node(label: "  Web\r\napp\u2028 ", note: "   "), Node("n2", "Orders API", "service", " a\nb ")],
            [
                Link(label: "  "),
                Link(label: null),
                Link(label: "read"),
                Link(label: " read\n"),
                Link(mode: "async"),
                Link(to: "n9"),
                Link(from: null),
            ],
            source: null));

        Assert.Equal(new DesignBoardNode("n1", "Web app", "client", null), result.Board!.Nodes[0]);
        Assert.Equal("a b", result.Board.Nodes[1].Note);
        Assert.Equal(
            [
                new DesignBoardLink("n1", "n2", null, "sync"),
                new DesignBoardLink("n1", "n2", "read", "sync"),
                new DesignBoardLink("n1", "n2", null, "async"),
            ],
            result.Board.Links);
    }

    [Fact]
    public void No_board_and_a_board_with_no_component_give_none()
    {
        Assert.Equal(new DesignBoardResult(null, null), DesignBoardRules.Normalize(null));
        Assert.Equal(new DesignBoardResult(null, null), DesignBoardRules.Normalize(Board([], [Link()])));
        Assert.Equal(new DesignBoardResult(null, null), DesignBoardRules.Normalize(new(1, null, null, null, null)));
    }

    [Fact]
    public void The_limits_themselves_are_accepted()
    {
        var nodes = Enumerable.Range(1, 30).Select(index => Node($"n{index}", new string('a', 60))).ToList();
        var links = Enumerable.Range(2, 29).Select(index => Link(to: $"n{index}", label: new string('b', 60)))
            .ToList();

        Assert.Null(DesignBoardRules.Normalize(Board(nodes, links)).Error);
        Assert.Null(DesignBoardRules.Normalize(Board([Node(note: new string('c', 200))], [], mermaid: new string('m', 4000)))
            .Error);
    }

    public static TheoryData<string, DesignBoardInput> Bad()
    {
        const string name = "A component name needs 1 to 60 characters.";
        const string id = "The board has a component id that cannot be used.";
        const string type = "The board has a component type or link type that cannot be used.";
        const string format = "The board format is not supported.";
        const string character = "The board has a character that cannot be used.";
        return new()
        {
            {
                "The board can have at most 30 components.",
                Board(Enumerable.Range(1, 31).Select(index => Node($"n{index}")).ToList())
            },
            {
                "The board can have at most 60 links.",
                Board(links: Enumerable.Repeat(Link(), 61).ToList())
            },
            { name, Board([Node(label: "  ")]) },
            { name, Board([Node(label: null)]) },
            { name, Board([Node(label: new string('a', 61))]) },
            { "A link label can have at most 60 characters.", Board(links: [Link(label: new string('a', 61))]) },
            { "A note can have at most 200 characters.", Board([Node(note: new string('a', 201))]) },
            { id, Board([Node(id: null)]) },
            { id, Board([Node(id: "a1")]) },
            { id, Board([Node(id: "n1234")]) },
            { id, Board([Node(id: "n1\n")]) },
            { id, Board([Node(), Node()]) },
            { id, Board([null!]) },
            { type, Board([Node(kind: "mainframe")]) },
            { type, Board([Node(kind: null)]) },
            { type, Board(links: [Link(mode: "later")]) },
            { type, Board(links: [Link(mode: null)]) },
            { format, Board(version: 2) },
            { format, Board(version: null) },
            { format, Board(source: "photo") },
            { "The Mermaid text can have at most 4,000 characters.", Board(mermaid: new string('m', 4001)) },
            {
                "The board is too large. Shorten labels or notes.",
                Board(Enumerable.Range(1, 30).Select(index => Node($"n{index}", new string('a', 60), note: new string('a', 200))).ToList())
            },
            { character, Board([Node(label: "a\0b")]) },
            { character, Board([Node(note: "a\0b")]) },
            { character, Board(links: [Link(label: "a\0b")]) },
            { character, Board(mermaid: "a\0b") },
        };
    }

    [Theory]
    [MemberData(nameof(Bad))]
    public void A_bad_board_is_refused_with_a_fixed_message(string message, DesignBoardInput input)
    {
        Assert.Equal(new DesignBoardResult(null, message), DesignBoardRules.Normalize(input));
    }
}
