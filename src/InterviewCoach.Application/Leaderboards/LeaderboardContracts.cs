namespace InterviewCoach.Application.Leaderboards;

public sealed record LeaderboardMeView(
    bool NoticeSeen,
    bool Visible,
    string NameOption,
    string? DisplayName,
    string? GeneratedName,
    string? Nickname,
    string Email,
    string? GoogleName,
    string? GoogleNameDisabledReason,
    string? EmailDisabledReason,
    bool NameValueMissing,
    bool NameResetPending,
    IReadOnlyList<LeaderboardProfileState> Profiles);

public sealed record LeaderboardProfileState(
    string ProfileKey, string DisplayName, bool Visible, int WeekPoints, int AllPoints, string Tier);

/// <summary>A null field does not change.</summary>
public sealed record LeaderboardMeUpdate(
    bool? Visible,
    Dictionary<string, bool>? ProfileVisibility,
    string? NameOption,
    string? Nickname,
    bool? ConfirmNotice,
    bool? DismissNameReset);
