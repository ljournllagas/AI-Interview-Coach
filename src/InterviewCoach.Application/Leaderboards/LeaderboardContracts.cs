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
    IReadOnlyList<LeaderboardProfileState> Profiles,
    IReadOnlyList<MemberRef> Blocked,
    IReadOnlyList<MemberRef> Following);

public sealed record MemberRef(Guid MemberId, string Name);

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

public sealed record LeaderboardView(
    string ProfileKey,
    string ProfileName,
    string Window,
    string Level,
    IReadOnlyList<LeaderboardRowView> Rows,
    LeaderboardViewerView? Viewer,
    string ViewerState); // listed|hidden|not_selected|no_member

/// <summary><paramref name="Kudos"/> counts the kudos of this week on the board's profile.</summary>
public sealed record LeaderboardRowView(
    int? Rank, Guid MemberId, string Name, string Tier, int Points, bool IsViewer, int Kudos);

/// <summary><paramref name="OpenChallenges"/> counts the open received challenges of each profile.</summary>
public sealed record LeaderboardViewerView(
    LeaderboardRowView Row, bool Hidden, LeaderboardNextAbove? NextAbove, int OpenChallenges);

public sealed record LeaderboardNextAbove(int Points, string Name);

/// <summary><paramref name="JoinedMonth"/> is yyyy-MM in Manila time.</summary>
public sealed record MemberCardView(
    Guid MemberId,
    string Name,
    string JoinedMonth,
    bool IsViewer,
    IReadOnlyList<MemberCardProfile> Profiles,
    bool Following);

/// <summary><paramref name="NextTier"/> and <paramref name="PointsToNextTier"/> are set on the owner's card only.</summary>
public sealed record MemberCardProfile(
    string ProfileKey,
    string DisplayName,
    string Tier,
    string? NextTier,
    int? PointsToNextTier,
    int CodingPasses,
    int Interviews,
    MemberCardWindow Week,
    MemberCardWindow All,
    int Kudos,
    bool KudosSent,
    IReadOnlyList<ChallengeOption> Challenges);

public sealed record MemberCardWindow(int Points, int? Rank);

public sealed record ScoreEventItem(
    Guid Id,
    string Source,
    string CareerProfileKey,
    string CareerProfileName,
    int Points,
    bool Counted,
    DateTimeOffset EarnedAt);

public sealed record ScoreEventPage(IReadOnlyList<ScoreEventItem> Items, string? NextCursor);

public sealed record NameReportInput(string? Name);

public sealed record ChallengeOption(string Key, string Title);

public sealed record RivalChallengeInput(Guid MemberId, string? ProfileKey, string? ChallengeKey);

/// <summary><paramref name="CannotCount"/> is null, already_passed or solution_opened.</summary>
public sealed record ReceivedChallenge(
    Guid Id,
    string From,
    string ProfileName,
    string ChallengeKey,
    string ChallengeTitle,
    DateTimeOffset ExpiresAt,
    string? CannotCount);

public sealed record SentChallenge(
    Guid Id, string To, string ProfileName, string ChallengeTitle, string Status, DateTimeOffset ExpiresAt);

public sealed record RivalChallengesView(
    IReadOnlyList<ReceivedChallenge> Received, IReadOnlyList<SentChallenge> Sent);
