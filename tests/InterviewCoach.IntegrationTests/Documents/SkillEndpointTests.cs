using InterviewCoach.Domain.CareerProfiles;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Documents;

[Collection("api-study")]
public sealed class SkillEndpointTests(ApiFactory factory)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Lists_active_skills_by_display_name()
    {
        var first = $"a-test-{Guid.NewGuid():N}";
        var last = $"z-test-{Guid.NewGuid():N}";
        var archived = $"m-test-{Guid.NewGuid():N}";
        await using (var db = factory.CreateDbContext())
        {
            db.SkillCatalog.AddRange(
                Skill(first, "active"),
                Skill(last, "active"),
                Skill(archived, "archived"));
            await db.SaveChangesAsync(Ct);
        }

        using var host = factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);

        var body = await ApiClient.ReadJson(await client.GetAsync("/api/v1/skills", Ct));

        var keys = body.EnumerateArray().Select(skill => skill.GetProperty("key").GetString()!).ToList();
        Assert.Contains("efcore-change-tracking", keys);
        Assert.Contains(first, keys);
        Assert.Contains(last, keys);
        Assert.DoesNotContain(archived, keys);
        Assert.True(keys.IndexOf(first) < keys.IndexOf(last));
        Assert.Equal(
            first,
            body.EnumerateArray().Single(skill => skill.GetProperty("key").GetString() == first)
                .GetProperty("displayName").GetString());
    }

    private static SkillCatalogEntry Skill(string key, string status) => new()
    {
        Id = Guid.NewGuid(),
        SkillKey = key,
        DisplayName = status == "active" ? key : "aarchived",
        Category = "test",
        Origin = "user_added",
        Status = status,
    };
}
