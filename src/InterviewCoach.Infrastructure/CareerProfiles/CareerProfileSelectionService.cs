using System.Text.Json;
using InterviewCoach.Application.CareerProfiles;
using InterviewCoach.Application.Documents;
using InterviewCoach.Domain.CareerProfiles;
using InterviewCoach.Domain.Users;
using InterviewCoach.Infrastructure.Leaderboards;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.CareerProfiles;

public sealed class CareerProfileSelectionService(AppDbContext db, TimeProvider clock)
{
    public async Task<CareerProfileSelectionsView> ListAsync(CancellationToken ct)
    {
        var rows = await (
            from selection in db.UserCareerProfiles
            join profile in db.CareerProfiles on selection.CareerProfileId equals profile.Id
            orderby profile.DisplayName, profile.ProfileKey
            select new SelectedCareerProfileView(
                profile.ProfileKey,
                profile.DisplayName,
                profile.Description,
                selection.IsPrimary,
                selection.SelectedAt))
            .ToListAsync(ct);
        return new CareerProfileSelectionsView(rows);
    }

    public async Task<DocumentOutcome<CareerProfileSelectionsView>> ReplaceAsync(
        JsonElement body,
        CancellationToken ct)
    {
        if (body.ValueKind != JsonValueKind.Object)
        {
            return Invalid("body", "Send a JSON object.");
        }

        if (!body.TryGetProperty("profileKeys", out var profileKeysElement)
            || profileKeysElement.ValueKind != JsonValueKind.Array)
        {
            return Invalid("profileKeys", "Send an array of Career Profile keys.");
        }

        var keys = new List<string>();
        foreach (var element in profileKeysElement.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.String)
            {
                return Invalid("profileKeys", "Career Profile keys must be strings.");
            }

            var key = element.GetString()!.Trim();
            if (key.Length == 0 || key.Length > 80 || keys.Contains(key, StringComparer.Ordinal))
            {
                return Invalid("profileKeys", "Choose each Career Profile once.");
            }

            keys.Add(key);
        }

        string? requestedPrimary = null;
        if (body.TryGetProperty("primaryProfileKey", out var primaryElement)
            && primaryElement.ValueKind != JsonValueKind.Null)
        {
            if (primaryElement.ValueKind != JsonValueKind.String)
            {
                return Invalid("primaryProfileKey", "Choose one of the selected Career Profiles.");
            }

            requestedPrimary = primaryElement.GetString();
            if (requestedPrimary is { Length: > 80 })
            {
                return Invalid("primaryProfileKey", "Choose one of the selected Career Profiles.");
            }
        }

        if (keys.Count == 0)
        {
            return new DocumentOutcome<CareerProfileSelectionsView>.Failed(
                409,
                "CAREER_PROFILE_SELECTION_REQUIRED",
                "Select at least one Career Profile.");
        }

        if (string.IsNullOrWhiteSpace(requestedPrimary))
        {
            return Invalid("primaryProfileKey", "Choose one of the selected Career Profiles.");
        }

        var primaryKey = requestedPrimary.Trim();
        var active = await db.CareerProfiles
            .Where(profile => profile.LifecycleStatus == "active" && profile.CurrentVersionNumber != null)
            .ToListAsync(ct);
        var activeByKey = active.ToDictionary(profile => profile.ProfileKey, StringComparer.Ordinal);
        if (keys.Any(key => !activeByKey.ContainsKey(key)))
        {
            return Invalid("profileKeys", "Choose published Career Profiles.");
        }

        if (!keys.Contains(primaryKey, StringComparer.Ordinal))
        {
            return Invalid("primaryProfileKey", "Choose one of the selected Career Profiles.");
        }

        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var userId = db.RequireUserId();
        await SocialLocks.LockAsync(db, userId, ct);
        var existing = await db.UserCareerProfiles.ToListAsync(ct);
        db.UserCareerProfiles.RemoveRange(existing);
        foreach (var key in keys)
        {
            db.UserCareerProfiles.Add(new UserCareerProfile
            {
                CareerProfileId = activeByKey[key].Id,
                IsPrimary = string.Equals(key, primaryKey, StringComparison.Ordinal),
                SelectedAt = now,
            });
        }

        await db.SaveChangesAsync(ct);
        await RivalChallengeService.ExpireHiddenAsync(db, userId, now, ct);
        await transaction.CommitAsync(ct);
        return new DocumentOutcome<CareerProfileSelectionsView>.Ok(await ListAsync(ct));
    }

    private static DocumentOutcome<CareerProfileSelectionsView> Invalid(string field, string message) =>
        new DocumentOutcome<CareerProfileSelectionsView>.Invalid(
            new Dictionary<string, string[]> { [field] = [message] });
}
