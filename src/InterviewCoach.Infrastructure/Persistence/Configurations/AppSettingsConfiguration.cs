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
        });

        builder.HasKey(settings => settings.Id);
        builder.Property(settings => settings.Id).ValueGeneratedNever();
        builder.Property(settings => settings.ThemePreference).HasMaxLength(10).HasDefaultValue("system");
        builder.Property(settings => settings.AiConsentVersion).HasMaxLength(40);

        builder.HasData(new AppSettings
        {
            Id = 1,
            ThemePreference = "system",
            UpdatedAt = SeededAt,
        });
    }
}
