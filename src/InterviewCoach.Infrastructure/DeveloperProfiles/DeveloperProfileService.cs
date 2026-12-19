using InterviewCoach.Application.DeveloperProfiles;
using InterviewCoach.Domain.DeveloperProfiles;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.DeveloperProfiles;

public sealed class DeveloperProfileService(AppDbContext db, TimeProvider clock)
{
    public async Task<DeveloperProfileView> GetAsync(CancellationToken cancellationToken) =>
        View(await db.DeveloperProfiles.FirstAsync(cancellationToken));

    public async Task<DeveloperProfileView> UpdateAsync(
        DeveloperProfileInput input,
        CancellationToken cancellationToken)
    {
        var profile = await db.DeveloperProfiles.FirstAsync(cancellationToken);
        profile.DisplayName = input.DisplayName;
        profile.CurrentRole = input.CurrentRole;
        profile.YearsExperience = input.YearsExperience;
        profile.DefaultTargetLevel = input.DefaultTargetLevel;
        profile.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken);
        return View(profile);
    }

    private static DeveloperProfileView View(DeveloperProfile profile) => new(
        profile.DisplayName,
        profile.CurrentRole,
        profile.YearsExperience,
        profile.DefaultTargetLevel);
}
