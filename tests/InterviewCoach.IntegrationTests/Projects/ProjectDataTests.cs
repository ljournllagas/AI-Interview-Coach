using System.Net;
using System.Text.Json;
using InterviewCoach.Domain.Projects;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Projects;

[Collection("api-progress")]
public sealed class ProjectDataTests(ApiFactory factory) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await ClearAsync();

    public async ValueTask DisposeAsync() => await ClearAsync();

    [Fact]
    public async Task Rows_are_exported_and_deleted_with_the_feature_off()
    {
        using var host = factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage())
            .WithWebHostBuilder(builder => builder.UseSetting("Features:GuidedProject", "false"));
        var emailA = $"project-a-{Guid.NewGuid():N}@example.test";
        var emailB = $"project-b-{Guid.NewGuid():N}@example.test";
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: emailA);
        var (clientB, tokenB) = await ApiClient.SignedInAsync(host, email: emailB);
        var userA = await UserIdAsync(emailA);
        var userB = await UserIdAsync(emailB);
        await SeedAsync(userA, "Note from A.");
        await SeedAsync(userB, "Note from B.");

        var export = await (await clientA.GetAsync("/api/v1/account/export", Ct)).Content.ReadAsStringAsync(Ct);
        var rows = JsonDocument.Parse(export).RootElement.GetProperty("projectProgressItems");
        Assert.Equal(2, rows.GetArrayLength());
        Assert.Equal("q1", rows[0].GetProperty("itemId").GetString());
        Assert.Equal("Note from A.", rows[0].GetProperty("answerText").GetString());
        Assert.Equal("s1-1", rows[1].GetProperty("itemId").GetString());
        Assert.Equal("check", rows[1].GetProperty("kind").GetString());
        Assert.DoesNotContain("Note from B.", export, StringComparison.Ordinal);

        var deleted = await ApiClient.SendAsync(clientA, HttpMethod.Delete, "/api/v1/data", tokenA, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(0, await CountAsync(userA));
        Assert.Equal(2, await CountAsync(userB));

        var gone = await ApiClient.SendAsync(clientB, HttpMethod.Delete, "/api/v1/account", tokenB, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, gone.StatusCode);
        Assert.Equal(0, await CountAsync(userB));
    }

    private async Task ClearAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM project_progress_items;", Ct);
    }

    private async Task SeedAsync(Guid userId, string note)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        var now = DateTimeOffset.UtcNow;
        db.ProjectProgressItems.AddRange(
            Row("s1-1", "check", null),
            Row("q1", "answer", note));
        await db.SaveChangesAsync(Ct);

        ProjectProgressItem Row(string item, string kind, string? answer) => new()
        {
            UserId = userId,
            ProjectKey = "dotnet-loan-desk",
            ItemId = item,
            Kind = kind,
            AnswerText = answer,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    private async Task<int> CountAsync(Guid userId)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        return await db.ProjectProgressItems.CountAsync(Ct);
    }

    private async Task<Guid> UserIdAsync(string email)
    {
        await using var db = factory.CreateDbContext();
        return await db.Users.Where(row => row.Email == email).Select(row => row.Id).SingleAsync(Ct);
    }
}
