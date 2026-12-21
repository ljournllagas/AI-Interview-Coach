using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Search;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace InterviewCoach.IntegrationTests.Search;

[Collection("api")]
public sealed class SearchEndpointTests(ApiFactory factory)
{
    private const string CurrentConsent = "2026-12-21-study-focus";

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
            Assert.True(
                result.Body.GetProperty("totalCount").GetInt32() < 50,
                $"Expected literal '{literal}' not to act as a wildcard.");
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
