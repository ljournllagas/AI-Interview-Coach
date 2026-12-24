using System.Data.Common;
using InterviewCoach.Application.Leaderboards;
using InterviewCoach.Domain.Coding;
using InterviewCoach.Domain.Leaderboards;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace InterviewCoach.Infrastructure.Leaderboards;

public sealed class ScoreEventWriter(AppDbContext db, ILogger<ScoreEventWriter> logger)
{
    private const string Savepoint = "score_event";

    private const string RivalSavepoint = "rival_challenge";

    /// <summary>Held to the end of the transaction, so that a pass cannot earn while delete data runs (R11).</summary>
    public static Task LockAsync(AppDbContext db, Guid userId, CancellationToken ct)
    {
        var lockKey = $"signal-points:{userId}";
        return db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))", ct);
    }

    /// <summary>A failure here must not lose the record that earned the points (R10).</summary>
    /// <returns>True when the event is new.</returns>
    public async Task<bool> TryRecordAsync(IDbContextTransaction transaction, ScoreEvent scoreEvent, CancellationToken ct)
    {
        scoreEvent.UserId = db.RequireUserId();
        await transaction.CreateSavepointAsync(Savepoint, ct);
        try
        {
            return await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO score_events
                    (user_id, career_profile_key, source, source_key, interview_id, target_level, points, week_start, earned_at)
                VALUES
                    ({scoreEvent.UserId}, {scoreEvent.CareerProfileKey}, {scoreEvent.Source}, {scoreEvent.SourceKey},
                     {scoreEvent.InterviewId}, {scoreEvent.TargetLevel}, {scoreEvent.Points}, {scoreEvent.WeekStart}, {scoreEvent.EarnedAt})
                ON CONFLICT (user_id, career_profile_key, source, source_key) DO NOTHING
                """,
                ct) == 1;
        }
        catch (DbException error)
        {
            await transaction.RollbackToSavepointAsync(Savepoint, ct);
            // No content: the database message can quote row values.
            logger.LogError(
                "A {Source} score event was not saved ({SqlState}).", scoreEvent.Source, error.SqlState);
            return false;
        }
    }

    /// <summary>
    /// Completes each open Rival Challenge that this first pass answers, and gives both users the bonus (R40).
    /// A failure keeps the attempt and its coding pass, and leaves the challenge open (R10).
    /// </summary>
    public async Task CompleteRivalChallengesAsync(
        IDbContextTransaction transaction, CodingAttempt attempt, CancellationToken ct)
    {
        var receiverId = db.RequireUserId();
        var at = attempt.CreatedAt;
        await transaction.CreateSavepointAsync(RivalSavepoint, ct);
        try
        {
            // The sender rows first, in id order, so that an account deletion cannot deadlock.
            await db.Database.ExecuteSqlAsync(
                $"""
                SELECT id FROM users WHERE id IN (
                  SELECT sender_user_id FROM rival_challenges
                  WHERE receiver_user_id = {receiverId} AND career_profile_key = {attempt.CareerProfileKey}
                    AND challenge_key = {attempt.ChallengeKey} AND status = 'open'
                    AND created_at <= {at} AND expires_at > {at})
                ORDER BY id FOR KEY SHARE
                """,
                ct);
            await db.Database.ExecuteSqlAsync(
                $"""
                WITH done AS (
                  UPDATE rival_challenges SET status = 'completed', resolved_at = {at}
                  WHERE receiver_user_id = {receiverId} AND career_profile_key = {attempt.CareerProfileKey}
                    AND challenge_key = {attempt.ChallengeKey} AND status = 'open'
                    AND created_at <= {at} AND expires_at > {at}
                  RETURNING id, sender_user_id, receiver_user_id)
                INSERT INTO score_events
                    (user_id, career_profile_key, source, source_key, points, week_start, earned_at)
                SELECT party.user_id, {attempt.CareerProfileKey}, {ScoreSources.RivalBonus}, done.id::text,
                  {LeaderboardRules.RivalBonusPoints}, {LeaderboardRules.WeekStart(at)}, {at}
                FROM done
                CROSS JOIN LATERAL (VALUES (done.sender_user_id), (done.receiver_user_id)) AS party(user_id)
                ON CONFLICT (user_id, career_profile_key, source, source_key) DO NOTHING
                """,
                ct);
        }
        catch (DbException error)
        {
            await transaction.RollbackToSavepointAsync(RivalSavepoint, ct);
            logger.LogError("A Rival Challenge was not completed ({SqlState}).", error.SqlState);
        }
    }
}
