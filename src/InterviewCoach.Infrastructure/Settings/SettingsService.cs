using System.Text.Json;
using InterviewCoach.Application.Audit;
using InterviewCoach.Application.Settings;
using InterviewCoach.Domain.Settings;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace InterviewCoach.Infrastructure.Settings;

// Lives here, not in Application: the Application project only references Domain, so the
// database-backed reader that Task 10 consumes is an Infrastructure implementation of the
// Application contract.
public sealed class SettingsService(
    AppDbContext db,
    TimeProvider clock,
    IAuditLog audit,
    IConfiguration configuration) : IAiConsentReader
{
    public string CurrentVersion => configuration["AiConsent:CurrentVersion"] ?? string.Empty;

    public string VoiceCurrentVersion => configuration["VoiceConsent:CurrentVersion"] ?? string.Empty;

    public async Task<AiConsentState> GetVoiceStateAsync(CancellationToken cancellationToken)
    {
        var settings = await GetAsync(cancellationToken);
        return AiConsent.Derive(
            settings.VoiceConsentAt,
            settings.VoiceConsentVersion,
            settings.VoiceConsentWithdrawnAt,
            VoiceCurrentVersion);
    }

    public async Task<AiConsentState> GetStateAsync(CancellationToken cancellationToken)
    {
        var settings = await GetAsync(cancellationToken);
        return Derive(settings);
    }

    public async Task<SettingsView> GetViewAsync(CancellationToken cancellationToken)
    {
        var settings = await GetAsync(cancellationToken);
        return View(settings);
    }

    public async Task<SeenState> GetSeenStateAsync(CancellationToken cancellationToken)
    {
        var settings = await GetAsync(cancellationToken);
        var createdAt = await db.Users
            .Where(user => user.Id == settings.UserId)
            .Select(user => user.CreatedAt)
            .SingleAsync(cancellationToken);
        return new SeenState(settings.TourSeenAt is not null, settings.WhatsNewSeenId, createdAt);
    }

    public async Task<SettingsView> UpdateAsync(JsonElement body, CancellationToken cancellationToken)
    {
        var settings = await GetAsync(cancellationToken);
        if (body.TryGetProperty("theme", out var theme))
        {
            settings.ThemePreference = theme.GetString()!;
        }

        if (body.TryGetProperty("monthlyBudgetPhp", out var budget))
        {
            settings.MonthlyBudgetPhp = budget.GetDecimal();
        }

        if (body.TryGetProperty("defaultDurationMinutes", out var duration))
        {
            settings.DefaultDurationMinutes = duration.GetInt32();
        }

        if (body.TryGetProperty("tourSeen", out _))
        {
            settings.TourSeenAt ??= clock.GetUtcNow();
        }

        if (body.TryGetProperty("whatsNewSeenId", out var whatsNewSeenId))
        {
            settings.WhatsNewSeenId = whatsNewSeenId.GetString();
        }

        settings.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken);
        return View(settings);
    }

    public async Task<bool> AcceptAsync(string version, CancellationToken cancellationToken)
    {
        if (!string.Equals(version, CurrentVersion, StringComparison.Ordinal))
        {
            return false;
        }

        var now = clock.GetUtcNow();
        var settings = await GetAsync(cancellationToken);
        settings.AiConsentAt = now;
        settings.AiConsentVersion = version;
        settings.AiConsentWithdrawnAt = null;
        settings.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);
        await audit.RecordAsync(
            "consent.accepted",
            new Dictionary<string, string> { ["version"] = version },
            cancellationToken);
        return true;
    }

    public async Task<bool> AcceptVoiceAsync(string version, CancellationToken cancellationToken)
    {
        if (!string.Equals(version, VoiceCurrentVersion, StringComparison.Ordinal))
        {
            return false;
        }

        var now = clock.GetUtcNow();
        var settings = await GetAsync(cancellationToken);
        settings.VoiceConsentAt = now;
        settings.VoiceConsentVersion = version;
        settings.VoiceConsentWithdrawnAt = null;
        settings.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);
        await audit.RecordAsync(
            "voice-consent.accepted",
            new Dictionary<string, string> { ["version"] = version },
            cancellationToken);
        return true;
    }

    public async Task WithdrawVoiceAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var settings = await GetAsync(cancellationToken);
        settings.VoiceConsentWithdrawnAt = now;
        settings.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);
        await audit.RecordAsync(
            "voice-consent.withdrawn",
            new Dictionary<string, string> { ["version"] = VoiceCurrentVersion },
            cancellationToken);
    }

    public async Task WithdrawAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var settings = await GetAsync(cancellationToken);
        settings.AiConsentWithdrawnAt = now;
        settings.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);
        await audit.RecordAsync(
            "consent.withdrawn",
            new Dictionary<string, string> { ["version"] = CurrentVersion },
            cancellationToken);
    }

    private async Task<AppSettings> GetAsync(CancellationToken cancellationToken) =>
        await db.AppSettings.FirstAsync(cancellationToken);

    private AiConsentState Derive(AppSettings settings) =>
        AiConsent.Derive(
            settings.AiConsentAt,
            settings.AiConsentVersion,
            settings.AiConsentWithdrawnAt,
            CurrentVersion);

    private SettingsView View(AppSettings settings) => new(
        settings.ThemePreference,
        settings.MonthlyBudgetPhp,
        settings.DefaultDurationMinutes,
        new AiConsentView(
            Derive(settings),
            settings.AiConsentVersion,
            settings.AiConsentAt,
            settings.AiConsentWithdrawnAt,
            CurrentVersion),
        new VoiceConsentView(
            AiConsent.Derive(
                settings.VoiceConsentAt,
                settings.VoiceConsentVersion,
                settings.VoiceConsentWithdrawnAt,
                VoiceCurrentVersion),
            settings.VoiceConsentVersion,
            settings.VoiceConsentAt,
            settings.VoiceConsentWithdrawnAt,
            VoiceCurrentVersion));
}
