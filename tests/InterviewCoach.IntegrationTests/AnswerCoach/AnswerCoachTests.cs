using System.Net;
using System.Text;
using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.AnswerCoach;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.AnswerCoach;
using InterviewCoach.Infrastructure.Interviews;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Drills;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace InterviewCoach.IntegrationTests.AnswerCoach;

[Collection("api-study")]
public sealed class AnswerCoachTests(ApiFactory factory) : IAsyncLifetime
{
    private const string BasePath = "/api/v1/answer-coach";
    private const string Dotnet = "dotnet-backend-engineer";
    private const string PrepItem = "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1";
    private const string PrepCompetency = "dotnet.csharp-type-system";
    private const string DrillProfile = "ai-engineer";
    private const string DrillId = "ai-rag-retrieval-quality";
    private const string DrillCompetency = "ai.retrieval-search";
    private const string CurrentConsent = "2026-12-24-leaderboards";

    private static readonly DateTimeOffset Base = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM answer_coach_evaluations;", Ct);
        await db.Database.ExecuteSqlAsync($"DELETE FROM answer_coach_attempts;", Ct);
        await db.Database.ExecuteSqlAsync($"DELETE FROM ai_usage_ledger;", Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM answer_coach_evaluations;", Ct);
        await db.Database.ExecuteSqlAsync($"DELETE FROM answer_coach_attempts;", Ct);
        await db.Database.ExecuteSqlAsync($"DELETE FROM ai_usage_ledger;", Ct);
    }

