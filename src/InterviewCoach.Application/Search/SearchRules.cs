using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace InterviewCoach.Application.Search;

public static class SearchRules
{
    public const int MaxQueryLength = 100;
    public const int DefaultLimit = 20;
    public const int MaxLimit = 50;
    public const int MaxOffset = 200;
    public const int MaxWindow = 250;
    public const int MaxTitleLength = 120;
    public const int MaxSnippetLength = 160;
    public const string All = "all";

    public static readonly IReadOnlyList<string> TypeOrder =
    [
        "prep_question",
        "drill",
        "coding_challenge",
        "competency",
        "glossary_term",
        "study_workspace",
        "study_lesson",
        "study_resource",
        "study_learning_record",
        "study_reference_doc",
        "interview_report",
    ];

    public static readonly IReadOnlyList<string> Levels = ["junior", "mid", "senior", "architect"];

    // The order decides the stem: the first ending that leaves four letters is removed.
    private static readonly string[] WordEndings = ["ing", "ies", "es", "ed", "s", "e", "y"];

    private static readonly HashSet<string> KnownKeys = new(StringComparer.Ordinal)
    {
        "q",
        "type",
        "profile",
        "level",
        "limit",
        "offset",
    };

    public static bool IsDisallowedControlOrFormat(Rune rune) =>
        Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.Format;

    public static SearchValidation ParseQuery(string? rawQueryString, IReadOnlySet<string>? publishedProfileKeys)
    {
        var validation = new SearchValidation();
        var values = ParseRawQuery(rawQueryString, validation);

        var q = values.TryGetValue("q", out var rawQ) ? rawQ.Trim() : string.Empty;
        if (q.Length == 0 || ContainsDisallowedRune(q))
        {
            validation.AddError("q", "Enter a search term.");
        }
        else if (CountRunes(q) > MaxQueryLength)
        {
            validation.AddError("q", "Keep your search to 100 characters or fewer.");
        }

        var type = values.TryGetValue("type", out var rawType) ? rawType.Trim() : string.Empty;
        if (type.Length == 0)
        {
            type = All;
        }
        else if (type != All && !TypeOrder.Contains(type, StringComparer.Ordinal))
        {
            validation.AddError("type", "Choose a content type.");
        }

        var profile = values.TryGetValue("profile", out var rawProfile) ? rawProfile.Trim() : string.Empty;
        if (profile.Length == 0)
        {
            profile = All;
        }
        else if (profile != All
            && publishedProfileKeys is not null
            && !publishedProfileKeys.Contains(profile))
        {
            validation.AddError("profile", "Choose a career profile.");
        }

        var level = values.TryGetValue("level", out var rawLevel) ? rawLevel.Trim() : string.Empty;
        if (level.Length == 0)
        {
            level = All;
        }
        else if (level != All && !Levels.Contains(level, StringComparer.Ordinal))
        {
            validation.AddError("level", "Choose a level.");
        }

        var limit = DefaultLimit;
        if (values.TryGetValue("limit", out var rawLimit) && rawLimit.Trim().Length > 0)
        {
            if (!TryParseDigits(rawLimit.Trim(), 1, MaxLimit, out limit))
            {
                validation.AddError("limit", "Choose a limit from 1 to 50.");
            }
        }

        var offset = 0;
        if (values.TryGetValue("offset", out var rawOffset) && rawOffset.Trim().Length > 0)
        {
            if (!TryParseDigits(rawOffset.Trim(), 0, MaxOffset, out offset))
            {
                validation.AddError("offset", "Choose an offset from 0 to 200.");
            }
        }

        if (validation.Errors.Count == 0)
        {
            validation.Query = new SearchQuery(q, type, profile, level, limit, offset);
        }

        return validation;
    }

    public static string? ReadRawValue(string? rawQueryString, string key)
    {
        var validation = new SearchValidation();
        var values = ParseRawQuery(rawQueryString, validation);
        return values.TryGetValue(key, out var value) ? value : null;
    }

