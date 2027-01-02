namespace InterviewCoach.UnitTests.CareerProfiles;

internal static class RepoPaths
{
    public static string CareerProfileContent => Find("content/career-profiles");

    public static string InterviewPrepContent => Find("content/interview-prep");

    public static string KnowledgeCheckContent => Find("content/knowledge-checks");

    public static string KnowledgeCheckReviews => Find("docs/reviews/knowledge-check");

    public static string GlossaryContent => FindFile("content/glossary/glossary.json");

    public static string InterviewDrillsSource => FindFile("web/src/lib/drills/interview-drills.ts");

    public static string StudyPromptSource => FindFile("web/src/lib/interviews/study-prompt.ts");

    private static string Find(string relativePath)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, relativePath);
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException($"Could not find '{relativePath}' above '{AppContext.BaseDirectory}'.");
    }

    private static string FindFile(string relativePath)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, relativePath);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException($"Could not find '{relativePath}' above '{AppContext.BaseDirectory}'.");
    }
}
