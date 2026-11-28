using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TapNi.Api.Infrastructure.Persistence;

internal sealed class SubmissionConfiguration : IEntityTypeConfiguration<Submission>
{
    public void Configure(EntityTypeBuilder<Submission> builder)
    {
        builder.ToTable("submissions", table =>
        {
            table.HasCheckConstraint("ck_submissions_status", "status IN ('received', 'rejected', 'closed')");
            // Vrednosti postoje samo dok podnesak čeka radnika (TAPNI_SPEC.md 4.3, 5.2).
            table.HasCheckConstraint("ck_submissions_data_only_received", "status = 'received' OR data IS NULL");
        });
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Status).HasConversion(EnumValues.Converter<SubmissionStatus>()).HasMaxLength(16);
        builder.Property(x => x.Data).HasColumnType("jsonb");
        builder.Property(x => x.Problems).HasColumnType("jsonb");
        builder.Property(x => x.ReceivedAt).HasDefaultValueSql("now()");
        builder.HasIndex(x => new { x.DeskId, x.Status });
        builder.HasIndex(x => x.DeleteAfter);
        builder.HasOne(x => x.Desk)
            .WithMany()
            .HasForeignKey(x => x.DeskId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Process)
            .WithMany()
            .HasForeignKey(x => x.ProcessId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
