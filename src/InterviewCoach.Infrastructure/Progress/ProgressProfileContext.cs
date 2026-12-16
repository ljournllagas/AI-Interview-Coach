using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Progress;

public sealed record ProgressProfileContext(
    Guid ProfileId,
    Guid VersionId,
    string ProfileKey,
    string DisplayName,
    int VersionNumber,
    string RubricVersion)
{
    public static async Task<ProgressProfileContext?> LoadAsync(
        AppDbContext db,
        string key,
        CancellationToken cancellationToken)
    {
        var version = await db.CareerProfileVersions
            .AsNoTracking()
            .Include(item => item.CareerProfile)
            .SingleOrDefaultAsync(
                item => item.CareerProfile.ProfileKey == key
                    && item.CareerProfile.LifecycleStatus == "active"
                    && item.CareerProfile.CurrentVersionNumber == item.VersionNumber
                    && item.Status == "published",
                cancellationToken);

        return version is null
            ? null
            : new ProgressProfileContext(
                version.CareerProfileId,
                version.Id,
                version.CareerProfile.ProfileKey,
                version.DisplayName,
                version.VersionNumber,
                version.RubricVersion);
    }
}
