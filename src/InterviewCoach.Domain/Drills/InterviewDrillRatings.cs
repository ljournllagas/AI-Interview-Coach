namespace InterviewCoach.Domain.Drills;

public static class InterviewDrillRatings
{
    public const string NeedsPractice = "needs-practice";

    public const string Solid = "solid";

    public const string Strong = "strong";

    public static bool IsValid(string? rating) =>
        rating is NeedsPractice or Solid or Strong;
}
