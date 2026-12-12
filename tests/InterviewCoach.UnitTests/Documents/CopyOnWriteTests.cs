using InterviewCoach.Domain.Documents;

namespace InterviewCoach.UnitTests.Documents;

public sealed class CopyOnWriteTests
{
    private static readonly DateTimeOffset Used = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(2, 3, false, VersionEdit.NotLatest)]
    [InlineData(3, 3, false, VersionEdit.InPlace)]
    [InlineData(3, 3, true, VersionEdit.Copy)]
    public void Decide_uses_the_latest_number_and_used_at(int versionNumber, int latest, bool used, VersionEdit expected) =>
        Assert.Equal(expected, CopyOnWrite.Decide(versionNumber, latest, used ? Used : null));

    [Fact]
    public void HasCompletedAnalysisFor_true_for_a_completed_analysis_on_the_same_hash()
    {
        var version = Version(AnalysisStatuses.Completed, "abc");

        Assert.True(CopyOnWrite.HasCompletedAnalysisFor(version, "abc"));
    }

    [Theory]
    [InlineData(AnalysisStatuses.Pending, "abc")]
    [InlineData(AnalysisStatuses.Failed, "abc")]
    [InlineData(AnalysisStatuses.ConsentRequired, "abc")]
    [InlineData(AnalysisStatuses.Completed, "other")]
    [InlineData(AnalysisStatuses.Completed, null)]
    public void HasCompletedAnalysisFor_is_false_otherwise(string status, string? hash) =>
        Assert.False(CopyOnWrite.HasCompletedAnalysisFor(Version(status, hash), "abc"));

    private static JobDescriptionVersion Version(string status, string? hash) => new()
    {
        AnalysisStatus = status,
        TextHash = hash,
    };
}
