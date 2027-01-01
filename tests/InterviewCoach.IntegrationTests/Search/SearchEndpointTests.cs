using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Search;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.Study;
using InterviewCoach.Infrastructure.Drills;
using InterviewCoach.Infrastructure.Glossary;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.PrepBank;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace InterviewCoach.IntegrationTests.Search;

[Collection("api-study")]
public sealed class SearchEndpointTests(ApiFactory factory)
{
    private const string CurrentConsent = "2026-12-24-leaderboards";

    private static readonly string[] ItemKeys =
    [
        "id",
        "type",
        "title",
        "snippet",
        "profileKey",
        "profileDisplayName",
        "competencyKey",
        "competencyDisplayName",
        "level",
        "difficulty",
        "language",
        "deepLink",
    ];

    private static readonly string[] SearchTables =
    [
        "career_profiles",
        "career_profile_versions",
        "profile_competencies",
        "career_competencies",
        "study_workspaces",
        "study_lessons",
        "study_resources",
        "study_learning_records",
        "study_reference_docs",
        "interviews",
        "interview_reports",
    ];

    private static readonly string[] MetadataTables =
    [
        "career_profiles",
        "career_profile_versions",
        "profile_competencies",
        "career_competencies",
    ];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Endpoint_requires_auth_and_completed_onboarding()
    {
        using var host = factory.WithConfig();
        using (var anonymous = host.CreateClient())
        {
            var denied = await anonymous.GetAsync("/api/v1/search?q=async", Ct);
            Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        }

        var (client, _) = await ApiClient.SignedInAsync(
            host,
            email: UniqueEmail("search-onboarding"),
            completeOnboarding: false);
        var blocked = await client.GetAsync("/api/v1/search?q=async", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        var problem = await ApiClient.ReadJson(blocked);
        Assert.Equal("ONBOARDING_REQUIRED", problem.GetProperty("code").GetString());
        Assert.Equal("profile", problem.GetProperty("currentStep").GetString());
    }

    [Fact]
    public async Task Limited_mode_and_outdated_consent_users_can_search()
    {
        using var host = factory.WithConfig();
        var limitedEmail = UniqueEmail("search-limited");
        var (limitedClient, _) = await ApiClient.SignedInAsync(host, email: limitedEmail);
        var limited = await limitedClient.GetAsync("/api/v1/search?q=async", Ct);
        Assert.Equal(HttpStatusCode.OK, limited.StatusCode);

        var outdatedEmail = UniqueEmail("search-outdated");
        var (outdatedClient, _) = await ApiClient.SignedInAsync(host, email: outdatedEmail);
        var userId = await UserIdAsync(outdatedEmail);
        DateTimeOffset? originalAt;
        string? originalVersion;
        DateTimeOffset? originalWithdrawn;
        using (ApiFactory.UserScope(userId))
        await using (var db = factory.CreateDbContextForUser(userId))
        {
            var settings = await db.AppSettings.SingleAsync(Ct);
            originalAt = settings.AiConsentAt;
            originalVersion = settings.AiConsentVersion;
            originalWithdrawn = settings.AiConsentWithdrawnAt;
            settings.AiConsentAt = DateTimeOffset.UtcNow;
            settings.AiConsentVersion = "2026-12-19-user-keys";
            settings.AiConsentWithdrawnAt = null;
            await db.SaveChangesAsync(Ct);
        }

        try
        {
            var outdated = await outdatedClient.GetAsync("/api/v1/search?q=async", Ct);
            Assert.Equal(HttpStatusCode.OK, outdated.StatusCode);
        }
        finally
        {
            using (ApiFactory.UserScope(userId))
            await using (var db = factory.CreateDbContextForUser(userId))
            {
                var settings = await db.AppSettings.SingleAsync(Ct);
                settings.AiConsentAt = originalAt;
                settings.AiConsentVersion = originalVersion;
                settings.AiConsentWithdrawnAt = originalWithdrawn;
                await db.SaveChangesAsync(Ct);
            }
        }
    }

    [Fact]
    public async Task Validation_rejects_unknown_and_invalid_query_parameters()
    {
        using var host = factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("search-validation"));

        var mixed = await SearchAsync(client, "?q=x&Q=y");
        Assert.Equal(HttpStatusCode.BadRequest, mixed.Response.StatusCode);
        var mixedErrors = mixed.Body.GetProperty("errors");
        Assert.Equal("Unknown query parameter.", mixedErrors.GetProperty("Q")[0].GetString());
        Assert.False(mixedErrors.TryGetProperty("q", out _));

        var repeatedUnknown = await SearchAsync(client, "?q=x&Foo=1&Foo=2");
        Assert.Equal(HttpStatusCode.BadRequest, repeatedUnknown.Response.StatusCode);
        var repeatedErrors = repeatedUnknown.Body.GetProperty("errors");
        var repeatedProperty = Assert.Single(repeatedErrors.EnumerateObject());
        Assert.Equal("Foo", repeatedProperty.Name);
        Assert.Equal("Unknown query parameter.", repeatedProperty.Value[0].GetString());

        var encodedUnknown = await SearchAsync(client, "?q=x&Q=1&%51=2");
        Assert.Equal(HttpStatusCode.BadRequest, encodedUnknown.Response.StatusCode);
        var encodedErrors = encodedUnknown.Body.GetProperty("errors");
        var encodedProperty = Assert.Single(encodedErrors.EnumerateObject());
        Assert.Equal("Q", encodedProperty.Name);
        Assert.Equal("Unknown query parameter.", encodedProperty.Value[0].GetString());

        var upperOnly = await SearchAsync(client, "?Q=x");
        Assert.Equal(HttpStatusCode.BadRequest, upperOnly.Response.StatusCode);
        var upperErrors = upperOnly.Body.GetProperty("errors");
        Assert.Equal("Unknown query parameter.", upperErrors.GetProperty("Q")[0].GetString());
        Assert.Equal("Enter a search term.", upperErrors.GetProperty("q")[0].GetString());

        var encodedQ = await SearchAsync(client, "?%71=async&type=drill");
        Assert.Equal(HttpStatusCode.OK, encodedQ.Response.StatusCode);

        var invalid = await SearchAsync(
            client,
            "?q=x&type=Prep_Question&profile=unknown&level=easy&limit=0&offset=201");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.Response.StatusCode);
        var errors = invalid.Body.GetProperty("errors");
        Assert.Equal("Choose a content type.", errors.GetProperty("type")[0].GetString());
        Assert.Equal("Choose a career profile.", errors.GetProperty("profile")[0].GetString());
        Assert.Equal("Choose a level.", errors.GetProperty("level")[0].GetString());
        Assert.Equal("Choose a limit from 1 to 50.", errors.GetProperty("limit")[0].GetString());
        Assert.Equal("Choose an offset from 0 to 200.", errors.GetProperty("offset")[0].GetString());

        foreach (var raw in new[] { "?q=", "?q=+++", "?q=%00", "?q=a%0Ab", "?q=a%E2%80%AEb", "?q=a%E2%80%8Bb" })
        {
            var blankOrControl = await SearchAsync(client, raw);
            Assert.Equal(HttpStatusCode.BadRequest, blankOrControl.Response.StatusCode);
            Assert.Equal(
                "Enter a search term.",
                blankOrControl.Body.GetProperty("errors").GetProperty("q")[0].GetString());
        }

        var hundred = string.Concat(Enumerable.Repeat("😀", 100));
        var accepted = await SearchAsync(client, $"?q={Uri.EscapeDataString(hundred)}&type=drill");
        Assert.Equal(HttpStatusCode.OK, accepted.Response.StatusCode);

