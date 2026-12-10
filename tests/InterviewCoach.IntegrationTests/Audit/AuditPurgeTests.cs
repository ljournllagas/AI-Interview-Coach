using InterviewCoach.Domain.Audit;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace InterviewCoach.IntegrationTests.Audit;

[Collection("api")]
public sealed class AuditPurgeTests(ApiFactory api)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;
    private static readonly DateTimeOffset Start = new(2027, 6, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Deletes_older_than_90_days_on_start_keeps_newer()
    {
        var clock = new FakeTimeProvider(Start);
        using var host = Host(api, clock);

        var expired = await SeedAsync(clock.GetUtcNow().AddDays(-91));
        var kept = await SeedAsync(clock.GetUtcNow().AddDays(-89));

        using var client = host.CreateClient();
        await client.GetAsync("/health/live", Ct);

        await WaitUntilAsync(async () => !await ExistsAsync(expired));

        Assert.False(await ExistsAsync(expired));
        Assert.True(await ExistsAsync(kept));
    }

    [Fact]
    public async Task Runs_again_after_24h()
    {
        var clock = new FakeTimeProvider(Start);
        using var host = Host(api, clock);

        var sentinel = await SeedAsync(clock.GetUtcNow().AddDays(-91));
        var aged = await SeedAsync(clock.GetUtcNow().AddDays(-89));

        using var client = host.CreateClient();
        await client.GetAsync("/health/live", Ct);
        await WaitUntilAsync(async () => !await ExistsAsync(sentinel));
        Assert.True(await ExistsAsync(aged));

        // A row exactly 90 days old is not "older than 90 days", so cross the boundary by a minute.
        clock.Advance(TimeSpan.FromHours(24) + TimeSpan.FromMinutes(1));

        await WaitUntilAsync(async () => !await ExistsAsync(aged));
    }

    private static Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> Host(
        ApiFactory api,
        TimeProvider clock) =>
        api.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton(clock)));

    private async Task<Guid> SeedAsync(DateTimeOffset createdAt)
    {
        await using var db = api.CreateDbContext();
        var auditEvent = new AuditEvent { EventType = "test.purge", CreatedAt = createdAt };
        db.AuditEvents.Add(auditEvent);
        await db.SaveChangesAsync(Ct);
        return auditEvent.Id;
    }

    private async Task<bool> ExistsAsync(Guid id)
    {
        await using var db = api.CreateDbContext();
        return await db.AuditEvents.AnyAsync(auditEvent => auditEvent.Id == id, Ct);
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            if (await condition())
            {
                return;
            }

            await Task.Delay(50, Ct);
        }

        Assert.Fail("Timed out waiting for the audit purge.");
    }
}
