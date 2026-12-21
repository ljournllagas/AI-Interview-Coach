namespace InterviewCoach.Domain.PrepBank;

public static class PrepBankRatings
{
    public const string NeedsPractice = "needs-practice";

    public const string GotIt = "got-it";

    public static bool IsValid(string? rating) =>
        rating is NeedsPractice or GotIt;
}