        var tooLong = string.Concat(Enumerable.Repeat("😀", 101));
        var rejected = await SearchAsync(client, $"?q={Uri.EscapeDataString(tooLong)}");
        Assert.Equal(HttpStatusCode.BadRequest, rejected.Response.StatusCode);
        Assert.Equal(
            "Keep your search to 100 characters or fewer.",
            rejected.Body.GetProperty("errors").GetProperty("q")[0].GetString());
    }

    [Fact]
    public async Task Invalid_requests_run_no_search_queries_and_metadata_only_for_concrete_profile()
    {
        var logs = new CapturingLoggerProvider();
        using var host = factory.WithConfig().WithWebHostBuilder(builder =>
            builder.ConfigureLogging(logging =>
            {
                logging.SetMinimumLevel(LogLevel.Information);
                logging.AddProvider(logs);
            }));
        var (client, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("search-queries"));

        logs.Messages.Clear();
        var invalid = await client.GetAsync("/api/v1/search?q=", Ct);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var basicCommands = CommandMessages(logs);
        Assert.DoesNotContain(basicCommands, message => ContainsAny(message, SearchTables));

        logs.Messages.Clear();
        var invalidProfile = await client.GetAsync("/api/v1/search?q=async&profile=unknown-profile", Ct);
        Assert.Equal(HttpStatusCode.BadRequest, invalidProfile.StatusCode);
        var profileErrors = (await ApiClient.ReadJson(invalidProfile)).GetProperty("errors");
        Assert.Equal("Choose a career profile.", profileErrors.GetProperty("profile")[0].GetString());
        var metadataCommands = CommandMessages(logs)
            .Where(message => !message.Contains("users", StringComparison.OrdinalIgnoreCase))
            .ToList();
        Assert.NotEmpty(metadataCommands);
        Assert.All(metadataCommands, message =>
        {
            Assert.Contains(MetadataTables, table => message.Contains(table, StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(message, "study_", StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(message, "interview", StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    public async Task Concrete_profile_must_be_current_published()
    {
        using var host = factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("search-profile-toggle"));
        var ok = await SearchAsync(client, "?q=async&profile=dotnet-backend-engineer&type=drill");
        Assert.Equal(HttpStatusCode.OK, ok.Response.StatusCode);

        await using (var db = factory.CreateDbContext())
        {
            var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == "dotnet-backend-engineer", Ct);
            var version = await db.CareerProfileVersions.SingleAsync(
                row => row.CareerProfileId == profile.Id && row.VersionNumber == profile.CurrentVersionNumber,
                Ct);
            var originalStatus = version.Status;
            try
            {
                version.Status = "retired";
                await db.SaveChangesAsync(Ct);

                var rejected = await SearchAsync(client, "?q=async&profile=dotnet-backend-engineer");
                Assert.Equal(HttpStatusCode.BadRequest, rejected.Response.StatusCode);
                Assert.Equal(
                    "Choose a career profile.",
                    rejected.Body.GetProperty("errors").GetProperty("profile")[0].GetString());
            }
            finally
            {
                version.Status = originalStatus;
                await db.SaveChangesAsync(Ct);
            }
        }

        var restored = await SearchAsync(client, "?q=async&profile=dotnet-backend-engineer&type=drill");
        Assert.Equal(HttpStatusCode.OK, restored.Response.StatusCode);
    }

    [Fact]
    public async Task Success_returns_no_store_exact_shape_and_prep_question_allowlist()
    {
        using var host = factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("search-prep"));
        var result = await SearchAsync(client, "?q=miscounts+characters&type=prep_question");

        Assert.Equal(HttpStatusCode.OK, result.Response.StatusCode);
        Assert.Equal("no-store", result.Response.Headers.CacheControl?.ToString());
        AssertEnvelope(result.Body, expectedLimit: 20, expectedOffset: 0);
        var items = result.Body.GetProperty("items").EnumerateArray().ToList();
        var item = Assert.Single(
            items,
            row => row.GetProperty("id").GetString() == "ai-engineer:ai.llm-mechanics:junior:1");
        AssertItemKeys(item);
        Assert.Equal("prep_question", item.GetProperty("type").GetString());
        var title = item.GetProperty("title").GetString()!;
        Assert.StartsWith("A teammate asks why an LLM sometimes miscounts characters", title, StringComparison.Ordinal);
        Assert.EndsWith("…", title, StringComparison.Ordinal);
        Assert.True(title.EnumerateRunes().Count() <= 120);
        Assert.Equal(title, item.GetProperty("snippet").GetString());
        Assert.Equal("ai-engineer", item.GetProperty("profileKey").GetString());
        Assert.Equal("AI Engineer", item.GetProperty("profileDisplayName").GetString());
        Assert.Equal("ai.llm-mechanics", item.GetProperty("competencyKey").GetString());
        Assert.Equal("How LLMs work", item.GetProperty("competencyDisplayName").GetString());
        Assert.Equal("junior", item.GetProperty("level").GetString());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("difficulty").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("language").ValueKind);
        Assert.Equal(
            "/drills?profile=ai-engineer&competency=ai.llm-mechanics&question=ai-engineer%3Aai.llm-mechanics%3Ajunior%3A1#prep-bank",
            item.GetProperty("deepLink").GetString());

        Assert.DoesNotContain("modelAnswer", result.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("rubricSignal", result.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("tokenizer splits text into tokens", result.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Technical Accuracy", result.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("help.openai.com", result.Text, StringComparison.Ordinal);

        var answerOnly = await SearchAsync(
            client,
            "?q=tokenizer+splits+text+into+tokens&type=prep_question");
        Assert.Equal(HttpStatusCode.OK, answerOnly.Response.StatusCode);
        Assert.Empty(answerOnly.Body.GetProperty("items").EnumerateArray());

        var rubricOnly = await SearchAsync(
            client,
            $"?q={Uri.EscapeDataString("Technical Accuracy and Communication & Clarity")}&type=prep_question");
        Assert.Equal(HttpStatusCode.OK, rubricOnly.Response.StatusCode);
        Assert.Empty(rubricOnly.Body.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Prep_question_requires_matching_profile_version()
    {
        using var host = factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("search-prep-version"));
        await using var db = factory.CreateDbContext();
        var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == "ai-engineer", Ct);
        var original = profile.CurrentVersionNumber;
        try
        {
            profile.CurrentVersionNumber = 1;
            await db.SaveChangesAsync(Ct);

            var mismatched = await SearchAsync(
                client,
                "?q=miscounts+characters&type=prep_question&profile=ai-engineer");
            Assert.Equal(HttpStatusCode.OK, mismatched.Response.StatusCode);
            Assert.Empty(mismatched.Body.GetProperty("items").EnumerateArray());
        }
        finally
        {
            profile.CurrentVersionNumber = original;
            await db.SaveChangesAsync(Ct);
        }

        var restored = await SearchAsync(client, "?q=miscounts+characters&type=prep_question&profile=ai-engineer");
        Assert.Equal(HttpStatusCode.OK, restored.Response.StatusCode);
        Assert.Single(restored.Body.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Drill_search_uses_title_and_pins_competency_metadata()
    {
        using var host = factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("search-drill"));
        var result = await SearchAsync(client, "?q=Diagnosing+an+N%2B1+query&type=drill");

        Assert.Equal(HttpStatusCode.OK, result.Response.StatusCode);
        var item = Assert.Single(result.Body.GetProperty("items").EnumerateArray());
        AssertItemKeys(item);
        Assert.Equal("dotnet-ef-n-plus-one", item.GetProperty("id").GetString());
        Assert.Equal("drill", item.GetProperty("type").GetString());
        Assert.Equal("Diagnosing an N+1 query", item.GetProperty("title").GetString());
        Assert.Equal("Diagnosing an N+1 query", item.GetProperty("snippet").GetString());
        Assert.Equal("dotnet-backend-engineer", item.GetProperty("profileKey").GetString());
        Assert.Equal(".NET Backend Engineer", item.GetProperty("profileDisplayName").GetString());
        Assert.Equal("dotnet.efcore-data-access", item.GetProperty("competencyKey").GetString());
        Assert.Equal("EF Core data access", item.GetProperty("competencyDisplayName").GetString());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("level").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("difficulty").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("language").ValueKind);
        Assert.Equal(
            "/drills?profile=dotnet-backend-engineer&drill=dotnet-ef-n-plus-one",
            item.GetProperty("deepLink").GetString());

        await using (var db = factory.CreateDbContext())
        {
            var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == "engineering-manager", Ct);
            var version = await db.CareerProfileVersions.SingleAsync(
                row => row.CareerProfileId == profile.Id && row.VersionNumber == profile.CurrentVersionNumber,
                Ct);
            var originalStatus = version.Status;
            try
            {
                version.Status = "retired";
                await db.SaveChangesAsync(Ct);

                var unresolved = await SearchAsync(client, "?q=performance+has+slipped&type=drill");
                Assert.Equal(HttpStatusCode.OK, unresolved.Response.StatusCode);
                var unresolvedItem = Assert.Single(unresolved.Body.GetProperty("items").EnumerateArray());
                Assert.Equal("engineering-manager", unresolvedItem.GetProperty("profileKey").GetString());
                Assert.Equal("engineering-manager", unresolvedItem.GetProperty("profileDisplayName").GetString());
                Assert.Equal("engineering.people-management", unresolvedItem.GetProperty("competencyKey").GetString());
                Assert.Equal(JsonValueKind.Null, unresolvedItem.GetProperty("competencyDisplayName").ValueKind);
            }
            finally
            {
                version.Status = originalStatus;
                await db.SaveChangesAsync(Ct);
            }
        }
    }

    [Fact]
    public async Task Coding_search_uses_title_and_description_without_hidden_fields_and_level_ignores_difficulty()
    {
        using var host = factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("search-coding"));
        var byTitle = await SearchAsync(client, "?q=Distinct+values+in+order&type=coding_challenge");

        Assert.Equal(HttpStatusCode.OK, byTitle.Response.StatusCode);
        var item = Assert.Single(byTitle.Body.GetProperty("items").EnumerateArray());
        AssertItemKeys(item);
        Assert.Equal("distinct-in-order", item.GetProperty("id").GetString());
        Assert.Equal("coding_challenge", item.GetProperty("type").GetString());
        Assert.Equal("Distinct values in order", item.GetProperty("title").GetString());
        Assert.Equal("Distinct values in order", item.GetProperty("snippet").GetString());
        Assert.Equal("dotnet-backend-engineer", item.GetProperty("profileKey").GetString());
        Assert.Equal(".NET Backend Engineer", item.GetProperty("profileDisplayName").GetString());
        Assert.Equal("dotnet.code-quality-review", item.GetProperty("competencyKey").GetString());
        Assert.Equal("Code quality and code review", item.GetProperty("competencyDisplayName").GetString());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("level").ValueKind);
        Assert.Equal("easy", item.GetProperty("difficulty").GetString());
        Assert.Equal("csharp", item.GetProperty("language").GetString());
        Assert.Equal(
            "/coding?challenge=distinct-in-order#challenge-distinct-in-order",
            item.GetProperty("deepLink").GetString());
        Assert.DoesNotContain("starterCode", byTitle.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("TODO: remove duplicates", byTitle.Text, StringComparison.Ordinal);

        var byDescription = await SearchAsync(
            client,
            $"?q={Uri.EscapeDataString("keeping the first occurrence order")}&type=coding_challenge");
        Assert.Equal(HttpStatusCode.OK, byDescription.Response.StatusCode);
        var described = Assert.Single(byDescription.Body.GetProperty("items").EnumerateArray());
        Assert.Equal("distinct-in-order", described.GetProperty("id").GetString());
        Assert.Contains("keeping the first occurrence order", described.GetProperty("snippet").GetString()!, StringComparison.Ordinal);
        Assert.DoesNotContain("starterCode", byDescription.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("referenceSolution", byDescription.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("TODO: remove duplicates", byDescription.Text, StringComparison.Ordinal);

        var starterOnly = await SearchAsync(client, "?q=TODO%3A+remove+duplicates&type=coding_challenge");
        Assert.Equal(HttpStatusCode.OK, starterOnly.Response.StatusCode);
        Assert.Empty(starterOnly.Body.GetProperty("items").EnumerateArray());

        var difficultyAsLevel = await SearchAsync(client, "?q=Distinct+values+in+order&level=easy");
        Assert.Equal(HttpStatusCode.BadRequest, difficultyAsLevel.Response.StatusCode);
        Assert.Equal(
            "Choose a level.",
            difficultyAsLevel.Body.GetProperty("errors").GetProperty("level")[0].GetString());

        var levelExcludesCoding = await SearchAsync(client, "?q=Distinct+values+in+order&type=coding_challenge&level=junior");
        Assert.Equal(HttpStatusCode.OK, levelExcludesCoding.Response.StatusCode);
        Assert.Empty(levelExcludesCoding.Body.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Competency_search_uses_current_published_fields_only()
    {
        using var host = factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("search-competency"));
        var result = await SearchAsync(client, "?q=How+LLMs+work&type=competency&profile=ai-engineer");

        Assert.Equal(HttpStatusCode.OK, result.Response.StatusCode);
        var item = Assert.Single(result.Body.GetProperty("items").EnumerateArray());
        AssertItemKeys(item);
        Assert.Equal("ai-engineer:ai.llm-mechanics", item.GetProperty("id").GetString());
        Assert.Equal("competency", item.GetProperty("type").GetString());
        Assert.Equal("How LLMs work", item.GetProperty("title").GetString());
        Assert.Equal("How LLMs work", item.GetProperty("snippet").GetString());
        Assert.Equal("ai-engineer", item.GetProperty("profileKey").GetString());
        Assert.Equal("AI Engineer", item.GetProperty("profileDisplayName").GetString());
        Assert.Equal("ai.llm-mechanics", item.GetProperty("competencyKey").GetString());
        Assert.Equal("How LLMs work", item.GetProperty("competencyDisplayName").GetString());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("level").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("difficulty").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("language").ValueKind);
        Assert.Equal(
            "/career-profiles/ai-engineer/competencies/ai.llm-mechanics",
            item.GetProperty("deepLink").GetString());
        Assert.DoesNotContain("levelExpectations", result.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Judges which problems LLMs suit", result.Text, StringComparison.Ordinal);

        var description = await SearchAsync(
            client,
            "?q=Transformers+at+a+conceptual+level&type=competency");
        Assert.Equal(HttpStatusCode.OK, description.Response.StatusCode);
        var described = Assert.Single(description.Body.GetProperty("items").EnumerateArray());
        Assert.Contains("Transformers at a conceptual level", described.GetProperty("snippet").GetString()!, StringComparison.Ordinal);
        Assert.DoesNotContain("Judges which problems LLMs suit", description.Text, StringComparison.Ordinal);

        var expectationsOnly = await SearchAsync(
            client,
            "?q=Judges+which+problems+LLMs+suit&type=competency");
        Assert.Equal(HttpStatusCode.OK, expectationsOnly.Response.StatusCode);
        Assert.Empty(expectationsOnly.Body.GetProperty("items").EnumerateArray());

        await using (var db = factory.CreateDbContext())
        {
            var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == "ai-engineer", Ct);
            var original = profile.CurrentVersionNumber;
            try
            {
                profile.CurrentVersionNumber = 1;
                await db.SaveChangesAsync(Ct);

                var stale = await SearchAsync(
                    client,
                    "?q=MCP+and+agent+tool+protocols&type=competency&profile=ai-engineer");
                Assert.Equal(HttpStatusCode.OK, stale.Response.StatusCode);
                Assert.Empty(stale.Body.GetProperty("items").EnumerateArray());
            }
            finally
            {
                profile.CurrentVersionNumber = original;
                await db.SaveChangesAsync(Ct);
            }
        }
    }

    [Fact]
    public async Task Filters_compose_and_level_restricts_to_prep()
    {
        using var host = factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("search-filters"));

        var drills = await SearchAsync(client, "?q=async&type=drill");
        Assert.Equal(HttpStatusCode.OK, drills.Response.StatusCode);
        Assert.All(drills.Body.GetProperty("items").EnumerateArray(), item =>
            Assert.Equal("drill", item.GetProperty("type").GetString()));

        var profile = await SearchAsync(client, "?q=async&profile=ai-engineer");
        Assert.Equal(HttpStatusCode.OK, profile.Response.StatusCode);
        var profileItems = profile.Body.GetProperty("items").EnumerateArray().ToList();
        Assert.NotEmpty(profileItems);
        Assert.All(profileItems, item => Assert.Equal("ai-engineer", item.GetProperty("profileKey").GetString()));

        var level = await SearchAsync(client, "?q=miscounts+characters&level=junior");
        Assert.Equal(HttpStatusCode.OK, level.Response.StatusCode);
        var levelItems = level.Body.GetProperty("items").EnumerateArray().ToList();
        Assert.NotEmpty(levelItems);
        Assert.All(levelItems, item =>
        {
            Assert.Equal("prep_question", item.GetProperty("type").GetString());
            Assert.Equal("junior", item.GetProperty("level").GetString());
        });

        var empty = await SearchAsync(client, "?q=async&type=drill&level=mid");
        Assert.Equal(HttpStatusCode.OK, empty.Response.StatusCode);
        Assert.Empty(empty.Body.GetProperty("items").EnumerateArray());
        Assert.Empty(empty.Body.GetProperty("groups").EnumerateArray());
        Assert.Equal(0, empty.Body.GetProperty("totalCount").GetInt32());
        Assert.False(empty.Body.GetProperty("hasMore").GetBoolean());

        var noSenior = await SearchAsync(client, "?q=miscounts+characters&level=senior");
        Assert.Equal(HttpStatusCode.OK, noSenior.Response.StatusCode);
        Assert.Empty(noSenior.Body.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Literal_characters_and_sql_metacharacters_match_literally()
    {
        using var host = factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("search-literal"));

        foreach (var literal in new[] { "%", "_", "\\" })
        {
            var encoded = Uri.EscapeDataString(literal);
            var result = await SearchAsync(client, $"?q={encoded}&limit=50");
            Assert.Equal(HttpStatusCode.OK, result.Response.StatusCode);

            // A new user has no content, and no competency text holds these characters.
            var expected = InterviewDrillCatalog.Entries.Count(entry => entry.Title.Contains(literal))
                + CodingChallengeCatalog.Challenges.Count(challenge =>
                    challenge.Title.Contains(literal) || challenge.Description.Contains(literal))
                + PrepBankCatalog.All.SelectMany(bank => bank.Items)
                    .Count(item => item.Question.Contains(literal))
                + GlossaryCatalog.All.Count(entry =>
                    entry.Term.Contains(literal) || entry.Aliases.Any(alias => alias.Contains(literal)));
            Assert.Equal(expected, result.Body.GetProperty("totalCount").GetInt32());
        }

        var apostrophe = await SearchAsync(client, $"?q={Uri.EscapeDataString("'")}&limit=50");
        Assert.Equal(HttpStatusCode.OK, apostrophe.Response.StatusCode);

        var injection = await SearchAsync(
            client,
            $"?q={Uri.EscapeDataString("'; DROP TABLE users; --")}");
        Assert.Equal(HttpStatusCode.OK, injection.Response.StatusCode);
        Assert.Empty(injection.Body.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Repeated_requests_are_deterministic_and_round_robin_ordered()
    {
        using var host = factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("search-order"));
        var first = await SearchAsync(client, "?q=async&limit=50");
        var second = await SearchAsync(client, "?q=async&limit=50");

        Assert.Equal(HttpStatusCode.OK, first.Response.StatusCode);
        Assert.Equal(first.Text, second.Text);
        var groups = first.Body.GetProperty("groups").EnumerateArray().ToList();
        Assert.True(groups.Count >= 2, "Expected matches across at least two content types.");
        var items = first.Body.GetProperty("items").EnumerateArray().ToList();
        var occurrences = new Dictionary<string, int>(StringComparer.Ordinal);
        var lastPass = -1;
        var lastTypeIndex = -1;
        foreach (var item in items)
        {
            var type = item.GetProperty("type").GetString()!;
            var typeIndex = SearchRules.TypeOrder.ToList().IndexOf(type);
            Assert.True(typeIndex >= 0);
            var pass = occurrences.GetValueOrDefault(type, 0);
            occurrences[type] = pass + 1;
            if (pass == lastPass)
            {
                Assert.True(typeIndex > lastTypeIndex, "Types within a round-robin pass must follow fixed order.");
            }
            else
            {
                Assert.Equal(lastPass + 1, pass);
            }

            lastPass = pass;
            lastTypeIndex = typeIndex;
        }
    }

    [Fact]
    public async Task Selected_profiles_rank_first_and_spelled_out_terms_match_their_acronym()
    {
        using var host = factory.WithConfig();
        var email = UniqueEmail("search-rank");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var primary = (await CurrentProfileAsync("security-engineer")).ProfileId;
        var secondary = (await CurrentProfileAsync("ai-engineer")).ProfileId;
        await WithUserDbAsync(userId, async db =>
        {
            db.UserCareerProfiles.RemoveRange(await db.UserCareerProfiles.ToListAsync(Ct));
            await db.SaveChangesAsync(Ct);
            db.UserCareerProfiles.Add(new() { UserId = userId, CareerProfileId = secondary, SelectedAt = DateTimeOffset.UnixEpoch });
            db.UserCareerProfiles.Add(new() { UserId = userId, CareerProfileId = primary, IsPrimary = true, SelectedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var ranked = await SearchAsync(client, "?q=data&limit=50");
        var secondPage = await SearchAsync(client, "?q=data&limit=50&offset=50");
        var ranks = ranked.Body.GetProperty("items").EnumerateArray()
            .Concat(secondPage.Body.GetProperty("items").EnumerateArray())
            .Select(item => item.GetProperty("profileKey").GetString() switch
            {
                "security-engineer" or null => 0,
                "ai-engineer" => 1,
                _ => 2,
            })
            .ToList();
        Assert.Equal(0, ranks[0]);
        Assert.Contains(2, ranks);
        Assert.Equal(ranks.Order(), ranks);

        var spelledOut = await SearchAsync(client, "?q=retrieval-augmented+generation&profile=ai-engineer&limit=50");
        var titles = spelledOut.Body.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("title").GetString()!)
            .ToList();
        Assert.Contains(titles, title => title.Contains("RAG", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Word_forms_find_built_in_content_after_the_exact_matches()
    {
        using var host = factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("search-forms"));

        var all = await SearchAsync(client, "?q=caching&limit=50");
        Assert.Contains(all.Body.GetProperty("items").EnumerateArray(), item =>
            item.GetProperty("profileKey").GetString() == "dotnet-backend-engineer");

        // Titles are clipped, so read the full question.
        var questions = PrepBankCatalog.All.SelectMany(bank => bank.Items).ToDictionary(item => item.Id, item => item.Question);
        var prep = await SearchAsync(client, "?q=testing&type=prep_question&limit=50");
        var exactByProfile = prep.Body.GetProperty("items").EnumerateArray()
            .GroupBy(
                item => item.GetProperty("profileKey").GetString(),
                item => questions[item.GetProperty("id").GetString()!].Contains("testing", StringComparison.OrdinalIgnoreCase))
            .Select(group => group.ToList())
            .ToList();
        Assert.Contains(exactByProfile, exact => exact.Contains(true) && exact.Contains(false));
        Assert.All(exactByProfile, exact => Assert.Equal(exact.OrderByDescending(isExact => isExact), exact));
    }

    [Fact]
    public async Task Glossary_search_matches_the_term_and_other_names_but_not_the_definition()
    {
        using var host = factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("search-glossary"));
        var entry = GlossaryCatalog.All.First(candidate => candidate.Aliases.Count > 0);

        foreach (var name in new[] { entry.Term, entry.Aliases[0] })
        {
            var result = await SearchAsync(client, $"?q={Uri.EscapeDataString(name)}&type=glossary_term&limit=50");
            var item = result.Body.GetProperty("items").EnumerateArray()
                .Single(candidate => candidate.GetProperty("id").GetString() == entry.Id);
            AssertItemKeys(item);
            Assert.Equal(entry.Term, item.GetProperty("title").GetString());
            Assert.Equal(SearchRules.ClipSnippet(entry.Definition, null), item.GetProperty("snippet").GetString());
            Assert.Equal($"/glossary#{entry.Id}", item.GetProperty("deepLink").GetString());
            Assert.Equal(JsonValueKind.Null, item.GetProperty("profileKey").ValueKind);
            Assert.Equal(JsonValueKind.Null, item.GetProperty("level").ValueKind);
        }

        var definition = await SearchAsync(
            client,
            $"?q={Uri.EscapeDataString(entry.Definition[..40])}&type=glossary_term");
        Assert.Equal(0, definition.Body.GetProperty("totalCount").GetInt32());

        foreach (var filter in new[] { "profile=ai-engineer", "level=mid" })
        {
            var filtered = await SearchAsync(
                client,
                $"?q={Uri.EscapeDataString(entry.Term)}&type=glossary_term&{filter}");
            Assert.Equal(0, filtered.Body.GetProperty("totalCount").GetInt32());
        }
    }

    [Fact]
    public async Task Pagination_offset_beyond_total_and_limit_slices()
    {
        using var host = factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("search-pagination"));
        var first = await SearchAsync(client, "?q=Distinct+values+in+order&type=coding_challenge&offset=0");
        var beyond = await SearchAsync(client, "?q=Distinct+values+in+order&type=coding_challenge&offset=200");

        Assert.Equal(HttpStatusCode.OK, first.Response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, beyond.Response.StatusCode);
        Assert.Empty(beyond.Body.GetProperty("items").EnumerateArray());
        Assert.False(beyond.Body.GetProperty("hasMore").GetBoolean());
        Assert.Equal(
            first.Body.GetProperty("groups").GetRawText(),
            beyond.Body.GetProperty("groups").GetRawText());
        Assert.Equal(
            first.Body.GetProperty("totalCount").GetInt32(),
            beyond.Body.GetProperty("totalCount").GetInt32());
        Assert.Equal(20, beyond.Body.GetProperty("limit").GetInt32());

        var one = await SearchAsync(client, "?q=a&limit=1&offset=0");
        var two = await SearchAsync(client, "?q=a&limit=1&offset=1");
        Assert.Equal(HttpStatusCode.OK, one.Response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, two.Response.StatusCode);
        var oneItems = one.Body.GetProperty("items").EnumerateArray().ToList();
        var twoItems = two.Body.GetProperty("items").EnumerateArray().ToList();
        Assert.Single(oneItems);
        Assert.Single(twoItems);
        Assert.True(one.Body.GetProperty("totalCount").GetInt32() > 1);
        Assert.True(one.Body.GetProperty("hasMore").GetBoolean());
        Assert.NotEqual(
            oneItems[0].GetProperty("id").GetString(),
            twoItems[0].GetProperty("id").GetString());

        var last = await SearchAsync(client, "?q=Distinct+values+in+order&type=coding_challenge&limit=1&offset=0");
        Assert.Equal(1, last.Body.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Search_is_read_only_without_ai_and_does_not_log_query_or_snippets()
    {
        var logs = new CapturingLoggerProvider();
        var ai = new FakeAiProvider();
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage())
            .WithWebHostBuilder(builder => builder.ConfigureLogging(logging =>
            {
                logging.SetMinimumLevel(LogLevel.Information);
                logging.AddProvider(logs);
            }));
        var email = UniqueEmail("search-readonly");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var marker = $"zqxjkv-{Guid.NewGuid():N}";

        var before = await TableSnapshotAsync(userId);
        var result = await SearchAsync(client, "?q=miscounts+characters");
        var missing = await SearchAsync(client, $"?q={marker}");
        var after = await TableSnapshotAsync(userId);

        Assert.Equal(HttpStatusCode.OK, result.Response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, missing.Response.StatusCode);
        Assert.Equal(before, after);
        Assert.Equal(0, ai.CallCount);
        Assert.DoesNotContain(logs.Messages, message => message.Contains("miscounts", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(logs.Messages, message => message.Contains(marker, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Study_content_is_user_scoped_with_allowlisted_fields_and_deep_links()
    {
        using var host = factory.WithConfig();
        var emailA = UniqueEmail("search-study-a");
        var emailB = UniqueEmail("search-study-b");
        var (clientA, _) = await ApiClient.SignedInAsync(host, email: emailA);
        var (clientB, _) = await ApiClient.SignedInAsync(host, email: emailB);
        var userA = await UserIdAsync(emailA);
        var userB = await UserIdAsync(emailB);
        var (profileId, versionId, _, _) = await CurrentProfileAsync("dotnet-backend-engineer");
        var competencyDisplayName = await CompetencyDisplayNameAsync(versionId, "dotnet.async-concurrency");
        var baseTime = new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);

        var workspace1 = Guid.NewGuid();
        var lesson1 = Guid.NewGuid();
        var resource1 = Guid.NewGuid();
        var record1 = Guid.NewGuid();
        var reference1 = Guid.NewGuid();
        var workspace2 = Guid.NewGuid();
        var workspace3 = Guid.NewGuid();
        var workspaceB = Guid.NewGuid();
        await WithUserDbAsync(userA, async db =>
        {
            db.StudyWorkspaces.AddRange(
                NewWorkspace(userA, workspace1, "Async queues zqshared", "Mission body alpha", "Notes body beta", profileId, "dotnet.async-concurrency", baseTime.AddMinutes(3)),
                NewWorkspace(userA, workspace2, "Topic only zqshared", "Topic mission", string.Empty, null, null, baseTime.AddMinutes(2)),
                NewWorkspace(userA, workspace3, "Stale competency zqshared", "Stale mission", string.Empty, profileId, "stale.competency.key", baseTime.AddMinutes(1)));
            db.StudyLessons.Add(NewLesson(
                userA,
                workspace1,
                lesson1,
                "Lesson title zqshared",
                "One win gamma",
                "Body delta",
                baseTime.AddMinutes(3),
                quiz: "[{\"prompt\":\"quiz-secret-marker\",\"correctOptionIndex\":1}]",
                citations: "[{\"kind\":\"resource\",\"sourceId\":\"" + resource1 + "\",\"label\":\"citation-secret-marker\"}]",
                followUp: "followup-secret-marker",
                promptVersion: "prompt-secret-marker",
                modelId: "model-secret-marker",
                inputHash: SecretHash("inputhash-secret-marker")));
            db.StudyResources.Add(NewResource(userA, workspace1, resource1, "Resource title zqshared", "Resource notes epsilon", "https://secret-url-marker.example", baseTime.AddMinutes(3)));
            db.StudyLearningRecords.Add(NewRecord(userA, workspace1, record1, "Record title zqshared", "Record body zeta", baseTime.AddMinutes(3)));
            db.StudyReferenceDocs.Add(NewReference(userA, workspace1, reference1, "Reference title zqshared", "Reference body theta", "[{\"label\":\"citation-ref-secret\"}]", baseTime.AddMinutes(3)));
            await db.SaveChangesAsync(Ct);
            return true;
        });
        await WithUserDbAsync(userB, async db =>
        {
            db.StudyWorkspaces.Add(NewWorkspace(userB, workspaceB, "Other user zqshared", "Other mission", string.Empty, profileId, "dotnet.async-concurrency", baseTime));
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var result = await SearchAsync(clientA, "?q=zqshared&limit=50");
        Assert.Equal(HttpStatusCode.OK, result.Response.StatusCode);
        Assert.Equal(7, result.Body.GetProperty("totalCount").GetInt32());
        var items = result.Body.GetProperty("items").EnumerateArray().ToList();
        Assert.All(items, AssertItemKeys);
        Assert.All(items, item => Assert.True(item.GetProperty("snippet").GetString()!.EnumerateRunes().Count() <= 160));

        var workspaceItem = FindItem(items, workspace1.ToString("D"));
        Assert.Equal("study_workspace", workspaceItem.GetProperty("type").GetString());
        Assert.Equal("Async queues zqshared", workspaceItem.GetProperty("title").GetString());
        Assert.Equal("Async queues zqshared", workspaceItem.GetProperty("snippet").GetString());
        Assert.Equal("dotnet-backend-engineer", workspaceItem.GetProperty("profileKey").GetString());
        Assert.Equal(".NET Backend Engineer", workspaceItem.GetProperty("profileDisplayName").GetString());
        Assert.Equal("dotnet.async-concurrency", workspaceItem.GetProperty("competencyKey").GetString());
        Assert.Equal(competencyDisplayName, workspaceItem.GetProperty("competencyDisplayName").GetString());
        Assert.Equal(JsonValueKind.Null, workspaceItem.GetProperty("level").ValueKind);
        Assert.Equal(JsonValueKind.Null, workspaceItem.GetProperty("difficulty").ValueKind);
        Assert.Equal(JsonValueKind.Null, workspaceItem.GetProperty("language").ValueKind);
        Assert.Equal($"/study/{workspace1:D}", workspaceItem.GetProperty("deepLink").GetString());

        var lessonItem = FindItem(items, lesson1.ToString("D"));
        Assert.Equal("study_lesson", lessonItem.GetProperty("type").GetString());
        Assert.Equal($"/study/{workspace1:D}#study-lesson-{lesson1:D}", lessonItem.GetProperty("deepLink").GetString());
        Assert.Equal("dotnet-backend-engineer", lessonItem.GetProperty("profileKey").GetString());
        Assert.Equal(competencyDisplayName, lessonItem.GetProperty("competencyDisplayName").GetString());

        var resourceItem = FindItem(items, resource1.ToString("D"));
        Assert.Equal("study_resource", resourceItem.GetProperty("type").GetString());
        Assert.Equal($"/study/{workspace1:D}?resource={resource1:D}#study-resource-{resource1:D}", resourceItem.GetProperty("deepLink").GetString());

        var recordItem = FindItem(items, record1.ToString("D"));
        Assert.Equal("study_learning_record", recordItem.GetProperty("type").GetString());
        Assert.Equal($"/study/{workspace1:D}?record={record1:D}#study-record-{record1:D}", recordItem.GetProperty("deepLink").GetString());

        var referenceItem = FindItem(items, reference1.ToString("D"));
        Assert.Equal("study_reference_doc", referenceItem.GetProperty("type").GetString());
        Assert.Equal($"/study/{workspace1:D}?reference={reference1:D}#study-reference-{reference1:D}", referenceItem.GetProperty("deepLink").GetString());

        var topicOnly = FindItem(items, workspace2.ToString("D"));
        Assert.Equal(JsonValueKind.Null, topicOnly.GetProperty("profileKey").ValueKind);
        Assert.Equal(JsonValueKind.Null, topicOnly.GetProperty("profileDisplayName").ValueKind);
        Assert.Equal(JsonValueKind.Null, topicOnly.GetProperty("competencyKey").ValueKind);
        Assert.Equal(JsonValueKind.Null, topicOnly.GetProperty("competencyDisplayName").ValueKind);

        var staleCompetency = FindItem(items, workspace3.ToString("D"));
        Assert.Equal("dotnet-backend-engineer", staleCompetency.GetProperty("profileKey").GetString());
        Assert.Equal("stale.competency.key", staleCompetency.GetProperty("competencyKey").GetString());
        Assert.Equal(JsonValueKind.Null, staleCompetency.GetProperty("competencyDisplayName").ValueKind);

        foreach (var secret in new[]
        {
            "quiz-secret-marker",
            "citation-secret-marker",
            "followup-secret-marker",
            "prompt-secret-marker",
            "model-secret-marker",
            "inputhash-secret-marker",
            "secret-url-marker",
            "citation-ref-secret",
        })
        {
            Assert.DoesNotContain(secret, result.Text, StringComparison.Ordinal);
        }

        var oneWin = await SearchAsync(clientA, "?q=gamma&type=study_lesson");
        Assert.Contains("One win gamma", Assert.Single(oneWin.Body.GetProperty("items").EnumerateArray()).GetProperty("snippet").GetString()!, StringComparison.Ordinal);
        var body = await SearchAsync(clientA, "?q=delta&type=study_lesson");
        Assert.Contains("Body delta", Assert.Single(body.Body.GetProperty("items").EnumerateArray()).GetProperty("snippet").GetString()!, StringComparison.Ordinal);
        var notes = await SearchAsync(clientA, "?q=epsilon&type=study_resource");
        Assert.Contains("Resource notes epsilon", Assert.Single(notes.Body.GetProperty("items").EnumerateArray()).GetProperty("snippet").GetString()!, StringComparison.Ordinal);
        var recordBody = await SearchAsync(clientA, "?q=zeta&type=study_learning_record");
        Assert.Contains("Record body zeta", Assert.Single(recordBody.Body.GetProperty("items").EnumerateArray()).GetProperty("snippet").GetString()!, StringComparison.Ordinal);
        var referenceBody = await SearchAsync(clientA, "?q=theta&type=study_reference_doc");
        Assert.Contains("Reference body theta", Assert.Single(referenceBody.Body.GetProperty("items").EnumerateArray()).GetProperty("snippet").GetString()!, StringComparison.Ordinal);
        var mission = await SearchAsync(clientA, "?q=alpha&type=study_workspace");
        Assert.Contains("Mission body alpha", Assert.Single(mission.Body.GetProperty("items").EnumerateArray()).GetProperty("snippet").GetString()!, StringComparison.Ordinal);
        var notesBody = await SearchAsync(clientA, "?q=beta&type=study_workspace");
        Assert.Contains("Notes body beta", Assert.Single(notesBody.Body.GetProperty("items").EnumerateArray()).GetProperty("snippet").GetString()!, StringComparison.Ordinal);

        foreach (var secret in new[]
        {
            "quiz-secret-marker",
            "citation-secret-marker",
            "followup-secret-marker",
            "prompt-secret-marker",
            "model-secret-marker",
            "inputhash-secret-marker",
            "secret-url-marker",
            "citation-ref-secret",
        })
        {
            var hidden = await SearchAsync(clientA, $"?q={Uri.EscapeDataString(secret)}");
            Assert.Equal(HttpStatusCode.OK, hidden.Response.StatusCode);
            Assert.Empty(hidden.Body.GetProperty("items").EnumerateArray());
        }

        var filtered = await SearchAsync(clientA, "?q=zqshared&profile=dotnet-backend-engineer&limit=50");
        Assert.Equal(6, filtered.Body.GetProperty("totalCount").GetInt32());
        Assert.DoesNotContain(
            filtered.Body.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("id").GetString() == workspace2.ToString("D"));

        var otherProfile = await SearchAsync(clientA, "?q=zqshared&profile=ai-engineer&limit=50");
        Assert.Empty(otherProfile.Body.GetProperty("items").EnumerateArray());

        var otherUserSearch = await SearchAsync(clientB, "?q=zqshared&limit=50");
        var otherItem = Assert.Single(otherUserSearch.Body.GetProperty("items").EnumerateArray());
        Assert.Equal(workspaceB.ToString("D"), otherItem.GetProperty("id").GetString());
        Assert.Equal($"/study/{workspaceB:D}", otherItem.GetProperty("deepLink").GetString());

        // The shared drill catalog can match "other user" (for example a drill about one user's chat
        // reaching another user's answer), so assert that no study content of user B comes back,
        // not that the whole result is empty.
        var notShared = await SearchAsync(clientA, "?q=Other+user");
        Assert.DoesNotContain(
            notShared.Body.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("type").GetString()!.StartsWith("study_", StringComparison.Ordinal)
                || item.GetProperty("id").GetString() == workspaceB.ToString("D"));
    }

    [Fact]
    public async Task Study_content_updates_and_workspace_delete_cascade()
    {
        using var host = factory.WithConfig();
        var email = UniqueEmail("search-study-cascade");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var workspace = Guid.NewGuid();
        var lesson = Guid.NewGuid();
        var at = new DateTimeOffset(2026, 12, 20, 11, 0, 0, TimeSpan.Zero);
        await WithUserDbAsync(userId, async db =>
        {
            db.StudyWorkspaces.Add(NewWorkspace(userId, workspace, "Before update zqupdate", "Mission", string.Empty, null, null, at));
            db.StudyLessons.Add(NewLesson(userId, workspace, lesson, "Lesson zqupdate", "Win", "Body", at));
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var before = await SearchAsync(client, "?q=zqupdate");
        Assert.Equal(2, before.Body.GetProperty("totalCount").GetInt32());

        await WithUserDbAsync(userId, async db =>
        {
            var workspaceRow = await db.StudyWorkspaces.SingleAsync(row => row.Id == workspace, Ct);
            var lessonRow = await db.StudyLessons.SingleAsync(row => row.Id == lesson, Ct);
            workspaceRow.Topic = "After update zqrenamed";
            lessonRow.Title = "Updated lesson zqrenamed";
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var old = await SearchAsync(client, "?q=zqupdate");
        Assert.Empty(old.Body.GetProperty("items").EnumerateArray());
        var updated = await SearchAsync(client, "?q=zqrenamed");
        Assert.Equal(2, updated.Body.GetProperty("totalCount").GetInt32());

        await WithUserDbAsync(userId, async db =>
        {
            var workspaceRow = await db.StudyWorkspaces.SingleAsync(row => row.Id == workspace, Ct);
            db.StudyWorkspaces.Remove(workspaceRow);
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var deleted = await SearchAsync(client, "?q=zqrenamed");
        Assert.Empty(deleted.Body.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Study_large_result_set_keeps_title_tier_within_window_and_pages_gap_free()
    {
        using var host = factory.WithConfig();
        var email = UniqueEmail("search-study-bulk");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var workspace = Guid.NewGuid();
        var baseTime = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        var bodyIds = new Dictionary<int, Guid>();
        var titleIds = new Dictionary<int, Guid>();
        for (var index = 1; index <= 260; index++)
        {
            bodyIds[index] = Guid.NewGuid();
        }

        for (var index = 1; index <= 10; index++)
        {
            titleIds[index] = Guid.NewGuid();
        }

        await WithUserDbAsync(userId, async db =>
        {
            db.StudyWorkspaces.Add(NewWorkspace(userId, workspace, "Bulk workspace", "Mission", string.Empty, null, null, baseTime));
            for (var index = 1; index <= 260; index++)
            {
                db.StudyLearningRecords.Add(NewRecord(
                    userId,
                    workspace,
                    bodyIds[index],
                    $"Bulk body {index}",
                    $"Contains zqbulk {index}",
                    baseTime.AddDays(1).AddMinutes(index)));
            }

            for (var index = 1; index <= 10; index++)
            {
                db.StudyLearningRecords.Add(NewRecord(
                    userId,
                    workspace,
                    titleIds[index],
                    $"Bulk title {index} zqbulk",
                    "plain body",
                    baseTime.AddMinutes(index)));
            }

            await db.SaveChangesAsync(Ct);
            return true;
        });

        var first = await SearchAsync(client, "?q=zqbulk&type=study_learning_record&limit=50&offset=0");
        Assert.Equal(HttpStatusCode.OK, first.Response.StatusCode);
        Assert.Equal(270, first.Body.GetProperty("totalCount").GetInt32());
        var groups = first.Body.GetProperty("groups").EnumerateArray().ToList();
        var group = Assert.Single(groups);
        Assert.Equal("study_learning_record", group.GetProperty("type").GetString());
        Assert.Equal(270, group.GetProperty("count").GetInt32());
        var firstItems = first.Body.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(50, firstItems.Count);
        Assert.True(first.Body.GetProperty("hasMore").GetBoolean());
        var expectedFirst = Enumerable.Range(0, 10)
            .Select(offset => titleIds[10 - offset].ToString("D"))
            .Concat(Enumerable.Range(0, 40).Select(offset => bodyIds[260 - offset].ToString("D")))
            .ToList();
        Assert.Equal(expectedFirst, firstItems.Select(item => item.GetProperty("id").GetString()!).ToList());

        var slice = await SearchAsync(client, "?q=zqbulk&type=study_learning_record&limit=50&offset=200");
        Assert.Equal(HttpStatusCode.OK, slice.Response.StatusCode);
        var sliceItems = slice.Body.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(50, sliceItems.Count);
        Assert.True(slice.Body.GetProperty("hasMore").GetBoolean());
        var expectedSlice = Enumerable.Range(0, 50)
            .Select(offset => bodyIds[70 - offset].ToString("D"))
            .ToList();
        Assert.Equal(expectedSlice, sliceItems.Select(item => item.GetProperty("id").GetString()!).ToList());
        Assert.Equal(50, sliceItems.Select(item => item.GetProperty("id").GetString()).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(270, slice.Body.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Selected_profile_study_matches_survive_the_candidate_window()
    {
        using var host = factory.WithConfig();
        var email = UniqueEmail("search-rank-window");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var primary = (await CurrentProfileAsync("security-engineer")).ProfileId;
        var secondary = (await CurrentProfileAsync("ai-engineer")).ProfileId;
        var other = (await CurrentProfileAsync("dotnet-backend-engineer")).ProfileId;
        var at = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        var primaryRecord = Guid.NewGuid();
        var secondaryRecord = Guid.NewGuid();
        var unlinkedRecord = Guid.NewGuid();
        await WithUserDbAsync(userId, async db =>
        {
            db.UserCareerProfiles.RemoveRange(await db.UserCareerProfiles.ToListAsync(Ct));
            await db.SaveChangesAsync(Ct);
            db.UserCareerProfiles.Add(new() { UserId = userId, CareerProfileId = primary, IsPrimary = true, SelectedAt = at });
            db.UserCareerProfiles.Add(new() { UserId = userId, CareerProfileId = secondary, SelectedAt = at });
            Guid Workspace(Guid profileId)
            {
                var id = Guid.NewGuid();
                db.StudyWorkspaces.Add(NewWorkspace(userId, id, "Window workspace", "Mission", string.Empty, profileId, null, at));
                return id;
            }

            // The learner's matches are body-only and oldest: last in line without profile ranking.
            db.StudyLearningRecords.Add(NewRecord(userId, Workspace(primary), primaryRecord, "Mine", "zqwindow", at));
            var unlinked = Guid.NewGuid();
            db.StudyWorkspaces.Add(NewWorkspace(userId, unlinked, "Unlinked workspace", "Mission", string.Empty, null, null, at));
            db.StudyLearningRecords.Add(NewRecord(userId, unlinked, unlinkedRecord, "Unlinked", "zqwindow", at.AddMinutes(-1)));
            db.StudyLearningRecords.Add(NewRecord(userId, Workspace(secondary), secondaryRecord, "Also mine", "zqwindow", at.AddMinutes(1)));
            var otherWorkspace = Workspace(other);
            for (var index = 1; index <= SearchRules.MaxWindow + 1; index++)
            {
                db.StudyLearningRecords.Add(NewRecord(
                    userId, otherWorkspace, Guid.NewGuid(), $"Other {index} zqwindow", "plain", at.AddDays(1).AddMinutes(index)));
            }

            await db.SaveChangesAsync(Ct);
            return true;
        });

        const string query = "?q=zqwindow&type=study_learning_record&limit=4";
        var ranked = await SearchAsync(client, query);
        Assert.Equal(HttpStatusCode.OK, ranked.Response.StatusCode);
        Assert.Equal(SearchRules.MaxWindow + 4, ranked.Body.GetProperty("totalCount").GetInt32());
        Assert.Equal(
            [primaryRecord.ToString("D"), unlinkedRecord.ToString("D"), secondaryRecord.ToString("D")],
            ranked.Body.GetProperty("items").EnumerateArray().Take(3).Select(item => item.GetProperty("id").GetString()!));
        Assert.Equal(
            "dotnet-backend-engineer",
            ranked.Body.GetProperty("items")[3].GetProperty("profileKey").GetString());

        await WithUserDbAsync(userId, async db =>
        {
            db.UserCareerProfiles.RemoveRange(await db.UserCareerProfiles.ToListAsync(Ct));
            return await db.SaveChangesAsync(Ct);
        });
        var unranked = await SearchAsync(client, query);
        Assert.Equal(
            [$"Other {SearchRules.MaxWindow + 1} zqwindow", $"Other {SearchRules.MaxWindow} zqwindow", $"Other {SearchRules.MaxWindow - 1} zqwindow", $"Other {SearchRules.MaxWindow - 2} zqwindow"],
            unranked.Body.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("title").GetString()!));
    }

    [Fact]
    public async Task Interview_report_search_uses_latest_completed_report_and_excludes_hidden_fields()
    {
        using var host = factory.WithConfig();
        var emailA = UniqueEmail("search-report-a");
        var emailB = UniqueEmail("search-report-b");
        var (clientA, _) = await ApiClient.SignedInAsync(host, email: emailA);
        var (clientB, _) = await ApiClient.SignedInAsync(host, email: emailB);
        var userA = await UserIdAsync(emailA);
        var userB = await UserIdAsync(emailB);
        var (profileId, versionId, versionNumber, rubricVersion) = await CurrentProfileAsync("dotnet-backend-engineer");
        var at = new DateTimeOffset(2026, 12, 20, 13, 0, 0, TimeSpan.Zero);

        var full = BuildReport(
            strengths: ["Strength zqreport marker"],
            weaknesses: ["Weakness zqreport"],
            recommendedPractice: "Practice zqreport",
            dimensions: [("Dimension zqreport", "Evidence zqreport")],
            recommendations: [("Rec title zqreport", "Rec activity zqreport", "Rec rationale zqreport")]);
        var i1 = Guid.NewGuid();
        var i2 = Guid.NewGuid();
        var i3 = Guid.NewGuid();
        var i4 = Guid.NewGuid();
        var i5 = Guid.NewGuid();
        var i6 = Guid.NewGuid();
        var i7 = Guid.NewGuid();
        var i8 = Guid.NewGuid();
        var i9 = Guid.NewGuid();
        var i10 = Guid.NewGuid();
        var i11 = Guid.NewGuid();
        var iB = Guid.NewGuid();
        await WithUserDbAsync(userA, async db =>
        {
            db.Interviews.AddRange(
                NewInterview(userA, i1, profileId, versionId, versionNumber, rubricVersion, InterviewStatuses.Ended, "Senior Platform Engineer", "dotnet-backend-engineer", at.AddMinutes(10), at),
                NewInterview(userA, i2, profileId, versionId, versionNumber, rubricVersion, InterviewStatuses.Ended, "   ", "dotnet-backend-engineer", at.AddMinutes(9), at),
                NewInterview(userA, i3, profileId, versionId, versionNumber, rubricVersion, InterviewStatuses.Ended, string.Empty, "unknown-profile-key", at.AddMinutes(8), at),
                NewInterview(userA, i4, profileId, versionId, versionNumber, rubricVersion, InterviewStatuses.Ended, "Hidden stale", "dotnet-backend-engineer", at.AddMinutes(7), at),
                NewInterview(userA, i5, profileId, versionId, versionNumber, rubricVersion, InterviewStatuses.Ended, "Hidden pending", "dotnet-backend-engineer", at.AddMinutes(6), at),
                NewInterview(userA, i6, profileId, versionId, versionNumber, rubricVersion, InterviewStatuses.Ended, "Hidden malformed", "dotnet-backend-engineer", at.AddMinutes(5), at),
                NewInterview(userA, i7, profileId, versionId, versionNumber, rubricVersion, InterviewStatuses.Ended, "Root null zqrootnull", "dotnet-backend-engineer", at.AddMinutes(4), at),
                NewInterview(userA, i8, profileId, versionId, versionNumber, rubricVersion, InterviewStatuses.Ended, "Null collections zqnullcollection", "dotnet-backend-engineer", at.AddMinutes(3), at),
                NewInterview(userA, i9, profileId, versionId, versionNumber, rubricVersion, InterviewStatuses.Ended, "Null element zqnullitem", "dotnet-backend-engineer", at.AddMinutes(2), at),
                NewInterview(userA, i10, profileId, versionId, versionNumber, rubricVersion, InterviewStatuses.Active, "Active zqactive", "dotnet-backend-engineer", null, at),
                NewInterview(userA, i11, profileId, versionId, versionNumber, rubricVersion, InterviewStatuses.Ended, "zqreport title match", "dotnet-backend-engineer", at.AddMinutes(1), at));
            db.InterviewReports.AddRange(
                NewReport(userA, i1, 1, ReportStatuses.Completed, full, at),
                NewReport(userA, i2, 1, ReportStatuses.Completed, BuildReport(strengths: ["zqreport fallback"]), at),
                NewReport(userA, i3, 1, ReportStatuses.Completed, BuildReport(strengths: ["zqreport stored"]), at),
                NewReport(userA, i4, 1, ReportStatuses.Completed, BuildReport(strengths: ["zqstale"]), at),
                NewReport(userA, i4, 2, ReportStatuses.Failed, null, at),
                NewReport(userA, i5, 1, ReportStatuses.Completed, BuildReport(strengths: ["zqpending"]), at),
                NewReport(userA, i5, 2, ReportStatuses.Pending, null, at),
                NewReport(userA, i6, 1, ReportStatuses.Completed, BuildReport(strengths: ["zqmalformed"]), at),
                NewReport(userA, i6, 2, ReportStatuses.Completed, "null", at),
                NewReport(userA, i7, 1, ReportStatuses.Completed, "null", at),
                NewReport(userA, i8, 1, ReportStatuses.Completed, "{\"strengths\":null}", at),
                NewReport(userA, i9, 1, ReportStatuses.Completed, "{\"dimensions\":[null]}", at),
                NewReport(userA, i10, 1, ReportStatuses.Completed, BuildReport(strengths: ["zqactive"]), at),
                NewReport(userA, i11, 1, ReportStatuses.Completed, BuildReport(strengths: ["zqreport secondary"]), at));
            db.InterviewTurns.Add(new InterviewTurn
            {
                UserId = userA,
                Id = Guid.NewGuid(),
                InterviewId = i1,
                Sequence = 1,
                Question = "question-secret-marker",
                Answer = "transcript-secret-marker",
                CompetencyKey = "dotnet.async-concurrency",
                QuestionType = "concept",
                CreatedAt = at,
                AnsweredAt = at,
            });
            await db.SaveChangesAsync(Ct);
            return true;
        });
        await WithUserDbAsync(userB, async db =>
        {
            db.Interviews.Add(NewInterview(userB, iB, profileId, versionId, versionNumber, rubricVersion, InterviewStatuses.Ended, "Other report", "dotnet-backend-engineer", at, at));
            db.InterviewReports.Add(NewReport(userB, iB, 1, ReportStatuses.Completed, BuildReport(strengths: ["zqreportB"]), at));
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var result = await SearchAsync(clientA, "?q=zqreport&type=interview_report&limit=50");
        Assert.Equal(HttpStatusCode.OK, result.Response.StatusCode);
        var items = result.Body.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(4, items.Count);
        Assert.Equal(
            [i11.ToString("D"), i1.ToString("D"), i2.ToString("D"), i3.ToString("D")],
            items.Select(item => item.GetProperty("id").GetString()!).ToList());
        Assert.All(items, AssertItemKeys);

        var first = items[1];
        Assert.Equal("interview_report", first.GetProperty("type").GetString());
        Assert.Equal("Senior Platform Engineer", first.GetProperty("title").GetString());
        Assert.Equal("Strength zqreport marker", first.GetProperty("snippet").GetString());
        Assert.Equal("dotnet-backend-engineer", first.GetProperty("profileKey").GetString());
        Assert.Equal(".NET Backend Engineer", first.GetProperty("profileDisplayName").GetString());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("competencyKey").ValueKind);
        Assert.Equal(JsonValueKind.Null, first.GetProperty("competencyDisplayName").ValueKind);
        Assert.Equal(JsonValueKind.Null, first.GetProperty("level").ValueKind);
        Assert.Equal(JsonValueKind.Null, first.GetProperty("difficulty").ValueKind);
        Assert.Equal(JsonValueKind.Null, first.GetProperty("language").ValueKind);
        Assert.Equal($"/interviews/{i1:D}#report-score", first.GetProperty("deepLink").GetString());

        Assert.Equal(".NET Backend Engineer", items[2].GetProperty("title").GetString());
        Assert.Equal("unknown-profile-key", items[3].GetProperty("title").GetString());
        Assert.Equal("unknown-profile-key", items[3].GetProperty("profileKey").GetString());
        Assert.Equal("unknown-profile-key", items[3].GetProperty("profileDisplayName").GetString());

        foreach (var hidden in new[]
        {
            "improved-secret-marker",
            "covered-secret",
            "missed-secret",
            "transcript-secret-marker",
            "question-secret-marker",
            "overall",
            "assessedLevel",
            "Rec title zqreport",
            "Rec activity zqreport",
            "Rec rationale zqreport",
            "Dimension zqreport",
            "Evidence zqreport",
            "Practice zqreport",
            "Weakness zqreport",
        })
        {
            Assert.DoesNotContain(hidden, result.Text, StringComparison.Ordinal);
        }

        foreach (var field in new[]
        {
            "Weakness zqreport",
            "Practice zqreport",
            "Dimension zqreport",
            "Evidence zqreport",
            "Rec title zqreport",
            "Rec activity zqreport",
            "Rec rationale zqreport",
        })
        {
            var matched = await SearchAsync(clientA, $"?q={Uri.EscapeDataString(field)}&type=interview_report");
            Assert.Equal(HttpStatusCode.OK, matched.Response.StatusCode);
            Assert.Equal(i1.ToString("D"), Assert.Single(matched.Body.GetProperty("items").EnumerateArray()).GetProperty("id").GetString());
        }

        foreach (var hidden in new[] { "improved-secret-marker", "covered-secret", "missed-secret", "transcript-secret-marker" })
        {
            var excluded = await SearchAsync(clientA, $"?q={Uri.EscapeDataString(hidden)}&type=interview_report");
            Assert.Equal(HttpStatusCode.OK, excluded.Response.StatusCode);
            Assert.Empty(excluded.Body.GetProperty("items").EnumerateArray());
        }

        foreach (var hidden in new[] { "zqstale", "zqpending", "zqmalformed", "zqactive" })
        {
            var excluded = await SearchAsync(clientA, $"?q={hidden}&type=interview_report");
            Assert.Equal(HttpStatusCode.OK, excluded.Response.StatusCode);
            Assert.Empty(excluded.Body.GetProperty("items").EnumerateArray());
        }

        foreach (var visible in new[] { "zqrootnull", "zqnullcollection", "zqnullitem" })
        {
            var tolerated = await SearchAsync(clientA, $"?q={visible}&type=interview_report");
            Assert.Equal(HttpStatusCode.OK, tolerated.Response.StatusCode);
            if (visible != "zqrootnull")
            {
                Assert.Single(tolerated.Body.GetProperty("items").EnumerateArray());
            }
        }

        var profileFiltered = await SearchAsync(clientA, "?q=zqreport&type=interview_report&profile=dotnet-backend-engineer");
        Assert.Equal(3, profileFiltered.Body.GetProperty("totalCount").GetInt32());
        var otherProfile = await SearchAsync(clientA, "?q=zqreport&type=interview_report&profile=ai-engineer");
        Assert.Empty(otherProfile.Body.GetProperty("items").EnumerateArray());

        var otherUserSearch = await SearchAsync(clientB, "?q=zqreport&type=interview_report");
        var otherItem = Assert.Single(otherUserSearch.Body.GetProperty("items").EnumerateArray());
        Assert.Equal(iB.ToString("D"), otherItem.GetProperty("id").GetString());
        var crossUser = await SearchAsync(clientA, "?q=zqreportB&type=interview_report");
        Assert.Empty(crossUser.Body.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Large_result_sets_keep_exact_counts_and_round_robin_order()
    {
        using var host = factory.WithConfig();
        var email = UniqueEmail("search-bulk");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var (profileId, versionId, versionNumber, rubricVersion) = await CurrentProfileAsync("dotnet-backend-engineer");
        var at = new DateTimeOffset(2026, 12, 20, 14, 0, 0, TimeSpan.Zero);
        var workspace = Guid.NewGuid();
        await WithUserDbAsync(userId, async db =>
        {
            db.StudyWorkspaces.Add(NewWorkspace(userId, workspace, "Bulk exact workspace", "Mission", string.Empty, null, null, at));
            for (var index = 0; index < 260; index++)
            {
                db.StudyLearningRecords.Add(NewRecord(
                    userId,
                    workspace,
                    Guid.NewGuid(),
                    $"Record {index}",
                    $"zqexact body {index}",
                    at.AddMinutes(index)));
            }

            for (var index = 0; index < 255; index++)
            {
                var interviewId = Guid.NewGuid();
                db.Interviews.Add(NewInterview(
                    userId,
                    interviewId,
                    profileId,
                    versionId,
                    versionNumber,
                    rubricVersion,
                    InterviewStatuses.Ended,
                    $"Role {index}",
                    "dotnet-backend-engineer",
                    at.AddMinutes(index),
                    at));
                db.InterviewReports.Add(NewReport(
                    userId,
                    interviewId,
                    1,
                    ReportStatuses.Completed,
                    BuildReport(strengths: ["zqexact"]),
                    at));
            }

            await db.SaveChangesAsync(Ct);
            return true;
        });

        var first = await SearchAsync(client, "?q=zqexact&limit=50&offset=0");
        Assert.Equal(HttpStatusCode.OK, first.Response.StatusCode);
        Assert.Equal(515, first.Body.GetProperty("totalCount").GetInt32());
        var groups = first.Body.GetProperty("groups").EnumerateArray().ToList();
        Assert.Equal(
            [("study_learning_record", 260), ("interview_report", 255)],
            groups.Select(group => (group.GetProperty("type").GetString()!, group.GetProperty("count").GetInt32())).ToList());
        var items = first.Body.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(50, items.Count);
        Assert.True(first.Body.GetProperty("hasMore").GetBoolean());
        for (var index = 0; index < items.Count; index++)
        {
            var expectedType = index % 2 == 0 ? "study_learning_record" : "interview_report";
            Assert.Equal(expectedType, items[index].GetProperty("type").GetString());
        }

        Assert.Equal("Record 259", items[0].GetProperty("title").GetString());
        Assert.Equal("Role 254", items[1].GetProperty("title").GetString());

        var second = await SearchAsync(client, "?q=zqexact&limit=50&offset=0");
        Assert.Equal(first.Text, second.Text);

        var slice = await SearchAsync(client, "?q=zqexact&limit=50&offset=200");
        Assert.Equal(HttpStatusCode.OK, slice.Response.StatusCode);
        var sliceItems = slice.Body.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(50, sliceItems.Count);
        Assert.True(slice.Body.GetProperty("hasMore").GetBoolean());
        Assert.Equal(50, sliceItems.Select(item => item.GetProperty("id").GetString()).Distinct(StringComparer.Ordinal).Count());
        for (var index = 0; index < sliceItems.Count; index++)
        {
            var expectedType = index % 2 == 0 ? "study_learning_record" : "interview_report";
            Assert.Equal(expectedType, sliceItems[index].GetProperty("type").GetString());
        }

        var reportsOnly = await SearchAsync(client, "?q=zqexact&type=interview_report&limit=50&offset=200");
        Assert.Equal(255, reportsOnly.Body.GetProperty("totalCount").GetInt32());
        Assert.Equal(50, reportsOnly.Body.GetProperty("items").GetArrayLength());
        Assert.True(reportsOnly.Body.GetProperty("hasMore").GetBoolean());
    }

    [Fact]
    public async Task User_content_search_is_read_only_and_does_not_log_query_or_snippets()
    {
        var logs = new CapturingLoggerProvider();
        var ai = new FakeAiProvider();
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage())
            .WithWebHostBuilder(builder => builder.ConfigureLogging(logging =>
            {
                logging.SetMinimumLevel(LogLevel.Information);
                logging.AddProvider(logs);
            }));
        var email = UniqueEmail("search-user-readonly");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var workspace = Guid.NewGuid();
        var lesson = Guid.NewGuid();
        var marker = $"zquserlogmarker-{Guid.NewGuid():N}";
        var at = new DateTimeOffset(2026, 12, 20, 15, 0, 0, TimeSpan.Zero);
        await WithUserDbAsync(userId, async db =>
        {
            db.StudyWorkspaces.Add(NewWorkspace(userId, workspace, $"Workspace {marker}", "Mission", string.Empty, null, null, at));
            db.StudyLessons.Add(NewLesson(userId, workspace, lesson, $"Lesson {marker}", "Win", "Body", at));
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var before = await TableSnapshotAsync(userId);
        var result = await SearchAsync(client, $"?q={marker}");
        var after = await TableSnapshotAsync(userId);

        Assert.Equal(HttpStatusCode.OK, result.Response.StatusCode);
        Assert.Equal(2, result.Body.GetProperty("totalCount").GetInt32());
        Assert.Equal(before, after);
        Assert.Equal(0, ai.CallCount);
        Assert.DoesNotContain(logs.Messages, message => message.Contains(marker, StringComparison.OrdinalIgnoreCase));
    }

    private static JsonElement FindItem(IReadOnlyList<JsonElement> items, string id) =>
        Assert.Single(items, item => item.GetProperty("id").GetString() == id);

    private static async Task<(HttpResponseMessage Response, JsonElement Body, string Text)> SearchAsync(
        HttpClient client,
        string query)
    {
        var response = await client.GetAsync($"/api/v1/search{query}", Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        var body = string.IsNullOrWhiteSpace(text)
            ? default
            : JsonDocument.Parse(text).RootElement.Clone();
        return (response, body, text);
    }

    private static void AssertItemKeys(JsonElement item)
    {
        var keys = item.EnumerateObject().Select(property => property.Name).OrderBy(name => name, StringComparer.Ordinal).ToList();
        Assert.Equal(ItemKeys.OrderBy(name => name, StringComparer.Ordinal).ToList(), keys);
    }

    private static void AssertEnvelope(JsonElement body, int expectedLimit, int expectedOffset)
    {
        var properties = body.EnumerateObject().Select(property => property.Name).OrderBy(name => name, StringComparer.Ordinal).ToList();
        Assert.Equal(
            new[] { "groups", "hasMore", "items", "limit", "offset", "totalCount" },
            properties);
        Assert.Equal(expectedLimit, body.GetProperty("limit").GetInt32());
        Assert.Equal(expectedOffset, body.GetProperty("offset").GetInt32());
        var items = body.GetProperty("items").EnumerateArray().ToList();
        var groups = body.GetProperty("groups").EnumerateArray().ToList();
        Assert.All(items, AssertItemKeys);
        Assert.All(groups, group =>
        {
            Assert.Equal(
                new[] { "count", "type" },
                group.EnumerateObject().Select(property => property.Name).OrderBy(name => name, StringComparer.Ordinal));
        });
        var total = groups.Sum(group => group.GetProperty("count").GetInt32());
        Assert.Equal(total, body.GetProperty("totalCount").GetInt32());
        Assert.Equal(
            body.GetProperty("offset").GetInt32() + items.Count < total,
            body.GetProperty("hasMore").GetBoolean());
    }

    private static List<string> CommandMessages(CapturingLoggerProvider logs) =>
        logs.Messages
            .Where(message => message.Contains("Executed DbCommand", StringComparison.Ordinal)
                || message.Contains("Executing DbCommand", StringComparison.Ordinal))
            .ToList();

    private static bool ContainsAny(string message, IEnumerable<string> values) =>
        values.Any(value => message.Contains(value, StringComparison.OrdinalIgnoreCase));

    private async Task<Guid> UserIdAsync(string email)
    {
        await using var db = factory.CreateDbContext();
        return await db.Users
            .Where(row => row.Email == email)
            .Select(row => row.Id)
            .SingleAsync(Ct);
    }

    private async Task<TableSnapshot> TableSnapshotAsync(Guid userId)
    {
        using (ApiFactory.UserScope(userId))
        await using (var db = factory.CreateDbContextForUser(userId))
        {
            return new TableSnapshot(
                await db.StudyWorkspaces.CountAsync(Ct),
                await db.StudyLessons.CountAsync(Ct),
                await db.StudyResources.CountAsync(Ct),
                await db.StudyLearningRecords.CountAsync(Ct),
                await db.StudyReferenceDocs.CountAsync(Ct),
                await db.Interviews.CountAsync(Ct),
                await db.InterviewReports.CountAsync(Ct),
                await db.AiUsageLedger.CountAsync(Ct),
                await db.AuditEvents.CountAsync(Ct));
        }
    }

    private async Task<T> WithUserDbAsync<T>(Guid userId, Func<AppDbContext, Task<T>> action)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        return await action(db);
    }

    private async Task<(Guid ProfileId, Guid VersionId, int VersionNumber, string RubricVersion)> CurrentProfileAsync(
        string profileKey)
    {
        await using var db = factory.CreateDbContext();
        var profile = await db.CareerProfiles.AsNoTracking().SingleAsync(row => row.ProfileKey == profileKey, Ct);
        var version = await db.CareerProfileVersions.AsNoTracking().SingleAsync(
            row => row.CareerProfileId == profile.Id && row.VersionNumber == profile.CurrentVersionNumber,
            Ct);
        return (profile.Id, version.Id, version.VersionNumber, version.RubricVersion);
    }

    private async Task<string> CompetencyDisplayNameAsync(Guid versionId, string competencyKey)
    {
        await using var db = factory.CreateDbContext();
        return await db.ProfileCompetencies
            .AsNoTracking()
            .Where(row => row.CareerProfileVersionId == versionId && row.Competency.CompetencyKey == competencyKey)
            .Select(row => row.Competency.DisplayName)
            .SingleAsync(Ct);
    }

    private static StudyWorkspace NewWorkspace(
        Guid userId,
        Guid id,
        string topic,
        string mission,
        string notes,
        Guid? profileId,
        string? competencyKey,
        DateTimeOffset updatedAt) => new()
    {
        UserId = userId,
        Id = id,
        Topic = topic,
        MissionMarkdown = mission,
        NotesMarkdown = notes,
        CareerProfileId = profileId,
        CompetencyKey = competencyKey,
        CreatedAt = updatedAt,
        UpdatedAt = updatedAt,
    };

    private static StudyLesson NewLesson(
        Guid userId,
        Guid workspaceId,
        Guid id,
        string title,
        string oneWin,
        string body,
        DateTimeOffset updatedAt,
        string quiz = "[]",
        string citations = "[]",
        string followUp = "",
        string promptVersion = "test",
        string modelId = "test",
        string inputHash = "test") => new()
    {
        UserId = userId,
        Id = id,
        StudyWorkspaceId = workspaceId,
        LessonNumber = 1,
        Title = title,
        MissionTie = "Tie",
        OneWin = oneWin,
        BodyMarkdown = body,
        PrimaryResourceId = null,
        Citations = citations,
        FollowUpReminder = followUp,
        Quiz = quiz,
        PromptVersion = promptVersion,
        ModelId = modelId,
        InputHash = inputHash,
        CreatedAt = updatedAt,
        UpdatedAt = updatedAt,
    };

    private static StudyResource NewResource(
        Guid userId,
        Guid workspaceId,
        Guid id,
        string title,
        string notes,
        string? url,
        DateTimeOffset updatedAt) => new()
    {
        UserId = userId,
        Id = id,
        StudyWorkspaceId = workspaceId,
        Kind = "knowledge",
        Title = title,
        Url = url,
        Notes = notes,
        CreatedAt = updatedAt,
        UpdatedAt = updatedAt,
    };

    private static StudyLearningRecord NewRecord(
        Guid userId,
        Guid workspaceId,
        Guid id,
        string title,
        string body,
        DateTimeOffset updatedAt) => new()
    {
        UserId = userId,
        Id = id,
        StudyWorkspaceId = workspaceId,
        Title = title,
        BodyMarkdown = body,
        CreatedAt = updatedAt,
        UpdatedAt = updatedAt,
    };

    private static StudyReferenceDoc NewReference(
        Guid userId,
        Guid workspaceId,
        Guid id,
        string title,
        string body,
        string citations,
        DateTimeOffset updatedAt) => new()
    {
        UserId = userId,
        Id = id,
        StudyWorkspaceId = workspaceId,
        Title = title,
        BodyMarkdown = body,
        Citations = citations,
        PromptVersion = "test",
        ModelId = "test",
        InputHash = "test",
        CreatedAt = updatedAt,
        UpdatedAt = updatedAt,
    };

    private static Interview NewInterview(
        Guid userId,
        Guid id,
        Guid profileId,
        Guid versionId,
        int versionNumber,
        string rubricVersion,
        string status,
        string targetRoleTitle,
        string careerProfileKey,
        DateTimeOffset? endedAt,
        DateTimeOffset createdAt) => new()
    {
        UserId = userId,
        Id = id,
        Status = status,
        CareerProfileKey = careerProfileKey,
        CareerProfileId = profileId,
        CareerProfileVersionId = versionId,
        ProfileVersionNumber = versionNumber,
        RubricVersion = rubricVersion,
        Mode = "interview",
        Channel = "text",
        TargetLevel = "mid",
        StartingLevel = "mid",
        TargetRoleTitle = targetRoleTitle,
        DurationLimitMinutes = 30,
        Plan = "{}",
        ActiveSeconds = 0,
        ReservationSpendBaselinePhp = 0m,
        LastCheckpointAt = createdAt,
        StartedAt = createdAt,
        EndedAt = endedAt,
        CreatedAt = createdAt,
        UpdatedAt = createdAt,
    };

    private static InterviewReport NewReport(
        Guid userId,
        Guid interviewId,
        int version,
        string status,
        string? report,
        DateTimeOffset createdAt) => new()
    {
        UserId = userId,
        Id = Guid.NewGuid(),
        InterviewId = interviewId,
        Version = version,
        Status = status,
        Report = report,
        CoveragePartial = false,
        AssessedLevel = status == ReportStatuses.Completed ? "mid" : null,
        ModelId = "test-economy",
        PromptVersion = "report-1",
        CreatedAt = createdAt,
        UpdatedAt = createdAt,
    };

    private static string BuildReport(
        string[]? strengths = null,
        string[]? weaknesses = null,
        string? recommendedPractice = null,
        (string DisplayName, string Evidence)[]? dimensions = null,
        (string Title, string Activity, string Rationale)[]? recommendations = null) =>
        JsonSerializer.Serialize(new
        {
            overall = 8.5m,
            assessedLevel = "mid",
            dimensions = (dimensions ?? []).Select(dimension => new
            {
                key = "technical_accuracy",
                displayName = dimension.DisplayName,
                score = 8,
                assessed = true,
                weight = 0.2m,
                evidence = dimension.Evidence,
            }).ToArray(),
            strengths = strengths ?? [],
            weaknesses = weaknesses ?? [],
            improvedAnswers = new[] { new { turnId = Guid.NewGuid(), example = "improved-secret-marker" } },
            recommendedPractice = recommendedPractice ?? string.Empty,
            coverage = new
            {
                coveredCompetencies = new[] { "covered-secret" },
                missedCompetencies = new[] { "missed-secret" },
            },
            recommendations = (recommendations ?? []).Select(recommendation => new
            {
                competencyKey = "dotnet.async-concurrency",
                skillKey = (string?)null,
                title = recommendation.Title,
                activity = recommendation.Activity,
                rationale = recommendation.Rationale,
            }).ToArray(),
        });

    private static string SecretHash(string marker) => (marker + new string('x', 64))[..64];

    private static string UniqueEmail(string prefix) => $"{prefix}-{Guid.NewGuid():N}@example.test";

    private sealed record TableSnapshot(
        int Workspaces,
        int Lessons,
        int Resources,
        int Records,
        int References,
        int Interviews,
        int Reports,
        int Ledger,
        int Audit);
}
