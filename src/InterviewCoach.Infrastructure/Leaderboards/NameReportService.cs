using InterviewCoach.Application.Documents;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Leaderboards;

public sealed class NameReportService(
    AppDbContext db, LeaderboardReadService reads, LeaderboardMemberService members, TimeProvider clock)
{
    private const int ReportersToReset = 3;

    public async Task<DocumentOutcome<bool>> ReportAsync(Guid publicId, string? name, CancellationToken ct)
    {
        var reporterId = db.RequireUserId();
        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Account deletion locks the user row, then the member row. The same order here prevents a deadlock.
        await db.Database.ExecuteSqlAsync(
            $"""
            SELECT 1 FROM users u JOIN leaderboard_members m ON m.user_id = u.id
            WHERE m.public_id = {publicId} FOR KEY SHARE OF u
            """, ct);
        // The lock makes parallel reports of one member take turns, so that the name resets once.
        var member = await db.LeaderboardMembers
            .FromSql($"SELECT * FROM leaderboard_members WHERE public_id = {publicId} FOR UPDATE")
            .IgnoreQueryFilters()
            .AsNoTracking()
            .SingleOrDefaultAsync(ct);
        if (member?.UserId == reporterId)
        {
            return Failed(400, "CANNOT_REPORT_SELF", "You cannot report your own name. Change it in Settings.");
        }

        // A report is a player card action, so a blocked pair gets the answer of the card.
        if (member is null
            || (await reads.ProfilesOfAsync(member, own: false, ct)).Count == 0
            || (await reads.BlockedPairsAsync(reporterId, ct)).Contains(member.UserId))
        {
            return Failed(404, "MEMBER_NOT_FOUND", LeaderboardReadService.MemberNotFound);
        }

        var shown = await reads.ShownNameAsync(member, ct);
        if (shown is null || shown != name)
        {
            return Failed(409, "NAME_CHANGED", "This member changed their name. Reload the page and try again.");
        }

        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO leaderboard_name_reports (reporter_user_id, reported_user_id, reported_name, created_at)
            VALUES ({reporterId}, {member.UserId}, {shown}, {now})
            ON CONFLICT DO NOTHING
            """, ct);
        // A change of letter case is the same name, so it does not restart the count.
        var reporters = await db.Database.SqlQuery<int>(
            $"""
            SELECT count(DISTINCT reporter_user_id)::int AS "Value" FROM leaderboard_name_reports
            WHERE reported_user_id = {member.UserId} AND lower(reported_name) = lower({shown})
            """).SingleAsync(ct);

        if (reporters >= ReportersToReset)
        {
            // A generated name, also one shown for an option without a value, has nothing to block.
            var option = shown == member.GeneratedName ? "generated" : member.NameOption;
            var nickname = option == "nickname" ? shown.ToLowerInvariant() : null;
            var generated = await members.NewGeneratedNameAsync(ct);
            await db.Database.ExecuteSqlAsync(
                $"""
                UPDATE leaderboard_members SET
                  name_option = 'generated',
                  generated_name = {generated},
                  name_reset_pending = TRUE,
                  nickname = CASE WHEN {nickname}::text IS NULL THEN nickname END,
                  blocked_nicknames = CASE WHEN {nickname}::text IS NULL THEN blocked_nicknames
                    ELSE array_append(blocked_nicknames, {nickname}::text) END,
                  google_name_blocked = google_name_blocked OR {option == "google_name"},
                  email_blocked = email_blocked OR {option == "email"},
                  updated_at = {now}
                WHERE user_id = {member.UserId}
                """, ct);
        }

        await transaction.CommitAsync(ct);
        return new DocumentOutcome<bool>.Ok(true);
    }

    private static DocumentOutcome<bool> Failed(int status, string code, string detail) =>
        new DocumentOutcome<bool>.Failed(status, code, detail);
}
