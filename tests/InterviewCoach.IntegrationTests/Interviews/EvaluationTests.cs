using System.Text.Json;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Interviews;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.IntegrationTests.Interviews;

[Collection("api-interviews")]
public sealed class EvaluationTests(ApiFactory factory) : InterviewTestBase(factory)
{
    [Fact]
    public async Task Evaluate_upserts_one_row_by_turn_with_the_starting_level()
    {
        var ai = Eval();
        var (interviewId, turnId) = await SeedAsync();

        var outcome = await EvaluateAsync(ai, interviewId, turnId, recordLedger: true);

        var value = Assert.IsType<DocumentOutcome<TurnEvaluationResponse>.Ok>(outcome).Value;
        Assert.Equal(TurnEvaluationResponse.Recorded, value.Status);
        Assert.Null(value.Evaluation);

        await using var db = Factory.CreateDbContext();
        var interview = await db.Interviews.AsNoTracking().SingleAsync(row => row.Id == interviewId, Ct);
        var row = await db.AnswerEvaluations.AsNoTracking().SingleAsync(evaluation => evaluation.TurnId == turnId, Ct);
        Assert.Equal(interviewId, row.InterviewId);
        Assert.Equal("mid", row.JudgedLevel);
        Assert.Equal(interview.RubricVersion, row.RubricVersion);
        Assert.Equal("answer-eval-8", row.PromptVersion);
        Assert.Equal("test-economy", row.ModelId);

        using var directive = JsonDocument.Parse(row.Directive!);
        Assert.Equal("none", directive.RootElement.GetProperty("type").GetString());

        using var scores = JsonDocument.Parse(row.Scores);
        var dimension = Assert.Single(scores.RootElement.GetProperty("dimensions").EnumerateArray());
        Assert.Equal("technical_accuracy", dimension.GetProperty("key").GetString());
        Assert.Equal("Technical Accuracy", dimension.GetProperty("displayName").GetString());
        Assert.Equal(8, dimension.GetProperty("score").GetInt32());
        Assert.True(dimension.GetProperty("assessed").GetBoolean());
        Assert.Equal("A measurable claim.", dimension.GetProperty("evidence").GetString());
        Assert.Equal("a strength", scores.RootElement.GetProperty("strengths")[0].GetString());
        Assert.Equal("a better answer", scores.RootElement.GetProperty("improvedAnswer").GetString());

        Assert.True(await db.AiUsageLedger.AnyAsync(
            entry => entry.OperationId.StartsWith($"interview:{interviewId}:eval:{turnId}:gen:"), Ct));
    }

    [Fact]
    public async Task Evaluate_includes_profile_guidance_in_prompt()
    {
        var ai = Eval();
        var (interviewId, turnId) = await SeedAsync(profileKey: "dotnet-backend-engineer");
        await using (var db = Factory.CreateDbContext())
        {
            var interview = await db.Interviews.AsNoTracking().SingleAsync(row => row.Id == interviewId, Ct);
            var turn = await db.InterviewTurns.AsNoTracking().SingleAsync(row => row.Id == turnId, Ct);
            var competency = await db.ProfileCompetencies.AsNoTracking()
                .Include(row => row.Competency)
                .SingleAsync(row => row.CareerProfileVersionId == interview.CareerProfileVersionId
                    && row.Competency.CompetencyKey == turn.CompetencyKey, Ct);
            var expectation = ProfileCompetencyGuidance.ExpectationFor(
                ProfileCompetencyGuidance.ParseLevelExpectations(competency.LevelExpectations),
                "mid");

            var outcome = await EvaluateAsync(ai, interviewId, turnId);

            Assert.IsType<DocumentOutcome<TurnEvaluationResponse>.Ok>(outcome);
            var call = Assert.Single(ai.Calls, item => item.OperationId.Contains(":eval:", StringComparison.Ordinal));
            Assert.Contains($"Competency description: {competency.Competency.Description.Trim()}", call.UserContent);
            Assert.Contains($"Expected at mid: {expectation}", call.UserContent);
            Assert.DoesNotContain("Hints provided before this answer:", call.UserContent);
            Assert.DoesNotContain("The candidate received the hints above", call.UserContent);
        }
    }

