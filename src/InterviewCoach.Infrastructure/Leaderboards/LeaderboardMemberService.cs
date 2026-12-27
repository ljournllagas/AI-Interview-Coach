using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Leaderboards;
using InterviewCoach.Domain.Leaderboards;
using InterviewCoach.Domain.Users;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InterviewCoach.Infrastructure.Leaderboards;

public sealed class LeaderboardMemberService(AppDbContext db, LeaderboardReadService reads, TimeProvider clock)
{
    private const string BlockedByReports = "Other users reported this name. You cannot select it again.";

    private const int NameChangesPerWindow = 3;

    private static readonly TimeSpan NameChangeWindow = TimeSpan.FromDays(7);

    public async Task<LeaderboardMeView> ReadAsync(CancellationToken ct)
    {
        var user = await UserAsync(ct);
        var member = await db.LeaderboardMembers.AsNoTracking().SingleOrDefaultAsync(ct);
        var email = user.Email ?? string.Empty;
        var option = member?.NameOption ?? "generated";
        var blocked = await db.LeaderboardBlocks.OrderBy(row => row.CreatedAt)
            .Select(row => row.BlockedUserId).ToListAsync(ct);
        var followed = await db.LeaderboardFollows.OrderBy(row => row.CreatedAt)
            .Select(row => row.FollowedUserId).ToListAsync(ct);
        var others = await reads.OtherMembersAsync([.. blocked, .. followed], ct);
        MemberRef Ref(Guid id) =>
            others.GetValueOrDefault(id) ?? new MemberRef(Guid.Empty, LeaderboardReadService.HiddenMember);

        return new LeaderboardMeView(
            member?.NoticeSeenAt is not null,
            member is { NoticeSeenAt: not null, Visible: true },
            option,
            member is null
                ? null
                : LeaderboardNameRules.DisplayName(option, member.GeneratedName, member.Nickname, user.GoogleName, email),
            member?.GeneratedName,
            member?.Nickname,
            email,
            user.GoogleName,
            GoogleNameReason(user, member),
            member?.EmailBlocked == true ? BlockedByReports : null,
            member is not null && option switch
            {
                "nickname" => string.IsNullOrEmpty(member.Nickname),
                "google_name" => string.IsNullOrEmpty(user.GoogleName),
                "email" => email.Length == 0,
                _ => false,
            },
            member?.NameResetPending ?? false,
            await ProfilesAsync(ct),
            blocked.Select(Ref).ToList(),
            followed.Select(Ref).ToList());
    }

