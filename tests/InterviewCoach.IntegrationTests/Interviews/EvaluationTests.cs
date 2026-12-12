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

[Collection("api")]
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
        Assert.Equal("answer-eval-1", row.PromptVersion);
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

    private async Task<DocumentOutcome<TurnEvaluationResponse>> EvaluateAsync(
        FakeAiProvider ai,
        Guid interviewId,
        Guid turnId,
        bool recordLedger = false)
    {
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage(), recordLedger);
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
        using var scope = host.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<AnswerEvaluationService>();
        return await service.GetAsync(turnId, Ct);
    }

    private async Task<EvaluationDirective?> LatestDirectiveAsync(Guid interviewId, int maxSequence)
    {
        using var host = Factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage());
        using var scope = host.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<AnswerEvaluationService>();
        return await service.LatestDirectiveAsync(interviewId, maxSequence, Ct);
    }

    private async Task<(Guid InterviewId, Guid TurnId)> SeedAsync(
        string status = InterviewStatuses.Active,
        string? answer = "An answer about async.")
    {
        await using var db = Factory.CreateDbContext();
        var interview = await SeedInterviewAsync(db, status);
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
        string? answer)
    {
        var now = DateTimeOffset.UtcNow;
        var turn = new InterviewTurn
        {
            Id = Guid.NewGuid(),
            InterviewId = interviewId,
            Sequence = sequence,
            Question = question,
            Answer = answer,
            CompetencyKey = sequence == 1 ? "dotnet.async-concurrency" : "dotnet.csharp-type-system",
            QuestionType = "concept",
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
        EvaluationDirectiveModel? directive = null) =>
        new(
            [new EvaluationDimensionModel("technical_accuracy", "Model Name", 8m, true, evidence)],
            ["a strength"],
            ["a weakness"],
            "a better answer",
            directive);

    private static void Assert404(DocumentOutcome<TurnEvaluationResponse> outcome, string code, string detail)
    {
        var failed = Assert.IsType<DocumentOutcome<TurnEvaluationResponse>.Failed>(outcome);
        Assert.Equal(404, failed.Status);
        Assert.Equal(code, failed.Code);
        Assert.Equal(detail, failed.Detail);
    }
}
