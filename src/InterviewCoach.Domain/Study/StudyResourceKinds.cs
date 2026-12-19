namespace InterviewCoach.Domain.Study;

public static class StudyResourceKinds
{
    public const string Knowledge = "knowledge";

    public const string Community = "community";

    public static bool IsValid(string? kind) =>
        kind is Knowledge or Community;
}
