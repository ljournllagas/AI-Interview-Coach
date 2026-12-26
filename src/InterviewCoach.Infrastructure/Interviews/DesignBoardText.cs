using System.Text;
using InterviewCoach.Application.Interviews;

namespace InterviewCoach.Infrastructure.Interviews;

// The board as the AI reads it. mermaidText is the learner's own source and goes into no prompt.
public static class DesignBoardText
{
    public static string? Of(string? storedBoard) =>
        DesignBoardRules.Read(storedBoard) is { } board ? Render(board) : null;

    public static string Render(DesignBoard board)
    {
        var lines = new StringBuilder();
        lines.Append($"Design board: {board.Nodes.Count} components, {board.Links.Count} links.\nComponents:");
        foreach (var node in board.Nodes)
        {
            lines.Append($"\n[{node.Id}] {Safe(node.Label)} ({node.Kind})");
            if (node.Note is not null)
            {
                lines.Append($" - note: {Safe(node.Note)}");
            }
        }

        lines.Append("\nLinks:");
        foreach (var link in board.Links)
        {
            lines.Append($"\n[{link.From}] -> [{link.To}] {link.Mode}");
            if (link.Label is not null)
            {
                lines.Append($": {Safe(link.Label)}");
            }
        }

        return lines.ToString();
    }

    // A label or note must not be able to close the untrusted-data fence from inside it.
    private static string Safe(string value) =>
        value.Replace("----- BEGIN UNTRUSTED DATA -----", "[data marker removed]", StringComparison.Ordinal)
            .Replace("----- END UNTRUSTED DATA -----", "[data marker removed]", StringComparison.Ordinal);
}