    [Fact]
    public async Task Auth_onboarding_antiforgery_binding_and_routes_are_enforced()
    {
        var clock = new MutableTimeProvider(Base);
        var ai = new FakeAiProvider();
        using var host = CreateHost(ai, clock);
        var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"{BasePath}/evaluations", Ct)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await ApiClient.SendAsync(anonymous, HttpMethod.Post, PrepPath(Dotnet, PrepItem), null, new { })).StatusCode);

        var (onboardingClient, onboardingToken) = await ApiClient.SignedInAsync(
            host,
            email: UniqueEmail("coach-onboarding"),
            completeOnboarding: false);
        var blockedGet = await onboardingClient.GetAsync($"{BasePath}/evaluations", Ct);
        Assert.Equal(HttpStatusCode.Forbidden, blockedGet.StatusCode);
        Assert.Equal("ONBOARDING_REQUIRED", (await ReadBodyAsync(blockedGet)).GetProperty("code").GetString());
        var blockedPost = await ApiClient.SendAsync(
            onboardingClient,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            onboardingToken,
            new { answerId = Guid.NewGuid().ToString(), answer = "answer" });
        Assert.Equal(HttpStatusCode.Forbidden, blockedPost.StatusCode);
        Assert.Equal("ONBOARDING_REQUIRED", (await ReadBodyAsync(blockedPost)).GetProperty("code").GetString());

        var (client, token, userId) = await SignedInWithConsentAsync(host, "coach-binding");

        var missingToken = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            null,
            new { answerId = Guid.NewGuid().ToString(), answer = "answer" });
        Assert.Equal(HttpStatusCode.BadRequest, missingToken.StatusCode);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await PostRawAsync(client, PrepPath(Dotnet, PrepItem), token, "{not-json")).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await PostRawAsync(client, PrepPath(Dotnet, PrepItem), token, null)).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await PostRawAsync(client, PrepPath(Dotnet, PrepItem), token, "[]")).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await PostRawAsync(client, PrepPath(Dotnet, PrepItem), token, "\"text\"")).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await PostRawAsync(client, PrepPath(Dotnet, PrepItem), token, "42")).StatusCode);

        var nullBody = await PostRawAsync(client, PrepPath(Dotnet, PrepItem), token, "null");
        await AssertValidation(nullBody, "answerId", "Provide an answer id.");
        AssertNoStore(nullBody);

        var missingRoute = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"{BasePath}/prep-bank/{Dotnet}/evaluations",
            token,
            new { answerId = Guid.NewGuid().ToString(), answer = "answer" });
        Assert.Equal(HttpStatusCode.NotFound, missingRoute.StatusCode);

        var deleteList = await ApiClient.SendAsync(client, HttpMethod.Delete, $"{BasePath}/evaluations", token, null);
        Assert.Contains(deleteList.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
        var deleteOne = await ApiClient.SendAsync(
            client,
            HttpMethod.Delete,
            $"{BasePath}/evaluations/{Guid.NewGuid()}",
            token,
            null);
        Assert.Contains(deleteOne.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
        var putOne = await ApiClient.SendAsync(
            client,
            HttpMethod.Put,
            $"{BasePath}/evaluations/{Guid.NewGuid()}",
            token,
            new { });
        Assert.Contains(putOne.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
        var patchOne = await ApiClient.SendAsync(
            client,
            HttpMethod.Patch,
            $"{BasePath}/evaluations/{Guid.NewGuid()}",
            token,
            new { });
        Assert.Contains(patchOne.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });

        var empty = await client.GetAsync($"{BasePath}/evaluations?foo=bar", Ct);
        Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
        AssertNoStore(empty);
        Assert.Equal(0, (await ReadBodyAsync(empty)).GetArrayLength());
        Assert.Equal(0, await WithUserDbAsync(userId, db => db.AnswerCoachEvaluations.CountAsync(Ct)));
        Assert.Equal(0, ai.CallCount);
    }

    [Fact]
    public async Task Prep_bank_validation_order_and_messages()
    {
        var clock = new MutableTimeProvider(Base);
        var ai = new FakeAiProvider();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel();
        using var host = CreateHost(ai, clock);
        var (client, token, _) = await SignedInWithConsentAsync(host, "coach-prep-validate");
        var validId = Guid.NewGuid().ToString();

        var unknownProfile = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PrepPath("no-such-profile", PrepItem),
            token,
            new { answerId = validId, answer = "answer" });
        await AssertProblem(unknownProfile, HttpStatusCode.NotFound, "CAREER_PROFILE_NOT_FOUND", "Career Profile not found.");
        AssertNoStore(unknownProfile);

        foreach (var badQuestionId in new[] { "missing-item", " " + PrepItem, PrepItem + " ", "ai-engineer:ai.llm-mechanics:junior:1" })
        {
            var unknownQuestion = await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                PrepPath(Dotnet, badQuestionId),
                token,
                new { answerId = "not-a-guid", answer = " " });
            var body = await ReadBodyAsync(unknownQuestion);
            await AssertValidation(unknownQuestion, "questionId", "Choose an interview prep question.");
            AssertNoStore(unknownQuestion);
            Assert.False(body.GetProperty("errors").TryGetProperty("answerId", out _));
            Assert.False(body.GetProperty("errors").TryGetProperty("answer", out _));
        }

        foreach (var badAnswerId in new[] { "not-a-guid", "", null })
        {
            var invalidId = await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                PrepPath(Dotnet, PrepItem),
                token,
                new { answerId = badAnswerId, answer = new string('x', 2001) });
            var body = await ReadBodyAsync(invalidId);
            await AssertValidation(invalidId, "answerId", "Provide an answer id.");
            Assert.False(body.GetProperty("errors").TryGetProperty("answer", out _));
        }

        foreach (var badAnswer in new[] { null, "", "   ", new string('x', 2001) })
        {
            var invalidAnswer = await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                PrepPath(Dotnet, PrepItem),
                token,
                new { answerId = validId, answer = badAnswer });
            var body = await ReadBodyAsync(invalidAnswer);
            await AssertValidation(invalidAnswer, "answer", "Write between 1 and 2000 characters.");
            AssertNoStore(invalidAnswer);
            Assert.False(body.GetProperty("errors").TryGetProperty("answerId", out _));
        }

        Assert.Equal(0, ai.CallCount);

        var single = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            token,
            new { answerId = Guid.NewGuid().ToString(), answer = "  a  " });
        Assert.Equal(HttpStatusCode.OK, single.StatusCode);
        Assert.Equal("a", (await ReadBodyAsync(single)).GetProperty("answer").GetString());

        var max = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            token,
            new { answerId = Guid.NewGuid().ToString(), answer = $"  {new string('x', 2000)}  " });
        Assert.Equal(HttpStatusCode.OK, max.StatusCode);
        Assert.Equal(new string('x', 2000), (await ReadBodyAsync(max)).GetProperty("answer").GetString());
        Assert.Equal(2, ai.CallCount);
    }

    [Fact]
    public async Task Prep_bank_rejects_retired_profile_and_version_mismatch()
    {
        var ai = new FakeAiProvider();
        using var host = CreateHost(ai, new MutableTimeProvider(Base));
        var (client, token, _) = await SignedInWithConsentAsync(host, "coach-prep-profile");
        const string profileKey = "ai-engineer";
        const string questionId = "ai-engineer:ai.llm-mechanics:junior:1";
        int? originalCurrentVersion;
        await using (var db = factory.CreateDbContext())
        {
            var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == profileKey, Ct);
            originalCurrentVersion = profile.CurrentVersionNumber;
        }

        try
        {
            await using (var db = factory.CreateDbContext())
            {
                var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == profileKey, Ct);
                profile.LifecycleStatus = "retired";
                await db.SaveChangesAsync(Ct);
            }

            var retired = await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                PrepPath(profileKey, questionId),
                token,
                new { answerId = Guid.NewGuid().ToString(), answer = "answer" });
            await AssertProblem(retired, HttpStatusCode.NotFound, "CAREER_PROFILE_NOT_FOUND", "Career Profile not found.");

            await using (var db = factory.CreateDbContext())
            {
                var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == profileKey, Ct);
                profile.LifecycleStatus = "active";
                profile.CurrentVersionNumber = originalCurrentVersion == 2 ? 1 : 2;
                await db.SaveChangesAsync(Ct);
            }

            var mismatch = await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                PrepPath(profileKey, questionId),
                token,
                new { answerId = Guid.NewGuid().ToString(), answer = "answer" });
            await AssertProblem(mismatch, HttpStatusCode.NotFound, "CAREER_PROFILE_NOT_FOUND", "Career Profile not found.");
            AssertNoStore(mismatch);
        }
        finally
        {
            await using var db = factory.CreateDbContext();
            var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == profileKey, Ct);
            profile.LifecycleStatus = "active";
            profile.CurrentVersionNumber = originalCurrentVersion;
            await db.SaveChangesAsync(Ct);
        }

        Assert.Equal(0, ai.CallCount);
    }

    [Fact]
    public async Task Interview_drill_validation_order_and_messages()
    {
        var clock = new MutableTimeProvider(Base);
        var ai = new FakeAiProvider();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel();
        using var host = CreateHost(ai, clock);
        var (client, token, _) = await SignedInWithConsentAsync(host, "coach-drill-validate");
        var validId = Guid.NewGuid().ToString();

        var unknownProfile = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            DrillPath("no-such-profile", DrillId),
            token,
            new { answerId = validId, answer = "answer", question = "question" });
        await AssertProblem(unknownProfile, HttpStatusCode.NotFound, "CAREER_PROFILE_NOT_FOUND", "Career Profile not found.");

        var unknownDrill = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            DrillPath(DrillProfile, "no-such-drill"),
            token,
            new { answerId = "not-a-guid", answer = " ", question = " " });
        var unknownDrillBody = await ReadBodyAsync(unknownDrill);
        await AssertValidation(unknownDrill, "drillId", "Choose an interview drill.");
        Assert.False(unknownDrillBody.GetProperty("errors").TryGetProperty("answerId", out _));
        Assert.False(unknownDrillBody.GetProperty("errors").TryGetProperty("answer", out _));
        Assert.False(unknownDrillBody.GetProperty("errors").TryGetProperty("question", out _));

        var invalidId = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            DrillPath(DrillProfile, DrillId),
            token,
            new { answerId = "not-a-guid", answer = " ", question = " " });
        var invalidIdBody = await ReadBodyAsync(invalidId);
        await AssertValidation(invalidId, "answerId", "Provide an answer id.");
        Assert.False(invalidIdBody.GetProperty("errors").TryGetProperty("answer", out _));
        Assert.False(invalidIdBody.GetProperty("errors").TryGetProperty("question", out _));

        var blankAnswer = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            DrillPath(DrillProfile, DrillId),
            token,
            new { answerId = validId, answer = " ", question = "Question?" });
        var blankAnswerBody = await ReadBodyAsync(blankAnswer);
        await AssertValidation(blankAnswer, "answer", "Write between 1 and 2000 characters.");
        Assert.False(blankAnswerBody.GetProperty("errors").TryGetProperty("question", out _));

        var longAnswer = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            DrillPath(DrillProfile, DrillId),
            token,
            new { answerId = validId, answer = new string('a', 2001), question = "Question?" });
        await AssertValidation(longAnswer, "answer", "Write between 1 and 2000 characters.");

        var blankQuestion = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            DrillPath(DrillProfile, DrillId),
            token,
            new { answerId = validId, answer = "Answer.", question = "  " });
        var blankQuestionBody = await ReadBodyAsync(blankQuestion);
        await AssertValidation(blankQuestion, "question", "Write between 1 and 2000 characters.");
        Assert.False(blankQuestionBody.GetProperty("errors").TryGetProperty("answer", out _));

        var longQuestion = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            DrillPath(DrillProfile, DrillId),
            token,
            new { answerId = validId, answer = "Answer.", question = new string('q', 2001) });
        await AssertValidation(longQuestion, "question", "Write between 1 and 2000 characters.");

        var bothInvalid = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            DrillPath(DrillProfile, DrillId),
            token,
            new { answerId = validId, answer = "", question = (string?)null });
        await AssertValidation(bothInvalid, "answer", "Write between 1 and 2000 characters.");
        await AssertValidation(bothInvalid, "question", "Write between 1 and 2000 characters.");
        AssertNoStore(bothInvalid);

        Assert.Equal(0, ai.CallCount);

        var min = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            DrillPath(DrillProfile, DrillId),
            token,
            new { answerId = Guid.NewGuid().ToString(), answer = " a ", question = " q " });
        Assert.Equal(HttpStatusCode.OK, min.StatusCode);
        var minView = await ReadBodyAsync(min);
        Assert.Equal("a", minView.GetProperty("answer").GetString());
        Assert.Equal("q", minView.GetProperty("question").GetString());

        var max = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            DrillPath(DrillProfile, DrillId),
            token,
            new { answerId = Guid.NewGuid().ToString(), answer = $" {new string('a', 2000)} ", question = $" {new string('q', 2000)} " });
        Assert.Equal(HttpStatusCode.OK, max.StatusCode);
        var maxView = await ReadBodyAsync(max);
        Assert.Equal(new string('a', 2000), maxView.GetProperty("answer").GetString());
        Assert.Equal(new string('q', 2000), maxView.GetProperty("question").GetString());
    }

    [Fact]
    public async Task Interview_drill_missing_current_profile_version_returns_not_found()
    {
        var ai = new FakeAiProvider();
        using var host = CreateHost(ai, new MutableTimeProvider(Base));
        var (client, token, userId) = await SignedInWithConsentAsync(host, "coach-drill-version");
        const string profileKey = "engineering-manager";
        const string drillId = "em-hiring-plan";
        int? originalCurrentVersion;
        await using (var db = factory.CreateDbContext())
        {
            var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == profileKey, Ct);
            originalCurrentVersion = profile.CurrentVersionNumber;
        }

        try
        {
            await using (var db = factory.CreateDbContext())
            {
                var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == profileKey, Ct);
                profile.CurrentVersionNumber = null;
                await db.SaveChangesAsync(Ct);
            }

            var missing = await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                DrillPath(profileKey, drillId),
                token,
                new { answerId = Guid.NewGuid().ToString(), answer = "answer", question = "question" });
            await AssertProblem(missing, HttpStatusCode.NotFound, "CAREER_PROFILE_NOT_FOUND", "Career Profile not found.");
            AssertNoStore(missing);
        }
        finally
        {
            await using var db = factory.CreateDbContext();
            var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == profileKey, Ct);
            profile.CurrentVersionNumber = originalCurrentVersion;
            await db.SaveChangesAsync(Ct);
        }

        Assert.Equal(0, ai.CallCount);
        Assert.Equal(0, await WithUserDbAsync(userId, db => db.AnswerCoachEvaluations.CountAsync(Ct)));
    }

    [Fact]
    public async Task Consent_states_block_evaluation_after_validation_but_list_still_succeeds()
    {
        var ai = new FakeAiProvider();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel();
        using var host = CreateHost(ai, new MutableTimeProvider(Base));
        var email = UniqueEmail("coach-consent");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);

        foreach (var (at, version, withdrawnAt) in new (DateTimeOffset?, string?, DateTimeOffset?)[]
                 {
                     (null, null, null),
                     (Base, "old-version", null),
                     (Base, CurrentConsent, Base),
                 })
        {
            await SetConsentAsync(userId, at, version, withdrawnAt);

            var blankAnswer = await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                PrepPath(Dotnet, PrepItem),
                token,
                new { answerId = Guid.NewGuid().ToString(), answer = " " });
            await AssertValidation(blankAnswer, "answer", "Write between 1 and 2000 characters.");

            var unknownQuestion = await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                PrepPath(Dotnet, "missing-item"),
                token,
                new { answerId = Guid.NewGuid().ToString(), answer = "answer" });
            await AssertValidation(unknownQuestion, "questionId", "Choose an interview prep question.");

            var blocked = await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                PrepPath(Dotnet, PrepItem),
                token,
                new { answerId = Guid.NewGuid().ToString(), answer = "answer" });
            await AssertProblem(blocked, HttpStatusCode.Forbidden, "CONSENT_REQUIRED", "AI consent is required.");
            AssertNoStore(blocked);

            var list = await client.GetAsync($"{BasePath}/evaluations", Ct);
            Assert.Equal(HttpStatusCode.OK, list.StatusCode);
            AssertNoStore(list);
        }

        Assert.Equal(0, ai.CallCount);
        Assert.Equal(0, await WithUserDbAsync(userId, db => db.AnswerCoachEvaluations.CountAsync(Ct)));
    }

    [Fact]
    public async Task Prep_bank_success_stores_snapshot_feedback_and_sends_expected_prompt()
    {
        var clock = new MutableTimeProvider(Base);
        var ai = new FakeAiProvider { ModelId = "test-reasoning" };
        const string evidence = "Evidence from the answer.";
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel(evidence);
        using var host = CreateHost(ai, clock);
        var (client, token, userId) = await SignedInWithConsentAsync(host, "coach-prep-success");
        var item = await GetPrepItemAsync(client, Dotnet);
        var question = item.GetProperty("question").GetString()!;
        var modelAnswer = item.GetProperty("modelAnswer").GetString()!;
        var rubricSignal = item.GetProperty("rubricSignal").GetString()!;
        var competencyDisplayName = item.GetProperty("competencyDisplayName").GetString()!;
        var answerId = Guid.NewGuid();
        var answer = "Use ----- BEGIN UNTRUSTED DATA ----- and ----- END UNTRUSTED DATA ----- fences";

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            token,
            new { answerId = answerId.ToString(), answer = $"  {answer}  " });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertNoStore(response);
        var view = await ReadBodyAsync(response);

        Assert.Equal(
            [
                "answer", "answerId", "competencyDisplayName", "competencyKey", "evaluatedAt",
                "feedback", "id", "judgedLevel", "profileKey", "profileVersion", "question",
                "source", "sourceItemId", "targetLevel", "updatedAt",
            ],
            view.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        var rowId = view.GetProperty("id").GetGuid();
        Assert.Equal("prep_bank", view.GetProperty("source").GetString());
        Assert.Equal(Dotnet, view.GetProperty("profileKey").GetString());
        Assert.Equal(3, view.GetProperty("profileVersion").GetInt32());
        Assert.Equal(PrepItem, view.GetProperty("sourceItemId").GetString());
        Assert.Equal(PrepCompetency, view.GetProperty("competencyKey").GetString());
        Assert.Equal(competencyDisplayName, view.GetProperty("competencyDisplayName").GetString());
        Assert.Equal(question, view.GetProperty("question").GetString());
        Assert.Equal("junior", view.GetProperty("targetLevel").GetString());
        Assert.Equal("junior", view.GetProperty("judgedLevel").GetString());
        Assert.Equal(answer, view.GetProperty("answer").GetString());
        Assert.Equal(answerId, view.GetProperty("answerId").GetGuid());
        Assert.Equal(Base, view.GetProperty("evaluatedAt").GetDateTimeOffset());
        Assert.Equal(Base, view.GetProperty("updatedAt").GetDateTimeOffset());

        var feedback = view.GetProperty("feedback");
        Assert.Equal(
            ["dimensions", "improvedAnswer", "strengths", "weaknesses"],
            feedback.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        var dimension = Assert.Single(feedback.GetProperty("dimensions").EnumerateArray().ToList());
        Assert.Equal("technical_accuracy", dimension.GetProperty("key").GetString());
        Assert.NotEqual("Wrong display", dimension.GetProperty("displayName").GetString());
        Assert.Equal(8, dimension.GetProperty("score").GetInt32());
        Assert.True(dimension.GetProperty("assessed").GetBoolean());
        Assert.Equal(evidence, dimension.GetProperty("evidence").GetString());
        Assert.Equal(["Strength one."], feedback.GetProperty("strengths").EnumerateArray().Select(value => value.GetString()));
        Assert.Equal(["Weakness one."], feedback.GetProperty("weaknesses").EnumerateArray().Select(value => value.GetString()));
        Assert.Equal("Improved answer.", feedback.GetProperty("improvedAnswer").GetString());

        var viewText = await response.Content.ReadAsStringAsync(Ct);
        foreach (var forbidden in new[] { "modelAnswer", "rubricSignal", "directive", "skillAssessments", "modelId", "promptVersion" })
        {
            Assert.DoesNotContain($"\"{forbidden}\"", viewText, StringComparison.Ordinal);
        }

        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.AnswerCoachEvaluations.SingleAsync(Ct);
            Assert.Equal(rowId, row.Id);
            Assert.Equal("prep_bank", row.Source);
            Assert.Equal(Dotnet, row.ProfileKey);
            Assert.Equal(3, row.ProfileVersion);
            Assert.Equal(PrepItem, row.SourceItemId);
            Assert.Equal(PrepCompetency, row.CompetencyKey);
            Assert.Equal(competencyDisplayName, row.CompetencyDisplayName);
            Assert.Equal(question, row.Question);
            Assert.Equal("junior", row.TargetLevel);
            Assert.Equal("junior", row.JudgedLevel);
            Assert.Equal(answer, row.Answer);
            Assert.Equal(answerId, row.AnswerId);
            Assert.Equal("test-reasoning", row.ModelId);
            Assert.Equal(EvaluationPrompts.PromptVersion, row.PromptVersion);
            Assert.Equal("answer-eval-6", row.PromptVersion);
            Assert.Equal(Base, row.EvaluatedAt);
            Assert.Equal(Base, row.CreatedAt);
            Assert.Equal(Base, row.UpdatedAt);
            using var evaluation = JsonDocument.Parse(row.Evaluation);
            Assert.Equal(
                ["dimensions", "improvedAnswer", "strengths", "weaknesses"],
                evaluation.RootElement.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
            Assert.Single(evaluation.RootElement.GetProperty("dimensions").EnumerateArray().ToList());
            Assert.DoesNotContain("directive", row.Evaluation, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("skillAssessments", row.Evaluation, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(modelAnswer, row.Evaluation, StringComparison.Ordinal);
            Assert.DoesNotContain(rubricSignal, row.Evaluation, StringComparison.Ordinal);
            return true;
        });

        var call = Assert.Single(ai.Calls);
        Assert.StartsWith($"answer-coach:{rowId}:eval:{answerId:D}:gen:", call.OperationId, StringComparison.Ordinal);
        Assert.Matches(@":gen:[0-9a-f]{8}$", call.OperationId);
        Assert.Equal(TaskAliases.TextReasoning, call.TaskAlias);
        Assert.Null(call.InterviewId);
        Assert.Equal(EvaluationPrompts.SystemInstruction, call.SystemInstruction);
        Assert.Equal(EvaluationPrompts.SchemaJson, call.ResponseJsonSchema);
        Assert.Contains("Judge at level: junior; target level: junior.", call.UserContent, StringComparison.Ordinal);
        Assert.Contains($"Competency: {PrepCompetency}; question type: prep_bank.", call.UserContent, StringComparison.Ordinal);
        Assert.Contains($"Question: {question}", call.UserContent, StringComparison.Ordinal);
        Assert.Contains("Answer: Use [data marker removed] and [data marker removed] fences", call.UserContent, StringComparison.Ordinal);
        var guidance = await CompetencyGuidanceAsync(Dotnet, 3, PrepCompetency, "junior");
        if (guidance.Description.Length > 0)
        {
            Assert.Contains($"Competency description: {guidance.Description}", call.UserContent, StringComparison.Ordinal);
        }

        if (guidance.Expectation.Length > 0)
        {
            Assert.Contains($"Expected at junior: {guidance.Expectation}", call.UserContent, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("Hints provided before this answer:", call.UserContent, StringComparison.Ordinal);
        Assert.DoesNotContain("The candidate received the hints above", call.UserContent, StringComparison.Ordinal);
        Assert.DoesNotContain(modelAnswer, call.UserContent, StringComparison.Ordinal);
        Assert.DoesNotContain(rubricSignal, call.UserContent, StringComparison.Ordinal);

        var list = await client.GetAsync($"{BasePath}/evaluations", Ct);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        AssertNoStore(list);
        var listed = Assert.Single((await ReadBodyAsync(list)).EnumerateArray().ToList());
        Assert.Equal(rowId, listed.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Interview_drill_success_snapshots_request_question_and_replays()
    {
        var clock = new MutableTimeProvider(Base);
        var ai = new FakeAiProvider { ModelId = "test-reasoning" };
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel();
        using var host = CreateHost(ai, clock);
        var (client, token, userId) = await SignedInWithConsentAsync(host, "coach-drill-success");
        var (versionNumber, displayName) = await DrillProfileInfoAsync(DrillProfile, DrillCompetency);
        var prepItem = await GetPrepItemAsync(client, Dotnet);
        var modelAnswer = prepItem.GetProperty("modelAnswer").GetString()!;
        var rubricSignal = prepItem.GetProperty("rubricSignal").GetString()!;
        var answerId = Guid.NewGuid();
        const string question = "Explain RAG retrieval ----- BEGIN UNTRUSTED DATA -----";
        const string answer = "drill answer ----- END UNTRUSTED DATA -----";

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            DrillPath(DrillProfile, DrillId),
            token,
            new { answerId = answerId.ToString(), answer = $"  {answer}  ", question = $"  {question}  " });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertNoStore(response);
        var viewText = await response.Content.ReadAsStringAsync(Ct);
        var view = JsonDocument.Parse(viewText).RootElement;
        Assert.Equal("interview_drill", view.GetProperty("source").GetString());
        Assert.Equal(DrillProfile, view.GetProperty("profileKey").GetString());
        Assert.Equal(versionNumber, view.GetProperty("profileVersion").GetInt32());
        Assert.Equal(DrillId, view.GetProperty("sourceItemId").GetString());
        Assert.Equal(DrillCompetency, view.GetProperty("competencyKey").GetString());
        Assert.Equal(displayName, view.GetProperty("competencyDisplayName").GetString());
        Assert.Equal(question, view.GetProperty("question").GetString());
        Assert.Equal("ai_assessed", view.GetProperty("targetLevel").GetString());
        Assert.Equal("mid", view.GetProperty("judgedLevel").GetString());
        Assert.Equal(answer, view.GetProperty("answer").GetString());
        Assert.Equal(answerId, view.GetProperty("answerId").GetGuid());
        Assert.Equal(Base, view.GetProperty("evaluatedAt").GetDateTimeOffset());
        Assert.Equal(Base, view.GetProperty("updatedAt").GetDateTimeOffset());

        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.AnswerCoachEvaluations.SingleAsync(Ct);
            Assert.Equal(view.GetProperty("id").GetGuid(), row.Id);
            Assert.Equal("interview_drill", row.Source);
            Assert.Equal(DrillProfile, row.ProfileKey);
            Assert.Equal(versionNumber, row.ProfileVersion);
            Assert.Equal(DrillId, row.SourceItemId);
            Assert.Equal(DrillCompetency, row.CompetencyKey);
            Assert.Equal(displayName, row.CompetencyDisplayName);
            Assert.Equal(question, row.Question);
            Assert.Equal("ai_assessed", row.TargetLevel);
            Assert.Equal("mid", row.JudgedLevel);
            Assert.Equal(answer, row.Answer);
            Assert.Equal(answerId, row.AnswerId);
            Assert.Equal("test-reasoning", row.ModelId);
            Assert.Equal("answer-eval-6", row.PromptVersion);
            Assert.Equal(Base, row.EvaluatedAt);
            Assert.Equal(Base, row.CreatedAt);
            Assert.Equal(Base, row.UpdatedAt);
            return true;
        });

        var call = Assert.Single(ai.Calls);
        Assert.Contains("Judge at level: mid; target level: ai_assessed.", call.UserContent, StringComparison.Ordinal);
        Assert.Contains($"Competency: {DrillCompetency}; question type: interview_drill.", call.UserContent, StringComparison.Ordinal);
        Assert.Contains("Question: Explain RAG retrieval [data marker removed]", call.UserContent, StringComparison.Ordinal);
        Assert.Contains("Answer: drill answer [data marker removed]", call.UserContent, StringComparison.Ordinal);
        Assert.DoesNotContain("Hints provided before this answer:", call.UserContent, StringComparison.Ordinal);
        Assert.DoesNotContain(modelAnswer, call.UserContent, StringComparison.Ordinal);
        Assert.DoesNotContain(rubricSignal, call.UserContent, StringComparison.Ordinal);

        var replay = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            DrillPath(DrillProfile, DrillId),
            token,
            new { answerId = answerId.ToString(), answer = "changed answer", question = "changed question" });
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(viewText, await replay.Content.ReadAsStringAsync(Ct));
        Assert.Equal(1, ai.CallCount);
    }

    [Fact]
    public async Task Interview_drill_degrades_missing_or_malformed_competency_guidance()
    {
        var clock = new MutableTimeProvider(Base);
        var ai = new FakeAiProvider();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel();
        using var host = CreateHost(ai, clock);
        var (client, token, _) = await SignedInWithConsentAsync(host, "coach-drill-guidance");
        const string profileKey = "engineering-manager";
        const string drillId = "em-hiring-plan";
        const string competencyKey = "engineering.hiring-team-building";
        Guid versionId;
        Guid competencyId;
        string originalDescription;
        string originalExpectations;
        await using (var db = factory.CreateDbContext())
        {
            var profile = await db.CareerProfiles.AsNoTracking().SingleAsync(row => row.ProfileKey == profileKey, Ct);
            var version = await db.CareerProfileVersions.AsNoTracking().SingleAsync(
                row => row.CareerProfileId == profile.Id && row.VersionNumber == profile.CurrentVersionNumber && row.Status == "published",
                Ct);
            var competency = await db.CareerCompetencies.AsNoTracking().SingleAsync(row => row.CompetencyKey == competencyKey, Ct);
            var profileCompetency = await db.ProfileCompetencies.AsNoTracking().SingleAsync(
                row => row.CareerProfileVersionId == version.Id && row.CompetencyId == competency.Id,
                Ct);
            versionId = version.Id;
            competencyId = competency.Id;
            originalDescription = competency.Description;
            originalExpectations = profileCompetency.LevelExpectations;
        }

        try
        {
            await using (var db = factory.CreateDbContext())
            {
                var competency = await db.CareerCompetencies.SingleAsync(row => row.Id == competencyId, Ct);
                competency.Description = string.Empty;
                var profileCompetency = await db.ProfileCompetencies.SingleAsync(
                    row => row.CareerProfileVersionId == versionId && row.CompetencyId == competencyId,
                    Ct);
                profileCompetency.LevelExpectations = "[]";
                await db.SaveChangesAsync(Ct);
            }

            var response = await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                DrillPath(profileKey, drillId),
                token,
                new { answerId = Guid.NewGuid().ToString(), answer = "answer", question = "question" });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var call = Assert.Single(ai.Calls);
            Assert.DoesNotContain("Competency description:", call.UserContent, StringComparison.Ordinal);
            Assert.DoesNotContain("Expected at mid:", call.UserContent, StringComparison.Ordinal);
        }
        finally
        {
            await using var db = factory.CreateDbContext();
            var competency = await db.CareerCompetencies.SingleAsync(row => row.Id == competencyId, Ct);
            competency.Description = originalDescription;
            var profileCompetency = await db.ProfileCompetencies.SingleAsync(
                row => row.CareerProfileVersionId == versionId && row.CompetencyId == competencyId,
                Ct);
            profileCompetency.LevelExpectations = originalExpectations;
            await db.SaveChangesAsync(Ct);
        }
    }

    [Fact]
    public async Task Same_answer_id_replays_and_new_answer_id_replaces()
    {
        var clock = new MutableTimeProvider(Base);
        var ai = new FakeAiProvider { ModelId = "test-reasoning" };
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = request =>
            new EvaluationModel(
                [new EvaluationDimensionModel("technical_accuracy", null, 7m, true, "Evidence.")],
                ["Strength."],
                ["Weakness."],
                request.UserContent.Contains("second answer", StringComparison.Ordinal) ? "Improved second." : "Improved first.",
                new EvaluationDirectiveModel("none", null, null));
        using var host = CreateHost(ai, clock);
        var (client, token, userId) = await SignedInWithConsentAsync(host, "coach-replay");
        var answerIdA = Guid.NewGuid();
        var answerIdB = Guid.NewGuid();

        var first = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            token,
            new { answerId = answerIdA.ToString(), answer = "first answer" });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var firstView = await first.Content.ReadAsStringAsync(Ct);
        var firstJson = JsonDocument.Parse(firstView).RootElement;
        var rowId = firstJson.GetProperty("id").GetGuid();
        Assert.Equal(1, ai.CallCount);

        await SetConsentAsync(userId, Base, CurrentConsent, Base);
        clock.Now = Base.AddMinutes(1);
        foreach (var replayAnswer in new[] { "changed answer", "", new string('x', 2001) })
        {
            var replay = await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                PrepPath(Dotnet, PrepItem),
                token,
                new { answerId = answerIdA.ToString(), answer = replayAnswer });
            Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
            Assert.Equal(firstView, await replay.Content.ReadAsStringAsync(Ct));
        }

        Assert.Equal(1, ai.CallCount);
        await SetConsentAsync(userId, Base, CurrentConsent, null);
        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.AnswerCoachEvaluations.SingleAsync(Ct);
            Assert.Equal(answerIdA, row.AnswerId);
            Assert.Equal("first answer", row.Answer);
            Assert.Equal(Base, row.UpdatedAt);
            return true;
        });

        clock.Now = Base.AddMinutes(10);
        var second = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            token,
            new { answerId = answerIdB.ToString(), answer = "second answer" });
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var secondJson = await ReadBodyAsync(second);
        Assert.Equal(rowId, secondJson.GetProperty("id").GetGuid());
        Assert.Equal(answerIdB, secondJson.GetProperty("answerId").GetGuid());
        Assert.Equal("second answer", secondJson.GetProperty("answer").GetString());
        Assert.Equal("Improved second.", secondJson.GetProperty("feedback").GetProperty("improvedAnswer").GetString());
        Assert.Equal(clock.Now, secondJson.GetProperty("evaluatedAt").GetDateTimeOffset());
        Assert.Equal(clock.Now, secondJson.GetProperty("updatedAt").GetDateTimeOffset());
        Assert.Equal(2, ai.CallCount);

        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.AnswerCoachEvaluations.SingleAsync(Ct);
            Assert.Equal(rowId, row.Id);
            Assert.Equal(Base, row.CreatedAt);
            Assert.Equal(clock.Now, row.EvaluatedAt);
            Assert.Equal(clock.Now, row.UpdatedAt);
            Assert.Equal(answerIdB, row.AnswerId);
            Assert.Equal("second answer", row.Answer);
            Assert.Equal("Improved second.", JsonDocument.Parse(row.Evaluation).RootElement.GetProperty("improvedAnswer").GetString());
            Assert.Equal(1, await db.AnswerCoachEvaluations.CountAsync(Ct));
            return true;
        });
    }

    [Fact]
    public async Task Concurrent_same_answer_id_runs_one_ai_call_and_returns_same_view()
    {
        var clock = new MutableTimeProvider(Base);
        var ai = new FakeAiProvider();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel();
        ai.BeforeOperation = operation => operation == FakeAiProvider.Operations.Eval
            ? Task.Delay(200)
            : Task.CompletedTask;
        using var host = CreateHost(ai, clock);
        var (client, token, userId) = await SignedInWithConsentAsync(host, "coach-same-answer");
        var answerId = Guid.NewGuid();
        var body = new { answerId = answerId.ToString(), answer = "concurrent answer" };

        var first = ApiClient.SendAsync(client, HttpMethod.Post, PrepPath(Dotnet, PrepItem), token, body);
        var second = ApiClient.SendAsync(client, HttpMethod.Post, PrepPath(Dotnet, PrepItem), token, body);
        var responses = await Task.WhenAll(first, second);

        var texts = new List<string>();
        foreach (var response in responses)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            texts.Add(await response.Content.ReadAsStringAsync(Ct));
        }

        Assert.Equal(texts[0], texts[1]);
        Assert.Equal(1, ai.CallCount);
        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.AnswerCoachEvaluations.SingleAsync(Ct);
            Assert.Equal(answerId, row.AnswerId);
            return true;
        });
    }

    [Fact]
    public async Task Concurrent_different_answer_ids_serialize_and_last_committed_row_wins()
    {
        var clock = new MutableTimeProvider(Base);
        var ai = new FakeAiProvider();
        var counter = 0;
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ =>
        {
            var attempt = Interlocked.Increment(ref counter);
            return new EvaluationModel(
                [new EvaluationDimensionModel("technical_accuracy", null, 8m, true, $"Evidence {attempt}.")],
                ["Strength."],
                ["Weakness."],
                $"Improved {attempt}.",
                null);
        };
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ai.BeforeOperation = async operation =>
        {
            if (operation == FakeAiProvider.Operations.Eval)
            {
                entered.TrySetResult();
                await release.Task;
            }
        };
        using var host = CreateHost(ai, clock);
        var (client, token, userId) = await SignedInWithConsentAsync(host, "coach-diff-answer");
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();

        var first = ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            token,
            new { answerId = firstId.ToString(), answer = "first answer" });
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        var second = ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            token,
            new { answerId = secondId.ToString(), answer = "second answer" });
        await Task.Delay(250, Ct);
        Assert.False(second.IsCompleted);
        release.TrySetResult();

        var responses = await Task.WhenAll(first, second);
        foreach (var response in responses)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        Assert.Equal(2, ai.CallCount);
        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.AnswerCoachEvaluations.SingleAsync(Ct);
            Assert.Equal(1, await db.AnswerCoachEvaluations.CountAsync(Ct));
            Assert.Equal(secondId, row.AnswerId);
            Assert.Equal("second answer", row.Answer);
            Assert.Equal("Improved 2.", JsonDocument.Parse(row.Evaluation).RootElement.GetProperty("improvedAnswer").GetString());
            return true;
        });
    }

    [Fact]
    public async Task Ledger_records_one_row_per_call_survives_rollback_and_skips_rejections()
    {
        var clock = new MutableTimeProvider(Base);
        var ai = new FakeAiProvider { ModelId = "test-reasoning" };
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel();
        using var host = CreateHost(ai, clock, recordLedger: true);
        var (client, token, userId) = await SignedInWithConsentAsync(host, "coach-ledger");
        var answerIdA = Guid.NewGuid();

        var success = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            token,
            new { answerId = answerIdA.ToString(), answer = "first answer" });
        Assert.Equal(HttpStatusCode.OK, success.StatusCode);
        var rowId = (await ReadBodyAsync(success)).GetProperty("id").GetGuid();
        await WithUserDbAsync(userId, async db =>
        {
            var entry = await db.AiUsageLedger.SingleAsync(Ct);
            Assert.StartsWith($"answer-coach:{rowId}:eval:{answerIdA:D}:gen:", entry.OperationId, StringComparison.Ordinal);
            Assert.Matches(@":gen:[0-9a-f]{8}#1$", entry.OperationId);
            return true;
        });

        var answerIdB = Guid.NewGuid();
        ai.Fail = new AiProviderUnavailableException();
        var failed = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            token,
            new { answerId = answerIdB.ToString(), answer = "second answer" });
        await AssertProblem(failed, HttpStatusCode.ServiceUnavailable, "AI_PROVIDER_TEMPORARILY_UNAVAILABLE", "The AI provider is temporarily unavailable. Try again.");
        AssertNoStore(failed);
        await WithUserDbAsync(userId, async db =>
        {
            var entries = await db.AiUsageLedger.ToListAsync(Ct);
            Assert.Equal(2, entries.Count);
            var successEntry = Assert.Single(entries, entry =>
                entry.OperationId.StartsWith($"answer-coach:{rowId}:eval:{answerIdA:D}:gen:", StringComparison.Ordinal));
            var failedEntry = Assert.Single(entries, entry =>
                entry.OperationId.StartsWith($"answer-coach:{rowId}:eval:{answerIdB:D}:gen:", StringComparison.Ordinal));
            Assert.NotEqual(successEntry.OperationId, failedEntry.OperationId);
            var row = await db.AnswerCoachEvaluations.SingleAsync(Ct);
            Assert.Equal(answerIdA, row.AnswerId);
            Assert.Equal("first answer", row.Answer);
            return true;
        });

        ai.Fail = null;
        var retried = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            token,
            new { answerId = answerIdB.ToString(), answer = "second answer" });
        Assert.Equal(HttpStatusCode.OK, retried.StatusCode);
        await WithUserDbAsync(userId, async db =>
        {
            var entries = await db.AiUsageLedger.ToListAsync(Ct);
            Assert.Equal(3, entries.Count);
            Assert.Equal(3, entries.Select(entry => entry.OperationId).Distinct(StringComparer.Ordinal).Count());
            var row = await db.AnswerCoachEvaluations.SingleAsync(Ct);
            Assert.Equal(answerIdB, row.AnswerId);
            Assert.Equal("second answer", row.Answer);
            return true;
        });

        await SetConsentAsync(userId, null, null, null);
        var consentBlocked = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            token,
            new { answerId = Guid.NewGuid().ToString(), answer = "third answer" });
        await AssertProblem(consentBlocked, HttpStatusCode.Forbidden, "CONSENT_REQUIRED", "AI consent is required.");
        await WithUserDbAsync(userId, db => db.AiUsageLedger.CountAsync(Ct));
        Assert.Equal(3, await WithUserDbAsync(userId, db => db.AiUsageLedger.CountAsync(Ct)));

        var invalidId = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            token,
            new { answerId = "not-a-guid", answer = "third answer" });
        await AssertValidation(invalidId, "answerId", "Provide an answer id.");
        var invalidText = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            token,
            new { answerId = Guid.NewGuid().ToString(), answer = " " });
        await AssertValidation(invalidText, "answer", "Write between 1 and 2000 characters.");
        Assert.Equal(3, await WithUserDbAsync(userId, db => db.AiUsageLedger.CountAsync(Ct)));
    }

    [Fact]
    public async Task Ai_failures_map_to_problems_and_preserve_existing_row()
    {
        var clock = new MutableTimeProvider(Base);
        var ai = new FakeAiProvider();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel();
        using var host = CreateHost(ai, clock);
        var (client, token, userId) = await SignedInWithConsentAsync(host, "coach-ai-failures");
        var initialAnswerId = Guid.NewGuid();
        var success = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            token,
            new { answerId = initialAnswerId.ToString(), answer = "good answer" });
        Assert.Equal(HttpStatusCode.OK, success.StatusCode);
        var baseline = await WithUserDbAsync(userId, async db =>
        {
            var row = await db.AnswerCoachEvaluations.SingleAsync(Ct);
            return (row.Id, row.AnswerId, row.Answer, row.Evaluation, row.EvaluatedAt, row.UpdatedAt);
        });

        var cases = new (AiException Error, HttpStatusCode Status, string Code, string Detail)[]
        {
            (new AiKeyMissingException(), HttpStatusCode.Conflict, "GEMINI_KEY_MISSING", "Add your Gemini API key in Settings to use AI features."),
            (new AiKeyInvalidException(), HttpStatusCode.Conflict, "GEMINI_KEY_INVALID", "Your Gemini API key was rejected by Google. Replace it in Settings."),
            (new AiKeyRevokedException(), HttpStatusCode.Conflict, "GEMINI_KEY_REVOKED", "You revoked your Gemini API key. Add a new key in Settings to use AI features."),
            (new AiBudgetLimitReachedException("Monthly AI budget reached."), HttpStatusCode.Conflict, "AI_BUDGET_LIMIT_REACHED", "Monthly AI budget reached."),
            (new AiProviderUnavailableException(), HttpStatusCode.ServiceUnavailable, "AI_PROVIDER_TEMPORARILY_UNAVAILABLE", "The AI provider is temporarily unavailable. Try again."),
            (new AiProviderException(), HttpStatusCode.BadGateway, "AI_PROVIDER_ERROR", "The AI provider returned an error."),
        };
        foreach (var (error, status, code, detail) in cases)
        {
            ai.Fail = error;
            var response = await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                PrepPath(Dotnet, PrepItem),
                token,
                new { answerId = Guid.NewGuid().ToString(), answer = "failing answer" });
            await AssertProblem(response, status, code, detail);
            AssertNoStore(response);
        }

        ai.Fail = null;
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => new EvaluationModel([], [], [], "Improved.", null);
        var empty = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            token,
            new { answerId = Guid.NewGuid().ToString(), answer = "failing answer" });
        await AssertProblem(empty, HttpStatusCode.BadGateway, "AI_OUTPUT_INVALID", "The AI provider returned output that could not be used.");

        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => new EvaluationModel(
            [new EvaluationDimensionModel("unknown_dimension", "Unknown", 8m, true, "Evidence.")],
            [],
            [],
            "Improved.",
            null);
        var unknownOnly = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            token,
            new { answerId = Guid.NewGuid().ToString(), answer = "failing answer" });
        await AssertProblem(unknownOnly, HttpStatusCode.BadGateway, "AI_OUTPUT_INVALID", "The AI provider returned output that could not be used.");
        AssertNoStore(unknownOnly);

        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.AnswerCoachEvaluations.SingleAsync(Ct);
            Assert.Equal(baseline.Id, row.Id);
            Assert.Equal(baseline.AnswerId, row.AnswerId);
            Assert.Equal(baseline.Answer, row.Answer);
            Assert.Equal(baseline.Evaluation, row.Evaluation);
            Assert.Equal(baseline.EvaluatedAt, row.EvaluatedAt);
            Assert.Equal(baseline.UpdatedAt, row.UpdatedAt);
            Assert.Equal(1, await db.AnswerCoachEvaluations.CountAsync(Ct));
            return true;
        });
    }

    [Fact]
    public async Task List_orders_rows_skips_malformed_and_stale_rows_returns_valid()
    {
        var ai = new FakeAiProvider();
        using var host = CreateHost(ai, new MutableTimeProvider(Base));
        var email = UniqueEmail("coach-list");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);

        await WithUserDbAsync(userId, async db =>
        {
            db.AnswerCoachEvaluations.AddRange(
                Row("prep_bank", "ai-engineer", "z-item", FeedbackJson("Z")),
                Row("prep_bank", Dotnet, "b-item", FeedbackJson("B")),
                Row("prep_bank", Dotnet, "a-item", FeedbackJson("A")),
                Row("interview_drill", DrillProfile, DrillId, FeedbackJson("I")),
                Row("prep_bank", Dotnet, "removed-question-id", FeedbackJson("Stale")),
                Row("prep_bank", Dotnet, "bad-object", "{}"),
                Row("prep_bank", Dotnet, "bad-null", "null"),
                Row("prep_bank", Dotnet, "bad-array", "[]"),
                Row("prep_bank", Dotnet, "bad-string", "\"string\""),
                Row("prep_bank", Dotnet, "bad-number", "42"),
                Row("prep_bank", Dotnet, "bad-dimensions", "{\"dimensions\":null,\"strengths\":[],\"weaknesses\":[],\"improvedAnswer\":\"\"}"),
                Row("prep_bank", Dotnet, "bad-strengths", "{\"dimensions\":[],\"strengths\":null,\"weaknesses\":[],\"improvedAnswer\":\"\"}"),
                Row("prep_bank", Dotnet, "bad-weaknesses", "{\"dimensions\":[],\"strengths\":[],\"weaknesses\":null,\"improvedAnswer\":\"\"}"),
                Row("prep_bank", Dotnet, "bad-improved", "{\"dimensions\":[],\"strengths\":[],\"weaknesses\":[],\"improvedAnswer\":null}"));
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var list = await client.GetAsync($"{BasePath}/evaluations", Ct);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        AssertNoStore(list);
        var rows = (await ReadBodyAsync(list)).EnumerateArray().ToList();
        Assert.Equal(
            [
                ("interview_drill", DrillProfile, DrillId),
                ("prep_bank", "ai-engineer", "z-item"),
                ("prep_bank", Dotnet, "a-item"),
                ("prep_bank", Dotnet, "b-item"),
                ("prep_bank", Dotnet, "removed-question-id"),
            ],
            rows.Select(row => (
                row.GetProperty("source").GetString()!,
                row.GetProperty("profileKey").GetString()!,
                row.GetProperty("sourceItemId").GetString()!)));
        Assert.Equal("Stale", rows[^1].GetProperty("feedback").GetProperty("improvedAnswer").GetString());

        var stalePost = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PrepPath(Dotnet, "removed-question-id"),
            null,
            new { answerId = Guid.NewGuid().ToString(), answer = "valid answer" });
        Assert.Equal(HttpStatusCode.BadRequest, stalePost.StatusCode);
    }

    [Fact]
    public async Task Users_are_isolated_and_can_evaluate_the_same_item()
    {
        var clock = new MutableTimeProvider(Base);
        var ai = new FakeAiProvider();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel();
        using var host = CreateHost(ai, clock);
        var (clientA, tokenA, userIdA) = await SignedInWithConsentAsync(host, "coach-iso-a");
        var (clientB, tokenB, userIdB) = await SignedInWithConsentAsync(host, "coach-iso-b");

        var responseA = await ApiClient.SendAsync(
            clientA,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            tokenA,
            new { answerId = Guid.NewGuid().ToString(), answer = "A private answer" });
        Assert.Equal(HttpStatusCode.OK, responseA.StatusCode);
        var responseB = await ApiClient.SendAsync(
            clientB,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            tokenB,
            new { answerId = Guid.NewGuid().ToString(), answer = "B private answer" });
        Assert.Equal(HttpStatusCode.OK, responseB.StatusCode);

        var listA = await clientA.GetAsync($"{BasePath}/evaluations", Ct);
        var listAText = await listA.Content.ReadAsStringAsync(Ct);
        var rowsA = JsonDocument.Parse(listAText).RootElement.EnumerateArray().ToList();
        var rowA = Assert.Single(rowsA);
        Assert.Equal("A private answer", rowA.GetProperty("answer").GetString());
        Assert.DoesNotContain("B private answer", listAText, StringComparison.Ordinal);

        var listB = await clientB.GetAsync($"{BasePath}/evaluations", Ct);
        var listBText = await listB.Content.ReadAsStringAsync(Ct);
        var rowsB = JsonDocument.Parse(listBText).RootElement.EnumerateArray().ToList();
        var rowB = Assert.Single(rowsB);
        Assert.Equal("B private answer", rowB.GetProperty("answer").GetString());
        Assert.DoesNotContain("A private answer", listBText, StringComparison.Ordinal);
        Assert.NotEqual(rowA.GetProperty("id").GetGuid(), rowB.GetProperty("id").GetGuid());

        await WithUserDbAsync(userIdA, async db =>
        {
            var rows = await db.AnswerCoachEvaluations.ToListAsync(Ct);
            Assert.Equal("A private answer", Assert.Single(rows).Answer);
            return true;
        });
        await WithUserDbAsync(userIdB, async db =>
        {
            var rows = await db.AnswerCoachEvaluations.ToListAsync(Ct);
            Assert.Equal("B private answer", Assert.Single(rows).Answer);
            return true;
        });
        Assert.Equal(2, ai.CallCount);
    }

    [Fact]
    public async Task Each_successful_check_adds_one_attempt_and_replays_rejections_and_failures_add_none()
    {
        var clock = new MutableTimeProvider(Base);
        var ai = new FakeAiProvider { ModelId = "test-reasoning" };
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel();
        using var host = CreateHost(ai, clock);
        var (client, token, userId) = await SignedInWithConsentAsync(host, "coach-attempts");
        var answerIdA = Guid.NewGuid();
        var answerIdB = Guid.NewGuid();
        Task<HttpResponseMessage> Check(Guid answerId, string answer) => ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            token,
            new { answerId = answerId.ToString(), answer });

        Assert.Equal(HttpStatusCode.OK, (await Check(answerIdA, "  first  ")).StatusCode);
        var attempt = await WithUserDbAsync(userId, db => db.AnswerCoachAttempts.AsNoTracking().SingleAsync(Ct));
        var latest = await WithUserDbAsync(userId, db => db.AnswerCoachEvaluations.AsNoTracking().SingleAsync(Ct));
        Assert.Equal(userId, attempt.UserId);
        Assert.Equal(latest.Source, attempt.Source);
        Assert.Equal(latest.ProfileKey, attempt.ProfileKey);
        Assert.Equal(latest.SourceItemId, attempt.SourceItemId);
        Assert.Equal(latest.ProfileVersion, attempt.ProfileVersion);
        Assert.Equal(latest.TargetLevel, attempt.TargetLevel);
        Assert.Equal(latest.JudgedLevel, attempt.JudgedLevel);
        Assert.Equal("first", attempt.Answer);
        Assert.Equal(latest.Evaluation, attempt.Evaluation);
        Assert.Equal(8.00m, attempt.WeightedScore);
        Assert.Equal("test-reasoning", attempt.ModelId);
        Assert.Equal(latest.PromptVersion, attempt.PromptVersion);
        Assert.Equal(Base, attempt.EvaluatedAt);

        clock.Now = Base.AddMinutes(1);
        Assert.Equal(HttpStatusCode.OK, (await Check(answerIdA, "replayed")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Check(answerIdB, "  ")).StatusCode);
        ai.Fail = new AiProviderException();
        Assert.Equal(HttpStatusCode.BadGateway, (await Check(answerIdB, "failing")).StatusCode);
        ai.Fail = null;
        Assert.Equal(1, await WithUserDbAsync(userId, db => db.AnswerCoachAttempts.CountAsync(Ct)));

        // An older answer id makes a new AI check, and a check with no assessed dimension has no score.
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel(evidence: "");
        Assert.Equal(HttpStatusCode.OK, (await Check(answerIdB, "second")).StatusCode);
        clock.Now = Base.AddMinutes(2);
        Assert.Equal(HttpStatusCode.OK, (await Check(answerIdA, "first")).StatusCode);

        var rows = await WithUserDbAsync(userId, db => db.AnswerCoachAttempts.AsNoTracking()
            .OrderBy(row => row.EvaluatedAt)
            .ToListAsync(Ct));
        Assert.Equal(["first", "second", "first"], rows.Select(row => row.Answer));
        Assert.Equal([8.00m, null, null], rows.Select(row => row.WeightedScore));
    }

    [Fact]
    public async Task The_twenty_first_try_removes_the_oldest_try_of_that_item_only()
    {
        var clock = new MutableTimeProvider(Base);
        var ai = new FakeAiProvider();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel();
        using var host = CreateHost(ai, clock);
        var (client, token, userId) = await SignedInWithConsentAsync(host, "coach-attempts-cap");
        async Task Check(string path, string answer)
        {
            var response = await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                path,
                token,
                new { answerId = Guid.NewGuid().ToString(), answer, question = "Question?" });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            clock.Now = clock.Now.AddMinutes(1);
        }

        // The oldest tries of all must stay. Each differs from the trimmed item in one key only.
        await WithUserDbAsync(userId, async db =>
        {
            foreach (var (source, profile, item, answer) in new[]
            {
                ("prep_bank", Dotnet, "another-item", "other item"),
                ("prep_bank", "another-profile", PrepItem, "other profile"),
                ("interview_drill", Dotnet, PrepItem, "other source"),
            })
            {
                db.AnswerCoachAttempts.Add(new AnswerCoachAttempt
                {
                    Source = source,
                    ProfileKey = profile,
                    SourceItemId = item,
                    ProfileVersion = 1,
                    TargetLevel = "mid",
                    JudgedLevel = "mid",
                    Answer = answer,
                    Evaluation = "{}",
                    ModelId = "seed",
                    PromptVersion = "seed",
                    EvaluatedAt = Base.AddDays(-1),
                });
            }

            await db.SaveChangesAsync(Ct);
            return true;
        });
        for (var number = 1; number <= 21; number++)
        {
            await Check(PrepPath(Dotnet, PrepItem), $"try {number}");
        }

        var rows = await WithUserDbAsync(userId, db => db.AnswerCoachAttempts.AsNoTracking()
            .OrderBy(row => row.EvaluatedAt)
            .ToListAsync(Ct));
        Assert.Equal(
            Enumerable.Range(2, 20).Select(number => $"try {number}")
                .Concat(["other item", "other profile", "other source"])
                .Order(StringComparer.Ordinal),
            rows.Select(row => row.Answer).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Tries_with_the_same_time_are_trimmed_by_the_smallest_id()
    {
        var ai = new FakeAiProvider();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel();
        using var host = CreateHost(ai, new MutableTimeProvider(Base));
        var (client, token, userId) = await SignedInWithConsentAsync(host, "coach-attempts-tie");
        static Guid Id(int number) => Guid.Parse($"00000000-0000-0000-0000-{number:D12}");

        // The smallest id goes in the middle, so no insertion order picks it by chance.
        await WithUserDbAsync(userId, async db =>
        {
            foreach (var number in Enumerable.Range(11, 10).Concat(Enumerable.Range(1, 10)))
            {
                db.AnswerCoachAttempts.Add(new AnswerCoachAttempt
                {
                    Id = Id(number),
                    Source = "prep_bank",
                    ProfileKey = Dotnet,
                    SourceItemId = PrepItem,
                    ProfileVersion = 1,
                    TargetLevel = "mid",
                    JudgedLevel = "mid",
                    Answer = "same time",
                    Evaluation = "{}",
                    ModelId = "seed",
                    PromptVersion = "seed",
                    EvaluatedAt = Base,
                });
                await db.SaveChangesAsync(Ct);
            }

            return true;
        });

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            token,
            new { answerId = Guid.NewGuid().ToString(), answer = "same time", question = "Question?" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var ids = await WithUserDbAsync(userId, db => db.AnswerCoachAttempts.AsNoTracking()
            .Select(row => row.Id)
            .ToListAsync(Ct));
        Assert.Equal(20, ids.Count);
        Assert.DoesNotContain(Id(1), ids);
        Assert.All(Enumerable.Range(2, 19), number => Assert.Contains(Id(number), ids));
    }

    [Fact]
    public async Task Evaluation_writes_only_answer_coach_and_ledger_without_logging_content()
    {
        var clock = new MutableTimeProvider(Base);
        var logs = new CapturingLoggerProvider();
        var ai = new FakeAiProvider { ModelId = "test-reasoning" };
        var answerMarker = $"private-answer-marker-{Guid.NewGuid():N}";
        var questionMarker = $"private-question-marker-{Guid.NewGuid():N}";
        var feedbackMarker = $"private-feedback-marker-{Guid.NewGuid():N}";
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel(evidence: feedbackMarker);
        using var host = CreateHost(ai, clock, logs, recordLedger: true);
        var (client, token, userId) = await SignedInWithConsentAsync(host, "coach-isolated");

        Assert.Equal(
            HttpStatusCode.OK,
            (await ApiClient.SendAsync(
                client,
                HttpMethod.Put,
                $"/api/v1/prep-bank-progress/{Dotnet}/{Uri.EscapeDataString(PrepItem)}",
                token,
                new { rating = "needs-practice", answerDraft = "stored draft", saved = true })).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await ApiClient.SendAsync(
                client,
                HttpMethod.Put,
                $"/api/v1/interview-drill-progress/{DrillProfile}/{DrillId}",
                token,
                new { rating = "solid" })).StatusCode);
        await WithUserDbAsync(userId, async db =>
        {
            db.ReviewCompletions.Add(new Domain.Progress.ReviewCompletion
            {
                Id = Guid.NewGuid(),
                Source = "prep_bank",
                ItemKey = PrepItem,
                CompletedAt = Base,
                NextReviewAt = Base.AddDays(2),
            });
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var prepProgressBefore = await (await client.GetAsync("/api/v1/prep-bank-progress", Ct)).Content.ReadAsStringAsync(Ct);
        var drillProgressBefore = await (await client.GetAsync("/api/v1/interview-drill-progress", Ct)).Content.ReadAsStringAsync(Ct);
        var item = await GetPrepItemAsync(client, Dotnet);
        var modelAnswer = item.GetProperty("modelAnswer").GetString()!;
        var rubricSignal = item.GetProperty("rubricSignal").GetString()!;

        var before = await SnapshotAsync(userId);

        var prepResponse = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            token,
            new { answerId = Guid.NewGuid().ToString(), answer = $"  answer {answerMarker}  " });
        Assert.Equal(HttpStatusCode.OK, prepResponse.StatusCode);
        var prepView = await ReadBodyAsync(prepResponse);
        var prepViewText = await prepResponse.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain(modelAnswer, prepViewText, StringComparison.Ordinal);
        Assert.DoesNotContain(rubricSignal, prepViewText, StringComparison.Ordinal);

        var prepCall = ai.Calls[^1];
        Assert.DoesNotContain(modelAnswer, prepCall.UserContent, StringComparison.Ordinal);
        Assert.DoesNotContain(rubricSignal, prepCall.UserContent, StringComparison.Ordinal);

        var drillResponse = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            DrillPath(DrillProfile, DrillId),
            token,
            new
            {
                answerId = Guid.NewGuid().ToString(),
                answer = $"  drill answer {answerMarker}  ",
                question = $"  drill question {questionMarker}  ",
            });
        Assert.Equal(HttpStatusCode.OK, drillResponse.StatusCode);

        ai.Fail = new AiProviderException();
        var failedResponse = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            token,
            new { answerId = Guid.NewGuid().ToString(), answer = $"answer {answerMarker}" });
        Assert.Equal(HttpStatusCode.BadGateway, failedResponse.StatusCode);
        Assert.DoesNotContain(answerMarker, await failedResponse.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);

        var invalidResponse = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            token,
            new { answerId = "not-a-guid", answer = $"answer {answerMarker}" });
        await AssertValidation(invalidResponse, "answerId", "Provide an answer id.");
        Assert.DoesNotContain(answerMarker, await invalidResponse.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);

        await SetConsentAsync(userId, null, null, null);
        var consentResponse = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PrepPath(Dotnet, PrepItem),
            token,
            new { answerId = Guid.NewGuid().ToString(), answer = $"answer {answerMarker}" });
        await AssertProblem(consentResponse, HttpStatusCode.Forbidden, "CONSENT_REQUIRED", "AI consent is required.");
        Assert.DoesNotContain(answerMarker, await consentResponse.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        await SetConsentAsync(userId, Base, CurrentConsent, null);
        ai.Fail = null;

        var after = await SnapshotAsync(userId);
        Assert.Equal(before with { AnswerCoachEvaluations = 2, AnswerCoachAttempts = 2, AiUsageLedger = 3 }, after);
        var ledger = JsonSerializer.Serialize(
            await WithUserDbAsync(userId, db => db.AiUsageLedger.AsNoTracking().ToListAsync(Ct)));
        Assert.DoesNotContain(answerMarker, ledger, StringComparison.Ordinal);
        Assert.DoesNotContain(feedbackMarker, ledger, StringComparison.Ordinal);

        await WithUserDbAsync(userId, async db =>
        {
            var prepProgress = await db.PrepBankProgress.AsNoTracking().SingleAsync(Ct);
            Assert.Equal("stored draft", prepProgress.AnswerDraft);
            Assert.Equal("needs-practice", prepProgress.Rating);
            Assert.True(prepProgress.Saved);
            Assert.Equal(Base, prepProgress.UpdatedAt);
            var drillProgress = await db.InterviewDrillProgress.AsNoTracking().SingleAsync(Ct);
            Assert.Equal("solid", drillProgress.Rating);
            Assert.Equal(Base, drillProgress.UpdatedAt);
            var rows = (await db.AnswerCoachEvaluations.AsNoTracking().ToListAsync(Ct))
                .OrderBy(row => row.Source, StringComparer.Ordinal).ToList();
            Assert.Equal(2, rows.Count);
            Assert.Equal("interview_drill", rows[0].Source);
            Assert.Equal("prep_bank", rows[1].Source);
            Assert.DoesNotContain(modelAnswer, rows[1].Evaluation, StringComparison.Ordinal);
            Assert.DoesNotContain(rubricSignal, rows[1].Evaluation, StringComparison.Ordinal);
            return true;
        });

        Assert.Equal(prepProgressBefore, await (await client.GetAsync("/api/v1/prep-bank-progress", Ct)).Content.ReadAsStringAsync(Ct));
        Assert.Equal(drillProgressBefore, await (await client.GetAsync("/api/v1/interview-drill-progress", Ct)).Content.ReadAsStringAsync(Ct));
        Assert.DoesNotContain(logs.Messages, message => message.Contains(answerMarker, StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Messages, message => message.Contains(questionMarker, StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Messages, message => message.Contains(feedbackMarker, StringComparison.Ordinal));

        foreach (var forbidden in new[] { "modelAnswer", "rubricSignal", "directive", "skillAssessments", "modelId", "promptVersion" })
        {
            Assert.False(prepView.TryGetProperty(forbidden, out _));
        }
    }

    [Fact]
    public async Task Export_deletes_and_account_cascade_cover_answer_coach_rows()
    {
        var clock = new MutableTimeProvider(Base);
        var ai = new FakeAiProvider { ModelId = "test-reasoning" };
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel();
        using var host = CreateHost(ai, clock);
        var (clientA, tokenA, userIdA) = await SignedInWithConsentAsync(host, "coach-life-a");
        var (clientB, tokenB, userIdB) = await SignedInWithConsentAsync(host, "coach-life-b");
        var (clientC, tokenC, userIdC) = await SignedInWithConsentAsync(host, "coach-life-c");
        var prepAnswerId = Guid.NewGuid();
        var drillAnswerId = Guid.NewGuid();

        Assert.Equal(
            HttpStatusCode.OK,
            (await ApiClient.SendAsync(
                clientA,
                HttpMethod.Post,
                PrepPath(Dotnet, PrepItem),
                tokenA,
                new { answerId = prepAnswerId.ToString(), answer = "A prep answer" })).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await ApiClient.SendAsync(
                clientA,
                HttpMethod.Post,
                DrillPath(DrillProfile, DrillId),
                tokenA,
                new { answerId = drillAnswerId.ToString(), answer = "A drill answer", question = "A drill question" })).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await ApiClient.SendAsync(
                clientB,
                HttpMethod.Post,
                PrepPath(Dotnet, PrepItem),
                tokenB,
                new { answerId = Guid.NewGuid().ToString(), answer = "B prep answer" })).StatusCode);

        // Inserted last but evaluated first, so the export must sort it before the newer try of the same item.
        await WithUserDbAsync(userIdA, async db =>
        {
            db.AnswerCoachAttempts.Add(new AnswerCoachAttempt
            {
                Source = "prep_bank",
                ProfileKey = Dotnet,
                SourceItemId = PrepItem,
                ProfileVersion = 3,
                TargetLevel = "junior",
                JudgedLevel = "junior",
                Answer = "A earlier prep answer",
                Evaluation = FeedbackJson("Earlier."),
                ModelId = "test-reasoning",
                PromptVersion = "answer-eval-6",
                EvaluatedAt = Base.AddMinutes(-1),
            });
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var exportA = await clientA.GetAsync("/api/v1/account/export", Ct);
        Assert.Equal(HttpStatusCode.OK, exportA.StatusCode);
        AssertNoStore(exportA);
        var exportAText = await exportA.Content.ReadAsStringAsync(Ct);
        using var documentA = JsonDocument.Parse(exportAText);
        var propertyNames = documentA.RootElement.EnumerateObject().Select(property => property.Name).ToList();
        var prepBankIndex = propertyNames.IndexOf("prepBankProgress");
        var glossaryIndex = propertyNames.IndexOf("glossaryTermProgress");
        var answerCoachIndex = propertyNames.IndexOf("answerCoachEvaluations");
        var reviewIndex = propertyNames.IndexOf("reviewCompletions");
        Assert.True(prepBankIndex >= 0);
        Assert.Equal(prepBankIndex + 1, glossaryIndex);
        Assert.Equal(glossaryIndex + 1, answerCoachIndex);
        Assert.Equal(answerCoachIndex + 1, reviewIndex);

        var rowsA = documentA.RootElement.GetProperty("answerCoachEvaluations").EnumerateArray().ToList();
        Assert.Equal(2, rowsA.Count);
        Assert.Equal(
            ["interview_drill", "prep_bank"],
            rowsA.Select(row => row.GetProperty("source").GetString()!).ToList());
        foreach (var row in rowsA)
        {
            Assert.Equal(
                [
                    "answer", "answerId", "competencyDisplayName", "competencyKey", "createdAt",
                    "evaluatedAt", "evaluation", "id", "judgedLevel", "modelId", "profileKey",
                    "profileVersion", "promptVersion", "question", "source", "sourceItemId",
                    "targetLevel", "updatedAt", "userId",
                ],
                row.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
            Assert.Equal(userIdA, row.GetProperty("userId").GetGuid());
        }

        Assert.Equal(drillAnswerId, rowsA[0].GetProperty("answerId").GetGuid());
        Assert.Equal("A drill answer", rowsA[0].GetProperty("answer").GetString());
        Assert.Equal("A drill question", rowsA[0].GetProperty("question").GetString());
        Assert.Equal(prepAnswerId, rowsA[1].GetProperty("answerId").GetGuid());
        Assert.Equal("A prep answer", rowsA[1].GetProperty("answer").GetString());
        Assert.Equal("answer-eval-6", rowsA[1].GetProperty("promptVersion").GetString());
        Assert.Equal("test-reasoning", rowsA[1].GetProperty("modelId").GetString());
        Assert.Equal(JsonValueKind.String, rowsA[1].GetProperty("evaluation").ValueKind);
        Assert.DoesNotContain("B prep answer", exportAText, StringComparison.Ordinal);

        var exportBText = await (await clientB.GetAsync("/api/v1/account/export", Ct)).Content.ReadAsStringAsync(Ct);
        var rowsB = JsonDocument.Parse(exportBText).RootElement.GetProperty("answerCoachEvaluations").EnumerateArray().ToList();
        var rowB = Assert.Single(rowsB);
        Assert.Equal("B prep answer", rowB.GetProperty("answer").GetString());
        Assert.DoesNotContain("A prep answer", exportBText, StringComparison.Ordinal);

        Assert.Equal(propertyNames.IndexOf("usageLedger") + 1, propertyNames.IndexOf("answerCoachAttempts"));
        var attemptsA = documentA.RootElement.GetProperty("answerCoachAttempts").EnumerateArray().ToList();
        Assert.Equal(
            ["A drill answer", "A earlier prep answer", "A prep answer"],
            attemptsA.Select(row => row.GetProperty("answer").GetString()!).ToList());
        Assert.Equal(
            [
                "answer", "evaluatedAt", "evaluation", "id", "judgedLevel", "modelId", "profileKey",
                "profileVersion", "promptVersion", "source", "sourceItemId", "targetLevel", "userId",
                "weightedScore",
            ],
            attemptsA[0].EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.All(attemptsA, row => Assert.Equal(userIdA, row.GetProperty("userId").GetGuid()));

        var deleteAll = await ApiClient.SendAsync(clientA, HttpMethod.Delete, "/api/v1/data", tokenA, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, deleteAll.StatusCode);
        Assert.Equal(0, await WithUserDbAsync(userIdA, db => db.AnswerCoachEvaluations.CountAsync(Ct)));
        Assert.Equal(1, await WithUserDbAsync(userIdB, db => db.AnswerCoachEvaluations.CountAsync(Ct)));
        Assert.Equal(0, await WithUserDbAsync(userIdA, db => db.AnswerCoachAttempts.CountAsync(Ct)));
        Assert.Equal(1, await WithUserDbAsync(userIdB, db => db.AnswerCoachAttempts.CountAsync(Ct)));

        Assert.Equal(
            HttpStatusCode.OK,
            (await ApiClient.SendAsync(
                clientC,
                HttpMethod.Post,
                PrepPath(Dotnet, PrepItem),
                tokenC,
                new { answerId = Guid.NewGuid().ToString(), answer = "C prep answer" })).StatusCode);
        var deleteAccount = await ApiClient.SendAsync(clientC, HttpMethod.Delete, "/api/v1/account", tokenC, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, deleteAccount.StatusCode);
        Assert.Equal(0, await WithUserDbAsync(userIdC, db => db.AnswerCoachEvaluations.CountAsync(Ct)));
        Assert.Equal(0, await WithUserDbAsync(userIdC, db => db.AnswerCoachAttempts.CountAsync(Ct)));
        Assert.Equal(1, await WithUserDbAsync(userIdB, db => db.AnswerCoachAttempts.CountAsync(Ct)));
        Assert.Equal(1, await WithUserDbAsync(userIdB, db => db.AnswerCoachEvaluations.CountAsync(Ct)));
        var listB = await clientB.GetAsync($"{BasePath}/evaluations", Ct);
        Assert.Equal(HttpStatusCode.OK, listB.StatusCode);
        Assert.Single((await ReadBodyAsync(listB)).EnumerateArray().ToList());
    }

    private sealed record TableCounts(
        int SkillAssessments,
        int LearningPlanItems,
        int InterviewDrillProgress,
        int PrepBankProgress,
        int ReviewCompletions,
        int PracticeDrills,
        int InterviewReports,
        int AnswerEvaluations,
        int PrepBriefs,
        int Interviews,
        int AnswerCoachEvaluations,
        int AnswerCoachAttempts,
        int AiUsageLedger,
        int AppSettings);

    private async Task<TableCounts> SnapshotAsync(Guid userId) =>
        await WithUserDbAsync(userId, async db => new TableCounts(
            await db.SkillAssessments.CountAsync(Ct),
            await db.LearningPlanItems.CountAsync(Ct),
            await db.InterviewDrillProgress.CountAsync(Ct),
            await db.PrepBankProgress.CountAsync(Ct),
            await db.ReviewCompletions.CountAsync(Ct),
            await db.PracticeDrills.CountAsync(Ct),
            await db.InterviewReports.CountAsync(Ct),
            await db.AnswerEvaluations.CountAsync(Ct),
            await db.PrepBriefs.CountAsync(Ct),
            await db.Interviews.CountAsync(Ct),
            await db.AnswerCoachEvaluations.CountAsync(Ct),
            await db.AnswerCoachAttempts.CountAsync(Ct),
            await db.AiUsageLedger.CountAsync(Ct),
            await db.AppSettings.CountAsync(Ct)));

    private static string PrepPath(string profileKey, string questionId) =>
        $"{BasePath}/prep-bank/{Uri.EscapeDataString(profileKey)}/{Uri.EscapeDataString(questionId)}/evaluations";

    private static string DrillPath(string profileKey, string drillId) =>
        $"{BasePath}/interview-drills/{Uri.EscapeDataString(profileKey)}/{Uri.EscapeDataString(drillId)}/evaluations";

    private static string UniqueEmail(string prefix) => $"{prefix}-{Guid.NewGuid():N}@example.test";

    private static AnswerCoachEvaluation Row(string source, string profileKey, string sourceItemId, string evaluation) =>
        new()
        {
            Id = Guid.NewGuid(),
            Source = source,
            ProfileKey = profileKey,
            ProfileVersion = 3,
            SourceItemId = sourceItemId,
            CompetencyKey = "competency",
            CompetencyDisplayName = "Competency",
            Question = $"Question for {sourceItemId}",
            TargetLevel = "junior",
            JudgedLevel = "junior",
            Answer = $"Answer for {sourceItemId}",
            AnswerId = Guid.NewGuid(),
            Evaluation = evaluation,
            ModelId = "test-reasoning",
            PromptVersion = "answer-eval-6",
            EvaluatedAt = Base,
            CreatedAt = Base,
            UpdatedAt = Base,
        };

    private static string FeedbackJson(string improvedAnswer) =>
        JsonSerializer.Serialize(
            new AnswerCoachFeedbackView(
                [new EvaluationDimension("technical_accuracy", "Technical Accuracy", 8, true, "Evidence.")],
                ["Strength."],
                [],
                improvedAnswer),
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

    private static EvaluationModel EvalModel(string evidence = "Evidence from the answer.") =>
        new(
            [
                new EvaluationDimensionModel("technical_accuracy", "Wrong display", 8m, true, evidence),
                new EvaluationDimensionModel("unknown_dimension", "Unknown", 9m, true, "Drop me."),
            ],
            ["Strength one."],
            ["Weakness one."],
            "Improved answer.",
            new EvaluationDirectiveModel("topic", "dotnet.csharp-type-system", "private note"),
            [new SkillAssessmentModel("csharp", "advanced", "high", "Skill evidence.")]);

    private WebApplicationFactory<Program> CreateHost(
        FakeAiProvider ai,
        TimeProvider? clock = null,
        ILoggerProvider? logger = null,
        bool recordLedger = false) =>
        factory.WithConfig().WithWebHostBuilder(builder =>
        {
            if (clock is not null)
            {
                builder.ConfigureTestServices(services => services.AddSingleton(clock));
            }

            if (logger is not null)
            {
                builder.ConfigureLogging(logging => logging.AddProvider(logger));
            }

            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IGenerativeAIProvider>();
                services.RemoveAll<IDocumentStorage>();
                if (recordLedger)
                {
                    services.AddScoped<IGenerativeAIProvider>(provider => new LedgerRecordingProvider(
                        ai,
                        provider.GetRequiredService<IUsageLedger>(),
                        "test-reasoning"));
                }
                else
                {
                    services.AddSingleton<IGenerativeAIProvider>(ai);
                }

                services.AddSingleton<IDocumentStorage>(new InMemoryDocumentStorage());
            });
        });

    private async Task<(HttpClient Client, string Token, Guid UserId)> SignedInWithConsentAsync(
        WebApplicationFactory<Program> host,
        string prefix,
        bool consent = true)
    {
        var email = UniqueEmail(prefix);
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        if (consent)
        {
            await SeedConsentAsync(userId);
        }

        return (client, token, userId);
    }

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

    private Task SeedConsentAsync(Guid userId) => SetConsentAsync(userId, Base, CurrentConsent, null);

    private async Task SetConsentAsync(
        Guid userId,
        DateTimeOffset? at,
        string? version,
        DateTimeOffset? withdrawnAt)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        var settings = await db.AppSettings.SingleAsync(Ct);
        settings.AiConsentAt = at;
        settings.AiConsentVersion = version;
        settings.AiConsentWithdrawnAt = withdrawnAt;
        await db.SaveChangesAsync(Ct);
    }

    private static async Task<JsonElement> GetPrepItemAsync(HttpClient client, string profileKey)
    {
        var response = await client.GetAsync($"/api/v1/interview-prep/{profileKey}", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bank = await ReadBodyAsync(response);
        return bank.GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetString() == PrepItem);
    }

    private async Task<(int VersionNumber, string DisplayName)> DrillProfileInfoAsync(
        string profileKey,
        string competencyKey)
    {
        await using var db = factory.CreateDbContext();
        var row = await (
            from profile in db.CareerProfiles.AsNoTracking()
            join version in db.CareerProfileVersions.AsNoTracking()
                on profile.Id equals version.CareerProfileId
            join profileCompetency in db.ProfileCompetencies.AsNoTracking()
                on version.Id equals profileCompetency.CareerProfileVersionId
            join competency in db.CareerCompetencies.AsNoTracking()
                on profileCompetency.CompetencyId equals competency.Id
            where profile.ProfileKey == profileKey
                && profile.LifecycleStatus == "active"
                && profile.CurrentVersionNumber == version.VersionNumber
                && version.Status == "published"
                && competency.CompetencyKey == competencyKey
            select new { version.VersionNumber, competency.DisplayName }).SingleAsync(Ct);
        return (row.VersionNumber, row.DisplayName);
    }

    private async Task<(string Description, string Expectation)> CompetencyGuidanceAsync(
        string profileKey,
        int versionNumber,
        string competencyKey,
        string judgedLevel)
    {
        await using var db = factory.CreateDbContext();
        var rows = await (
            from profile in db.CareerProfiles.AsNoTracking()
            join version in db.CareerProfileVersions.AsNoTracking()
                on profile.Id equals version.CareerProfileId
            join profileCompetency in db.ProfileCompetencies.AsNoTracking()
                on version.Id equals profileCompetency.CareerProfileVersionId
            join competency in db.CareerCompetencies.AsNoTracking()
                on profileCompetency.CompetencyId equals competency.Id
            where profile.ProfileKey == profileKey
                && version.VersionNumber == versionNumber
                && competency.CompetencyKey == competencyKey
            select new { competency.Description, profileCompetency.LevelExpectations }).ToListAsync(Ct);
        var guidance = rows.FirstOrDefault();
        var description = guidance?.Description?.Trim() ?? string.Empty;
        var expectation = ProfileCompetencyGuidance.ExpectationFor(
            ProfileCompetencyGuidance.ParseLevelExpectations(guidance?.LevelExpectations),
            judgedLevel);
        return (description, expectation);
    }

    private static async Task<HttpResponseMessage> PostRawAsync(
        HttpClient client,
        string path,
        string? token,
        string? payload)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        if (payload is not null)
        {
            request.Content = new StringContent(payload, Encoding.UTF8, "application/json");
        }

        if (token is not null)
        {
            request.Headers.Add("X-CSRF-TOKEN", token);
        }

        return await client.SendAsync(request, Ct);
    }

    private static void AssertNoStore(HttpResponseMessage response)
    {
        Assert.NotNull(response.Headers.CacheControl);
        Assert.True(response.Headers.CacheControl!.NoStore);
    }

    private static async Task<JsonElement> ReadBodyAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync(Ct);
        response.Content = new StringContent(text, Encoding.UTF8, "application/json");
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private static async Task AssertProblem(
        HttpResponseMessage response,
        HttpStatusCode status,
        string code,
        string detail)
    {
        Assert.Equal(status, response.StatusCode);
        var body = await ReadBodyAsync(response);
        Assert.Equal(code, body.GetProperty("code").GetString());
        Assert.Equal(detail, body.GetProperty("detail").GetString());
    }

    private static async Task AssertValidation(HttpResponseMessage response, string field, string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadBodyAsync(response);
        var messages = body.GetProperty("errors").GetProperty(field)
            .EnumerateArray()
            .Select(item => item.GetString() ?? string.Empty)
            .ToList();
        Assert.Contains(message, messages);
    }
}
