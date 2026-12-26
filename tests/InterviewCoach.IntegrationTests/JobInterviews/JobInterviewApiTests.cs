using System.Globalization;
using System.Net;
using System.Text.Json;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Domain.JobInterviews;
using InterviewCoach.IntegrationTests.Drills;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace InterviewCoach.IntegrationTests.JobInterviews;

[Collection("api-progress")]
public sealed class JobInterviewApiTests(ApiFactory factory)
{
    private const string BasePath = "/api/v1/job-interviews";

    // 00:30 on 2026-12-29 in Manila, still 2026-12-28 in UTC.
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 16, 30, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 29);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly MutableTimeProvider clock = new(Now);

    [Fact]
    public async Task Routes_need_sign_in_and_writes_need_the_antiforgery_token()
    {
        using var host = Host();
        using var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        var path = $"{BasePath}/{Guid.NewGuid()}";
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(BasePath, Ct)).StatusCode);
        foreach (var (method, url) in new[] { (HttpMethod.Post, BasePath), (HttpMethod.Put, path), (HttpMethod.Delete, path) })
        {
            Assert.Equal(
                HttpStatusCode.Unauthorized,
                (await ApiClient.SendAsync(anonymous, method, url, null, Body())).StatusCode);
        }

        var learner = await LearnerAsync(host);
        foreach (var (method, url) in new[] { (HttpMethod.Post, BasePath), (HttpMethod.Put, path), (HttpMethod.Delete, path) })
        {
            Assert.Equal(
                HttpStatusCode.BadRequest,
                (await ApiClient.SendAsync(learner.Client, method, url, null, Body())).StatusCode);
        }

        Assert.Equal(0, await CountAsync(learner.UserId));
    }

    [Fact]
    public async Task Create_returns_the_row_with_defaults_and_the_job_title()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var jobId = await SeedJobAsync(learner.UserId, "Platform Engineer");

        var response = await PostAsync(learner, Body(
            jobDescriptionId: jobId, label: "  Panel  ", hoursPerWeek: null, status: "done"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var row = await ApiClient.ReadJson(response);
        Assert.Equal(jobId, row.GetProperty("jobDescriptionId").GetGuid());
        Assert.Equal("Platform Engineer", row.GetProperty("jobTitle").GetString());
        Assert.False(row.GetProperty("jobArchived").GetBoolean());
        Assert.Equal("ai-engineer", row.GetProperty("careerProfileKey").GetString());
        Assert.Equal("AI Engineer", row.GetProperty("careerProfileName").GetString());
        Assert.Equal("mid", row.GetProperty("targetLevel").GetString());
        Assert.Equal("Panel", row.GetProperty("label").GetString());
        Assert.Equal("technical", row.GetProperty("roundType").GetString());
        Assert.Equal("2027-01-15", row.GetProperty("interviewDate").GetString());
        Assert.Equal(5, row.GetProperty("hoursPerWeek").GetInt32());
        Assert.Equal("planned", row.GetProperty("status").GetString());
        Assert.Equal(Now, row.GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equal(Now, row.GetProperty("updatedAt").GetDateTimeOffset());
    }

    public static TheoryData<string, object> InvalidFields() => new()
    {
        { "careerProfileKey", Body(careerProfileKey: "data-engineer") },
        { "careerProfileKey", Body(careerProfileKey: null) },
        { "targetLevel", Body(targetLevel: "ai_assessed") },
        { "targetLevel", Body(targetLevel: null) },
        { "label", Body(label: "   ") },
        { "label", Body(label: new string('a', 81)) },
        { "label", Body(label: null) },
        { "roundType", Body(roundType: "coffee") },
        { "roundType", Body(roundType: null) },
        { "interviewDate", Body(interviewDate: null) },
        { "interviewDate", Body(interviewDate: Day(Today.AddDays(-1))) },
        { "interviewDate", Body(interviewDate: Day(Today.AddDays(366))) },
        { "hoursPerWeek", Body(hoursPerWeek: 0) },
        { "hoursPerWeek", Body(hoursPerWeek: 41) },
    };

    [Theory]
    [MemberData(nameof(InvalidFields))]
    public async Task Each_invalid_field_is_named_and_writes_nothing(string field, object body)
    {
        using var host = Host();
        var learner = await LearnerAsync(host);

        await AssertInvalidAsync(await PostAsync(learner, body), field);

        Assert.Equal(0, await CountAsync(learner.UserId));
    }

    [Fact]
    public async Task The_limits_of_each_field_pass()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);

        foreach (var body in new[]
                 {
                     Body(interviewDate: Day(Today), hoursPerWeek: 1, label: new string('a', 80)),
                     Body(interviewDate: Day(Today.AddDays(365)), hoursPerWeek: 40),
                 })
        {
            Assert.Equal(HttpStatusCode.Created, (await PostAsync(learner, body)).StatusCode);
        }
    }

    [Fact]
    public async Task An_unknown_or_foreign_job_or_row_is_404_and_writes_nothing()
    {
        using var host = Host();
        var owner = await LearnerAsync(host);
        var other = await LearnerAsync(host);
        var ownerJob = await SeedJobAsync(owner.UserId, "Owner job");
        var ownerRow = await CreateAsync(owner, Body(label: "Owner row"));

        foreach (var jobId in new[] { ownerJob, Guid.NewGuid() })
        {
            var created = await PostAsync(other, Body(jobDescriptionId: jobId));
            Assert.Equal(HttpStatusCode.NotFound, created.StatusCode);
            Assert.Equal("JOB_DESCRIPTION_NOT_FOUND", (await ApiClient.ReadJson(created)).GetProperty("code").GetString());
        }

        foreach (var id in new[] { ownerRow, Guid.NewGuid() })
        {
            var updated = await PutAsync(other, id, Body(label: "Taken"));
            Assert.Equal(HttpStatusCode.NotFound, updated.StatusCode);
            Assert.Equal("JOB_INTERVIEW_NOT_FOUND", (await ApiClient.ReadJson(updated)).GetProperty("code").GetString());
            var deleted = await ApiClient.SendAsync(other.Client, HttpMethod.Delete, $"{BasePath}/{id}", other.Token, null);
            Assert.Equal(HttpStatusCode.NotFound, deleted.StatusCode);
        }

        Assert.Equal(0, await CountAsync(other.UserId));
        Assert.Equal("Owner row", Assert.Single(await ListAsync(owner)).GetProperty("label").GetString());
        Assert.Empty(await ListAsync(other));
    }

    [Fact]
    public async Task The_list_is_ordered_by_date_then_creation_and_marks_archived_jobs()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var archived = await SeedJobAsync(learner.UserId, "Old job", "archived");
        await CreateAsync(learner, Body(label: "later", interviewDate: Day(Today.AddDays(9))));
        clock.Now = Now.AddMinutes(1);
        await CreateAsync(learner, Body(label: "second", interviewDate: Day(Today.AddDays(3))));
        clock.Now = Now;
        await CreateAsync(learner, Body(label: "first", interviewDate: Day(Today.AddDays(3)), jobDescriptionId: archived));

        var rows = await ListAsync(learner);

        Assert.Equal(["first", "second", "later"], rows.Select(row => row.GetProperty("label").GetString()));
        Assert.True(rows[0].GetProperty("jobArchived").GetBoolean());
        Assert.Equal("Old job", rows[0].GetProperty("jobTitle").GetString());
        Assert.False(rows[1].GetProperty("jobArchived").GetBoolean());
        Assert.Equal(JsonValueKind.Null, rows[1].GetProperty("jobTitle").ValueKind);
        Assert.Equal(JsonValueKind.Null, rows[1].GetProperty("jobDescriptionId").ValueKind);
    }

    [Fact]
    public async Task Update_changes_the_fields_keeps_the_job_and_keeps_omitted_hours_and_status()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var jobId = await SeedJobAsync(learner.UserId, "Job");
        var otherJob = await SeedJobAsync(learner.UserId, "Other job");
        var id = await CreateAsync(learner, Body(jobDescriptionId: jobId, hoursPerWeek: 12));
        clock.Now = Now.AddMinutes(5);

        var done = await PutAsync(learner, id, Body(
            jobDescriptionId: otherJob, label: "Final round", roundType: "final", targetLevel: "senior",
            interviewDate: Day(Today.AddDays(2)), hoursPerWeek: null, status: "done"));

        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        var row = await ApiClient.ReadJson(done);
        Assert.Equal(jobId, row.GetProperty("jobDescriptionId").GetGuid());
        Assert.Equal("Final round", row.GetProperty("label").GetString());
        Assert.Equal("final", row.GetProperty("roundType").GetString());
        Assert.Equal("senior", row.GetProperty("targetLevel").GetString());
        Assert.Equal(12, row.GetProperty("hoursPerWeek").GetInt32());
        Assert.Equal("done", row.GetProperty("status").GetString());
        Assert.Equal(Now.AddMinutes(5), row.GetProperty("updatedAt").GetDateTimeOffset());
        Assert.Equal(Now, row.GetProperty("createdAt").GetDateTimeOffset());

        var kept = await ApiClient.ReadJson(await PutAsync(
            learner, id, Body(interviewDate: Day(Today.AddDays(2)), status: null)));
        Assert.Equal("done", kept.GetProperty("status").GetString());

        await AssertInvalidAsync(await PutAsync(learner, id, Body(status: "missed")), "status");
        await AssertInvalidAsync(await PutAsync(learner, id, Body(label: "")), "label");
    }

    [Fact]
    public async Task An_unchanged_past_date_and_unselected_profile_stay_valid_on_update()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var id = await CreateAsync(learner, Body(interviewDate: Day(Today.AddDays(1))));
        clock.Now = Now.AddDays(3);
        await SelectAsync(learner, "data-engineer");

        var kept = await PutAsync(learner, id, Body(label: "Renamed", interviewDate: Day(Today.AddDays(1))));
        Assert.Equal(HttpStatusCode.OK, kept.StatusCode);
        Assert.Equal("Renamed", (await ApiClient.ReadJson(kept)).GetProperty("label").GetString());

        await AssertInvalidAsync(await PutAsync(learner, id, Body(interviewDate: Day(Today.AddDays(2)))), "interviewDate");
        await AssertInvalidAsync(
            await PutAsync(learner, id, Body(interviewDate: Day(Today.AddDays(1)), careerProfileKey: "dotnet-backend-engineer")),
            "careerProfileKey");
        var moved = await PutAsync(
            learner, id, Body(interviewDate: Day(Today.AddDays(1)), careerProfileKey: "data-engineer"));
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
    }

    [Fact]
    public async Task Delete_removes_the_row()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var id = await CreateAsync(learner, Body());

        var deleted = await ApiClient.SendAsync(learner.Client, HttpMethod.Delete, $"{BasePath}/{id}", learner.Token, null);

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Empty(await ListAsync(learner));
    }

    [Fact]
    public async Task The_31st_row_is_409_also_for_two_creates_at_once()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        for (var index = 0; index < 29; index++)
        {
            await CreateAsync(learner, Body(label: $"row {index}"));
        }

        var responses = await Task.WhenAll(PostAsync(learner, Body()), PostAsync(learner, Body()));

        Assert.Equal(
            [HttpStatusCode.Created, HttpStatusCode.Conflict],
            responses.Select(response => response.StatusCode).Order());
        var conflict = responses.Single(response => response.StatusCode == HttpStatusCode.Conflict);
        var problem = await ApiClient.ReadJson(conflict);
        Assert.Equal("JOB_INTERVIEW_LIMIT_REACHED", problem.GetProperty("code").GetString());
        Assert.Equal(
            "You can save at most 30 interview dates. Delete one on the Progress page to add another.",
            problem.GetProperty("detail").GetString());
        var next = await PostAsync(learner, Body());
        Assert.Equal(HttpStatusCode.Conflict, next.StatusCode);
        Assert.Equal(30, await CountAsync(learner.UserId));
    }

    [Fact]
    public async Task Logs_hold_neither_the_label_nor_the_date()
    {
        var logs = new CapturingLoggerProvider();
        using var host = Host().WithWebHostBuilder(builder =>
            builder.ConfigureLogging(logging => logging.AddProvider(logs).SetMinimumLevel(LogLevel.Trace)));
        var learner = await LearnerAsync(host);

        var id = await CreateAsync(learner, Body(label: "Secret label", interviewDate: "2027-02-17"));
        await PutAsync(learner, id, Body(label: "Second secret", interviewDate: "2027-02-19"));
        await ListAsync(learner);

        Assert.NotEmpty(logs.Messages);
        Assert.DoesNotContain(logs.Messages, message =>
            new[] { "Secret label", "Second secret", "2027-02-17", "2027-02-19", "02/17/2027", "02/19/2027" }
                .Any(value => message.Contains(value, StringComparison.OrdinalIgnoreCase)));
    }

    private sealed record Learner(HttpClient Client, string Token, Guid UserId);

    private static object Body(
        Guid? jobDescriptionId = null,
        string? careerProfileKey = "ai-engineer",
        string? targetLevel = "mid",
        string? label = "Technical interview",
        string? roundType = "technical",
        string? interviewDate = "2027-01-15",
        int? hoursPerWeek = 5,
        string? status = "planned") => new
        {
            jobDescriptionId,
            careerProfileKey,
            targetLevel,
            label,
            roundType,
            interviewDate,
            hoursPerWeek,
            status,
        };

    private static string Day(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private WebApplicationFactory<Program> Host() =>
        factory.WithConfig().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<TimeProvider>(clock)));

    private async Task<Learner> LearnerAsync(WebApplicationFactory<Program> host)
    {
        var email = $"job-interviews-{Guid.NewGuid():N}@example.test";
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        await using var db = factory.CreateDbContext();
        var userId = await db.Users.Where(row => row.Email == email).Select(row => row.Id).SingleAsync(Ct);
        var learner = new Learner(client, token, userId);
        await SelectAsync(learner, "ai-engineer");
        return learner;
    }

    private static async Task SelectAsync(Learner learner, string profileKey)
    {
        var response = await ApiClient.SendAsync(
            learner.Client, HttpMethod.Put, "/api/v1/career-profile-selections", learner.Token,
            new { profileKeys = new[] { profileKey }, primaryProfileKey = profileKey });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static Task<HttpResponseMessage> PostAsync(Learner learner, object body) =>
        ApiClient.SendAsync(learner.Client, HttpMethod.Post, BasePath, learner.Token, body);

    private static Task<HttpResponseMessage> PutAsync(Learner learner, Guid id, object body) =>
        ApiClient.SendAsync(learner.Client, HttpMethod.Put, $"{BasePath}/{id}", learner.Token, body);

    private static async Task<Guid> CreateAsync(Learner learner, object body)
    {
        var response = await PostAsync(learner, body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ApiClient.ReadJson(response)).GetProperty("id").GetGuid();
    }

    private static async Task<List<JsonElement>> ListAsync(Learner learner)
    {
        var response = await learner.Client.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return [.. (await ApiClient.ReadJson(response)).EnumerateArray()];
    }

    private static async Task AssertInvalidAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await ApiClient.ReadJson(response)).GetProperty("errors");
        Assert.Equal([field], errors.EnumerateObject().Select(property => property.Name));
    }

    private async Task<Guid> SeedJobAsync(Guid userId, string title, string status = "active")
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        var job = new JobDescription
        {
            Id = Guid.NewGuid(),
            Title = title,
            Status = status,
            CreatedAt = Now,
            UpdatedAt = Now,
        };
        db.JobDescriptions.Add(job);
        await db.SaveChangesAsync(Ct);
        return job.Id;
    }

    private async Task<int> CountAsync(Guid userId)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        return await db.Set<JobInterview>().CountAsync(Ct);
    }
}
