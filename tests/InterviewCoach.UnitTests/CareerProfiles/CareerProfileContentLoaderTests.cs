using InterviewCoach.Infrastructure.CareerProfiles;

namespace InterviewCoach.UnitTests.CareerProfiles;

public sealed class CareerProfileContentLoaderTests
{
    [Fact]
    public void Stray_file_is_a_violation()
    {
        var content = CopyContent();
        try
        {
            File.WriteAllText(Path.Combine(content, "dotnet-backend-engineer", "notes.txt"), "notes");

            var set = CareerProfileContentLoader.Load(content);

            Assert.Contains(set.Violations, violation => violation.File == "dotnet-backend-engineer/notes.txt");
            Assert.Equal(42, set.Files.Count);
        }
        finally
        {
            Directory.Delete(content, recursive: true);
        }
    }

    [Fact]
    public void Version_file_with_leading_zero_is_a_violation()
    {
        var content = CopyContent();
        try
        {
            File.Copy(
                Path.Combine(content, "dotnet-backend-engineer", "v1.json"),
                Path.Combine(content, "dotnet-backend-engineer", "v01.json"));

            var set = CareerProfileContentLoader.Load(content);

            Assert.Contains(set.Violations, violation => violation.File == "dotnet-backend-engineer/v01.json");
            Assert.Equal(42, set.Files.Count);
        }
        finally
        {
            Directory.Delete(content, recursive: true);
        }
    }

    private static string CopyContent()
    {
        var destination = Path.Combine(Path.GetTempPath(), $"career-profiles-loader-{Guid.NewGuid():N}");

        foreach (var source in Directory.EnumerateFiles(RepoPaths.CareerProfileContent, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(destination, Path.GetRelativePath(RepoPaths.CareerProfileContent, source));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(source, target);
        }

        return destination;
    }
}
