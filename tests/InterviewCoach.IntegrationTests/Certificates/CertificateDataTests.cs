using System.Globalization;
using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Certificates;
using InterviewCoach.Application.Coding;
using InterviewCoach.Domain.Certificates;
using InterviewCoach.Domain.Coding;
using InterviewCoach.IntegrationTests.Deletion;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.IntegrationTests.Certificates;

// Delete, export and account removal of certificates. They all work with the feature off.
public sealed class CertificateDataTests(ApiFactory factory) : DeletionTestBase(factory)
{
    private const string Profile = "ai-engineer"; // 8 challenges
    private const string Path = "/api/v1/certificates";
    private const string Setting = "Features:CodingCertificates";

    [Fact]
    public async Task Delete_needs_a_recent_sign_in_and_antiforgery()
    {
        using var host = OffHost();
        var (stale, staleToken, userId) = await SignInAsync(host, minutesAgo: 16);
        var id = await SeedCertificateAsync(userId);

        var refused = await DeleteAsync(stale, staleToken, id);

        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal("REAUTH_REQUIRED", (await ApiClient.ReadJson(refused)).GetProperty("code").GetString());
        var (fresh, _) = await ApiClient.SignedInAsync(host, email: await EmailAsync(userId));
        Assert.Equal(HttpStatusCode.BadRequest, (await ApiClient.SendAsync(fresh, HttpMethod.Delete, $"{Path}/{id}", null, null)).StatusCode);
        Assert.Equal(1, await CountAsync(userId));
        Assert.Empty(Storage.Objects);
    }

    [Fact]
    public async Task Delete_removes_the_row_and_records_it()
    {
        using var host = OffHost();
        var (client, token, userId) = await SignInAsync(host, minutesAgo: 10);
        var id = await SeedCertificateAsync(userId);
        var (other, otherToken, _) = await SignInAsync(host);

        var foreign = await DeleteAsync(other, otherToken, id);

        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal("CERTIFICATE_NOT_FOUND", (await ApiClient.ReadJson(foreign)).GetProperty("code").GetString());
        Assert.Equal(1, await CountAsync(userId));

        Assert.Equal(HttpStatusCode.NoContent, (await DeleteAsync(client, token, id)).StatusCode);

        Assert.Equal(0, await CountAsync(userId));
        await using var db = Factory.CreateDbContext();
        var tombstone = await db.DeletionTombstones.IgnoreQueryFilters().SingleAsync(Ct);
        Assert.Equal("certificate", tombstone.EntityType);
        Assert.Equal(id.ToString(), tombstone.EntityId);
        var audit = await db.AuditEvents.IgnoreQueryFilters()
            .SingleAsync(row => row.SubjectId == id.ToString(), Ct);
        Assert.Equal("certificate.deleted", audit.EventType);
        var key = Assert.Single(Storage.Objects.Keys);
        Assert.Matches($"^deletion-ledger/[0-9]{{4}}/[0-9]{{2}}/certificates/{id}\\.json$", key);
    }

