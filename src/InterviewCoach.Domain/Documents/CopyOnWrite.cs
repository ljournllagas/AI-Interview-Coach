namespace InterviewCoach.Domain.Documents;

public enum VersionEdit
{
    NotLatest,
    InPlace,
    Copy,
}

public static class CopyOnWrite
{
    public static VersionEdit Decide(int versionNumber, int latestVersionNumber, DateTimeOffset? usedAt) =>
        versionNumber != latestVersionNumber ? VersionEdit.NotLatest
        : usedAt is null ? VersionEdit.InPlace
        : VersionEdit.Copy;

    public static bool HasCompletedAnalysisFor(IAnalysedVersion version, string textHash) =>
        version.AnalysisStatus == AnalysisStatuses.Completed && version.TextHash == textHash;
}