    [Fact]
    public async Task Evaluate_ignores_malformed_level_expectations()
    {
        var ai = Eval();
        var (interviewId, turnId) = await SeedAsync(profileKey: "dotnet-backend-engineer");
        Guid versionId;
        string competencyKey;
        string originalExpectations;
        await using (var db = Factory.CreateDbContext())
        {
            var interview = await db.Interviews.AsNoTracking().SingleAsync(row => row.Id == interviewId, Ct);
            var turn = await db.InterviewTurns.AsNoTracking().SingleAsync(row => row.Id == turnId, Ct);
            versionId = interview.CareerProfileVersionId;
            competencyKey = turn.CompetencyKey;
            originalExpectations = await db.ProfileCompetencies.AsNoTracking()
                .Where(row => row.CareerProfileVersionId == versionId
                    && row.Competency.CompetencyKey == competencyKey)
                .Select(row => row.LevelExpectations)
                .SingleAsync(Ct);
        }

        try
        {
            await using (var db = Factory.CreateDbContext())
            {
                await db.ProfileCompetencies
                    .Where(row => row.CareerProfileVersionId == versionId
                        && row.Competency.CompetencyKey == competencyKey)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(
                        row => row.LevelExpectations,
                        "[]"), Ct);
            }

            var outcome = await EvaluateAsync(ai, interviewId, turnId);

            var ok = Assert.IsType<DocumentOutcome<TurnEvaluationResponse>.Ok>(outcome);
            Assert.Equal(TurnEvaluationResponse.Recorded, ok.Value.Status);
            var call = Assert.Single(ai.Calls, item => item.OperationId.Contains(":eval:", StringComparison.Ordinal));
            Assert.Contains("Competency description:", call.UserContent);
            Assert.DoesNotContain("Expected at mid:", call.UserContent);
            await using var checkDb = Factory.CreateDbContext();
            var row = await checkDb.AnswerEvaluations.AsNoTracking().SingleAsync(item => item.TurnId == turnId, Ct);
            Assert.Equal("answer-eval-8", row.PromptVersion);
        }
        finally
        {
            await using var db = Factory.CreateDbContext();
            await db.ProfileCompetencies
                .Where(row => row.CareerProfileVersionId == versionId
                    && row.Competency.CompetencyKey == competencyKey)
                .ExecuteUpdateAsync(setters => setters.SetProperty(
                    row => row.LevelExpectations,
                    originalExpectations), Ct);
        }
    }

    [Fact]
    public async Task Retry_replaces_the_same_row()
    {
        var ai = Eval("first evidence");
        var (interviewId, turnId) = await SeedAsync();
        await EvaluateAsync(ai, interviewId, turnId);

        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => Model("second evidence");
        var outcome = await EvaluateAsync(ai, interviewId, turnId);

        Assert.IsType<DocumentOutcome<TurnEvaluationResponse>.Ok>(outcome);
        await using var db = Factory.CreateDbContext();
        var row = await db.AnswerEvaluations.AsNoTracking().SingleAsync(evaluation => evaluation.TurnId == turnId, Ct);
        Assert.Contains("second evidence", row.Scores);
        Assert.DoesNotContain("first evidence", row.Scores);
        Assert.True(row.UpdatedAt >= row.CreatedAt);
    }

    [Fact]
    public async Task An_unknown_turn_or_a_turn_from_another_interview_is_404()
    {
        var ai = Eval();
        var (interviewId, _) = await SeedAsync();
        var (otherInterviewId, otherTurnId) = await SeedAsync(InterviewStatuses.Ended);

        var unknown = await EvaluateAsync(ai, interviewId, Guid.NewGuid());
        var foreign = await EvaluateAsync(ai, interviewId, otherTurnId);

        Assert404(unknown, "TURN_NOT_FOUND", "Turn not found.");
        Assert404(foreign, "TURN_NOT_FOUND", "Turn not found.");
        Assert.NotEqual(interviewId, otherInterviewId);
        Assert.Equal(0, ai.CallCount);
    }

    [Fact]
    public async Task An_unanswered_turn_is_409()
    {
        var ai = Eval();
        var (interviewId, turnId) = await SeedAsync(answer: null);

        var outcome = await EvaluateAsync(ai, interviewId, turnId);

        var failed = Assert.IsType<DocumentOutcome<TurnEvaluationResponse>.Failed>(outcome);
        Assert.Equal(409, failed.Status);
        Assert.Equal("TURN_NOT_ANSWERED", failed.Code);
        Assert.Equal("Answer the turn first.", failed.Detail);
        Assert.Equal(0, ai.CallCount);
    }

    [Fact]
    public async Task Zero_usable_dimensions_is_502_and_writes_no_row()
    {
        var ai = new FakeAiProvider();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => new EvaluationModel(
            [new EvaluationDimensionModel("made_up_key", null, 8m, true, "evidence")],
            [],
            [],
            "a better answer",
            null);
        var (interviewId, turnId) = await SeedAsync();

        var outcome = await EvaluateAsync(ai, interviewId, turnId);

        var failed = Assert.IsType<DocumentOutcome<TurnEvaluationResponse>.Failed>(outcome);
        Assert.Equal(502, failed.Status);
        Assert.Equal("AI_OUTPUT_INVALID", failed.Code);
        await using var db = Factory.CreateDbContext();
        Assert.False(await db.AnswerEvaluations.AnyAsync(evaluation => evaluation.TurnId == turnId, Ct));
    }

    [Fact]
    public async Task Zero_usable_dimensions_leaves_an_existing_row_untouched()
    {
        var (interviewId, turnId) = await SeedAsync();
        var first = await EvaluateAsync(new FakeAiProvider(), interviewId, turnId);
        Assert.IsType<DocumentOutcome<TurnEvaluationResponse>.Ok>(first);

        string before;
        await using (var db = Factory.CreateDbContext())
        {
            before = (await db.AnswerEvaluations.SingleAsync(row => row.TurnId == turnId, Ct)).Scores;
        }

        var bad = new FakeAiProvider();
        bad.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => new EvaluationModel(
            [new EvaluationDimensionModel("made_up_key", null, 8m, true, "evidence")],
            [],
            [],
            "a better answer",
            null);
        var second = await EvaluateAsync(bad, interviewId, turnId);
        Assert.IsType<DocumentOutcome<TurnEvaluationResponse>.Failed>(second);

        await using (var db = Factory.CreateDbContext())
        {
            Assert.Equal(before, (await db.AnswerEvaluations.SingleAsync(row => row.TurnId == turnId, Ct)).Scores);
        }
    }

    [Fact]
    public async Task Get_returns_null_for_an_unanswered_turn()
    {
        var (_, turnId) = await SeedAsync(answer: null);

        Assert.Null(await GetAsync(turnId));
    }

    [Fact]
    public async Task An_ended_interview_returns_the_view_and_Get_reads_it_back()
    {
        var ai = Eval();
        var (interviewId, turnId) = await SeedAsync(InterviewStatuses.Ended);

        var outcome = await EvaluateAsync(ai, interviewId, turnId);

        var value = Assert.IsType<DocumentOutcome<TurnEvaluationResponse>.Ok>(outcome).Value;
        var view = Assert.IsType<EvaluationView>(value.Evaluation);
        Assert.Equal(turnId, view.TurnId);
        Assert.Equal("dotnet.async-concurrency", view.CompetencyKey);
        Assert.Equal(8, Assert.Single(view.Dimensions).Score);

        var read = await GetAsync(turnId);
        Assert.NotNull(read);
        Assert.Equal(view.TurnId, read.TurnId);
        Assert.Equal(view.JudgedLevel, read.JudgedLevel);
        Assert.Equal(view.CompetencyKey, read.CompetencyKey);
        Assert.Equal(view.Dimensions, read.Dimensions);
        Assert.Equal(view.Strengths, read.Strengths);
        Assert.Equal(view.Weaknesses, read.Weaknesses);
        Assert.Equal(view.ImprovedAnswer, read.ImprovedAnswer);
        Assert.Equal(view.Directive, read.Directive);
    }

    [Fact]
    public async Task Latest_directive_ignores_turns_past_the_sequence_cap()
    {
        var (interviewId, firstTurnId) = await SeedAsync();
        var ai = new FakeAiProvider();
        var competencyKey = await ProfileCompetencyAsync(interviewId);
        var secondTurnId = await SeedTurnAsync(interviewId, 2, "A second question?");
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => Model(directive: new EvaluationDirectiveModel(
            EvaluationDirectiveTypes.Topic, competencyKey, "a private note"));
        await EvaluateAsync(ai, interviewId, firstTurnId);

        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => Model(directive: new EvaluationDirectiveModel(
            EvaluationDirectiveTypes.Difficulty, null, null));
        await EvaluateAsync(ai, interviewId, secondTurnId);

        var latest = await LatestDirectiveAsync(interviewId, 2);

        Assert.Equal(EvaluationDirectiveTypes.Difficulty, latest!.Type);

        var first = await LatestDirectiveAsync(interviewId, 1);

        Assert.Equal(EvaluationDirectiveTypes.Topic, first!.Type);
        Assert.Equal(competencyKey, first.CompetencyKey);
        Assert.Equal("a private note", first.Note);

        Assert.Null(await LatestDirectiveAsync(interviewId, 0));
    }

    [Fact]
    public async Task Skill_assessments_are_persisted_for_mapped_skills_only()
    {
        var ai = Eval();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => Model(
            "A measurable claim.",
            skillAssessments:
            [
                new SkillAssessmentModel(" async-await ", " Intermediate ", " MEDIUM ", "  Explained awaits.  "),
                new SkillAssessmentModel("unknown-skill", "advanced", "high", "Not mapped."),
                new SkillAssessmentModel("async-await", "expert", "high", "Duplicate."),
                new SkillAssessmentModel("cancellation", "wizard", "low", "Invalid proficiency."),
                new SkillAssessmentModel("cancellation", "basic", "certain", "Invalid confidence."),
            ]);
        var (interviewId, turnId) = await SeedAsync(profileKey: "dotnet-backend-engineer");

        var outcome = await EvaluateAsync(ai, interviewId, turnId);

        Assert.IsType<DocumentOutcome<TurnEvaluationResponse>.Ok>(outcome);
        await using var db = Factory.CreateDbContext();
        var interview = await db.Interviews.AsNoTracking().SingleAsync(row => row.Id == interviewId, Ct);
        var rows = await db.SkillAssessments.AsNoTracking()
            .Where(row => row.TurnId == turnId)
            .OrderBy(row => row.Proficiency)
            .ToListAsync(Ct);
        var row = Assert.Single(rows);
        Assert.Equal(interviewId, row.InterviewId);
        Assert.Equal(turnId, row.TurnId);
        Assert.Equal(interview.CareerProfileId, row.CareerProfileId);
        Assert.Equal("dotnet.async-concurrency", row.CompetencyKey);
        Assert.Equal("ai", row.Source);
        Assert.Equal("intermediate", row.Proficiency);
        Assert.Equal("medium", row.Confidence);
        Assert.Equal("Explained awaits.", row.Evidence);
        Assert.Null(row.Explanation);
        Assert.NotEqual(Guid.Empty, row.SkillId);
        var skillKey = await db.SkillCatalog.AsNoTracking()
            .Where(skill => skill.Id == row.SkillId)
            .Select(skill => skill.SkillKey)
            .SingleAsync(Ct);
        Assert.Equal("async-await", skillKey);

        var prompt = Assert.Single(ai.Calls, call => call.OperationId.Contains(":eval:", StringComparison.Ordinal));
        Assert.Contains("async-await (async/await and Task)", prompt.UserContent);
    }

    [Fact]
    public async Task Re_evaluation_replaces_the_turns_ai_skill_assessments()
    {
        var ai = Eval();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => Model(
            "first evidence",
            skillAssessments:
            [
                new SkillAssessmentModel("async-await", "basic", "low", "First await evidence."),
                new SkillAssessmentModel("cancellation", "initiate", "medium", "First cancellation evidence."),
                new SkillAssessmentModel("cancellation", "intermediate", "medium", "First cancellation evidence."),
            ]);
        var (interviewId, turnId) = await SeedAsync(profileKey: "dotnet-backend-engineer");
        Assert.IsType<DocumentOutcome<TurnEvaluationResponse>.Ok>(await EvaluateAsync(ai, interviewId, turnId));

        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => Model(
            "second evidence",
            skillAssessments:
            [
                new SkillAssessmentModel("thread-safety-synchronization", "advanced", "high", "Second lock evidence."),
            ]);
        Assert.IsType<DocumentOutcome<TurnEvaluationResponse>.Ok>(await EvaluateAsync(ai, interviewId, turnId));

        await using var db = Factory.CreateDbContext();
        var rows = await db.SkillAssessments.AsNoTracking()
            .Where(row => row.TurnId == turnId)
            .ToListAsync(Ct);
        var row = Assert.Single(rows);
        Assert.Equal("advanced", row.Proficiency);
        Assert.Equal("high", row.Confidence);
        Assert.Equal("Second lock evidence.", row.Evidence);
        var skillKey = await db.SkillCatalog.AsNoTracking()
            .Where(skill => skill.Id == row.SkillId)
            .Select(skill => skill.SkillKey)
            .SingleAsync(Ct);
        Assert.Equal("thread-safety-synchronization", skillKey);
        var evaluation = await db.AnswerEvaluations.AsNoTracking().SingleAsync(item => item.TurnId == turnId, Ct);
        Assert.Contains("second evidence", evaluation.Scores);
        Assert.DoesNotContain("first evidence", evaluation.Scores);
    }

    [Fact]
    public async Task Re_evaluation_with_no_assessments_removes_the_turns_ai_rows()
    {
        var ai = Eval();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => Model(
            "evidence",
            skillAssessments:
            [
                new SkillAssessmentModel("async-await", "basic", "low", "Evidence."),
            ]);
        var (interviewId, turnId) = await SeedAsync(profileKey: "dotnet-backend-engineer");
        Assert.IsType<DocumentOutcome<TurnEvaluationResponse>.Ok>(await EvaluateAsync(ai, interviewId, turnId));

        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => Model("no assessments");
        Assert.IsType<DocumentOutcome<TurnEvaluationResponse>.Ok>(await EvaluateAsync(ai, interviewId, turnId));

        await using var db = Factory.CreateDbContext();
        Assert.False(await db.SkillAssessments.AnyAsync(row => row.TurnId == turnId, Ct));
    }

    [Fact]
    public async Task Concurrent_evaluations_leave_one_evaluation_and_one_set_of_skill_assessments()
    {        var count = 0;
        var responses = 0;
        var bothEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var ai = new FakeAiProvider();
        ai.BeforeOperation = async operation =>
        {
            if (operation != FakeAiProvider.Operations.Eval)
            {
                return;
            }

            if (Interlocked.Increment(ref count) == 2)
            {
                bothEntered.TrySetResult(true);
            }

            await release.Task;
        };
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ =>
        {
            var index = Interlocked.Increment(ref responses);
            return index == 1
                ? Model(
                    "run one",
                    skillAssessments:
                    [
                        new SkillAssessmentModel("async-await", "basic", "low", "Run one await."),
                    ])
                : Model(
                    "run two",
                    skillAssessments:
                    [
                        new SkillAssessmentModel("async-await", "advanced", "high", "Run two await."),
                        new SkillAssessmentModel("cancellation", "intermediate", "medium", "Run two cancellation."),
                    ]);
        };
        var (interviewId, turnId) = await SeedAsync(profileKey: "dotnet-backend-engineer");

        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var tasks = Enumerable.Range(0, 2).Select(async _ =>
        {
            using var user = InterviewCoach.IntegrationTests.Infrastructure.ApiFactory.UserScope(InterviewCoach.Infrastructure.Persistence.AppDbContext.LegacyOwnerId);
            using var scope = host.Services.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<AnswerEvaluationService>();
            return await service.EvaluateAsync(interviewId, turnId, Ct);
        }).ToList();
        await bothEntered.Task.WaitAsync(TimeSpan.FromSeconds(10), Ct);
        release.TrySetResult(true);
        var outcomes = await Task.WhenAll(tasks);

        Assert.All(outcomes, outcome => Assert.IsType<DocumentOutcome<TurnEvaluationResponse>.Ok>(outcome));
        await using var db = Factory.CreateDbContext();
        Assert.Single(await db.AnswerEvaluations.Where(row => row.TurnId == turnId).ToListAsync(Ct));
        var rows = await db.SkillAssessments.AsNoTracking().Where(row => row.TurnId == turnId).ToListAsync(Ct);
        Assert.NotEmpty(rows);
        Assert.Equal(rows.Count, rows.Select(row => row.SkillId).Distinct().Count());
        var evidence = rows.Select(row => row.Evidence!).ToHashSet(StringComparer.Ordinal);
        Assert.True(
            evidence.SetEquals(["Run one await."])
            || evidence.SetEquals(["Run two await.", "Run two cancellation."]),
            $"Unexpected evidence set: {string.Join(", ", evidence)}");
    }

    [Fact]
    public async Task Concurrent_re_evaluations_replace_existing_skill_assessments_without_unique_violation()
    {
        var (interviewId, turnId) = await SeedAsync(profileKey: "dotnet-backend-engineer");
        var initialAi = new FakeAiProvider();
        initialAi.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => Model(
            "initial evidence",
            skillAssessments:
            [
                new SkillAssessmentModel("async-await", "basic", "low", "Initial await evidence."),
            ]);
        Assert.IsType<DocumentOutcome<TurnEvaluationResponse>.Ok>(
            await EvaluateAsync(initialAi, interviewId, turnId));

        var count = 0;
        var responses = 0;
        var bothEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var ai = new FakeAiProvider();
        ai.BeforeOperation = async operation =>
        {
            if (operation != FakeAiProvider.Operations.Eval)
            {
                return;
            }

            if (Interlocked.Increment(ref count) == 2)
            {
                bothEntered.TrySetResult(true);
            }

            await release.Task;
        };
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ =>
        {
            var index = Interlocked.Increment(ref responses);
            return index == 1
                ? Model(
                    "run one",
                    skillAssessments:
                    [
                        new SkillAssessmentModel("async-await", "advanced", "high", "Run one await."),
                    ])
                : Model(
                    "run two",
                    skillAssessments:
                    [
                        new SkillAssessmentModel("async-await", "basic", "low", "Run two await."),
                        new SkillAssessmentModel("cancellation", "intermediate", "medium", "Run two cancellation."),
                    ]);
        };

        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var tasks = Enumerable.Range(0, 2).Select(async _ =>
        {
            using var user = InterviewCoach.IntegrationTests.Infrastructure.ApiFactory.UserScope(InterviewCoach.Infrastructure.Persistence.AppDbContext.LegacyOwnerId);
            using var scope = host.Services.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<AnswerEvaluationService>();
            return await service.EvaluateAsync(interviewId, turnId, Ct);
        }).ToList();
        await bothEntered.Task.WaitAsync(TimeSpan.FromSeconds(10), Ct);
        release.TrySetResult(true);
        var outcomes = await Task.WhenAll(tasks);

        Assert.All(outcomes, outcome => Assert.IsType<DocumentOutcome<TurnEvaluationResponse>.Ok>(outcome));
        await using var db = Factory.CreateDbContext();
        Assert.Single(await db.AnswerEvaluations.Where(row => row.TurnId == turnId).ToListAsync(Ct));
        var rows = await db.SkillAssessments.AsNoTracking().Where(row => row.TurnId == turnId).ToListAsync(Ct);
        Assert.NotEmpty(rows);
        Assert.Equal(rows.Count, rows.Select(row => row.SkillId).Distinct().Count());
        var evidence = rows.Select(row => row.Evidence!).ToHashSet(StringComparer.Ordinal);
        Assert.True(
            evidence.SetEquals(["Run one await."])
            || evidence.SetEquals(["Run two await.", "Run two cancellation."]),
            $"Unexpected evidence set: {string.Join(", ", evidence)}");
    }

    private async Task<DocumentOutcome<TurnEvaluationResponse>> EvaluateAsync(
        FakeAiProvider ai,
        Guid interviewId,
        Guid turnId,
        bool recordLedger = false)
    {
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage(), recordLedger);
        using var user = InterviewCoach.IntegrationTests.Infrastructure.ApiFactory.UserScope(InterviewCoach.Infrastructure.Persistence.AppDbContext.LegacyOwnerId);
        using var scope = host.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<AnswerEvaluationService>();
        return await service.EvaluateAsync(interviewId, turnId, Ct);
    }

    private async Task<string> ProfileCompetencyAsync(Guid interviewId)
    {
        await using var db = Factory.CreateDbContext();
        var versionId = await db.Interviews.AsNoTracking()
            .Where(row => row.Id == interviewId)
            .Select(row => row.CareerProfileVersionId)
            .SingleAsync(Ct);
        return await db.ProfileCompetencies.AsNoTracking()
            .Where(competency => competency.CareerProfileVersionId == versionId)
            .Select(competency => competency.Competency.CompetencyKey)
            .FirstAsync(Ct);
    }

    private async Task<EvaluationView?> GetAsync(Guid turnId)
    {
        using var host = Factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage());
        using var user = InterviewCoach.IntegrationTests.Infrastructure.ApiFactory.UserScope(InterviewCoach.Infrastructure.Persistence.AppDbContext.LegacyOwnerId);
        using var scope = host.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<AnswerEvaluationService>();
        return await service.GetAsync(turnId, Ct);
    }

    private async Task<EvaluationDirective?> LatestDirectiveAsync(Guid interviewId, int maxSequence)
    {
        using var host = Factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage());
        using var user = InterviewCoach.IntegrationTests.Infrastructure.ApiFactory.UserScope(InterviewCoach.Infrastructure.Persistence.AppDbContext.LegacyOwnerId);
        using var scope = host.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<AnswerEvaluationService>();
        return await service.LatestDirectiveAsync(interviewId, maxSequence, Ct);
    }

    [Fact]
    public async Task Ai_assessed_text_evaluation_steps_from_prior_score_and_voice_stays_mid()
    {
        async Task<string> EvaluateNextAsync(string channel, string priorLevel, int priorScore)
        {
            var ai = Eval();
            Guid interviewId;
            Guid nextTurnId;
            await using (var db = Factory.CreateDbContext())
            {
                var interview = await SeedInterviewAsync(db, InterviewStatuses.Ended);
                interviewId = interview.Id;
                await db.Database.ExecuteSqlAsync(
                    $"UPDATE interviews SET target_level = 'ai_assessed', channel = {channel} WHERE id = {interviewId}",
                    Ct);
                var priorTurnId = await SeedTurnAsync(db, interviewId, 1, "First question?", "First answer.");
                var now = DateTimeOffset.UtcNow;
                db.AnswerEvaluations.Add(new AnswerEvaluation
                {
                    Id = Guid.NewGuid(),
                    InterviewId = interviewId,
                    TurnId = priorTurnId,
                    JudgedLevel = priorLevel,
                    RubricVersion = interview.RubricVersion,
                    Scores = JsonSerializer.Serialize(
                        new
                        {
                            dimensions = new[]
                            {
                                new { key = "technical_accuracy", displayName = "Technical Accuracy", score = priorScore, assessed = true, evidence = "prior" },
                            },
                            strengths = Array.Empty<string>(),
                            weaknesses = Array.Empty<string>(),
                            improvedAnswer = string.Empty,
                        },
                        new JsonSerializerOptions(JsonSerializerDefaults.Web)),
                    Directive = null,
                    ModelId = "test-economy",
                    PromptVersion = "answer-eval-5",
                    CreatedAt = now,
                    UpdatedAt = now,
                });
                await db.SaveChangesAsync(Ct);
                nextTurnId = await SeedTurnAsync(db, interviewId, 2, "Second question?", "Second answer.");
            }

            var outcome = await EvaluateAsync(ai, interviewId, nextTurnId);
            Assert.IsType<DocumentOutcome<TurnEvaluationResponse>.Ok>(outcome);
            await using var check = Factory.CreateDbContext();
            return (await check.AnswerEvaluations.AsNoTracking().SingleAsync(row => row.TurnId == nextTurnId, Ct)).JudgedLevel;
        }

        Assert.Equal("senior", await EvaluateNextAsync("text", "mid", 9));
        Assert.Equal("junior", await EvaluateNextAsync("text", "mid", 3));
        Assert.Equal("mid", await EvaluateNextAsync("voice", "mid", 9));
    }

    [Fact]
    public async Task A_theme_turn_stores_the_star_and_no_directive()
    {
        var ai = StarEval(new EvaluationDirectiveModel(EvaluationDirectiveTypes.Difficulty, null, "harder"));
        var (interviewId, turnId) = await SeedBehavioralAsync("behavioral.conflict");

        var outcome = await EvaluateAsync(ai, interviewId, turnId);

        var evaluation = Assert.IsType<DocumentOutcome<TurnEvaluationResponse>.Ok>(outcome).Value.Evaluation!;
        Assert.Equal(2.5m, evaluation.Star!.Completeness);
        Assert.Equal("weak", evaluation.Star.Action.Rating);
        Assert.Equal(EvaluationDirective.None, evaluation.Directive);
        Assert.Contains("Also return a star object", Assert.Single(ai.Calls).UserContent);

        await using var db = Factory.CreateDbContext();
        var row = await db.AnswerEvaluations.AsNoTracking().SingleAsync(item => item.TurnId == turnId, Ct);
        using var scores = JsonDocument.Parse(row.Scores);
        var star = scores.RootElement.GetProperty("star");
        Assert.Equal(2.5m, star.GetProperty("completeness").GetDecimal());
        Assert.Equal("Late release.", star.GetProperty("situation").GetProperty("evidence").GetString());
        using var directive = JsonDocument.Parse(row.Directive!);
        Assert.Equal("none", directive.RootElement.GetProperty("type").GetString());
        Assert.Equal(2.5m, (await GetAsync(turnId))!.Star!.Completeness);
    }

    [Theory]
    [InlineData("dotnet.async-concurrency", "concept", false)]
    [InlineData("behavioral.introduction", "behavioral", false)]
    [InlineData("behavioral.your-questions", "behavioral", false)]
    [InlineData("behavioral.conflict", "behavioral", true)]
    public async Task Other_turns_store_no_star_even_when_the_model_sends_one(
        string competencyKey,
        string questionType,
        bool isFollowUp)
    {
        var ai = StarEval();
        var (interviewId, turnId) = await SeedBehavioralAsync(competencyKey, questionType, isFollowUp);

        await EvaluateAsync(ai, interviewId, turnId);

        Assert.Null((await GetAsync(turnId))!.Star);
        Assert.DoesNotContain("Also return a star object", Assert.Single(ai.Calls).UserContent);
    }

    [Fact]
    public async Task Ai_assessed_level_ignores_behavioral_evaluations()
    {
        Guid interviewId;
        Guid nextTurnId;
        await using (var db = Factory.CreateDbContext())
        {
            var interview = await SeedInterviewAsync(db, InterviewStatuses.Ended);
            interviewId = interview.Id;
            await db.Database.ExecuteSqlAsync(
                $"UPDATE interviews SET target_level = 'ai_assessed', channel = 'text' WHERE id = {interviewId}",
                Ct);
            var technical = await SeedTurnAsync(db, interviewId, 1, "First question?", "First answer.");
            var behavioral = await SeedTurnAsync(
                db, interviewId, 2, "Tell me about a conflict.", "An example.", "behavioral.conflict", "behavioral");
            foreach (var (turnId, score) in new[] { (technical, 6), (behavioral, 10) })
            {
                db.AnswerEvaluations.Add(new AnswerEvaluation
                {
                    Id = Guid.NewGuid(),
                    InterviewId = interviewId,
                    TurnId = turnId,
                    JudgedLevel = "mid",
                    RubricVersion = interview.RubricVersion,
                    // No star member: a row stored before STAR existed reads the same way.
                    Scores = $$"""{"dimensions":[{"key":"technical_accuracy","displayName":"Technical Accuracy","score":{{score}},"assessed":true,"evidence":"prior"}],"strengths":[],"weaknesses":[],"improvedAnswer":""}""",
                    ModelId = "test-economy",
                    PromptVersion = "answer-eval-6",
                    CreatedAt = DateTimeOffset.UtcNow,
                    UpdatedAt = DateTimeOffset.UtcNow,
                });
            }

            await db.SaveChangesAsync(Ct);
            nextTurnId = await SeedTurnAsync(db, interviewId, 3, "Third question?", "Third answer.");
        }

        await EvaluateAsync(Eval(), interviewId, nextTurnId);

        await using var check = Factory.CreateDbContext();
        var row = await check.AnswerEvaluations.AsNoTracking().SingleAsync(item => item.TurnId == nextTurnId, Ct);
        Assert.Equal("mid", row.JudgedLevel);
        var behavioralTurn = await check.InterviewTurns.AsNoTracking()
            .SingleAsync(turn => turn.InterviewId == interviewId && turn.Sequence == 2, Ct);
        Assert.Null((await GetAsync(behavioralTurn.Id))!.Star);
    }

    private async Task<(Guid InterviewId, Guid TurnId)> SeedBehavioralAsync(
        string competencyKey,
        string questionType = "behavioral",
        bool isFollowUp = false)
    {
        await using var db = Factory.CreateDbContext();
        var interview = await SeedInterviewAsync(db, InterviewStatuses.Ended);
        var turnId = await SeedTurnAsync(
            db, interview.Id, 1, "Tell me about a conflict.", "An example.", competencyKey, questionType, isFollowUp);
        return (interview.Id, turnId);
    }

    private static FakeAiProvider StarEval(EvaluationDirectiveModel? directive = null)
    {
        var ai = new FakeAiProvider();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => Model(directive: directive) with
        {
            Star = new StarModel(
                new StarPartModel("clear", "Late release."),
                new StarPartModel("clear", "I owned the fix."),
                new StarPartModel("weak", "We split the work."),
                new StarPartModel("missing", null),
                "mixed",
                false),
        };
        return ai;
    }

    private async Task<(Guid InterviewId, Guid TurnId)> SeedAsync(
        string status = InterviewStatuses.Active,
        string? answer = "An answer about async.",
        string? profileKey = null)
    {
        await using var db = Factory.CreateDbContext();
        var interview = await SeedInterviewAsync(db, status, profileKey: profileKey);
        var turnId = await SeedTurnAsync(db, interview.Id, 1, "A question about async?", answer);
        return (interview.Id, turnId);
    }

    private async Task<Guid> SeedTurnAsync(
        Guid interviewId,
        int sequence,
        string question,
        string? answer = "An answer about async.")
    {
        await using var db = Factory.CreateDbContext();
        return await SeedTurnAsync(db, interviewId, sequence, question, answer);
    }

    private static async Task<Guid> SeedTurnAsync(
        AppDbContext db,
        Guid interviewId,
        int sequence,
        string question,
        string? answer,
        string? competencyKey = null,
        string questionType = "concept",
        bool isFollowUp = false)
    {
        var now = DateTimeOffset.UtcNow;
        var turn = new InterviewTurn
        {
            Id = Guid.NewGuid(),
            InterviewId = interviewId,
            Sequence = sequence,
            Question = question,
            Answer = answer,
            CompetencyKey = competencyKey ?? (sequence == 1 ? "dotnet.async-concurrency" : "dotnet.csharp-type-system"),
            QuestionType = questionType,
            IsFollowUp = isFollowUp,
            CreatedAt = now,
            AnsweredAt = answer is null ? null : now,
        };
        db.InterviewTurns.Add(turn);
        await db.SaveChangesAsync(Ct);
        return turn.Id;
    }

    private static FakeAiProvider Eval(string evidence = "A measurable claim.")
    {
        var ai = new FakeAiProvider();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => Model(evidence);
        return ai;
    }

    private static EvaluationModel Model(
        string evidence = "A measurable claim.",
        EvaluationDirectiveModel? directive = null,
        IReadOnlyList<SkillAssessmentModel>? skillAssessments = null) =>
        new(
            [new EvaluationDimensionModel("technical_accuracy", "Model Name", 8m, true, evidence)],
            ["a strength"],
            ["a weakness"],
            "a better answer",
            directive,
            skillAssessments);

    private static void Assert404(DocumentOutcome<TurnEvaluationResponse> outcome, string code, string detail)
    {
        var failed = Assert.IsType<DocumentOutcome<TurnEvaluationResponse>.Failed>(outcome);
        Assert.Equal(404, failed.Status);
        Assert.Equal(code, failed.Code);
        Assert.Equal(detail, failed.Detail);
    }
}
