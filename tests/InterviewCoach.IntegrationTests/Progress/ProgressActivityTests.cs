using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.Ai;
using InterviewCoach.Domain.AnswerCoach;
using InterviewCoach.Domain.Audit;
using InterviewCoach.Domain.Coding;
using InterviewCoach.Domain.Drills;
using InterviewCoach.Domain.Glossary;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.PrepBank;
using InterviewCoach.Domain.Progress;
using InterviewCoach.Domain.Study;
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

namespace InterviewCoach.IntegrationTests.Progress;

[Collection("api-progress")]
public sealed class ProgressActivityTests(ApiFactory factory) : IAsyncLifetime
{
    private const string BasePath = "/api/v1/progress/activity";
    private const string Dotnet = "dotnet-backend-engineer";

    private static readonly DateTimeOffset Base = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset WeekStartUtc = new(2026, 12, 20, 16, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset WeekEndUtc = new(2026, 12, 27, 16, 0, 0, TimeSpan.Zero);

    private static readonly string[] RootProperties = ["counts", "timeline", "weekEnd", "weekStart"];

    private static readonly string[] CountsProperties =
    [
        "codingAttempts",
        "drillRatings",
        "glossaryRatings",
        "interviews",
        "lessons",
        "prepBankRatings",
        "practiceDrills",
        "quizAttempts",
        "quizMisses",
        "reviews",
        "total",
    ];

    private static readonly string[] EventProperties = ["href", "id", "occurredAt", "type"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await CleanupAsync();

    public async ValueTask DisposeAsync() => await CleanupAsync();

    [Fact]
    public async Task Signed_out_onboarding_limited_key_free_and_outdated_or_withdrawn_consent_behaviour()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        using (var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        }))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(BasePath, Ct)).StatusCode);
        }

        var onboardingEmail = UniqueEmail("activity-onboarding");
        var (onboardingClient, _) = await ApiClient.SignedInAsync(
            host,
            email: onboardingEmail,
            completeOnboarding: false);
        var blocked = await onboardingClient.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        var blockedBody = await ReadBodyAsync(blocked);
        Assert.Equal("ONBOARDING_REQUIRED", blockedBody.GetProperty("code").GetString());

        var (client, token, userId, email) = await SignedInAsync(host, "activity-consent");
        var noKey = await client.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, noKey.StatusCode);
        AssertNoStore(noKey);
        var plainText = await noKey.Content.ReadAsStringAsync(Ct);

        var withQuery = await client.GetAsync($"{BasePath}?foo=bar&limit=1&careerProfileKey=x", Ct);
        Assert.Equal(HttpStatusCode.OK, withQuery.StatusCode);
        AssertNoStore(withQuery);
        Assert.Equal(plainText, await withQuery.Content.ReadAsStringAsync(Ct));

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
                SET ai_consent_version = 'old-version', ai_consent_at = {Base}, ai_consent_withdrawn_at = NULL
                WHERE user_id = {userId}
                """,
                Ct);
        }

        var outdated = await client.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, outdated.StatusCode);
        AssertNoStore(outdated);
        var outdatedText = await outdated.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain(email, outdatedText, StringComparison.Ordinal);

        foreach (var method in new[] { HttpMethod.Post, HttpMethod.Put, HttpMethod.Delete })
        {
            var response = await ApiClient.SendAsync(client, method, BasePath, token, null);
            Assert.True(
                response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed,
                $"Expected 404 or 405 for {method}, got {(int)response.StatusCode}.");
        }
    }

    [Fact]
    public async Task Fresh_user_returns_zero_counts_empty_timeline_and_exact_manila_week()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var (client, _, _, email) = await SignedInAsync(host, "activity-fresh");

        var response = await client.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertNoStore(response);
        var text = await response.Content.ReadAsStringAsync(Ct);
        var body = JsonDocument.Parse(text).RootElement;

        AssertPropertySet(body, RootProperties);
        var counts = body.GetProperty("counts");
        AssertPropertySet(counts, CountsProperties);
        foreach (var name in CountsProperties)
        {
            Assert.Equal(0, counts.GetProperty(name).GetInt32());
        }

        Assert.Equal(0, body.GetProperty("timeline").GetArrayLength());
        Assert.Contains("\"weekStart\":\"2026-12-21T00:00:00+08:00\"", text, StringComparison.Ordinal);
        Assert.Contains("\"weekEnd\":\"2026-12-28T00:00:00+08:00\"", text, StringComparison.Ordinal);
        var weekStart = body.GetProperty("weekStart").GetDateTimeOffset();
        var weekEnd = body.GetProperty("weekEnd").GetDateTimeOffset();
        Assert.Equal(new DateTimeOffset(2026, 12, 21, 0, 0, 0, TimeSpan.FromHours(8)), weekStart);
        Assert.Equal(new DateTimeOffset(2026, 12, 28, 0, 0, 0, TimeSpan.FromHours(8)), weekEnd);
        Assert.Equal(TimeSpan.FromHours(8), weekStart.Offset);
        Assert.Equal(TimeSpan.FromHours(8), weekEnd.Offset);
        Assert.DoesNotContain("userId", text, StringComparison.Ordinal);
        Assert.DoesNotContain("email", text, StringComparison.Ordinal);
        Assert.DoesNotContain(email, text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Week_counts_cover_all_nine_sources_with_boundaries_and_exclusions()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var (client, _, userId, _) = await SignedInAsync(host, "activity-counts");
        var profile = await ProfileAsync(Dotnet);
        var insideEnd = WeekEndUtc.AddMicroseconds(-1);

        await WithUserDbAsync(userId, async db =>
        {
            var activeInterviewId = Id(1201);
            var activeTurnId = Id(1202);
            db.ReviewCompletions.AddRange(
                Review(Id(1203), WeekStartUtc, "count-review-in-start"),
                Review(Id(1204), insideEnd, "count-review-in-end"),
                Review(Id(1205), WeekStartUtc.AddMicroseconds(-1), "count-review-out-start"),
                Review(Id(1206), WeekEndUtc, "count-review-out-end"));

            var workspaceId = Id(1207);
            db.StudyWorkspaces.Add(Workspace(workspaceId, Base));
            db.StudyLessons.AddRange(
                Lesson(Id(1208), workspaceId, 1, Base, WeekStartUtc),
                Lesson(Id(1209), workspaceId, 2, Base, insideEnd),
                Lesson(Id(1210), workspaceId, 3, Base, null),
                Lesson(Id(1211), workspaceId, 4, Base, WeekStartUtc.AddMicroseconds(-1)),
                Lesson(Id(1212), workspaceId, 5, Base, WeekEndUtc));

            db.StudyQuizAttempts.AddRange(
                QuizAttempt(Id(1213), Id(1208), WeekStartUtc, 1, 4),
                QuizAttempt(Id(1214), Id(1209), insideEnd, 4, 4),
                QuizAttempt(Id(1215), Id(1208), WeekStartUtc.AddMicroseconds(-1), 0, 4),
                QuizAttempt(Id(1216), Id(1209), WeekEndUtc, 0, 4));

            db.InterviewDrillProgress.AddRange(
                DrillProgress(Id(1217), "ai-engineer", "count-drill-1", "ai.retrieval", WeekStartUtc),
                DrillProgress(Id(1218), "ai-engineer", "count-drill-2", "ai.retrieval", insideEnd),
                DrillProgress(Id(1219), "ai-engineer", "count-drill-3", "ai.retrieval", WeekStartUtc.AddMicroseconds(-1)),
                DrillProgress(Id(1220), "ai-engineer", "count-drill-4", "ai.retrieval", WeekEndUtc));

            db.PrepBankProgress.AddRange(
                PrepBank(Id(1221), Dotnet, "count-question-1", "dotnet.x", WeekStartUtc, WeekStartUtc),
                PrepBank(Id(1222), Dotnet, "count-question-2", "dotnet.x", insideEnd, insideEnd),
                PrepBank(Id(1223), Dotnet, "count-question-3", "dotnet.x", Base, null),
                PrepBank(Id(1224), Dotnet, "count-question-4", "dotnet.x", WeekStartUtc.AddMicroseconds(-1), WeekStartUtc.AddMicroseconds(-1)),
                PrepBank(Id(1225), Dotnet, "count-question-5", "dotnet.x", WeekEndUtc, WeekEndUtc));

            db.GlossaryTermProgresses.AddRange(
                Glossary(Id(1226), "count-term-1", WeekStartUtc, WeekStartUtc),
                Glossary(Id(1227), "count-term-2", insideEnd, insideEnd),
                Glossary(Id(1228), "count-term-3", Base, null, saved: true),
                Glossary(Id(1229), "count-term-4", WeekStartUtc.AddMicroseconds(-1), WeekStartUtc.AddMicroseconds(-1)),
                Glossary(Id(1230), "count-term-5", WeekEndUtc, WeekEndUtc));

            db.CodingAttempts.AddRange(
                Coding(Id(1231), "count-challenge-1", WeekStartUtc),
                Coding(Id(1232), "count-challenge-2", insideEnd),
                Coding(Id(1233), "count-challenge-3", WeekStartUtc.AddMicroseconds(-1)),
                Coding(Id(1234), "count-challenge-4", WeekEndUtc));

            db.Interviews.AddRange(
                InterviewRow(profile, activeInterviewId, InterviewStatuses.Active, Base, Base),
                InterviewRow(profile, Id(1235), InterviewStatuses.Ended, Base, WeekStartUtc),
                InterviewRow(profile, Id(1236), InterviewStatuses.Ended, Base, insideEnd),
                InterviewRow(profile, Id(1238), InterviewStatuses.Ended, Base, null),
                InterviewRow(profile, Id(1239), InterviewStatuses.Ended, Base, WeekStartUtc.AddMicroseconds(-1)),
                InterviewRow(profile, Id(1240), InterviewStatuses.Ended, Base, WeekEndUtc));
            db.InterviewTurns.Add(Turn(activeTurnId, activeInterviewId, 1, Base));

            db.PracticeDrills.AddRange(
                PracticeDrill(profile, Id(1241), activeInterviewId, activeTurnId, WeekStartUtc),
                PracticeDrill(profile, Id(1242), activeInterviewId, activeTurnId, insideEnd),
                PracticeDrill(profile, Id(1243), activeInterviewId, activeTurnId, WeekStartUtc.AddMicroseconds(-1)),
                PracticeDrill(profile, Id(1244), activeInterviewId, activeTurnId, WeekEndUtc));
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var response = await client.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertNoStore(response);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;
        AssertPropertySet(body, RootProperties);
        var counts = body.GetProperty("counts");
        AssertPropertySet(counts, CountsProperties);
        Assert.Equal(2, counts.GetProperty("reviews").GetInt32());
        Assert.Equal(2, counts.GetProperty("lessons").GetInt32());
        Assert.Equal(2, counts.GetProperty("quizAttempts").GetInt32());
        Assert.Equal(1, counts.GetProperty("quizMisses").GetInt32());
        Assert.Equal(2, counts.GetProperty("drillRatings").GetInt32());
        Assert.Equal(2, counts.GetProperty("prepBankRatings").GetInt32());
        Assert.Equal(2, counts.GetProperty("glossaryRatings").GetInt32());
        Assert.Equal(2, counts.GetProperty("practiceDrills").GetInt32());
        Assert.Equal(2, counts.GetProperty("codingAttempts").GetInt32());
        Assert.Equal(2, counts.GetProperty("interviews").GetInt32());
        Assert.Equal(18, counts.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Timeline_includes_all_nine_types_across_week_boundaries_with_exact_ids_hrefs_and_no_forbidden_content()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var (client, _, userId, email) = await SignedInAsync(host, "activity-timeline");
        var profile = await ProfileAsync(Dotnet);
        var workspaceId = Id(1301);
        var lessonId = Id(1302);
        var attemptId = Id(1303);
        var reviewId = Id(1304);
        var drillId = Id(1305);
        var prepId = Id(1306);
        var glossaryId = Id(1307);
        var codingId = Id(1308);
        var endedInterviewId = Id(1309);
        var activeInterviewId = Id(1310);
        var endedNullInterviewId = Id(1311);
        var practiceDrillId = Id(1312);
        var turnId = Id(1313);
        var markers = new[]
        {
            "MARKER-WS-TOPIC",
            "MARKER-WS-MISSION",
            "MARKER-WS-NOTES",
            "MARKER-LESSON-TITLE",
            "MARKER-LESSON-BODY",
            "MARKER-LESSON-QUIZ",
            "MARKER-QUIZ-ANSWERS",
            "MARKER-PREP-DRAFT",
            "MARKER-CODING-CODE",
            "MARKER-CODING-RESULT",
            "MARKER-CODING-FEEDBACK",
            "MARKER-PRACTICE-Q",
            "MARKER-PRACTICE-A",
            "MARKER-PRACTICE-EVAL",
            "MARKER-INTERVIEW-ROLE",
            "MARKER-INTERVIEW-PLAN",
            "MARKER-INTERVIEW-SUMMARY",
        };

        await WithUserDbAsync(userId, async db =>
        {
            db.ReviewCompletions.Add(Review(reviewId, WeekStartUtc.AddDays(-3), "timeline-review"));
            var workspace = Workspace(workspaceId, Base);
            workspace.Topic = "MARKER-WS-TOPIC";
            workspace.MissionMarkdown = "MARKER-WS-MISSION";
            workspace.NotesMarkdown = "MARKER-WS-NOTES";
            db.StudyWorkspaces.Add(workspace);
            var lesson = Lesson(lessonId, workspaceId, 1, Base, WeekStartUtc.AddHours(1));
            lesson.Title = "MARKER-LESSON-TITLE";
            lesson.BodyMarkdown = "MARKER-LESSON-BODY";
            lesson.Quiz = JsonSerializer.Serialize(new[] { "MARKER-LESSON-QUIZ" });
            db.StudyLessons.Add(lesson);
            db.StudyQuizAttempts.Add(QuizAttempt(
                attemptId,
                lessonId,
                WeekEndUtc.AddDays(2),
                1,
                3,
                "MARKER-QUIZ-ANSWERS"));
            db.InterviewDrillProgress.Add(DrillProgress(
                drillId,
                "ai/engineer",
                "drill #1",
                "ai.retrieval",
                Base,
                Base.AddDays(-10)));
            db.PrepBankProgress.Add(PrepBank(
                prepId,
                "dotnet/back end",
                "q/1#a",
                "comp #1",
                Base.AddMinutes(-5),
                Base.AddMinutes(-10),
                "got-it",
                "MARKER-PREP-DRAFT"));
            db.GlossaryTermProgresses.Add(Glossary(
                glossaryId,
                "stale term/#1",
                Base.AddMinutes(-15),
                Base.AddMinutes(-20)));
            var coding = Coding(codingId, "challenge/one#a", Base.AddMinutes(-30));
            coding.Code = "MARKER-CODING-CODE";
            coding.Result = JsonSerializer.Serialize(new { marker = "MARKER-CODING-RESULT" });
            coding.Feedback = JsonSerializer.Serialize(new { marker = "MARKER-CODING-FEEDBACK" });
            coding.FeedbackAt = Base.AddMinutes(-29);
            db.CodingAttempts.Add(coding);
            var endedInterview = InterviewRow(
                profile,
                endedInterviewId,
                InterviewStatuses.Ended,
                Base,
                Base.AddMinutes(-50));
            endedInterview.TargetRoleTitle = "MARKER-INTERVIEW-ROLE";
            endedInterview.Plan = JsonSerializer.Serialize(new { marker = "MARKER-INTERVIEW-PLAN" });
            endedInterview.VoiceSummary = "MARKER-INTERVIEW-SUMMARY";
            db.Interviews.AddRange(
                endedInterview,
                InterviewRow(profile, activeInterviewId, InterviewStatuses.Active, Base, null),
                InterviewRow(profile, endedNullInterviewId, InterviewStatuses.Ended, Base, null));
            db.InterviewTurns.Add(Turn(turnId, endedInterviewId, 1, Base));
            var practice = PracticeDrill(
                profile,
                practiceDrillId,
                endedInterviewId,
                turnId,
                Base.AddMinutes(-40),
                Base.AddMinutes(-39),
                Base.AddMinutes(-38));
            practice.Question = "MARKER-PRACTICE-Q";
            practice.Answer = "MARKER-PRACTICE-A";
            practice.Evaluation = JsonSerializer.Serialize(new { marker = "MARKER-PRACTICE-EVAL" });
            db.PracticeDrills.Add(practice);
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var response = await client.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertNoStore(response);
        var text = await response.Content.ReadAsStringAsync(Ct);
        var body = JsonDocument.Parse(text).RootElement;
        AssertPropertySet(body, RootProperties);
        AssertPropertySet(body.GetProperty("counts"), CountsProperties);

        var timeline = body.GetProperty("timeline");
        Assert.Equal(9, timeline.GetArrayLength());
        foreach (var item in timeline.EnumerateArray())
        {
            AssertPropertySet(item, EventProperties);
        }

        var expected = new (string Type, Guid RowId, string Href)[]
        {
            (ProgressActivityRules.TypeQuizAttempt, attemptId, ProgressActivityRules.LessonHref(workspaceId, lessonId)),
            (ProgressActivityRules.TypeDrillRated, drillId, "/drills?profile=ai%2Fengineer&drill=drill%20%231"),
            (ProgressActivityRules.TypePrepBankRated, prepId, "/drills?profile=dotnet%2Fback%20end&competency=comp%20%231&question=q%2F1%23a#prep-bank"),
            (ProgressActivityRules.TypeGlossaryRated, glossaryId, "/glossary?practice=stale%20term%2F%231"),
            (ProgressActivityRules.TypeCodingAttempt, codingId, "/coding?challenge=challenge%2Fone%23a#challenge-challenge%2Fone%23a"),
            (ProgressActivityRules.TypePracticeDrillStarted, practiceDrillId, $"/practice/{practiceDrillId:D}"),
            (ProgressActivityRules.TypeInterviewEnded, endedInterviewId, $"/interviews/{endedInterviewId:D}"),
            (ProgressActivityRules.TypeLessonCompleted, lessonId, ProgressActivityRules.LessonHref(workspaceId, lessonId)),
            (ProgressActivityRules.TypeReviewCompleted, reviewId, "/review"),
        };

        var events = timeline.EnumerateArray().ToList();
        Assert.Equal(expected.Length, events.Count);
        for (var index = 0; index < expected.Length; index++)
        {
            var (type, rowId, href) = expected[index];
            Assert.Equal($"{type}:{rowId:D}", events[index].GetProperty("id").GetString());
            Assert.Equal(type, events[index].GetProperty("type").GetString());
            Assert.Equal(href, events[index].GetProperty("href").GetString());
        }

        Assert.Equal(
            ProgressActivityRules.KnownTypes.OrderBy(type => type, StringComparer.Ordinal),
            events.Select(item => item.GetProperty("type").GetString()!).OrderBy(type => type, StringComparer.Ordinal));
        Assert.Equal(Base, events[1].GetProperty("occurredAt").GetDateTimeOffset());
        Assert.Equal(WeekEndUtc.AddDays(2), events[0].GetProperty("occurredAt").GetDateTimeOffset());
        Assert.Equal(WeekStartUtc.AddDays(-3), events[8].GetProperty("occurredAt").GetDateTimeOffset());

        foreach (var marker in markers)
        {
            Assert.DoesNotContain(marker, text, StringComparison.Ordinal);
        }

        Assert.DoesNotContain(email, text, StringComparison.Ordinal);
        Assert.DoesNotContain("userId", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Timeline_orders_by_occurred_type_and_id_with_deterministic_tie_break_and_caps_latest_20_while_counts_pre_cap()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);

        var (clientA, _, userA, _) = await SignedInAsync(host, "activity-order");
        var profile = await ProfileAsync(Dotnet);
        await WithUserDbAsync(userA, async db =>
        {
            var workspaceId = Id(1401);
            db.StudyWorkspaces.Add(Workspace(workspaceId, Base));
            db.StudyLessons.Add(Lesson(Id(1409), workspaceId, 1, Base, Base));
            var sourceInterviewId = Id(1411);
            db.Interviews.Add(InterviewRow(profile, sourceInterviewId, InterviewStatuses.Active, Base, null));
            db.InterviewTurns.Add(Turn(Id(1412), sourceInterviewId, 1, Base));
            db.ReviewCompletions.AddRange(
                Review(Id(1401), Base, "order-review-1"),
                Review(Id(1403), Base, "order-review-3"),
                Review(Id(1420), Base.AddMinutes(1), "order-review-later"));
            db.CodingAttempts.Add(Coding(Id(1402), "order-challenge", Base));
            db.GlossaryTermProgresses.Add(Glossary(Id(1404), "order-term", Base, Base));
            db.InterviewDrillProgress.Add(DrillProgress(Id(1405), "ai-engineer", "order-drill", "ai.x", Base));
            db.PrepBankProgress.Add(PrepBank(Id(1406), Dotnet, "order-question", "dotnet.x", Base, Base));
            db.PracticeDrills.Add(PracticeDrill(profile, Id(1407), sourceInterviewId, Id(1412), Base));
            db.Interviews.Add(InterviewRow(profile, Id(1408), InterviewStatuses.Ended, Base, Base));
            db.StudyQuizAttempts.Add(QuizAttempt(Id(1410), Id(1409), Base, 1, 1));
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var responseA = await clientA.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, responseA.StatusCode);
        var bodyA = JsonDocument.Parse(await responseA.Content.ReadAsStringAsync(Ct)).RootElement;
        var timelineA = bodyA.GetProperty("timeline").EnumerateArray().ToList();
        var expectedOrder = new[]
        {
            $"{ProgressActivityRules.TypeReviewCompleted}:{Id(1420):D}",
            $"{ProgressActivityRules.TypeCodingAttempt}:{Id(1402):D}",
            $"{ProgressActivityRules.TypeDrillRated}:{Id(1405):D}",
            $"{ProgressActivityRules.TypeGlossaryRated}:{Id(1404):D}",
            $"{ProgressActivityRules.TypeInterviewEnded}:{Id(1408):D}",
            $"{ProgressActivityRules.TypeLessonCompleted}:{Id(1409):D}",
            $"{ProgressActivityRules.TypePracticeDrillStarted}:{Id(1407):D}",
            $"{ProgressActivityRules.TypePrepBankRated}:{Id(1406):D}",
            $"{ProgressActivityRules.TypeQuizAttempt}:{Id(1410):D}",
            $"{ProgressActivityRules.TypeReviewCompleted}:{Id(1401):D}",
            $"{ProgressActivityRules.TypeReviewCompleted}:{Id(1403):D}",
        };
        Assert.Equal(expectedOrder, timelineA.Select(item => item.GetProperty("id").GetString()!).ToArray());

        var (clientB, _, userB, _) = await SignedInAsync(host, "activity-cap");
        await WithUserDbAsync(userB, async db =>
        {
            for (var index = 0; index < 25; index++)
            {
                db.ReviewCompletions.Add(Review(
                    Id(1500 + index),
                    Base.AddMinutes(index),
                    $"cap-item-{index}"));
            }

            await db.SaveChangesAsync(Ct);
            return true;
        });

        var responseB = await clientB.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, responseB.StatusCode);
        var bodyB = JsonDocument.Parse(await responseB.Content.ReadAsStringAsync(Ct)).RootElement;
        var countsB = bodyB.GetProperty("counts");
        Assert.Equal(25, countsB.GetProperty("reviews").GetInt32());
        Assert.Equal(25, countsB.GetProperty("total").GetInt32());
        var timelineB = bodyB.GetProperty("timeline").EnumerateArray().ToList();
        Assert.Equal(ProgressActivityRules.MaxTimelineItems, timelineB.Count);
        var expectedLatest = Enumerable.Range(0, 20)
            .Select(offset => 24 - offset)
            .Select(index => $"{ProgressActivityRules.TypeReviewCompleted}:{Id(1500 + index):D}")
            .ToArray();
        Assert.Equal(expectedLatest, timelineB.Select(item => item.GetProperty("id").GetString()!).ToArray());

        var (clientC, _, userC, _) = await SignedInAsync(host, "activity-tie");
        await WithUserDbAsync(userC, async db =>
        {
            for (var index = 1; index <= 25; index++)
            {
                db.ReviewCompletions.Add(Review(Id(1600 + index), Base, $"tie-item-{index}"));
            }

            await db.SaveChangesAsync(Ct);
            return true;
        });

        var responseC = await clientC.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, responseC.StatusCode);
        var bodyC = JsonDocument.Parse(await responseC.Content.ReadAsStringAsync(Ct)).RootElement;
        Assert.Equal(25, bodyC.GetProperty("counts").GetProperty("reviews").GetInt32());
        var timelineC = bodyC.GetProperty("timeline").EnumerateArray().ToList();
        Assert.Equal(ProgressActivityRules.MaxTimelineItems, timelineC.Count);
        var expectedTie = Enumerable.Range(1, 20)
            .Select(index => $"{ProgressActivityRules.TypeReviewCompleted}:{Id(1600 + index):D}")
            .ToArray();
        var actualTie = timelineC.Select(item => item.GetProperty("id").GetString()!).ToArray();
        Assert.Equal(expectedTie, actualTie);
        Assert.Equal(actualTie.Length, actualTie.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task Excluded_sources_workspace_update_and_single_action_timestamps()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var (client, _, userId, _) = await SignedInAsync(host, "activity-excluded");
        var profile = await ProfileAsync(Dotnet);
        var workspaceId = Id(1701);
        var lessonId = Id(1702);
        var quizAttemptId = Id(1703);
        var activeInterviewId = Id(1704);
        var turnId = Id(1705);
        var practiceInWeekId = Id(1706);
        var practiceOutOfWeekId = Id(1707);
        var prepId = Id(1708);
        var glossaryId = Id(1709);
        var drillId = Id(1710);

        await WithUserDbAsync(userId, async db =>
        {
            db.StudyWorkspaces.Add(Workspace(workspaceId, Base));
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var initial = await ReadActivityAsync(client);
        AssertZeroCounts(initial);
        Assert.Equal(0, initial.GetProperty("timeline").GetArrayLength());

        await WithUserDbAsync(userId, async db =>
        {
            var workspace = await db.StudyWorkspaces.SingleAsync(row => row.Id == workspaceId, Ct);
            workspace.UpdatedAt = Base.AddMinutes(1);
            db.StudyLessons.Add(Lesson(lessonId, workspaceId, 1, Base, Base.AddMinutes(1)));
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var afterLesson = await ReadActivityAsync(client);
        Assert.Equal(1, afterLesson.GetProperty("counts").GetProperty("lessons").GetInt32());
        Assert.Equal(1, afterLesson.GetProperty("counts").GetProperty("total").GetInt32());
        var lessonTimeline = afterLesson.GetProperty("timeline").EnumerateArray().ToList();
        var lessonEvent = Assert.Single(lessonTimeline);
        Assert.Equal(
            $"{ProgressActivityRules.TypeLessonCompleted}:{lessonId:D}",
            lessonEvent.GetProperty("id").GetString());
        Assert.Equal(Base.AddMinutes(1), lessonEvent.GetProperty("occurredAt").GetDateTimeOffset());

        await WithUserDbAsync(userId, async db =>
        {
            db.StudyQuizAttempts.Add(QuizAttempt(quizAttemptId, lessonId, Base.AddMinutes(2), 2, 3));
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var afterQuiz = await ReadActivityAsync(client);
        Assert.Equal(1, afterQuiz.GetProperty("counts").GetProperty("quizAttempts").GetInt32());
        Assert.Equal(1, afterQuiz.GetProperty("counts").GetProperty("quizMisses").GetInt32());
        Assert.Equal(2, afterQuiz.GetProperty("counts").GetProperty("total").GetInt32());
        var quizTimeline = afterQuiz.GetProperty("timeline").EnumerateArray().ToList();
        Assert.Equal(2, quizTimeline.Count);
        Assert.Equal(
            $"{ProgressActivityRules.TypeQuizAttempt}:{quizAttemptId:D}",
            quizTimeline[0].GetProperty("id").GetString());

        await WithUserDbAsync(userId, async db =>
        {
            db.Interviews.Add(InterviewRow(profile, activeInterviewId, InterviewStatuses.Active, Base, null));
            db.InterviewTurns.Add(Turn(turnId, activeInterviewId, 1, Base));
            db.PracticeDrills.AddRange(
                PracticeDrill(
                    profile,
                    practiceInWeekId,
                    activeInterviewId,
                    turnId,
                    Base.AddMinutes(3),
                    Base.AddMinutes(4),
                    Base.AddMinutes(5)),
                PracticeDrill(
                    profile,
                    practiceOutOfWeekId,
                    activeInterviewId,
                    turnId,
                    WeekStartUtc.AddDays(-1),
                    Base.AddMinutes(6),
                    Base.AddMinutes(7)));
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var afterDrills = await ReadActivityAsync(client);
        Assert.Equal(1, afterDrills.GetProperty("counts").GetProperty("practiceDrills").GetInt32());
        Assert.Equal(3, afterDrills.GetProperty("counts").GetProperty("total").GetInt32());
        var drillTimeline = afterDrills.GetProperty("timeline").EnumerateArray().ToList();
        Assert.Equal(4, drillTimeline.Count);
        var inWeekDrill = drillTimeline.Single(item =>
            item.GetProperty("id").GetString() == $"{ProgressActivityRules.TypePracticeDrillStarted}:{practiceInWeekId:D}");
        Assert.Equal(Base.AddMinutes(3), inWeekDrill.GetProperty("occurredAt").GetDateTimeOffset());
        var outOfWeekDrill = drillTimeline.Single(item =>
            item.GetProperty("id").GetString() == $"{ProgressActivityRules.TypePracticeDrillStarted}:{practiceOutOfWeekId:D}");
        Assert.Equal(WeekStartUtc.AddDays(-1), outOfWeekDrill.GetProperty("occurredAt").GetDateTimeOffset());

        await WithUserDbAsync(userId, async db =>
        {
            db.PrepBankProgress.Add(PrepBank(
                prepId,
                Dotnet,
                "excluded-question",
                "dotnet.x",
                Base.AddMinutes(9),
                Base.AddMinutes(8)));
            db.GlossaryTermProgresses.Add(Glossary(
                glossaryId,
                "excluded-term",
                Base.AddMinutes(11),
                Base.AddMinutes(10)));
            db.InterviewDrillProgress.Add(DrillProgress(
                drillId,
                "ai-engineer",
                "excluded-drill",
                "ai.x",
                Base.AddMinutes(12),
                Base.AddMinutes(-100)));
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var afterRatings = await ReadActivityAsync(client);
        var ratingCounts = afterRatings.GetProperty("counts");
        Assert.Equal(1, ratingCounts.GetProperty("prepBankRatings").GetInt32());
        Assert.Equal(1, ratingCounts.GetProperty("glossaryRatings").GetInt32());
        Assert.Equal(1, ratingCounts.GetProperty("drillRatings").GetInt32());
        Assert.Equal(6, ratingCounts.GetProperty("total").GetInt32());
        var ratingTimeline = afterRatings.GetProperty("timeline").EnumerateArray().ToList();
        Assert.Equal(
            Base.AddMinutes(8),
            ratingTimeline.Single(item => item.GetProperty("id").GetString() == $"{ProgressActivityRules.TypePrepBankRated}:{prepId:D}")
                .GetProperty("occurredAt").GetDateTimeOffset());
        Assert.Equal(
            Base.AddMinutes(10),
            ratingTimeline.Single(item => item.GetProperty("id").GetString() == $"{ProgressActivityRules.TypeGlossaryRated}:{glossaryId:D}")
                .GetProperty("occurredAt").GetDateTimeOffset());
        Assert.Equal(
            Base.AddMinutes(12),
            ratingTimeline.Single(item => item.GetProperty("id").GetString() == $"{ProgressActivityRules.TypeDrillRated}:{drillId:D}")
                .GetProperty("occurredAt").GetDateTimeOffset());

        await WithUserDbAsync(userId, async db =>
        {
            var skillId = await db.SkillCatalog.AsNoTracking().Select(row => row.Id).FirstAsync(Ct);
            db.LearningPlanItems.Add(new LearningPlanItem
            {
                Id = Id(1720),
                CareerProfileId = profile.Id,
                CompetencyKey = "dotnet.excluded-marker",
                Status = "active",
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            db.SkillAssessments.Add(new SkillAssessment
            {
                Id = Id(1721),
                CareerProfileId = profile.Id,
                SkillId = skillId,
                Source = "manual",
                Proficiency = "advanced",
                Explanation = "Excluded marker explanation.",
                AssessedAt = Base,
                CreatedAt = Base,
            });
            db.StudyResources.Add(new StudyResource
            {
                Id = Id(1722),
                StudyWorkspaceId = workspaceId,
                Kind = StudyResourceKinds.Knowledge,
                Title = "Excluded resource",
                Notes = "Notes",
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            db.StudyLearningRecords.Add(new StudyLearningRecord
            {
                Id = Id(1723),
                StudyWorkspaceId = workspaceId,
                Title = "Excluded record",
                BodyMarkdown = "Body",
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            db.StudyReferenceDocs.Add(new StudyReferenceDoc
            {
                Id = Id(1724),
                StudyWorkspaceId = workspaceId,
                Title = "Excluded reference",
                BodyMarkdown = "Body",
                Citations = "[]",
                PromptVersion = "test",
                ModelId = "test",
                InputHash = new string('a', 64),
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            db.AnswerCoachEvaluations.Add(new AnswerCoachEvaluation
            {
                Id = Id(1725),
                Source = "prep_bank",
                ProfileKey = Dotnet,
                ProfileVersion = 1,
                SourceItemId = "excluded-item",
                CompetencyKey = "dotnet.excluded",
                CompetencyDisplayName = "Excluded",
                Question = "Question",
                TargetLevel = "mid",
                JudgedLevel = "mid",
                Answer = "Answer",
                AnswerId = Guid.NewGuid(),
                Evaluation = "{}",
                ModelId = "test",
                PromptVersion = "test",
                EvaluatedAt = Base,
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            var activeInterview = await db.Interviews.SingleAsync(row => row.Id == activeInterviewId, Ct);
            activeInterview.EndedAt = Base;
            db.Interviews.Add(InterviewRow(profile, Id(1727), InterviewStatuses.Ended, Base, null));
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var afterExcluded = await ReadActivityAsync(client);
        var excludedCounts = afterExcluded.GetProperty("counts");
        Assert.Equal(0, excludedCounts.GetProperty("reviews").GetInt32());
        Assert.Equal(1, excludedCounts.GetProperty("lessons").GetInt32());
        Assert.Equal(1, excludedCounts.GetProperty("quizAttempts").GetInt32());
        Assert.Equal(1, excludedCounts.GetProperty("quizMisses").GetInt32());
        Assert.Equal(1, excludedCounts.GetProperty("drillRatings").GetInt32());
        Assert.Equal(1, excludedCounts.GetProperty("prepBankRatings").GetInt32());
        Assert.Equal(1, excludedCounts.GetProperty("glossaryRatings").GetInt32());
        Assert.Equal(1, excludedCounts.GetProperty("practiceDrills").GetInt32());
        Assert.Equal(0, excludedCounts.GetProperty("codingAttempts").GetInt32());
        Assert.Equal(0, excludedCounts.GetProperty("interviews").GetInt32());
        Assert.Equal(6, excludedCounts.GetProperty("total").GetInt32());
        var excludedTimeline = afterExcluded.GetProperty("timeline").EnumerateArray().ToList();
        Assert.Equal(7, excludedTimeline.Count);
        var excludedIds = new[]
        {
            Id(1720), Id(1721), Id(1722), Id(1723), Id(1724), Id(1725), Id(1727),
        };
        foreach (var item in excludedTimeline)
        {
            var id = item.GetProperty("id").GetString()!;
            Assert.DoesNotContain(excludedIds, excludedId => id.Contains(excludedId.ToString("D"), StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task Users_are_isolated_and_counts_match_own_rows()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var (clientA, _, userA, emailA) = await SignedInAsync(host, "activity-iso-a");
        var (clientB, _, userB, emailB) = await SignedInAsync(host, "activity-iso-b");
        var profile = await ProfileAsync(Dotnet);

        await WithUserDbAsync(userA, async db =>
        {
            var workspaceId = Id(1802);
            db.ReviewCompletions.Add(Review(Id(1801), Base, "iso-a-review"));
            db.StudyWorkspaces.Add(Workspace(workspaceId, Base, "MARKER-A-WORKSPACE"));
            db.StudyLessons.Add(Lesson(Id(1803), workspaceId, 1, Base, Base, "MARKER-A-LESSON"));
            db.StudyQuizAttempts.Add(QuizAttempt(Id(1804), Id(1803), Base, 1, 2, "MARKER-A-QUIZ"));
            db.InterviewDrillProgress.Add(DrillProgress(Id(1805), "ai-engineer", "iso-a-drill", "ai.x", Base));
            db.PrepBankProgress.Add(PrepBank(Id(1806), Dotnet, "iso-a-question", "dotnet.x", Base, Base, answerDraft: "MARKER-A-DRAFT"));
            db.GlossaryTermProgresses.Add(Glossary(Id(1807), "iso-a-term", Base, Base));
            db.CodingAttempts.Add(Coding(Id(1808), "iso-a-challenge", Base, "MARKER-A-CODE"));
            var activeInterviewId = Id(1810);
            var turnId = Id(1811);
            db.Interviews.AddRange(
                InterviewRow(profile, activeInterviewId, InterviewStatuses.Active, Base, null),
                InterviewRow(profile, Id(1812), InterviewStatuses.Ended, Base, Base, "MARKER-A-INTERVIEW"));
            db.InterviewTurns.Add(Turn(turnId, activeInterviewId, 1, Base));
            db.PracticeDrills.Add(PracticeDrill(profile, Id(1809), activeInterviewId, turnId, Base, marker: "MARKER-A-PRACTICE"));
            await db.SaveChangesAsync(Ct);
            return true;
        });

        await WithUserDbAsync(userB, async db =>
        {
            db.ReviewCompletions.AddRange(
                Review(Id(1901), Base, "iso-b-review-1"),
                Review(Id(1902), Base, "iso-b-review-2"));
            db.CodingAttempts.Add(Coding(Id(1903), "iso-b-challenge", Base, "MARKER-B-CODE"));
            db.GlossaryTermProgresses.Add(Glossary(Id(1904), "iso-b-term", Base, Base));
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var responseA = await clientA.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, responseA.StatusCode);
        var textA = await responseA.Content.ReadAsStringAsync(Ct);
        var bodyA = JsonDocument.Parse(textA).RootElement;
        var countsA = bodyA.GetProperty("counts");
        var timelineA = bodyA.GetProperty("timeline").EnumerateArray().ToList();
        Assert.Equal(9, timelineA.Count);
        Assert.Equal(1, countsA.GetProperty("reviews").GetInt32());
        Assert.Equal(1, countsA.GetProperty("lessons").GetInt32());
        Assert.Equal(1, countsA.GetProperty("quizAttempts").GetInt32());
        Assert.Equal(1, countsA.GetProperty("drillRatings").GetInt32());
        Assert.Equal(1, countsA.GetProperty("prepBankRatings").GetInt32());
        Assert.Equal(1, countsA.GetProperty("glossaryRatings").GetInt32());
        Assert.Equal(1, countsA.GetProperty("practiceDrills").GetInt32());
        Assert.Equal(1, countsA.GetProperty("codingAttempts").GetInt32());
        Assert.Equal(1, countsA.GetProperty("interviews").GetInt32());
        Assert.Equal(9, countsA.GetProperty("total").GetInt32());
        Assert.Equal(
            timelineA.Count,
            timelineA.Select(item => item.GetProperty("id").GetString()).Distinct(StringComparer.Ordinal).Count());

        var ownA = await ReadUserDbAsync(userA, async db => new
        {
            Reviews = await db.ReviewCompletions.CountAsync(Ct),
            Lessons = await db.StudyLessons.CountAsync(row => row.CompletedAt != null, Ct),
            QuizAttempts = await db.StudyQuizAttempts.CountAsync(Ct),
            DrillRatings = await db.InterviewDrillProgress.CountAsync(Ct),
            PrepBankRatings = await db.PrepBankProgress.CountAsync(row => row.RatedAt != null, Ct),
            GlossaryRatings = await db.GlossaryTermProgresses.CountAsync(row => row.RatedAt != null, Ct),
            PracticeDrills = await db.PracticeDrills.CountAsync(Ct),
            CodingAttempts = await db.CodingAttempts.CountAsync(Ct),
            Interviews = await db.Interviews.CountAsync(row => row.Status == InterviewStatuses.Ended && row.EndedAt != null, Ct),
        });
        Assert.Equal(ownA.Reviews, countsA.GetProperty("reviews").GetInt32());
        Assert.Equal(ownA.Lessons, countsA.GetProperty("lessons").GetInt32());
        Assert.Equal(ownA.QuizAttempts, countsA.GetProperty("quizAttempts").GetInt32());
        Assert.Equal(ownA.DrillRatings, countsA.GetProperty("drillRatings").GetInt32());
        Assert.Equal(ownA.PrepBankRatings, countsA.GetProperty("prepBankRatings").GetInt32());
        Assert.Equal(ownA.GlossaryRatings, countsA.GetProperty("glossaryRatings").GetInt32());
        Assert.Equal(ownA.PracticeDrills, countsA.GetProperty("practiceDrills").GetInt32());
        Assert.Equal(ownA.CodingAttempts, countsA.GetProperty("codingAttempts").GetInt32());
        Assert.Equal(ownA.Interviews, countsA.GetProperty("interviews").GetInt32());

        foreach (var bId in new[] { Id(1901), Id(1902), Id(1903), Id(1904) })
        {
            Assert.DoesNotContain(bId.ToString("D"), textA, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("MARKER-B", textA, StringComparison.Ordinal);
        Assert.DoesNotContain(emailB, textA, StringComparison.Ordinal);

        var responseB = await clientB.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, responseB.StatusCode);
        var textB = await responseB.Content.ReadAsStringAsync(Ct);
        var bodyB = JsonDocument.Parse(textB).RootElement;
        var countsB = bodyB.GetProperty("counts");
        var timelineB = bodyB.GetProperty("timeline").EnumerateArray().ToList();
        Assert.Equal(4, timelineB.Count);
        Assert.Equal(2, countsB.GetProperty("reviews").GetInt32());
        Assert.Equal(1, countsB.GetProperty("codingAttempts").GetInt32());
        Assert.Equal(1, countsB.GetProperty("glossaryRatings").GetInt32());
        Assert.Equal(0, countsB.GetProperty("lessons").GetInt32());
        Assert.Equal(0, countsB.GetProperty("practiceDrills").GetInt32());
        Assert.Equal(0, countsB.GetProperty("interviews").GetInt32());
        Assert.Equal(4, countsB.GetProperty("total").GetInt32());
        foreach (var aId in new[]
        {
            Id(1801), Id(1803), Id(1804), Id(1805), Id(1806), Id(1807), Id(1808), Id(1809), Id(1812),
        })
        {
            Assert.DoesNotContain(aId.ToString("D"), textB, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("MARKER-A", textB, StringComparison.Ordinal);
        Assert.DoesNotContain(emailA, textB, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Multiple_gets_write_nothing_call_no_ai_and_log_no_content()
    {
        var clock = new MutableTimeProvider(Base);
        var ai = new FakeAiProvider();
        var logs = new CapturingLoggerProvider();
        using var host = HostWithFakes(ai, logs, clock);
        var (client, _, userId, email) = await SignedInAsync(host, "activity-readonly");
        var profile = await ProfileAsync(Dotnet);
        var markers = new[]
        {
            "MARKER-RO-WORKSPACE",
            "MARKER-RO-LESSON",
            "MARKER-RO-QUIZ",
            "MARKER-RO-ANSWER",
            "MARKER-RO-DRAFT",
            "MARKER-RO-CODE",
            "MARKER-RO-RESULT",
            "MARKER-RO-FEEDBACK",
            "MARKER-RO-PRACTICE",
            "MARKER-RO-INTERVIEW",
            "MARKER-RO-PLAN",
            "MARKER-RO-SUMMARY",
            "MARKER-RO-EVALUATION",
            "MARKER-RO-COACH",
        };

        await WithUserDbAsync(userId, async db =>
        {
            var workspaceId = Id(2001);
            var lessonId = Id(2002);
            var workspace = Workspace(workspaceId, Base);
            workspace.Topic = "MARKER-RO-WORKSPACE";
            db.StudyWorkspaces.Add(workspace);
            var lesson = Lesson(lessonId, workspaceId, 1, Base, Base);
            lesson.Title = "MARKER-RO-LESSON";
            db.StudyLessons.Add(lesson);
            db.StudyQuizAttempts.Add(QuizAttempt(Id(2003), lessonId, Base, 1, 2, "MARKER-RO-ANSWER"));
            db.ReviewCompletions.Add(Review(Id(2004), Base, "readonly-review"));
            db.InterviewDrillProgress.Add(DrillProgress(Id(2005), "ai-engineer", "readonly-drill", "ai.x", Base));
            db.PrepBankProgress.Add(PrepBank(Id(2006), Dotnet, "readonly-question", "dotnet.x", Base, Base, answerDraft: "MARKER-RO-DRAFT"));
            db.GlossaryTermProgresses.Add(Glossary(Id(2007), "readonly-term", Base, Base));
            var coding = Coding(Id(2008), "readonly-challenge", Base, "MARKER-RO-CODE");
            coding.Result = JsonSerializer.Serialize(new { marker = "MARKER-RO-RESULT" });
            coding.Feedback = JsonSerializer.Serialize(new { marker = "MARKER-RO-FEEDBACK" });
            db.CodingAttempts.Add(coding);
            var activeInterviewId = Id(2010);
            var turnId = Id(2011);
            db.Interviews.AddRange(
                InterviewRow(profile, activeInterviewId, InterviewStatuses.Active, Base, null),
                InterviewRow(profile, Id(2012), InterviewStatuses.Ended, Base, Base, "MARKER-RO-INTERVIEW"));
            db.InterviewTurns.Add(Turn(turnId, activeInterviewId, 1, Base));
            var practice = PracticeDrill(profile, Id(2009), activeInterviewId, turnId, Base, marker: "MARKER-RO-PRACTICE");
            practice.Evaluation = JsonSerializer.Serialize(new { marker = "MARKER-RO-EVALUATION" });
            practice.EvaluatedAt = Base;
            practice.AnsweredAt = Base;
            practice.Status = "evaluated";
            db.PracticeDrills.Add(practice);
            db.AiUsageLedger.Add(new AiUsageLedgerEntry
            {
                Id = Id(2013),
                OperationId = "readonly-operation",
                TaskAlias = "test-task",
                Provider = "google_gemini",
                ModelId = "test-economy",
                FxPhpPerUsd = 56.5m,
                ReservationStatus = "reserved",
                RateCardVersion = "test-card",
                UsageMetadata = "{}",
                CreatedAt = Base,
            });
            db.AuditEvents.Add(new AuditEvent
            {
                Id = Id(2014),
                UserId = userId,
                EventType = "readonly-test",
                SubjectType = "test",
                SubjectId = "test",
                Metadata = "{}",
                CreatedAt = Base,
            });
            var skillId = await db.SkillCatalog.AsNoTracking().Select(row => row.Id).FirstAsync(Ct);
            db.SkillAssessments.Add(new SkillAssessment
            {
                Id = Id(2015),
                CareerProfileId = profile.Id,
                SkillId = skillId,
                Source = "manual",
                Proficiency = "advanced",
                Explanation = "Read only explanation.",
                AssessedAt = Base,
                CreatedAt = Base,
            });
            db.LearningPlanItems.Add(new LearningPlanItem
            {
                Id = Id(2016),
                CareerProfileId = profile.Id,
                CompetencyKey = "dotnet.readonly-marker",
                Status = "active",
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            db.InterviewReports.Add(new InterviewReport
            {
                Id = Id(2017),
                InterviewId = Id(2012),
                Version = 1,
                Status = ReportStatuses.Pending,
                ModelId = "test",
                PromptVersion = "test",
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            db.AnswerCoachEvaluations.Add(new AnswerCoachEvaluation
            {
                Id = Id(2018),
                Source = "prep_bank",
                ProfileKey = Dotnet,
                ProfileVersion = 1,
                SourceItemId = "readonly-coach-item",
                CompetencyKey = "dotnet.x",
                CompetencyDisplayName = "Competency",
                Question = "MARKER-RO-COACH",
                TargetLevel = "mid",
                JudgedLevel = "mid",
                Answer = "Answer",
                AnswerId = Guid.NewGuid(),
                Evaluation = JsonSerializer.Serialize(new { marker = "MARKER-RO-COACH" }),
                ModelId = "test",
                PromptVersion = "test",
                EvaluatedAt = Base,
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var before = await SnapshotAsync(userId);
        var logCountBefore = logs.Messages.Count;

        for (var index = 0; index < 3; index++)
        {
            var response = await client.GetAsync(BasePath, Ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            AssertNoStore(response);
            var text = await response.Content.ReadAsStringAsync(Ct);
            Assert.DoesNotContain("userId", text, StringComparison.Ordinal);
            Assert.DoesNotContain("email", text, StringComparison.Ordinal);
            Assert.DoesNotContain(email, text, StringComparison.Ordinal);
            foreach (var marker in markers)
            {
                Assert.DoesNotContain(marker, text, StringComparison.Ordinal);
            }
        }

        Assert.Equal(before, await SnapshotAsync(userId));
        Assert.Equal(0, ai.CallCount);
        var newMessages = logs.Messages.Skip(logCountBefore).ToList();
        foreach (var marker in markers)
        {
            Assert.DoesNotContain(newMessages, message => message.Contains(marker, StringComparison.Ordinal));
        }
    }

    private async Task CleanupAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync(
            $"""
            DELETE FROM review_completions;
            DELETE FROM glossary_term_progress;
            DELETE FROM prep_bank_progress;
            DELETE FROM interview_drill_progress;
            DELETE FROM coding_attempts;
            DELETE FROM practice_drills;
            DELETE FROM study_workspaces;
            DELETE FROM answer_coach_evaluations;
            DELETE FROM learning_recommendation_sources;
            DELETE FROM learning_recommendations;
            DELETE FROM skill_assessments;
            DELETE FROM learning_plan_items;
            DELETE FROM interview_turn_hints;
            DELETE FROM interview_turns;
            DELETE FROM interview_reports;
            DELETE FROM answer_evaluations;
            DELETE FROM interviews;
            DELETE FROM prep_briefs;
            DELETE FROM ai_usage_ledger;
            DELETE FROM audit_events;
            """,
            Ct);
    }

    private WebApplicationFactory<Program> HostWithClock(TimeProvider clock) =>
        factory.WithConfig().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(clock)));

    private WebApplicationFactory<Program> HostWithFakes(
        FakeAiProvider ai,
        CapturingLoggerProvider logs,
        TimeProvider clock) =>
        factory.WithConfig().WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.AddProvider(logs));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IGenerativeAIProvider>();
                services.RemoveAll<IDocumentStorage>();
                services.AddSingleton<IGenerativeAIProvider>(ai);
                services.AddSingleton<IDocumentStorage>(new InMemoryDocumentStorage());
                services.AddSingleton<TimeProvider>(clock);
            });
        });

    private async Task<(HttpClient Client, string Token, Guid UserId, string Email)> SignedInAsync(
        WebApplicationFactory<Program> host,
        string prefix)
    {
        var email = UniqueEmail(prefix);
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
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

    private async Task<DatabaseSnapshot> SnapshotAsync(Guid userId) =>
        await ReadUserDbAsync(userId, async db =>
        {
            var settings = await db.AppSettings.SingleAsync(Ct);
            return new DatabaseSnapshot(
                await db.ReviewCompletions.CountAsync(Ct),
                await db.StudyWorkspaces.CountAsync(Ct),
                await db.StudyLessons.CountAsync(Ct),
                await db.StudyQuizAttempts.CountAsync(Ct),
                await db.StudyResources.CountAsync(Ct),
                await db.StudyLearningRecords.CountAsync(Ct),
                await db.StudyReferenceDocs.CountAsync(Ct),
                await db.InterviewDrillProgress.CountAsync(Ct),
                await db.PrepBankProgress.CountAsync(Ct),
                await db.GlossaryTermProgresses.CountAsync(Ct),
                await db.CodingAttempts.CountAsync(Ct),
                await db.PracticeDrills.CountAsync(Ct),
                await db.Interviews.CountAsync(Ct),
                await db.InterviewTurns.CountAsync(Ct),
                await db.InterviewReports.CountAsync(Ct),
                await db.AnswerCoachEvaluations.CountAsync(Ct),
                await db.SkillAssessments.CountAsync(Ct),
                await db.LearningPlanItems.CountAsync(Ct),
                await db.AiUsageLedger.CountAsync(Ct),
                await db.AuditEvents.CountAsync(Ct),
                await db.AnswerEvaluations.CountAsync(Ct),
                settings.AiConsentAt,
                settings.AiConsentVersion,
                settings.AiConsentWithdrawnAt,
                settings.MonthlyBudgetPhp);
        });

    private static async Task<JsonElement> ReadActivityAsync(HttpClient client)
    {
        var response = await client.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertNoStore(response);
        var text = await response.Content.ReadAsStringAsync(Ct);
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private static void AssertZeroCounts(JsonElement body)
    {
        var counts = body.GetProperty("counts");
        foreach (var name in CountsProperties)
        {
            Assert.Equal(0, counts.GetProperty(name).GetInt32());
        }
    }

    private static ReviewCompletion Review(
        Guid id,
        DateTimeOffset completedAt,
        string itemKey,
        string source = "learning_plan") =>
        new()
        {
            Id = id,
            Source = source,
            ItemKey = itemKey,
            CompletedAt = completedAt,
            NextReviewAt = completedAt.AddDays(1),
        };

    private static StudyWorkspace Workspace(Guid id, DateTimeOffset at, string? marker = null) =>
        new()
        {
            Id = id,
            Topic = marker is null ? "Topic" : $"Topic {marker}",
            MissionMarkdown = marker is null ? "Mission" : $"Mission {marker}",
            NotesMarkdown = marker is null ? "Notes" : $"Notes {marker}",
            CreatedAt = at,
            UpdatedAt = at,
        };

    private static StudyLesson Lesson(
        Guid id,
        Guid workspaceId,
        int lessonNumber,
        DateTimeOffset at,
        DateTimeOffset? completedAt,
        string? marker = null) =>
        new()
        {
            Id = id,
            StudyWorkspaceId = workspaceId,
            LessonNumber = lessonNumber,
            Title = marker is null ? "Lesson" : $"Lesson {marker}",
            MissionTie = "Tie",
            OneWin = "Win",
            BodyMarkdown = marker is null ? "Body" : $"Body {marker}",
            Citations = "[]",
            FollowUpReminder = "Reminder",
            Quiz = marker is null ? "[]" : JsonSerializer.Serialize(new[] { marker }),
            ExplainBack = "[]",
            CompletedAt = completedAt,
            PromptVersion = "test",
            ModelId = "test",
            InputHash = new string('a', 64),
            CreatedAt = at,
            UpdatedAt = at,
        };

    private static StudyQuizAttempt QuizAttempt(
        Guid id,
        Guid lessonId,
        DateTimeOffset at,
        int correctCount,
        int totalCount,
        string? marker = null) =>
        new()
        {
            Id = id,
            StudyLessonId = lessonId,
            Answers = marker is null ? "[]" : JsonSerializer.Serialize(new[] { marker }),
            CorrectCount = correctCount,
            TotalCount = totalCount,
            CreatedAt = at,
        };

    private static InterviewDrillProgress DrillProgress(
        Guid id,
        string profileKey,
        string drillId,
        string competencyKey,
        DateTimeOffset updatedAt,
        DateTimeOffset? createdAt = null) =>
        new()
        {
            Id = id,
            ProfileKey = profileKey,
            DrillId = drillId,
            CompetencyKey = competencyKey,
            Rating = "solid",
            CreatedAt = createdAt ?? updatedAt,
            UpdatedAt = updatedAt,
        };

    private static PrepBankProgress PrepBank(
        Guid id,
        string profileKey,
        string questionId,
        string competencyKey,
        DateTimeOffset updatedAt,
        DateTimeOffset? ratedAt,
        string? rating = null,
        string? answerDraft = null) =>
        new()
        {
            Id = id,
            ProfileKey = profileKey,
            ProfileVersion = 1,
            QuestionId = questionId,
            CompetencyKey = competencyKey,
            Rating = ratedAt is null ? null : rating ?? "got-it",
            AnswerDraft = answerDraft,
            Saved = false,
            CreatedAt = updatedAt,
            UpdatedAt = updatedAt,
            RatedAt = ratedAt,
        };

    private static GlossaryTermProgress Glossary(
        Guid id,
        string termId,
        DateTimeOffset updatedAt,
        DateTimeOffset? ratedAt,
        string? rating = null,
        bool saved = false) =>
        new()
        {
            Id = id,
            TermId = termId,
            Rating = ratedAt is null ? null : rating ?? "got-it",
            RatedAt = ratedAt,
            Saved = saved,
            CreatedAt = updatedAt,
            UpdatedAt = updatedAt,
        };

    private static CodingAttempt Coding(
        Guid id,
        string challengeKey,
        DateTimeOffset at,
        string? codeMarker = null) =>
        new()
        {
            Id = id,
            ChallengeKey = challengeKey,
            Language = "csharp",
            CareerProfileKey = Dotnet,
            Code = codeMarker ?? "code",
            Status = "passed",
            PassedTests = 1,
            TotalTests = 1,
            Result = "{}",
            CreatedAt = at,
        };

    private static Interview InterviewRow(
        ProfileRef profile,
        Guid id,
        string status,
        DateTimeOffset at,
        DateTimeOffset? endedAt,
        string? marker = null) =>
        new()
        {
            Id = id,
            Status = status,
            CareerProfileKey = profile.Key,
            CareerProfileId = profile.Id,
            CareerProfileVersionId = profile.VersionId,
            ProfileVersionNumber = profile.VersionNumber,
            RubricVersion = profile.RubricVersion,
            Mode = "interview",
            Channel = "text",
            TargetLevel = "mid",
            StartingLevel = "mid",
            TargetRoleTitle = marker is null ? "Engineer" : $"Engineer {marker}",
            DurationLimitMinutes = 30,
            Plan = marker is null ? "{}" : JsonSerializer.Serialize(new { marker }),
            VoiceSummary = marker is null ? null : $"Summary {marker}",
            LastCheckpointAt = at,
            EndedAt = endedAt,
            CreatedAt = at,
            UpdatedAt = at,
        };

    private static InterviewTurn Turn(
        Guid id,
        Guid interviewId,
        int sequence,
        DateTimeOffset at) =>
        new()
        {
            Id = id,
            InterviewId = interviewId,
            Sequence = sequence,
            Question = "Question?",
            Answer = "Answer",
            CompetencyKey = "dotnet.async-concurrency",
            QuestionType = "technical",
            CreatedAt = at,
            AnsweredAt = at,
        };

    private static PracticeDrill PracticeDrill(
        ProfileRef profile,
        Guid id,
        Guid interviewId,
        Guid turnId,
        DateTimeOffset createdAt,
        DateTimeOffset? answeredAt = null,
        DateTimeOffset? evaluatedAt = null,
        string? marker = null) =>
        new()
        {
            Id = id,
            SourceInterviewId = interviewId,
            SourceTurnId = turnId,
            CareerProfileId = profile.Id,
            CareerProfileVersionId = profile.VersionId,
            Question = marker is null ? "Question" : $"Question {marker}",
            CompetencyKey = "dotnet.async-concurrency",
            QuestionType = "technical",
            TargetLevel = "mid",
            JudgedLevel = "mid",
            Status = evaluatedAt is not null ? "evaluated" : answeredAt is not null ? "answered" : "ready",
            Answer = answeredAt is null ? null : "Answer",
            AnsweredAt = answeredAt,
            Evaluation = evaluatedAt is null ? null : JsonSerializer.Serialize(new { marker = marker ?? "eval" }),
            EvaluatedAt = evaluatedAt,
            CreatedAt = createdAt,
            UpdatedAt = evaluatedAt ?? answeredAt ?? createdAt,
        };

    private static Guid Id(int value) => Guid.Parse($"00000000-0000-0000-0000-{value:D12}");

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

    private static void AssertNoStore(HttpResponseMessage response) =>
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());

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

    private sealed record DatabaseSnapshot(
        int ReviewCompletions,
        int StudyWorkspaces,
        int StudyLessons,
        int StudyQuizAttempts,
        int StudyResources,
        int StudyLearningRecords,
        int StudyReferenceDocs,
        int InterviewDrillProgress,
        int PrepBankProgress,
        int GlossaryTermProgress,
        int CodingAttempts,
        int PracticeDrills,
        int Interviews,
        int InterviewTurns,
        int InterviewReports,
        int AnswerCoachEvaluations,
        int SkillAssessments,
        int LearningPlanItems,
        int AiUsageLedger,
        int AuditEvents,
        int AnswerEvaluations,
        DateTimeOffset? AiConsentAt,
        string? AiConsentVersion,
        DateTimeOffset? AiConsentWithdrawnAt,
        decimal MonthlyBudgetPhp);
}