    public async Task<DocumentOutcome<LeaderboardMeView>> UpdateAsync(LeaderboardMeUpdate input, CancellationToken ct)
    {
        var userId = db.RequireUserId();
        var user = await UserAsync(ct);
        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // The member row does not exist before the first save, so the advisory lock serializes that one.
        var lockKey = $"leaderboard-member:{userId}";
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))", ct);
        await SocialLocks.LockAsync(db, userId, ct);
        var member = await db.LeaderboardMembers
            .FromSql($"SELECT * FROM leaderboard_members WHERE user_id = {userId} FOR UPDATE")
            .SingleOrDefaultAsync(ct);

        var confirming = member?.NoticeSeenAt is null;
        if (confirming && input.ConfirmNotice != true)
        {
            return Failed(409, "NOTICE_REQUIRED", "Confirm the leaderboard notice before you save.");
        }

        var switches = input.ProfileVisibility ?? [];
        var keys = switches.Keys.ToList();
        if (await db.CareerProfiles.CountAsync(profile => keys.Contains(profile.ProfileKey), ct) != keys.Count)
        {
            return Failed(404, "CAREER_PROFILE_NOT_FOUND", "This Career Profile does not exist. Reload the page.");
        }

        if (member is null)
        {
            member = new LeaderboardMember
            {
                UserId = userId,
                PublicId = Guid.NewGuid(),
                NameOption = "generated",
                GeneratedName = await NewGeneratedNameAsync(ct),
                Visible = false,
                CreatedAt = now,
            };
            db.LeaderboardMembers.Add(member);
        }

        var option = input.NameOption ?? member.NameOption;
        var nickname = member.Nickname;
        if (input.Nickname is not null)
        {
            nickname = LeaderboardNameRules.ValidNickname(input.Nickname, BlockedNames.Words);
            if (nickname is null)
            {
                return Failed(400, "NAME_INVALID",
                    "This nickname is not allowed. Use 3 to 24 letters, digits, spaces, - or _. " +
                    "Do not use blocked words or \"Learner\" with a number.");
            }
        }

        var blockedNickname = nickname is not null
            && member.BlockedNicknames.Contains(nickname.ToLowerInvariant(), StringComparer.OrdinalIgnoreCase);
        if (blockedNickname && (input.Nickname is not null || input.NameOption == "nickname"))
        {
            return Failed(400, "NAME_INVALID", BlockedByReports);
        }

        // An unchanged option is not a new selection: it can have lost its value, and the rest of the save must pass.
        var refusal = (input.NameOption == member.NameOption ? null : input.NameOption) switch
        {
            null or "generated" => null,
            "nickname" => nickname is null ? "Enter a nickname." : null,
            "google_name" => GoogleNameReason(user, member),
            "email" => member.EmailBlocked ? BlockedByReports
                : string.IsNullOrEmpty(user.Email) ? "Your account has no email address to show. Select another name."
                : null,
            _ => "This name option does not exist. Reload the page.",
        };
        if (refusal is not null)
        {
            return Failed(400, "NAME_INVALID", refusal);
        }

        // The save that confirms the notice does not count.
        if (!confirming && (option != member.NameOption || nickname != member.Nickname))
        {
            if (member.NameChangeWindowStart is not { } start || now - start >= NameChangeWindow)
            {
                member.NameChangeWindowStart = now;
                member.NameChangeCount = 0;
            }

            if (member.NameChangeCount >= NameChangesPerWindow)
            {
                return Failed(429, "NAME_CHANGE_LIMIT",
                    "You changed your name 3 times in 7 days. Try again after the 7 days end.");
            }

            member.NameChangeCount++;
        }

        member.NameOption = option;
        member.Nickname = nickname;
        // Off until the member turns it on: the save that confirms the notice does not take over a stored switch (R21).
        member.Visible = input.Visible ?? (!confirming && member.Visible);
        member.NoticeSeenAt ??= now;
        member.UpdatedAt = now;
        if (input.DismissNameReset == true)
        {
            member.NameResetPending = false;
        }

        var stored = await db.LeaderboardProfileVisibility
            .Where(row => keys.Contains(row.CareerProfileKey))
            .ToDictionaryAsync(row => row.CareerProfileKey, ct);
        foreach (var (key, visible) in switches)
        {
            if (stored.TryGetValue(key, out var row))
            {
                row.Visible = visible;
            }
            else
            {
                db.LeaderboardProfileVisibility.Add(
                    new LeaderboardProfileVisibility { UserId = userId, CareerProfileKey = key, Visible = visible });
            }
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "ux_leaderboard_members_nickname_normalized",
        })
        {
            return Failed(409, "NAME_TAKEN", "Another member uses this nickname. Choose a different nickname.");
        }

        await RivalChallengeService.ExpireHiddenAsync(db, userId, now, ct);
        await transaction.CommitAsync(ct);
        return new DocumentOutcome<LeaderboardMeView>.Ok(await ReadAsync(ct));
    }

    public async Task<string> NewGeneratedNameAsync(CancellationToken ct)
    {
        // Held until the caller's transaction ends, so that two members cannot draw the same name.
        await db.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended('leaderboard-generated-name', 0))", ct);
        for (var attempt = 0; ; attempt++)
        {
            var name = LeaderboardNameRules.GeneratedName(attempt < 10 ? 4 : 6, Random.Shared.Next);
            if (!await db.LeaderboardMembers.IgnoreQueryFilters().AnyAsync(row => row.GeneratedName == name, ct))
            {
                return name;
            }
        }
    }

    private static DocumentOutcome<LeaderboardMeView> Failed(int status, string code, string detail) =>
        new DocumentOutcome<LeaderboardMeView>.Failed(status, code, detail);

    private static string? GoogleNameReason(User user, LeaderboardMember? member) =>
        member?.GoogleNameBlocked == true ? BlockedByReports
        : user.GoogleName is null ? "Sign out and sign in again to use your Google name."
        : user.GoogleName.Length == 0 ? "Your Google account has no name to show."
        : null;

    private Task<User> UserAsync(CancellationToken ct)
    {
        var userId = db.RequireUserId();
        return db.Users.AsNoTracking().SingleAsync(row => row.Id == userId, ct);
    }

    private async Task<List<LeaderboardProfileState>> ProfilesAsync(CancellationToken ct)
    {
        var selected = await (
            from selection in db.UserCareerProfiles
            join profile in db.CareerProfiles on selection.CareerProfileId equals profile.Id
            orderby profile.DisplayName, profile.ProfileKey
            select new { profile.ProfileKey, profile.DisplayName }).ToListAsync(ct);
        var hidden = await db.LeaderboardProfileVisibility.AsNoTracking()
            .Where(row => !row.Visible)
            .Select(row => row.CareerProfileKey)
            .ToListAsync(ct);
        var events = (await db.ScoreEvents.AsNoTracking().ToListAsync(ct)).ToLookup(
            row => row.CareerProfileKey,
            row => new ScoreFact(row.Id, row.Source, row.TargetLevel, row.Points, row.WeekStart, row.EarnedAt));
        var week = LeaderboardRules.WeekStart(clock.GetUtcNow());

        return selected.Select(profile =>
        {
            var rows = events[profile.ProfileKey].ToList();
            var all = LeaderboardRules.Total(rows, null, null).Points;
            return new LeaderboardProfileState(
                profile.ProfileKey,
                profile.DisplayName,
                !hidden.Contains(profile.ProfileKey),
                LeaderboardRules.Total(rows, week, null).Points,
                all,
                LeaderboardRules.Tier(all));
        }).ToList();
    }
}
