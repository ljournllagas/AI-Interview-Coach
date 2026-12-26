using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace InterviewCoach.Application.Interviews;

public sealed record DesignBoardResult(DesignBoard? Board, string? Error);

// Checks and tidies the board of one answer. Its messages hold no user text.
public static class DesignBoardRules
{
    private const int MaxNodes = 30;
    private const int MaxLinks = 60;
    private const int MaxLabel = 60;
    private const int MaxNote = 200;
    private const int MaxMermaidText = 4_000;
    private const int MaxBoard = 8_000;

    private const string BadId = "The board has a component id that cannot be used.";
    private const string BadType = "The board has a component type or link type that cannot be used.";
    private const string BadFormat = "The board format is not supported.";

    private static readonly string[] Kinds =
    [
        "client", "gateway", "service", "function", "database", "cache", "queue", "stream", "storage", "search",
        "external", "ai_model", "other",
    ];

    // Relaxed, so a letter outside ASCII counts as one character against the limit.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static DesignBoard? Read(string? json) =>
        json is null ? null : JsonSerializer.Deserialize<DesignBoard>(json, Json);

    public static string? Write(DesignBoard? board) =>
        board is null ? null : JsonSerializer.Serialize(board, Json);

    // No board and no component both give a null board with no error.
    public static DesignBoardResult Normalize(DesignBoardInput? input)
    {
        if (input is null)
        {
            return new(null, null);
        }

        if (input.Version != 1 || input.Source is not (null or "list" or "mermaid"))
        {
            return Refused(BadFormat);
        }

        var nodeInputs = input.Nodes ?? [];
        var linkInputs = input.Links ?? [];
        if (nodeInputs.Count > MaxNodes)
        {
            return Refused($"The board can have at most {MaxNodes} components.");
        }

        if (linkInputs.Count > MaxLinks)
        {
            return Refused($"The board can have at most {MaxLinks} links.");
        }

        // jsonb refuses a NUL.
        if (nodeInputs.SelectMany(node => new[] { node?.Label, node?.Note })
            .Concat(linkInputs.Select(link => link?.Label))
            .Append(input.MermaidText)
            .Any(text => text?.Contains('\0') == true))
        {
            return Refused("The board has a character that cannot be used.");
        }

        if (input.MermaidText?.Length > MaxMermaidText)
        {
            return Refused("The Mermaid text can have at most 4,000 characters.");
        }

        var nodes = new List<DesignBoardNode>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in nodeInputs)
        {
            if (node?.Id is not { } id || !Regex.IsMatch(id, @"^n[0-9]{1,3}\z") || !ids.Add(id))
            {
                return Refused(BadId);
            }

            var label = OneLine(node.Label);
            if (label.Length is 0 or > MaxLabel)
            {
                return Refused($"A component name needs 1 to {MaxLabel} characters.");
            }

            var note = OneLine(node.Note);
            if (note.Length > MaxNote)
            {
                return Refused($"A note can have at most {MaxNote} characters.");
            }

            if (node.Kind is not { } kind || !Kinds.Contains(kind))
            {
                return Refused(BadType);
            }

            nodes.Add(new(id, label, kind, note.Length == 0 ? null : note));
        }

        var links = new List<DesignBoardLink>();
        var seen = new HashSet<DesignBoardLink>();
        foreach (var link in linkInputs)
        {
            if (link?.From is not { } from || link.To is not { } to || !ids.Contains(from) || !ids.Contains(to))
            {
                continue;
            }

            var label = OneLine(link.Label);
            if (label.Length > MaxLabel)
            {
                return Refused($"A link label can have at most {MaxLabel} characters.");
            }

            if (link.Mode is not ("sync" or "async"))
            {
                return Refused(BadType);
            }

            var kept = new DesignBoardLink(from, to, label.Length == 0 ? null : label, link.Mode);
            if (seen.Add(kept))
            {
                links.Add(kept);
            }
        }

        if (nodes.Count == 0)
        {
            return new(null, null);
        }

        var mermaidText = string.IsNullOrEmpty(input.MermaidText) ? null : input.MermaidText;
        var board = new DesignBoard(1, nodes, links, input.Source, null);

        return Write(board)!.Length > MaxBoard
            ? Refused("The board is too large. Shorten labels or notes.")
            : new(board with { MermaidText = mermaidText }, null);
    }

    private static DesignBoardResult Refused(string message) => new(null, message);

    private static string OneLine(string? value) => (value ?? string.Empty).ReplaceLineEndings(" ").Trim();
}
