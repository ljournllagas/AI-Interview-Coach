using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.JobInterviews;

/// <summary>One question that the learner was asked in a real interview. Private to the account.</summary>
public sealed class JobInterviewQuestion : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public Guid JobInterviewId { get; set; }

    public int Sequence { get; set; }

    public string Question { get; set; } = string.Empty;

    public string? MyAnswer { get; set; }

    public string? SelfRating { get; set; }

    public string? CompetencyKey { get; set; }

    public string QuestionType { get; set; } = JobInterviewQuestionTypes.Technical;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

public static class JobInterviewResults
{
    public const string Waiting = "waiting";
    public const string NextRound = "next_round";
    public const string Offer = "offer";
    public const string Rejected = "rejected";
    public const string Withdrew = "withdrew";

    public static readonly IReadOnlyList<string> All = [Waiting, NextRound, Offer, Rejected, Withdrew];
}

public static class JobInterviewSelfRatings
{
    public const string WentWell = "went_well";
    public const string WentBadly = "went_badly";

    public static readonly IReadOnlyList<string> All = [WentWell, WentBadly];
}

public static class JobInterviewQuestionTypes
{
    public const string Technical = "technical";
    public const string Design = "design";
    public const string Behavioral = "behavioral";
    public const string Coding = "coding";

    public static readonly IReadOnlyList<string> All = [Technical, Design, Behavioral, Coding];
}
