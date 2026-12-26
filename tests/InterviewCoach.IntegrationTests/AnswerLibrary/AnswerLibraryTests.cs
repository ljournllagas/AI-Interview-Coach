using System.Net;
using System.Text.Json;
using InterviewCoach.Application.AnswerCoach;
using InterviewCoach.Application.AnswerLibrary;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.AnswerCoach;
using InterviewCoach.Domain.Coding;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.PrepBank;
using InterviewCoach.Domain.PrepBriefs;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace InterviewCoach.IntegrationTests.AnswerLibrary;

[Collection("api-study")]
public sealed class AnswerLibraryTests(ApiFactory factory) : IAsyncLifetime
{
    private const string BasePath = "/api/v1/answer-library";
    private const string Dotnet = "dotnet-backend-engineer";
    private const string AiEngineer = "ai-engineer";
    private const string PrepCompetency = "dotnet.csharp-type-system";
    private const string DrillId = "ai-rag-retrieval-quality";

    private static readonly DateTimeOffset Base = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    private static readonly string[] TopLevelProperties =
    [
        "answerCoach",
        "codingAttempts",
        "counts",
        "interviewAnswers",
        "practiceDrills",
        "prepBank",
    ];

    private static readonly string[] CountsProperties =
    [
        "answerCoach",
        "codingAttempt",
        "interview",
        "practiceDrill",
        "prepBank",
        "total",
    ];

    private static readonly string[] PrepBankProperties =
    [
        "answerDraft",
        "competencyDisplayName",
        "competencyKey",
        "deepLink",
        "profileDisplayName",
        "profileKey",
        "question",
        "questionId",
        "rating",
        "saved",
        "updatedAt",
    ];

    private static readonly string[] PracticeDrillProperties =
    [
        "answer",
        "competencyDisplayName",
        "competencyKey",
        "deepLink",
        "drillId",
        "improvedAnswer",
        "originalAnswer",
        "profileDisplayName",
        "profileKey",
        "question",
        "sourceDeepLink",
        "sourceInterviewId",
        "sourcePrepBriefId",
        "sourceKind",
        "status",
        "updatedAt",
    ];

    private static readonly string[] InterviewAnswerProperties =
    [
        "answer",
        "answeredAt",
        "competencyDisplayName",
        "competencyKey",
        "deepLink",
        "interviewId",
        "interviewStatus",
        "profileDisplayName",
        "profileKey",
        "question",
        "sequence",
        "turnId",
    ];

    private static readonly string[] CodingAttemptProperties =
    [
        "attemptId",
        "challengeKey",
        "challengeTitle",
        "createdAt",
        "deepLink",
        "language",
        "passedTests",
        "profileDisplayName",
        "profileKey",
        "status",
        "totalTests",
    ];

    private static readonly string[] AnswerCoachProperties =
    [
        "answer",
        "competencyDisplayName",
        "competencyKey",
        "deepLink",
        "evaluatedAt",
        "id",
        "improvedAnswer",
        "profileDisplayName",
        "profileKey",
        "question",
        "source",
        "sourceItemId",
    ];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await CleanupAsync();

    public async ValueTask DisposeAsync() => await CleanupAsync();

