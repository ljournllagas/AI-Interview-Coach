using System.Net;
using System.Text.Json;
using InterviewCoach.Domain.Content;
using InterviewCoach.Infrastructure.Drills;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Content;

[Collection("api")]
public sealed class ContentReportTests(ApiFactory factory) : IAsyncLifetime
{
    private const string Path = "/api/v1/content-reports";
    private const string Dotnet = "dotnet-backend-engineer";

    private readonly FakeAiProvider _ai = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // These rows do not cascade from Interviews, so no other test's cleanup removes them.
    public async ValueTask InitializeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM content_reports", Ct);
    }

    public ValueTask DisposeAsync()
    {
        Assert.Equal(0, _ai.CallCount);
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Each_content_type_is_stored_once()
    {
        using var host = Host();
        var user = await SignInAsync(host);
        var items = await RealItemsAsync(user.Client);

        foreach (var (type, id) in items)
        {
            var response = await PutAsync(user, type, id, "wrong", "A note.");
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }

        var rows = await RowsAsync(user.UserId);
        Assert.Equal(items.Order(), rows.Select(row => (row.ContentType, row.ContentId)).Order());
    }

    [Fact]
    public async Task A_second_report_of_an_item_replaces_the_first()
    {
        using var host = Host();
        var user = await SignInAsync(host);
        await PutAsync(user, "coding_challenge", "top-k-tokens", "wrong", "First.");
        var first = Assert.Single(await RowsAsync(user.UserId));

        var response = await PutAsync(user, "coding_challenge", "top-k-tokens", "unclear", "   ");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var second = Assert.Single(await RowsAsync(user.UserId));
        Assert.Equal(first.Id, second.Id);
        Assert.Equal("unclear", second.Reason);
        Assert.Null(second.Note);
        Assert.True(second.CreatedAt > first.CreatedAt);
    }

    [Theory]
    [InlineData("prep_bank", "dotnet-backend-engineer:no-such-question")]
    [InlineData("prep_bank", "no-such-profile:no-such-question")]
    [InlineData("prep_bank", "dotnet-backend-engineer")]
    [InlineData("interview_drill", "dotnet-backend-engineer:no-such-drill")]
    [InlineData("interview_drill", "no-colon")]
    [InlineData("coding_challenge", "no-such-challenge")]
    [InlineData("glossary_term", "no-such-term")]
    [InlineData("glossary_term", null)]
    public async Task An_unknown_item_is_404(string type, string? id)
    {
        using var host = Host();
        var user = await SignInAsync(host);

        var response = await PutAsync(user, type, id, "wrong", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("CONTENT_NOT_FOUND", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        Assert.Empty(await RowsAsync(user.UserId));
    }

    [Theory]
    [InlineData("lesson", "wrong", 0, "contentType")]
    [InlineData("coding_challenge", "bad", 0, "reason")]
    [InlineData("coding_challenge", "wrong", 501, "note")]
    public async Task A_bad_field_is_400_with_its_name(string type, string reason, int noteLength, string field)
    {
        using var host = Host();
        var user = await SignInAsync(host);

        var response = await PutAsync(user, type, "top-k-tokens", reason, new string('n', noteLength));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await ApiClient.ReadJson(response)).GetProperty("errors").TryGetProperty(field, out _));
        Assert.Empty(await RowsAsync(user.UserId));
    }

    [Fact]
    public async Task A_note_with_a_NUL_character_is_400()
    {
        using var host = Host();
        var user = await SignInAsync(host);

        var response = await PutAsync(user, "coding_challenge", "top-k-tokens", "wrong", "a\0b");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await ApiClient.ReadJson(response)).GetProperty("errors").TryGetProperty("note", out _));
        Assert.Empty(await RowsAsync(user.UserId));
    }

    [Fact]
    public async Task A_note_of_500_characters_is_accepted()
    {
        using var host = Host();
        var user = await SignInAsync(host);

        var response = await PutAsync(user, "coding_challenge", "top-k-tokens", "broken_link", new string('n', 500));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(500, Assert.Single(await RowsAsync(user.UserId)).Note!.Length);
    }

    [Fact]
    public async Task Replacing_an_older_report_counts_toward_a_full_day()
    {
        using var host = Host();
        var user = await SignInAsync(host);
        await PutAsync(user, "coding_challenge", "top-k-tokens", "wrong", null);
        await using (var db = factory.CreateDbContextForUser(user.UserId))
        {
            var yesterday = DateTimeOffset.UtcNow.AddDays(-1);
            await db.ContentReports
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.CreatedAt, yesterday), Ct);
        }

        await SeedRowsAsync(user.UserId, 20, DateTimeOffset.UtcNow);

        var response = await PutAsync(user, "coding_challenge", "top-k-tokens", "unclear", null);

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
    }

    [Fact]
    public async Task The_21st_item_of_a_day_is_429_and_a_replacement_is_not()
    {
        using var host = Host();
        var user = await SignInAsync(host);
        await SeedRowsAsync(user.UserId, 19, DateTimeOffset.UtcNow);
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await PutAsync(user, "coding_challenge", "top-k-tokens", "wrong", null)).StatusCode);

        var over = await PutAsync(user, "coding_challenge", "distinct-in-order", "wrong", null);
        var replaced = await PutAsync(user, "coding_challenge", "top-k-tokens", "unclear", null);

        Assert.Equal(HttpStatusCode.TooManyRequests, over.StatusCode);
        Assert.Equal("CONTENT_REPORT_LIMIT", (await ApiClient.ReadJson(over)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.NoContent, replaced.StatusCode);
        Assert.Equal(20, (await RowsAsync(user.UserId)).Count);
    }

    [Fact]
    public async Task The_limit_holds_for_parallel_requests()
    {
        using var host = Host();
        var user = await SignInAsync(host);
        await SeedRowsAsync(user.UserId, 19, DateTimeOffset.UtcNow);

        var responses = await Task.WhenAll(
            PutAsync(user, "coding_challenge", "top-k-tokens", "wrong", null),
            PutAsync(user, "coding_challenge", "distinct-in-order", "wrong", null));

        Assert.Equal(
            [HttpStatusCode.NoContent, HttpStatusCode.TooManyRequests],
            responses.Select(response => response.StatusCode).Order());
        Assert.Equal(20, (await RowsAsync(user.UserId)).Count);
    }

    [Fact]
    public async Task Reports_of_an_earlier_day_do_not_count()
    {
        using var host = Host();
        var user = await SignInAsync(host);
        var yesterday = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero).AddSeconds(-1);
        await SeedRowsAsync(user.UserId, 20, yesterday);

        var response = await PutAsync(user, "coding_challenge", "top-k-tokens", "wrong", null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task It_needs_a_signed_in_user_and_the_antiforgery_token()
    {
        using var host = Host();
        var user = await SignInAsync(host);
        using var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        var body = new { contentType = "coding_challenge", contentId = "top-k-tokens", reason = "wrong" };

        var signedOut = await ApiClient.SendAsync(anonymous, HttpMethod.Put, Path, user.Token, body);
        var noToken = await ApiClient.SendAsync(user.Client, HttpMethod.Put, Path, null, body);

        Assert.Equal(HttpStatusCode.Unauthorized, signedOut.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);
        Assert.Empty(await RowsAsync(user.UserId));
    }

    private sealed record User(HttpClient Client, string Token, Guid UserId);

    private WebApplicationFactory<Program> Host() => factory.WithDocumentFakes(_ai, new InMemoryDocumentStorage());

    private async Task<User> SignInAsync(WebApplicationFactory<Program> host)
    {
        var email = $"content-report-{Guid.NewGuid():N}@example.test";
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        await using var db = factory.CreateDbContext();
        var userId = await db.Users.Where(row => row.Email == email).Select(row => row.Id).SingleAsync(Ct);
        return new User(client, token, userId);
    }

    private static Task<HttpResponseMessage> PutAsync(
        User user, string type, string? id, string reason, string? note) =>
        ApiClient.SendAsync(
            user.Client, HttpMethod.Put, Path, user.Token, new { contentType = type, contentId = id, reason, note });

    private static async Task<List<(string Type, string Id)>> RealItemsAsync(HttpClient client)
    {
        var bank = await ApiClient.ReadJson(await client.GetAsync($"/api/v1/interview-prep/{Dotnet}", Ct));
        var question = bank.GetProperty("items")[0].GetProperty("id").GetString();
        var glossary = await ApiClient.ReadJson(await client.GetAsync("/api/v1/glossary", Ct));
        var term = glossary[0].GetProperty("id").GetString()!;
        var drill = InterviewDrillCatalog.Entries.First(entry => entry.ProfileKey == Dotnet);
        return
        [
            ("prep_bank", $"{Dotnet}:{question}"),
            ("interview_drill", $"{Dotnet}:{drill.DrillId}"),
            ("coding_challenge", "top-k-tokens"),
            ("glossary_term", term),
        ];
    }

    private async Task<List<ContentReport>> RowsAsync(Guid userId)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        return await db.ContentReports.AsNoTracking().ToListAsync(Ct);
    }

    private async Task SeedRowsAsync(Guid userId, int count, DateTimeOffset createdAt)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        db.ContentReports.AddRange(Enumerable.Range(0, count).Select(index => new ContentReport
        {
            Id = Guid.NewGuid(),
            ContentType = "glossary_term",
            ContentId = $"seeded-{index}",
            Reason = "wrong",
            CreatedAt = createdAt,
        }));
        await db.SaveChangesAsync(Ct);
    }
}
