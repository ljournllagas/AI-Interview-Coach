using InterviewCoach.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class UserGeminiApiKeyConfiguration : IEntityTypeConfiguration<UserGeminiApiKey>
{
    public void Configure(EntityTypeBuilder<UserGeminiApiKey> builder)
    {
        builder.ToTable("user_gemini_api_keys", table =>
        {
            table.HasCheckConstraint("ck_user_gemini_api_keys_status", "status IN ('active','invalid','revoked')");
            table.HasCheckConstraint("ck_user_gemini_api_keys_tier", "tier IN ('free','paid','unknown')");
        });
        builder.HasKey(key => key.Id);
        builder.Property(key => key.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(key => key.Status).HasMaxLength(20).HasDefaultValue(KeyStatuses.Active);
        builder.Property(key => key.KeyLast4).HasMaxLength(4);
        builder.Property(key => key.Tier).HasMaxLength(10).HasDefaultValue(KeyTiers.Unknown);
        builder.Property(key => key.Ciphertext).HasColumnType("bytea");
        builder.Property(key => key.Nonce).HasColumnType("bytea");
        builder.Property(key => key.Tag).HasColumnType("bytea");
        builder.HasIndex(key => key.UserId).IsUnique();
    }
}
