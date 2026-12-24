using InterviewCoach.Application.Audit;
using InterviewCoach.Application.Auth;
using InterviewCoach.Domain.DeveloperProfiles;
using InterviewCoach.Domain.Settings;
using InterviewCoach.Domain.Users;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace InterviewCoach.Infrastructure.Users;

public sealed class UserAccountService(
    DbContextOptions<AppDbContext> options,
    TimeProvider clock,
    IAuditLog audit,
    IConfiguration configuration)
{
    public async Task<SignInAccount?> SignInAsync(
        string? email,
        string? googleSubject,
        bool emailVerified,
        string? googleName,
        CancellationToken ct)
    {
        if (!emailVerified)
        {
            await audit.RecordAsync(
                "auth.sign_in_denied",
                new Dictionary<string, string> { ["reason"] = "unverified" },
                ct);
            return null;
        }

        var normalizedEmail = LegacyOwnerPolicy.Normalize(email);
        var subject = googleSubject?.Trim();
        if (normalizedEmail.Length == 0 || string.IsNullOrEmpty(subject))
        {
            await audit.RecordAsync(
                "auth.sign_in_denied",
                new Dictionary<string, string> { ["reason"] = "malformed" },
                ct);
            return null;
        }

        var name = StoredName(googleName);
        await using var db = new AppDbContext(options, new SystemCurrentUser(null));
        var now = clock.GetUtcNow();
        var user = await db.Users.FirstOrDefaultAsync(row => row.GoogleSubject == subject, ct);
        if (user is not null)
        {
            user.GoogleName = name;
            if (!string.Equals(user.Email, normalizedEmail, StringComparison.Ordinal))
            {
                var conflict = await db.Users.AnyAsync(
                    row => row.Id != user.Id && row.Email == normalizedEmail,
                    ct);
                if (conflict)
                {
                    return await DenyAsync("email_conflict", ct);
                }

                user.Email = normalizedEmail;
                user.UpdatedAt = now;
                user.LastSignedInAt = now;
                await db.SaveChangesAsync(ct);
            }
            else
            {
                user.LastSignedInAt = now;
                user.UpdatedAt = now;
                await db.SaveChangesAsync(ct);
            }

            await audit.RecordAsync("auth.sign_in", null, ct, user.Id);
            return Account(user);
        }

        var existingByEmail = await db.Users.FirstOrDefaultAsync(row => row.Email == normalizedEmail, ct);
        if (existingByEmail is not null)
        {
            var placeholder = await db.Users.FirstOrDefaultAsync(
                row => row.IsLegacyOwner && row.GoogleSubject == null,
                ct);
            var allowedEmail = configuration["AllowedGoogleEmail"];
            if (placeholder is not null
                && existingByEmail.Id == placeholder.Id
                && LegacyOwnerPolicy.Matches(normalizedEmail, allowedEmail))
            {
                placeholder.GoogleSubject = subject;
                placeholder.GoogleName = name;
                placeholder.LastSignedInAt = now;
                placeholder.UpdatedAt = now;
                await db.SaveChangesAsync(ct);
                await audit.RecordAsync("auth.sign_in", null, ct, placeholder.Id);
                return Account(placeholder);
            }

            return await DenyAsync("email_conflict", ct);
        }

        var placeholderRow = await db.Users.FirstOrDefaultAsync(
            row => row.IsLegacyOwner && row.GoogleSubject == null,
            ct);
        if (placeholderRow is not null
            && LegacyOwnerPolicy.Matches(normalizedEmail, configuration["AllowedGoogleEmail"]))
        {
            placeholderRow.GoogleSubject = subject;
            placeholderRow.GoogleName = name;
            placeholderRow.Email = normalizedEmail;
            placeholderRow.LastSignedInAt = now;
            placeholderRow.UpdatedAt = now;
            await db.SaveChangesAsync(ct);
            await audit.RecordAsync("auth.sign_in", null, ct, placeholderRow.Id);
            return Account(placeholderRow);
        }

        var created = new User
        {
            Id = Guid.NewGuid(),
            Email = normalizedEmail,
            GoogleSubject = subject,
            GoogleName = name,
            IsLegacyOwner = false,
            AppManagedKeyEnabled = false,
            AppManagedKeyTier = KeyTiers.Unknown,
            CreatedAt = now,
            UpdatedAt = now,
            LastSignedInAt = now,
        };
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        db.Users.Add(created);
        db.AppSettings.Add(new AppSettings { UserId = created.Id, UpdatedAt = now });
        db.DeveloperProfiles.Add(new DeveloperProfile { UserId = created.Id, UpdatedAt = now });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        await audit.RecordAsync("auth.sign_in", null, ct, created.Id);
        return Account(created);
    }

    // At most 100 characters, without half of a surrogate pair at the end.
    private static string StoredName(string? googleName)
    {
        var name = (googleName ?? string.Empty).Trim();
        return name.Length <= 100 ? name : name[..(char.IsHighSurrogate(name[99]) ? 99 : 100)];
    }

    public async Task MarkOnboardingCompleteForTestsAsync(Guid userId, CancellationToken ct)
    {
        await using var db = new AppDbContext(options, new SystemCurrentUser(null));
        var user = await db.Users.FirstOrDefaultAsync(row => row.Id == userId, ct);
        if (user is null)
        {
            return;
        }

        user.OnboardingCompletedAt ??= clock.GetUtcNow();
        user.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    private async Task<SignInAccount?> DenyAsync(string reason, CancellationToken ct)
    {
        await audit.RecordAsync(
            "auth.sign_in_denied",
            new Dictionary<string, string> { ["reason"] = reason },
            ct);
        return null;
    }

    private static SignInAccount Account(User user) =>
        new(user.Id, user.Email ?? string.Empty, user.IsLegacyOwner, user.OnboardingCompletedAt is not null);
}
