using InterviewCoach.Domain.Interviews;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class TranscriptSegmentConfiguration : IEntityTypeConfiguration<TranscriptSegment>
{
    public void Configure(EntityTypeBuilder<TranscriptSegment> builder)
    {
        builder.ToTable("interview_transcript_segments", table =>
        {
            table.HasCheckConstraint("ck_interview_transcript_segments_turn_index", "turn_index BETWEEN 1 AND 1000");
            table.HasCheckConstraint("ck_interview_transcript_segments_sequence", "sequence BETWEEN 1 AND 1000");
            table.HasCheckConstraint("ck_interview_transcript_segments_direction", "direction IN ('input','output')");
            table.HasCheckConstraint("ck_interview_transcript_segments_text", "char_length(text) BETWEEN 1 AND 4000");
        });

        builder.HasKey(segment => segment.Id);
        builder.Property(segment => segment.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(segment => segment.Direction).HasMaxLength(10);
        builder.Property(segment => segment.Text).HasColumnType("text");
        builder.HasIndex(segment => new { segment.InterviewId, segment.SegmentId })
            .IsUnique()
            .HasDatabaseName("ux_interview_transcript_segments_interview_segment");
        builder.HasIndex(segment => new { segment.InterviewId, segment.TurnIndex, segment.Direction, segment.Sequence })
            .HasDatabaseName("ix_interview_transcript_segments_lookup");
        builder.HasOne<Interview>()
            .WithMany()
            .HasForeignKey(segment => segment.InterviewId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
