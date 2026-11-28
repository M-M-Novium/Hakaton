using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TapNi.Api.Infrastructure.Persistence;

internal sealed class SubmissionDocumentConfiguration : IEntityTypeConfiguration<SubmissionDocument>
{
    public void Configure(EntityTypeBuilder<SubmissionDocument> builder)
    {
        builder.ToTable("submission_documents", table =>
        {
            table.HasCheckConstraint("ck_submission_documents_status", "status IN ('ready', 'failed')");
            table.HasCheckConstraint("ck_submission_documents_file_only_ready", "status = 'ready' OR file IS NULL");
        });
        builder.HasKey(x => new { x.SubmissionId, x.TemplateId });
        builder.Property(x => x.Status).HasConversion(EnumValues.Converter<DocumentStatus>()).HasMaxLength(16);
        builder.Property(x => x.ErrorCode).HasMaxLength(64);
        builder.HasOne(x => x.Submission)
            .WithMany(x => x.Documents)
            .HasForeignKey(x => x.SubmissionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Template)
            .WithMany()
            .HasForeignKey(x => x.TemplateId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
