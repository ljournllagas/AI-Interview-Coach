using System.Text;
using System.Text.RegularExpressions;

namespace InterviewCoach.Application.Leaderboards;

public static partial class LeaderboardNameRules
{
    /// <summary>Returns the trimmed nickname, or null when it breaks a rule.</summary>
    public static string? ValidNickname(string? input, IReadOnlySet<string> blockedWords)
    {
        var nickname = input?.Trim() ?? string.Empty;
        var length = 0;
        foreach (var rune in nickname.EnumerateRunes())
        {
            // No '.', '@', ':' or '/', so an email address or a URL cannot pass.
            if (!Rune.IsLetterOrDigit(rune) && rune.Value is not (' ' or '-' or '_'))
            {
                return null;
            }

            length++;
        }

        if (length is < 3 or > 24 || ReservedForGeneratedNames().IsMatch(nickname))
        {
            return null;
        }

        var words = nickname.ToLowerInvariant().Split([' ', '-', '_'], StringSplitOptions.RemoveEmptyEntries);
        return words.Append(string.Concat(words)).Any(blockedWords.Contains) ? null : nickname;
    }

    public static string GeneratedName(int digits, Func<int, int> next) =>
        $"Learner {next((int)Math.Pow(10, digits)).ToString("D" + digits, System.Globalization.CultureInfo.InvariantCulture)}";

    public static string DisplayName(string nameOption, string generatedName, string? nickname, string? googleName, string email)
    {
        var chosen = nameOption switch
        {
            "nickname" => nickname,
            "google_name" => googleName,
            "email" => email,
            _ => null,
        };
        return string.IsNullOrEmpty(chosen) ? generatedName : chosen;
    }

    [GeneratedRegex(@"^learner\s*\d+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ReservedForGeneratedNames();
}
