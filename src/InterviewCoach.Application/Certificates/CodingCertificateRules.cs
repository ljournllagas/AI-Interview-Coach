using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace InterviewCoach.Application.Certificates;

public sealed record CodingTrackResult(
    int Total,
    int OwnNeeded,
    IReadOnlyList<string> PassedKeys,
    int OwnPassed,
    IReadOnlyList<string> OpenedBeforePass,
    string? NextChallengeKey,
    DateTimeOffset? FirstPassAt,
    DateTimeOffset? LastPassAt)
{
    public bool Earned => Total > 0 && PassedKeys.Count == Total && OwnPassed >= OwnNeeded;

    public bool NotPossible => OpenedBeforePass.Count > Total - OwnNeeded;
}

public static class CodingCertificateRules
{
    public const int NameMinLength = 2;

    public const int NameMaxLength = 60;

    // No 0, 1, I or O.
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static CodingTrackResult Evaluate(
        IReadOnlyList<string> challengeKeys,
        IReadOnlyDictionary<string, DateTimeOffset> firstPassAt,
        IReadOnlyDictionary<string, DateTimeOffset> firstViewedAt)
    {
        var passed = challengeKeys.Where(firstPassAt.ContainsKey).ToList();
        var own = challengeKeys.Where(key => IsOwnPass(key, firstPassAt, firstViewedAt)).ToHashSet(StringComparer.Ordinal);
        var openedBeforePass = challengeKeys
            .Where(key => firstViewedAt.ContainsKey(key) && !own.Contains(key))
            .ToList();
        var times = passed.Select(key => firstPassAt[key]).Order().ToList();
        return new CodingTrackResult(
            challengeKeys.Count,
            (challengeKeys.Count * 3 + 3) / 4, // 75%, rounded up.
            passed,
            own.Count,
            openedBeforePass,
            challengeKeys.FirstOrDefault(key => !firstPassAt.ContainsKey(key)),
            times.Count == 0 ? null : times[0],
            times.Count == 0 ? null : times[^1]);
    }

    public static string State(CodingTrackResult track, bool hasCertificate) => track switch
    {
        _ when hasCertificate => "created",
        { NotPossible: true } => "not_possible",
        { Earned: true } => "earned",
        { PassedKeys.Count: > 0 } => "in_progress",
        _ => "none",
    };

    // "Delete all my data" marks each passed challenge as opened, so passed and opened all count as lost.
    public static bool ClosedByDataDeletion(CodingTrackResult track, bool hasCertificate) =>
        (hasCertificate || !track.NotPossible)
        && track.PassedKeys.Union(track.OpenedBeforePass, StringComparer.Ordinal).Count() > track.Total - track.OwnNeeded;

    public static string? NormalizeName(string? name)
    {
        var trimmed = name?.Trim(' ');
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        var runes = trimmed.EnumerateRunes().ToArray();
        if (runes.Length is < NameMinLength or > NameMaxLength || !runes.Any(Rune.IsLetter))
        {
            return null;
        }

        for (var index = 0; index < runes.Length; index++)
        {
            var rune = runes[index];
            var allowed = Rune.IsLetter(rune)
                || IsMark(rune)
                || rune.Value is ' ' or '-' or '\'' or '’'
                || (rune.Value == '.' && (index == runes.Length - 1
                    || runes[index + 1].Value == ' '
                    || FollowsASingleLetter(runes, index)));
            if (!allowed)
            {
                return null;
            }
        }

        return trimmed;
    }

    public static string NewCode() =>
        string.Join('-', Enumerable.Range(0, 4).Select(_ => RandomNumberGenerator.GetString(CodeAlphabet, 4)));

    private static bool IsOwnPass(
        string key,
        IReadOnlyDictionary<string, DateTimeOffset> firstPassAt,
        IReadOnlyDictionary<string, DateTimeOffset> firstViewedAt) =>
        firstPassAt.TryGetValue(key, out var passedAt)
        && (!firstViewedAt.TryGetValue(key, out var viewedAt) || passedAt < viewedAt);

    private static bool FollowsASingleLetter(Rune[] runes, int stop)
    {
        var index = stop - 1;
        while (index >= 0 && IsMark(runes[index]))
        {
            index--;
        }

        return index >= 0
            && Rune.IsLetter(runes[index])
            && (index == 0 || (!Rune.IsLetter(runes[index - 1]) && !IsMark(runes[index - 1])));
    }

    private static bool IsMark(Rune rune) => Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark
        or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark;
}