    [Fact]
    public async Task A_failed_tombstone_write_keeps_the_certificate()
    {
        using var host = OffHost();
        var (client, token, userId) = await SignInAsync(host);
        var id = await SeedCertificateAsync(userId);
        Storage.FailWrites = true;

        var response = await DeleteAsync(client, token, id);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("DELETION_TOMBSTONE_FAILED", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        Assert.Equal(1, await CountAsync(userId));
    }

    // Another delete, or "Delete all my data", removes the row while this delete runs.
    [Fact]
    public async Task A_delete_that_loses_to_another_delete_is_not_found()
    {
        using var host = OffHost();
        var (client, token, userId) = await SignInAsync(host);
        var id = await SeedCertificateAsync(userId);
        await using var other = Factory.CreateDbContext();
        await using var hold = await other.Database.BeginTransactionAsync(Ct);
        await other.Certificates.IgnoreQueryFilters().Where(row => row.Id == id).ExecuteDeleteAsync(Ct);
        var delete = DeleteAsync(client, token, id);
        await CertificateEndpointTests.WaitForBlockedAsync(Factory);

        await hold.CommitAsync(Ct);
        var response = await delete;

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("CERTIFICATE_NOT_FOUND", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task The_export_holds_only_the_owners_certificates()
    {
        using var host = OffHost();
        var (client, _, userId) = await SignInAsync(host);
        var (_, _, otherId) = await SignInAsync(host);
        var id = await SeedCertificateAsync(userId);
        var otherCertificate = await SeedCertificateAsync(otherId);

        var text = await client.GetStringAsync("/api/v1/account/export", Ct);

        using var export = JsonDocument.Parse(text);
        var certificate = Assert.Single(export.RootElement.GetProperty("certificates").EnumerateArray());
        Assert.Equal(id, certificate.GetProperty("id").GetGuid());
        Assert.Equal(
            ["careerProfileKey", "code", "facts", "holderName", "id", "issuedAt", "kind", "rulesVersion", "targetLevel"],
            certificate.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        using var facts = JsonDocument.Parse(certificate.GetProperty("facts").GetString()!);
        Assert.Equal(8, facts.RootElement.GetProperty("total").GetInt32());
        Assert.DoesNotContain(otherCertificate.ToString(), text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Delete_all_data_removes_the_owners_certificates_and_closes_the_track()
    {
        using var host = OffHost();
        var (client, token, userId) = await SignInAsync(host);
        var (_, _, otherId) = await SignInAsync(host);
        await SeedCertificateAsync(userId);
        await SeedCertificateAsync(otherId);
        await PassTrackAsync(userId);

        var deleted = await ApiClient.SendAsync(client, HttpMethod.Delete, "/api/v1/data", token, new { confirm = "DELETE" });

        Assert.True(deleted.IsSuccessStatusCode, deleted.StatusCode.ToString());
        Assert.Equal(0, await CountAsync(userId));
        Assert.Equal(1, await CountAsync(otherId));

        // Delete all also restarts onboarding, so finish it again.
        await using (var db = Factory.CreateDbContext())
        {
            var user = await db.Users.SingleAsync(row => row.Id == userId, Ct);
            user.OnboardingCompletedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(Ct);
        }

        host.Services.GetRequiredService<IConfiguration>()[Setting] = "true";
        var view = await ApiClient.ReadJson(await client.GetAsync($"{Path}?careerProfileKey={Profile}", Ct));
        Assert.Equal(0, view.GetProperty("certificates").GetArrayLength());
        Assert.Equal("not_possible", view.GetProperty("track").GetProperty("state").GetString());
        var create = await ApiClient.SendAsync(
            client, HttpMethod.Post, Path, token,
            new { kind = "coding_track", careerProfileKey = Profile, holderName = "Ada" });
        Assert.Equal(HttpStatusCode.Conflict, create.StatusCode);
    }

    [Fact]
    public async Task Account_deletion_removes_the_certificates()
    {
        using var host = OffHost();
        var (client, token, userId) = await SignInAsync(host);
        var (_, _, otherId) = await SignInAsync(host);
        await SeedCertificateAsync(userId);
        await SeedCertificateAsync(otherId);

        var deleted = await ApiClient.SendAsync(client, HttpMethod.Delete, "/api/v1/account", token, new { confirm = "DELETE" });

        Assert.True(deleted.IsSuccessStatusCode, deleted.StatusCode.ToString());
        Assert.Equal(0, await CountAsync(userId));
        Assert.Equal(1, await CountAsync(otherId));
    }

    private WebApplicationFactory<Program> OffHost()
    {
        var host = Host();
        host.Services.GetRequiredService<IConfiguration>()[Setting] = "false";
        return host;
    }

    private static Task<HttpResponseMessage> DeleteAsync(HttpClient client, string token, Guid id) =>
        ApiClient.SendAsync(client, HttpMethod.Delete, $"{Path}/{id}", token, null);

    private async Task<(HttpClient Client, string Token, Guid UserId)> SignInAsync(
        WebApplicationFactory<Program> host, int minutesAgo = 0)
    {
        var email = $"certificate-data-{Guid.NewGuid():N}@example.test";
        var issuedAt = DateTimeOffset.UtcNow.AddMinutes(-minutesAgo).ToString("O", CultureInfo.InvariantCulture);
        var (client, token) = await ApiClient.SignedInAsync(host, issuedAt, email);
        await using var db = Factory.CreateDbContext();
        var userId = await db.Users.Where(row => row.Email == email).Select(row => row.Id).SingleAsync(Ct);
        return (client, token, userId);
    }

    private async Task<string> EmailAsync(Guid userId)
    {
        await using var db = Factory.CreateDbContext();
        return (await db.Users.Where(row => row.Id == userId).Select(row => row.Email).SingleAsync(Ct))!;
    }

    private async Task<Guid> SeedCertificateAsync(Guid userId)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = Factory.CreateDbContextForUser(userId);
        var certificate = new Certificate
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CareerProfileKey = Profile,
            HolderName = "Ada",
            Code = CodingCertificateRules.NewCode(),
            Facts = """
                {"trackName":"AI Engineer","languages":["python"],"total":8,"ownPassed":8,
                 "firstPassAt":"2026-10-01T08:00:00+00:00","lastPassAt":"2026-10-02T08:00:00+00:00"}
                """,
            RulesVersion = 1,
            IssuedAt = DateTimeOffset.UtcNow,
        };
        db.Certificates.Add(certificate);
        await db.SaveChangesAsync(Ct);
        return certificate.Id;
    }

    private async Task PassTrackAsync(Guid userId)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = Factory.CreateDbContextForUser(userId);
        foreach (var challenge in CodingChallengeCatalog.PublicViews.Where(view => view.CareerProfileKey == Profile))
        {
            db.CodingAttempts.Add(new CodingAttempt
            {
                UserId = userId,
                Id = Guid.NewGuid(),
                ChallengeKey = challenge.Key,
                Language = CodingChallengeCatalog.Get(challenge.Key).Challenge.Language,
                CareerProfileKey = Profile,
                Code = "x",
                Status = "passed",
                PassedTests = 3,
                TotalTests = 3,
                CreatedAt = DateTimeOffset.UtcNow,
            });
        }

        await db.SaveChangesAsync(Ct);
    }

    private async Task<int> CountAsync(Guid userId)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = Factory.CreateDbContextForUser(userId);
        return await db.Certificates.CountAsync(Ct);
    }
}
