using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using InterviewCoach.IntegrationTests.Interviews;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class InterviewTurnHintMigrationTests(ApiFactory factory) : InterviewTestBase(factory)
{
    [Fact]
    public async Task Table_has_expected_columns_check_indexes_and_delete_rules()
    {
        await ClearHintsAsync();
        await using var db = Factory.CreateDbContext();

        var columns = await db.Database.SqlQuery<string>($"""
            SELECT column_name
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'interview_turn_hints'
            """).ToListAsync(Ct);
        Assert.Equal(
            [
                "created_at",
                "hint_id",
                "id",
                "interview_id",
                "level",
                "model_id",
                "prompt_version",
                "text",
                "turn_id",
                "user_id",
            ],
            columns.Order(StringComparer.Ordinal));

        var checks = await db.Database.SqlQuery<string>($"""
            SELECT conname || ':' || pg_get_constraintdef(oid)
            FROM pg_constraint
            WHERE conname = 'ck_interview_turn_hints_level'
            """).ToListAsync(Ct);
        var check = Assert.Single(checks);
        Assert.Contains("1", check);
        Assert.Contains("3", check);

        var indexes = await db.Database.SqlQuery<string>($"""
            SELECT indexname || ':' || indexdef FROM pg_indexes
            WHERE tablename = 'interview_turn_hints'
            """).ToListAsync(Ct);
        var indexesByKey = indexes.ToDictionary(value => value.Split(':')[0], value => value);
        Assert.Contains("(turn_id, hint_id)", indexesByKey["ux_interview_turn_hints_turn_id_hint_id"]);
        Assert.Contains("UNIQUE", indexesByKey["ux_interview_turn_hints_turn_id_hint_id"], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("(turn_id, level)", indexesByKey["ux_interview_turn_hints_turn_id_level"]);
        Assert.Contains("UNIQUE", indexesByKey["ux_interview_turn_hints_turn_id_level"], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("ix_interview_turn_hints_interview_id", indexesByKey.Keys);
        Assert.Contains("ix_interview_turn_hints_user_id", indexesByKey.Keys);

        var fks = await db.Database.SqlQuery<string>($"""
            SELECT tc.table_name || '->' || ccu.table_name || ':' || rc.delete_rule
            FROM information_schema.referential_constraints rc
            JOIN information_schema.table_constraints tc
              ON tc.constraint_name = rc.constraint_name AND tc.constraint_schema = rc.constraint_schema
            JOIN information_schema.constraint_column_usage ccu
              ON ccu.constraint_name = tc.constraint_name AND ccu.constraint_schema = tc.constraint_schema
            WHERE tc.table_name = 'interview_turn_hints'
            """).ToListAsync(Ct);
        Assert.Equal(
            [
                "interview_turn_hints->interview_turns:CASCADE",
                "interview_turn_hints->interviews:CASCADE",
                "interview_turn_hints->users:CASCADE",
            ],
            fks.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Round_trip_persists_and_loads_a_hint()
    {
        await ClearHintsAsync();
        var owner = AppDbContext.LegacyOwnerId;
        var (interview, turn) = await SeedInterviewAndTurnAsync(owner);
        var id = Guid.NewGuid();
        var hintId = Guid.NewGuid();
        var createdAt = new DateTimeOffset(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);

        await using (var db = Factory.CreateDbContextForUser(owner))
        {
            db.InterviewTurnHints.Add(new InterviewTurnHint
            {
                Id = id,
                InterviewId = interview.Id,
                TurnId = turn.Id,
                HintId = hintId,
                Level = 2,
                Text = "Think about retry backoff.",
                PromptVersion = "interview-hint-1",
                ModelId = "test-reasoning",
                CreatedAt = createdAt,
            });
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = Factory.CreateDbContextForUser(owner))
        {
            var row = await db.InterviewTurnHints.SingleAsync(item => item.Id == id, Ct);
            Assert.Equal(owner, row.UserId);
            Assert.Equal(interview.Id, row.InterviewId);
            Assert.Equal(turn.Id, row.TurnId);
            Assert.Equal(hintId, row.HintId);
            Assert.Equal(2, row.Level);
            Assert.Equal("Think about retry backoff.", row.Text);
            Assert.Equal("interview-hint-1", row.PromptVersion);
            Assert.Equal("test-reasoning", row.ModelId);
            Assert.Equal(createdAt, row.CreatedAt);
        }
    }

    [Theory]
    [InlineData((short)0)]
    [InlineData((short)4)]
    public async Task Check_constraint_rejects_levels_outside_one_to_three(short level)
    {
        await ClearHintsAsync();
        var owner = AppDbContext.LegacyOwnerId;
        var (_, turn) = await SeedInterviewAndTurnAsync(owner);

        await using var db = Factory.CreateDbContextForUser(owner);
        db.InterviewTurnHints.Add(NewHint(turn, Guid.NewGuid(), level));

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
        Assert.Equal("23514", Assert.IsType<PostgresException>(exception.InnerException).SqlState);
    }

    [Fact]
    public async Task Unique_indexes_reject_duplicate_request_id_or_level()
    {
        await ClearHintsAsync();
        var owner = AppDbContext.LegacyOwnerId;
        var (_, turn) = await SeedInterviewAndTurnAsync(owner);
        var hintId = Guid.NewGuid();

        await using (var db = Factory.CreateDbContextForUser(owner))
        {
            db.InterviewTurnHints.Add(NewHint(turn, hintId, 1));
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = Factory.CreateDbContextForUser(owner))
        {
            db.InterviewTurnHints.Add(NewHint(turn, hintId, 2));
            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
            Assert.Equal("23505", Assert.IsType<PostgresException>(exception.InnerException).SqlState);
        }

        await using (var db = Factory.CreateDbContextForUser(owner))
        {
            db.InterviewTurnHints.Add(NewHint(turn, Guid.NewGuid(), 1));
            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
            Assert.Equal("23505", Assert.IsType<PostgresException>(exception.InnerException).SqlState);
        }
    }

    [Fact]
    public async Task Deleting_the_turn_or_interview_cascades_its_hints()
    {
        await ClearHintsAsync();
        var owner = AppDbContext.LegacyOwnerId;
        var (firstInterview, firstTurn) = await SeedInterviewAndTurnAsync(owner);
        await using (var db = Factory.CreateDbContextForUser(owner))
        {
            db.InterviewTurnHints.Add(NewHint(firstTurn, Guid.NewGuid(), 1));
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = Factory.CreateDbContext())
        {
            await db.InterviewTurns.Where(turn => turn.Id == firstTurn.Id).ExecuteDeleteAsync(Ct);
        }

        await using (var db = Factory.CreateDbContextForUser(owner))
        {
            Assert.False(await db.InterviewTurnHints.AnyAsync(hint => hint.TurnId == firstTurn.Id, Ct));
        }

        await using (var db = Factory.CreateDbContext())
        {
            await db.Interviews.Where(interview => interview.Id == firstInterview.Id).ExecuteDeleteAsync(Ct);
        }

        var (secondInterview, secondTurn) = await SeedInterviewAndTurnAsync(owner);
        await using (var db = Factory.CreateDbContextForUser(owner))
        {
            db.InterviewTurnHints.Add(NewHint(secondTurn, Guid.NewGuid(), 1));
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = Factory.CreateDbContext())
        {
            await db.Interviews.Where(interview => interview.Id == secondInterview.Id).ExecuteDeleteAsync(Ct);
        }

        await using (var db = Factory.CreateDbContextForUser(owner))
        {
            Assert.False(await db.InterviewTurnHints.AnyAsync(hint => hint.InterviewId == secondInterview.Id, Ct));
        }
    }

    [Fact]
    public async Task Deleting_the_user_cascades_its_hints()
    {
        await ClearHintsAsync();
        var userId = Guid.NewGuid();
        await using (var db = Factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO users (id, email, created_at, updated_at)
                VALUES ({userId}, {"hint-cascade@example.test"}, now(), now())
                """,
                Ct);
        }

        try
        {
            var (interview, turn) = await SeedInterviewAndTurnAsync(userId);
            await using (var db = Factory.CreateDbContextForUser(userId))
            {
                db.InterviewTurnHints.Add(NewHint(turn, Guid.NewGuid(), 1));
                await db.SaveChangesAsync(Ct);
            }

            await using (var db = Factory.CreateDbContext())
            {
                await db.Database.ExecuteSqlAsync($"DELETE FROM users WHERE id = {userId}", Ct);
                Assert.False(await db.InterviewTurnHints.IgnoreQueryFilters().AnyAsync(
                    hint => hint.InterviewId == interview.Id, Ct));
            }
        }
        finally
        {
            await using var db = Factory.CreateDbContext();
            await db.Database.ExecuteSqlAsync($"DELETE FROM users WHERE id = {userId}", Ct);
        }
    }

    private async Task ClearHintsAsync()
    {
        await using var db = Factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM interview_turn_hints;", Ct);
    }

    private async Task<(Interview Interview, InterviewTurn Turn)> SeedInterviewAndTurnAsync(Guid owner)
    {
        await using var db = Factory.CreateDbContextForUser(owner);
        var interview = await SeedInterviewAsync(db);
        var turn = new InterviewTurn
        {
            Id = Guid.NewGuid(),
            InterviewId = interview.Id,
            Sequence = 1,
            Question = "Explain how a queue handles retries.",
            CompetencyKey = "dotnet.async-concurrency",
            QuestionType = "concept",
            CreatedAt = DateTimeOffset.UtcNow,
        };
        db.InterviewTurns.Add(turn);
        await db.SaveChangesAsync(Ct);
        return (interview, turn);
    }

    private static InterviewTurnHint NewHint(InterviewTurn turn, Guid hintId, short level) => new()
    {
        Id = Guid.NewGuid(),
        InterviewId = turn.InterviewId,
        TurnId = turn.Id,
        HintId = hintId,
        Level = level,
        Text = "Consider what happens under load.",
        PromptVersion = "interview-hint-1",
        ModelId = "test-reasoning",
        CreatedAt = DateTimeOffset.UtcNow,
    };
}
