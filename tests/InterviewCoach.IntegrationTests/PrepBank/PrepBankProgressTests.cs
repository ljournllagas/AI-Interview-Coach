using System.Net;
using System.Text;
using System.Text.Json;
using InterviewCoach.Domain.PrepBank;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Drills;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace InterviewCoach.IntegrationTests.PrepBank;

[Collection("api-progress")]
public sealed class PrepBankProgressTests(ApiFactory factory) : IAsyncLifetime
{
    private const string BasePath = "/api/v1/prep-bank-progress";
    private const string Dotnet = "dotnet-backend-engineer";
    private const string Ai = "ai-engineer";
    private const string Item1 = "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1";
    private const string Item2 = "dotnet-backend-engineer:dotnet.memory-gc:junior:1";
    private const string AiItem = "ai-engineer:ai.llm-mechanics:junior:1";

    private static readonly DateTimeOffset Base = new(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM prep_bank_progress;", Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM prep_bank_progress;", Ct);
    }

    [Fact]
    public async Task Get_empty_put_creates_full_replacement_clears_and_lists_ordered_rows()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("prep-progress");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var item1Path = $"{BasePath}/{Dotnet}/{Uri.EscapeDataString(Item1)}";

        var empty = await client.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
        Assert.Equal(0, (await ApiClient.ReadJson(empty)).GetArrayLength());

        var created = await PutJsonAsync(
            client,
            item1Path,
            token,
            new { rating = " needs-practice ", answerDraft = "  first draft  ", saved = true });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var createdView = await ApiClient.ReadJson(created);
        Assert.Equal(Dotnet, createdView.GetProperty("profileKey").GetString());
        Assert.Equal(3, createdView.GetProperty("profileVersion").GetInt32());
        Assert.Equal(Item1, createdView.GetProperty("questionId").GetString());
        Assert.Equal("dotnet.csharp-type-system", createdView.GetProperty("competencyKey").GetString());
        Assert.Equal("needs-practice", createdView.GetProperty("rating").GetString());
        Assert.Equal("first draft", createdView.GetProperty("answerDraft").GetString());
        Assert.True(createdView.GetProperty("saved").GetBoolean());
        Assert.Equal(Base, createdView.GetProperty("updatedAt").GetDateTimeOffset());

        var createdId = await WithUserDbAsync(userId, async db =>
        {
            var row = await db.PrepBankProgress.SingleAsync(Ct);
            Assert.Equal(3, row.ProfileVersion);
            Assert.Equal("dotnet.csharp-type-system", row.CompetencyKey);
            Assert.Equal(PrepBankRatings.NeedsPractice, row.Rating);
            Assert.Equal("first draft", row.AnswerDraft);
            Assert.True(row.Saved);
            Assert.Equal(Base, row.CreatedAt);
            Assert.Equal(Base, row.UpdatedAt);
            Assert.Equal(Base, row.RatedAt);
            return row.Id;
        });

        clock.Now = Base.AddMinutes(5);
        var edited = await PutJsonAsync(
            client,
            item1Path,
            token,
            new { rating = "needs-practice", answerDraft = "edited draft", saved = false });
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        var editedView = await ApiClient.ReadJson(edited);
        Assert.Equal("edited draft", editedView.GetProperty("answerDraft").GetString());
        Assert.False(editedView.GetProperty("saved").GetBoolean());
        Assert.Equal(clock.Now, editedView.GetProperty("updatedAt").GetDateTimeOffset());
        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.PrepBankProgress.SingleAsync(Ct);
            Assert.Equal(createdId, row.Id);
            Assert.Equal(Base, row.CreatedAt);
            Assert.Equal(clock.Now, row.UpdatedAt);
            Assert.Equal(Base, row.RatedAt);
            return true;
        });

        clock.Now = Base.AddMinutes(10);
        var draftCleared = await PutJsonAsync(
            client,
            item1Path,
            token,
            new { rating = "needs-practice", answerDraft = "   ", saved = true });
        Assert.Equal(HttpStatusCode.OK, draftCleared.StatusCode);
        var draftClearedView = await ApiClient.ReadJson(draftCleared);
        Assert.Equal(JsonValueKind.Null, draftClearedView.GetProperty("answerDraft").ValueKind);
        Assert.Equal("needs-practice", draftClearedView.GetProperty("rating").GetString());
        Assert.True(draftClearedView.GetProperty("saved").GetBoolean());
        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.PrepBankProgress.SingleAsync(Ct);
            Assert.Null(row.AnswerDraft);
            Assert.Equal(Base, row.RatedAt);
            return true;
        });

        clock.Now = Base.AddMinutes(15);
        var ratingCleared = await PutJsonAsync(
            client,
            item1Path,
            token,
            new { rating = (string?)null, answerDraft = "keep this", saved = true });
        Assert.Equal(HttpStatusCode.OK, ratingCleared.StatusCode);
        var ratingClearedView = await ApiClient.ReadJson(ratingCleared);
        Assert.Equal(JsonValueKind.Null, ratingClearedView.GetProperty("rating").ValueKind);
        Assert.Equal("keep this", ratingClearedView.GetProperty("answerDraft").GetString());
        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.PrepBankProgress.SingleAsync(Ct);
            Assert.Null(row.Rating);
            Assert.Null(row.RatedAt);
            Assert.Equal("keep this", row.AnswerDraft);
            Assert.True(row.Saved);
            return true;
        });

        clock.Now = Base.AddMinutes(20);
        var allCleared = await PutJsonAsync(
            client,
            item1Path,
            token,
            new { rating = (string?)null, answerDraft = (string?)null, saved = false });
        Assert.Equal(HttpStatusCode.OK, allCleared.StatusCode);
        var allClearedView = await ApiClient.ReadJson(allCleared);
        Assert.Equal(JsonValueKind.Null, allClearedView.GetProperty("rating").ValueKind);
        Assert.Equal(JsonValueKind.Null, allClearedView.GetProperty("answerDraft").ValueKind);
        Assert.False(allClearedView.GetProperty("saved").GetBoolean());
        Assert.Equal(clock.Now, allClearedView.GetProperty("updatedAt").GetDateTimeOffset());

        Assert.Equal(
            HttpStatusCode.OK,
            (await PutJsonAsync(
                client,
                $"{BasePath}/{Dotnet}/{Uri.EscapeDataString(Item2)}",
                token,
                new { rating = (string?)null, answerDraft = (string?)null, saved = false })).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await PutJsonAsync(
                client,
                $"{BasePath}/{Ai}/{Uri.EscapeDataString(AiItem)}",
                token,
                new { rating = "got-it", answerDraft = "ai draft", saved = true })).StatusCode);
        await WithUserDbAsync(userId, async db =>
        {
            db.PrepBankProgress.Add(new PrepBankProgress
            {
                Id = Guid.NewGuid(),
                ProfileKey = Dotnet,
                ProfileVersion = 3,
                QuestionId = "dotnet-backend-engineer:old-question:junior:1",
                CompetencyKey = "dotnet.old",
                Rating = null,
                AnswerDraft = null,
                Saved = false,
                RatedAt = null,
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var list = await ApiClient.ReadJson(await client.GetAsync(BasePath, Ct));
        Assert.Equal(
            [
                AiItem,
                Item1,
                Item2,
                "dotnet-backend-engineer:old-question:junior:1",
            ],
            list.EnumerateArray().Select(row => row.GetProperty("questionId").GetString()).ToList());
        var stale = list.EnumerateArray().Last();
        Assert.Equal(Dotnet, stale.GetProperty("profileKey").GetString());
        Assert.Equal("dotnet.old", stale.GetProperty("competencyKey").GetString());
        Assert.Equal(JsonValueKind.Null, stale.GetProperty("rating").ValueKind);
        Assert.Equal(JsonValueKind.Null, stale.GetProperty("answerDraft").ValueKind);
        Assert.False(stale.GetProperty("saved").GetBoolean());
    }

    [Fact]
    public async Task Rated_at_moves_only_on_new_or_changed_non_null_rating()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("prep-rated");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var path = $"{BasePath}/{Dotnet}/{Uri.EscapeDataString(Item1)}";

        Assert.Equal(
            HttpStatusCode.OK,
            (await PutJsonAsync(client, path, token, new { rating = "needs-practice", answerDraft = (string?)null, saved = false })).StatusCode);
        Assert.Equal(Base, await RatedAtAsync(userId));

        clock.Now = Base.AddHours(1);
        Assert.Equal(
            HttpStatusCode.OK,
            (await PutJsonAsync(client, path, token, new { rating = "needs-practice", answerDraft = "draft edit", saved = false })).StatusCode);
        Assert.Equal(Base, await RatedAtAsync(userId));
        Assert.Equal(clock.Now, await UpdatedAtAsync(userId));

        clock.Now = Base.AddHours(2);
        Assert.Equal(
            HttpStatusCode.OK,
            (await PutJsonAsync(client, path, token, new { rating = "needs-practice", answerDraft = "draft edit", saved = true })).StatusCode);
        Assert.Equal(Base, await RatedAtAsync(userId));

        clock.Now = Base.AddHours(3);
        Assert.Equal(
            HttpStatusCode.OK,
            (await PutJsonAsync(client, path, token, new { rating = "got-it", answerDraft = "draft edit", saved = true })).StatusCode);
        Assert.Equal(clock.Now, await RatedAtAsync(userId));

        clock.Now = Base.AddHours(4);
        Assert.Equal(
            HttpStatusCode.OK,
            (await PutJsonAsync(client, path, token, new { rating = "got-it", answerDraft = "another edit", saved = false })).StatusCode);
        Assert.Equal(Base.AddHours(3), await RatedAtAsync(userId));
        Assert.Equal(clock.Now, await UpdatedAtAsync(userId));

        clock.Now = Base.AddHours(5);
        Assert.Equal(
            HttpStatusCode.OK,
            (await PutJsonAsync(client, path, token, new { rating = (string?)null, answerDraft = "another edit", saved = false })).StatusCode);
        Assert.Null(await RatedAtAsync(userId));

        clock.Now = Base.AddHours(6);
        Assert.Equal(
            HttpStatusCode.OK,
            (await PutJsonAsync(client, path, token, new { rating = "got-it", answerDraft = "another edit", saved = false })).StatusCode);
        Assert.Equal(clock.Now, await RatedAtAsync(userId));
    }

    [Fact]
    public async Task Put_validation_order_body_errors_null_body_and_framework_errors()
    {
        using var host = factory.WithConfig();
        var email = UniqueEmail("prep-validate");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var item1Path = $"{BasePath}/{Dotnet}/{Uri.EscapeDataString(Item1)}";
        var validBody = new { rating = "got-it", answerDraft = "draft", saved = true };

        await AssertProblemAsync(
            await PutJsonAsync(client, $"{BasePath}/unknown-profile/{Uri.EscapeDataString(Item1)}", token, validBody),
            HttpStatusCode.NotFound,
            "CAREER_PROFILE_NOT_FOUND",
            "Career Profile not found.");

        await using (var db = factory.CreateDbContext())
        {
            var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == Ai, Ct);
            profile.LifecycleStatus = "retired";
            await db.SaveChangesAsync(Ct);
        }

        try
        {
            await AssertProblemAsync(
                await PutJsonAsync(client, $"{BasePath}/{Ai}/{Uri.EscapeDataString(AiItem)}", token, validBody),
                HttpStatusCode.NotFound,
                "CAREER_PROFILE_NOT_FOUND",
                "Career Profile not found.");
        }
        finally
        {
            await using var db = factory.CreateDbContext();
            var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == Ai, Ct);
            profile.LifecycleStatus = "active";
            await db.SaveChangesAsync(Ct);
        }

        await AssertValidationErrorsAsync(
            await PutJsonAsync(
                client,
                $"{BasePath}/{Dotnet}/{Uri.EscapeDataString("dotnet-backend-engineer:dotnet.missing:junior:1")}",
                token,
                new { rating = "bad", answerDraft = new string('a', 2001) }),
            ("questionId", "Choose an interview prep question."));
        await AssertValidationErrorsAsync(
            await PutJsonAsync(
                client,
                $"{BasePath}/{Dotnet}/{Uri.EscapeDataString(AiItem)}",
                token,
                validBody),
            ("questionId", "Choose an interview prep question."));
        await AssertValidationErrorsAsync(
            await PutJsonAsync(client, item1Path, token, new { rating = "Got-it", answerDraft = "draft", saved = true }),
            ("rating", "Choose a rating."));
        await AssertValidationErrorsAsync(
            await PutJsonAsync(client, item1Path, token, new { rating = "got-it", answerDraft = new string('a', 2001), saved = true }),
            ("answerDraft", "Keep your draft answer to 2000 characters or fewer."));
        await AssertValidationErrorsAsync(
            await PutJsonAsync(client, item1Path, token, new { rating = "got-it", answerDraft = "draft" }),
            ("saved", "Choose whether to save this question."));
        await AssertValidationErrorsAsync(
            await PutJsonAsync(client, item1Path, token, new { rating = "bad", answerDraft = new string('a', 2001), saved = (bool?)null }),
            ("rating", "Choose a rating."),
            ("answerDraft", "Keep your draft answer to 2000 characters or fewer."),
            ("saved", "Choose whether to save this question."));

        var nullBody = await PutRawAsync(client, item1Path, token, new StringContent("null", Encoding.UTF8, "application/json"));
        await AssertValidationErrorsAsync(nullBody, ("saved", "Choose whether to save this question."));

        var malformed = await PutRawAsync(client, item1Path, token, new StringContent("{not-json", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        var empty = await PutRawAsync(client, item1Path, token, new StringContent("", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        var nonString = await PutRawAsync(
            client,
            item1Path,
            token,
            new StringContent("{\"rating\": 5, \"answerDraft\": null, \"saved\": true}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, nonString.StatusCode);
        var nonBool = await PutRawAsync(
            client,
            item1Path,
            token,
            new StringContent("{\"rating\": null, \"answerDraft\": null, \"saved\": \"yes\"}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, nonBool.StatusCode);

        var list = await ApiClient.ReadJson(await client.GetAsync(BasePath, Ct));
        Assert.Equal(0, list.GetArrayLength());

        var atLimit = new string('b', 2000);
        var accepted = await PutJsonAsync(client, item1Path, token, new { rating = "got-it", answerDraft = $"  {atLimit}  ", saved = true });
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal(atLimit, (await ApiClient.ReadJson(accepted)).GetProperty("answerDraft").GetString());
    }

    [Fact]
    public async Task Concurrent_duplicate_puts_both_return_ok_and_leave_one_row()
    {
        using var host = factory.WithConfig();
        var email = UniqueEmail("prep-race");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var path = $"{BasePath}/{Dotnet}/{Uri.EscapeDataString(Item1)}";

        var responses = await Task.WhenAll(
            ApiClient.SendAsync(client, HttpMethod.Put, path, token, new { rating = "needs-practice", answerDraft = "draft", saved = true }),
            ApiClient.SendAsync(client, HttpMethod.Put, path, token, new { rating = "got-it", answerDraft = "draft", saved = true }));
        foreach (var response in responses)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var view = await ApiClient.ReadJson(response);
            Assert.Equal(3, view.GetProperty("profileVersion").GetInt32());
            Assert.Equal("dotnet.csharp-type-system", view.GetProperty("competencyKey").GetString());
        }

        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.PrepBankProgress.SingleAsync(Ct);
            Assert.Equal(Item1, row.QuestionId);
            Assert.Contains(row.Rating, new[] { "needs-practice", "got-it" });
            Assert.NotNull(row.RatedAt);
            return true;
        });
    }

    [Fact]
    public async Task Users_are_isolated_no_delete_route_and_auth_antiforgery_onboarding_gates()
    {
        using var host = factory.WithConfig();
        using var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        var item1Path = $"{BasePath}/{Dotnet}/{Uri.EscapeDataString(Item1)}";
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(BasePath, Ct)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await ApiClient.SendAsync(
                anonymous, HttpMethod.Put, item1Path, null, new { rating = "got-it", answerDraft = "draft", saved = true })).StatusCode);

        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: UniqueEmail("prep-iso-a"));
        var (clientB, tokenB) = await ApiClient.SignedInAsync(host, email: UniqueEmail("prep-iso-b"));
        Assert.Equal(
            HttpStatusCode.OK,
            (await PutJsonAsync(clientA, item1Path, tokenA, new { rating = "needs-practice", answerDraft = "secret A", saved = true })).StatusCode);
        Assert.Equal(0, (await ApiClient.ReadJson(await clientB.GetAsync(BasePath, Ct))).GetArrayLength());
        Assert.Equal(
            HttpStatusCode.OK,
            (await PutJsonAsync(clientB, item1Path, tokenB, new { rating = "got-it", answerDraft = "B draft", saved = false })).StatusCode);
        var listA = await ApiClient.ReadJson(await clientA.GetAsync(BasePath, Ct));
        var listB = await ApiClient.ReadJson(await clientB.GetAsync(BasePath, Ct));
        Assert.Equal("needs-practice", listA[0].GetProperty("rating").GetString());
        Assert.Equal("secret A", listA[0].GetProperty("answerDraft").GetString());
        Assert.Equal("got-it", listB[0].GetProperty("rating").GetString());
        Assert.Equal("B draft", listB[0].GetProperty("answerDraft").GetString());

        var noToken = await PutRawAsync(
            clientA,
            item1Path,
            null,
            new StringContent("{\"rating\":\"got-it\",\"answerDraft\":null,\"saved\":true}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);
        var badToken = await PutRawAsync(
            clientA,
            item1Path,
            "invalid-token",
            new StringContent("{\"rating\":\"got-it\",\"answerDraft\":null,\"saved\":true}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, badToken.StatusCode);

        var delete = await ApiClient.SendAsync(clientA, HttpMethod.Delete, item1Path, tokenA, null);
        Assert.Contains(delete.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });

        var (onboardingClient, onboardingToken) = await ApiClient.SignedInAsync(
            host,
            email: UniqueEmail("prep-onboarding"),
            completeOnboarding: false);
        var blockedGet = await onboardingClient.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, blockedGet.StatusCode);
        Assert.Equal("ONBOARDING_REQUIRED", (await ApiClient.ReadJson(blockedGet)).GetProperty("code").GetString());
        var blockedPut = await PutJsonAsync(
            onboardingClient,
            item1Path,
            onboardingToken,
            new { rating = "got-it", answerDraft = "draft", saved = true });
        Assert.Equal(HttpStatusCode.Forbidden, blockedPut.StatusCode);
        Assert.Equal("ONBOARDING_REQUIRED", (await ApiClient.ReadJson(blockedPut)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Put_writes_no_other_tables_and_draft_never_appears_in_logs()
    {
        var logs = new CapturingLoggerProvider();
        using var host = factory.WithConfig().WithWebHostBuilder(builder =>
            builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        var email = UniqueEmail("prep-isolated");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var draftMarker = $"private-draft-marker-{Guid.NewGuid():N}";

        var before = await SnapshotAsync(userId);
        var response = await PutJsonAsync(
            client,
            $"{BasePath}/{Dotnet}/{Uri.EscapeDataString(Item1)}",
            token,
            new { rating = "needs-practice", answerDraft = draftMarker, saved = true });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var after = await SnapshotAsync(userId);

        Assert.Equal(before with { PrepBankProgress = 1 }, after);
        Assert.DoesNotContain(logs.Messages, message => message.Contains(draftMarker, StringComparison.Ordinal));
        var listText = await (await client.GetAsync(BasePath, Ct)).Content.ReadAsStringAsync(Ct);
        Assert.Contains(draftMarker, listText, StringComparison.Ordinal);
        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.PrepBankProgress.SingleAsync(Ct);
            Assert.Equal(draftMarker, row.AnswerDraft);
            var settings = await db.AppSettings.SingleAsync(Ct);
            Assert.Null(settings.AiConsentAt);
            Assert.Null(settings.AiConsentVersion);
            return true;
        });
    }

    [Fact]
    public async Task Export_delete_all_and_account_deletion_cover_own_progress()
    {
        using var host = factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage());
        var emailA = UniqueEmail("prep-lifecycle-a");
        var emailB = UniqueEmail("prep-lifecycle-b");
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: emailA);
        var (clientB, tokenB) = await ApiClient.SignedInAsync(host, email: emailB);
        var userIdA = await UserIdAsync(emailA);
        var userIdB = await UserIdAsync(emailB);
        var item1Path = $"{BasePath}/{Dotnet}/{Uri.EscapeDataString(Item1)}";
        var aiPath = $"{BasePath}/{Ai}/{Uri.EscapeDataString(AiItem)}";

        Assert.Equal(
            HttpStatusCode.OK,
            (await PutJsonAsync(clientA, item1Path, tokenA, new { rating = "needs-practice", answerDraft = "A draft one", saved = true })).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await PutJsonAsync(clientA, aiPath, tokenA, new { rating = "got-it", answerDraft = "A draft AI", saved = false })).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await PutJsonAsync(clientB, item1Path, tokenB, new { rating = "got-it", answerDraft = "B draft one", saved = false })).StatusCode);

        var exportA = await clientA.GetAsync("/api/v1/account/export", Ct);
        Assert.Equal(HttpStatusCode.OK, exportA.StatusCode);
        var exportAText = await exportA.Content.ReadAsStringAsync(Ct);
        var drillIndex = exportAText.IndexOf("\"interviewDrillProgress\"", StringComparison.Ordinal);
        var prepIndex = exportAText.IndexOf("\"prepBankProgress\"", StringComparison.Ordinal);
        var completionsIndex = exportAText.IndexOf("\"reviewCompletions\"", StringComparison.Ordinal);
        var ledgerIndex = exportAText.IndexOf("\"usageLedger\"", StringComparison.Ordinal);
        Assert.True(drillIndex >= 0 && prepIndex > drillIndex && completionsIndex > prepIndex && ledgerIndex > completionsIndex);
        var prepRowsA = JsonDocument.Parse(exportAText).RootElement
            .GetProperty("prepBankProgress").EnumerateArray().ToList();
        Assert.Equal(2, prepRowsA.Count);
        Assert.Equal(AiItem, prepRowsA[0].GetProperty("questionId").GetString());
        Assert.Equal("A draft AI", prepRowsA[0].GetProperty("answerDraft").GetString());
        Assert.Equal(Item1, prepRowsA[1].GetProperty("questionId").GetString());
        Assert.Equal("A draft one", prepRowsA[1].GetProperty("answerDraft").GetString());
        Assert.Equal("needs-practice", prepRowsA[1].GetProperty("rating").GetString());
        Assert.True(prepRowsA[1].GetProperty("saved").GetBoolean());
        Assert.DoesNotContain("B draft one", exportAText, StringComparison.Ordinal);

        var exportB = await clientB.GetAsync("/api/v1/account/export", Ct);
        var exportBText = await exportB.Content.ReadAsStringAsync(Ct);
        var prepRowsB = JsonDocument.Parse(exportBText).RootElement
            .GetProperty("prepBankProgress").EnumerateArray().ToList();
        var prepRowB = Assert.Single(prepRowsB);
        Assert.Equal("B draft one", prepRowB.GetProperty("answerDraft").GetString());
        Assert.DoesNotContain("A draft", exportBText, StringComparison.Ordinal);

        var deleteAll = await ApiClient.SendAsync(clientA, HttpMethod.Delete, "/api/v1/data", tokenA, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, deleteAll.StatusCode);
        await WithUserDbAsync(userIdA, async db =>
        {
            Assert.Equal(0, await db.PrepBankProgress.CountAsync(Ct));
            return true;
        });
        await WithUserDbAsync(userIdB, async db =>
        {
            Assert.Equal(1, await db.PrepBankProgress.CountAsync(Ct));
            return true;
        });

        var deleteAccount = await ApiClient.SendAsync(clientB, HttpMethod.Delete, "/api/v1/account", tokenB, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, deleteAccount.StatusCode);
        await WithUserDbAsync(userIdB, async db =>
        {
            Assert.Equal(0, await db.PrepBankProgress.CountAsync(Ct));
            return true;
        });
        await WithUserDbAsync(userIdA, async db =>
        {
            Assert.Equal(0, await db.PrepBankProgress.CountAsync(Ct));
            return true;
        });
    }

    private sealed record TableCounts(
        int SkillAssessments,
        int LearningPlanItems,
        int InterviewDrillProgress,
        int PrepBankProgress,
        int ReviewCompletions,
        int StudyWorkspaces,
        int StudyLessons,
        int StudyQuizAttempts,
        int Interviews,
        int AiUsageLedger,
        int AppSettings);

    private async Task<TableCounts> SnapshotAsync(Guid userId) =>
        await WithUserDbAsync(userId, async db => new TableCounts(
            await db.SkillAssessments.CountAsync(Ct),
            await db.LearningPlanItems.CountAsync(Ct),
            await db.InterviewDrillProgress.CountAsync(Ct),
            await db.PrepBankProgress.CountAsync(Ct),
            await db.ReviewCompletions.CountAsync(Ct),
            await db.StudyWorkspaces.CountAsync(Ct),
            await db.StudyLessons.CountAsync(Ct),
            await db.StudyQuizAttempts.CountAsync(Ct),
            await db.Interviews.CountAsync(Ct),
            await db.AiUsageLedger.CountAsync(Ct),
            await db.AppSettings.CountAsync(Ct)));

    private async Task<DateTimeOffset?> RatedAtAsync(Guid userId) =>
        await WithUserDbAsync(userId, async db =>
            (await db.PrepBankProgress.AsNoTracking().SingleAsync(Ct)).RatedAt);

    private async Task<DateTimeOffset> UpdatedAtAsync(Guid userId) =>
        await WithUserDbAsync(userId, async db =>
            (await db.PrepBankProgress.AsNoTracking().SingleAsync(Ct)).UpdatedAt);

    private static string UniqueEmail(string prefix) => $"{prefix}-{Guid.NewGuid():N}@example.test";

    private WebApplicationFactory<Program> HostWithClock(TimeProvider clock) =>
        factory.WithConfig().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton(clock)));

    private async Task<Guid> UserIdAsync(string email)
    {
        await using var db = factory.CreateDbContext();
        return await db.Users
            .Where(row => row.Email == email)
            .Select(row => row.Id)
            .SingleAsync(Ct);
    }

    private async Task<T> WithUserDbAsync<T>(Guid userId, Func<AppDbContext, Task<T>> action)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        return await action(db);
    }

    private static async Task<HttpResponseMessage> PutJsonAsync(
        HttpClient client,
        string path,
        string? token,
        object body) =>
        await ApiClient.SendAsync(client, HttpMethod.Put, path, token, body);

    private static async Task<HttpResponseMessage> PutRawAsync(
        HttpClient client,
        string path,
        string? token,
        HttpContent content)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, path) { Content = content };
        if (token is not null)
        {
            request.Headers.Add("X-CSRF-TOKEN", token);
        }

        return await client.SendAsync(request, Ct);
    }

    private static async Task AssertValidationErrorsAsync(
        HttpResponseMessage response,
        params (string Field, string Message)[] expected)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        var errors = body.GetProperty("errors");
        var fields = errors.EnumerateObject()
            .Select(property => property.Name)
            .Order(StringComparer.Ordinal)
            .ToList();
        Assert.Equal(
            expected.Select(item => item.Field).Order(StringComparer.Ordinal).ToList(),
            fields);
        foreach (var (field, message) in expected)
        {
            Assert.Equal(message, errors.GetProperty(field).EnumerateArray().Single().GetString());
        }
    }

    private static async Task AssertProblemAsync(
        HttpResponseMessage response,
        HttpStatusCode status,
        string code,
        string detail)
    {
        Assert.Equal(status, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal(code, body.GetProperty("code").GetString());
        Assert.Equal(detail, body.GetProperty("detail").GetString());
    }
}
