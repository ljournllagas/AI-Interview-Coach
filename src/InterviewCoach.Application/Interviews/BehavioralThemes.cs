namespace InterviewCoach.Application.Interviews;

public sealed record BehavioralTheme(string Key, string AsksAbout, string DisplayName, string VoiceQuestion);

// The behavioral round is the same for each technical profile, so its themes are not profile competencies.
public static class BehavioralThemes
{
    public const string Prefix = "behavioral.";
    public const string IntroductionKey = "behavioral.introduction";
    public const string ClosingKey = "behavioral.your-questions";
    public const string OpeningQuestion = "Tell me about yourself and why this role fits you.";
    public const string ClosingQuestion = "What questions do you have for me about the role or the team?";
    public const string QuestionType = "behavioral";

    public static IReadOnlyList<BehavioralTheme> All { get; } =
    [
        Theme("conflict", "A disagreement with a colleague or a manager",
            "Tell me about a time you disagreed with a colleague or a manager, and what you did."),
        Theme("failure", "A mistake or a failed delivery, and what changed after it",
            "Tell me about a mistake or a failed delivery of yours, and what you changed after it."),
        Theme("ownership", "A problem that the candidate took on without being asked",
            "Tell me about a problem you took on without being asked, and what you did."),
        Theme("influence", "A decision that the candidate changed without authority",
            "Tell me about a decision you changed without having authority over it, and how you did it."),
        Theme("pressure", "Work under a hard deadline or during an incident",
            "Tell me about a time you worked under a hard deadline or during an incident, and what you did."),
        Theme("ambiguity", "Work with unclear or changing requirements",
            "Tell me about work where the requirements were unclear or kept changing, and what you did."),
        Theme("feedback", "Difficult feedback that the candidate gave or received",
            "Tell me about difficult feedback that you gave or received, and what happened next."),
        Theme("achievement", "The work that the candidate is most proud of",
            "Tell me about the work you are most proud of, and what your part in it was."),
    ];

    public static bool IsBehavioralKey(string? key) => key?.StartsWith(Prefix, StringComparison.Ordinal) == true;

    public static BehavioralTheme? Find(string? key) => All.FirstOrDefault(theme => theme.Key == key);

    public static string? DisplayName(string? key) => key switch
    {
        IntroductionKey => "Introduction",
        ClosingKey => "Your questions",
        _ => Find(key)?.DisplayName,
    };

    public static string? FixedQuestion(string? key) => key switch
    {
        IntroductionKey => OpeningQuestion,
        ClosingKey => ClosingQuestion,
        _ => Find(key)?.VoiceQuestion,
    };

    // Follow-ups rarely repeat the whole story, and the opening and closing answers are not stories.
    public static bool AsksStar(string questionType, bool isFollowUp, string competencyKey) =>
        questionType == QuestionType
        && !isFollowUp
        && competencyKey is not (IntroductionKey or ClosingKey);

    private static BehavioralTheme Theme(string name, string asksAbout, string voiceQuestion) =>
        new(Prefix + name, asksAbout, $"Behavioral: {name}", voiceQuestion);
}
