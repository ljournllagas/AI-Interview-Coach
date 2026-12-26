using System.Text.Json;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Interviews;

public sealed class DesignRoundExportTests(ApiFactory factory) : InterviewTestBase(factory)
{
    [Fact]
    public async Task The_export_holds_the_format_the_stage_and_the_board()
    {
        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host, email: "design-export@example.test");
        Guid interviewId;
        await using (var lookup = Factory.CreateDbContext())
        {
            var userId = (await lookup.Users.SingleAsync(user => user.Email == "design-export@example.test", Ct)).Id;
            await using var db = Factory.CreateDbContextForUser(userId);
            var interview = await SeedInterviewAsync(db);
            interviewId = interview.Id;
            interview.Format = InterviewFormats.DesignRound;
            db.InterviewTurns.Add(new InterviewTurn
            {
                Id = Guid.NewGuid(),
                InterviewId = interview.Id,
                Sequence = 1,
                Question = "What do you want to know?",
                CompetencyKey = "ai.retrieval-search",
                QuestionType = "scenarioDesign",
                DesignStage = "requirements",
                AnswerBoard = """{"version": 1}""",
                CreatedAt = interview.CreatedAt,
            });
            await db.SaveChangesAsync(Ct);
        }

        var export = await client.GetStringAsync("/api/v1/account/export", Ct);

        using var document = JsonDocument.Parse(export);
        var exported = document.RootElement.GetProperty("interviews").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == interviewId);
        Assert.Equal("design_round", exported.GetProperty("format").GetString());
        var turn = Assert.Single(exported.GetProperty("turns").EnumerateArray());
        Assert.Equal("requirements", turn.GetProperty("designStage").GetString());
        Assert.Contains("\"version\"", turn.GetProperty("answerBoard").GetString(), StringComparison.Ordinal);
    }
}
