using System.Security.Cryptography;
using System.Text;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Infrastructure.Progress;

namespace InterviewCoach.UnitTests.Progress;

public sealed class LearningRecommendationWriterTests
{
    [Fact]
    public void Dedupe_key_is_sha256_of_canonical_trimmed_lowercased_fields()
    {
        var recommendation = new ReportRecommendationView(
            "  DotNet.Async-Concurrency  ",
            " Async-Await ",
            "  Practice\t async   flows  ",
            "Write an async pipeline.",
            "Missed cancellation.");
        var expectedInput = "dotnet.async-concurrency\nasync-await\npractice async flows";
        var expected = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(expectedInput)))
            .ToLowerInvariant();

        var key = LearningRecommendationWriter.DedupeKey(recommendation);

        Assert.Equal(expected, key);
        Assert.Equal(64, key.Length);
        Assert.Equal(key.ToLowerInvariant(), key);
    }

    [Fact]
    public void Null_and_blank_skill_keys_produce_the_same_dedupe_key()
    {
        var withoutSkill = new ReportRecommendationView("dotnet.async-concurrency", null, "Title", "Activity", "Rationale");
        var blankSkill = new ReportRecommendationView("dotnet.async-concurrency", "   ", "Title", "Activity", "Rationale");

        Assert.Equal(
            LearningRecommendationWriter.DedupeKey(withoutSkill),
            LearningRecommendationWriter.DedupeKey(blankSkill));
    }
}