    [Fact]
    public async Task Signed_out_is_401_onboarding_is_403_and_limited_or_outdated_consent_reads()
    {
        using var host = factory.WithConfig();
        var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(BasePath, Ct)).StatusCode);

        var onboardingEmail = UniqueEmail("library-onboarding");
        var (onboardingClient, _) = await ApiClient.SignedInAsync(
            host,
            email: onboardingEmail,
            completeOnboarding: false);
        var blocked = await onboardingClient.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        var blockedBody = await ReadBodyAsync(blocked);
        Assert.Equal("ONBOARDING_REQUIRED", blockedBody.GetProperty("code").GetString());

        var (client, token, userId, _) = await SignedInAsync(host, "library-consent");
        var noKey = await client.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, noKey.StatusCode);
        AssertNoStore(noKey);

        var withdrawn = await ApiClient.SendAsync(client, HttpMethod.Delete, "/api/v1/settings/consent", token, null);
        Assert.Equal(HttpStatusCode.NoContent, withdrawn.StatusCode);
        var afterWithdraw = await client.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, afterWithdraw.StatusCode);
        AssertNoStore(afterWithdraw);

        await using (var db = factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync(
                $"""
                UPDATE app_settings
                SET ai_consent_version = 'old-version', ai_consent_at = now(), ai_consent_withdrawn_at = NULL
                WHERE user_id = {userId}
                """,
                Ct);
        }

        var outdated = await client.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, outdated.StatusCode);
        AssertNoStore(outdated);
    }

    [Fact]
    public async Task Get_ignores_query_string_sets_no_store_and_needs_no_antiforgery()
    {
        using var host = factory.WithConfig();
        var (client, _, userId, _) = await SignedInAsync(host, "library-query");
        await WithUserDbAsync(userId, async db =>
        {
            db.CodingAttempts.Add(new CodingAttempt
            {
                Id = Guid.NewGuid(),
                ChallengeKey = "removed-challenge",
                Language = "python",
                CareerProfileKey = Dotnet,
                Code = "code",
                Status = "passed",
                PassedTests = 4,
                TotalTests = 4,
                Result = "{}",
                CreatedAt = Base,
            });
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var plain = await client.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, plain.StatusCode);
        AssertNoStore(plain);
        var plainBody = await plain.Content.ReadAsStringAsync(Ct);

        var withQuery = await client.GetAsync($"{BasePath}?foo=bar&limit=1&source=interview", Ct);
        Assert.Equal(HttpStatusCode.OK, withQuery.StatusCode);
        AssertNoStore(withQuery);
        Assert.Equal(plainBody, await withQuery.Content.ReadAsStringAsync(Ct));
        Assert.DoesNotContain("CSRF", plainBody, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Fresh_user_returns_empty_payload_with_zero_counts()
    {
        using var host = factory.WithConfig();
        var (client, _, _, email) = await SignedInAsync(host, "library-fresh");

        var response = await client.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertNoStore(response);
        var text = await response.Content.ReadAsStringAsync(Ct);
        var body = JsonDocument.Parse(text).RootElement;

        AssertPropertySet(body, TopLevelProperties);
        var counts = body.GetProperty("counts");
        AssertPropertySet(counts, CountsProperties);
        foreach (var name in CountsProperties)
        {
            Assert.Equal(0, counts.GetProperty(name).GetInt32());
        }

        foreach (var arrayName in new[] { "prepBank", "practiceDrills", "interviewAnswers", "codingAttempts", "answerCoach" })
        {
            Assert.Equal(0, body.GetProperty(arrayName).GetArrayLength());
        }

        Assert.DoesNotContain("userId", text, StringComparison.Ordinal);
        Assert.DoesNotContain("email", text, StringComparison.Ordinal);
        Assert.DoesNotContain(email, text, StringComparison.Ordinal);
        Assert.DoesNotContain("otherUser", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Prep_bank_items_include_resolvable_progress_exclude_cleared_and_stale_clip_and_cap_with_order_and_links()
    {
        using var host = factory.WithConfig();
        var (client, _, userId, _) = await SignedInAsync(host, "library-prep");
        var bank = await GetBankAsync(client, Dotnet);
        var profile = await ProfileAsync(Dotnet);
        var aiBank = await GetBankAsync(client, AiEngineer);
        var aiProfile = await ProfileAsync(AiEngineer);
        var displayName = profile.DisplayName;
        var longDraft = "Long draft " + new string('x', 260) + "\n\nsecond\tline";

        var qualifying = new List<(string ProfileKey, string QuestionId, DateTimeOffset UpdatedAt)>();
        await WithUserDbAsync(userId, async db =>
        {
            for (var index = 0; index <= 24; index++)
            {
                var item = bank.Items[index];
                var updatedAt = index switch
                {
                    0 => Base.AddMinutes(10),
                    1 => Base.AddMinutes(9),
                    2 => Base.AddMinutes(8),
                    3 => Base.AddMinutes(8),
                    4 => Base.AddMinutes(7),
                    _ => Base.AddMinutes(6 - (index - 5)),
                };
                var row = new PrepBankProgress
                {
                    Id = Guid.NewGuid(),
                    ProfileKey = Dotnet,
                    ProfileVersion = bank.Version,
                    QuestionId = item.Id,
                    CompetencyKey = item.CompetencyKey,
                    Rating = null,
                    AnswerDraft = $"Draft {index}",
                    Saved = false,
                    CreatedAt = Base,
                    UpdatedAt = updatedAt,
                };
                switch (index)
                {
                    case 0:
                        row.AnswerDraft = "Draft only marker";
                        break;
                    case 1:
                        row.Rating = "needs-practice";
                        row.RatedAt = Base;
                        row.AnswerDraft = null;
                        break;
                    case 2:
                        row.Rating = "got-it";
                        row.RatedAt = Base;
                        row.AnswerDraft = "  ";
                        break;
                    case 3:
                        row.AnswerDraft = null;
                        row.Saved = true;
                        break;
                    case 4:
                        row.AnswerDraft = longDraft;
                        row.Saved = true;
                        break;
                }

                db.PrepBankProgress.Add(row);
                qualifying.Add((Dotnet, item.Id, updatedAt));
            }

            db.PrepBankProgress.Add(new PrepBankProgress
            {
                Id = Guid.NewGuid(),
                ProfileKey = AiEngineer,
                ProfileVersion = aiBank.Version,
                QuestionId = aiBank.Items[0].Id,
                CompetencyKey = aiBank.Items[0].CompetencyKey,
                AnswerDraft = "AI draft",
                Saved = true,
                CreatedAt = Base,
                UpdatedAt = Base.AddMinutes(8),
            });
            qualifying.Add((AiEngineer, aiBank.Items[0].Id, Base.AddMinutes(8)));

            db.PrepBankProgress.AddRange(
                new PrepBankProgress
                {
                    Id = Guid.NewGuid(),
                    ProfileKey = Dotnet,
                    ProfileVersion = bank.Version + 10,
                    QuestionId = bank.Items[25].Id,
                    CompetencyKey = bank.Items[25].CompetencyKey,
                    AnswerDraft = "Stale version marker",
                    Saved = true,
                    CreatedAt = Base,
                    UpdatedAt = Base.AddHours(5),
                },
                new PrepBankProgress
                {
                    Id = Guid.NewGuid(),
                    ProfileKey = Dotnet,
                    ProfileVersion = bank.Version,
                    QuestionId = bank.Items[26].Id,
                    CompetencyKey = bank.Items[26].CompetencyKey,
                    AnswerDraft = null,
                    Rating = null,
                    Saved = false,
                    CreatedAt = Base,
                    UpdatedAt = Base.AddHours(5),
                },
                new PrepBankProgress
                {
                    Id = Guid.NewGuid(),
                    ProfileKey = Dotnet,
                    ProfileVersion = bank.Version,
                    QuestionId = bank.Items[27].Id,
                    CompetencyKey = bank.Items[27].CompetencyKey,
                    AnswerDraft = " \t ",
                    Rating = null,
                    Saved = false,
                    CreatedAt = Base,
                    UpdatedAt = Base.AddHours(5),
                },
                new PrepBankProgress
                {
                    Id = Guid.NewGuid(),
                    ProfileKey = Dotnet,
                    ProfileVersion = bank.Version,
                    QuestionId = "dotnet-backend-engineer:missing-question:junior:1",
                    CompetencyKey = "dotnet.missing",
                    AnswerDraft = "Missing question marker",
                    Saved = true,
                    CreatedAt = Base,
                    UpdatedAt = Base.AddHours(5),
                },
                new PrepBankProgress
                {
                    Id = Guid.NewGuid(),
                    ProfileKey = "unknown-profile",
                    ProfileVersion = bank.Version,
                    QuestionId = "unknown:question",
                    CompetencyKey = "unknown.competency",
                    AnswerDraft = "Unknown profile marker",
                    Saved = true,
                    CreatedAt = Base,
                    UpdatedAt = Base.AddHours(5),
                });
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var response = await client.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertNoStore(response);
        var text = await response.Content.ReadAsStringAsync(Ct);
        var body = JsonDocument.Parse(text).RootElement;
        var counts = body.GetProperty("counts");
        Assert.Equal(qualifying.Count, counts.GetProperty("prepBank").GetInt32());
        Assert.Equal(qualifying.Count, counts.GetProperty("total").GetInt32());
        var items = body.GetProperty("prepBank");
        Assert.Equal(AnswerLibraryRules.MaxItemsPerSource, items.GetArrayLength());

        var expectedOrder = qualifying
            .OrderByDescending(row => row.UpdatedAt)
            .ThenBy(row => row.ProfileKey, StringComparer.Ordinal)
            .ThenBy(row => row.QuestionId, StringComparer.Ordinal)
            .Take(AnswerLibraryRules.MaxItemsPerSource)
            .Select(row => (row.ProfileKey, row.QuestionId))
            .ToList();
        Assert.Equal(
            expectedOrder,
            items.EnumerateArray()
                .Select(item => (item.GetProperty("profileKey").GetString()!, item.GetProperty("questionId").GetString()!))
                .ToList());

        foreach (var item in items.EnumerateArray())
        {
            AssertPropertySet(item, PrepBankProperties);
        }

        var draftOnly = SingleBy(items, "questionId", bank.Items[0].Id);
        Assert.Equal(Dotnet, draftOnly.GetProperty("profileKey").GetString());
        Assert.Equal(displayName, draftOnly.GetProperty("profileDisplayName").GetString());
        Assert.Equal(bank.Items[0].CompetencyKey, draftOnly.GetProperty("competencyKey").GetString());
        Assert.Equal(bank.Items[0].CompetencyDisplayName, draftOnly.GetProperty("competencyDisplayName").GetString());
        Assert.Equal(AnswerLibraryRules.ClipTitle(bank.Items[0].Question), draftOnly.GetProperty("question").GetString());
        Assert.Equal("Draft only marker", draftOnly.GetProperty("answerDraft").GetString());
        Assert.Equal(JsonValueKind.Null, draftOnly.GetProperty("rating").ValueKind);
        Assert.False(draftOnly.GetProperty("saved").GetBoolean());
        Assert.Equal(Base.AddMinutes(10), draftOnly.GetProperty("updatedAt").GetDateTimeOffset());
        Assert.Equal(
            $"/drills?profile={Esc(Dotnet)}&competency={Esc(bank.Items[0].CompetencyKey)}&question={Esc(bank.Items[0].Id)}#prep-bank",
            draftOnly.GetProperty("deepLink").GetString());

        var ratingOnly = SingleBy(items, "questionId", bank.Items[1].Id);
        Assert.Equal("needs-practice", ratingOnly.GetProperty("rating").GetString());
        Assert.Equal(string.Empty, ratingOnly.GetProperty("answerDraft").GetString());

        var ratingWithBlankDraft = SingleBy(items, "questionId", bank.Items[2].Id);
        Assert.Equal("got-it", ratingWithBlankDraft.GetProperty("rating").GetString());
        Assert.Equal(string.Empty, ratingWithBlankDraft.GetProperty("answerDraft").GetString());

        var savedOnly = SingleBy(items, "questionId", bank.Items[3].Id);
        Assert.True(savedOnly.GetProperty("saved").GetBoolean());
        Assert.Equal(JsonValueKind.Null, savedOnly.GetProperty("rating").ValueKind);
        Assert.Equal(string.Empty, savedOnly.GetProperty("answerDraft").GetString());

        var longDraftItem = SingleBy(items, "questionId", bank.Items[4].Id);
        var clippedDraft = longDraftItem.GetProperty("answerDraft").GetString()!;
        Assert.Equal(AnswerLibraryRules.ClipPreview(longDraft), clippedDraft);
        Assert.EndsWith("…", clippedDraft);
        Assert.True(clippedDraft.EnumerateRunes().Count() <= 240);
        Assert.DoesNotContain("\n", clippedDraft, StringComparison.Ordinal);

        var longQuestionItem = bank.Items[10];
        var longQuestion = SingleBy(items, "questionId", longQuestionItem.Id);
        var clippedQuestion = longQuestion.GetProperty("question").GetString()!;
        Assert.Equal(AnswerLibraryRules.ClipTitle(longQuestionItem.Question), clippedQuestion);
        Assert.EndsWith("…", clippedQuestion);
        Assert.True(clippedQuestion.EnumerateRunes().Count() <= 120);

        Assert.DoesNotContain(bank.Items[25].Id, text, StringComparison.Ordinal);
        Assert.DoesNotContain(bank.Items[26].Id, text, StringComparison.Ordinal);
        Assert.DoesNotContain(bank.Items[27].Id, text, StringComparison.Ordinal);
        Assert.DoesNotContain("dotnet-backend-engineer:missing-question:junior:1", text, StringComparison.Ordinal);
        Assert.DoesNotContain("unknown-profile", text, StringComparison.Ordinal);
        Assert.Equal(aiProfile.DisplayName, SingleBy(items, "questionId", aiBank.Items[0].Id).GetProperty("profileDisplayName").GetString());
    }

    [Fact]
    public async Task Practice_drills_include_answered_and_evaluated_with_previews_status_source_links_order_and_cap()
    {
        using var host = factory.WithConfig();
        var (client, _, userId, _) = await SignedInAsync(host, "library-drills");
        var emailB = UniqueEmail("library-drills-b");
        await ApiClient.SignedInAsync(host, email: emailB);
        var otherUserId = await UserIdAsync(emailB);

        var profile = await ProfileAsync(Dotnet);
        var aiProfile = await ProfileAsync(AiEngineer);
        var bank = await GetBankAsync(client, Dotnet);
        var dotnetCompetency = bank.Items[0].CompetencyKey;
        var dotnetCompetencyDisplay = await CompetencyDisplayNameAsync(profile.VersionId, dotnetCompetency);
        var aiDisplay = aiProfile.DisplayName;

        var baseInterviewId = Id(9001);
        var baseTurnId = Id(9101);
        var longTurnId = Id(9102);
        var blankTurnId = Id(9103);
        var longSourceAnswer = "Source answer " + new string('s', 260) + "\n\nwith space";
        var longQuestion = "Drill question " + new string('q', 140) + "?";
        var longAnswer = "Drill answer " + new string('a', 260) + "\nnext";
        var longImproved = "Stronger answer " + new string('i', 260) + "\ntail";

        var aiInterviewId = Id(9002);
        var aiTurnId = Id(9104);
        var unknownProfileInterviewId = Id(9003);
        var unknownProfileTurnId = Id(9105);

        var bInterviewId = Id(9004);
        var bTurnId = Id(9106);

        var qualifying = new List<(Guid Id, DateTimeOffset UpdatedAt)>();
        Guid crossTurnDrillId = Guid.Empty;
        Guid hiddenBriefDrillId = Guid.Empty;
        Guid jobIdA = Guid.Empty;
        Guid briefIdA = Guid.Empty;
        Guid briefIdB = Guid.Empty;
        var drillIds = new Dictionary<string, Guid>();

        await WithUserDbAsync(userId, async db =>
        {
            db.Interviews.AddRange(
                BuildInterview(profile, "ended", Base, id: baseInterviewId),
                BuildInterview(aiProfile, "ended", Base, id: aiInterviewId),
                BuildInterview(profile, "active", Base, careerProfileKey: "unknown-profile-key", id: unknownProfileInterviewId));
            await db.SaveChangesAsync(Ct);

            db.InterviewTurns.AddRange(
                BuildTurn(baseInterviewId, 1, "Source question one", "Source turn answer", dotnetCompetency, Base, Base, baseTurnId),
                BuildTurn(baseInterviewId, 2, "Source question two", longSourceAnswer, dotnetCompetency, Base, Base, longTurnId),
                BuildTurn(baseInterviewId, 3, "Source question three", "   \t\n", dotnetCompetency, Base, Base, blankTurnId),
                BuildTurn(aiInterviewId, 1, "AI source question", "AI source answer", dotnetCompetency, Base, Base, aiTurnId),
                BuildTurn(unknownProfileInterviewId, 1, "Unknown source question", "Unknown source answer", dotnetCompetency, Base, Base, unknownProfileTurnId));
            await db.SaveChangesAsync(Ct);

            (jobIdA, briefIdA) = await SeedPrepBriefAsync(db, profile, Base);

            var answered = BuildInterviewDrill(
                profile, baseInterviewId, baseTurnId, "answered", "Answered drill question", "Answered drill answer",
                dotnetCompetency, Base.AddHours(3), id: Id(1001));
            db.PracticeDrills.Add(answered);
            drillIds["answered"] = answered.Id;
            qualifying.Add((answered.Id, answered.UpdatedAt));

            var evaluatedLong = BuildInterviewDrill(
                profile, baseInterviewId, longTurnId, "evaluated", longQuestion, longAnswer, dotnetCompetency,
                Base.AddHours(2).AddMinutes(59), EvaluationJson(longImproved), Id(1002));
            db.PracticeDrills.Add(evaluatedLong);
            drillIds["evaluated_long"] = evaluatedLong.Id;
            qualifying.Add((evaluatedLong.Id, evaluatedLong.UpdatedAt));

            var malformedValues = new[]
            {
                "[]",
                "null",
                "\"text\"",
                "{}",
                "{\"improvedAnswer\":{}}",
            };
            for (var index = 0; index < malformedValues.Length; index++)
            {
                var malformed = BuildInterviewDrill(
                    profile, baseInterviewId, baseTurnId, "evaluated", $"Malformed drill {index}", $"Malformed answer {index}",
                    dotnetCompetency,
                    index < 2 ? Base.AddHours(2).AddMinutes(58) : Base.AddHours(2).AddMinutes(56),
                    malformedValues[index],
                    Id(1003 + index));
                db.PracticeDrills.Add(malformed);
                drillIds[$"malformed_{index}"] = malformed.Id;
                qualifying.Add((malformed.Id, malformed.UpdatedAt));
            }

            var crossTurn = BuildInterviewDrill(
                profile, baseInterviewId, baseTurnId, "evaluated", "Cross turn drill", "Cross turn answer",
                dotnetCompetency, Base.AddHours(2).AddMinutes(53), EvaluationJson("Cross turn stronger"), Id(1008));
            db.PracticeDrills.Add(crossTurn);
            crossTurnDrillId = crossTurn.Id;
            drillIds["cross_turn"] = crossTurn.Id;
            qualifying.Add((crossTurn.Id, crossTurn.UpdatedAt));

            var blankTurn = BuildInterviewDrill(
                profile, baseInterviewId, blankTurnId, "evaluated", "Blank turn drill", "Blank turn answer",
                dotnetCompetency, Base.AddHours(2).AddMinutes(52), EvaluationJson("Blank turn stronger"), Id(1009));
            db.PracticeDrills.Add(blankTurn);
            drillIds["blank_turn"] = blankTurn.Id;
            qualifying.Add((blankTurn.Id, blankTurn.UpdatedAt));

            var prepAnswered = BuildPrepBriefDrill(
                profile, briefIdA, 0, "answered", "Prep brief answered question", "Prep brief answer",
                "prep-brief", Base.AddHours(2).AddMinutes(51), null, Id(1010));
            db.PracticeDrills.Add(prepAnswered);
            drillIds["prep_answered"] = prepAnswered.Id;
            qualifying.Add((prepAnswered.Id, prepAnswered.UpdatedAt));

            var prepEvaluated = BuildPrepBriefDrill(
                profile, briefIdA, 1, "evaluated", "Prep brief evaluated question", "Prep brief evaluated answer",
                "prep-brief", Base.AddHours(2).AddMinutes(50),
                EvaluationJson("Prep brief stronger"), Id(1011));
            db.PracticeDrills.Add(prepEvaluated);
            drillIds["prep_evaluated"] = prepEvaluated.Id;
            qualifying.Add((prepEvaluated.Id, prepEvaluated.UpdatedAt));

            var hiddenBrief = BuildPrepBriefDrill(
                profile, briefIdA, 2, "answered", "Hidden brief question", "Hidden brief answer",
                "prep-brief", Base.AddHours(2).AddMinutes(49), null, Id(1012));
            db.PracticeDrills.Add(hiddenBrief);
            hiddenBriefDrillId = hiddenBrief.Id;
            drillIds["hidden_brief"] = hiddenBrief.Id;
            qualifying.Add((hiddenBrief.Id, hiddenBrief.UpdatedAt));

            var aiSourced = BuildInterviewDrill(
                profile, aiInterviewId, aiTurnId, "answered", "AI sourced drill", "AI sourced answer",
                dotnetCompetency, Base.AddHours(2).AddMinutes(48), id: Id(1013));
            db.PracticeDrills.Add(aiSourced);
            drillIds["ai_sourced"] = aiSourced.Id;
            qualifying.Add((aiSourced.Id, aiSourced.UpdatedAt));

            var unknownProfile = BuildInterviewDrill(
                profile, unknownProfileInterviewId, unknownProfileTurnId, "answered", "Unknown profile drill",
                "Unknown profile answer", dotnetCompetency, Base.AddHours(2).AddMinutes(47), id: Id(1014));
            db.PracticeDrills.Add(unknownProfile);
            drillIds["unknown_profile"] = unknownProfile.Id;
            qualifying.Add((unknownProfile.Id, unknownProfile.UpdatedAt));

            var unknownCompetency = BuildInterviewDrill(
                profile, baseInterviewId, baseTurnId, "answered", "Unknown competency drill",
                "Unknown competency answer", "missing.competency", Base.AddHours(2).AddMinutes(46), id: Id(1015));
            db.PracticeDrills.Add(unknownCompetency);
            drillIds["unknown_competency"] = unknownCompetency.Id;
            qualifying.Add((unknownCompetency.Id, unknownCompetency.UpdatedAt));

            for (var index = 0; index < 8; index++)
            {
                var filler = BuildInterviewDrill(
                    profile, baseInterviewId, baseTurnId, "answered", $"Filler drill {index}", $"Filler answer {index}",
                    dotnetCompetency, Base.AddHours(1).AddMinutes(-index), id: Id(1100 + index));
                db.PracticeDrills.Add(filler);
                qualifying.Add((filler.Id, filler.UpdatedAt));
            }

            db.PracticeDrills.AddRange(
                BuildInterviewDrill(
                    profile, baseInterviewId, baseTurnId, "ready", "Ready drill", "Ready answer", dotnetCompetency,
                    Base.AddHours(4), id: Id(1016)),
                BuildInterviewDrill(
                    profile, baseInterviewId, baseTurnId, "answered", "Whitespace tab drill", "\t\n", dotnetCompetency,
                    Base.AddHours(4), id: Id(1017)),
                BuildInterviewDrill(
                    profile, baseInterviewId, baseTurnId, "evaluated", "Whitespace space drill", "   ", dotnetCompetency,
                    Base.AddHours(4), null, Id(1018)));
            await db.SaveChangesAsync(Ct);
            return true;
        });

        await WithUserDbAsync(otherUserId, async db =>
        {
            db.Interviews.Add(BuildInterview(profile, "ended", Base, id: bInterviewId));
            await db.SaveChangesAsync(Ct);
            db.InterviewTurns.Add(BuildTurn(bInterviewId, 1, "Other question", "OTHER-USER-TURN-MARKER", dotnetCompetency, Base, Base, bTurnId));
            await db.SaveChangesAsync(Ct);
            briefIdB = (await SeedPrepBriefAsync(db, profile, Base)).BriefId;
            db.PracticeDrills.Add(BuildInterviewDrill(
                profile, bInterviewId, bTurnId, "answered", "Other user drill", "Other user answer",
                dotnetCompetency, Base.AddHours(5), id: Id(1901)));
            db.PracticeDrills.Add(BuildPrepBriefDrill(
                profile, briefIdB, 0, "answered", "Other user brief drill", "Other user brief answer",
                "prep-brief", Base.AddHours(5), null, Id(1902)));
            await db.SaveChangesAsync(Ct);
            return true;
        });

        await using (var raw = factory.CreateDbContext())
        {
            await raw.Database.ExecuteSqlAsync(
                $"UPDATE practice_drills SET source_turn_id = {bTurnId} WHERE id = {crossTurnDrillId}",
                Ct);
            await raw.Database.ExecuteSqlAsync(
                $"UPDATE practice_drills SET source_prep_brief_id = {briefIdB} WHERE id = {hiddenBriefDrillId}",
                Ct);
        }

        var response = await client.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertNoStore(response);
        var text = await response.Content.ReadAsStringAsync(Ct);
        var body = JsonDocument.Parse(text).RootElement;
        var counts = body.GetProperty("counts");
        Assert.Equal(qualifying.Count, counts.GetProperty("practiceDrill").GetInt32());
        Assert.Equal(
            counts.GetProperty("prepBank").GetInt32()
            + counts.GetProperty("practiceDrill").GetInt32()
            + counts.GetProperty("interview").GetInt32()
            + counts.GetProperty("codingAttempt").GetInt32()
            + counts.GetProperty("answerCoach").GetInt32(),
            counts.GetProperty("total").GetInt32());
        var items = body.GetProperty("practiceDrills");
        Assert.Equal(AnswerLibraryRules.MaxItemsPerSource, items.GetArrayLength());

        var expectedOrder = qualifying
            .OrderByDescending(row => row.UpdatedAt)
            .ThenByDescending(row => row.Id)
            .Take(AnswerLibraryRules.MaxItemsPerSource)
            .Select(row => row.Id)
            .ToList();
        Assert.Equal(
            expectedOrder,
            items.EnumerateArray().Select(item => item.GetProperty("drillId").GetGuid()).ToList());

        foreach (var item in items.EnumerateArray())
        {
            AssertPropertySet(item, PracticeDrillProperties);
        }

        var answeredItem = SingleById(items, "drillId", drillIds["answered"]);
        Assert.Equal("interview", answeredItem.GetProperty("sourceKind").GetString());
        Assert.Equal(baseInterviewId, answeredItem.GetProperty("sourceInterviewId").GetGuid());
        Assert.Equal(JsonValueKind.Null, answeredItem.GetProperty("sourcePrepBriefId").ValueKind);
        Assert.Equal(Dotnet, answeredItem.GetProperty("profileKey").GetString());
        Assert.Equal(profile.DisplayName, answeredItem.GetProperty("profileDisplayName").GetString());
        Assert.Equal(dotnetCompetency, answeredItem.GetProperty("competencyKey").GetString());
        Assert.Equal(dotnetCompetencyDisplay, answeredItem.GetProperty("competencyDisplayName").GetString());
        Assert.Equal("Answered drill question", answeredItem.GetProperty("question").GetString());
        Assert.Equal("Answered drill answer", answeredItem.GetProperty("answer").GetString());
        Assert.Equal(JsonValueKind.Null, answeredItem.GetProperty("originalAnswer").ValueKind);
        Assert.Equal(JsonValueKind.Null, answeredItem.GetProperty("improvedAnswer").ValueKind);
        Assert.Equal("answered", answeredItem.GetProperty("status").GetString());
        Assert.Equal(Base.AddHours(3), answeredItem.GetProperty("updatedAt").GetDateTimeOffset());
        Assert.Equal($"/practice/{drillIds["answered"]:D}", answeredItem.GetProperty("deepLink").GetString());
        Assert.Equal(
            $"/interviews/{baseInterviewId:D}#report-questions",
            answeredItem.GetProperty("sourceDeepLink").GetString());

        var evaluatedItem = SingleById(items, "drillId", drillIds["evaluated_long"]);
        var clippedQuestion = evaluatedItem.GetProperty("question").GetString()!;
        var clippedAnswer = evaluatedItem.GetProperty("answer").GetString()!;
        Assert.Equal(AnswerLibraryRules.ClipTitle(longQuestion), clippedQuestion);
        Assert.EndsWith("…", clippedQuestion);
        Assert.True(clippedQuestion.EnumerateRunes().Count() <= 120);
        Assert.Equal(AnswerLibraryRules.ClipPreview(longAnswer), clippedAnswer);
        Assert.EndsWith("…", clippedAnswer);
        Assert.True(clippedAnswer.EnumerateRunes().Count() <= 240);
        Assert.Equal(
            AnswerLibraryRules.ClipPreview(longSourceAnswer),
            evaluatedItem.GetProperty("originalAnswer").GetString());
        Assert.EndsWith("…", evaluatedItem.GetProperty("originalAnswer").GetString());
        Assert.Equal(
            AnswerLibraryRules.ClipPreview(longImproved),
            evaluatedItem.GetProperty("improvedAnswer").GetString());
        Assert.EndsWith("…", evaluatedItem.GetProperty("improvedAnswer").GetString());
        Assert.Equal("evaluated", evaluatedItem.GetProperty("status").GetString());

        for (var index = 0; index < 5; index++)
        {
            var malformedItem = SingleById(items, "drillId", drillIds[$"malformed_{index}"]);
            Assert.Equal("evaluated", malformedItem.GetProperty("status").GetString());
            Assert.Equal(JsonValueKind.Null, malformedItem.GetProperty("improvedAnswer").ValueKind);
        }

        var crossTurnItem = SingleById(items, "drillId", drillIds["cross_turn"]);
        Assert.Equal(JsonValueKind.Null, crossTurnItem.GetProperty("originalAnswer").ValueKind);
        Assert.Equal("Cross turn stronger", crossTurnItem.GetProperty("improvedAnswer").GetString());
        Assert.Equal(
            $"/interviews/{baseInterviewId:D}#report-questions",
            crossTurnItem.GetProperty("sourceDeepLink").GetString());

        var blankTurnItem = SingleById(items, "drillId", drillIds["blank_turn"]);
        Assert.Equal(JsonValueKind.Null, blankTurnItem.GetProperty("originalAnswer").ValueKind);
        Assert.Equal("Blank turn stronger", blankTurnItem.GetProperty("improvedAnswer").GetString());

        var prepAnsweredItem = SingleById(items, "drillId", drillIds["prep_answered"]);
        Assert.Equal("prep_brief", prepAnsweredItem.GetProperty("sourceKind").GetString());
        Assert.Equal(JsonValueKind.Null, prepAnsweredItem.GetProperty("sourceInterviewId").ValueKind);
        Assert.Equal(briefIdA, prepAnsweredItem.GetProperty("sourcePrepBriefId").GetGuid());
        Assert.Equal("prep-brief", prepAnsweredItem.GetProperty("competencyKey").GetString());
        Assert.Equal("Prep brief question", prepAnsweredItem.GetProperty("competencyDisplayName").GetString());
        Assert.Equal(JsonValueKind.Null, prepAnsweredItem.GetProperty("originalAnswer").ValueKind);
        Assert.Equal(JsonValueKind.Null, prepAnsweredItem.GetProperty("improvedAnswer").ValueKind);
        Assert.Equal("answered", prepAnsweredItem.GetProperty("status").GetString());
        Assert.Equal(
            $"/job-descriptions/{jobIdA:D}#prep-brief",
            prepAnsweredItem.GetProperty("sourceDeepLink").GetString());

        var prepEvaluatedItem = SingleById(items, "drillId", drillIds["prep_evaluated"]);
        Assert.Equal("prep_brief", prepEvaluatedItem.GetProperty("sourceKind").GetString());
        Assert.Equal(briefIdA, prepEvaluatedItem.GetProperty("sourcePrepBriefId").GetGuid());
        Assert.Equal(
            $"/job-descriptions/{jobIdA:D}#prep-brief",
            prepEvaluatedItem.GetProperty("sourceDeepLink").GetString());
        Assert.Equal(JsonValueKind.Null, prepEvaluatedItem.GetProperty("originalAnswer").ValueKind);
        Assert.Equal("Prep brief stronger", prepEvaluatedItem.GetProperty("improvedAnswer").GetString());

        var hiddenBriefItem = SingleById(items, "drillId", drillIds["hidden_brief"]);
        Assert.Equal("prep_brief", hiddenBriefItem.GetProperty("sourceKind").GetString());
        Assert.Equal(briefIdB, hiddenBriefItem.GetProperty("sourcePrepBriefId").GetGuid());
        Assert.Equal(JsonValueKind.Null, hiddenBriefItem.GetProperty("sourceDeepLink").ValueKind);
        Assert.Equal("Prep brief question", hiddenBriefItem.GetProperty("competencyDisplayName").GetString());
        Assert.Equal(Dotnet, hiddenBriefItem.GetProperty("profileKey").GetString());

        var aiSourcedItem = SingleById(items, "drillId", drillIds["ai_sourced"]);
        Assert.Equal(AiEngineer, aiSourcedItem.GetProperty("profileKey").GetString());
        Assert.Equal(aiDisplay, aiSourcedItem.GetProperty("profileDisplayName").GetString());

        var unknownProfileItem = SingleById(items, "drillId", drillIds["unknown_profile"]);
        Assert.Equal("unknown-profile-key", unknownProfileItem.GetProperty("profileKey").GetString());
        Assert.Equal("unknown-profile-key", unknownProfileItem.GetProperty("profileDisplayName").GetString());

        var unknownCompetencyItem = SingleById(items, "drillId", drillIds["unknown_competency"]);
        Assert.Equal("missing.competency", unknownCompetencyItem.GetProperty("competencyKey").GetString());
        Assert.Equal("missing.competency", unknownCompetencyItem.GetProperty("competencyDisplayName").GetString());
        Assert.Equal(
            $"/interviews/{baseInterviewId:D}#report-questions",
            unknownCompetencyItem.GetProperty("sourceDeepLink").GetString());

        foreach (var excluded in new[] { Id(1016), Id(1017), Id(1018), Id(1901), Id(1902) })
        {
            Assert.DoesNotContain(excluded, items.EnumerateArray().Select(item => item.GetProperty("drillId").GetGuid()));
        }

        foreach (var forbidden in new[]
        {
            "\"evaluation\"", "\"modelId\"", "\"promptVersion\"", "\"evaluatedAt\"",
            "\"dimensions\"", "\"strengths\"", "\"weaknesses\"", "\"answerId\"", "\"questionType\"",
        })
        {
            Assert.DoesNotContain(forbidden, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Behavioral_interview_answers_show_their_display_names()
    {
        using var host = factory.WithConfig();
        var (client, _, userId, _) = await SignedInAsync(host, "library-behavioral");
        var profile = await ProfileAsync(Dotnet);
        await WithUserDbAsync(userId, async db =>
        {
            var interview = BuildInterview(profile, "ended", Base);
            db.Interviews.Add(interview);
            await db.SaveChangesAsync(Ct);
            db.InterviewTurns.AddRange(
                BuildTurn(interview.Id, 1, "Introduce yourself.", "I build APIs.", "behavioral.introduction", Base, Base),
                BuildTurn(interview.Id, 2, "Tell me about a conflict.", "We disagreed.", "behavioral.conflict", Base, Base));
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var response = await client.GetAsync(BasePath, Ct);

        var names = (await ApiClient.ReadJson(response)).GetProperty("interviewAnswers").EnumerateArray()
            .OrderBy(item => item.GetProperty("sequence").GetInt32())
            .Select(item => item.GetProperty("competencyDisplayName").GetString());
        Assert.Equal(["Introduction", "Behavioral: conflict"], names);
    }

    [Fact]
    public async Task Interview_answers_include_answered_turns_across_statuses_with_ended_report_links_order_and_cap()
    {
        using var host = factory.WithConfig();
        var (client, _, userId, _) = await SignedInAsync(host, "library-interviews");
        var profile = await ProfileAsync(Dotnet);
        var bank = await GetBankAsync(client, Dotnet);
        var competencyKey = bank.Items[0].CompetencyKey;
        var competencyDisplay = await CompetencyDisplayNameAsync(profile.VersionId, competencyKey);

        var qualifying = new List<(DateTimeOffset AnsweredAt, Guid InterviewId, int Sequence, Guid TurnId)>();
        var interviewIds = new Dictionary<string, Guid>();
        var turnIds = new Dictionary<string, Guid>();
        var longQuestion = "Interview question " + new string('q', 150) + "?";
        var longAnswer = "Interview answer " + new string('a', 270) + "\nnext";

        await WithUserDbAsync(userId, async db =>
        {
            var ended = BuildInterview(profile, "ended", Base, id: Id(2001));
            var expired = BuildInterview(profile, "expired", Base, id: Id(2002));
            var abandoned = BuildInterview(profile, "abandoned", Base, careerProfileKey: "unknown-profile-key", id: Id(2003));
            var active = BuildInterview(profile, "active", Base, id: Id(2004));
            db.Interviews.AddRange(ended, expired, abandoned, active);
            await db.SaveChangesAsync(Ct);

            var endedTurn = BuildTurn(
                ended.Id, 1, "Ended status question", "Ended status answer", competencyKey,
                Base.AddMinutes(50), null, Id(2101));
            db.InterviewTurns.Add(endedTurn);
            db.InterviewTurns.AddRange(
                BuildTurn(ended.Id, 2, "Blank answer", string.Empty, competencyKey, Base, Base, Id(2110)),
                BuildTurn(ended.Id, 3, "Whitespace answer", " \t\n ", competencyKey, Base, Base, Id(2111)),
                BuildTurn(ended.Id, 4, "Unanswered", null, competencyKey, Base, null, Id(2112)));
            for (var sequence = 5; sequence <= 22; sequence++)
            {
                var answeredAt = sequence is 5 or 6
                    ? Base.AddMinutes(-5)
                    : Base.AddMinutes(-sequence);
                db.InterviewTurns.Add(BuildTurn(
                    ended.Id,
                    sequence,
                    $"Bulk question {sequence}",
                    $"Bulk answer {sequence}",
                    competencyKey,
                    answeredAt,
                    answeredAt,
                    Id(2200 + sequence)));
            }

            var expiredTurn = BuildTurn(
                expired.Id, 1, "Expired question", "Expired answer", competencyKey,
                Base.AddMinutes(43), Base.AddMinutes(43), Id(2102));
            var unknownTurn = BuildTurn(
                abandoned.Id, 1, "Unknown profile question", "Unknown profile answer", competencyKey,
                Base.AddMinutes(43), Base.AddMinutes(43), Id(2103));
            var longTurn = BuildTurn(
                active.Id, 1, longQuestion, longAnswer, competencyKey,
                Base.AddMinutes(41), Base.AddMinutes(41), Id(2104));
            var fallbackTurn = BuildTurn(
                active.Id, 2, "Fallback competency question", "Fallback competency answer",
                "missing.competency", Base.AddMinutes(40), Base.AddMinutes(40), Id(2105));
            db.InterviewTurns.AddRange(expiredTurn, unknownTurn, longTurn, fallbackTurn);
            await db.SaveChangesAsync(Ct);

            interviewIds["ended"] = ended.Id;
            turnIds["ended"] = endedTurn.Id;
            turnIds["expired"] = expiredTurn.Id;
            turnIds["unknown"] = unknownTurn.Id;
            turnIds["long"] = longTurn.Id;
            turnIds["fallback"] = fallbackTurn.Id;
            qualifying.Add((Base.AddMinutes(50), ended.Id, 1, endedTurn.Id));
            for (var sequence = 5; sequence <= 22; sequence++)
            {
                var answeredAt = sequence is 5 or 6
                    ? Base.AddMinutes(-5)
                    : Base.AddMinutes(-sequence);
                qualifying.Add((answeredAt, ended.Id, sequence, Id(2200 + sequence)));
            }

            qualifying.Add((Base.AddMinutes(43), expired.Id, 1, expiredTurn.Id));
            qualifying.Add((Base.AddMinutes(43), abandoned.Id, 1, unknownTurn.Id));
            qualifying.Add((Base.AddMinutes(41), active.Id, 1, longTurn.Id));
            qualifying.Add((Base.AddMinutes(40), active.Id, 2, fallbackTurn.Id));
            return true;
        });

        var response = await client.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertNoStore(response);
        var text = await response.Content.ReadAsStringAsync(Ct);
        var body = JsonDocument.Parse(text).RootElement;
        var counts = body.GetProperty("counts");
        Assert.Equal(qualifying.Count, counts.GetProperty("interview").GetInt32());
        Assert.Equal(qualifying.Count, counts.GetProperty("total").GetInt32());
        var items = body.GetProperty("interviewAnswers");
        Assert.Equal(AnswerLibraryRules.MaxItemsPerSource, items.GetArrayLength());

        var expectedOrder = qualifying
            .OrderByDescending(row => row.AnsweredAt)
            .ThenBy(row => row.InterviewId)
            .ThenBy(row => row.Sequence)
            .ThenBy(row => row.TurnId)
            .Take(AnswerLibraryRules.MaxItemsPerSource)
            .Select(row => (row.InterviewId, row.TurnId))
            .ToList();
        Assert.Equal(
            expectedOrder,
            items.EnumerateArray()
                .Select(item => (
                    item.GetProperty("interviewId").GetGuid(),
                    item.GetProperty("turnId").GetGuid()))
                .ToList());

        foreach (var item in items.EnumerateArray())
        {
            AssertPropertySet(item, InterviewAnswerProperties);
        }

        var endedItem = SingleById(items, "turnId", turnIds["ended"]);
        Assert.Equal("ended", endedItem.GetProperty("interviewStatus").GetString());
        Assert.Equal($"/interviews/{interviewIds["ended"]:D}#review-{turnIds["ended"]:D}", endedItem.GetProperty("deepLink").GetString());
        Assert.Equal(Base.AddMinutes(50), endedItem.GetProperty("answeredAt").GetDateTimeOffset());
        Assert.Equal(profile.DisplayName, endedItem.GetProperty("profileDisplayName").GetString());
        Assert.Equal(competencyDisplay, endedItem.GetProperty("competencyDisplayName").GetString());

        var expiredItem = SingleById(items, "turnId", turnIds["expired"]);
        Assert.Equal("expired", expiredItem.GetProperty("interviewStatus").GetString());
        Assert.Equal($"/interviews/{Id(2002):D}", expiredItem.GetProperty("deepLink").GetString());
        Assert.Equal(Base.AddMinutes(43), expiredItem.GetProperty("answeredAt").GetDateTimeOffset());

        var unknownItem = SingleById(items, "turnId", turnIds["unknown"]);
        Assert.Equal("abandoned", unknownItem.GetProperty("interviewStatus").GetString());
        Assert.Equal($"/interviews/{Id(2003):D}", unknownItem.GetProperty("deepLink").GetString());
        Assert.Equal("unknown-profile-key", unknownItem.GetProperty("profileKey").GetString());
        Assert.Equal("unknown-profile-key", unknownItem.GetProperty("profileDisplayName").GetString());

        var longItem = SingleById(items, "turnId", turnIds["long"]);
        Assert.Equal("active", longItem.GetProperty("interviewStatus").GetString());
        Assert.Equal($"/interviews/{Id(2004):D}", longItem.GetProperty("deepLink").GetString());
        var clippedQuestion = longItem.GetProperty("question").GetString()!;
        var clippedAnswer = longItem.GetProperty("answer").GetString()!;
        Assert.Equal(AnswerLibraryRules.ClipTitle(longQuestion), clippedQuestion);
        Assert.EndsWith("…", clippedQuestion);
        Assert.True(clippedQuestion.EnumerateRunes().Count() <= 120);
        Assert.Equal(AnswerLibraryRules.ClipPreview(longAnswer), clippedAnswer);
        Assert.EndsWith("…", clippedAnswer);
        Assert.True(clippedAnswer.EnumerateRunes().Count() <= 240);

        var fallbackItem = SingleById(items, "turnId", turnIds["fallback"]);
        Assert.Equal("missing.competency", fallbackItem.GetProperty("competencyKey").GetString());
        Assert.Equal("missing.competency", fallbackItem.GetProperty("competencyDisplayName").GetString());

        foreach (var excluded in new[] { Id(2110), Id(2111), Id(2112) })
        {
            Assert.DoesNotContain(excluded, items.EnumerateArray().Select(item => item.GetProperty("turnId").GetGuid()));
        }

        var remainingStatuses = new[] { "ready", "paused", "interrupted" };
        for (var index = 0; index < remainingStatuses.Length; index++)
        {
            var status = remainingStatuses[index];
            var email = UniqueEmail($"library-interview-{status}");
            var (statusClient, _) = await ApiClient.SignedInAsync(host, email: email);
            var statusUserId = await UserIdAsync(email);
            var interviewId = Id(2300 + index);
            var turnId = Id(2310 + index);
            await WithUserDbAsync(statusUserId, async db =>
            {
                db.Interviews.Add(BuildInterview(profile, status, Base, id: interviewId));
                await db.SaveChangesAsync(Ct);
                db.InterviewTurns.Add(BuildTurn(
                    interviewId, 1, $"{status} question", $"{status} answer", competencyKey, Base, Base, turnId));
                await db.SaveChangesAsync(Ct);
                return true;
            });

            var statusResponse = await statusClient.GetAsync(BasePath, Ct);
            Assert.Equal(HttpStatusCode.OK, statusResponse.StatusCode);
            var statusBody = JsonDocument.Parse(await statusResponse.Content.ReadAsStringAsync(Ct)).RootElement;
            Assert.Equal(1, statusBody.GetProperty("counts").GetProperty("interview").GetInt32());
            var statusItem = statusBody.GetProperty("interviewAnswers").EnumerateArray().Single();
            Assert.Equal(status, statusItem.GetProperty("interviewStatus").GetString());
            Assert.Equal(interviewId, statusItem.GetProperty("interviewId").GetGuid());
            Assert.Equal(turnId, statusItem.GetProperty("turnId").GetGuid());
            Assert.Equal($"/interviews/{interviewId:D}", statusItem.GetProperty("deepLink").GetString());
        }

        foreach (var forbidden in new[]
        {
            "\"plan\"", "\"transcript\"", "\"evaluations\"", "\"strengths\"",
            "\"weaknesses\"", "\"improvedAnswer\"", "\"directive\"",
        })
        {
            Assert.DoesNotContain(forbidden, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Coding_attempts_return_metadata_only_with_stale_title_fallback_order_cap_and_no_code()
    {
        using var host = factory.WithConfig();
        var (client, _, userId, _) = await SignedInAsync(host, "library-coding");
        var profile = await ProfileAsync(Dotnet);

        var seeded = new List<(Guid Id, DateTimeOffset CreatedAt)>();
        await WithUserDbAsync(userId, async db =>
        {
            db.CodingAttempts.Add(new CodingAttempt
            {
                Id = Id(3001),
                ChallengeKey = "distinct-in-order",
                Language = "csharp",
                CareerProfileKey = Dotnet,
                Code = "CODE-SECRET-MARKER",
                Status = "passed",
                PassedTests = 4,
                TotalTests = 4,
                Result = "{\"secret\":\"RESULT-SECRET-MARKER\"}",
                Feedback = "{\"feedback\":\"FEEDBACK-SECRET-MARKER\"}",
                FeedbackPromptVersion = "PROMPT-SECRET-MARKER",
                FeedbackModelId = "MODEL-SECRET-MARKER",
                FeedbackAt = Base,
                CreatedAt = Base.AddMinutes(30),
            });
            seeded.Add((Id(3001), Base.AddMinutes(30)));

            db.CodingAttempts.Add(new CodingAttempt
            {
                Id = Id(3002),
                ChallengeKey = "removed-challenge",
                Language = "python",
                CareerProfileKey = "unknown-profile-key",
                Code = "CODE-SECRET-MARKER-2",
                Status = "failed",
                PassedTests = 2,
                TotalTests = 4,
                Result = "{\"secret\":\"RESULT-SECRET-MARKER-2\"}",
                Feedback = "{\"feedback\":\"FEEDBACK-SECRET-MARKER-2\"}",
                FeedbackPromptVersion = "PROMPT-SECRET-MARKER-2",
                FeedbackModelId = "MODEL-SECRET-MARKER-2",
                FeedbackAt = Base,
                CreatedAt = Base.AddMinutes(29),
            });
            seeded.Add((Id(3002), Base.AddMinutes(29)));

            for (var index = 0; index < 20; index++)
            {
                var id = Id(3010 + index);
                var createdAt = index is 1 or 2
                    ? Base.AddMinutes(-10)
                    : Base.AddMinutes(-1 - index);
                db.CodingAttempts.Add(new CodingAttempt
                {
                    Id = id,
                    ChallengeKey = "chunk-by-size",
                    Language = "csharp",
                    CareerProfileKey = Dotnet,
                    Code = "filler code",
                    Status = "passed",
                    PassedTests = 4,
                    TotalTests = 4,
                    Result = "{}",
                    CreatedAt = createdAt,
                });
                seeded.Add((id, createdAt));
            }

            await db.SaveChangesAsync(Ct);
            return true;
        });

        var response = await client.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertNoStore(response);
        var text = await response.Content.ReadAsStringAsync(Ct);
        var body = JsonDocument.Parse(text).RootElement;
        var counts = body.GetProperty("counts");
        Assert.Equal(22, counts.GetProperty("codingAttempt").GetInt32());
        Assert.Equal(22, counts.GetProperty("total").GetInt32());
        var items = body.GetProperty("codingAttempts");
        Assert.Equal(AnswerLibraryRules.MaxItemsPerSource, items.GetArrayLength());

        var expectedOrder = seeded
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .Take(AnswerLibraryRules.MaxItemsPerSource)
            .Select(row => row.Id)
            .ToList();
        Assert.Equal(
            expectedOrder,
            items.EnumerateArray().Select(item => item.GetProperty("attemptId").GetGuid()).ToList());

        foreach (var item in items.EnumerateArray())
        {
            AssertPropertySet(item, CodingAttemptProperties);
        }

        var known = SingleById(items, "attemptId", Id(3001));
        Assert.Equal("distinct-in-order", known.GetProperty("challengeKey").GetString());
        Assert.Equal("Distinct values in order", known.GetProperty("challengeTitle").GetString());
        Assert.Equal("csharp", known.GetProperty("language").GetString());
        Assert.Equal(Dotnet, known.GetProperty("profileKey").GetString());
        Assert.Equal(profile.DisplayName, known.GetProperty("profileDisplayName").GetString());
        Assert.Equal("passed", known.GetProperty("status").GetString());
        Assert.Equal(4, known.GetProperty("passedTests").GetInt32());
        Assert.Equal(4, known.GetProperty("totalTests").GetInt32());
        Assert.Equal(Base.AddMinutes(30), known.GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equal("/coding?challenge=distinct-in-order#challenge-distinct-in-order", known.GetProperty("deepLink").GetString());

        var stale = SingleById(items, "attemptId", Id(3002));
        Assert.Equal("removed-challenge", stale.GetProperty("challengeKey").GetString());
        Assert.Equal("removed-challenge", stale.GetProperty("challengeTitle").GetString());
        Assert.Equal("python", stale.GetProperty("language").GetString());
        Assert.Equal("unknown-profile-key", stale.GetProperty("profileKey").GetString());
        Assert.Equal("unknown-profile-key", stale.GetProperty("profileDisplayName").GetString());
        Assert.Equal("failed", stale.GetProperty("status").GetString());
        Assert.Equal(2, stale.GetProperty("passedTests").GetInt32());
        Assert.Equal(4, stale.GetProperty("totalTests").GetInt32());
        Assert.Equal("/coding?challenge=removed-challenge#challenge-removed-challenge", stale.GetProperty("deepLink").GetString());

        foreach (var marker in new[]
        {
            "CODE-SECRET-MARKER", "RESULT-SECRET-MARKER", "FEEDBACK-SECRET-MARKER",
            "PROMPT-SECRET-MARKER", "MODEL-SECRET-MARKER",
        })
        {
            Assert.DoesNotContain(marker, text, StringComparison.Ordinal);
        }

        foreach (var forbidden in new[]
        {
            "\"code\"", "\"result\"", "\"tests\"", "\"compileError\"", "\"runtimeError\"",
            "\"timedOut\"", "\"feedback\"", "\"feedbackPromptVersion\"", "\"feedbackModelId\"", "\"feedbackAt\"",
        })
        {
            Assert.DoesNotContain(forbidden, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Answer_coach_lists_both_sources_skips_malformed_rows_keeps_stale_items_and_orders_caps()
    {
        using var host = factory.WithConfig();
        var (client, _, userId, _) = await SignedInAsync(host, "library-coach");
        var profile = await ProfileAsync(Dotnet);
        var aiProfile = await ProfileAsync(AiEngineer);
        var longQuestion = "Coach question " + new string('q', 150) + "?";
        var longAnswer = "Coach answer " + new string('a', 270) + "\nnext";
        var longImproved = "Coach stronger " + new string('i', 270) + "\ntail";

        var valid = new List<(Guid Id, DateTimeOffset EvaluatedAt, string Source, string ProfileKey, string SourceItemId)>();
        await WithUserDbAsync(userId, async db =>
        {
            void AddValid(
                Guid id,
                string source,
                string profileKey,
                string sourceItemId,
                string competencyKey,
                string competencyDisplayName,
                string question,
                string answer,
                string improvedAnswer,
                DateTimeOffset evaluatedAt)
            {
                db.AnswerCoachEvaluations.Add(new AnswerCoachEvaluation
                {
                    Id = id,
                    Source = source,
                    ProfileKey = profileKey,
                    ProfileVersion = 3,
                    SourceItemId = sourceItemId,
                    CompetencyKey = competencyKey,
                    CompetencyDisplayName = competencyDisplayName,
                    Question = question,
                    TargetLevel = "junior",
                    JudgedLevel = "junior",
                    Answer = answer,
                    AnswerId = Guid.NewGuid(),
                    Evaluation = FeedbackJson(improvedAnswer),
                    ModelId = "test-reasoning",
                    PromptVersion = "answer-eval-6",
                    EvaluatedAt = evaluatedAt,
                    CreatedAt = evaluatedAt,
                    UpdatedAt = evaluatedAt,
                });
                valid.Add((id, evaluatedAt, source, profileKey, sourceItemId));
            }

            var tieTime = Base.AddMinutes(50);
            AddValid(
                Id(4001), "prep_bank", Dotnet, "a-item", PrepCompetency, "   ",
                "Prep coach question", "Prep coach answer", "", tieTime);
            AddValid(
                Id(4002), "prep_bank", Dotnet, PrepCompetency + ":removed", PrepCompetency, "Competency display",
                "Stale coach question", "Stale coach answer", "Stale improved", Base.AddMinutes(49));
            AddValid(
                Id(4003), "prep_bank", "unknown-profile-key", "a-item", "coach.competency", "Coach competency",
                longQuestion, longAnswer, longImproved, tieTime);
            AddValid(
                Id(4004), "interview_drill", AiEngineer, DrillId, "ai.retrieval-search", "Retrieval and search",
                "Drill coach question", "Drill coach answer", "Drill improved", tieTime);
            AddValid(
                Id(4005), "interview_drill", AiEngineer, "b-drill", "ai.retrieval-search", "Retrieval and search",
                "Second drill question", "Second drill answer", "", tieTime);

            for (var index = 0; index < 20; index++)
            {
                var time = Base.AddMinutes(40 - index);
                AddValid(
                    Id(4100 + index), "prep_bank", Dotnet, $"filler-{index:D2}", PrepCompetency, "Filler competency",
                    $"Filler question {index}", $"Filler answer {index}", $"Filler improved {index}", time);
            }

            foreach (var (sourceItemId, evaluation) in new[]
            {
                ("bad-object", "{}"),
                ("bad-null", "null"),
                ("bad-array", "[]"),
                ("bad-collections", "{\"dimensions\":null,\"strengths\":[],\"weaknesses\":[],\"improvedAnswer\":\"\"}"),
            })
            {
                db.AnswerCoachEvaluations.Add(new AnswerCoachEvaluation
                {
                    Id = Guid.NewGuid(),
                    Source = "prep_bank",
                    ProfileKey = Dotnet,
                    ProfileVersion = 3,
                    SourceItemId = sourceItemId,
                    CompetencyKey = PrepCompetency,
                    CompetencyDisplayName = "Malformed",
                    Question = "Malformed question",
                    TargetLevel = "junior",
                    JudgedLevel = "junior",
                    Answer = "Malformed answer",
                    AnswerId = Guid.NewGuid(),
                    Evaluation = evaluation,
                    ModelId = "test-reasoning",
                    PromptVersion = "answer-eval-6",
                    EvaluatedAt = Base.AddHours(5),
                    CreatedAt = Base.AddHours(5),
                    UpdatedAt = Base.AddHours(5),
                });
            }

            await db.SaveChangesAsync(Ct);
            return true;
        });

        var response = await client.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertNoStore(response);
        var text = await response.Content.ReadAsStringAsync(Ct);
        var body = JsonDocument.Parse(text).RootElement;
        var counts = body.GetProperty("counts");
        Assert.Equal(valid.Count, counts.GetProperty("answerCoach").GetInt32());
        Assert.Equal(valid.Count, counts.GetProperty("total").GetInt32());
        var items = body.GetProperty("answerCoach");
        Assert.Equal(AnswerLibraryRules.MaxItemsPerSource, items.GetArrayLength());

        var expectedOrder = valid
            .OrderByDescending(row => row.EvaluatedAt)
            .ThenBy(row => row.Source, StringComparer.Ordinal)
            .ThenBy(row => row.ProfileKey, StringComparer.Ordinal)
            .ThenBy(row => row.SourceItemId, StringComparer.Ordinal)
            .Take(AnswerLibraryRules.MaxItemsPerSource)
            .Select(row => (row.Source, row.ProfileKey, row.SourceItemId))
            .ToList();
        Assert.Equal(
            expectedOrder,
            items.EnumerateArray()
                .Select(item => (
                    item.GetProperty("source").GetString()!,
                    item.GetProperty("profileKey").GetString()!,
                    item.GetProperty("sourceItemId").GetString()!))
                .ToList());

        foreach (var item in items.EnumerateArray())
        {
            AssertPropertySet(item, AnswerCoachProperties);
        }

        var blankDisplay = SingleById(items, "id", Id(4001));
        Assert.Equal(PrepCompetency, blankDisplay.GetProperty("competencyDisplayName").GetString());
        Assert.Equal(string.Empty, blankDisplay.GetProperty("improvedAnswer").GetString());
        Assert.Equal(profile.DisplayName, blankDisplay.GetProperty("profileDisplayName").GetString());
        Assert.Equal(
            $"/drills?profile={Esc(Dotnet)}&competency={Esc(PrepCompetency)}&question={Esc("a-item")}#prep-bank",
            blankDisplay.GetProperty("deepLink").GetString());

        var stale = SingleById(items, "id", Id(4002));
        Assert.Equal(
            $"/drills?profile={Esc(Dotnet)}&competency={Esc(PrepCompetency)}&question={Esc(PrepCompetency + ":removed")}#prep-bank",
            stale.GetProperty("deepLink").GetString());
        Assert.Equal("Stale improved", stale.GetProperty("improvedAnswer").GetString());

        var longItem = SingleById(items, "id", Id(4003));
        Assert.Equal("unknown-profile-key", longItem.GetProperty("profileDisplayName").GetString());
        var clippedQuestion = longItem.GetProperty("question").GetString()!;
        var clippedAnswer = longItem.GetProperty("answer").GetString()!;
        var clippedImproved = longItem.GetProperty("improvedAnswer").GetString()!;
        Assert.Equal(AnswerLibraryRules.ClipTitle(longQuestion), clippedQuestion);
        Assert.EndsWith("…", clippedQuestion);
        Assert.True(clippedQuestion.EnumerateRunes().Count() <= 120);
        Assert.Equal(AnswerLibraryRules.ClipPreview(longAnswer), clippedAnswer);
        Assert.EndsWith("…", clippedAnswer);
        Assert.True(clippedAnswer.EnumerateRunes().Count() <= 240);
        Assert.Equal(AnswerLibraryRules.ClipPreview(longImproved), clippedImproved);
        Assert.EndsWith("…", clippedImproved);
        Assert.True(clippedImproved.EnumerateRunes().Count() <= 240);
        Assert.Equal(
            $"/drills?profile={Esc("unknown-profile-key")}&competency={Esc("coach.competency")}&question={Esc("a-item")}#prep-bank",
            longItem.GetProperty("deepLink").GetString());

        var drill = SingleById(items, "id", Id(4004));
        Assert.Equal("interview_drill", drill.GetProperty("source").GetString());
        Assert.Equal(aiProfile.DisplayName, drill.GetProperty("profileDisplayName").GetString());
        Assert.Equal(
            $"/drills?profile={Esc(AiEngineer)}&drill={Esc(DrillId)}",
            drill.GetProperty("deepLink").GetString());

        var drillBlank = SingleById(items, "id", Id(4005));
        Assert.Equal(string.Empty, drillBlank.GetProperty("improvedAnswer").GetString());

        foreach (var malformedId in new[] { "bad-object", "bad-null", "bad-array", "bad-collections" })
        {
            Assert.DoesNotContain(
                malformedId,
                items.EnumerateArray().Select(item => item.GetProperty("sourceItemId").GetString()));
        }

        foreach (var forbidden in new[]
        {
            "\"dimensions\"", "\"strengths\"", "\"weaknesses\"", "\"promptVersion\"",
            "\"modelId\"", "\"targetLevel\"", "\"judgedLevel\"", "\"answerId\"", "\"evaluation\"", "\"feedback\"",
        })
        {
            Assert.DoesNotContain(forbidden, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Users_are_isolated_and_own_rows_are_readable_independently()
    {
        using var host = factory.WithConfig();
        var (clientA, _, userIdA, _) = await SignedInAsync(host, "library-iso-a");
        var (clientB, _, userIdB, _) = await SignedInAsync(host, "library-iso-b");
        var bank = await GetBankAsync(clientA, Dotnet);
        var profile = await ProfileAsync(Dotnet);
        var item = bank.Items[0];

        var bInterviewId = Id(5002);
        var bTurnId = Id(5102);
        var aCrossDrillId = Id(5201);

        await WithUserDbAsync(userIdB, async db =>
        {
            db.PrepBankProgress.Add(new PrepBankProgress
            {
                Id = Guid.NewGuid(),
                ProfileKey = Dotnet,
                ProfileVersion = bank.Version,
                QuestionId = item.Id,
                CompetencyKey = item.CompetencyKey,
                AnswerDraft = "B-PREP-DRAFT-MARKER",
                Saved = true,
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            db.Interviews.Add(BuildInterview(profile, "ended", Base, id: bInterviewId));
            await db.SaveChangesAsync(Ct);
            db.InterviewTurns.Add(BuildTurn(
                bInterviewId, 1, "B-TURN-QUESTION-MARKER", "B-TURN-ANSWER-MARKER", item.CompetencyKey, Base, Base, bTurnId));
            await db.SaveChangesAsync(Ct);
            db.PracticeDrills.Add(BuildInterviewDrill(
                profile, bInterviewId, bTurnId, "answered", "B-DRILL-MARKER", "B-DRILL-ANSWER-MARKER",
                item.CompetencyKey, Base, id: Id(5202)));
            db.CodingAttempts.Add(new CodingAttempt
            {
                Id = Id(5302),
                ChallengeKey = "b-only-challenge",
                Language = "python",
                CareerProfileKey = Dotnet,
                Code = "B-CODE-SECRET",
                Status = "passed",
                PassedTests = 4,
                TotalTests = 4,
                Result = "{}",
                CreatedAt = Base,
            });
            db.AnswerCoachEvaluations.Add(new AnswerCoachEvaluation
            {
                Id = Id(5402),
                Source = "prep_bank",
                ProfileKey = Dotnet,
                ProfileVersion = 3,
                SourceItemId = "b-coach-item",
                CompetencyKey = item.CompetencyKey,
                CompetencyDisplayName = "B coach competency",
                Question = "B-COACH-QUESTION-MARKER",
                TargetLevel = "junior",
                JudgedLevel = "junior",
                Answer = "B-COACH-ANSWER-MARKER",
                AnswerId = Guid.NewGuid(),
                Evaluation = FeedbackJson("B-COACH-IMPROVED-MARKER"),
                ModelId = "test-reasoning",
                PromptVersion = "answer-eval-6",
                EvaluatedAt = Base,
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var aInterviewId = Id(5001);
        var aTurnId = Id(5101);
        await WithUserDbAsync(userIdA, async db =>
        {
            db.PrepBankProgress.Add(new PrepBankProgress
            {
                Id = Guid.NewGuid(),
                ProfileKey = Dotnet,
                ProfileVersion = bank.Version,
                QuestionId = item.Id,
                CompetencyKey = item.CompetencyKey,
                AnswerDraft = "A-PREP-DRAFT-MARKER",
                Saved = true,
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            db.Interviews.Add(BuildInterview(profile, "ended", Base, id: aInterviewId));
            await db.SaveChangesAsync(Ct);
            db.InterviewTurns.Add(BuildTurn(
                aInterviewId, 1, "A-TURN-QUESTION-MARKER", "A-TURN-ANSWER-MARKER", item.CompetencyKey, Base, Base, aTurnId));
            await db.SaveChangesAsync(Ct);
            db.PracticeDrills.Add(BuildInterviewDrill(
                profile, aInterviewId, aTurnId, "evaluated", "A-CROSS-DRILL-MARKER", "A-DRILL-ANSWER-MARKER",
                item.CompetencyKey, Base.AddMinutes(1), EvaluationJson("A-DRILL-IMPROVED-MARKER"), aCrossDrillId));
            db.CodingAttempts.Add(new CodingAttempt
            {
                Id = Id(5301),
                ChallengeKey = "a-only-challenge",
                Language = "csharp",
                CareerProfileKey = Dotnet,
                Code = "A-CODE-SECRET",
                Status = "passed",
                PassedTests = 4,
                TotalTests = 4,
                Result = "{}",
                CreatedAt = Base,
            });
            db.AnswerCoachEvaluations.Add(new AnswerCoachEvaluation
            {
                Id = Id(5401),
                Source = "prep_bank",
                ProfileKey = Dotnet,
                ProfileVersion = 3,
                SourceItemId = "a-coach-item",
                CompetencyKey = item.CompetencyKey,
                CompetencyDisplayName = "A coach competency",
                Question = "A-COACH-QUESTION-MARKER",
                TargetLevel = "junior",
                JudgedLevel = "junior",
                Answer = "A-COACH-ANSWER-MARKER",
                AnswerId = Guid.NewGuid(),
                Evaluation = FeedbackJson("A-COACH-IMPROVED-MARKER"),
                ModelId = "test-reasoning",
                PromptVersion = "answer-eval-6",
                EvaluatedAt = Base,
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            await db.SaveChangesAsync(Ct);
            return true;
        });

        await using (var raw = factory.CreateDbContext())
        {
            await raw.Database.ExecuteSqlAsync(
                $"UPDATE practice_drills SET source_turn_id = {bTurnId} WHERE id = {aCrossDrillId}",
                Ct);
        }

        var responseA = await clientA.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, responseA.StatusCode);
        var textA = await responseA.Content.ReadAsStringAsync(Ct);
        foreach (var marker in new[]
        {
            "A-PREP-DRAFT-MARKER", "A-CROSS-DRILL-MARKER", "A-DRILL-ANSWER-MARKER", "A-DRILL-IMPROVED-MARKER",
            "A-TURN-QUESTION-MARKER", "A-TURN-ANSWER-MARKER", "a-only-challenge", "A-COACH-QUESTION-MARKER",
            "A-COACH-ANSWER-MARKER", "A-COACH-IMPROVED-MARKER",
        })
        {
            Assert.Contains(marker, textA, StringComparison.Ordinal);
        }

        foreach (var marker in new[]
        {
            "B-PREP-DRAFT-MARKER", "B-DRILL-MARKER", "B-DRILL-ANSWER-MARKER", "B-TURN-QUESTION-MARKER",
            "B-TURN-ANSWER-MARKER", "b-only-challenge", "B-CODE-SECRET", "B-COACH-QUESTION-MARKER",
            "B-COACH-ANSWER-MARKER", "B-COACH-IMPROVED-MARKER",
        })
        {
            Assert.DoesNotContain(marker, textA, StringComparison.Ordinal);
        }

        var bodyA = JsonDocument.Parse(textA).RootElement;
        var crossDrill = SingleById(bodyA.GetProperty("practiceDrills"), "drillId", aCrossDrillId);
        Assert.Equal(JsonValueKind.Null, crossDrill.GetProperty("originalAnswer").ValueKind);
        Assert.Equal("A-DRILL-IMPROVED-MARKER", crossDrill.GetProperty("improvedAnswer").GetString());

        var responseB = await clientB.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, responseB.StatusCode);
        var textB = await responseB.Content.ReadAsStringAsync(Ct);
        foreach (var marker in new[]
        {
            "B-PREP-DRAFT-MARKER", "B-DRILL-MARKER", "B-DRILL-ANSWER-MARKER", "B-TURN-QUESTION-MARKER",
            "B-TURN-ANSWER-MARKER", "b-only-challenge", "B-COACH-QUESTION-MARKER", "B-COACH-ANSWER-MARKER",
            "B-COACH-IMPROVED-MARKER",
        })
        {
            Assert.Contains(marker, textB, StringComparison.Ordinal);
        }

        foreach (var marker in new[]
        {
            "A-PREP-DRAFT-MARKER", "A-CROSS-DRILL-MARKER", "A-DRILL-ANSWER-MARKER", "A-DRILL-IMPROVED-MARKER",
            "A-TURN-QUESTION-MARKER", "A-TURN-ANSWER-MARKER", "a-only-challenge", "A-CODE-SECRET",
            "A-COACH-QUESTION-MARKER", "A-COACH-ANSWER-MARKER", "A-COACH-IMPROVED-MARKER",
        })
        {
            Assert.DoesNotContain(marker, textB, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Multiple_gets_write_no_rows_no_ai_and_log_no_content()
    {
        var ai = new FakeAiProvider();
        var logs = new CapturingLoggerProvider();
        using var host = HostWithLogs(ai, logs);
        var (client, _, userId, email) = await SignedInAsync(host, "library-readonly");
        var bank = await GetBankAsync(client, Dotnet);
        var profile = await ProfileAsync(Dotnet);
        var item = bank.Items[0];
        var interviewId = Id(6001);
        var turnId = Id(6101);

        var markers = new[]
        {
            "SECRET-PREP-DRAFT-MARKER",
            "SECRET-DRILL-QUESTION-MARKER",
            "SECRET-DRILL-ANSWER-MARKER",
            "SECRET-DRILL-IMPROVED-MARKER",
            "SECRET-INTERVIEW-QUESTION-MARKER",
            "SECRET-INTERVIEW-ANSWER-MARKER",
            "SECRET-CODE-MARKER",
            "SECRET-RESULT-MARKER",
            "SECRET-FEEDBACK-MARKER",
            "SECRET-PROMPT-MARKER",
            "SECRET-MODEL-MARKER",
            "SECRET-COACH-QUESTION-MARKER",
            "SECRET-COACH-ANSWER-MARKER",
            "SECRET-COACH-IMPROVED-MARKER",
        };

        await WithUserDbAsync(userId, async db =>
        {
            db.PrepBankProgress.Add(new PrepBankProgress
            {
                Id = Guid.NewGuid(),
                ProfileKey = Dotnet,
                ProfileVersion = bank.Version,
                QuestionId = item.Id,
                CompetencyKey = item.CompetencyKey,
                AnswerDraft = "SECRET-PREP-DRAFT-MARKER",
                Saved = true,
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            db.Interviews.Add(BuildInterview(profile, "ended", Base, id: interviewId));
            await db.SaveChangesAsync(Ct);
            db.InterviewTurns.Add(BuildTurn(
                interviewId, 1, "SECRET-INTERVIEW-QUESTION-MARKER", "SECRET-INTERVIEW-ANSWER-MARKER",
                item.CompetencyKey, Base, Base, turnId));
            await db.SaveChangesAsync(Ct);
            db.PracticeDrills.Add(BuildInterviewDrill(
                profile, interviewId, turnId, "evaluated", "SECRET-DRILL-QUESTION-MARKER", "SECRET-DRILL-ANSWER-MARKER",
                item.CompetencyKey, Base, EvaluationJson("SECRET-DRILL-IMPROVED-MARKER"), Id(6201)));
            db.CodingAttempts.Add(new CodingAttempt
            {
                Id = Id(6301),
                ChallengeKey = "removed-challenge",
                Language = "python",
                CareerProfileKey = Dotnet,
                Code = "SECRET-CODE-MARKER",
                Status = "passed",
                PassedTests = 4,
                TotalTests = 4,
                Result = "{\"secret\":\"SECRET-RESULT-MARKER\"}",
                Feedback = "{\"secret\":\"SECRET-FEEDBACK-MARKER\"}",
                FeedbackPromptVersion = "SECRET-PROMPT-MARKER",
                FeedbackModelId = "SECRET-MODEL-MARKER",
                CreatedAt = Base,
            });
            db.AnswerCoachEvaluations.Add(new AnswerCoachEvaluation
            {
                Id = Id(6401),
                Source = "prep_bank",
                ProfileKey = Dotnet,
                ProfileVersion = 3,
                SourceItemId = "readonly-coach-item",
                CompetencyKey = item.CompetencyKey,
                CompetencyDisplayName = "Readonly competency",
                Question = "SECRET-COACH-QUESTION-MARKER",
                TargetLevel = "junior",
                JudgedLevel = "junior",
                Answer = "SECRET-COACH-ANSWER-MARKER",
                AnswerId = Guid.NewGuid(),
                Evaluation = FeedbackJson("SECRET-COACH-IMPROVED-MARKER"),
                ModelId = "test-reasoning",
                PromptVersion = "answer-eval-6",
                EvaluatedAt = Base,
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var before = await SnapshotAsync(userId);
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var response = await client.GetAsync(BasePath, Ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            AssertNoStore(response);
            var text = await response.Content.ReadAsStringAsync(Ct);
            Assert.DoesNotContain(userId.ToString("D"), text, StringComparison.Ordinal);
            Assert.DoesNotContain(email, text, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET-CODE-MARKER", text, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET-RESULT-MARKER", text, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET-FEEDBACK-MARKER", text, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET-PROMPT-MARKER", text, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET-MODEL-MARKER", text, StringComparison.Ordinal);
        }

        var after = await SnapshotAsync(userId);
        Assert.Equal(before, after);
        Assert.Equal(0, ai.CallCount);
        foreach (var marker in markers)
        {
            Assert.DoesNotContain(logs.Messages, message => message.Contains(marker, StringComparison.Ordinal));
        }
    }

    private async Task CleanupAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync(
            $"""
            DELETE FROM answer_coach_evaluations;
            DELETE FROM practice_drills;
            DELETE FROM prep_bank_progress;
            DELETE FROM coding_attempts;
            DELETE FROM interview_turn_hints;
            DELETE FROM answer_evaluations;
            DELETE FROM interview_reports;
            DELETE FROM interview_turns;
            DELETE FROM interviews;
            DELETE FROM prep_briefs;
            DELETE FROM job_description_versions;
            DELETE FROM job_descriptions;
            DELETE FROM review_completions;
            DELETE FROM skill_assessments;
            DELETE FROM learning_plan_items;
            DELETE FROM ai_usage_ledger;
            DELETE FROM audit_events;
            """,
            Ct);
    }

    private WebApplicationFactory<Program> HostWithLogs(FakeAiProvider ai, CapturingLoggerProvider logs) =>
        factory.WithDocumentFakes(ai, new InMemoryDocumentStorage())
            .WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));

    private async Task<(HttpClient Client, string Token, Guid UserId, string Email)> SignedInAsync(
        WebApplicationFactory<Program> host,
        string prefix,
        bool completeOnboarding = true)
    {
        var email = UniqueEmail(prefix);
        var (client, token) = await ApiClient.SignedInAsync(host, email: email, completeOnboarding: completeOnboarding);
        var userId = await UserIdAsync(email);
        return (client, token, userId, email);
    }

    private async Task<Guid> UserIdAsync(string email)
    {
        await using var db = factory.CreateDbContext();
        return await db.Users
            .Where(row => row.Email == email)
            .Select(row => row.Id)
            .SingleAsync(Ct);
    }

    private async Task WithUserDbAsync(Guid userId, Func<AppDbContext, Task<bool>> action)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        await action(db);
    }

    private async Task<T> ReadUserDbAsync<T>(Guid userId, Func<AppDbContext, Task<T>> action)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        return await action(db);
    }

    private async Task<ProfileRef> ProfileAsync(string profileKey)
    {
        await using var db = factory.CreateDbContext();
        var row = await (
            from profile in db.CareerProfiles.AsNoTracking()
            join version in db.CareerProfileVersions.AsNoTracking()
                on profile.Id equals version.CareerProfileId
            where profile.ProfileKey == profileKey
                && profile.LifecycleStatus == "active"
                && profile.CurrentVersionNumber == version.VersionNumber
                && version.Status == "published"
            select new
            {
                ProfileId = profile.Id,
                ProfileKey = profile.ProfileKey,
                VersionId = version.Id,
                version.VersionNumber,
                version.DisplayName,
                version.RubricVersion,
            }).SingleAsync(Ct);
        return new ProfileRef(
            row.ProfileId,
            row.VersionId,
            row.VersionNumber,
            row.DisplayName,
            row.RubricVersion,
            row.ProfileKey);
    }

    private async Task<string> CompetencyDisplayNameAsync(Guid versionId, string competencyKey)
    {
        await using var db = factory.CreateDbContext();
        var displayName = await (
            from profileCompetency in db.ProfileCompetencies.AsNoTracking()
            join competency in db.CareerCompetencies.AsNoTracking()
                on profileCompetency.CompetencyId equals competency.Id
            where profileCompetency.CareerProfileVersionId == versionId
                && competency.CompetencyKey == competencyKey
            select competency.DisplayName).FirstOrDefaultAsync(Ct);
        return string.IsNullOrWhiteSpace(displayName) ? competencyKey : displayName;
    }

    private async Task<DatabaseSnapshot> SnapshotAsync(Guid userId) =>
        await ReadUserDbAsync(userId, async db =>
        {
            var settings = await db.AppSettings.SingleAsync(Ct);
            return new DatabaseSnapshot(
                await db.PrepBankProgress.CountAsync(Ct),
                await db.PracticeDrills.CountAsync(Ct),
                await db.InterviewTurns.CountAsync(Ct),
                await db.CodingAttempts.CountAsync(Ct),
                await db.AnswerCoachEvaluations.CountAsync(Ct),
                await db.ReviewCompletions.CountAsync(Ct),
                await db.SkillAssessments.CountAsync(Ct),
                await db.LearningPlanItems.CountAsync(Ct),
                await db.InterviewReports.CountAsync(Ct),
                await db.AnswerEvaluations.CountAsync(Ct),
                await db.AiUsageLedger.CountAsync(Ct),
                await db.AuditEvents.CountAsync(Ct),
                settings.AiConsentAt,
                settings.AiConsentVersion,
                settings.AiConsentWithdrawnAt,
                settings.MonthlyBudgetPhp);
        });

    private static async Task<BankInfo> GetBankAsync(HttpClient client, string profileKey)
    {
        var response = await client.GetAsync($"/api/v1/interview-prep/{profileKey}", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        var items = body.GetProperty("items").EnumerateArray()
            .Select(item => new BankItem(
                item.GetProperty("id").GetString()!,
                item.GetProperty("competencyKey").GetString()!,
                item.GetProperty("competencyDisplayName").GetString()!,
                item.GetProperty("question").GetString()!))
            .ToList();
        return new BankInfo(profileKey, body.GetProperty("profileVersion").GetInt32(), items);
    }

    private static Interview BuildInterview(
        ProfileRef profile,
        string status,
        DateTimeOffset at,
        string? careerProfileKey = null,
        Guid? id = null) =>
        new()
        {
            Id = id ?? Guid.NewGuid(),
            Status = status,
            CareerProfileKey = careerProfileKey ?? profile.Key,
            CareerProfileId = profile.Id,
            CareerProfileVersionId = profile.VersionId,
            ProfileVersionNumber = profile.VersionNumber,
            RubricVersion = profile.RubricVersion,
            Mode = "interview",
            Channel = "text",
            TargetLevel = "mid",
            StartingLevel = "mid",
            TargetRoleTitle = "Engineer",
            DurationLimitMinutes = 30,
            Plan = "{}",
            LastCheckpointAt = at,
            EndedAt = status == "ended" ? at : null,
            CreatedAt = at,
            UpdatedAt = at,
        };

    private static InterviewTurn BuildTurn(
        Guid interviewId,
        int sequence,
        string question,
        string? answer,
        string competencyKey,
        DateTimeOffset createdAt,
        DateTimeOffset? answeredAt,
        Guid? id = null) =>
        new()
        {
            Id = id ?? Guid.NewGuid(),
            InterviewId = interviewId,
            Sequence = sequence,
            Question = question,
            Answer = answer,
            CompetencyKey = competencyKey,
            QuestionType = "technical",
            CreatedAt = createdAt,
            AnsweredAt = answeredAt,
        };

    private static PracticeDrill BuildInterviewDrill(
        ProfileRef profile,
        Guid interviewId,
        Guid turnId,
        string status,
        string question,
        string? answer,
        string competencyKey,
        DateTimeOffset at,
        string? evaluation = null,
        Guid? id = null) =>
        new()
        {
            Id = id ?? Guid.NewGuid(),
            SourceInterviewId = interviewId,
            SourceTurnId = turnId,
            CareerProfileId = profile.Id,
            CareerProfileVersionId = profile.VersionId,
            Question = question,
            CompetencyKey = competencyKey,
            QuestionType = "technical",
            TargetLevel = "mid",
            JudgedLevel = "mid",
            Status = status,
            Answer = answer,
            AnsweredAt = status == "ready" ? null : at,
            Evaluation = evaluation,
            EvaluatedAt = status == "evaluated" ? at : null,
            CreatedAt = at,
            UpdatedAt = at,
        };

    private static PracticeDrill BuildPrepBriefDrill(
        ProfileRef profile,
        Guid briefId,
        int questionIndex,
        string status,
        string question,
        string? answer,
        string competencyKey,
        DateTimeOffset at,
        string? evaluation = null,
        Guid? id = null) =>
        new()
        {
            Id = id ?? Guid.NewGuid(),
            SourcePrepBriefId = briefId,
            SourceQuestionIndex = questionIndex,
            CareerProfileId = profile.Id,
            CareerProfileVersionId = profile.VersionId,
            Question = question,
            CompetencyKey = competencyKey,
            QuestionType = "technical",
            TargetLevel = "mid",
            JudgedLevel = "mid",
            Status = status,
            Answer = answer,
            AnsweredAt = status == "ready" ? null : at,
            Evaluation = evaluation,
            EvaluatedAt = status == "evaluated" ? at : null,
            CreatedAt = at,
            UpdatedAt = at,
        };

    private static async Task<(Guid JobDescriptionId, Guid BriefId)> SeedPrepBriefAsync(
        AppDbContext db,
        ProfileRef profile,
        DateTimeOffset at)
    {
        var jobId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var briefId = Guid.NewGuid();
        db.JobDescriptions.Add(new JobDescription
        {
            Id = jobId,
            Title = "Backend Engineer",
            Company = "Acme",
            Status = "active",
            LatestVersionNumber = 1,
            CreatedAt = at,
            UpdatedAt = at,
        });
        db.JobDescriptionVersions.Add(new JobDescriptionVersion
        {
            Id = versionId,
            JobDescriptionId = jobId,
            VersionNumber = 1,
            RawText = "Build APIs.",
            Analysis = "{}",
            AnalysisStatus = "completed",
            CreatedAt = at,
            UpdatedAt = at,
        });
        db.PrepBriefs.Add(new PrepBrief
        {
            Id = briefId,
            JobDescriptionVersionId = versionId,
            CareerProfileId = profile.Id,
            InputHash = new string('a', 64),
            PromptVersion = "prep-brief-4",
            ModelId = "test-reasoning",
            Content = "{}",
            CreatedAt = at,
            UpdatedAt = at,
        });
        await db.SaveChangesAsync(Ct);
        return (jobId, briefId);
    }

    private static string EvaluationJson(string improvedAnswer) =>
        JsonSerializer.Serialize(
            new PracticeDrillEvaluationView([], [], [], improvedAnswer),
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

    private static string FeedbackJson(string improvedAnswer) =>
        JsonSerializer.Serialize(
            new AnswerCoachFeedbackView([], [], [], improvedAnswer),
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

    private static Guid Id(int value) => Guid.Parse($"00000000-0000-0000-0000-{value:D12}");

    private static string Esc(string value) => Uri.EscapeDataString(value);

    private static string UniqueEmail(string prefix) => $"{prefix}-{Guid.NewGuid():N}@example.test";

    private static void AssertPropertySet(JsonElement element, params string[] expected)
    {
        var actual = element.EnumerateObject()
            .Select(property => property.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
        var sortedExpected = expected
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(sortedExpected, actual);
    }

    private static JsonElement SingleBy(JsonElement array, string property, string value) =>
        array.EnumerateArray().Single(item => item.GetProperty(property).GetString() == value);

    private static JsonElement SingleById(JsonElement array, string property, Guid id) =>
        array.EnumerateArray().Single(item => item.GetProperty(property).GetGuid() == id);

    private static void AssertNoStore(HttpResponseMessage response)
    {
        Assert.NotNull(response.Headers.CacheControl);
        Assert.True(response.Headers.CacheControl!.NoStore);
    }

    private static async Task<JsonElement> ReadBodyAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync(Ct);
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private sealed record ProfileRef(
        Guid Id,
        Guid VersionId,
        int VersionNumber,
        string DisplayName,
        string RubricVersion,
        string Key);

    private sealed record BankItem(
        string Id,
        string CompetencyKey,
        string CompetencyDisplayName,
        string Question);

    private sealed record BankInfo(string ProfileKey, int Version, IReadOnlyList<BankItem> Items);

    private sealed record DatabaseSnapshot(
        int PrepBank,
        int PracticeDrills,
        int InterviewTurns,
        int CodingAttempts,
        int AnswerCoachEvaluations,
        int ReviewCompletions,
        int SkillAssessments,
        int LearningPlanItems,
        int InterviewReports,
        int AnswerEvaluations,
        int AiUsageLedger,
        int AuditEvents,
        DateTimeOffset? AiConsentAt,
        string? AiConsentVersion,
        DateTimeOffset? AiConsentWithdrawnAt,
        decimal MonthlyBudgetPhp);
}