    public static string EscapeLikePattern(string value) =>
        value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);

    public static string BuildPattern(string q) => $"%{EscapeLikePattern(q)}%";

    public static int MatchTier(string? title, string q) =>
        !string.IsNullOrEmpty(title) && title.Contains(q, StringComparison.OrdinalIgnoreCase) ? 0 : 1;

    /// <summary>
    /// The query first, then the other names of every glossary entry it names in full
    /// ("retrieval-augmented generation" and "RAG").
    /// </summary>
    public static IReadOnlyList<string> ExpandTerms(string q, IEnumerable<IReadOnlyList<string>> nameGroups)
    {
        var name = Unhyphenate(q);
        var others = nameGroups
            .Where(group => group.Any(item => string.Equals(Unhyphenate(item), name, StringComparison.OrdinalIgnoreCase)))
            .SelectMany(group => group);
        return others.Prepend(q).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    /// The first term found in the text, or null. The query (first term) matches anywhere; other names
    /// match whole words only, so "RAG" never matches "storage".
    /// </summary>
    public static string? MatchedTerm(string text, IReadOnlyList<string> terms)
    {
        if (text.Contains(terms[0], StringComparison.OrdinalIgnoreCase))
        {
            return terms[0];
        }

        return terms.Skip(1).FirstOrDefault(term => Regex.IsMatch(
            Unhyphenate(text),
            $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(Unhyphenate(term))}s?(?![\p{{L}}\p{{N}}])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
    }

    /// <summary>
    /// Finds other forms of a one-word query ("caching" finds "cache"), or null when the query has none.
    /// A form is a whole word: the stem, or the stem with one of the endings.
    /// </summary>
    public static Func<string, string?>? WordFormMatcher(string q)
    {
        var ending = q.Length >= 5 && q.All(char.IsLetter)
            ? WordEndings.FirstOrDefault(item =>
                q.Length - item.Length >= 4 && q.EndsWith(item, StringComparison.OrdinalIgnoreCase))
            : null;
        if (ending is null)
        {
            return null;
        }

        var form = new Regex(
            $@"(?<![\p{{L}}\p{{N}}]){q[..^ending.Length]}(?:{string.Join('|', WordEndings)})?(?![\p{{L}}\p{{N}}])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return text => form.Match(text) is { Success: true } match ? match.Value : null;
    }

    public static string ClipTitle(string? text) => ClipToLength(NormalizePlainText(text), MaxTitleLength);

    public static string ClipSnippet(string? text, string? query = null)
    {
        var normalized = NormalizePlainText(text);
        if (normalized.Length == 0)
        {
            return string.Empty;
        }

        var runes = normalized.EnumerateRunes().ToList();
        if (runes.Count <= MaxSnippetLength)
        {
            return normalized;
        }

        var (matchStart, matchLength) = FindMatch(normalized, runes, query);
        if (matchStart <= 0)
        {
            return BuildRunes(runes, 0, MaxSnippetLength - 1) + "…";
        }

        if (matchStart >= runes.Count - (MaxSnippetLength - 1))
        {
            return "…" + BuildRunes(runes, runes.Count - (MaxSnippetLength - 1), MaxSnippetLength - 1);
        }

        var inner = MaxSnippetLength - 2;
        var before = Math.Max(0, (inner - matchLength) / 2);
        var windowStart = Math.Clamp(matchStart - before, 1, runes.Count - 1 - inner);
        return "…" + BuildRunes(runes, windowStart, inner) + "…";
    }

    public static bool IncludesType(string type, string typeFilter, string level)
    {
        if (typeFilter != All && !string.Equals(typeFilter, type, StringComparison.Ordinal))
        {
            return false;
        }

        return level == All || string.Equals(type, "prep_question", StringComparison.Ordinal);
    }

    public static bool MatchesProfile(string? itemProfileKey, string profile) =>
        profile == All
        || (itemProfileKey is not null && string.Equals(itemProfileKey, profile, StringComparison.Ordinal));

    public static string BuildDeepLink(
        string type,
        string id,
        string? profileKey = null,
        string? competencyKey = null,
        string? workspaceId = null) => type switch
    {
        "prep_question" =>
            $"/drills?profile={Escape(profileKey)}&competency={Escape(competencyKey)}&question={Escape(id)}#prep-bank",
        "drill" => $"/drills?profile={Escape(profileKey)}&drill={Escape(id)}",
        "coding_challenge" => $"/coding?challenge={Escape(id)}#challenge-{Escape(id)}",
        "competency" => $"/career-profiles/{Escape(profileKey)}/competencies/{Escape(competencyKey)}",
        "glossary_term" => $"/glossary#{Escape(id)}",
        "study_workspace" => $"/study/{Escape(workspaceId ?? id)}",
        "study_lesson" => $"/study/{Escape(workspaceId)}#study-lesson-{Escape(id)}",
        "study_resource" => $"/study/{Escape(workspaceId)}?resource={Escape(id)}#study-resource-{Escape(id)}",
        "study_learning_record" => $"/study/{Escape(workspaceId)}?record={Escape(id)}#study-record-{Escape(id)}",
        "study_reference_doc" => $"/study/{Escape(workspaceId)}?reference={Escape(id)}#study-reference-{Escape(id)}",
        "interview_report" => $"/interviews/{Escape(id)}#report-score",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown search type."),
    };

    public static IReadOnlyList<SearchCandidate> SortCandidates(string type, IEnumerable<SearchCandidate> candidates)
    {
        IOrderedEnumerable<SearchCandidate> ordered = type switch
        {
            "prep_question" => candidates
                .OrderBy(candidate => candidate.Tier)
                .ThenBy(candidate => candidate.Item.ProfileKey ?? string.Empty, StringComparer.Ordinal)
                .ThenBy(candidate => LevelRank(candidate.Item.Level))
                .ThenBy(candidate => candidate.Item.Id, StringComparer.Ordinal),
            "drill" or "coding_challenge" => candidates
                .OrderBy(candidate => candidate.Tier)
                .ThenBy(candidate => candidate.Item.ProfileKey ?? string.Empty, StringComparer.Ordinal)
                .ThenBy(candidate => candidate.Item.Id, StringComparer.Ordinal),
            "competency" => candidates
                .OrderBy(candidate => candidate.Tier)
                .ThenBy(candidate => candidate.Item.ProfileKey ?? string.Empty, StringComparer.Ordinal)
                .ThenBy(candidate => candidate.CompetencyOrder)
                .ThenBy(candidate => candidate.Item.CompetencyKey ?? string.Empty, StringComparer.Ordinal),
            "study_workspace" or "study_lesson" or "study_resource" or "study_learning_record" or "study_reference_doc" =>
                candidates
                    .OrderBy(candidate => candidate.Tier)
                    .ThenByDescending(candidate => candidate.UpdatedAt ?? DateTimeOffset.MinValue)
                    .ThenBy(candidate => candidate.Item.Id, StringComparer.Ordinal),
            "interview_report" => candidates
                .OrderBy(candidate => candidate.Tier)
                .ThenBy(candidate => candidate.EndedAt.HasValue ? 0 : 1)
                .ThenByDescending(candidate => candidate.EndedAt ?? DateTimeOffset.MinValue)
                .ThenBy(candidate => candidate.Item.Id, StringComparer.Ordinal),
            _ => candidates
                .OrderBy(candidate => candidate.Tier)
                .ThenBy(candidate => candidate.Item.Id, StringComparer.Ordinal),
        };

        return ordered.ToList();
    }

    public static IReadOnlyList<SearchItemView> MergeRoundRobin(
        IReadOnlyDictionary<string, IReadOnlyList<SearchItemView>> candidatesByType)
    {
        var lists = TypeOrder
            .Select(type => candidatesByType.TryGetValue(type, out var list) ? list : [])
            .ToList();
        var cursors = new int[lists.Count];
        var merged = new List<SearchItemView>();
        var added = true;
        while (added)
        {
            added = false;
            for (var index = 0; index < lists.Count; index++)
            {
                if (cursors[index] < lists[index].Count)
                {
                    merged.Add(lists[index][cursors[index]]);
                    cursors[index]++;
                    added = true;
                }
            }
        }

        return merged;
    }

    public static SearchView BuildView(
        IReadOnlyDictionary<string, IReadOnlyList<SearchItemView>> candidatesByType,
        int limit,
        int offset) =>
        BuildView(
            candidatesByType,
            candidatesByType.ToDictionary(pair => pair.Key, pair => pair.Value.Count, StringComparer.Ordinal),
            limit,
            offset);

    public static SearchView BuildView(
        IReadOnlyDictionary<string, IReadOnlyList<SearchItemView>> candidatesByType,
        IReadOnlyDictionary<string, int> countsByType,
        int limit,
        int offset,
        Func<SearchItemView, int>? rank = null)
    {
        var groups = new List<SearchGroupView>();
        var totalCount = 0;
        foreach (var type in TypeOrder)
        {
            var count = countsByType.TryGetValue(type, out var value) ? value : 0;
            if (count > 0)
            {
                groups.Add(new SearchGroupView(type, count));
                totalCount += count;
            }
        }

        // OrderBy is stable, so items of equal rank keep the round-robin order.
        IEnumerable<SearchItemView> merged = MergeRoundRobin(candidatesByType);
        if (rank is not null)
        {
            merged = merged.OrderBy(rank);
        }

        var items = merged.Skip(offset).Take(limit).ToList();
        return new SearchView(items, totalCount, limit, offset, offset + items.Count < totalCount, groups);
    }

    private static string Unhyphenate(string value) => value.Replace('-', ' ');

    private static Dictionary<string, string> ParseRawQuery(string? rawQueryString, SearchValidation validation)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(rawQueryString))
        {
            return values;
        }

        var query = rawQueryString[0] == '?' ? rawQueryString[1..] : rawQueryString;
        foreach (var segment in query.Split('&'))
        {
            if (segment.Length == 0)
            {
                continue;
            }

            var separator = segment.IndexOf('=');
            var rawKey = separator < 0 ? segment : segment[..separator];
            var rawValue = separator < 0 ? string.Empty : segment[(separator + 1)..];
            var key = Decode(rawKey);
            if (!KnownKeys.Contains(key))
            {
                validation.AddUnknownParameter(key);
                continue;
            }

            values.TryAdd(key, Decode(rawValue));
        }

        return values;
    }

    private static string Decode(string value) => Uri.UnescapeDataString(value.Replace('+', ' '));

    private static bool ContainsDisallowedRune(string value)
    {
        foreach (var rune in value.EnumerateRunes())
        {
            if (IsDisallowedControlOrFormat(rune))
            {
                return true;
            }
        }

        return false;
    }

    private static int CountRunes(string value)
    {
        var count = 0;
        foreach (var _ in value.EnumerateRunes())
        {
            count++;
        }

        return count;
    }

    private static bool TryParseDigits(string value, int min, int max, out int result)
    {
        result = 0;
        if (value.Length == 0)
        {
            return false;
        }

        foreach (var character in value)
        {
            if (character is < '0' or > '9')
            {
                return false;
            }
        }

        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out result)
            && result >= min
            && result <= max;
    }

    private static string NormalizePlainText(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        var pendingSpace = false;
        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.IsWhiteSpace(rune))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (IsDisallowedControlOrFormat(rune))
            {
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(rune.ToString());
        }

        return builder.ToString();
    }

    private static string ClipToLength(string normalized, int maxLength)
    {
        if (normalized.Length == 0 || CountRunes(normalized) <= maxLength)
        {
            return normalized;
        }

        var builder = new StringBuilder();
        var taken = 0;
        foreach (var rune in normalized.EnumerateRunes())
        {
            if (taken == maxLength - 1)
            {
                break;
            }

            builder.Append(rune.ToString());
            taken++;
        }

        builder.Append('…');
        return builder.ToString();
    }

    private static (int Start, int Length) FindMatch(string normalized, List<Rune> runes, string? query)
    {
        if (string.IsNullOrEmpty(query))
        {
            return (0, 0);
        }

        var charIndex = normalized.IndexOf(query, StringComparison.OrdinalIgnoreCase);
        if (charIndex < 0)
        {
            return (0, 0);
        }

        var start = 0;
        foreach (var _ in normalized[..charIndex].EnumerateRunes())
        {
            start++;
        }

        var length = CountRunes(query);
        if (start + length > runes.Count)
        {
            length = Math.Max(0, runes.Count - start);
        }

        return (start, length);
    }

    private static string BuildRunes(List<Rune> runes, int start, int length)
    {
        var builder = new StringBuilder();
        var end = Math.Min(runes.Count, start + length);
        for (var index = start; index < end; index++)
        {
            builder.Append(runes[index].ToString());
        }

        return builder.ToString();
    }

    private static int LevelRank(string? level) => level switch
    {
        "junior" => 0,
        "mid" => 1,
        "senior" => 2,
        "architect" => 3,
        _ => 4,
    };

    private static string Escape(string? value) => Uri.EscapeDataString(value ?? string.Empty);
}
