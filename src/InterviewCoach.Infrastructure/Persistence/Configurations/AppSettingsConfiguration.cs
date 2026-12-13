using InterviewCoach.Domain.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class AppSettingsConfiguration : IEntityTypeConfiguration<AppSettings>
{
    private static readonly DateTimeOffset SeededAt = new(2026, 12, 10, 0, 0, 0, TimeSpan.Zero);

    public void Configure(EntityTypeBuilder<AppSettings> builder)
    {
        builder.ToTable("app_settings", table =>
        {
            table.HasCheckConstraint("ck_app_settings_singleton", "id = 1");
            table.HasCheckConstraint("ck_app_settings_theme", "theme_preference IN ('light','dark','system')");
            table.HasCheckConstraint(
                "ck_app_settings_monthly_budget_php",
                "monthly_budget_php BETWEEN 500 AND 1000");
            table.HasCheckConstraint(
                "ck_app_settings_default_duration_minutes",
                "default_duration_minutes IN (15,30,45,60,90,120)");
        });

        builder.HasKey(settings => settings.Id);
        builder.Property(settings => settings.Id).ValueGeneratedNever();
        builder.Property(settings => settings.ThemePreference).HasMaxLength(10).HasDefaultValue("system");
        builder.Property(settings => settings.AiConsentVersion).HasMaxLength(40);
        builder.Property(settings => settings.VoiceConsentVersion).HasMaxLength(40);
        builder.Property(settings => settings.MonthlyBudgetPhp).HasPrecision(10, 2).HasDefaultValue(1000m);
        builder.Property(settings => settings.DefaultDurationMinutes).HasDefaultValue(30);

        builder.HasData(new AppSettings
        {
            Id = 1,
            ThemePreference = "system",
            UpdatedAt = SeededAt,
        });
    }
}
