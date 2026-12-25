namespace InterviewCoach.Domain.Coding;

/// <summary>The learner's self-rating of a run that passed all tests.</summary>
public static class CodingAttemptRatings
{
    public const string NeedsPractice = "needs-practice";
    public const string GotIt = "got-it";

    public static bool IsValid(string? rating) => rating is NeedsPractice or GotIt;
}
