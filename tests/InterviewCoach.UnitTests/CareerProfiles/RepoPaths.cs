namespace InterviewCoach.UnitTests.CareerProfiles;

internal static class RepoPaths
{
    public static string CareerProfileContent => Find("content/career-profiles");

    public static string InterviewPrepContent => Find("content/interview-prep");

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
}
