using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Leaderboards;

public sealed class LeaderboardMember : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid PublicId { get; set; }

    public string NameOption { get; set; } = string.Empty;

    public string GeneratedName { get; set; } = string.Empty;

    public string? Nickname { get; set; }

    public bool Visible { get; set; }

    public DateTimeOffset? NoticeSeenAt { get; set; }

    public int NameChangeCount { get; set; }

    public DateTimeOffset? NameChangeWindowStart { get; set; }

    public List<string> BlockedNicknames { get; set; } = [];

    public bool GoogleNameBlocked { get; set; }

    public bool EmailBlocked { get; set; }

    public bool NameResetPending { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class LeaderboardProfileVisibility : IUserOwned
{
    public Guid UserId { get; set; }

    public string CareerProfileKey { get; set; } = string.Empty;

    public bool Visible { get; set; }
}

public sealed class ScoreEvent : IUserOwned
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public string CareerProfileKey { get; set; } = string.Empty;

    public string Source { get; set; } = string.Empty;

    public string SourceKey { get; set; } = string.Empty;

    public Guid? InterviewId { get; set; }

    public string? TargetLevel { get; set; }

    public int Points { get; set; }

    public DateOnly WeekStart { get; set; }

    public DateTimeOffset EarnedAt { get; set; }
}

public sealed class CodingSolutionOpen : IUserOwned
{
    public Guid UserId { get; set; }

    public string CareerProfileKey { get; set; } = string.Empty;

    public string ChallengeKey { get; set; } = string.Empty;

    public DateTimeOffset FirstViewedAt { get; set; }
}

/// <summary><see cref="UserId"/> is the reporter.</summary>
public sealed class LeaderboardNameReport : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid ReportedUserId { get; set; }

    public string ReportedName { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary><see cref="UserId"/> is the giver.</summary>
public sealed class LeaderboardKudos : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid ReceiverUserId { get; set; }

    public string CareerProfileKey { get; set; } = string.Empty;

    public DateOnly WeekStart { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary><see cref="UserId"/> is the follower.</summary>
public sealed class LeaderboardFollow : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid FollowedUserId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary><see cref="UserId"/> is the blocker.</summary>
public sealed class LeaderboardBlock : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid BlockedUserId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary><see cref="UserId"/> is the sender.</summary>
public sealed class RivalChallenge : IUserOwned
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid ReceiverUserId { get; set; }

    public string CareerProfileKey { get; set; } = string.Empty;

    public string ChallengeKey { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? ResolvedAt { get; set; }
}
