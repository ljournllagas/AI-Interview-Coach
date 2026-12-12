using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Api.Endpoints;

public static class SkillEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/skills").RequireAuthorization();

        group.MapGet("", async (AppDbContext db, CancellationToken cancellationToken) =>
            Results.Ok(await db.SkillCatalog
                .AsNoTracking()
                .Where(skill => skill.Status == "active")
                .OrderBy(skill => skill.DisplayName)
                .Select(skill => new SkillView(skill.SkillKey, skill.DisplayName))
                .ToListAsync(cancellationToken)));
    }
}

public sealed record SkillView(string Key, string DisplayName);
